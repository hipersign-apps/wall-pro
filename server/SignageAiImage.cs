using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace WallPro;

/// <summary>
/// 18 Dec 2026 (Sign Pro R4, Private AI add-on): pictures made by an image model on site, so neither the words nor the
/// pictures leave the customer's network. The model runs on the V-Server's graphics card or on the Hipersign AI box,
/// behind one of the two usual interfaces:
/// <list type="bullet">
/// <item>"openai": POST /v1/images/generations (stable-diffusion.cpp server, LocalAI, other OpenAI-style servers);</item>
/// <item>"a1111": POST /sdapi/v1/txt2img (AUTOMATIC1111 / Forge / SD.Next WebUI with --api).</item>
/// </list>
/// The picture goes into the media library (folder "AI pictures"), ready for a playlist or the slide designer.
/// </summary>
public class SignageAiImage
{
    readonly Store _store; readonly Licence _lic;
    static readonly HttpClient Http = new() { Timeout = TimeSpan.FromMinutes(5) };
    public SignageAiImage(Store store, Licence lic) { _store = store; _lic = lic; }
    Settings S => _store.Settings;
    public bool Ready => S.AiImageUrl.Length > 0;
    public string? Blocked() => _lic.Ai().Allowed ? null : "Making pictures with AI is part of the Private AI add-on. " + _lic.Ai().Message;
    public object Status() => new { allowed = _lic.Ai().Allowed, ready = Ready, kind = S.AiImageKind, url = S.AiImageUrl, hasKey = !string.IsNullOrEmpty(S.AiImageKey),
        message = !_lic.Ai().Allowed ? Blocked() : Ready ? "Pictures are made by the image model on your own network." : "No image model is set up yet: an administrator adds its address (V-Server graphics card or the Hipersign AI box)." };

    public static readonly Dictionary<string, string> Styles = new()
    {
        ["photo"] = "professional product photograph, natural light, sharp focus, high detail",
        ["food"] = "appetising food photography, top view, soft daylight, shallow depth of field",
        ["flat"] = "clean flat vector illustration, simple shapes, bold colours",
        ["3d"] = "3D render, soft studio lighting, glossy, modern",
        ["poster"] = "bold modern advertising poster background, vibrant gradient, abstract shapes",
        ["festive"] = "festive celebration background, warm lights, decorative, joyful",
    };
    public static (int w, int h) Size(string shape) => shape switch { "portrait" => (768, 1344), "square" => (1024, 1024), _ => (1344, 768) };

    public async Task<(byte[] png, string used)> Make(string prompt, string style, string shape, CancellationToken ct)
    {
        if (!Ready) throw new InvalidOperationException("No image model is set up yet.");
        var full = prompt + (Styles.TryGetValue(style, out var st) ? ", " + st : "") + ", no text, no letters, no watermark";
        var (w, h) = Size(shape); var url = S.AiImageUrl.TrimEnd('/'); var key = Secrets.Unprotect(S.AiImageKey) ?? "";
        HttpRequestMessage req;
        if (S.AiImageKind == "a1111")
            req = new HttpRequestMessage(HttpMethod.Post, url + "/sdapi/v1/txt2img") { Content = new StringContent(JsonSerializer.Serialize(new { prompt = full, negative_prompt = "text, letters, words, watermark, logo, blurry, distorted, deformed hands", width = w, height = h, steps = 24, cfg_scale = 6.5, batch_size = 1 }), Encoding.UTF8, "application/json") };
        else
            req = new HttpRequestMessage(HttpMethod.Post, url + "/v1/images/generations") { Content = new StringContent(JsonSerializer.Serialize(new { prompt = full, n = 1, size = $"{w}x{h}", response_format = "b64_json" }), Encoding.UTF8, "application/json") };
        if (key.Length > 0) req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", key);
        using var r = await Http.SendAsync(req, ct);
        var txt = await r.Content.ReadAsStringAsync(ct);
        if (!r.IsSuccessStatusCode) throw new InvalidOperationException($"The image model answered {(int)r.StatusCode}: {(txt.Length > 200 ? txt[..200] : txt)}");
        var j = JsonNode.Parse(txt);
        var b64 = S.AiImageKind == "a1111" ? (string?)j?["images"]?[0] : (string?)j?["data"]?[0]?["b64_json"];
        if (string.IsNullOrEmpty(b64)) throw new InvalidOperationException("The image model sent no picture.");
        if (b64.Contains(',')) b64 = b64[(b64.IndexOf(',') + 1)..];
        var bytes = Convert.FromBase64String(b64);
        bool png = bytes.Length > 8 && bytes[0] == 0x89 && bytes[1] == 0x50, jpg = bytes.Length > 3 && bytes[0] == 0xFF && bytes[1] == 0xD8;
        if (!png && !jpg) throw new InvalidOperationException("The image model sent something that is not a picture.");
        return (bytes, full);
    }
}
