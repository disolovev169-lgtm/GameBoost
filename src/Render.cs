// Gula Fast — общее для полноэкранных тестов: сцена DirectX 11 (шейдер на весь кадр) и окно теста с панелью метрик и графиком.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using WF = System.Windows.Forms;

namespace GameBoost
{
    // =====================================================================
    // Сцена DirectX 11: устройство на выбранной видеокарте, swapchain нужного размера, пиксельный шейдер на весь кадр.
    // =====================================================================
    sealed class D3DScene : IDisposable
    {
        [StructLayout(LayoutKind.Sequential)]
        struct SwapChainDesc
        {
            public uint Width, Height, RefNum, RefDen, Format, Scanline, Scaling;
            public uint SampleCount, SampleQuality, Usage, BufferCount;
            public IntPtr Window; public int Windowed; public uint SwapEffect, Flags;
        }
        [StructLayout(LayoutKind.Sequential)] struct BufferDesc { public uint ByteWidth, Usage, BindFlags, CPUAccessFlags, MiscFlags, StructureByteStride; }
        [StructLayout(LayoutKind.Sequential)] struct Viewport { public float X, Y, W, H, MinD, MaxD; }

        [DllImport("d3d11.dll")]
        static extern int D3D11CreateDeviceAndSwapChain(IntPtr adapter, int driverType, IntPtr software, uint flags, IntPtr levels, uint nLevels, uint sdk,
            ref SwapChainDesc desc, out IntPtr swapChain, out IntPtr device, out int level, out IntPtr context);
        [DllImport("d3dcompiler_47.dll", CharSet = CharSet.Ansi)]
        static extern int D3DCompile(byte[] src, UIntPtr size, string name, IntPtr defines, IntPtr include, string entry, string target, uint f1, uint f2, out IntPtr code, out IntPtr errors);

        [UnmanagedFunctionPointer(CallingConvention.StdCall)] delegate int PresentFn(IntPtr sc, uint sync, uint flags);
        [UnmanagedFunctionPointer(CallingConvention.StdCall)] delegate int GetBufferFn(IntPtr sc, uint i, ref Guid riid, out IntPtr surf);
        [UnmanagedFunctionPointer(CallingConvention.StdCall)] delegate int CreateRtvFn(IntPtr dev, IntPtr res, IntPtr desc, out IntPtr rtv);
        [UnmanagedFunctionPointer(CallingConvention.StdCall)] delegate int CreateBufferFn(IntPtr dev, ref BufferDesc d, IntPtr init, out IntPtr buf);
        [UnmanagedFunctionPointer(CallingConvention.StdCall)] delegate int CreateShaderFn(IntPtr dev, IntPtr code, UIntPtr len, IntPtr linkage, out IntPtr shader);
        [UnmanagedFunctionPointer(CallingConvention.StdCall)] delegate void SetShaderFn(IntPtr ctx, IntPtr shader, IntPtr inst, uint n);
        [UnmanagedFunctionPointer(CallingConvention.StdCall)] delegate void DrawFn(IntPtr ctx, uint count, uint start);
        [UnmanagedFunctionPointer(CallingConvention.StdCall)] delegate void SetCbFn(IntPtr ctx, uint slot, uint n, IntPtr[] bufs);
        [UnmanagedFunctionPointer(CallingConvention.StdCall)] delegate void TopologyFn(IntPtr ctx, uint topo);
        [UnmanagedFunctionPointer(CallingConvention.StdCall)] delegate void SetRtFn(IntPtr ctx, uint n, IntPtr[] rtvs, IntPtr dsv);
        [UnmanagedFunctionPointer(CallingConvention.StdCall)] delegate void ViewportsFn(IntPtr ctx, uint n, Viewport[] vp);
        [UnmanagedFunctionPointer(CallingConvention.StdCall)] delegate void UpdateFn(IntPtr ctx, IntPtr res, uint sub, IntPtr box, float[] data, uint row, uint depth);
        [UnmanagedFunctionPointer(CallingConvention.StdCall)] delegate IntPtr BlobPtrFn(IntPtr blob);
        [UnmanagedFunctionPointer(CallingConvention.StdCall)] delegate UIntPtr BlobSizeFn(IntPtr blob);

        static T Fn<T>(IntPtr obj, int index) where T : class
        {
            return Marshal.GetDelegateForFunctionPointer(Marshal.ReadIntPtr(Marshal.ReadIntPtr(obj), index * IntPtr.Size), typeof(T)) as T;
        }

        public readonly string AdapterName;
        readonly int bw, bh;
        readonly List<IntPtr> objs = new List<IntPtr>();
        readonly IntPtr ctx, sc, cb;
        readonly PresentFn present; readonly DrawFn draw; readonly UpdateFn upd;

        /// discrete = true — дискретная видеокарта (в ноутбуке иначе нагрузилась бы встроенная).
        public D3DScene(IntPtr hwnd, int bw, int bh, bool discrete, string hlsl)
        {
            this.bw = bw; this.bh = bh;
            var ads = Hardware.Adapters(true);
            var pick = discrete ? ads.OrderByDescending(a => a.Discrete).ThenByDescending(a => a.VramMb).FirstOrDefault() : null;
            foreach (var a in ads) if (a != pick) Hardware.Release(a.Ptr);
            AdapterName = pick != null ? Hardware.CleanGpu(pick.Name) : null;

            var desc = new SwapChainDesc { Width = (uint)bw, Height = (uint)bh, Format = 28, SampleCount = 1, Usage = 0x20, BufferCount = 1, Window = hwnd, Windowed = 1, SwapEffect = 0 };
            IntPtr dev; int lvl;
            int hr = pick != null
                ? D3D11CreateDeviceAndSwapChain(pick.Ptr, 0 /* UNKNOWN — с явной видеокартой */, IntPtr.Zero, 0, IntPtr.Zero, 0, 7, ref desc, out sc, out dev, out lvl, out ctx)
                : D3D11CreateDeviceAndSwapChain(IntPtr.Zero, 1, IntPtr.Zero, 0, IntPtr.Zero, 0, 7, ref desc, out sc, out dev, out lvl, out ctx);
            if (pick != null) Hardware.Release(pick.Ptr);
            if (hr < 0) throw new Exception("не удалось запустить DirectX 11 (0x" + hr.ToString("X8") + ")");
            objs.Add(ctx); objs.Add(sc); objs.Add(dev);

            IntPtr tex, rtv;
            var iidTex = new Guid("6f15aaf2-d208-4e89-9ab4-489535d34f9c");
            if (Fn<GetBufferFn>(sc, 9)(sc, 0, ref iidTex, out tex) < 0) throw new Exception("нет буфера кадра");
            objs.Add(tex);
            if (Fn<CreateRtvFn>(dev, 9)(dev, tex, IntPtr.Zero, out rtv) < 0) throw new Exception("нет цели рендера");
            objs.Add(rtv);
            IntPtr vsb = Compile(hlsl, "VS", "vs_5_0"), psb = Compile(hlsl, "PS", "ps_5_0");
            objs.Add(vsb); objs.Add(psb);
            IntPtr vs, ps;
            if (Fn<CreateShaderFn>(dev, 12)(dev, Fn<BlobPtrFn>(vsb, 3)(vsb), Fn<BlobSizeFn>(vsb, 4)(vsb), IntPtr.Zero, out vs) < 0) throw new Exception("вершинный шейдер");
            objs.Add(vs);
            if (Fn<CreateShaderFn>(dev, 15)(dev, Fn<BlobPtrFn>(psb, 3)(psb), Fn<BlobSizeFn>(psb, 4)(psb), IntPtr.Zero, out ps) < 0) throw new Exception("пиксельный шейдер");
            objs.Add(ps);
            var bd = new BufferDesc { ByteWidth = 16, Usage = 0, BindFlags = 4 };
            if (Fn<CreateBufferFn>(dev, 3)(dev, ref bd, IntPtr.Zero, out cb) < 0) throw new Exception("буфер констант");
            objs.Add(cb);

            present = Fn<PresentFn>(sc, 8); draw = Fn<DrawFn>(ctx, 13); upd = Fn<UpdateFn>(ctx, 48);
            Fn<SetShaderFn>(ctx, 11)(ctx, vs, IntPtr.Zero, 0); Fn<SetShaderFn>(ctx, 9)(ctx, ps, IntPtr.Zero, 0);
            Fn<TopologyFn>(ctx, 24)(ctx, 4);
            Fn<SetRtFn>(ctx, 33)(ctx, 1, new[] { rtv }, IntPtr.Zero);
            Fn<ViewportsFn>(ctx, 44)(ctx, 1, new[] { new Viewport { W = bw, H = bh, MaxD = 1 } });
            Fn<SetCbFn>(ctx, 16)(ctx, 0, 1, new[] { cb });
        }

        static IntPtr Compile(string src, string entry, string target)
        {
            IntPtr code, err;
            var b = Encoding.ASCII.GetBytes(src);
            int hr = D3DCompile(b, (UIntPtr)b.Length, "gf", IntPtr.Zero, IntPtr.Zero, entry, target, 1u << 15, 0, out code, out err);
            if (hr < 0) throw new Exception("шейдер не собрался: " + (err != IntPtr.Zero ? Marshal.PtrToStringAnsi(Fn<BlobPtrFn>(err, 3)(err)) : "0x" + hr.ToString("X8")));
            return code;
        }

        /// Нарисовать кадр (время сцены t, секунды) — без вывода на экран.
        public void Draw(float t) { upd(ctx, cb, 0, IntPtr.Zero, new[] { t, bw, bh, 0f }, 0, 0); draw(ctx, 3, 0); }
        public void Present() { present(sc, 0, 0); }

        public void Dispose() { for (int i = objs.Count - 1; i >= 0; i--) Hardware.Release(objs[i]); objs.Clear(); }
    }

    // =====================================================================
    // Шейдеры сцен. Цвета — из текущей темы программы.
    // =====================================================================
    static class Scenes
    {
        static string F3(string hex)
        {
            var c = (System.Windows.Media.Color)System.Windows.Media.ColorConverter.ConvertFromString(hex);
            return string.Format(CultureInfo.InvariantCulture, "float3({0:0.###},{1:0.###},{2:0.###})", c.R / 255.0, c.G / 255.0, c.B / 255.0);
        }

        const string Common = @"
cbuffer C : register(b0) { float T; float W; float H; float P; };
float4 VS(uint id : SV_VertexID) : SV_Position { float2 p = float2((id << 1) & 2, id & 2); return float4(p * float2(2, -2) + float2(-1, 1), 0, 1); }
float hash(float2 p) { return frac(sin(dot(p, float2(127.1, 311.7))) * 43758.5453); }
float noise(float2 p) { float2 i = floor(p), f = frac(p); float2 u = f * f * (3 - 2 * f);
  return lerp(lerp(hash(i), hash(i + float2(1, 0)), u.x), lerp(hash(i + float2(0, 1)), hash(i + 1), u.x), u.y); }
float2x2 rot(float a) { float c = cos(a), s = sin(a); return float2x2(c, -s, s, c); }
";

        /// Тяжёлая сцена для нагрузки на видеокарту: вращающийся «пушистый» тор, рассчитанный лучами (ray marching),
        /// с мехом из шума, мягким светом, затенением и туманом. STEPS — сколько шагов луча на пиксель.
        public const int Steps = 110;
        public static string Stress
        {
            get
            {
                var p = Theme.P;
                return Common + @"
float fur(float3 p) {
  float a1 = atan2(p.z, p.x); float2 q = float2(length(p.xz) - 1.0, p.y); float a2 = atan2(q.y, q.x);
  return noise(float2(a1 * 26.0, a2 * 11.0) + T * 0.7) * 0.6 + noise(float2(a1 * 70.0, a2 * 28.0) - T * 0.3) * 0.4;
}
float3 tw(float3 p) { p.xy = mul(rot(T * 0.45), p.xy); p.yz = mul(rot(T * 0.31), p.yz); return p; }
float map(float3 p) { p = tw(p); float2 q = float2(length(p.xz) - 1.0, p.y); return length(q) - 0.40 - 0.10 * fur(p); }
float3 nrm(float3 p) { float2 e = float2(0.002, 0);
  return normalize(float3(map(p + e.xyy) - map(p - e.xyy), map(p + e.yxy) - map(p - e.yxy), map(p + e.yyx) - map(p - e.yyx))); }
float4 PS(float4 pos : SV_Position) : SV_Target {
  float2 uv = (pos.xy - float2(W, H) * 0.5) / H;
  float3 bg0 = " + F3(p.Bg) + @", acc1 = " + F3(p.G1) + @", acc2 = " + F3(p.G2) + @";
  float3 bg = lerp(bg0 * 1.6 + acc2 * 0.05, bg0, saturate(uv.y + 0.6));
  float3 ro = float3(0, 0, -3.3), rd = normalize(float3(uv, 1.3));
  float t = 0, hit = 0, glow = 0;
  [loop] for (int i = 0; i < STEPS; i++) {
    float d = map(ro + rd * t); glow += 0.012 / (0.04 + abs(d));
    if (d < 0.0015) { hit = 1; break; }
    t += d * 0.55; if (t > 7) break;
  }
  float3 col = bg + acc1 * glow * 0.035;
  if (hit > 0.5) {
    float3 p = ro + rd * t, n = nrm(p), l = normalize(float3(0.6, 0.8, -0.6));
    float f = fur(tw(p));
    float dif = saturate(dot(n, l)), rim = pow(1 - saturate(dot(n, -rd)), 3), spec = pow(saturate(dot(reflect(rd, n), l)), 24);
    float ao = 0; [loop] for (int k = 1; k <= 5; k++) { float h = 0.05 * k; ao += h - map(p + n * h); }
    col = lerp(acc2, acc1, f) * (0.22 + 0.9 * dif) * saturate(1 - ao * 2.5) + rim * acc1 * 0.9 + spec * 0.5;
  }
  col = lerp(col, bg, saturate(t / 9) * (1 - hit));
  return float4(col, 1);
}".Replace("STEPS", Steps.ToString());
            }
        }

        /// Лёгкая сцена для проверки точности FPS: плавные волны в цветах темы. Почти не нагружает видеокарту —
        /// иначе сама видеокарта задерживала бы кадры и мешала проверке.
        public static string Light
        {
            get
            {
                var p = Theme.P;
                return Common + @"
float4 PS(float4 pos : SV_Position) : SV_Target {
  float2 uv = (pos.xy - float2(W, H) * 0.5) / H;
  float3 bg0 = " + F3(p.Bg) + @", acc1 = " + F3(p.G1) + @", acc2 = " + F3(p.G2) + @";
  float r = length(uv), a = atan2(uv.y, uv.x);
  float w = 0.5 + 0.5 * sin(r * 18 - T * 3.2 + sin(a * 3 + T) * 0.8);
  float ring = smoothstep(0.92, 1.0, w) * exp(-r * 1.6);
  float3 col = bg0 + lerp(acc2, acc1, 0.5 + 0.5 * sin(a + T * 0.7)) * (ring * 0.9 + 0.08 * exp(-r * 2.5));
  float x = frac(T * 0.25) * 2.2 - 1.1;   // бегущая полоса — видно каждый кадр
  col += acc1 * 0.35 * exp(-abs(uv.x - x) * 40);
  return float4(col, 1);
}";
            }
        }
    }

    // =====================================================================
    // Окно теста на весь экран: сцена DirectX, панель метрик в углу и график. Esc — остановить.
    // =====================================================================
    sealed class TestScreen : WF.Form
    {
        // панель для DirectX не рисует поверх соседних элементов (панель метрик и график остаются видны)
        sealed class ClipPanel : WF.Panel
        {
            protected override WF.CreateParams CreateParams { get { var p = base.CreateParams; p.Style |= 0x04000000; /* WS_CLIPSIBLINGS */ return p; } }
        }
        sealed class Buffered : WF.Panel
        {
            public Buffered() { DoubleBuffered = true; SetStyle(WF.ControlStyles.AllPaintingInWmPaint | WF.ControlStyles.UserPaint | WF.ControlStyles.OptimizedDoubleBuffer, true); }
            protected override WF.CreateParams CreateParams { get { var p = base.CreateParams; p.Style |= 0x04000000; return p; } }
        }

        public readonly WF.Panel Canvas;
        public volatile bool Stopped;
        readonly Buffered osd, graph;
        readonly List<KeyValuePair<string, string>> lines = new List<KeyValuePair<string, string>>();
        readonly Dictionary<string, Color> lineColors = new Dictionary<string, Color>();
        string title, subtitle;
        public class Series { public string Name; public Color Col; public double Max; public List<double> V = new List<double>(); public string Unit; }
        public readonly List<Series> Graph = new List<Series>();
        public static Color Hex(string h) { return ColorTranslator.FromHtml(h); }
        readonly Theme.Pal pal = Theme.P;
        readonly float S = 1;   // масштаб экрана Windows (125%, 150%…): панель и шрифты крупнее

        public TestScreen(string title, string subtitle, bool withGraph)
        {
            this.title = title; this.subtitle = subtitle;
            Text = "Gula Fast — " + title;
            FormBorderStyle = WF.FormBorderStyle.None; StartPosition = WF.FormStartPosition.Manual;
            Bounds = WF.Screen.PrimaryScreen.Bounds; TopMost = true; KeyPreview = true; ShowInTaskbar = true;
            BackColor = Color.Black;
            Canvas = new ClipPanel { Dock = WF.DockStyle.Fill, BackColor = Color.Black };
            try { using (var g0 = CreateGraphics()) S = Math.Max(1f, g0.DpiX / 96f); } catch { }
            osd = new Buffered { Location = new Point((int)(28 * S), (int)(28 * S)), Size = new Size((int)(420 * S), (int)(120 * S)), BackColor = Hex(pal.Surface) };
            osd.Paint += PaintOsd;
            Controls.Add(osd);
            if (withGraph)
            {
                int gh = (int)(190 * S), m = (int)(28 * S);
                graph = new Buffered { BackColor = Hex(pal.Surface), Size = new Size(Bounds.Width - 2 * m, gh), Location = new Point(m, Bounds.Height - gh - m) };
                graph.Paint += PaintGraph;
                Controls.Add(graph);
            }
            Controls.Add(Canvas);
            osd.BringToFront(); if (graph != null) graph.BringToFront();
            KeyDown += (s, e) => { if (e.KeyCode == WF.Keys.Escape) Close(); };
            FormClosed += (s, e) => Stopped = true;
            var refresh = new WF.Timer { Interval = 250 };
            refresh.Tick += (s, e) => { osd.Invalidate(); if (graph != null) graph.Invalidate(); };
            Shown += (s, e) => { refresh.Start(); Activate(); };
        }

        /// Строка панели метрик (из любого потока).
        public void Line(string key, string value, Color? col = null)
        {
            lock (lines)
            {
                int i = lines.FindIndex(x => x.Key == key);
                if (i >= 0) lines[i] = new KeyValuePair<string, string>(key, value); else lines.Add(new KeyValuePair<string, string>(key, value));
                if (col.HasValue) lineColors[key] = col.Value; else lineColors.Remove(key);
            }
        }
        public void Subtitle(string s) { subtitle = s; }
        public void Sample(string series, double v) { lock (Graph) { var s = Graph.FirstOrDefault(x => x.Name == series); if (s != null) { s.V.Add(v); if (s.V.Count > 600) s.V.RemoveAt(0); } } }

        void PaintOsd(object sender, WF.PaintEventArgs e)
        {
            var g = e.Graphics; g.SmoothingMode = SmoothingMode.AntiAlias; g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;
            g.ScaleTransform(S, S); int W = (int)(osd.Width / S);
            Color text = Hex(pal.Text), muted = Hex(pal.Muted), acc = Hex(pal.Accent);
            using (var fT = new Font("Segoe UI Semibold", 15f, GraphicsUnit.Pixel))
            using (var fB = new Font("Segoe UI", 20f, FontStyle.Bold, GraphicsUnit.Pixel))
            using (var fS = new Font("Segoe UI", 13f, GraphicsUnit.Pixel))
            using (var fL = new Font("Segoe UI", 15f, GraphicsUnit.Pixel))
            using (var fV = new Font("Segoe UI Semibold", 15f, GraphicsUnit.Pixel))
            {
                using (var gb = new LinearGradientBrush(new Rectangle(0, 0, W, 4), Hex(pal.G1), Hex(pal.G2), 0f)) g.FillRectangle(gb, 0, 0, W, 4);
                g.DrawString("GULA", fT, new SolidBrush(text), 18, 16); g.DrawString("FAST", fT, new SolidBrush(acc), 18 + g.MeasureString("GULA", fT).Width - 4, 16);
                g.DrawString(title, fB, new SolidBrush(text), 16, 38);
                if (!string.IsNullOrEmpty(subtitle)) g.DrawString(subtitle, fS, new SolidBrush(muted), 18, 66);
                int y = 92;
                List<KeyValuePair<string, string>> copy; lock (lines) copy = lines.ToList();
                foreach (var kv in copy)
                {
                    g.DrawString(kv.Key, fL, new SolidBrush(muted), 18, y);
                    Color c; if (!lineColors.TryGetValue(kv.Key, out c)) c = text;
                    var sz = g.MeasureString(kv.Value, fV);
                    g.DrawString(kv.Value, fV, new SolidBrush(c), W - 18 - sz.Width, y);
                    y += 26;
                }
                g.DrawString("Esc — остановить тест", fS, new SolidBrush(muted), 18, y + 8);
                int need = (int)((y + 40) * S);
                if (osd.Height != need) BeginInvoke(new Action(() => osd.Height = need));
            }
        }

        void PaintGraph(object sender, WF.PaintEventArgs e)
        {
            var g = e.Graphics; g.SmoothingMode = SmoothingMode.AntiAlias;
            g.ScaleTransform(S, S);
            Color muted = Hex(pal.Muted), grid = Hex(pal.Stroke);
            int pad = 14, top = 34, w = (int)(graph.Width / S) - pad * 2, h = (int)(graph.Height / S) - top - pad;
            using (var gp = new Pen(grid, 1)) for (int i = 0; i <= 4; i++) g.DrawLine(gp, pad, top + h * i / 4, pad + w, top + h * i / 4);
            using (var f = new Font("Segoe UI Semibold", 13f, GraphicsUnit.Pixel))
            {
                float x = pad;
                List<Series> ss; lock (Graph) ss = Graph.Select(s => new Series { Name = s.Name, Col = s.Col, Max = s.Max, Unit = s.Unit, V = s.V.ToList() }).ToList();
                foreach (var s in ss)
                {
                    string label = s.Name + (s.V.Count > 0 ? ": " + Math.Round(s.V[s.V.Count - 1]) + s.Unit : "");
                    using (var b = new SolidBrush(s.Col)) { g.FillRectangle(b, x, 13, 12, 4); g.DrawString(label, f, b, x + 16, 6); }
                    x += g.MeasureString(label, f).Width + 34;
                    if (s.V.Count < 2) continue;
                    int n = Math.Min(s.V.Count, 300);
                    var pts = new PointF[n];
                    for (int i = 0; i < n; i++)
                    {
                        double v = s.V[s.V.Count - n + i];
                        pts[i] = new PointF(pad + w * (float)i / Math.Max(1, 300 - 1), top + h - (float)(h * Math.Max(0, Math.Min(1, v / s.Max))));
                    }
                    using (var pen = new Pen(s.Col, 2.2f) { LineJoin = LineJoin.Round }) g.DrawLines(pen, pts);
                }
            }
        }
    }
}
