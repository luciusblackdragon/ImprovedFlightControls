// =====================================================================================
// FlightStatus.cs - the small status line shown on the flight HUD (no game code)
// -------------------------------------------------------------------------------------
// IN PLAIN ENGLISH
//   Auto-level tells the HUD what to show here ("AUTO-LEVEL ON", or a short message after
//   pressing a key); safe landing has its own line ("SAFE LANDING ON/OFF"). The HUD part
//   (Game\GroundAltimeter.cs) reads them ten times a second.
// =====================================================================================
namespace ImprovedFlightControls;

internal static class FlightStatus
{
    private static volatile string? _steady;
    private static volatile string? _flash;
    private static long _flashUntil;

    /// <summary>Shown for as long as it's set (null = nothing).</summary>
    public static string? Steady { get => _steady; set => _steady = value; }

    private static volatile string? _landing;
    /// <summary>Safe landing's own line ("SAFE LANDING ON/OFF"), shown in its own box. Null = hidden.</summary>
    public static string? Landing { get => _landing; set => _landing = value; }

    /// <summary>Shows a message for a couple of seconds, over the steady one.</summary>
    public static void Flash(string message, int milliseconds = 2500)
    {
        _flash = message;
        Interlocked.Exchange(ref _flashUntil, Environment.TickCount64 + milliseconds);
    }

    /// <summary>A message that stays until replaced (e.g. "press the new key").</summary>
    public static void Hold(string message)
    {
        _flash = message;
        Interlocked.Exchange(ref _flashUntil, long.MaxValue);
    }

    public static void ClearFlash() => Interlocked.Exchange(ref _flashUntil, 0);

    /// <summary>What to show right now, or null for nothing.</summary>
    public static string? Current =>
        Environment.TickCount64 < Interlocked.Read(ref _flashUntil) ? _flash : _steady;
}
