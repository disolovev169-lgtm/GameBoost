// Gula Fast — плитки Steam: подмена обложек, баннеров, фонов и логотипов игр (папка userdata\<id>\config\grid) и подбор вариантов.
// Варианты собираются из официальных картинок самого Steam (магазин, скриншоты) и рисуются здесь же — никаких ключей и сторонних сервисов.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Net;
using System.Text;
using System.Text.RegularExpressions;

namespace GameBoost
{
    enum TileKind { Cover, Wide, Hero, Logo }

    class TileVariant
    {
        public string Label;
        public Func<Bitmap> Make;
    }

    static class TileArt
    {
        const string Cdn = "https://cdn.cloudflare.steamstatic.com/steam/apps/";

        public static string[] KindNames = { "Обложка", "Широкая", "Фон", "Логотип" };
        public static string[] KindHints = {
            "Вертикальная плитка в библиотеке (как на сетке игр)",
            "Широкая плитка: «Недавние игры» и большая сетка",
            "Большой фон наверху страницы игры",
            "Название игры поверх фона (прозрачный PNG)" };
        static readonly int[] W = { 600, 920, 1920, 1280 }, H = { 900, 430, 620, 720 };
        static readonly string[] Suffix = { "p", "", "_hero", "_logo" };

        public static int Width(TileKind k) { return W[(int)k]; }
        public static int Height(TileKind k) { return H[(int)k]; }

        // ---------- папка Steam ----------
        /// Папка grid того аккаунта Steam, который заходил последним (создаётся при необходимости).
        public static string GridDir(bool create)
        {
            var root = Steam.Root();
            if (root == null) return null;
            var ud = Path.Combine(root, "userdata");
            if (!Directory.Exists(ud)) return null;
            string best = null; DateTime bt = DateTime.MinValue;
            foreach (var d in Directory.GetDirectories(ud))
            {
                long id; if (!long.TryParse(Path.GetFileName(d), out id) || id <= 0) continue;
                var cfg = Path.Combine(d, "config");
                if (!Directory.Exists(cfg)) continue;
                var t = Directory.GetLastWriteTime(cfg);
                var lc = Path.Combine(cfg, "localconfig.vdf"); if (File.Exists(lc)) t = File.GetLastWriteTime(lc);
                if (t > bt) { bt = t; best = d; }
            }
            if (best == null) return null;
            var grid = Path.Combine(best, @"config\grid");
            if (create) Directory.CreateDirectory(grid);
            return grid;
        }

        public static string TargetFile(string appId, TileKind k) { var g = GridDir(false); return g == null ? null : Path.Combine(g, appId + Suffix[(int)k] + ".png"); }
        static string BackupDir { get { return Path.Combine(Store.Dir, "tiles-backup"); } }
        static string BackupFile(string appId, TileKind k) { return Path.Combine(BackupDir, appId + Suffix[(int)k] + ".png"); }
        static string MarkFile(string appId, TileKind k) { return Path.Combine(BackupDir, appId + Suffix[(int)k] + ".mark"); }

        /// Есть ли сейчас в Steam подмена, поставленная через Gula Fast.
        public static bool IsCustom(string appId, TileKind k) { return File.Exists(MarkFile(appId, k)); }

        /// Ставит картинку как плитку. Старую (если была своя) запоминает, чтобы вернуть.
        public static string Apply(string appId, TileKind k, Bitmap bmp)
        {
            var grid = GridDir(true);
            if (grid == null) return "Не нашёл папку Steam (userdata). Войдите в Steam хотя бы раз.";
            var file = Path.Combine(grid, appId + Suffix[(int)k] + ".png");
            Directory.CreateDirectory(BackupDir);
            if (!File.Exists(MarkFile(appId, k)))
            {
                if (File.Exists(file)) File.Copy(file, BackupFile(appId, k), true); else try { File.Delete(BackupFile(appId, k)); } catch { }
                File.WriteAllText(MarkFile(appId, k), "1");
            }
            // Steam сам подхватывает и .jpg с тем же именем — убираем, чтобы работала именно наша картинка
            foreach (var ext in new[] { ".jpg", ".jpeg" }) { var o = Path.ChangeExtension(file, ext); try { if (File.Exists(o)) File.Delete(o); } catch { } }
            bmp.Save(file, ImageFormat.Png);
            return null;
        }

        /// Возвращает плитку как было до Gula Fast.
        public static string Revert(string appId, TileKind k)
        {
            var file = TargetFile(appId, k);
            if (file == null) return "Не нашёл папку Steam.";
            try
            {
                if (File.Exists(BackupFile(appId, k))) File.Copy(BackupFile(appId, k), file, true);
                else if (File.Exists(file)) File.Delete(file);
                try { File.Delete(BackupFile(appId, k)); File.Delete(MarkFile(appId, k)); } catch { }
            }
            catch (Exception ex) { return ex.Message; }
            return null;
        }

        public static bool SteamRunning { get { return System.Diagnostics.Process.GetProcessesByName("steam").Length > 0; } }

        // ---------- загрузка исходников ----------
        static byte[] Get(string url)
        {
            try
            {
                var r = (HttpWebRequest)WebRequest.Create(url); r.Timeout = 12000; r.UserAgent = "GulaFast";
                using (var resp = (HttpWebResponse)r.GetResponse())
                using (var s = resp.GetResponseStream()) using (var m = new MemoryStream()) { s.CopyTo(m); return m.ToArray(); }
            }
            catch { return null; }
        }
        static Bitmap Img(string url) { var b = Get(url); if (b == null) return null; try { using (var m = new MemoryStream(b)) return new Bitmap(m); } catch { return null; } }

        /// Всё, что есть у Steam для игры: официальные картинки и скриншоты (может занять пару секунд).
        public class Sources
        {
            public string AppId, Name;
            public Bitmap Cover, Header, Capsule, Hero, Logo;
            public List<Bitmap> Shots = new List<Bitmap>();
        }

        public static Sources Load(Game g)
        {
            var s = new Sources { AppId = g.AppId, Name = g.Name };
            s.Cover = Img(Cdn + g.AppId + "/library_600x900_2x.jpg") ?? Img(Cdn + g.AppId + "/library_600x900.jpg");
            s.Header = Img(Cdn + g.AppId + "/header.jpg");
            s.Capsule = Img(Cdn + g.AppId + "/capsule_616x353.jpg");
            s.Hero = Img(Cdn + g.AppId + "/library_hero.jpg");
            s.Logo = Img(Cdn + g.AppId + "/logo.png");
            var j = Get("https://store.steampowered.com/api/appdetails?appids=" + g.AppId + "&l=russian");
            if (j != null)
            {
                var urls = new List<string>();
                foreach (Match m in Regex.Matches(Encoding.UTF8.GetString(j), "\"path_full\"\\s*:\\s*\"([^\"]+)\"")) urls.Add(m.Groups[1].Value.Replace("\\/", "/").Replace("\\u0026", "&"));
                foreach (var u in urls.Take(4)) { var b = Img(u); if (b != null) s.Shots.Add(b); }
            }
            return s;
        }

        // ---------- рисование ----------
        /// Заполнить прямоугольник картинкой «как обложку» (с обрезкой); fx/fy — на какую часть кадра смотрим.
        static Bitmap Cover(Bitmap src, int w, int h, float fx = 0.5f, float fy = 0.5f)
        {
            var bmp = new Bitmap(w, h, PixelFormat.Format32bppArgb);
            using (var g = Graphics.FromImage(bmp))
            {
                g.InterpolationMode = InterpolationMode.HighQualityBicubic; g.SmoothingMode = SmoothingMode.AntiAlias;
                float k = Math.Max((float)w / src.Width, (float)h / src.Height);
                float sw = w / k, sh = h / k, sx = (src.Width - sw) * fx, sy = (src.Height - sh) * fy;
                g.DrawImage(src, new RectangleF(0, 0, w, h), new RectangleF(sx, sy, sw, sh), GraphicsUnit.Pixel);
            }
            return bmp;
        }

        static Bitmap Blur(Bitmap src, int w, int h)
        {
            using (var small = new Bitmap(24, Math.Max(8, 24 * h / w)))
            {
                using (var g = Graphics.FromImage(small)) { g.InterpolationMode = InterpolationMode.HighQualityBilinear; g.DrawImage(src, 0, 0, small.Width, small.Height); }
                var bmp = new Bitmap(w, h, PixelFormat.Format32bppArgb);
                using (var g = Graphics.FromImage(bmp)) { g.InterpolationMode = InterpolationMode.HighQualityBicubic; g.DrawImage(small, new Rectangle(0, 0, w, h)); }
                return bmp;
            }
        }

        static void Shade(Graphics g, int w, int h, int top, int bottom)
        {
            using (var b = new LinearGradientBrush(new Rectangle(0, 0, w, h + 1), Color.FromArgb(top, 8, 10, 16), Color.FromArgb(bottom, 8, 10, 16), 90f)) g.FillRectangle(b, 0, 0, w, h);
        }

        static void Title(Graphics g, string text, RectangleF box, Color fill, Color outline, float maxSize, StringAlignment align = StringAlignment.Center, StringAlignment valign = StringAlignment.Center)
        {
            float size = maxSize;
            using (var sf = new StringFormat { Alignment = align, LineAlignment = valign, Trimming = StringTrimming.Word })
            {
                for (; size > 12; size -= 2)
                {
                    using (var f = new Font("Arial Black", size, FontStyle.Regular, GraphicsUnit.Pixel))
                    {
                        var m = g.MeasureString(text, f, (int)box.Width, sf);
                        if (m.Height <= box.Height && m.Width <= box.Width + 1) break;
                    }
                }
                using (var f = new Font("Arial Black", size, FontStyle.Regular, GraphicsUnit.Pixel))
                using (var p = new GraphicsPath())
                {
                    p.AddString(text, f.FontFamily, (int)f.Style, size, box, sf);
                    using (var pen = new Pen(outline, Math.Max(3, size / 9f)) { LineJoin = LineJoin.Round }) g.DrawPath(pen, p);
                    using (var b = new SolidBrush(fill)) g.FillPath(b, p);
                }
            }
        }

        static Bitmap New(int w, int h, Color? bg = null)
        {
            var b = new Bitmap(w, h, PixelFormat.Format32bppArgb);
            using (var g = Graphics.FromImage(b)) { g.SmoothingMode = SmoothingMode.AntiAlias; g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAlias; if (bg != null) g.Clear(bg.Value); }
            return b;
        }

        /// Картинка по умолчанию для заполнения фона: что есть у игры.
        static Bitmap Any(Sources s) { return s.Hero ?? s.Shots.FirstOrDefault() ?? s.Cover ?? s.Header ?? s.Capsule; }

        /// Рамка в цвет программы и название игры поверх затемнения.
        static Bitmap Styled(Bitmap art, string name, int w, int h, Color accent)
        {
            var bmp = Cover(art, w, h);
            using (var g = Graphics.FromImage(bmp))
            {
                g.SmoothingMode = SmoothingMode.AntiAlias; g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAlias;
                Shade(g, w, h, 0, 215);
                using (var pen = new Pen(accent, Math.Max(6, w / 90f))) g.DrawRectangle(pen, pen.Width / 2, pen.Width / 2, w - pen.Width, h - pen.Width);
                Title(g, name.ToUpperInvariant(), new RectangleF(w * 0.07f, h * 0.60f, w * 0.86f, h * 0.34f), Color.White, Color.FromArgb(200, 5, 6, 10), h * 0.16f);
            }
            return bmp;
        }

        public static List<TileVariant> Variants(Sources s, TileKind k)
        {
            var l = new List<TileVariant>(); int w = W[(int)k], h = H[(int)k];
            Color accent = Color.FromArgb(61, 220, 132);
            var any = Any(s);
            Action<string, Bitmap, float, float> crop = (label, src, fx, fy) => { if (src != null) l.Add(new TileVariant { Label = label, Make = () => Cover(src, w, h, fx, fy) }); };
            switch (k)
            {
                case TileKind.Cover:
                    crop("Официальная", s.Cover, 0.5f, 0.5f);
                    if (s.Header != null) l.Add(new TileVariant { Label = "Афиша на размытом фоне", Make = () =>
                    {
                        var bmp = Blur(s.Header, w, h);
                        using (var g = Graphics.FromImage(bmp))
                        {
                            g.InterpolationMode = InterpolationMode.HighQualityBicubic; Shade(g, w, h, 150, 190);
                            int ph = (int)(w * s.Header.Height / (double)s.Header.Width);
                            g.DrawImage(s.Header, 0, (h - ph) / 2, w, ph);
                        }
                        return bmp;
                    } });
                    for (int i = 0; i < s.Shots.Count && i < 3; i++) { int ii = i; crop("Кадр из игры " + (i + 1), s.Shots[ii], 0.5f, 0.5f); }
                    if (s.Hero != null) { crop("Фон-баннер, слева", s.Hero, 0.15f, 0.5f); crop("Фон-баннер, справа", s.Hero, 0.85f, 0.5f); }
                    if (any != null) l.Add(new TileVariant { Label = "С названием", Make = () => Styled(any, s.Name, w, h, accent) });
                    break;
                case TileKind.Wide:
                    crop("Официальная", s.Header, 0.5f, 0.5f);
                    crop("Капсула магазина", s.Capsule, 0.5f, 0.5f);
                    for (int i = 0; i < s.Shots.Count && i < 3; i++) { int ii = i; crop("Кадр из игры " + (i + 1), s.Shots[ii], 0.5f, 0.45f); }
                    crop("Фон-баннер", s.Hero, 0.5f, 0.5f);
                    if (any != null) l.Add(new TileVariant { Label = "С названием", Make = () => Styled(any, s.Name, w, h, accent) });
                    break;
                case TileKind.Hero:
                    crop("Официальный", s.Hero, 0.5f, 0.5f);
                    for (int i = 0; i < s.Shots.Count && i < 3; i++) { int ii = i; crop("Кадр из игры " + (i + 1), s.Shots[ii], 0.5f, 0.4f); }
                    if (s.Header != null) l.Add(new TileVariant { Label = "Размытая афиша", Make = () => { var b = Blur(s.Header, w, h); using (var g = Graphics.FromImage(b)) Shade(g, w, h, 90, 160); return b; } });
                    crop("Обложка, крупно", s.Cover, 0.5f, 0.35f);
                    break;
                default:
                    if (s.Logo != null) l.Add(new TileVariant { Label = "Официальный", Make = () => new Bitmap(s.Logo) });
                    string[] styles = { "Белый", "Зелёный", "Золотой" };
                    Color[] cols = { Color.White, Color.FromArgb(61, 220, 132), Color.FromArgb(255, 206, 84) };
                    for (int i = 0; i < 3; i++)
                    {
                        int ii = i;
                        l.Add(new TileVariant { Label = "Текст · " + styles[i], Make = () =>
                        {
                            var b = New(w, h);
                            using (var g = Graphics.FromImage(b)) Title(g, s.Name.ToUpperInvariant(), new RectangleF(40, 40, w - 80, h - 80), cols[ii], Color.FromArgb(230, 5, 6, 10), 150);
                            return b;
                        } });
                    }
                    break;
            }
            return l;
        }

        /// Своя картинка с диска, подогнанная под размер плитки (логотип — как есть, с прозрачностью).
        public static Bitmap FromFile(string path, TileKind k)
        {
            using (var m = new MemoryStream(File.ReadAllBytes(path)))
            using (var src = new Bitmap(m))
            {
                if (k == TileKind.Logo) return new Bitmap(src);
                return Cover(src, W[(int)k], H[(int)k]);
            }
        }
    }
}
