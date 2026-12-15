namespace WallPro;

/// <summary>15 Dec 2026: what this server is started as (environment WALLPRO_ROLE).
/// <list type="bullet">
/// <item>(none) = a Wall Pro controller with the whole suite;</item>
/// <item>"booking" = a RoomBook server only (1.9);</item>
/// <item>"signage" = a Sign Pro server only (on-premise Linux or Windows);</item>
/// <item>"signage-cloud" (or "booking-cloud") = the same, as one customer's container in Hipersign's cloud.</item>
/// </list></summary>
public static class ServerRole
{
    static string Raw => (Environment.GetEnvironmentVariable("WALLPRO_ROLE") ?? "").Trim().ToLowerInvariant();
    /// <summary>The one product this server runs, or null for the whole suite.</summary>
    public static string? Only => Raw switch { "booking" or "booking-cloud" => "booking", "signage" or "signage-cloud" => "signage", _ => null };
    public static bool Cloud => Raw.EndsWith("-cloud");
    static readonly string[] Blocked = { "/api/updates", "/api/engine", "/api/maintenance", "/api/rollouts", "/api/central", "/api/firewall", "/api/hw", "/api/snmp", "/api/system/power", "/api/security/cert", "/api/brand" };
    public static bool CloudBlocked(string path) => Blocked.Any(b => path.StartsWith(b, StringComparison.OrdinalIgnoreCase));
}
