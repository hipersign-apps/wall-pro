namespace WallPro;

/// <summary>
/// 18 Dec 2026 (Sign Pro R3, competitor plan row 5): Canva import. A Canva design's share link becomes a playlist item
/// that plays the design (pictures, animations and videos) through Canva's own embed player. Canva's "edit" links need
/// a Canva sign-in, so only view, watch and embed links are taken. For screens without internet the person downloads
/// the design from Canva as MP4, PNG or PDF and drops it in the media library (the console says so).
/// </summary>
public static class Canva
{
    static readonly System.Text.RegularExpressions.Regex Rx = new(@"^https?://(?:www\.)?canva\.com/design/([A-Za-z0-9_-]{6,40})(?:/([A-Za-z0-9_-]{6,40}))?/(view|watch|edit|present)\b", System.Text.RegularExpressions.RegexOptions.IgnoreCase);
    public static bool Is(string url) => Uri.TryCreate(url, UriKind.Absolute, out var u) && (u.Host.Equals("canva.com", StringComparison.OrdinalIgnoreCase) || u.Host.EndsWith(".canva.com", StringComparison.OrdinalIgnoreCase) || u.Host.Equals("canva.link", StringComparison.OrdinalIgnoreCase));
    /// <summary>The embed address for a Canva link, or a message for the person.</summary>
    public static (string? url, string? error) Embed(string url)
    {
        url = (url ?? "").Trim();
        if (Uri.TryCreate(url, UriKind.Absolute, out var u0) && u0.Host.Equals("canva.link", StringComparison.OrdinalIgnoreCase))
            return (null, "Open the canva.link address in a browser and paste the long canva.com/design/… address it opens.");
        var m = Rx.Match(url);
        if (!m.Success) return (null, "That is not a Canva design link. In Canva: Share → More → Embed (or a view-only link), then paste it here.");
        if (m.Groups[3].Value.Equals("edit", StringComparison.OrdinalIgnoreCase) || !m.Groups[2].Success)
            return (null, "That is Canva's editing link, which needs a Canva sign-in. In Canva: Share → More → Embed (or \"Public view link\"), then paste that link.");
        return ($"https://www.canva.com/design/{m.Groups[1].Value}/{m.Groups[2].Value}/view?embed", null);
    }
}
