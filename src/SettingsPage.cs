// Gula Fast — «Настройки» (шестерёнка рядом с названием): тема оформления, звуки нажатий, где установлена программа.
using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Markup;
using System.Windows.Media;

namespace GameBoost
{
    /// Иконка программы: если при сборке был файл icon.png, он встроен в программу ресурсом «logo.png».
    static class Branding
    {
        public static ImageSource LogoImage()
        {
            var s = typeof(Branding).Assembly.GetManifestResourceStream("logo.png");
            if (s == null) return null;
            var bi = new System.Windows.Media.Imaging.BitmapImage();
            bi.BeginInit(); bi.CacheOption = System.Windows.Media.Imaging.BitmapCacheOption.OnLoad; bi.StreamSource = s; bi.EndInit(); bi.Freeze();
            return bi;
        }
    }

    class SettingsPage
    {
        const string Xaml = @"
<Grid " + Theme.NS + @">
  <ScrollViewer VerticalScrollBarVisibility='Auto' FocusVisualStyle='{x:Null}' Margin='0,36,0,0'>
    <StackPanel Margin='40,0,40,30'>
      <StackPanel Margin='0,0,150,0'>
        <TextBlock Text='Настройки' FontFamily='{StaticResource Display}' FontSize='30' FontWeight='Bold'/>
        <TextBlock Foreground='{StaticResource Muted}' Margin='0,4,0,0' TextWrapping='Wrap' Text='Оформление, звуки и где установлена программа.'/>
      </StackPanel>

      <TextBlock Text='ОФОРМЛЕНИЕ' Style='{StaticResource Section}' Margin='0,22,0,10'/>
      <UniformGrid x:Name='Themes' Columns='5' Margin='-5,0'/>
      <TextBlock Foreground='{StaticResource Muted}' FontSize='12' Margin='0,8,0,0' TextWrapping='Wrap'
        Text='Окно перезапустится на секунду в новых цветах. Зелёный, жёлтый и красный в показателях (FPS, температуры, вердикты) остаются как есть в любой теме — чтобы «хорошо» и «плохо» читались одинаково.'/>

      <TextBlock Text='ЗВУКИ' Style='{StaticResource Section}' Margin='0,22,0,10'/>
      <Border Style='{StaticResource Panel}'>
        <StackPanel>
          <DockPanel x:Name='SoundRow' Cursor='Hand' Background='Transparent'>
            <CheckBox x:Name='SoundSw' DockPanel.Dock='Right' Style='{StaticResource Switch}' IsHitTestVisible='False'/>
            <StackPanel><TextBlock Text='Звук нажатий' FontSize='13.5' FontWeight='SemiBold'/>
              <TextBlock Text='Короткий щелчок на кнопках, вкладках и переключателях' Foreground='{StaticResource Muted}' FontSize='12' Margin='0,2,0,0'/></StackPanel>
          </DockPanel>
          <DockPanel Margin='0,16,0,0'>
            <TextBlock x:Name='VolVal' DockPanel.Dock='Right' Foreground='{StaticResource Accent}' FontWeight='SemiBold' Width='44' TextAlignment='Right'/>
            <TextBlock Text='Громкость' FontSize='13' VerticalAlignment='Center'/>
          </DockPanel>
          <Slider x:Name='Vol' Style='{StaticResource GSlider}' Minimum='0' Maximum='100' Margin='0,8,0,0'/>
          <TextBlock Text='Какой звук' FontSize='13' Margin='0,16,0,8'/>
          <WrapPanel x:Name='SoundStyle'/>
        </StackPanel>
      </Border>

      <TextBlock Text='ИГРЫ' Style='{StaticResource Section}' Margin='0,22,0,10'/>
      <Border Style='{StaticResource Panel}'>
        <StackPanel>
          <DockPanel x:Name='AutoRow' Cursor='Hand' Background='Transparent'>
            <CheckBox x:Name='AutoSw' DockPanel.Dock='Right' Style='{StaticResource Switch}' IsHitTestVisible='False'/>
            <StackPanel Margin='0,0,14,0'><TextBlock Text='Включать оптимизацию при запуске любой игры из списка' FontSize='13.5' FontWeight='SemiBold' TextWrapping='Wrap'/>
              <TextBlock Text='Запустили игру из Steam, лаунчера или ярлыка — Gula Fast сама применит оптимизацию и вернёт всё после выхода. Работает, пока окно Gula Fast открыто (можно свернуть). Игры, которые уже шли в этот момент, не трогаются.' Foreground='{StaticResource Muted}' FontSize='12' Margin='0,2,0,0' TextWrapping='Wrap'/></StackPanel>
          </DockPanel>
          <DockPanel x:Name='TimerRow' Cursor='Hand' Background='Transparent' Margin='0,18,0,0'>
            <CheckBox x:Name='TimerSw' DockPanel.Dock='Right' Style='{StaticResource Switch}' IsHitTestVisible='False'/>
            <StackPanel Margin='0,0,14,0'><TextBlock Text='Глобальный таймер Windows' FontSize='13.5' FontWeight='SemiBold'/>
              <TextBlock x:Name='TimerText' Text='В Windows 11 запрос точного таймера действует только на ту программу, которая его сделала. Эта настройка снимает ограничение, чтобы «Таймер 0,5 мс» в игре работал на всю систему. Нужны права администратора и перезагрузка ПК. Чуть больше расход батареи на ноутбуке.' Foreground='{StaticResource Muted}' FontSize='12' Margin='0,2,0,0' TextWrapping='Wrap'/>
              <TextBlock x:Name='TimerNote' Foreground='{StaticResource Accent}' FontSize='12' Margin='0,4,0,0' TextWrapping='Wrap'/></StackPanel>
          </DockPanel>
          <DockPanel Margin='0,18,0,0'>
            <Button x:Name='RamBtn' DockPanel.Dock='Right' Style='{StaticResource SmallBtn}' VerticalAlignment='Center' Content='Очистить сейчас'/>
            <StackPanel Margin='0,0,14,0'><TextBlock Text='Очистка оперативной памяти' FontSize='13.5' FontWeight='SemiBold'/>
              <TextBlock x:Name='RamNote' Text='Ничего не закрывается: Windows просто убирает из памяти то, что программы сейчас не используют.' Foreground='{StaticResource Muted}' FontSize='12' Margin='0,2,0,0' TextWrapping='Wrap'/></StackPanel>
          </DockPanel>
        </StackPanel>
      </Border>

      <TextBlock Text='ПРОГРАММА' Style='{StaticResource Section}' Margin='0,22,0,10'/>
      <Border Style='{StaticResource Panel}'>
        <StackPanel>
          <DockPanel>
            <Button x:Name='OpenDir' DockPanel.Dock='Right' Style='{StaticResource SmallBtn}' VerticalAlignment='Center' Content='Открыть папку'/>
            <StackPanel Margin='0,0,14,0'><TextBlock Text='Где установлена' FontSize='13.5' FontWeight='SemiBold'/>
              <TextBlock x:Name='InstallPath' Foreground='{StaticResource Muted}' FontSize='12' Margin='0,2,0,0' TextWrapping='Wrap'/></StackPanel>
          </DockPanel>
          <DockPanel Margin='0,14,0,0'>
            <Button x:Name='OpenData' DockPanel.Dock='Right' Style='{StaticResource SmallBtn}' VerticalAlignment='Center' Content='Открыть папку'/>
            <StackPanel Margin='0,0,14,0'><TextBlock Text='Игры, режимы и настройки' FontSize='13.5' FontWeight='SemiBold'/>
              <TextBlock x:Name='DataPath' Foreground='{StaticResource Muted}' FontSize='12' Margin='0,2,0,0' TextWrapping='Wrap'/></StackPanel>
          </DockPanel>
          <TextBlock x:Name='VerLine' Foreground='{StaticResource Muted}' FontSize='12' Margin='0,14,0,0'/>
        </StackPanel>
      </Border>
    </StackPanel>
  </ScrollViewer>
</Grid>";

        public FrameworkElement Root;
        readonly Window W;
        static ResourceDictionary R { get { return Application.Current.Resources; } }
        T F<T>(string n) where T : class { return Root.FindName(n) as T; }

        public SettingsPage(Window w, Action<string, string, bool> toast)
        {
            W = w;
            Root = (FrameworkElement)XamlReader.Parse(Xaml);

            var themes = F<System.Windows.Controls.Primitives.UniformGrid>("Themes");
            var cur = Theme.P;
            foreach (var p in Theme.Palettes) themes.Children.Add(ThemeCard(p, p == cur));

            var sw = F<CheckBox>("SoundSw"); sw.IsChecked = Sounds.On;
            F<DockPanel>("SoundRow").MouseLeftButtonUp += (s, e) => { sw.IsChecked = sw.IsChecked != true; AppSettings.Set("sound", sw.IsChecked == true ? "1" : "0"); Sounds.Click(); };
            var vol = F<Slider>("Vol"); var vv = F<TextBlock>("VolVal");
            vol.Value = Sounds.Volume; vv.Text = Sounds.Volume + "%";
            vol.ValueChanged += (s, e) => { vv.Text = (int)vol.Value + "%"; AppSettings.Set("volume", ((int)vol.Value).ToString()); };
            vol.PreviewMouseLeftButtonUp += (s, e) => Sounds.Click();   // отпустили ползунок — слышно новую громкость

            var st = F<WrapPanel>("SoundStyle");
            for (int i = 1; i <= 3; i++)
            {
                int id = i;
                var rb = new RadioButton { Content = Sounds.StyleNames[i - 1], GroupName = "sndstyle", Style = (Style)R["Seg"], IsChecked = Sounds.Style == i };
                rb.Checked += (s2, e2) => { AppSettings.Set("soundstyle", id.ToString()); Sounds.Reload(); Sounds.Click(); };
                st.Children.Add(rb);
            }

            var auto = F<CheckBox>("AutoSw"); auto.IsChecked = GameWatcher.AutoOn;
            F<DockPanel>("AutoRow").MouseLeftButtonUp += (s, e) => { auto.IsChecked = auto.IsChecked != true; AppSettings.Set("autoplay", auto.IsChecked == true ? "1" : "0"); Sounds.Click(); };

            var tsw = F<CheckBox>("TimerSw"); var tnote = F<TextBlock>("TimerNote"); tsw.IsChecked = Tune.TimerGlobalOn;
            bool tbusy = false;
            int tmode = Tune.TimerMode;
            if (tmode != 1)
            {
                // Windows 10: настройка не нужна (до версии 2004 таймер и так общий) или невозможна (2004 и новее)
                F<DockPanel>("TimerRow").Opacity = 0.55; F<DockPanel>("TimerRow").Cursor = System.Windows.Input.Cursors.Arrow;
                F<TextBlock>("TimerText").Text = tmode == 0
                    ? "У вас Windows 10 до версии 2004: запрос точного таймера и так действует на всю систему, ничего включать не нужно — достаточно переключателя «Таймер Windows 0,5 мс» в карточке игры."
                    : "У вас Windows 10 версии 2004 или новее: запрос точного таймера действует только на ту программу, которая его сделала, а переключателя для всей системы в этой Windows нет. «Таймер Windows 0,5 мс» в играх здесь недоступен.";
            }
            F<DockPanel>("TimerRow").MouseLeftButtonUp += (s, e) =>
            {
                if (tbusy || tmode != 1) return; tbusy = true; Sounds.Click();
                bool want = tsw.IsChecked != true; tnote.Text = "Жду помощника…";
                Bg.Run(() =>
                {
                    string r = Agent.Ensure() ? Agent.Send("TIMERGLOBAL|" + (want ? "1" : "0")) : null;
                    W.Dispatcher.BeginInvoke(new Action(() =>
                    {
                        tbusy = false;
                        if (r != null && r.StartsWith("OK")) { tsw.IsChecked = want; tnote.Text = "Готово: " + (want ? "включён" : "выключен") + ". Перезагрузите ПК, чтобы изменение вступило в силу."; }
                        else tnote.Text = "Не получилось: нужен помощник (подтверждение Windows).";
                    }));
                });
            };

            var ramBtn = F<Button>("RamBtn"); var ramNote = F<TextBlock>("RamNote");
            ramBtn.Click += (s, e) =>
            {
                ramBtn.IsEnabled = false; ramNote.Text = "Чищу…";
                Bg.Run(() =>
                {
                    long before = Tune.FreeRamMB(); int cnt; long mb = Tune.FlushRam("", out cnt);
                    W.Dispatcher.BeginInvoke(new Action(() =>
                    {
                        ramBtn.IsEnabled = true;
                        ramNote.Text = "Готово: у " + cnt + " программ убрано ~" + mb + " МБ из занятой памяти. Свободно: " + before + " → " + Tune.FreeRamMB() + " МБ.";
                    }));
                });
            };

            string dir = Path.GetDirectoryName(Shortcut.ExePath);
            F<TextBlock>("InstallPath").Text = dir;
            F<TextBlock>("DataPath").Text = Store.Dir;
            F<Button>("OpenDir").Click += (s, e) => Open(dir);
            F<Button>("OpenData").Click += (s, e) => Open(Store.Dir);
            F<TextBlock>("VerLine").Text = "Gula Fast " + System.Reflection.Assembly.GetExecutingAssembly().GetName().Version.ToString(2) + " · github.com/disolovev169-lgtm/GulaFast";
        }

        static void Open(string dir) { try { Process.Start(new ProcessStartInfo("explorer.exe", "\"" + dir + "\"") { UseShellExecute = true }); } catch { } }

        FrameworkElement ThemeCard(Theme.Pal p, bool selected)
        {
            Func<string, Color> c = h => (Color)ColorConverter.ConvertFromString(h);
            var card = new Border { Margin = new Thickness(5), CornerRadius = new CornerRadius(14), BorderThickness = new Thickness(2), Cursor = System.Windows.Input.Cursors.Hand,
                BorderBrush = selected ? (Brush)R["Accent"] : (Brush)R["Stroke"], Background = (Brush)R["Surface"], Padding = new Thickness(8) };
            var sp = new StackPanel();
            // мини-окно: фон, панель слева, полоска акцента и кнопка
            var mini = new Border { Height = 74, CornerRadius = new CornerRadius(9), Background = new SolidColorBrush(c(p.Bg)), BorderBrush = new SolidColorBrush(c(p.Stroke)), BorderThickness = new Thickness(1), ClipToBounds = true };
            var g = new Grid();
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(30) }); g.ColumnDefinitions.Add(new ColumnDefinition());
            var side = new Border { Background = new SolidColorBrush(c(p.Surface)) };
            var dots = new StackPanel { Margin = new Thickness(6, 8, 6, 0) };
            for (int i = 0; i < 3; i++) dots.Children.Add(new Border { Height = 6, CornerRadius = new CornerRadius(3), Margin = new Thickness(0, 0, 0, 5), Background = new SolidColorBrush(i == 0 ? c(p.Accent) : c(p.Stroke2)) });
            side.Child = dots; g.Children.Add(side);
            var body = new StackPanel { Margin = new Thickness(8, 10, 8, 0) };
            Grid.SetColumn(body, 1);
            body.Children.Add(new Border { Height = 7, Width = 46, HorizontalAlignment = HorizontalAlignment.Left, CornerRadius = new CornerRadius(3), Background = new SolidColorBrush(c(p.Text)) });
            body.Children.Add(new Border { Height = 5, Width = 62, HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(0, 5, 0, 0), CornerRadius = new CornerRadius(3), Background = new SolidColorBrush(c(p.Muted)) });
            var grad = new LinearGradientBrush(c(p.G1), c(p.G2), 0);
            body.Children.Add(new Border { Height = 16, Width = 54, HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(0, 10, 0, 0), CornerRadius = new CornerRadius(5), Background = grad });
            g.Children.Add(body);
            mini.Child = g; sp.Children.Add(mini);
            var title = new DockPanel { Margin = new Thickness(2, 8, 2, 0) };
            if (selected) { var ok = new TextBlock { Text = "", FontFamily = (FontFamily)R["Icons"], Foreground = (Brush)R["Accent"], VerticalAlignment = VerticalAlignment.Center }; DockPanel.SetDock(ok, Dock.Right); title.Children.Add(ok); }
            title.Children.Add(new TextBlock { Text = p.Name, FontSize = 12.5, FontWeight = FontWeights.SemiBold, TextTrimming = TextTrimming.CharacterEllipsis });
            sp.Children.Add(title);
            card.Child = sp;
            card.MouseEnter += (s, e) => { if (!selected) card.BorderBrush = (Brush)R["Stroke2"]; };
            card.MouseLeave += (s, e) => { if (!selected) card.BorderBrush = (Brush)R["Stroke"]; };
            card.MouseLeftButtonUp += (s, e) =>
            {
                if (selected) return;
                Sounds.Click();
                AppSettings.Set("theme", p.Id);
                Restart();
            };
            return card;
        }

        /// Перезапуск окна в новой теме: новая копия ждёт, пока эта закроется, и открывается сразу на «Настройках».
        void Restart()
        {
            try
            {
                Process.Start(new ProcessStartInfo(Shortcut.ExePath, "--wait-pid " + Process.GetCurrentProcess().Id + " --settings") { UseShellExecute = false });
                Application.Current.Shutdown();
            }
            catch { }
        }
    }
}
