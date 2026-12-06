// Gula Fast — звук нажатий на кнопки. Короткий «щелчок» синтезируется в памяти (без файлов), громкость — из «Настроек».
using System;
using System.IO;
using System.Media;
using System.Windows;
using System.Windows.Controls.Primitives;

namespace GameBoost
{
    static class Sounds
    {
        static byte[] cache; static int cacheVol = -1;
        static readonly System.Threading.AutoResetEvent signal = new System.Threading.AutoResetEvent(false);
        static System.Threading.Thread worker;
        static int clicks;
        /// Сменили стиль или громкость — собрать звук заново.
        public static void Reload() { cache = null; cacheVol = -1; }

        public static bool On { get { return AppSettings.Get("sound", "1") == "1"; } }
        public static int Volume { get { return Math.Max(0, Math.Min(100, AppSettings.GetInt("volume", 70))); } }

        /// Включить звук нажатий во всём окне (кнопки, переключатели, вкладки). Только для главного окна программы.
        public static void Hook()
        {
            EventManager.RegisterClassHandler(typeof(ButtonBase), ButtonBase.ClickEvent, new RoutedEventHandler((s, e) => Click()), true);
            Log("hook установлен");
        }

        /// Щелчок. Играет в отдельном потоке (PlaySync) — окно не подвисает, а звук не обрывается.
        public static void Click()
        {
            clicks++;
            if (!On) return;
            if (worker == null)
            {
                worker = new System.Threading.Thread(() =>
                {
                    while (true)
                    {
                        signal.WaitOne();
                        try
                        {
                            int vol = Volume; if (vol == 0) continue;
                            if (cache == null || cacheVol != vol) { cache = Wave(vol / 100.0); cacheVol = vol; }
                            using (var sp = new SoundPlayer(new MemoryStream(cache))) { sp.Load(); sp.PlaySync(); }
                        }
                        catch (Exception ex) { Log("ошибка воспроизведения: " + ex.Message); }
                    }
                }) { IsBackground = true, Name = "sound" };
                worker.Start();
            }
            signal.Set();
            if (clicks <= 3) Log("нажатие " + clicks + ", громкость " + Volume);
        }

        static void Log(string s) { try { File.AppendAllText(Path.Combine(Store.Dir, "sound.log"), DateTime.Now.ToString("HH:mm:ss") + "  " + s + Environment.NewLine); } catch { } }

        /// Проверка: играет ли звук (результат в sound.log).
        public static int Test()
        {
            var sb = new System.Text.StringBuilder();
            sb.AppendLine("sound=" + AppSettings.Get("sound", "1") + " volume=" + Volume + " on=" + On);
            try
            {
                var wav = Wave(1.0); sb.AppendLine("wav " + wav.Length + " байт");
                using (var sp = new SoundPlayer(new MemoryStream(wav))) { sp.Load(); sp.PlaySync(); }
                sb.AppendLine("PlaySync ок");
            }
            catch (Exception ex) { sb.AppendLine("ОШИБКА " + ex); }
            File.WriteAllText(Path.Combine(Store.Dir, "sound.log"), sb.ToString());
            return 0;
        }

        /// Стиль звука из настроек (1 — «Мягкая капля», 2 — «Глубокий космос», 3 — «Тёплое стекло»).
        public static int Style { get { return Math.Max(1, Math.Min(3, AppSettings.GetInt("soundstyle", 1))); } }
        public static string[] StyleNames = { "Мягкая капля", "Глубокий космос", "Тёплое стекло" };

        /// 16 бит, моно, 44,1 кГц. Все варианты — без высоких частот и резкой атаки: чистый тёплый тон, медленное нарастание,
        /// плавное затухание и тихое эхо; всё пропущено через мягкий фильтр, чтобы не было «звона».
        public static byte[] Wave(double vol, int style = 0)
        {
            if (style == 0) style = Style;
            const int rate = 44100; int n = rate * 520 / 1000;
            double f0, f1, o2, o3, attack, decay, echo1, echo2, lp; int dry;
            switch (style)
            {
                case 2: f0 = 196; f1 = 247; o2 = 0.30; o3 = 0.10; attack = 0.055; decay = 3.6; echo1 = 0.32; echo2 = 0.20; lp = 0.07; dry = rate * 330 / 1000; break;   // низкий, гудящий
                case 3: f0 = 392; f1 = 523; o2 = 0.18; o3 = 0.06; attack = 0.030; decay = 4.6; echo1 = 0.26; echo2 = 0.14; lp = 0.10; dry = rate * 240 / 1000; break;   // чуть выше, «стеклянный»
                default: f0 = 294; f1 = 349; o2 = 0.22; o3 = 0.0; attack = 0.040; decay = 4.2; echo1 = 0.24; echo2 = 0.12; lp = 0.08; dry = rate * 260 / 1000; break;   // мягкая капля
            }
            var mix = new double[n]; double ph = 0, ph2 = 0, ph3 = 0;
            for (int i = 0; i < dry; i++)
            {
                double t = (double)i / dry;
                double f = f0 + (f1 - f0) * (1 - Math.Exp(-t * 6));                  // тон плавно поднимается на малую терцию/кварту
                ph += 2 * Math.PI * f / rate; ph2 += 2 * Math.PI * f * 2 / rate; ph3 += 2 * Math.PI * f * 3 / rate;
                double env = Math.Min(1, i / (rate * attack)); env = env * env * (3 - 2 * env);   // плавное нарастание (сглаженная ступень)
                env *= Math.Exp(-t * decay);
                mix[i] = (Math.Sin(ph) + Math.Sin(ph2) * o2 + Math.Sin(ph3) * o3) * env;
            }
            var outp = new double[n]; double lpv = 0;
            int d1 = rate * 110 / 1000, d2 = rate * 220 / 1000;
            for (int i = 0; i < n; i++)
            {
                double v = mix[i] + (i >= d1 ? mix[i - d1] * echo1 : 0) + (i >= d2 ? mix[i - d2] * echo2 : 0);
                lpv += lp * (v - lpv) * 2.2;                                          // мягкий фильтр высоких частот
                outp[i] = lpv;
            }
            double peak = 0; for (int i = 0; i < n; i++) peak = Math.Max(peak, Math.Abs(outp[i]));
            double g = peak > 0 ? 0.42 * vol / peak : 0;                              // пик ~42% при громкости 100%
            var ms = new MemoryStream(); var w = new BinaryWriter(ms);
            w.Write(0x46464952); w.Write(36 + n * 2); w.Write(0x45564157); w.Write(0x20746D66); w.Write(16);
            w.Write((short)1); w.Write((short)1); w.Write(rate); w.Write(rate * 2); w.Write((short)2); w.Write((short)16);
            w.Write(0x61746164); w.Write(n * 2);
            for (int i = 0; i < n; i++)
            {
                double fade = i > n - 600 ? (double)(n - i) / 600 : 1;
                w.Write((short)(outp[i] * g * fade * short.MaxValue));
            }
            w.Flush();
            return ms.ToArray();
        }

        /// Сохранить варианты звука в папку, чтобы послушать (--soundexport <папка>).
        public static int Export(string dir)
        {
            Directory.CreateDirectory(dir);
            for (int i = 1; i <= 3; i++) File.WriteAllBytes(Path.Combine(dir, "звук-" + i + "-" + StyleNames[i - 1] + ".wav"), Wave(1.0, i));
            return 0;
        }
    }
}
