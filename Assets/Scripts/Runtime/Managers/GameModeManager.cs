using System;

namespace TheLastEmpire
{
    public enum GameMode
    {
        Survival = 0,
        Tutorial = 1,
        Story = 2
    }

    /// <summary>
    /// Tracks the active game mode selected from the Main Menu (Tutorial / Survival / Story)
    /// across scene transitions so WorldMapManager, TutorialManager, and future Story systems
    /// can query it consistently.
    /// </summary>
    public static class GameModeManager
    {
        public static GameMode CurrentMode { get; private set; } = GameMode.Survival;

        public static bool IsSurvival => CurrentMode == GameMode.Survival;
        public static bool IsTutorial => CurrentMode == GameMode.Tutorial;
        public static bool IsStory => CurrentMode == GameMode.Story;

        public static event Action<GameMode> OnModeChanged;

        public static void SetMode(GameMode mode)
        {
            if (CurrentMode == mode) return;
            CurrentMode = mode;
            OnModeChanged?.Invoke(mode);
        }
    }
}
