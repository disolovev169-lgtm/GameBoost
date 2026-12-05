// Общее для GameBoost и установщика.
namespace GameBoost
{
    static class Shared
    {
        /// Версия «языка» службы-помощника. Увеличивать ТОЛЬКО когда меняется код службы
        /// (Agent / HwApply / Etw / Cooler / Profile). Обычные обновления GameBoost службу не трогают —
        /// и Windows не спрашивает разрешение заново.
        public const int ServiceProtocol = 5;   // 3: отдельный GameBoostHelper.exe; 4: команда TASKBAR (положение панели через моды Windhawk); 5: FPS по методу Fraps
    }
}
