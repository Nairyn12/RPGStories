namespace Game.RPG
{
    /// <summary>
    /// —нимок состо€ни€ модальных окон. ѕубликуетс€ при каждом изменении.
    /// </summary>
    public struct ModalSnapshot
    {
        public ModalType CurrentSystem;
        public ModalType CurrentInfo;
        public ModalType CurrentInteractive;

        public bool HasSystem => CurrentSystem != ModalType.None;
        public bool HasInfo => CurrentInfo != ModalType.None;
        public bool HasInteractive => CurrentInteractive != ModalType.None;
        public bool HasAny => HasSystem || HasInfo || HasInteractive;
        public ModalType FrontWindow => HasSystem ? CurrentSystem : HasInteractive ? CurrentInteractive : CurrentInfo;
        public bool UsesGamepadPointer => FrontWindow != ModalType.None && FrontWindow != ModalType.Dialogue && FrontWindow != ModalType.Lockpick;

        /// <summary>»гра на паузе? System (Death) и Info Ч да, Interactive Ч нет.</summary>
        public bool IsPaused => HasSystem || HasInfo;

        /// <summary>HUD и Hotbar должны быть видны?</summary>
        public bool ShowHUD => !HasInfo && !HasInteractive;

        /// <summary>Prompt (подсказки взаимодействи€) должен быть виден?</summary>
        public bool ShowPrompts => !HasAny;
    }
}