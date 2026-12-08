// Gula Fast — автоопределение запуска игры (только в окне программы).
using System;
using System.Collections.Generic;
using System.Threading;

namespace GameBoost
{
    /// Следит за запуском игр из списка Gula Fast. Когда игра появилась без нашего участия — вызывает onFound.
    class GameWatcher
    {
        public static bool AutoOn { get { return AppSettings.Get("autoplay", "0") == "1"; } }
        readonly Func<List<Game>> games; readonly Action<Game> onFound; readonly Func<bool> busy;
        readonly HashSet<string> alive = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        volatile bool stop;

        public GameWatcher(Func<List<Game>> games, Func<bool> busy, Action<Game> onFound) { this.games = games; this.busy = busy; this.onFound = onFound; }
        public void Stop() { stop = true; }

        public void Start()
        {
            Bg.Run(() =>
            {
                bool first = true;
                while (!stop)
                {
                    try
                    {
                        if (AutoOn)
                        {
                            var names = Tune.RunningNames();
                            var list = games();
                            foreach (var g in list)
                            {
                                var n = g.ProcName;
                                if (string.IsNullOrEmpty(n)) continue;
                                bool up = names.Contains(n);
                                if (!up) { alive.Remove(n); continue; }
                                if (alive.Add(n) && !first && !busy())
                                {
                                    Thread.Sleep(4000);   // дать игре дойти до окна
                                    onFound(g);
                                }
                            }
                            first = false;   // игры, которые уже шли в момент включения, не трогаем
                        }
                    }
                    catch { }
                    for (int i = 0; i < 10 && !stop; i++) Thread.Sleep(500);
                }
            });
        }
    }
}
