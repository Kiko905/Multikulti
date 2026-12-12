namespace Multikulti
{
    /// <summary>
    /// Switch for the editor debug texts drawn with OnGUI over the game: building queue labels, the wave state
    /// line and the need state line (SCRUM-122). Hidden by default, so the demo shows only the real HUD;
    /// F1 (WaveLoopDebugInput) shows them while testing.
    /// </summary>
    public static class DebugOverlay
    {
        public static bool Visible { get; set; }

        public static void Toggle() => Visible = !Visible;
    }
}
