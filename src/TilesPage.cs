// Gula Fast — вкладка «Плитки Steam»: свои или подобранные обложки, баннеры, фоны и логотипы игр в библиотеке Steam.
using System;
using System.Collections.Generic;
using Bitmap = System.Drawing.Bitmap;
using Graphics = System.Drawing.Graphics;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace GameBoost
{
    class TilesPage
    {
        const string Xaml = @"
<Grid " + Theme.NS + @">
  <ScrollViewer VerticalScrollBarVisibility='Auto' FocusVisualStyle='{x:Null}' Margin='0,36,0,0'>
    <StackPanel Margin='40,0,40,30'>
      <StackPanel Margin='0,0,150,0'>
        <TextBlock Text='Плитки Steam' FontFamily='{StaticResource Display}' FontSize='30' FontWeight='Bold'/>
        <TextBlock Foreground='{StaticResource Muted}' Margin='0,4,0,0' TextWrapping='Wrap'
          Text='Свои обложки, баннеры, фоны и логотипы игр в библиотеке Steam. Выберите игру и вид плитки, затем свою картинку или один из подобранных вариантов.'/>
      </StackPanel>

      <TextBlock Text='ИГРА' Style='{StaticResource Section}' Margin='0,22,0,10'/>
      <WrapPanel x:Name='GameChips'/>

      <TextBlock Text='ЧТО МЕНЯЕМ' Style='{StaticResource Section}' Margin='0,18,0,10'/>
      <WrapPanel x:Name='KindChips'/>
      <TextBlock x:Name='KindHint' Foreground='{StaticResource Muted}' FontSize='12' Margin='2,6,0,0'/>

      <Border Style='{StaticResource Panel}' Margin='0,16,0,0'>
        <DockPanel>
          <StackPanel DockPanel.Dock='Right' Orientation='Horizontal' VerticalAlignment='Center'>
            <Button x:Name='BtnFile' Style='{StaticResource SmallBtn}' Margin='0,0,8,0'/>
            <Button x:Name='BtnRevert' Style='{StaticResource SmallBtn}'/>
          </StackPanel>
          <TextBlock x:Name='State' VerticalAlignment='Center' TextWrapping='Wrap' Margin='0,0,12,0'/>
        </DockPanel>
      </Border>

      <TextBlock x:Name='VarTitle' Text='ВАРИАНТЫ' Style='{StaticResource Section}' Margin='0,22,0,10'/>
      <WrapPanel x:Name='Cards'/>
      <TextBlock x:Name='Note' Foreground='{StaticResource Muted}' FontSize='12' Margin='0,14,0,0' TextWrapping='Wrap'/>
    </StackPanel>
  </ScrollViewer>
</Grid>";

        public FrameworkElement Root;
        readonly Window W;
        readonly Action<string, string, bool> toast;
        static ResourceDictionary R { get { return Application.Current.Resources; } }
        T F<T>(string n) where T : class { return Root.FindName(n) as T; }

        WrapPanel GameChips, KindChips, Cards; TextBlock KindHint, State, VarTitle, Note; Button BtnFile, BtnRevert;
        List<Game> games = new List<Game>();
        Game cur; TileKind kind = TileKind.Cover;
        TileArt.Sources src; int token; bool started;
        readonly Dictionary<Game, Button> gameBtn = new Dictionary<Game, Button>();
        readonly List<Button> kindBtn = new List<Button>();

        public TilesPage(Window w, Action<string, string, bool> toast)
        {
            W = w; this.toast = toast;
            Root = (FrameworkElement)XamlReader.Parse(Xaml);
            GameChips = F<WrapPanel>("GameChips"); KindChips = F<WrapPanel>("KindChips"); Cards = F<WrapPanel>("Cards");
            KindHint = F<TextBlock>("KindHint"); State = F<TextBlock>("State"); VarTitle = F<TextBlock>("VarTitle"); Note = F<TextBlock>("Note");
            BtnFile = F<Button>("BtnFile"); BtnRevert = F<Button>("BtnRevert");
            BtnFile.Content = Icon("", "Своя картинка…");
            BtnRevert.Content = Icon("", "Вернуть как было");
            BtnFile.Click += (s, e) => PickFile();
            BtnRevert.Click += (s, e) => Revert();
            for (int i = 0; i < 4; i++)
            {
                int ii = i; var b = new Button { Content = TileArt.KindNames[i], Style = (Style)R["SmallBtn"], Margin = new Thickness(0, 0, 8, 6) };
                b.Click += (s, e) => { kind = (TileKind)ii; Mark(); Refresh(); };
                kindBtn.Add(b); KindChips.Children.Add(b);
            }
            Note.Text = "Файлы кладутся в папку вашего аккаунта Steam (userdata\\…\\config\\grid), оригиналов Steam это не трогает: «Вернуть как было» убирает подмену. " +
                        "Steam подхватывает новые плитки после перезапуска. Варианты собираются из официальных картинок и скриншотов магазина Steam.";
            Mark();
        }

        static FrameworkElement Icon(string glyph, string text)
        {
            var sp = new StackPanel { Orientation = Orientation.Horizontal };
            sp.Children.Add(new TextBlock { Text = glyph, FontFamily = (FontFamily)R["Icons"], Margin = new Thickness(0, 0, 7, 0), VerticalAlignment = VerticalAlignment.Center });
            sp.Children.Add(new TextBlock { Text = text, VerticalAlignment = VerticalAlignment.Center });
            return sp;
        }

        /// Вкладку открыли: показать список игр Steam.
        public void Shown()
        {
            if (started) return; started = true;
            games = Store.LoadGames().Where(g => !string.IsNullOrEmpty(g.AppId)).OrderBy(g => g.Name).ToList();
            GameChips.Children.Clear(); gameBtn.Clear();
            if (games.Count == 0) { GameChips.Children.Add(new TextBlock { Text = "Игр Steam пока нет — добавьте их во вкладке «Игры».", Foreground = (Brush)R["Muted"] }); State.Text = ""; return; }
            foreach (var g in games)
            {
                var gg = g; var b = new Button { Content = g.Name, Style = (Style)R["SmallBtn"], Margin = new Thickness(0, 0, 8, 6) };
                b.Click += (s, e) => { cur = gg; Mark(); Refresh(); };
                gameBtn[g] = b; GameChips.Children.Add(b);
            }
            cur = games[0]; Mark(); Refresh();
        }

        void Mark()
        {
            foreach (var kv in gameBtn) Hi(kv.Value, kv.Key == cur);
            for (int i = 0; i < kindBtn.Count; i++) Hi(kindBtn[i], i == (int)kind);
            KindHint.Text = TileArt.KindHints[(int)kind];
            VarTitle.Text = "ВАРИАНТЫ · " + TileArt.KindNames[(int)kind].ToUpperInvariant();
        }
        static void Hi(Button b, bool on)
        {
            b.Background = on ? (Brush)R["Accent"] : null; b.Foreground = on ? (Brush)R["OnAccent"] : (Brush)R["Text"];
            if (!on) { b.ClearValue(Control.BackgroundProperty); b.ClearValue(Control.ForegroundProperty); }
        }

        void UpdateState()
        {
            if (cur == null) return;
            bool custom = TileArt.IsCustom(cur.AppId, kind);
            State.Text = (custom ? "Сейчас стоит ваша плитка. " : "Сейчас — стандартная плитка Steam. ") + (TileArt.SteamRunning ? "Steam запущен: чтобы увидеть перемену, перезапустите его." : "");
            BtnRevert.IsEnabled = custom;
        }

        void Refresh()
        {
            if (cur == null) return;
            UpdateState();
            int my = ++token; var g = cur; var k = kind;
            Cards.Children.Clear();
            Cards.Children.Add(new TextBlock { Text = "Подбираю варианты…", Foreground = (Brush)R["Muted"] });
            Bg.Run(() =>
            {
                TileArt.Sources s = src != null && src.AppId == g.AppId ? src : TileArt.Load(g);
                var list = TileArt.Variants(s, k);
                var made = new List<KeyValuePair<TileVariant, Bitmap>>();
                foreach (var v in list) { if (my != token) return; try { made.Add(new KeyValuePair<TileVariant, Bitmap>(v, v.Make())); } catch { } }
                W.Dispatcher.BeginInvoke(new Action(() =>
                {
                    if (my != token) return;
                    src = s; Cards.Children.Clear();
                    if (made.Count == 0) { Cards.Children.Add(new TextBlock { Text = "Для этой игры Steam не дал картинок — выберите свою кнопкой «Своя картинка…».", Foreground = (Brush)R["Muted"] }); return; }
                    foreach (var kv in made) Cards.Children.Add(Card(g, k, kv.Key.Label, kv.Value));
                }));
            });
        }

        static BitmapSource Thumb(Bitmap b, int h)
        {
            using (var m = new MemoryStream())
            {
                var w = Math.Max(1, (int)((double)b.Width * h / b.Height));
                using (var t = new Bitmap(w, h, System.Drawing.Imaging.PixelFormat.Format32bppArgb))
                {
                    using (var g = Graphics.FromImage(t)) { g.InterpolationMode = System.Drawing.Drawing2D.InterpolationMode.HighQualityBicubic; g.DrawImage(b, 0, 0, w, h); }
                    t.Save(m, ImageFormat.Png);
                }
                m.Position = 0; var bi = new BitmapImage(); bi.BeginInit(); bi.CacheOption = BitmapCacheOption.OnLoad; bi.StreamSource = m; bi.EndInit(); bi.Freeze(); return bi;
            }
        }

        FrameworkElement Card(Game g, TileKind k, string label, Bitmap bmp)
        {
            int h = k == TileKind.Cover ? 210 : k == TileKind.Logo ? 90 : 120;
            var img = new System.Windows.Controls.Image { Source = Thumb(bmp, h), Height = h, Stretch = Stretch.Uniform };
            var back = new Border { Background = k == TileKind.Logo ? new SolidColorBrush(System.Windows.Media.Color.FromRgb(0x2A, 0x2F, 0x3C)) : null, CornerRadius = new CornerRadius(8), Child = img };
            var sp = new StackPanel();
            sp.Children.Add(back);
            sp.Children.Add(new TextBlock { Text = label, FontSize = 11.5, Foreground = (Brush)R["Muted"], Margin = new Thickness(2, 6, 0, 0), TextTrimming = TextTrimming.CharacterEllipsis, MaxWidth = img.Source.Width });
            var btn = new Button { Content = sp, Style = (Style)R["SmallBtn"], Margin = new Thickness(0, 0, 14, 14), Padding = new Thickness(8), Height = double.NaN, Cursor = System.Windows.Input.Cursors.Hand, ToolTip = "Поставить эту плитку" };
            btn.Click += (s, e) => Apply(g, k, bmp, label);
            return btn;
        }

        void Apply(Game g, TileKind k, Bitmap bmp, string label)
        {
            string err = null;
            try { err = TileArt.Apply(g.AppId, k, bmp); } catch (Exception ex) { err = ex.Message; }
            toast(err == null ? "Плитка поставлена" : "Не получилось", err ?? g.Name + ": " + TileArt.KindNames[(int)k].ToLowerInvariant() + " — «" + label + "». Перезапустите Steam, чтобы увидеть.", err != null);
            UpdateState();
        }

        void PickFile()
        {
            if (cur == null) return;
            var dlg = new Microsoft.Win32.OpenFileDialog { Filter = "Картинки|*.png;*.jpg;*.jpeg;*.bmp;*.webp|Все файлы|*.*", Title = "Выберите картинку для плитки" };
            if (dlg.ShowDialog(W) != true) return;
            try { using (var b = TileArt.FromFile(dlg.FileName, kind)) Apply(cur, kind, b, "ваша картинка"); }
            catch (Exception ex) { toast("Не получилось", "Не удалось открыть картинку: " + ex.Message, true); }
        }

        void Revert()
        {
            if (cur == null) return;
            var err = TileArt.Revert(cur.AppId, kind);
            toast(err == null ? "Плитка возвращена" : "Не получилось", err ?? cur.Name + ": вернул как было.", err != null);
            UpdateState();
        }
    }
}
