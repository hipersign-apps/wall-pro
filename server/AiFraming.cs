namespace WallPro;

/// <summary>
/// 1.7 the camera follows the people.
///   Auto framing (any camera): every 2 seconds the faces in the room camera's picture give the part of the picture
///   to show: everyone, with head room and shoulders, in 16:9, no closer than 2.5× zoom. The wall (engine "framing"
///   message) and the laptop's call (the room's video-call page) both cut the picture to it and glide there.
///   Presenter tracking (PTZ cameras: ONVIF or VISCA over IP): every second the camera turns and zooms to keep the
///   presenter (the largest face) in the middle third; with nobody for 15 s it goes back to its home position.
/// Only face positions are used; nothing is kept.
/// </summary>
public class AiFraming : BackgroundService
{
    readonly Store _store;
    readonly Licence _licence;
    readonly Room _room;
    readonly Byom _byom;
    readonly EngineLink _link;
    readonly Onvif _onvif;
    readonly ILogger<AiFraming> _log;
    public static AiFraming? Instance;

    public AiFraming(Store store, Licence licence, Room room, Byom byom, EngineLink link, Onvif onvif, ILogger<AiFraming> log)
    { _store = store; _licence = licence; _room = room; _byom = byom; _link = link; _onvif = onvif; _log = log; Instance = this; }

    Source? Camera => _store.Settings.RoomCamera is string id ? _store.Sources.FirstOrDefault(x => x.Id == id) : null;
    bool Allowed => _store.Settings.AiOn && _licence.Ai().Allowed && AiFaces.Instance?.Available == true;
    public bool Framing => Allowed && _store.Settings.AiFraming && Camera != null;
    public bool Tracking => Allowed && _store.Settings.AiPtzTrack && Camera is Source c && (!string.IsNullOrWhiteSpace(c.Visca) || c.Ptz && c.Onvif != null);
    /// <summary>The camera picture is wanted (camera on the wall, a call holding it, or counting people keeps it running).</summary>
    bool CameraLive => _store.Settings is { RoomLayout: "camera", OnWall: "L-room" } || _byom.CameraSending || AiPresence.Instance?.WantsEngineCamera == true;

    string _state = "off", _detail = "";
    double[] _crop = { 0, 0, 0, 0 };
    DateTime _lastFaces = DateTime.MinValue, _trackSeen = DateTime.MinValue;
    bool _homed = true;
    public object Status() => new { state = _state, detail = _detail, crop = _crop };

    protected override async Task ExecuteAsync(CancellationToken ct)
    {
        bool wasFraming = false;
        var nextTrack = DateTime.MinValue;
        while (!ct.IsCancellationRequested)
        {
            await Task.Delay(1000, ct).ContinueWith(_ => { });
            try
            {
                var framing = Framing && CameraLive;
                if (!framing && wasFraming) Send(null);
                wasFraming = framing;
                var tracking = Tracking && CameraLive;
                if (!framing && !tracking) { _state = "off"; _detail = !_store.Settings.AiFraming && !_store.Settings.AiPtzTrack ? "Off." : "Waiting for the room camera to be on."; continue; }
                // Framing looks every 2 s; tracking every second.
                if (!tracking && DateTime.UtcNow < nextTrack) continue;
                nextTrack = DateTime.UtcNow.AddSeconds(2);
                var jpeg = await Frame();
                if (jpeg == null) { _state = "waiting"; _detail = "Waiting for a picture from the room camera."; continue; }
                var faces = await AiFaces.Instance!.Find(jpeg);
                if (faces == null) continue;
                if (tracking) await Track(faces);
                if (framing) Frame(faces);
                _state = "running";
                _detail = $"{faces.Count} {(faces.Count == 1 ? "face" : "faces")} in view{(framing ? $"; showing {100 - _crop[0] - _crop[2]:0}% of the picture" : "")}{(tracking ? "; following the presenter" : "")}.";
            }
            catch (Exception e) { _state = "error"; _detail = e.Message; _log.LogDebug("Framing: {Error}", e.Message); await Task.Delay(3000, ct).ContinueWith(_ => { }); }
        }
    }

    async Task<byte[]?> Frame()
    {
        if (!_byom.LaptopConnected && Camera is Source cam && (await _link.SourceSnapshot(cam, 1280))?.Jpeg is byte[] j) return j;
        return AiFaces.Instance?.Posted(TimeSpan.FromSeconds(6));
    }

    // ---------- auto framing ----------

    void Frame(List<AiFaces.Box> faces)
    {
        double[] want;
        if (faces.Count == 0)
        {
            // Nobody seen for 8 s: show the whole room.
            if (DateTime.UtcNow - _lastFaces < TimeSpan.FromSeconds(8)) return;
            want = new double[4];
        }
        else
        {
            _lastFaces = DateTime.UtcNow;
            double x0 = faces.Min(f => f.X), y0 = faces.Min(f => f.Y), x1 = faces.Max(f => f.X + f.W), y1 = faces.Max(f => f.Y + f.H);
            double fw = faces.Average(f => f.W), fh = faces.Average(f => f.H);
            // Room around the heads: a face width at the sides, half a face above, shoulders and chest below.
            x0 -= fw * 1.1; x1 += fw * 1.1; y0 -= fh * 0.7; y1 += fh * 2.2;
            double w = x1 - x0, h = y1 - y0;
            // 16:9 (the picture's own shape is assumed 16:9), and never closer than 2.5×.
            const double aspect = 1;   // in fractions of a 16:9 picture, a 16:9 part is as wide as it is high
            if (w / h < aspect) { var nw = h * aspect; x0 -= (nw - w) / 2; w = nw; } else { var nh = w / aspect; y0 -= (nh - h) * 0.35; h = nh; }
            if (w < 0.4) { x0 -= (0.4 - w) / 2; y0 -= (0.4 - h) * 0.35; w = h = 0.4; }
            w = Math.Min(1, w); h = Math.Min(1, h);
            x0 = Math.Clamp(x0, 0, 1 - w); y0 = Math.Clamp(y0, 0, 1 - h);
            want = new[] { x0 * 100, y0 * 100, (1 - x0 - w) * 100, (1 - y0 - h) * 100 };
        }
        // Small changes are ignored, so the picture stays still while people shift in their seats.
        if (want.Zip(_crop, (a, b) => Math.Abs(a - b)).Max() < 4) return;
        _crop = want.Select(v => Math.Round(Math.Clamp(v, 0, 60), 1)).ToArray();
        Send(_crop);
    }

    void Send(double[]? crop)
    {
        if (Camera is Source cam) _link.Send(crop == null ? new { type = "framing", src = cam.Id, off = true } : (object)new { type = "framing", src = cam.Id, crop });
        _ = _byom.SendFraming(crop);
        if (crop == null) _crop = new double[4];
    }

    // ---------- PTZ presenter tracking ----------

    async Task Track(List<AiFaces.Box> faces)
    {
        var cam = Camera!;
        if (faces.Count == 0)
        {
            if (!_homed && DateTime.UtcNow - _trackSeen > TimeSpan.FromSeconds(15)) { _homed = true; await Home(cam); _store.Log(Actor.System, "Room", "Nobody to follow: camera back to its home position"); }
            return;
        }
        _trackSeen = DateTime.UtcNow; _homed = false;
        var p = faces.OrderByDescending(f => f.W * f.H).First();
        double ex = (p.X + p.W / 2 - 0.5) * 2, ey = (p.Y + p.H / 2 - 0.38) * 2;   // eyes a little above the middle
        double pan = Math.Abs(ex) > 0.3 ? Math.Clamp(ex * 0.5, -0.6, 0.6) : 0, tilt = Math.Abs(ey) > 0.35 ? Math.Clamp(-ey * 0.4, -0.5, 0.5) : 0;
        // A presenter's face about a sixth of the picture high.
        double zoom = p.H < 0.09 ? 0.4 : p.H > 0.26 ? -0.4 : 0;
        if (pan == 0 && tilt == 0 && zoom == 0) return;
        await Move(cam, pan, tilt, zoom);
        await Task.Delay(350);
        await Stop(cam);
    }

    Task Move(Source c, double pan, double tilt, double zoom) => !string.IsNullOrWhiteSpace(c.Visca) ? Visca.Move(c.Visca, pan, tilt, zoom)
        : _onvif.Move(c.Onvif!, c.User, Secrets.Unprotect(c.Secret), c.OnvifProfile!, pan, tilt, zoom, "track:" + c.Id);
    Task Stop(Source c) => !string.IsNullOrWhiteSpace(c.Visca) ? Visca.Stop(c.Visca) : _onvif.Stop(c.Onvif!, c.User, Secrets.Unprotect(c.Secret), c.OnvifProfile!, "track:" + c.Id);
    Task Home(Source c) => !string.IsNullOrWhiteSpace(c.Visca) ? Visca.Home(c.Visca) : _onvif.Home(c.Onvif!, c.User, Secrets.Unprotect(c.Secret), c.OnvifProfile!);
}
