// GameBoost — установка модов: распаковка, правила для игр, учёт файлов, включение/выключение/удаление.
// Каждый файл, который кладёт мод, записывается; если мод заменяет файл игры — оригинал сохраняется и вернётся при удалении.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using Microsoft.Win32;

namespace GameBoost
{
    public class InstalledMod
    {
        public string Domain = "", Name = "", FileName = "", Version = "", Archive = "";
        public int ModId, FileId;
        public bool Enabled = true;
        public DateTime Date = DateTime.Now;
        public List<string> Files = new List<string>();        // относительно папки игры
        public List<string> Backups = new List<string>();      // файлы игры, которые мод заменил (оригиналы сохранены)
        public string Id { get { return ModId + "-" + FileId; } }
    }

    static class Mods
    {
        static string Root { get { return Path.Combine(Store.Dir, "mods"); } }
        static string DbDir(string domain) { return Path.Combine(Root, "installed", domain); }
        static string BackupDir(string domain, string id) { return Path.Combine(Root, "backup", domain, id); }
        static string DisabledDir(string domain, string id) { return Path.Combine(Root, "disabled", domain, id); }

        // ---------- игры, для которых моды не ставим (онлайн с античитом — бан) ----------
        static readonly string[] OnlineOnly = { "counterstrike2", "counterstrikeglobaloffensive", "dota2", "callofduty", "warzone", "valorant", "apexlegends", "fortnite", "pubg", "rainbowsixsiege" };
        public static bool Blocked(string domain, string gameName)
        {
            var n = (gameName ?? "").ToLower();
            return OnlineOnly.Any(d => (domain ?? "").StartsWith(d)) || n.Contains("call of duty") || n.Contains("counter-strike") || n == "dota 2";
        }
        public static string Warning(string domain)
        {
            if (domain == "gta5" || domain == "gta5enhanced") return "Моды — только для сюжетного режима. С установленными модами не заходите в GTA Online: там за них банят.";
            if (domain == "payday2") return "Моды PAYDAY 2 используйте в одиночной игре или с друзьями, у которых те же моды.";
            return null;
        }

        // ---------- папка игры ----------
        public static string GameRoot(Game g)
        {
            if (g == null || string.IsNullOrEmpty(g.Exe)) return null;
            var d = new DirectoryInfo(Path.GetDirectoryName(g.Exe));
            for (var x = d; x != null && x.Parent != null; x = x.Parent)
                if (string.Equals(x.Parent.Name, "common", StringComparison.OrdinalIgnoreCase) && x.Parent.Parent != null && string.Equals(x.Parent.Parent.Name, "steamapps", StringComparison.OrdinalIgnoreCase))
                    return x.FullName;
            return d.FullName;
        }

        // ---------- папка модов в игре ----------
        public class FolderRule { public string Rel = ""; public bool PerMod; public string Note = ""; }

        /// Куда игра загружает моды (относительно папки игры). "" — корень игры.
        public static FolderRule Rule(string domain)
        {
            domain = domain ?? "";
            if (domain.StartsWith("kingdomcomedeliverance"))
                return new FolderRule { Rel = "Mods", PerMod = true, Note = "Kingdom Come загружает моды из папки Mods — каждый мод в своей подпапке с mod.manifest." };
            if (domain == "gta5" || domain == "gta5enhanced")
                return new FolderRule { Rel = "scripts", Note = "Скрипты (.dll, .cs) кладутся в scripts, плагины .asi и ScriptHookV — в корень игры. Для скриптов нужны ScriptHookV и ScriptHookVDotNet." };
            if (domain == "dyinglight2")
                return new FolderRule { Rel = @"ph\source", Note = "Dying Light 2 загружает моды-архивы .pak из папки ph\\source." };
            if (domain == "payday2")
                return new FolderRule { Rel = "mods", PerMod = true, Note = "Моды PAYDAY 2 лежат в папке mods — каждый в своей подпапке. Для большинства из них нужен SuperBLT." };
            return new FolderRule { Rel = "", Note = "У этой игры нет отдельной папки модов — файлы мода кладутся в папку игры так, как лежат в архиве." };
        }

        static string FoldersFile { get { return Path.Combine(Root, "folders.cfg"); } }
        static Dictionary<string, string> folders;
        static Dictionary<string, string> Folders
        {
            get
            {
                if (folders != null) return folders;
                folders = new Dictionary<string, string>();
                try { if (File.Exists(FoldersFile)) foreach (var l in File.ReadAllLines(FoldersFile, Encoding.UTF8)) { var p = l.Split('\t'); if (p.Length == 2) folders[p[0]] = p[1]; } } catch { }
                return folders;
            }
        }

        /// Папка модов игры относительно её корня: своя (если выбрал пользователь) или стандартная для игры.
        public static string ModsRel(Game g, string domain)
        {
            string v; return g != null && Folders.TryGetValue(g.Name, out v) ? v : Rule(domain).Rel;
        }
        public static bool CustomFolder(Game g) { return g != null && Folders.ContainsKey(g.Name); }

        /// Задать свою папку (полный путь, обязательно внутри папки игры) или null — вернуть стандартную.
        public static void SetFolder(Game g, string fullPath)
        {
            if (fullPath == null) Folders.Remove(g.Name);
            else
            {
                var root = Path.GetFullPath(GameRoot(g)).TrimEnd('\\');
                var full = Path.GetFullPath(fullPath).TrimEnd('\\');
                if (!(full + "\\").StartsWith(root + "\\", StringComparison.OrdinalIgnoreCase))
                    throw new Exception("Папка модов должна быть внутри папки игры:\n" + root);
                Folders[g.Name] = full.Length == root.Length ? "" : full.Substring(root.Length + 1);
            }
            Directory.CreateDirectory(Root);
            File.WriteAllLines(FoldersFile, Folders.Select(kv => kv.Key + "\t" + kv.Value).ToArray(), Encoding.UTF8);
        }

        /// Убедиться, что папка модов есть в игре (создать, если нужно). created — создали только что.
        public static string EnsureFolder(Game g, string domain, out bool created)
        {
            created = false;
            var root = GameRoot(g);
            if (root == null || !Directory.Exists(root)) return null;
            var rel = ModsRel(g, domain);
            if (rel == "") return root;
            var full = Path.Combine(root, rel);
            if (!Directory.Exists(full)) { Directory.CreateDirectory(full); created = true; }
            return full;
        }

        // ---------- соответствие игр библиотеки и Nexus (кэш) ----------
        static string MapFile { get { return Path.Combine(Root, "games.cfg"); } }
        static Dictionary<string, string> map;
        static Dictionary<string, string> Map
        {
            get
            {
                if (map != null) return map;
                map = new Dictionary<string, string>();
                try { if (File.Exists(MapFile)) foreach (var l in File.ReadAllLines(MapFile, Encoding.UTF8)) { var p = l.Split('\t'); if (p.Length == 2) map[p[0]] = p[1]; } } catch { }
                return map;
            }
        }
        static void SaveMap() { Directory.CreateDirectory(Root); File.WriteAllLines(MapFile, Map.Select(kv => kv.Key + "\t" + kv.Value).ToArray(), Encoding.UTF8); }

        /// Игра Nexus для игры из библиотеки: "id|domain|name", "none" или null (ещё не искали).
        public static NxGame Linked(Game g)
        {
            string v; if (g == null || !Map.TryGetValue(g.Name, out v) || v == "none") return null;
            var p = v.Split('|'); int id; int.TryParse(p[0], out id);
            return p.Length >= 3 ? new NxGame { Id = id, Domain = p[1], Name = p[2] } : null;
        }
        public static bool Searched(Game g) { return g != null && Map.ContainsKey(g.Name); }
        public static void Link(Game g, NxGame n) { Map[g.Name] = n == null ? "none" : n.Id + "|" + n.Domain + "|" + n.Name; SaveMap(); }

        static string Norm(string s) { return Regex.Replace((s ?? "").ToLower().Replace("&", "and"), @"[^a-z0-9а-я]+", " ").Trim(); }

        /// Найти игру на Nexus по названию из Steam (пробуем полное название, затем без «: подзаголовка» и «Edition»).
        public static NxGame AutoLink(Game g)
        {
            var tries = new List<string> { g.Name };
            var cut = Regex.Split(g.Name, @"[:\-–—]")[0].Trim(); if (cut.Length > 2) tries.Add(cut);
            var noEd = Regex.Replace(g.Name, @"\b(Definitive|Complete|Enhanced|Reloaded|Remastered|Anniversary|Game of the Year|GOTY)\b.*$", "", RegexOptions.IgnoreCase).Trim(' ', ':', '-'); if (noEd.Length > 2) tries.Add(noEd);
            var name = Norm(g.Name);
            foreach (var t in tries.Distinct())
            {
                List<NxGame> found;
                try { found = Nexus.FindGames(t); } catch { return null; }
                if (found.Count == 0) continue;
                var best = found.FirstOrDefault(f => Norm(f.Name) == name)
                        ?? found.FirstOrDefault(f => name.StartsWith(Norm(f.Name)) || Norm(f.Name).StartsWith(name))
                        ?? found.FirstOrDefault(f => Norm(f.Name) == Norm(t));
                if (best != null) { Link(g, best); return best; }
            }
            Link(g, null);
            return null;
        }

        // ---------- база установленных ----------
        static readonly System.Web.Script.Serialization.JavaScriptSerializer Json = new System.Web.Script.Serialization.JavaScriptSerializer();

        public static List<InstalledMod> Installed(string domain)
        {
            var dir = DbDir(domain);
            if (!Directory.Exists(dir)) return new List<InstalledMod>();
            return Directory.GetFiles(dir, "*.json").Select(f => { try { return Json.Deserialize<InstalledMod>(File.ReadAllText(f, Encoding.UTF8)); } catch { return null; } })
                .Where(m => m != null).OrderByDescending(m => m.Date).ToList();
        }
        static void Save(InstalledMod m) { Directory.CreateDirectory(DbDir(m.Domain)); File.WriteAllText(Path.Combine(DbDir(m.Domain), m.Id + ".json"), Json.Serialize(m), Encoding.UTF8); }

        /// Какие файлы уже принадлежат другим модам (чтобы не делать «резервную копию» чужого мода).
        static HashSet<string> Owned(string domain, string exceptId)
        {
            return new HashSet<string>(Installed(domain).Where(m => m.Id != exceptId && m.Enabled).SelectMany(m => m.Files), StringComparer.OrdinalIgnoreCase);
        }

        // ---------- распаковка ----------
        static string SevenZip
        {
            get
            {
                foreach (var p in new[] { @"C:\Program Files\7-Zip\7z.exe", @"C:\Program Files (x86)\7-Zip\7z.exe" }) if (File.Exists(p)) return p;
                return null;
            }
        }

        static void Extract(string archive, string dest)
        {
            Directory.CreateDirectory(dest);
            var ext = Path.GetExtension(archive).ToLower();
            if (ext == ".zip")
            {
                try { System.IO.Compression.ZipFile.ExtractToDirectory(archive, dest); return; } catch { /* попробуем tar */ }
            }
            // встроенный в Windows tar (libarchive) умеет zip/7z/rar; если нет — 7-Zip
            var tar = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.System), "tar.exe");
            if (File.Exists(tar) && Run(tar, "-xf \"" + archive + "\" -C \"" + dest + "\"") == 0 && Directory.EnumerateFileSystemEntries(dest).Any()) return;
            var sz = SevenZip;
            if (sz != null && Run(sz, "x -y \"-o" + dest + "\" \"" + archive + "\"") == 0) return;
            throw new Exception("Не удалось распаковать «" + Path.GetFileName(archive) + "». Установите бесплатный 7-Zip (7-zip.org) и повторите.");
        }

        static int Run(string exe, string args)
        {
            var psi = new ProcessStartInfo(exe, args) { UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true, RedirectStandardError = true };
            using (var p = Process.Start(psi)) { p.StandardOutput.ReadToEnd(); p.StandardError.ReadToEnd(); p.WaitForExit(); return p.ExitCode; }
        }

        // ---------- правила установки ----------
        static readonly string[] GameFolders = { "data", "mods", "bin", "scripts", "ph", "engine", "content", "x64", "plugins", "update" };

        /// Снять лишние обёртки: архив часто содержит одну папку «ModName v1.2/…».
        static string Unwrap(string dir)
        {
            for (int i = 0; i < 3; i++)
            {
                var files = Directory.GetFiles(dir); var dirs = Directory.GetDirectories(dir);
                if (files.Length == 0 && dirs.Length == 1 && !GameFolders.Contains(Path.GetFileName(dirs[0]).ToLower())) dir = dirs[0];
                else break;
            }
            return dir;
        }

        /// Пары «откуда (папка во временной распаковке) → куда (относительно папки игры)».
        static List<KeyValuePair<string, string>> Plan(string domain, string tmp, string modName, string modsRel)
        {
            var plan = new List<KeyValuePair<string, string>>();
            var top = Unwrap(tmp);
            Func<string, string> safe = n => string.Join("_", n.Split(Path.GetInvalidFileNameChars())).Trim();

            if (domain.StartsWith("kingdomcomedeliverance"))
            {
                // KCD/KCD2: моды лежат в <игра>\Mods\<ИмяМода>\(Data\*.pak, mod.manifest)
                if (Directory.Exists(Path.Combine(tmp, "Mods"))) { plan.Add(new KeyValuePair<string, string>(Path.Combine(tmp, "Mods"), modsRel)); return plan; }
                if (Directory.Exists(Path.Combine(top, "Mods"))) { plan.Add(new KeyValuePair<string, string>(Path.Combine(top, "Mods"), modsRel)); return plan; }
                var modDirs = Directory.GetDirectories(top).Where(d => Directory.Exists(Path.Combine(d, "Data")) || File.Exists(Path.Combine(d, "mod.manifest"))).ToList();
                if (modDirs.Count > 0) { foreach (var d in modDirs) plan.Add(new KeyValuePair<string, string>(d, Path.Combine(modsRel, Path.GetFileName(d)))); return plan; }
                if (Directory.Exists(Path.Combine(top, "Data")) || File.Exists(Path.Combine(top, "mod.manifest")))
                { plan.Add(new KeyValuePair<string, string>(top, Path.Combine(modsRel, safe(top == tmp ? modName : Path.GetFileName(top))))); return plan; }
                plan.Add(new KeyValuePair<string, string>(top, ""));   // например, user.cfg — в корень игры
                return plan;
            }
            if (domain == "gta5" || domain == "gta5enhanced")
            {
                var names = Directory.GetFileSystemEntries(top).Select(p => Path.GetFileName(p).ToLower()).ToList();
                bool rootStyle = names.Contains("scripts") || names.Contains("mods") || names.Any(n => n.EndsWith(".asi")) || names.Contains("scripthookv.dll") || names.Contains("dinput8.dll");
                if (!rootStyle && names.All(n => n.EndsWith(".dll") || n.EndsWith(".cs") || n.EndsWith(".vb") || n.EndsWith(".ini") || n.EndsWith(".xml") || n.EndsWith(".txt") || n.EndsWith(".pdb")))
                { plan.Add(new KeyValuePair<string, string>(top, modsRel)); return plan; }
                plan.Add(new KeyValuePair<string, string>(top, ""));
                return plan;
            }
            // остальные игры: если в архиве уже есть верхняя папка из пути модов (например, «mods/…») — кладём от корня игры,
            // иначе — внутрь папки модов (стандартной или выбранной пользователем)
            if (modsRel != "")
            {
                var first = modsRel.Split('\\')[0];
                if (!Directory.Exists(Path.Combine(top, first)))
                {
                    if (Rule(domain).PerMod)
                    {
                        // каждый мод — в своей подпапке (PAYDAY 2 и т.п.): сохраняем папку мода из архива или называем по моду
                        var name = top != tmp ? Path.GetFileName(top) : safe(modName);
                        plan.Add(new KeyValuePair<string, string>(top, Path.Combine(modsRel, name)));
                    }
                    else plan.Add(new KeyValuePair<string, string>(top, modsRel));
                    return plan;
                }
            }
            plan.Add(new KeyValuePair<string, string>(top, ""));
            return plan;
        }

        /// Установить архив мода в папку игры.
        public static InstalledMod Install(Game game, NxGame nx, int modId, int fileId, string modName, string version, string archive, Action<string> step)
        {
            var root = GameRoot(game);
            if (root == null || !Directory.Exists(root)) throw new Exception("Не найдена папка игры");
            var id = modId + "-" + fileId;
            // уже стоит этот файл мода — сначала аккуратно удалить старую версию
            var old = Installed(nx.Domain).FirstOrDefault(m => m.ModId == modId);
            if (old != null) { step("Удаляю прежнюю версию мода…"); Uninstall(game, old); }

            var tmp = Path.Combine(Path.GetTempPath(), "gameboost-mod-" + Guid.NewGuid().ToString("N").Substring(0, 8));
            try
            {
                step("Распаковываю…");
                Extract(archive, tmp);
                var owned = Owned(nx.Domain, id);
                var m = new InstalledMod { Domain = nx.Domain, ModId = modId, FileId = fileId, Name = modName, Version = version, FileName = Path.GetFileName(archive), Archive = archive };
                step("Копирую файлы в папку игры…");
                bool made; EnsureFolder(game, nx.Domain, out made);
                foreach (var kv in Plan(nx.Domain, tmp, modName, ModsRel(game, nx.Domain)))
                {
                    foreach (var src in Directory.GetFiles(kv.Key, "*", SearchOption.AllDirectories))
                    {
                        var rel = Path.Combine(kv.Value, src.Substring(kv.Key.Length).TrimStart('\\'));
                        var dst = Path.Combine(root, rel);
                        if (!Path.GetFullPath(dst).StartsWith(Path.GetFullPath(root), StringComparison.OrdinalIgnoreCase)) continue;   // защита от «../» в архиве
                        Directory.CreateDirectory(Path.GetDirectoryName(dst));
                        if (File.Exists(dst) && !owned.Contains(rel) && !m.Backups.Contains(rel))
                        {
                            var bak = Path.Combine(BackupDir(nx.Domain, id), rel);
                            Directory.CreateDirectory(Path.GetDirectoryName(bak));
                            File.Copy(dst, bak, true);
                            m.Backups.Add(rel);
                        }
                        File.Copy(src, dst, true);
                        if (!m.Files.Contains(rel, StringComparer.OrdinalIgnoreCase)) m.Files.Add(rel);
                    }
                }
                if (m.Files.Count == 0) throw new Exception("В архиве нет файлов");
                Save(m);
                return m;
            }
            finally { try { Directory.Delete(tmp, true); } catch { } }
        }

        public static void Uninstall(Game game, InstalledMod m)
        {
            var root = GameRoot(game);
            if (m.Enabled && root != null)
            {
                foreach (var rel in m.Files) { try { File.Delete(Path.Combine(root, rel)); } catch { } }
                foreach (var rel in m.Backups)   // вернуть оригиналы игры
                {
                    var bak = Path.Combine(BackupDir(m.Domain, m.Id), rel);
                    try { if (File.Exists(bak)) File.Copy(bak, Path.Combine(root, rel), true); } catch { }
                }
                CleanEmpty(root, m.Files, ModsRel(game, m.Domain));
            }
            foreach (var d in new[] { BackupDir(m.Domain, m.Id), DisabledDir(m.Domain, m.Id) }) { try { if (Directory.Exists(d)) Directory.Delete(d, true); } catch { } }
            try { File.Delete(Path.Combine(DbDir(m.Domain), m.Id + ".json")); } catch { }
        }

        /// Выключить: файлы мода убираются из игры (на хранение), оригиналы возвращаются. Включить — обратно.
        public static void SetEnabled(Game game, InstalledMod m, bool on)
        {
            if (m.Enabled == on) return;
            var root = GameRoot(game); var store = DisabledDir(m.Domain, m.Id);
            if (!on)
            {
                foreach (var rel in m.Files)
                {
                    var src = Path.Combine(root, rel); var dst = Path.Combine(store, rel);
                    if (!File.Exists(src)) continue;
                    Directory.CreateDirectory(Path.GetDirectoryName(dst)); if (File.Exists(dst)) File.Delete(dst); File.Move(src, dst);
                }
                foreach (var rel in m.Backups) { var bak = Path.Combine(BackupDir(m.Domain, m.Id), rel); if (File.Exists(bak)) File.Copy(bak, Path.Combine(root, rel), true); }
                CleanEmpty(root, m.Files, ModsRel(game, m.Domain));
            }
            else
            {
                foreach (var rel in m.Files)
                {
                    var src = Path.Combine(store, rel); var dst = Path.Combine(root, rel);
                    if (!File.Exists(src)) continue;
                    Directory.CreateDirectory(Path.GetDirectoryName(dst)); if (File.Exists(dst)) File.Delete(dst); File.Move(src, dst);
                }
                try { Directory.Delete(store, true); } catch { }
            }
            m.Enabled = on; Save(m);
        }

        /// Убрать опустевшие папки мода. Саму папку модов игры (и папки выше неё) не трогаем.
        static void CleanEmpty(string root, IEnumerable<string> files, string keep)
        {
            keep = (keep ?? "").TrimEnd('\\');
            foreach (var dir in files.Select(f => Path.GetDirectoryName(f)).Where(d => !string.IsNullOrEmpty(d)).Distinct().OrderByDescending(d => d.Length))
            {
                for (var d = dir; !string.IsNullOrEmpty(d); d = Path.GetDirectoryName(d))
                {
                    if (keep.Length > 0 && (string.Equals(d, keep, StringComparison.OrdinalIgnoreCase) || keep.StartsWith(d + "\\", StringComparison.OrdinalIgnoreCase))) break;
                    var full = Path.Combine(root, d);
                    try { if (Directory.Exists(full) && !Directory.EnumerateFileSystemEntries(full).Any()) Directory.Delete(full); else break; } catch { break; }
                }
            }
        }

        // ---------- ссылки «Mod Manager Download» (nxm://) ----------
        const string NxmKey = @"Software\Classes\nxm";
        public static string NxmHandler
        {
            get { using (var k = Registry.ClassesRoot.OpenSubKey(@"nxm\shell\open\command")) return k == null ? null : k.GetValue("") as string; }
        }
        public static bool NxmIsOurs { get { var h = NxmHandler; return h != null && h.IndexOf(Shortcut.ExePath, StringComparison.OrdinalIgnoreCase) >= 0; } }

        public static void RegisterNxm(bool on)
        {
            if (on)
            {
                using (var k = Registry.CurrentUser.CreateSubKey(NxmKey))
                {
                    k.SetValue("", "URL:NXM Protocol"); k.SetValue("URL Protocol", "");
                    using (var i = k.CreateSubKey("DefaultIcon")) i.SetValue("", "\"" + Shortcut.ExePath + "\",0");
                    using (var c = k.CreateSubKey(@"shell\open\command")) c.SetValue("", "\"" + Shortcut.ExePath + "\" --nxm \"%1\"");
                }
            }
            else if (NxmIsOurs) { try { Registry.CurrentUser.DeleteSubKeyTree(NxmKey, false); } catch { } }
        }

        public static string QueueFile { get { return Path.Combine(Store.Dir, "nxm-queue.txt"); } }
        public static void Enqueue(string url) { Directory.CreateDirectory(Store.Dir); File.AppendAllText(QueueFile, url + Environment.NewLine, Encoding.UTF8); }
        public static List<string> Dequeue()
        {
            try
            {
                if (!File.Exists(QueueFile)) return new List<string>();
                var l = File.ReadAllLines(QueueFile, Encoding.UTF8).Where(s => s.StartsWith("nxm://", StringComparison.OrdinalIgnoreCase)).ToList();
                File.Delete(QueueFile);
                return l;
            }
            catch { return new List<string>(); }
        }
    }
}
