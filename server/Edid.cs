namespace WallPro;

/// <summary>
/// 1.0 EDID: decode an EDID (VESA E-EDID 1.3/1.4 base block and CTA-861 extension) into plain facts, and build
/// EDIDs for capture inputs (presets such as 1080p60 or 4K60) and for controller outputs (any resolution, e.g. an
/// LED processor's input size, using CVT reduced blanking so Windows offers it as the native mode).
/// </summary>
public static class Edid
{
    public record Preset(string Id, string Label, int W, int H, int Hz);

    /// <summary>Input presets for capture cards: what the input tells the laptop or player plugged into it.</summary>
    public static readonly Preset[] InputPresets =
    {
        new("1080p60", "1920×1080 at 60 Hz (most compatible)", 1920, 1080, 60),
        new("1080p50", "1920×1080 at 50 Hz", 1920, 1080, 50),
        new("720p60", "1280×720 at 60 Hz", 1280, 720, 60),
        new("1200p60", "1920×1200 at 60 Hz (laptops with 16:10 screens)", 1920, 1200, 60),
        new("1440p60", "2560×1440 at 60 Hz", 2560, 1440, 60),
        new("4k30", "3840×2160 at 30 Hz (4K, HDMI 1.4)", 3840, 2160, 30),
        new("4k60", "3840×2160 at 60 Hz (4K, HDMI 2.0; 4K capture cards only)", 3840, 2160, 60),
    };

    record Timing(int Clk10k, int Ha, int Hfp, int Hsw, int Hbp, int Va, int Vfp, int Vsw, int Vbp, byte Flags, int Vic);

    // CTA-861 timings (flags 0x1E: digital separate sync, +H +V).
    static readonly Dictionary<string, Timing> Cta = new()
    {
        ["1080p60"] = new(14850, 1920, 88, 44, 148, 1080, 4, 5, 36, 0x1E, 16),
        ["1080p50"] = new(14850, 1920, 528, 44, 148, 1080, 4, 5, 36, 0x1E, 31),
        ["720p60"] = new(7425, 1280, 110, 40, 220, 720, 5, 5, 20, 0x1E, 4),
        ["4k30"] = new(29700, 3840, 176, 88, 296, 2160, 8, 10, 72, 0x1E, 95),
        ["4k60"] = new(59400, 3840, 176, 88, 296, 2160, 8, 10, 72, 0x1E, 97),
    };

    /// <summary>CVT reduced blanking (v1) timing for any size; refresh close to the asked rate.</summary>
    static Timing Cvt(int w, int h, int hz)
    {
        w = w / 8 * 8;
        const double minVbi = 460; // µs
        int vsync = Math.Abs((double)w / h - 4.0 / 3) < 0.01 ? 4 : Math.Abs((double)w / h - 16.0 / 9) < 0.01 ? 5 : Math.Abs((double)w / h - 16.0 / 10) < 0.01 ? 6 : Math.Abs((double)w / h - 5.0 / 4) < 0.01 || Math.Abs((double)w / h - 15.0 / 9) < 0.01 ? 7 : 10;
        double hPeriod = (1000000.0 / hz - minVbi) / h;
        int vbi = (int)(minVbi / hPeriod) + 1;
        vbi = Math.Max(vbi, 3 + vsync + 6);
        int vTotal = h + vbi, hTotal = w + 160;
        long clk = (long)(0.25 * Math.Floor((double)hz * vTotal * hTotal / 250000.0) * 100); // in 10 kHz units
        return new((int)clk, w, 48, 32, 80, h, 3, vsync, vbi - 3 - vsync, 0x1A, 0);
    }

    static byte[] Dtd(Timing t, int mmW, int mmH)
    {
        int hb = t.Hfp + t.Hsw + t.Hbp, vb = t.Vfp + t.Vsw + t.Vbp;
        var d = new byte[18];
        d[0] = (byte)(t.Clk10k & 0xFF); d[1] = (byte)(t.Clk10k >> 8);
        d[2] = (byte)(t.Ha & 0xFF); d[3] = (byte)(hb & 0xFF); d[4] = (byte)(((t.Ha >> 8) << 4) | (hb >> 8));
        d[5] = (byte)(t.Va & 0xFF); d[6] = (byte)(vb & 0xFF); d[7] = (byte)(((t.Va >> 8) << 4) | (vb >> 8));
        d[8] = (byte)(t.Hfp & 0xFF); d[9] = (byte)(t.Hsw & 0xFF); d[10] = (byte)(((t.Vfp & 0xF) << 4) | (t.Vsw & 0xF));
        d[11] = (byte)(((t.Hfp >> 8) << 6) | ((t.Hsw >> 8) << 4) | ((t.Vfp >> 4) << 2) | (t.Vsw >> 4));
        d[12] = (byte)(mmW & 0xFF); d[13] = (byte)(mmH & 0xFF); d[14] = (byte)(((mmW >> 8) << 4) | (mmH >> 8));
        d[17] = t.Flags;
        return d;
    }

    static byte[] Text(byte tag, string s)
    {
        var d = new byte[18]; d[3] = tag;
        var b = System.Text.Encoding.ASCII.GetBytes(s.Length > 13 ? s[..13] : s);
        for (int i = 0; i < 13; i++) d[5 + i] = i < b.Length ? b[i] : i == b.Length ? (byte)0x0A : (byte)0x20;
        return d;
    }

    static void Sum(byte[] blk, int off) { int s = 0; for (int i = 0; i < 127; i++) s += blk[off + i]; blk[off + 127] = (byte)((256 - s % 256) % 256); }

    /// <summary>Build a 256-byte EDID (base block + CTA-861 extension with audio and HDMI blocks).</summary>
    public static byte[] Build(string name, int w, int h, int hz, string? presetId = null)
    {
        var t = presetId != null && Cta.TryGetValue(presetId, out var ct) ? ct : Cta.Values.FirstOrDefault(x => x.Ha == w && x.Va == h && Math.Abs(x.Clk10k * 10000.0 / ((x.Ha + x.Hfp + x.Hsw + x.Hbp) * (double)(x.Va + x.Vfp + x.Vsw + x.Vbp)) - hz) < 0.6) ?? Cvt(w, h, hz);
        var e = new byte[256];
        byte[] hdr = { 0, 0xFF, 0xFF, 0xFF, 0xFF, 0xFF, 0xFF, 0 }; hdr.CopyTo(e, 0);
        e[8] = 0x22; e[9] = 0x13;                     // manufacturer "HPS" (Hipersign)
        e[10] = (byte)(w & 0xFF); e[11] = (byte)(h & 0xFF);
        e[12] = 1; e[16] = 1; e[17] = (byte)(DateTime.UtcNow.Year - 1990);
        e[18] = 1; e[19] = 3;                         // EDID 1.3
        e[20] = 0x80;                                 // digital input
        int mmW = 1210, mmH = Math.Max(1, (int)(1210.0 * h / w));
        e[21] = (byte)Math.Min(255, mmW / 10); e[22] = (byte)Math.Min(255, mmH / 10);
        e[23] = 0x78; e[24] = 0x0A;                   // gamma 2.2; RGB colour, preferred timing is native
        byte[] chroma = { 0xEE, 0x91, 0xA3, 0x54, 0x4C, 0x99, 0x26, 0x0F, 0x50, 0x54 }; chroma.CopyTo(e, 25);
        e[35] = 0x21; e[36] = 0x08; e[37] = 0;        // 640×480, 800×600, 1024×768
        byte[] std = { 0xD1, 0xC0, 0x81, 0xC0, 0x81, 0x80, 0x95, 0x00, 1, 1, 1, 1, 1, 1, 1, 1 }; std.CopyTo(e, 38);
        Dtd(t, Math.Min(4095, mmW), Math.Min(4095, mmH)).CopyTo(e, 54);
        var clkMhz = t.Clk10k / 100;
        // Range limits: 23–76 Hz, 15–200 kHz, up to the pixel clock needed (in 10 MHz steps).
        var rl = new byte[18]; rl[3] = 0xFD; rl[5] = 23; rl[6] = 76; rl[7] = 15; rl[8] = 200; rl[9] = (byte)Math.Min(255, Math.Max(17, clkMhz / 10 + 2)); rl[10] = 0; rl[11] = 0x0A;
        for (int i = 12; i < 18; i++) rl[i] = 0x20;
        rl.CopyTo(e, 72);
        Text(0xFC, name).CopyTo(e, 90);
        Text(0xFF, $"WP{w}{h}{hz}").CopyTo(e, 108);
        e[126] = 1; Sum(e, 0);

        // CTA-861 extension.
        int o = 128;
        e[o] = 0x02; e[o + 1] = 0x03; e[o + 3] = 0x71;   // basic audio, YCbCr 4:4:4 and 4:2:2, 1 native DTD
        var vics = new List<int>();
        if (t.Vic > 0) vics.Add(t.Vic | 0x80);
        foreach (var v in new[] { 97, 96, 95, 94, 93, 16, 31, 4, 19, 34, 2, 17 })
        {
            if (vics.Any(x => (x & 0x7F) == v)) continue;
            var vt = v switch { 97 => 59400, 96 => 59400, 95 => 29700, 94 => 29700, 93 => 29700, 16 => 14850, 31 => 14850, 34 => 7425, _ => 7425 };
            var big = v is >= 93 and <= 97;
            if (vt > t.Clk10k && big) continue;     // no 4K modes on a 1080p preset
            if (big && t.Ha < 3840) continue;
            vics.Add(v);
        }
        var blocks = new List<byte>();
        blocks.Add((byte)(0x40 | vics.Count)); blocks.AddRange(vics.Select(x => (byte)x));
        blocks.AddRange(new byte[] { 0x23, 0x09, 0x07, 0x07 });                // LPCM 2 ch, 32/44.1/48 kHz, 16/20/24 bit
        blocks.AddRange(new byte[] { 0x83, 0x01, 0x00, 0x00 });                // speakers: front left/right
        var tmds = Math.Min(340, Math.Max(165, clkMhz + 5)) / 5;
        blocks.AddRange(new byte[] { 0x67, 0x03, 0x0C, 0x00, 0x10, 0x00, 0x80, (byte)tmds }); // HDMI 1.4 VSDB
        if (t.Clk10k > 34000) blocks.AddRange(new byte[] { 0x67, 0xD8, 0x5D, 0xC4, 0x01, 120, 0x80, 0x00 }); // HDMI 2.0: 600 MHz, SCDC
        blocks.CopyTo(e, o + 4);
        e[o + 2] = (byte)(4 + blocks.Count);
        Sum(e, 128);
        return e;
    }

    public static byte[]? ForPreset(string id) => InputPresets.FirstOrDefault(p => p.Id == id) is Preset p ? Build("Hipersign " + p.Id.ToUpperInvariant(), p.W, p.H, p.Hz, p.Id) : null;

    /// <summary>Plain facts about an EDID, or null if it is not one.</summary>
    public static object? Decode(byte[]? e)
    {
        if (e == null || e.Length < 128 || e[0] != 0 || e[1] != 0xFF || e[7] != 0) return null;
        bool ok = true; for (int b = 0; b + 127 < e.Length && b < 128 * 4; b += 128) { int s = 0; for (int i = 0; i < 128; i++) s += e[b + i]; if (s % 256 != 0) ok = false; }
        int m = (e[8] << 8) | e[9];
        string mfr = new(new[] { (char)('A' - 1 + ((m >> 10) & 31)), (char)('A' - 1 + ((m >> 5) & 31)), (char)('A' - 1 + (m & 31)) });
        int product = e[10] | (e[11] << 8); uint serial = BitConverter.ToUInt32(e, 12);
        string? name = null, serialText = null; object? native = null;
        for (int d = 54; d < 126; d += 18)
        {
            if (e[d] == 0 && e[d + 1] == 0)
            {
                var txt = System.Text.Encoding.ASCII.GetString(e, d + 5, 13).Split('\n')[0].Trim();
                if (e[d + 3] == 0xFC) name = txt; else if (e[d + 3] == 0xFF) serialText = txt;
            }
            else if (native == null)
            {
                int clk = e[d] | (e[d + 1] << 8), ha = e[d + 2] | ((e[d + 4] >> 4) << 8), hb = e[d + 3] | ((e[d + 4] & 0xF) << 8);
                int va = e[d + 5] | ((e[d + 7] >> 4) << 8), vb = e[d + 6] | ((e[d + 7] & 0xF) << 8);
                double hz = clk * 10000.0 / Math.Max(1, (ha + hb) * (double)(va + vb));
                native = new { w = ha, h = va, hz = Math.Round(hz, 2), pixelClockMHz = clk / 100.0 };
            }
        }
        var vics = new List<int>(); bool audio = false, hdmi = false, hdmi2 = false;
        if (e.Length >= 256 && e[126] > 0 && e[128] == 0x02)
        {
            int end = 128 + e[130];
            for (int p = 132; p < end && p < 255;)
            {
                int tag = e[p] >> 5, len = e[p] & 31;
                if (tag == 2) for (int i = 1; i <= len; i++) vics.Add(e[p + i] & 0x7F);
                if (tag == 1) audio = true;
                if (tag == 3 && len >= 3) { if (e[p + 1] == 0x03 && e[p + 2] == 0x0C && e[p + 3] == 0) hdmi = true; if (e[p + 1] == 0xD8 && e[p + 2] == 0x5D && e[p + 3] == 0xC4) hdmi2 = true; }
                p += len + 1;
            }
        }
        string Vic(int v) => v switch { 4 => "720p60", 19 => "720p50", 16 => "1080p60", 31 => "1080p50", 34 => "1080p30", 32 => "1080p24", 5 => "1080i60", 20 => "1080i50", 93 => "4K24", 94 => "4K25", 95 => "4K30", 96 => "4K50", 97 => "4K60", 2 or 3 => "480p", 17 or 18 => "576p", _ => "VIC " + v };
        return new
        {
            manufacturer = mfr, product, serial = serialText ?? (serial == 0 ? null : serial.ToString()), name, version = $"{e[18]}.{e[19]}",
            native, modes = vics.Select(Vic).Distinct().ToList(), audio, hdmi = hdmi ? (hdmi2 ? "2.0" : "1.4") : null,
            size = e.Length, checksum = ok,
        };
    }
}
