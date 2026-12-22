namespace DeathLottery
{
    public static class DeathLotteryApi
    {
        public static bool IsEnabled() => ModConfig.Enabled != null && ModConfig.Enabled.Value;
        static bool Ready => Manager.Instance && Manager.Instance.Active;
        /// <summary>Spins left, 0 when the wheel is off, -1 while the level is still starting.</summary>
        public static int SpinsLeft() => Ready ? Manager.Instance.State.Left : IsEnabled() && !(Manager.Instance && Manager.Instance.Started) ? -1 : 0;
        public static int JackpotCount() => Ready ? Manager.Instance.State.Jackpots : 0;
        public static bool JackpotPossible() => SpinsLeft() > 0 && (Manager.Host ? Manager.Instance.Configured : Manager.Instance.State.Layout).Weights[(int)Prize.Resurrection] > 0;
    }
}
