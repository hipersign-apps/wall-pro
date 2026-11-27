// Hipersign Wall Pro control API client for C# / .NET 6+ (one file, no packages). Also a starting point for
// Crestron SIMPL# Pro modules.
//
//   var wall = new WallProClient("http://192.168.1.50:8080", apiKey: "paste the key from System > Control");
//   var status = await wall.StatusAsync();            // JsonElement
//   await wall.RecallAsync("Morning shift");
//   string reply = await wall.CommandAsync("SCREENS ON ALL");
//
// Errors throw WallProException with the controller's message. API description: <controller>/api/openapi.json
using System;
using System.Collections.Generic;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using System.Threading.Tasks;

namespace Hipersign.WallPro
{
    public class WallProException : Exception
    {
        public int Status { get; }
        public WallProException(int status, string message) : base($"{status}: {message}") { Status = status; }
    }

    public sealed class WallProClient : IDisposable
    {
        readonly HttpClient _http;
        public string? Token { get; private set; }

        /// <param name="baseUrl">http://controller:8080 (or https://controller:8443; its certificate is self-signed, so it is accepted).</param>
        public WallProClient(string baseUrl, string? apiKey = null, TimeSpan? timeout = null)
        {
            var handler = new HttpClientHandler { ServerCertificateCustomValidationCallback = (_, _, _, _) => true };
            _http = new HttpClient(handler) { BaseAddress = new Uri(baseUrl.TrimEnd('/') + "/"), Timeout = timeout ?? TimeSpan.FromSeconds(15) };
            _http.DefaultRequestHeaders.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
            if (!string.IsNullOrEmpty(apiKey)) _http.DefaultRequestHeaders.Add("X-Api-Key", apiKey);
        }

        public async Task<JsonElement> RequestAsync(HttpMethod method, string path, object? body = null)
        {
            var bytes = await RawAsync(method, path, body);
            return bytes.Length == 0 ? default : JsonDocument.Parse(bytes).RootElement.Clone();
        }

        public async Task<byte[]> RawAsync(HttpMethod method, string path, object? body = null)
        {
            using var req = new HttpRequestMessage(method, path.TrimStart('/'));
            if (body != null) req.Content = new StringContent(JsonSerializer.Serialize(body), Encoding.UTF8, "application/json");
            using var r = await _http.SendAsync(req);
            var bytes = await r.Content.ReadAsByteArrayAsync();
            if (!r.IsSuccessStatusCode)
            {
                var msg = r.ReasonPhrase ?? "";
                try { using var d = JsonDocument.Parse(bytes); if (d.RootElement.TryGetProperty("error", out var e)) msg = e.GetString() ?? msg; } catch { }
                throw new WallProException((int)r.StatusCode, msg);
            }
            return bytes;
        }

        public async Task<JsonElement> LoginAsync(string username, string password, string? code = null)
        {
            var r = await RequestAsync(HttpMethod.Post, "api/login", new { username, password });
            if (r.TryGetProperty("needCode", out var nc) && nc.GetBoolean())
            {
                if (code == null) throw new WallProException(401, "This account uses two-step sign-in: pass the code");
                r = await RequestAsync(HttpMethod.Post, "api/login/code", new { ticket = r.GetProperty("ticket").GetString(), code });
            }
            Token = r.GetProperty("token").GetString();
            _http.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", Token);
            return r;
        }

        // status
        public Task<JsonElement> StatusAsync() => RequestAsync(HttpMethod.Get, "api/status");
        public Task<JsonElement> HealthAsync() => RequestAsync(HttpMethod.Get, "api/health");
        public Task<JsonElement> StateAsync() => RequestAsync(HttpMethod.Get, "api/state");
        public Task<byte[]> SnapshotAsync(int width = 1280) => RawAsync(HttpMethod.Get, $"api/engine/snapshot?w={width}");
        public Task<byte[]> SourcePictureAsync(string id, int width = 1280) => RawAsync(HttpMethod.Get, $"api/sources/{Uri.EscapeDataString(id)}/picture?w={width}");

        // control
        public async Task<string> CommandAsync(string line) => (await RequestAsync(HttpMethod.Post, "api/command", new { cmd = line })).GetProperty("reply").GetString() ?? "";
        public Task<JsonElement> RecallAsync(string layoutNameOrId) => RequestAsync(HttpMethod.Post, "api/recall", new { layout = layoutNameOrId, id = layoutNameOrId });
        public Task<JsonElement> TourAsync(bool on, IEnumerable<string>? layouts = null, int? seconds = null)
            => RequestAsync(HttpMethod.Put, "api/tour", layouts == null ? (object)new { on } : new { on, layouts, sec = seconds ?? 30 });
        public Task<JsonElement> VolumeAsync(int volume) => RequestAsync(HttpMethod.Put, "api/audio", new { volume });
        public Task<JsonElement> MuteAsync(bool mute) => RequestAsync(HttpMethod.Put, "api/audio", new { mute });
        public Task<JsonElement> ScreensAsync(bool on, IEnumerable<string>? ids = null) => RequestAsync(HttpMethod.Post, "api/screens/power", ids == null ? (object)new { on } : new { on, ids });
        public Task<JsonElement> PdfPageAsync(string sourceId, int delta) => RequestAsync(HttpMethod.Post, $"api/sources/{Uri.EscapeDataString(sourceId)}/page", new { delta });

        // layouts and sources
        public Task<JsonElement> CreateLayoutAsync(string name, object windows, string desc = "") => RequestAsync(HttpMethod.Post, "api/layouts", new { name, desc, wins = windows });
        public Task<JsonElement> DeleteLayoutAsync(string id) => RequestAsync(HttpMethod.Delete, $"api/layouts/{Uri.EscapeDataString(id)}");
        public Task<JsonElement> AddSourceAsync(object source) => RequestAsync(HttpMethod.Post, "api/sources", source);
        public Task<JsonElement> DeleteSourceAsync(string id) => RequestAsync(HttpMethod.Delete, $"api/sources/{Uri.EscapeDataString(id)}");

        // meeting room
        public Task<JsonElement> RoomAsync() => RequestAsync(HttpMethod.Get, "api/room");
        public Task<JsonElement> EndMeetingAsync() => RequestAsync(HttpMethod.Post, "api/room/end");
        public Task<JsonElement> StopShareAsync(int slot = -1) => RequestAsync(HttpMethod.Post, "api/room/stop", new { slot });

        public void Dispose() => _http.Dispose();
    }
}
