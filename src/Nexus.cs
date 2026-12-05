// GameBoost — клиент Nexus Mods.
//   • Просмотр (игры, моды, файлы) — публичный API v2 (GraphQL), ключ не нужен.
//   • Скачивание — API v1 с личным ключом пользователя (Premium — напрямую, бесплатный аккаунт — по ссылке
//     «Mod Manager Download» с сайта, как в Vortex / Mod Organizer).
// Ключ хранится только на этом компьютере, зашифрованным средствами Windows (DPAPI).
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Web.Script.Serialization;

namespace GameBoost
{
    public class NxGame { public int Id; public string Name = "", Domain = ""; }

    public class NxMod
    {
        public int ModId; public string Name = "", Author = "", Summary = "", Picture = "", Thumb = "", Version = "";
        public long Downloads, Endorsements; public DateTime Updated;
    }

    public class NxFile
    {
        public int FileId; public string Name = "", Version = "", Category = "", FileName = ""; public long Bytes; public DateTime Date;
        public bool Main { get { return Category == "MAIN"; } }
    }

    public class NxUser { public string Name = ""; public bool Premium; }

    static class Nexus
    {
        const string Gql = "https://api.nexusmods.com/v2/graphql";
        const string Rest = "https://api.nexusmods.com/v1/";
        static readonly JavaScriptSerializer Json = new JavaScriptSerializer { MaxJsonLength = int.MaxValue };

        static Nexus() { ServicePointManager.SecurityProtocol |= (SecurityProtocolType)3072; }   // TLS 1.2

        static string AppVersion { get { return System.Reflection.Assembly.GetExecutingAssembly().GetName().Version.ToString(3); } }

        static HttpWebRequest Req(string url, string method)
        {
            var r = (HttpWebRequest)WebRequest.Create(url);
            r.Method = method; r.Timeout = 20000; r.ReadWriteTimeout = 30000;
            r.UserAgent = "GameBoost/" + AppVersion;
            r.Headers["Application-Name"] = "GameBoost";
            r.Headers["Application-Version"] = AppVersion;
            r.AutomaticDecompression = DecompressionMethods.GZip | DecompressionMethods.Deflate;
            return r;
        }

        static string Read(HttpWebRequest r)
        {
            try
            {
                using (var resp = (HttpWebResponse)r.GetResponse())
                using (var sr = new StreamReader(resp.GetResponseStream(), Encoding.UTF8)) return sr.ReadToEnd();
            }
            catch (WebException ex)
            {
                var hr = ex.Response as HttpWebResponse;
                if (hr != null && (int)hr.StatusCode == 401) throw new Exception("Nexus не принял API-ключ — проверьте его в настройках вкладки «Моды»");
                if (hr != null && (int)hr.StatusCode == 403) throw new Exception("Nexus запретил скачивание: для прямого скачивания нужен Premium. Используйте кнопку «Mod Manager Download» на сайте");
                if (hr != null && (int)hr.StatusCode == 429) throw new Exception("Nexus временно ограничил запросы — попробуйте через несколько минут");
                throw new Exception("Нет связи с Nexus Mods: " + ex.Message);
            }
        }

        // ---------- JSON-помощники ----------
        static Dictionary<string, object> D(object o) { return o as Dictionary<string, object>; }
        static object[] A(object o) { return o as object[] ?? (o is System.Collections.ArrayList ? ((System.Collections.ArrayList)o).ToArray() : new object[0]); }
        static string S(Dictionary<string, object> d, string k) { object v; return d != null && d.TryGetValue(k, out v) && v != null ? Convert.ToString(v, System.Globalization.CultureInfo.InvariantCulture) : ""; }
        static long L(Dictionary<string, object> d, string k) { long n; return long.TryParse(S(d, k), out n) ? n : 0; }
        static string Q(string s) { return Json.Serialize(s ?? ""); }   // безопасная строка для запроса

        static Dictionary<string, object> GraphQL(string query)
        {
            var r = Req(Gql, "POST");
            r.ContentType = "application/json; charset=utf-8";
            var body = Encoding.UTF8.GetBytes(Json.Serialize(new Dictionary<string, object> { { "query", query } }));
            using (var s = r.GetRequestStream()) s.Write(body, 0, body.Length);
            var res = D(Json.DeserializeObject(Read(r)));
            object errs;
            if (res != null && res.TryGetValue("errors", out errs) && A(errs).Length > 0) throw new Exception("Nexus: " + S(D(A(errs)[0]), "message"));
            return D(res["data"]);
        }

        // ---------- игры ----------
        public static List<NxGame> FindGames(string name)
        {
            var data = GraphQL("query { games(filter:{name:{value:" + Q(name) + ", op:WILDCARD}}) { nodes { id name domainName } } }");
            return A(D(data["games"])["nodes"]).Select(n => D(n)).Select(n => new NxGame { Id = (int)L(n, "id"), Name = S(n, "name"), Domain = S(n, "domainName") }).ToList();
        }

        public static NxGame GameByDomain(string domain)
        {
            var data = GraphQL("query { game(domainName:" + Q(domain) + ") { id name domainName } }");
            var g = D(data["game"]);
            return g == null ? null : new NxGame { Id = (int)L(g, "id"), Name = S(g, "name"), Domain = S(g, "domainName") };
        }

        /// Ссылка вида https://www.nexusmods.com/kingdomcomedeliverance/mods/1 → домен игры
        public static string DomainFromUrl(string url)
        {
            var m = System.Text.RegularExpressions.Regex.Match(url ?? "", @"nexusmods\.com/(?!games\b|users\b|news\b)([a-z0-9]+)", System.Text.RegularExpressions.RegexOptions.IgnoreCase);
            return m.Success ? m.Groups[1].Value.ToLower() : null;
        }

        // ---------- моды ----------
        /// sort: endorsements | downloads | createdAt | updatedAt
        public static List<NxMod> Mods(string domain, string sort, string search, int offset, int count, out int total)
        {
            var filter = "gameDomainName:{value:" + Q(domain) + "}, adultContent:{value:false}";
            if (!string.IsNullOrWhiteSpace(search)) filter += ", name:{value:" + Q(search.Trim()) + ", op:WILDCARD}";
            var data = GraphQL("query { mods(filter:{" + filter + "}, sort:{" + sort + ":{direction:DESC}}, offset:" + offset + ", count:" + count +
                ") { totalCount nodes { modId name author summary endorsements downloads pictureUrl thumbnailUrl version updatedAt } } }");
            var mods = D(data["mods"]);
            total = (int)L(mods, "totalCount");
            return A(mods["nodes"]).Select(x => D(x)).Select(n =>
            {
                DateTime up; DateTime.TryParse(S(n, "updatedAt"), out up);
                return new NxMod
                {
                    ModId = (int)L(n, "modId"), Name = S(n, "name"), Author = S(n, "author"), Summary = System.Net.WebUtility.HtmlDecode(S(n, "summary")),
                    Picture = S(n, "pictureUrl"), Thumb = S(n, "thumbnailUrl"), Version = S(n, "version"),
                    Downloads = L(n, "downloads"), Endorsements = L(n, "endorsements"), Updated = up
                };
            }).ToList();
        }

        public static List<NxFile> Files(int gameId, int modId)
        {
            var data = GraphQL("query { modFiles(modId:" + modId + ", gameId:" + gameId + ") { fileId name version category sizeInBytes uri date } }");
            return A(data["modFiles"]).Select(x => D(x)).Select(n => new NxFile
            {
                FileId = (int)L(n, "fileId"), Name = S(n, "name"), Version = S(n, "version"), Category = S(n, "category"), FileName = S(n, "uri"),
                Bytes = L(n, "sizeInBytes"), Date = new DateTime(1970, 1, 1, 0, 0, 0, DateTimeKind.Utc).AddSeconds(L(n, "date")).ToLocalTime()
            }).Where(f => f.Category == "MAIN" || f.Category == "OPTIONAL" || f.Category == "UPDATE" || f.Category == "MISCELLANEOUS")
              .OrderBy(f => f.Main ? 0 : 1).ThenByDescending(f => f.Date).ToList();
        }

        public static string ModName(int gameId, int modId)
        {
            var m = D(GraphQL("query { mod(modId:" + modId + ", gameId:" + gameId + ") { name } }")["mod"]);
            return m == null ? null : S(m, "name");
        }

        public static string ModUrl(string domain, int modId, bool files)
        {
            return "https://www.nexusmods.com/" + domain + "/mods/" + modId + (files ? "?tab=files" : "");
        }

        // ---------- ключ и аккаунт ----------
        static string KeyFile { get { return Path.Combine(Store.Dir, "nexus.key"); } }

        public static string ApiKey
        {
            get
            {
                try
                {
                    if (!File.Exists(KeyFile)) return null;
                    return Encoding.UTF8.GetString(ProtectedData.Unprotect(File.ReadAllBytes(KeyFile), null, DataProtectionScope.CurrentUser));
                }
                catch { return null; }
            }
            set
            {
                Directory.CreateDirectory(Store.Dir);
                if (string.IsNullOrWhiteSpace(value)) { try { File.Delete(KeyFile); } catch { } return; }
                File.WriteAllBytes(KeyFile, ProtectedData.Protect(Encoding.UTF8.GetBytes(value.Trim()), null, DataProtectionScope.CurrentUser));
            }
        }

        static HttpWebRequest Auth(string url)
        {
            var key = ApiKey;
            if (string.IsNullOrEmpty(key)) throw new Exception("Для скачивания нужен API-ключ Nexus — добавьте его во вкладке «Моды»");
            var r = Req(url, "GET");
            r.Headers["apikey"] = key;
            r.Accept = "application/json";
            return r;
        }

        public static NxUser Validate()
        {
            var d = D(Json.DeserializeObject(Read(Auth(Rest + "users/validate.json"))));
            return new NxUser { Name = S(d, "name"), Premium = S(d, "is_premium").ToLower() == "true" };
        }

        /// Прямая ссылка на файл. key/expires — из ссылки nxm:// (бесплатный аккаунт), без них — только Premium.
        public static string DownloadLink(string domain, int modId, int fileId, string key, string expires)
        {
            var url = Rest + "games/" + domain + "/mods/" + modId + "/files/" + fileId + "/download_link.json";
            if (!string.IsNullOrEmpty(key)) url += "?key=" + Uri.EscapeDataString(key) + "&expires=" + Uri.EscapeDataString(expires ?? "");
            var arr = A(Json.DeserializeObject(Read(Auth(url))));
            if (arr.Length == 0) throw new Exception("Nexus не дал ссылку на файл");
            return S(D(arr[0]), "URI");
        }

        /// Скачать файл в кэш. progress(0..1).
        public static string Download(string uri, string domain, string fileName, Action<double> progress)
        {
            var dir = Path.Combine(Store.Dir, "mods", "downloads", domain);
            Directory.CreateDirectory(dir);
            var name = string.Join("_", (string.IsNullOrEmpty(fileName) ? Path.GetFileName(new Uri(uri).AbsolutePath) : fileName).Split(Path.GetInvalidFileNameChars()));
            var path = Path.Combine(dir, name);
            var tmp = path + ".part";
            var r = Req(uri, "GET"); r.Timeout = 60000;
            using (var resp = (HttpWebResponse)r.GetResponse())
            using (var src = resp.GetResponseStream())
            using (var dst = File.Create(tmp))
            {
                long total = resp.ContentLength, done = 0; var buf = new byte[81920]; int n; var last = DateTime.MinValue;
                while ((n = src.Read(buf, 0, buf.Length)) > 0)
                {
                    dst.Write(buf, 0, n); done += n;
                    if (total > 0 && progress != null && (DateTime.Now - last).TotalMilliseconds > 150) { progress((double)done / total); last = DateTime.Now; }
                }
            }
            if (File.Exists(path)) File.Delete(path);
            File.Move(tmp, path);
            if (progress != null) progress(1);
            return path;
        }

        /// nxm://kingdomcomedeliverance/mods/1/files/5?key=..&expires=..&user_id=..
        public class NxmLink { public string Domain; public int ModId, FileId; public string Key, Expires; }

        public static NxmLink ParseNxm(string url)
        {
            var m = System.Text.RegularExpressions.Regex.Match(url ?? "", @"^nxm://([a-z0-9]+)/mods/(\d+)/files/(\d+)\??(.*)$", System.Text.RegularExpressions.RegexOptions.IgnoreCase);
            if (!m.Success) return null;
            var q = m.Groups[4].Value.Split('&').Select(p => p.Split(new[] { '=' }, 2)).Where(p => p.Length == 2)
                .ToDictionary(p => p[0].ToLower(), p => Uri.UnescapeDataString(p[1]));
            string k, e; q.TryGetValue("key", out k); q.TryGetValue("expires", out e);
            return new NxmLink { Domain = m.Groups[1].Value.ToLower(), ModId = int.Parse(m.Groups[2].Value), FileId = int.Parse(m.Groups[3].Value), Key = k, Expires = e };
        }
    }
}
