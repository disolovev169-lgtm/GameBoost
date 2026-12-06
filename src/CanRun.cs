// Gula Fast — «Пойдёт игра»: потянет ли этот ПК установленную игру.
// Источник — technical.city (раздел «Пойдет ли игра»): та же проверка, что на сайте, когда выбираешь своё железо.
// На сайт уходят только модели процессора и видеокарты и объём памяти. Запросы — по одной игре, с паузой,
// результат хранится 7 дней. Игры, которой нет на сайте, сравниваются по требованиям из Steam — приблизительно.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Text;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;

namespace GameBoost
{
    class GameVerdict
    {
        public string Game, SiteName, Url, Source;        // Source: "tc" — technical.city, "steam" — требования из Steam (приблизительно)
        public int Gpu = -1, Cpu = -1, Ram = -1;           // 2 — рекомендуемые, 1 — минимальные, 0 — не хватает, -1 — неизвестно
        public string GpuText, CpuText;
        public string MinGpu, MinCpu, MinRam, MinDisk, RecGpu, RecCpu, RecRam, RecDisk;
        public List<string[]> Fps = new List<string[]>();   // «низкие / 1080p», «60−65»
        public List<string> Candidates = new List<string>();// игра не определилась однозначно — варианты с сайта
        public string Error;
        public long When;
        public int Overall
        {
            get
            {
                var k = new[] { Gpu, Cpu, Ram }.Where(x => x >= 0).ToList();
                return k.Count == 0 ? -1 : k.Min();
            }
        }
    }

    class HwChoice { public string Id, Label; }

    static class CanRun
    {
        const string Site = "https://technical.city";
        static readonly JavaScriptSerializer Json = new JavaScriptSerializer { MaxJsonLength = 8 * 1024 * 1024 };
        static string CacheFile { get { return Path.Combine(Store.Dir, "canrun.json"); } }
        static readonly object lk = new object();

        static CanRun() { ServicePointManager.SecurityProtocol |= (SecurityProtocolType)3072; }   // TLS 1.2

        // ---------- кэш ----------
        class CacheData
        {
            public Dictionary<string, GameVerdict> Games = new Dictionary<string, GameVerdict>();
            public Dictionary<string, string> Picks = new Dictionary<string, string>();   // наша игра → название на сайте (выбрано вручную)
            public HwChoice Gpu, Cpu;                                                       // железо на сайте (найдено или выбрано вручную)
            public string HwKey;                                                            // для какого железа найдено (сменилось — ищем заново)
        }
        static CacheData cache;
        static CacheData C
        {
            get
            {
                if (cache != null) return cache;
                try { if (File.Exists(CacheFile)) cache = Json.Deserialize<CacheData>(File.ReadAllText(CacheFile, Encoding.UTF8)); } catch { }
                return cache ?? (cache = new CacheData());
            }
        }
        static void Save() { try { lock (lk) File.WriteAllText(CacheFile, Json.Serialize(C), Encoding.UTF8); } catch { } }

        // ---------- запросы к сайту: по одному, не чаще раза в 1,2 с ----------
        static DateTime last = DateTime.MinValue;
        static string Http(string url, string post = null)
        {
            lock (lk)
            {
                var wait = 1200 - (DateTime.Now - last).TotalMilliseconds;
                if (wait > 0) System.Threading.Thread.Sleep((int)wait);
                try
                {
                    var r = (HttpWebRequest)WebRequest.Create(url);
                    r.Timeout = 15000; r.ReadWriteTimeout = 20000;
                    r.UserAgent = "Mozilla/5.0 (Windows NT 10.0; Win64; x64) GulaFast/" + System.Reflection.Assembly.GetExecutingAssembly().GetName().Version.ToString(2) + " (+https://github.com/disolovev169-lgtm/GulaFast)";
                    r.AutomaticDecompression = DecompressionMethods.GZip | DecompressionMethods.Deflate;
                    if (post != null)
                    {
                        r.Method = "POST"; r.ContentType = "application/x-www-form-urlencoded; charset=UTF-8";
                        var b = Encoding.UTF8.GetBytes(post); r.ContentLength = b.Length;
                        using (var s = r.GetRequestStream()) s.Write(b, 0, b.Length);
                    }
                    using (var resp = r.GetResponse())
                    using (var sr = new StreamReader(resp.GetResponseStream(), Encoding.UTF8)) return sr.ReadToEnd();
                }
                finally { last = DateTime.Now; }
            }
        }
        static string Enc(string s) { return Uri.EscapeDataString(s ?? ""); }

        static List<HwChoice> Select2(string type, string query, int limit = 8)
        {
            var txt = Http(Site + "/ru/select2?json=1&type=" + type + "&query=" + Enc(query) + "&limit=" + limit);
            var res = new List<HwChoice>();
            try
            {
                foreach (Dictionary<string, object> o in (object[])Json.DeserializeObject(txt))
                    res.Add(new HwChoice { Id = Convert.ToString(o["id"]), Label = WebUtility.HtmlDecode(Convert.ToString(o["label"])) });
            }
            catch { }
            return res;
        }

        static string Norm(string s) { return Regex.Replace((s ?? "").ToLowerInvariant().Replace("ё", "е"), @"[^a-z0-9а-я]+", " ").Trim(); }
        static HashSet<string> Words(string s) { return new HashSet<string>(Norm(s).Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries)); }
        static double Similar(string a, string b)
        {
            if (Norm(a) == Norm(b)) return 2;
            var x = Words(a); var y = Words(b);
            if (x.Count == 0 || y.Count == 0) return 0;
            int both = x.Intersect(y).Count();
            // похожесть + насколько полно вариант с сайта покрывает слова нашего названия (b)
            // («Dying Light 2: Reloaded Edition» → «Dying Light 2 Stay Human: Reloaded Edition», а не просто «Dying Light 2»)
            return (double)both / x.Union(y).Count() + 0.5 * both / y.Count;
        }

        // ---------- железо на сайте ----------
        public static HwChoice SiteGpu { get { return C.Gpu; } }
        public static HwChoice SiteCpu { get { return C.Cpu; } }

        /// Найти своё железо на сайте (один раз; при смене железа — заново). Ручной выбор не перезаписывается.
        public static void ResolveHardware(HwInfo h)
        {
            string key = h.Cpu + "|" + h.Gpu;
            if (C.HwKey == key && C.Gpu != null && C.Cpu != null) return;
            C.Gpu = BestGpu(h); C.Cpu = BestCpu(h); C.HwKey = key;
            C.Games.Clear();   // вердикты считались для другого железа
            Save();
        }

        static string GpuQuery(string gpu) { return Regex.Replace(gpu, @"\s*Laptop GPU\s*$|\s*Laptop\s*$", " Mobile", RegexOptions.IgnoreCase).Trim(); }

        public static List<HwChoice> GpuOptions(HwInfo h) { return Select2("video", Regex.Replace(GpuQuery(h.Gpu), @"\s*Mobile$", ""), 12); }
        public static List<HwChoice> CpuOptions(HwInfo h) { return Select2("processor", h.Cpu, 12); }

        static HwChoice BestGpu(HwInfo h)
        {
            if (string.IsNullOrEmpty(h.Gpu)) return null;
            var q = GpuQuery(h.Gpu);
            var list = Select2("video", q);
            if (list.Count == 0) list = Select2("video", Regex.Replace(q, @"\s*Mobile$", ""));
            bool mobile = h.Laptop || q.EndsWith("Mobile");
            return list.OrderByDescending(c => Similar(c.Label, q) + (mobile == c.Label.Contains("Mobile") ? 0.5 : 0)).FirstOrDefault();
        }
        static HwChoice BestCpu(HwInfo h)
        {
            if (string.IsNullOrEmpty(h.Cpu)) return null;
            return Select2("processor", h.Cpu).OrderByDescending(c => Similar(c.Label, h.Cpu)).FirstOrDefault();
        }

        public static void PickGpu(HwChoice c) { C.Gpu = c; C.Games.Clear(); Save(); }
        public static void PickCpu(HwChoice c) { C.Cpu = c; C.Games.Clear(); Save(); }

        // ---------- игра на сайте ----------
        static readonly Regex Junk = new Regex(@"[®™©]|\b(Definitive|Complete|Deluxe|Ultimate|Gold|Enhanced|Reloaded|Remastered|Anniversary|Director'?s Cut|GOTY|Game of the Year)\b.*$|\bEdition\b", RegexOptions.IgnoreCase);

        /// Название на сайте или null; candidates — варианты, если однозначно не нашлось.
        static string MatchGame(string name, out List<string> candidates)
        {
            candidates = new List<string>();
            string pick;
            if (C.Picks.TryGetValue(name, out pick)) return pick;
            var clean = Regex.Replace(name.Replace("﻿", ""), @"[®™©]", "").Trim();
            var queries = new List<string> { clean };
            var noEd = Junk.Replace(clean, "").Trim(' ', ':', '-');
            if (noEd != clean && noEd.Length > 1) queries.Add(noEd);
            var colon = clean.Split(':')[0].Trim();
            if (colon != clean && colon.Length > 1 && !queries.Contains(colon)) queries.Add(colon);
            var all = new List<string>();
            foreach (var q in queries)
            {
                foreach (var c in Select2("games", q, 15)) if (!all.Contains(c.Label)) all.Add(c.Label);
                var exact = all.FirstOrDefault(l => Norm(l) == Norm(clean));
                if (exact != null) return exact;
                if (all.Count > 0 && q == queries[queries.Count - 1]) break;
            }
            if (all.Count == 0) return null;
            var ranked = all.Select(l => new { L = l, S = Similar(l, clean) }).OrderByDescending(x => x.S).ToList();
            candidates = ranked.Take(12).Select(x => x.L).ToList();
            // уверенно: лучшее совпадение заметно впереди второго
            if (ranked[0].S >= 0.8 && (ranked.Count == 1 || ranked[0].S - ranked[1].S >= 0.15)) return ranked[0].L;
            return null;
        }

        /// Поиск любой игры на сайте (для строки поиска во вкладке).
        public static List<string> SearchGames(string query) { return Select2("games", query, 10).Select(c => c.Label).ToList(); }

        public static void PickGame(string ourName, string siteName) { C.Picks[ourName] = siteName; C.Games.Remove(ourName); Save(); }
        /// «Проверить заново»: забыть вердикты (ручной выбор игр и железа сохраняется).
        public static void ClearVerdicts() { C.Games.Clear(); Save(); }

        public static string Slug(string siteName) { return Regex.Replace(Regex.Replace(siteName.ToLowerInvariant(), @"['’]", ""), @"[^a-z0-9]+", "-").Trim('-'); }

        /// Сохранённый результат (если он свежий), иначе null.
        public static GameVerdict Cached(Game g)
        {
            GameVerdict v;
            return C.Games.TryGetValue(g.Name, out v) && (DateTime.Now - new DateTime(v.When)).TotalDays < 7 ? v : null;
        }

        /// Проверить игру (сеть; вызывать в фоне).
        public static GameVerdict Check(Game g, HwInfo h)
        {
            var v = new GameVerdict { Game = g.Name, When = DateTime.Now.Ticks };
            try
            {
                ResolveHardware(h);
                List<string> cand;
                var site = MatchGame(g.Name, out cand);
                if (site == null)
                {
                    v.Candidates = cand;
                    if (!SteamFallback(g, h, v) && cand.Count == 0) v.Error = "игры нет на technical.city и в Steam";
                }
                else
                {
                    v.SiteName = site; v.Source = "tc"; v.Url = Site + "/ru/system-requirements/" + Slug(site);
                    var post = "game=" + Enc(site) + "&video=" + Enc(C.Gpu != null ? C.Gpu.Id : "") + "&cpu=" + Enc(C.Cpu != null ? C.Cpu.Id : "") +
                               "&memory=" + h.RamGb + "&memory_max=256&changed_field=&parent_uri=" + Enc("/ru/system-requirements/" + Slug(site));
                    Parse(Http(Site + "/ru/game_info", post), h, v);
                }
            }
            catch (WebException ex) { v.Error = ex.Response == null ? "нет связи с сайтом — проверьте интернет" : "сайт ответил ошибкой (" + (int)((HttpWebResponse)ex.Response).StatusCode + ")"; }
            catch (Exception ex) { v.Error = ex.Message; }
            if (v.Error == null || v.Candidates.Count > 0) { lock (lk) C.Games[g.Name] = v; Save(); }
            return v;
        }

        static string Text(string html) { return WebUtility.HtmlDecode(Regex.Replace(Regex.Replace(html, @"<[^>]+>", " "), @"\s+", " ")).Trim(); }

        static void Parse(string html, HwInfo h, GameVerdict v)
        {
            // официальные требования
            foreach (Match m in Regex.Matches(html, @"<dl class=""req_(min|rec)"">\s*<dt>(.*?)</dt>\s*<dd>(.*?)</dd>", RegexOptions.Singleline))
            {
                bool min = m.Groups[1].Value == "min";
                string label = Text(m.Groups[2].Value).ToLowerInvariant(), val = Text(m.Groups[3].Value);
                if (label.StartsWith("видеокарт")) { if (min) v.MinGpu = val; else v.RecGpu = val; }
                else if (label.StartsWith("процессор")) { if (min) v.MinCpu = val; else v.RecCpu = val; }
                else if (label.StartsWith("оперативн")) { if (min) v.MinRam = val; else v.RecRam = val; }
                else if (label.StartsWith("жестк") || label.StartsWith("диск") || label.StartsWith("место")) { if (min) v.MinDisk = val; else v.RecDisk = val; }
            }
            bool hasRec = v.RecGpu != null || v.RecCpu != null;
            // вердикты сайта для этого железа
            foreach (Match m in Regex.Matches(html, @"<p>([^<]*Ваш[^<]*)</p>"))
            {
                var s = WebUtility.HtmlDecode(m.Groups[1].Value);
                if (s.Contains("Ваша видеокарта")) { v.GpuText = s; v.Gpu = Level(s, hasRec); }
                else if (s.Contains("Ваш процессор")) { v.CpuText = s; v.Cpu = Level(s, hasRec); }
            }
            // прогноз FPS для этой видеокарты
            foreach (Match m in Regex.Matches(html, @"fps_quality_resolution"">(.*?)</div>\s*<div class=""fps_value"">(.*?)</div>", RegexOptions.Singleline))
                v.Fps.Add(new[] { Text(m.Groups[1].Value), Text(m.Groups[2].Value).Replace("−", "–") });
            v.Ram = RamLevel(h.RamGb, v.MinRam, v.RecRam);
            if (v.Gpu < 0 && v.Cpu < 0 && v.MinGpu == null) v.Error = "сайт не прислал данных по игре";
        }

        static int Level(string s, bool hasRec)
        {
            s = s.ToLowerInvariant();
            if (Regex.IsMatch(s, @"не (сможет|может) (запуст|запуск)")) return 0;
            if (s.Contains("рекомендуем") && !s.Contains("но не")) return 2;
            if (s.Contains("минимальн")) return hasRec ? 1 : 2;
            return -1;
        }

        static int Gb(string s)
        {
            var m = Regex.Match(s ?? "", @"(\d+(?:[.,]\d+)?)\s*(GB|ГБ|Гб|MB|МБ)", RegexOptions.IgnoreCase);
            if (!m.Success) return -1;
            double n = double.Parse(m.Groups[1].Value.Replace(',', '.'), System.Globalization.CultureInfo.InvariantCulture);
            return m.Groups[2].Value.ToUpperInvariant().StartsWith("M") || m.Groups[2].Value.StartsWith("М") ? (int)Math.Ceiling(n / 1024) : (int)Math.Ceiling(n);
        }
        static int RamLevel(int have, string min, string rec)
        {
            int mi = Gb(min), re = Gb(rec);
            if (mi < 0 && re < 0) return -1;
            if (re > 0 && have >= re) return 2;
            if (mi > 0 && have < mi) return 0;
            return re > 0 ? 1 : 2;
        }

        // ---------- запасной путь: требования из Steam (сравнение приблизительное) ----------
        static bool SteamFallback(Game g, HwInfo h, GameVerdict v)
        {
            if (string.IsNullOrEmpty(g.AppId)) return false;
            string txt;
            try
            {
                var r = (HttpWebRequest)WebRequest.Create("https://store.steampowered.com/api/appdetails?appids=" + g.AppId + "&l=russian&cc=ru");
                r.Timeout = 12000; r.UserAgent = "GulaFast";
                r.AutomaticDecompression = DecompressionMethods.GZip | DecompressionMethods.Deflate;
                using (var resp = r.GetResponse()) using (var sr = new StreamReader(resp.GetResponseStream(), Encoding.UTF8)) txt = sr.ReadToEnd();
            }
            catch { return false; }
            var root = Json.DeserializeObject(txt) as Dictionary<string, object>;
            object node; if (root == null || !root.TryGetValue(g.AppId, out node)) return false;
            var data = ((Dictionary<string, object>)node).ContainsKey("data") ? ((Dictionary<string, object>)node)["data"] as Dictionary<string, object> : null;
            object reqO; if (data == null || !data.TryGetValue("pc_requirements", out reqO)) return false;
            var req = reqO as Dictionary<string, object>; if (req == null) return false;
            Func<string, string, string> field = (html, key) =>
            {
                var m = Regex.Match(html ?? "", @"<strong>\s*" + key + @"[^<]*</strong>\s*(.*?)(<br|</li|$)", RegexOptions.IgnoreCase | RegexOptions.Singleline);
                return m.Success ? Text(m.Groups[1].Value) : null;
            };
            object o;
            string min = req.TryGetValue("minimum", out o) ? o as string : null, rec = req.TryGetValue("recommended", out o) ? o as string : null;
            if (min == null && rec == null) return false;
            v.Source = "steam"; v.Url = "https://store.steampowered.com/app/" + g.AppId;
            v.MinCpu = field(min, "(Процессор|Processor)"); v.MinGpu = field(min, "(Видеокарта|Graphics)"); v.MinRam = field(min, "(Оперативная память|Memory)"); v.MinDisk = field(min, "(Место на диске|Storage|Hard)");
            v.RecCpu = field(rec, "(Процессор|Processor)"); v.RecGpu = field(rec, "(Видеокарта|Graphics)"); v.RecRam = field(rec, "(Оперативная память|Memory)"); v.RecDisk = field(rec, "(Место на диске|Storage|Hard)");
            v.Ram = RamLevel(h.RamGb, v.MinRam, v.RecRam);
            return true;
        }
    }
}
