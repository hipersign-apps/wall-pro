using System.IO.MemoryMappedFiles;
using System.Runtime.InteropServices;
using NAudio.CoreAudioApi;
using NAudio.Wave;

namespace Hipersign.RoomConnect;

/// <summary>
/// Writes room camera frames into the section the virtual camera reads (vcam/shared.h). The camera creates the
/// section when a meeting app opens it, so this only opens it, and only sends frames while the camera is being read.
/// </summary>
public sealed unsafe class FrameBridge : IDisposable
{
    const string Name = @"Global\HipersignRoomCamera";
    const uint Magic = 0x4D435248;
    const int DataOffset = 4096, MaxW = 1920, MaxH = 1080;
    const int Size = DataOffset + MaxW * MaxH * 3 / 2;
    // HrcShared offsets (pack 8): magic 0, version 4, seq 8, width 16, height 20, writtenAt 24, readAt 32, wantW 40, wantH 44
    MemoryMappedFile? _mmf; MemoryMappedViewAccessor? _view; byte* _p;
    DateTime _lastTry;

    bool Open()
    {
        if (_p != null) return true;
        if (DateTime.UtcNow - _lastTry < TimeSpan.FromSeconds(1)) return false;
        _lastTry = DateTime.UtcNow;
        try
        {
            _mmf = MemoryMappedFile.OpenExisting(Name, MemoryMappedFileRights.ReadWrite);
            _view = _mmf.CreateViewAccessor(0, Size, MemoryMappedFileAccess.ReadWrite);
            _view.SafeMemoryMappedViewHandle.AcquirePointer(ref _p);
            if (*(uint*)_p != Magic) { Close(); return false; }
            return true;
        }
        catch { Close(); return false; }
    }
    void Close()
    {
        if (_p != null) { _view?.SafeMemoryMappedViewHandle.ReleasePointer(); _p = null; }
        _view?.Dispose(); _view = null; _mmf?.Dispose(); _mmf = null;
    }

    /// <summary>True while a meeting app is reading the room camera (read in the last two seconds).</summary>
    public bool InUse => Open() && Environment.TickCount64 - *(long*)(_p + 32) < 2000;

    /// <summary>Copies one frame (I420, NV12 or RGBA/BGRA as the browser decoded it) into the section as NV12.</summary>
    public bool Write(byte* src, int len, int w, int h, string fmt)
    {
        if (!Open() || w <= 0 || h <= 0 || w > MaxW || h > MaxH || (w & 1) == 1 || (h & 1) == 1) return false;
        long* seq = (long*)(_p + 8);
        Interlocked.Increment(ref *seq);                // odd: writing
        byte* y = _p + DataOffset, uv = y + w * h;
        switch (fmt)
        {
            case "NV12":
                if (len < w * h * 3 / 2) break;
                Buffer.MemoryCopy(src, y, w * h * 3 / 2, w * h * 3 / 2); break;
            case "I420":
                if (len < w * h * 3 / 2) break;
                Buffer.MemoryCopy(src, y, w * h, w * h);
                byte* u = src + w * h, v = u + w * h / 4;
                for (int i = 0, n = w * h / 4; i < n; i++) { uv[2 * i] = u[i]; uv[2 * i + 1] = v[i]; }
                break;
            case "RGBA": case "RGBX": case "BGRA": case "BGRX":
                if (len < w * h * 4) break;
                bool bgr = fmt[0] == 'B';
                for (int r = 0; r < h; r++)
                    for (int c = 0; c < w; c++)
                    {
                        byte* px = src + (r * w + c) * 4; int R = bgr ? px[2] : px[0], G = px[1], B = bgr ? px[0] : px[2];
                        y[r * w + c] = (byte)Math.Clamp(((66 * R + 129 * G + 25 * B + 128) >> 8) + 16, 0, 255);
                        if ((r & 1) == 0 && (c & 1) == 0)
                        {
                            byte* o = uv + (r / 2) * w + c;
                            o[0] = (byte)Math.Clamp(((-38 * R - 74 * G + 112 * B + 128) >> 8) + 128, 0, 255);
                            o[1] = (byte)Math.Clamp(((112 * R - 94 * G - 18 * B + 128) >> 8) + 128, 0, 255);
                        }
                    }
                break;
            default: Interlocked.Increment(ref *seq); return false;
        }
        *(uint*)(_p + 16) = (uint)w; *(uint*)(_p + 20) = (uint)h;
        *(long*)(_p + 24) = Environment.TickCount64;
        Interlocked.Increment(ref *seq);                // even: complete
        return true;
    }
    public void Dispose() => Close();
}

/// <summary>
/// The laptop's meeting sound (everything Windows plays, via WASAPI loopback), handed to the page in 20 ms chunks of
/// 48 kHz stereo float so it can send it to the room speakers. Optionally mutes the laptop's own speakers meanwhile;
/// loopback capture still hears the mix while the speakers are muted.
/// </summary>
public sealed class SoundBridge : IDisposable
{
    WasapiLoopbackCapture? _cap;
    MMDevice? _dev; bool? _wasMuted;
    readonly Action<float[], int, int> _onChunk;
    public string? Problem { get; private set; }
    public SoundBridge(Action<float[], int, int> onChunk) { _onChunk = onChunk; }

    public void Start(bool muteLaptop)
    {
        Stop();
        try
        {
            _dev = new MMDeviceEnumerator().GetDefaultAudioEndpoint(DataFlow.Render, Role.Multimedia);
            _cap = new WasapiLoopbackCapture(_dev);
            var f = _cap.WaveFormat;
            _cap.DataAvailable += (_, e) =>
            {
                if (e.BytesRecorded == 0) return;
                // Shared-mode mix format is IEEE float on nearly every PC; 16-bit PCM is converted.
                float[] buf; int frames;
                if (f.Encoding == WaveFormatEncoding.IeeeFloat || (f is WaveFormatExtensible x && x.SubFormat == NAudio.Dmo.AudioMediaSubtypes.MEDIASUBTYPE_IEEE_FLOAT))
                { frames = e.BytesRecorded / 4 / f.Channels; buf = new float[frames * f.Channels]; Buffer.BlockCopy(e.Buffer, 0, buf, 0, frames * f.Channels * 4); }
                else if (f.BitsPerSample == 16)
                { frames = e.BytesRecorded / 2 / f.Channels; buf = new float[frames * f.Channels]; for (int i = 0; i < buf.Length; i++) buf[i] = BitConverter.ToInt16(e.Buffer, i * 2) / 32768f; }
                else return;
                _onChunk(buf, f.Channels, f.SampleRate);
            };
            _cap.StartRecording();
            if (muteLaptop) { _wasMuted = _dev.AudioEndpointVolume.Mute; _dev.AudioEndpointVolume.Mute = true; }
            Problem = null;
        }
        catch (Exception e) { Problem = Lx.T("Could not capture this laptop's sound: {0}", e.Message); Stop(); }
    }
    public void Stop()
    {
        try { _cap?.StopRecording(); } catch { }
        _cap?.Dispose(); _cap = null;
        if (_dev != null && _wasMuted != null) { try { _dev.AudioEndpointVolume.Mute = _wasMuted.Value; } catch { } }
        _wasMuted = null; _dev?.Dispose(); _dev = null;
    }
    public void Dispose() => Stop();
}
