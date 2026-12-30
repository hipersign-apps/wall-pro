namespace WallPro;

/// <summary>15 Dec 2026: what this server is started as (environment WALLPRO_ROLE).
/// <list type="bullet">
/// <item>(none) = a Wall Pro controller with the whole suite;</item>
/// <item>"booking" = a RoomBook server only (1.9);</item>
/// <item>"signage" = a Sign Pro server only (on-premise Linux or Windows);</item>
/// <item>"queue" or "queue-cloud" = a Queue Pro server only (25 Dec 2026);</item>
/// <item>"signage-cloud" (or "booking-cloud") = the same, as one customer's container in Hipersign's cloud.</item>
/// <item>"wayfinding" (or "wayfinding-cloud") = a Way Pro server only (24 Dec 2026).</item>
/// </list></summary>
public static class ServerRole
{
    static string Raw => (Environment.GetEnvironmentVariable("WALLPRO_ROLE") ?? "").Trim().ToLowerInvariant();
    /// <summary>The one product this server runs, or null for the whole suite.</summary>
    public static string? Only => Raw switch { "booking" or "booking-cloud" => "booking", "signage" or "signage-cloud" => "signage", "queue" or "queue-cloud" => "queue", "wayfinding" or "wayfinding-cloud" => "wayfinding", _ => null };
    public static bool Cloud => Raw.EndsWith("-cloud");
    /// <summary>16 Dec 2026 (R1): a Sign Pro Cloud customer on the free plan (3 screens, 1 GB, Standard features without
    /// the paid ones), set by the host (customers/&lt;name&gt;.env PLAN=free). A bought licence key replaces it.</summary>
    public static bool CloudFree => Cloud && (Environment.GetEnvironmentVariable("SIGNPRO_PLAN") ?? "").Trim().ToLowerInvariant() == "free";
    public const int FreeScreens = 3;
    public const long FreeBytes = 1L << 30;           // 1 GB of content
    public const long FreeFileBytes = 100L << 20;     // 100 MB per file
    /// <summary>Paid cloud plans: 1 GB of content per licensed screen (30 Dec 2026, Adipoly; was 5 GB).</summary>
    public const long CloudBytesPerScreen = 1L << 30;
    static readonly string[] Blocked = { "/api/updates", "/api/engine", "/api/maintenance", "/api/rollouts", "/api/central", "/api/firewall", "/api/hw", "/api/snmp", "/api/system/power", "/api/security/cert", "/api/brand" };
    public static bool CloudBlocked(string path) => Blocked.Any(b => path.StartsWith(b, StringComparison.OrdinalIgnoreCase));
}
