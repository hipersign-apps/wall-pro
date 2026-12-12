namespace WallPro;

/// <summary>12 Dec 2026: small facts about media library files.</summary>
public static class MediaInfo
{
    /// <summary>Width and height of a PNG, JPEG, GIF or BMP from its first bytes (0, 0 when unknown).</summary>
    public static (int w, int h) ImageSize(string path)
    {
        try
        {
            using var f = File.OpenRead(path); var b = new byte[Math.Min(f.Length, 512 * 1024)]; var n = f.Read(b, 0, b.Length);
            if (n > 24 && b[0] == 0x89 && b[1] == 'P' && b[2] == 'N' && b[3] == 'G') return (BE(b, 16), BE(b, 20));
            if (n > 10 && b[0] == 'G' && b[1] == 'I' && b[2] == 'F') return (b[6] | b[7] << 8, b[8] | b[9] << 8);
            if (n > 26 && b[0] == 'B' && b[1] == 'M') return (BitConverter.ToInt32(b, 18), Math.Abs(BitConverter.ToInt32(b, 22)));
            if (n > 4 && b[0] == 0xFF && b[1] == 0xD8)
            {
                var i = 2;
                while (i + 9 < n)
                {
                    if (b[i] != 0xFF) { i++; continue; }
                    var m = b[i + 1]; var len = b[i + 2] << 8 | b[i + 3];
                    if (m is >= 0xC0 and <= 0xCF && m is not (0xC4 or 0xC8 or 0xCC)) return (b[i + 7] << 8 | b[i + 8], b[i + 5] << 8 | b[i + 6]);
                    i += 2 + len;
                }
            }
        }
        catch { }
        return (0, 0);
    }
    static int BE(byte[] b, int o) => b[o] << 24 | b[o + 1] << 16 | b[o + 2] << 8 | b[o + 3];
    public static List<string> CleanTags(IEnumerable<string?> tags) => tags.Select(t => (t ?? "").Trim()).Where(t => t.Length is > 0 and <= 30).Distinct(StringComparer.OrdinalIgnoreCase).Take(20).ToList();
    public static bool Expired(Source s) => !string.IsNullOrEmpty(s.Expires) && DateTime.TryParseExact(s.Expires, "yyyy-MM-dd", null, System.Globalization.DateTimeStyles.None, out var d) && DateTime.Now.Date > d;
}
