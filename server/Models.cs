using System.Text.Json;
using System.Text.Json.Serialization;

namespace WallPro;

public static class Json
{
    public static readonly JsonSerializerOptions Opts = new(JsonSerializerDefaults.Web)
    {
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        WriteIndented = false,
    };
}

/// <summary>The video wall: a grid of identical displays.</summary>
public class Wall
{
    /// <summary>0.8 several walls: "main" for the first wall; other walls get their own id.</summary>
    public string Id { get; set; } = "main";
    public string Name { get; set; } = "Main wall";
    /// <summary>0.8: the controller outputs (Windows display names such as \\.\DISPLAY5) this wall uses. Empty on the main
    /// wall = every output not used by another wall.</summary>
    public List<string> Monitors { get; set; } = new();
    /// <summary>0.8: the layout on this wall (other walls; the main wall keeps it in Settings.OnWall).</summary>
    public string? OnWall { get; set; }
    public int Cols { get; set; } = 2;
    public int Rows { get; set; } = 2;
    public int Dw { get; set; } = 1920;
    public int Dh { get; set; } = 1080;
    public string Bg { get; set; } = "#000000";
    public int Bezel { get; set; }
    /// <summary>1.0 LED wall: each controller output feeds an LED processor/sending card. The wall's content per output is
    /// Dw×Dh (the LED area, any size) drawn 1:1 at LedX,LedY inside an output of OutW×OutH; the rest of the output stays black.</summary>
    public bool Led { get; set; }
    public int OutW { get; set; } = 1920;
    public int OutH { get; set; } = 1080;
    public int LedX { get; set; }
    public int LedY { get; set; }
    /// <summary>LED cabinet (panel module) size in pixels, for the cabinet test pattern; 0 = not set.</summary>
    public int CabW { get; set; }
    public int CabH { get; set; }
    /// <summary>23 Dec 2026 (Wall Pro grid round 2): grids saved with this wall, shared by every console. One may be the
    /// wall's default (used by a console that has not picked a grid of its own).</summary>
    public List<WallGrid> Grids { get; set; } = new();
    [JsonIgnore] public int Width => Cols * Dw;
    [JsonIgnore] public int Height => Rows * Dh;
    /// <summary>1.5: a wall made only of display nodes (no outputs of this controller); the engine draws it off-screen
    /// and streams each node its part.</summary>
    public bool Network { get; set; }
}

/// <summary>1.5 display node: a small PC (Hipersign Display Node app) or Android box at a display, fed over the network.
/// It shows one display (Col, Row) of a wall, or the whole wall when Col is -1.</summary>
public class DisplayNode
{
    public string Id { get; set; } = "";
    public string Name { get; set; } = "";
    public string Machine { get; set; } = "";
    public string Kind { get; set; } = "windows";       // windows, android
    /// <summary>SHA-256 of the node's own secret key (made by the node on first start).</summary>
    public string KeyHash { get; set; } = "";
    public bool Approved { get; set; }
    /// <summary>Shown on the node's screen until it is approved, to be sure the right display is approved.</summary>
    public string Code { get; set; } = "";
    public string? Wall { get; set; }
    public int Col { get; set; } = -1;
    public int Row { get; set; } = -1;
    public int Port { get; set; }
    /// <summary>SRT passphrase (DPAPI-protected).</summary>
    public string? Secret { get; set; }
    public int Fps { get; set; } = 30;
    /// <summary>Picture quality in kbit/s; 0 = chosen from the size.</summary>
    public int Kbps { get; set; }
    public int ScreenW { get; set; } = 1920;
    public int ScreenH { get; set; } = 1080;
    public string Version { get; set; } = "";
    public string Ip { get; set; } = "";
    public DateTime Added { get; set; } = DateTime.UtcNow;
    public DateTime Seen { get; set; } = DateTime.UtcNow;
}

public static class SourceTypes
{
    public const string Hdmi = "hdmi", Stream = "stream", Web = "web", Media = "media", Image = "image",
        Vnc = "vnc", Rdp = "rdp", Pattern = "pattern", Clock = "clock", Ticker = "ticker", Cycle = "cycle",
        Desktop = "desktop", Document = "document", Share = "share", Welcome = "welcome", AirPlay = "airplay", Miracast = "miracast",
        // 1.5 operator node: an operator PC's screen (or part of it) sent by the Hipersign Operator app over SRT.
        Sender = "sender";
    public static readonly string[] All = { Hdmi, Stream, Web, Media, Image, Vnc, Rdp, Pattern, Clock, Ticker, Cycle, Desktop, Document, Share, Welcome, AirPlay, Miracast, Sender };
    /// <summary>Built in for meeting rooms; created on start, never added or deleted by hand.</summary>
    public static bool Room(string t) => t is Share or Welcome or AirPlay or Miracast;
    /// <summary>Drawn by the engine itself; nothing to connect to.</summary>
    public static bool Generated(string t) => t is Pattern or Clock or Ticker;
    public static string Label(string t) => t switch
    {
        Hdmi => "HDMI input", Stream => "IP stream", Web => "Web page", Media => "Video file",
        Image => "Image", Vnc => "VNC", Rdp => "RDP", Pattern => "Test pattern",
        Clock => "Clock", Ticker => "Text ticker", Cycle => "Source cycle", Desktop => "This PC", Document => "PDF document",
        Share => "Wireless share", Welcome => "Welcome screen", AirPlay => "AirPlay", Miracast => "Miracast", Sender => "Operator PC", _ => t
    };
}

public class Source
{
    /// <summary>24 Dec 2026 (Simulator): a demo source made by the simulator (simulated cameras, a laptop, test pictures).</summary>
    public bool Sim { get; set; }    /// <summary>0.8: crop (left, top, right, bottom % of the picture) given to new windows of this source.</summary>
    public double[]? DefaultCrop { get; set; }

    public string Id { get; set; } = "";
    public string Name { get; set; } = "";
    public string Type { get; set; } = SourceTypes.Stream;
    /// <summary>Stream URL, web URL, host:port, capture device name, pattern name or media file name.</summary>
    public string Addr { get; set; } = "";
    public string? Backup { get; set; }
    /// <summary>28 Dec 2026 (more cameras, step 4): the camera's small second stream (sub-stream). The wall uses it while
    /// the camera's windows are small, and the main stream when one is large; empty = always the main stream.</summary>
    public string? AddrLow { get; set; }
    public string Transport { get; set; } = "TCP";
    public bool LowLatency { get; set; } = true;
    /// <summary>Videos: play again from the start when they end (false = stop on the last picture).</summary>
    public bool Loop { get; set; } = true;
    public int ReconnectSec { get; set; } = 5;
    public int Reload { get; set; }
    public int Zoom { get; set; } = 100;
    public string? User { get; set; }
    public string? Secret { get; set; }
    /// <summary>1.5 operator node: "machine|what" for a sender source (Addr is its UDP port, Secret its SRT passphrase).</summary>
    public string? Sender { get; set; }
    /// <summary>0.8 ONVIF cameras: the device service address, the media profile, and whether it pans, tilts or zooms.</summary>
    public string? Onvif { get; set; }
    public string? OnvifProfile { get; set; }
    public bool Ptz { get; set; }
    /// <summary>1.7: a VISCA over IP camera's address (e.g. 192.168.1.60:52381, or tcp:192.168.1.60:5678); with it the
    /// camera's pan, tilt, zoom and presets go over VISCA.</summary>
    public string? Visca { get; set; }
    /// <summary>Web, VNC and RDP: the resolution the remote screen or page is rendered at.</summary>
    public int Width { get; set; } = 1920;
    public int Height { get; set; } = 1080;
    /// <summary>HDMI inputs: the Windows audio capture endpoint carrying this input's sound.</summary>
    public string? AudioDevice { get; set; }
    /// <summary>Clock and ticker: text colour and background (#rrggbb).</summary>
    public string Color { get; set; } = "#ffffff";
    public string Bg { get; set; } = "#101522";
    /// <summary>Ticker: scroll speed in wall pixels per second.</summary>
    public int Speed { get; set; } = 160;
    /// <summary>Source cycle: the sources shown in turn, and seconds per source.</summary>
    public List<string> Items { get; set; } = new();
    public int Interval { get; set; } = 10;
    /// <summary>PDF documents: the page on the wall, and a random token that lets only the engine's viewer read the file.</summary>
    public int Page { get; set; } = 1;
    public string? Token { get; set; }
    /// <summary>1.2 text tickers: an RSS or Atom feed whose headlines become the text, read every FeedMin minutes.</summary>
    public string? Feed { get; set; }
    public int FeedMin { get; set; } = 10;
    public string? FeedStatus { get; set; }
    /// <summary>Last state reported by the engine: playing, connecting, nosignal, error, idle.</summary>
    public string State { get; set; } = "idle";
    public string Fmt { get; set; } = "";
    /// <summary>1.1: folder (category) this source is filed under; "" = none. Sub-folders with "/", e.g. "Lobby/Cameras".</summary>
    public string? Folder { get; set; }
    /// <summary>12 Dec 2026 (media library): tags, an expiry date (yyyy-MM-dd: it stops playing in Sign Pro after that
    /// day), and what the file is: pixels, seconds (videos) and bytes.</summary>
    public List<string>? Tags { get; set; }
    public string? Expires { get; set; }
    public int MediaW { get; set; }
    public int MediaH { get; set; }
    public double Duration { get; set; }
    public long Bytes { get; set; }
}

public class Win
{
    public string Id { get; set; } = "";
    public string Src { get; set; } = "";
    public double X { get; set; }
    public double Y { get; set; }
    public double W { get; set; }
    public double H { get; set; }
    public int Z { get; set; }
    public bool Cap { get; set; } = true;
    public bool Border { get; set; }
    public string Bcol { get; set; } = "#e5484d";
    public double[] Crop { get; set; } = new double[4];
    public bool Aud { get; set; }
    /// <summary>stretch: fill the window exactly; fit: keep the shape with bars; fill: keep the shape and crop.</summary>
    public string Fit { get; set; } = "stretch";
    /// <summary>0..100 %.</summary>
    public int Opacity { get; set; } = 100;
    /// <summary>0.4: 0, 90, 180 or 270 degrees clockwise (portrait content on landscape displays, ceiling cameras).</summary>
    public int Rotate { get; set; }
    /// <summary>1.1: mirror left-right / upside down.</summary>
    public bool FlipH { get; set; }
    public bool FlipV { get; set; }
    /// <summary>1.1 editor: a locked window cannot be moved, resized or removed; windows with the same group move together.</summary>
    public bool Locked { get; set; }
    public string? Group { get; set; }
    /// <summary>1.2 picture controls: -100..100 (0 = as is), hue -180..180 degrees, gamma 0.2..3 (1 = as is),
    /// sharpness 0..100, and a colour key (#rrggbb, null = off) with its tolerance 0..100.</summary>
    public int Bright { get; set; }
    public int Contrast { get; set; }
    public int Sat { get; set; }
    public int Hue { get; set; }
    public int Temp { get; set; }
    public double Gamma { get; set; } = 1;
    public int Sharp { get; set; }
    public string? Key { get; set; }
    public int KeyTol { get; set; } = 20;
    /// <summary>1.2 sound of this window: level (%), speakers (Windows render endpoint id, null = the wall output),
    /// delay in ms (lip sync), and priority 0-9 (windows with a priority take turns: the highest one with a picture plays).</summary>
    public int Vol { get; set; } = 100;
    public string? AudioOut { get; set; }
    public int AudioDelay { get; set; }
    public int AudioPrio { get; set; }
    /// <summary>0.8: label text shown when Cap is on (empty = the source's name).</summary>
    public string Label { get; set; } = "";
    /// <summary>0.8: where the label sits: tl tc tr bl bc br.</summary>
    public string LabelPos { get; set; } = "tl";
    /// <summary>0.8: border width in wall pixels (0 = automatic) and a flashing border for alarms.</summary>
    public int BorderW { get; set; }
    public bool Blink { get; set; }
}

public class Layout
{
    public string Id { get; set; } = "";
    /// <summary>0.8: the wall this layout is for (null = the main wall).</summary>
    public string? WallId { get; set; }
    public string Name { get; set; } = "";
    public string Desc { get; set; } = "";
    public List<Win> Wins { get; set; } = new();
    /// <summary>0.4: background colour of this layout (#rrggbb; empty = the wall's) and an optional picture (an image source id).</summary>
    public string Bg { get; set; } = "";
    public string? BgImage { get; set; }
    /// <summary>1.1: folder (category) for this layout, and a lock: only administrators can change, unlock or delete a locked layout.</summary>
    public string? Folder { get; set; }
    public bool Locked { get; set; }
}

/// <summary>0.9: a touch panel (tablet or touch screen) paired to this room; it signs in with its own key.</summary>
public class Panel
{
    /// <summary>24 Dec 2026 (Simulator): a virtual door panel drawn in the browser; SimKey is its key. Uses no licence.</summary>
    public bool Sim { get; set; }
    public string SimKey { get; set; } = "";
    public string Id { get; set; } = "";
    public string Name { get; set; } = "";
    /// <summary>SHA-256 of the panel's key (the key itself lives only on the panel).</summary>
    public string KeyHash { get; set; } = "";
    public DateTime Created { get; set; } = DateTime.UtcNow;
    public DateTime? LastSeen { get; set; }
    public string? Ip { get; set; }
    /// <summary>0.9: "table" (full room control) or "door" (booking status outside the room).</summary>
    public string Mode { get; set; } = "table";
    /// <summary>1.9: the bookable space a door panel belongs to; empty = this controller's own meeting room.</summary>
    public string? Space { get; set; }
    /// <summary>1.9: what the RoomBook Panel app reports about itself (app version, device, Android, LED driver).</summary>
    public string? App { get; set; }
    public string? Device { get; set; }
    public string? Os { get; set; }
    public string? Led { get; set; }
    /// <summary>1.9: how the panel's LED bar is driven: "auto", "none", "sysfs:&lt;path pattern&gt;" or "intent:&lt;action&gt;".</summary>
    public string LedDriver { get; set; } = "auto";
    /// <summary>10 Dec 2026 (note 16): how the door panel is mounted: auto (follows the device), landscape, portrait,
    /// landscape-180 or portrait-180 (upside down, for a cable that leaves at the top).</summary>
    public string Orient { get; set; } = "auto";
    /// <summary>10 Dec 2026 (notes 14, 15): booking (as before), idle (the RoomBook playlist after IdleMin minutes with
    /// nobody touching the panel while the room is free) or split (booking and signage side by side all the time).</summary>
    public string Display { get; set; } = "booking";
    public int IdleMin { get; set; } = 2;
    /// <summary>Split: the signage on the start (left/top) or end (right/bottom), and how much of the screen it takes (%).</summary>
    public string SplitSide { get; set; } = "start";
    public int SplitPct { get; set; } = 60;
}

/// <summary>1.9 RoomBook: a bookable room without its own Wall Pro PC (or on another controller), shown on door panels.</summary>
public class Space
{
    /// <summary>24 Dec 2026 (Simulator): the simulator's demo room.</summary>
    public bool Sim { get; set; }
    public string Id { get; set; } = "";
    public string Name { get; set; } = "";
    public string Site { get; set; } = "";
    public string Floor { get; set; } = "";
    public int Capacity { get; set; }
    /// <summary>Equipment words shown as icons: screen, video, whiteboard, phone, projector, accessible.</summary>
    public List<string> Equipment { get; set; } = new();
    /// <summary>local, ms365, google, ics or none.</summary>
    public string Source { get; set; } = "local";
    public string Mailbox { get; set; } = "";
    public string GoogleId { get; set; } = "";
    /// <summary>Protected (Secrets) published calendar address.</summary>
    public string? IcsUrl { get; set; }
    public bool ShowTitles { get; set; } = true;
    public bool AllowBook { get; set; } = true;
    public int CheckInMin { get; set; }
    public DateTime Created { get; set; } = DateTime.UtcNow;
}

/// <summary>1.0: one slide of the idle screen (signage) played on the room screen while nobody uses the room.</summary>
public class SignageItem
{
    public string Id { get; set; } = "";
    /// <summary>source (an uploaded image or video), web (a page), text (a title and a line) or info (the sharing screen)</summary>
    public string Kind { get; set; } = "source";
    public string? Src { get; set; }
    public string? Url { get; set; }
    public string? Title { get; set; }
    public string? Text { get; set; }
    /// <summary>Seconds on screen; 0 for a video = until it ends.</summary>
    public int Secs { get; set; } = 10;
}

/// <summary>0.9: a button on the touch panel (lights, blinds, projector screen...) that sends commands to room equipment.</summary>
public class RoomButton
{
    public string Id { get; set; } = "";
    /// <summary>Lights, Blinds, Display, Climate or Other: the panel groups buttons by this.</summary>
    public string Group { get; set; } = "Other";
    public string Label { get; set; } = "";
    public List<DeviceAction> Actions { get; set; } = new();
}

/// <summary>0.9: one thing a room button does.</summary>
public class DeviceAction
{
    /// <summary>tcp, udp, serial, http, wol or command (a Wall Pro control command).</summary>
    public string Kind { get; set; } = "tcp";
    /// <summary>host:port (tcp/udp), COM port (serial), URL (http), MAC address (wol).</summary>
    public string Target { get; set; } = "";
    /// <summary>Text to send; \r \n \t \xHH escapes for tcp/udp/serial. Body for http. The command for command.</summary>
    public string Data { get; set; } = "";
    public string Method { get; set; } = "GET";
    public int Baud { get; set; } = 9600;
    /// <summary>Wait before this step (0-10000 ms), for sequences such as "screen down, then projector on".</summary>
    public int DelayMs { get; set; }
}

/// <summary>0.8: an alarm rule: what starts it and what it does (see Alarms.cs).</summary>
/// <summary>1.3: one recording: a wall, a region of a wall or a source, written by the engine as MP4 pieces
/// (`{Id}_{part}_{nnn}.mp4` in the recordings folder). A new part starts when the engine had to restart.</summary>
public class Recording
{
    public string Id { get; set; } = "";
    public string Name { get; set; } = "";
    /// <summary>wall, region or source.</summary>
    public string Kind { get; set; } = "wall";
    public string? Src { get; set; }
    public string Wall { get; set; } = "main";
    public double X { get; set; }
    public double Y { get; set; }
    public double W { get; set; } = 1;
    public double H { get; set; } = 1;
    public int Width { get; set; }
    public int Height { get; set; }
    public int Fps { get; set; } = 25;
    public int Kbps { get; set; }
    public DateTime Started { get; set; }
    public DateTime? Ended { get; set; }
    public string By { get; set; } = "";
    /// <summary>recording, done or failed.</summary>
    public string State { get; set; } = "recording";
    public string? Error { get; set; }
    public string? Encoder { get; set; }
    /// <summary>Frames of the finished parts; the running part's count comes from the engine.</summary>
    public long Frames { get; set; }
    public int Part { get; set; }
    /// <summary>manual, schedule or alarm.</summary>
    public string Trigger { get; set; } = "manual";
    /// <summary>The folder it was recorded into (the setting may change later).</summary>
    public string? Dir { get; set; }
    /// <summary>1.3 step 2: stop by itself at this time (schedules, alarms).</summary>
    public DateTime? StopAt { get; set; }
    /// <summary>The alarm rule that started it; stopped when that alarm clears (if StopAt is not set).</summary>
    public string? Alarm { get; set; }
    /// <summary>The schedule that started it.</summary>
    public string? Sched { get; set; }
    /// <summary>Kept: never deleted by the clean-up rules (evidence).</summary>
    public bool Keep { get; set; }
    /// <summary>1.3 step 3: sound asked for, and whether the files really carry it (no sound device = no sound).</summary>
    public bool Sound { get; set; }
    public bool HasSound { get; set; }
    /// <summary>Joined (and cut) copies of this recording as single MP4 files.</summary>
    public List<RecExport> Exports { get; set; } = new();
}

/// <summary>1.3 step 3: one MP4 made from a recording's pieces, the whole recording or a time range.</summary>
public class RecExport
{
    public string Id { get; set; } = "";
    public string Name { get; set; } = "";
    /// <summary>Seconds from the start of the recording; 0 = from the start / to the end.</summary>
    public double Start { get; set; }
    public double End { get; set; }
    /// <summary>File name: in the recording's folder, or in the media folder when it was made for the wall.</summary>
    public string File { get; set; } = "";
    public bool ForWall { get; set; }
    public string? SourceId { get; set; }
    /// <summary>working, done or failed.</summary>
    public string State { get; set; } = "working";
    public string? Error { get; set; }
    public long Bytes { get; set; }
    public DateTime Created { get; set; }
    public string By { get; set; } = "";
}

public class AlarmRule
{
    public string Id { get; set; } = "";
    public string Name { get; set; } = "";
    public bool On { get; set; } = true;
    /// <summary>webhook (HTTP call or ALARM command), signal-lost, signal-back, alert (any health alert);
    /// 1.2: frozen (the picture stops changing) or black (the picture goes black), and display-lost (a display output disappears).</summary>
    public string Trigger { get; set; } = "webhook";
    /// <summary>Signal triggers: the source watched.</summary>
    public string? Source { get; set; }
    /// <summary>Layout put on the wall while the alarm is on (the previous one comes back after).</summary>
    public string? Layout { get; set; }
    /// <summary>Sources outlined in blinking red wherever they are on the wall.</summary>
    public List<string> Highlight { get; set; } = new();
    /// <summary>Control commands run when it starts (e.g. PTZ "Gate cam" PRESET Gate, AUDIO VOLUME 80).</summary>
    public List<string> Commands { get; set; } = new();
    public bool ScreensOn { get; set; } = true;
    public bool Notify { get; set; } = true;
    /// <summary>1.2: an emergency message shown across the wall while the alarm is on (null = none).</summary>
    public string? Message { get; set; }
    /// <summary>Ends by itself after this many seconds (0 = stays until cleared).</summary>
    public int ClearAfterSec { get; set; }
    /// <summary>1.2 picture triggers (frozen, black): seconds the picture must stay still or black first.</summary>
    public int Secs { get; set; } = 10;
    /// <summary>Signal-lost alarms end when the picture comes back.</summary>
    public bool ClearOnBack { get; set; } = true;
    /// <summary>Higher wins the wall when several alarms are on.</summary>
    public int Priority { get; set; } = 1;
    /// <summary>1.3: record while the alarm is on: "" (no), wall (the alarm layout's wall, else the main wall),
    /// source (the source that raised it, for signal triggers). RecordMin: 0 = until it is cleared (at most 2 hours),
    /// otherwise that many minutes.</summary>
    public string Record { get; set; } = "";
    public int RecordMin { get; set; }
}

public class Schedule
{
    public string Id { get; set; } = "";
    /// <summary>layout (recall Lay), screens-on, screens-off; 1.1: restart or shutdown (the controller PC), command (a Wall Pro control command in Cmd).</summary>
    public string Action { get; set; } = "layout";
    public string Lay { get; set; } = "";
    /// <summary>Daily, Mon–Fri, Sat–Sun, a list such as Mon,Wed; 1.1: M:1,15,L (days of the month, L = last day),
    /// M:2Tue / M:LFri (second Tuesday, last Friday of the month), Date:2026-12-24 (one day).</summary>
    public string Days { get; set; } = "Daily";
    public string? Cmd { get; set; }
    public string Time { get; set; } = "08:00";
    public bool On { get; set; } = true;
    public string? LastRun { get; set; }
    /// <summary>1.3, Action "record": what to record and for how many minutes.</summary>
    public RecordWhat? Rec { get; set; }
    public int RecMin { get; set; } = 60;
}

/// <summary>1.3: what a schedule or an alarm rule records.</summary>
public class RecordWhat
{
    /// <summary>wall, region or source.</summary>
    public string Kind { get; set; } = "wall";
    public string? Source { get; set; }
    public string? Wall { get; set; }
    public double X { get; set; }
    public double Y { get; set; }
    public double W { get; set; } = 1;
    public double H { get; set; } = 1;
    public string? Name { get; set; }
}

/// <summary>14 Dec 2026: the order of the menus and what is hidden. Order lists page ids (and "p:videowall" style
/// product ids for the product switcher); pages not listed keep their usual place after the listed ones.</summary>
public class MenuPref { public List<string> Order { get; set; } = new(); public List<string> Hidden { get; set; } = new(); }
public static class Roles
{
    public const string Admin = "Administrator", Editor = "Editor", Operator = "Operator", Api = "API client";
    public static readonly string[] All = { Admin, Editor, Operator, Api };
    /// <summary>0 view, 1 operate, 2 edit, 3 admin.</summary>
    public static int Level(string role) => role switch { Admin => 3, Editor => 2, Operator => 1, Api => 1, _ => 0 };
}

public class User
{
    public string Id { get; set; } = "";
    public string Name { get; set; } = "";
    public string Username { get; set; } = "";
    public string Role { get; set; } = Roles.Operator;
    public string Group { get; set; } = "All access";
    public string Hash { get; set; } = "";
    public bool On { get; set; } = true;
    public string? Last { get; set; }
    /// <summary>16 Dec 2026: for "Forgot password?" (a reset link by email). Optional.</summary>
    public string Email { get; set; } = "";
    public bool MustChange { get; set; }
    /// <summary>0.8: sources and layouts this person may use (null = all). Administrators always have all.</summary>
    public List<string>? Sources { get; set; }
    public List<string>? Layouts { get; set; }
    /// <summary>0.8: walls this person may control (null = all).</summary>
    public List<string>? Walls { get; set; }
    /// <summary>0.8: "local" (password here) or "directory" (Active Directory / LDAP; rights from directory groups).</summary>
    public string Kind { get; set; } = "local";
    /// <summary>0.8: two-step sign-in (authenticator app): the protected secret, and whether it is switched on.</summary>
    public string? Totp { get; set; }
    public bool TotpOn { get; set; }
    /// <summary>1.1: when the password was last set (for the maximum password age).</summary>
    public DateTime? PwChanged { get; set; }
    /// <summary>1.1: this person's favourite sources and layouts (ids), shown first.</summary>
    public List<string> Favs { get; set; } = new();
    /// <summary>14 Dec 2026: this person's own menu (null = the role's menu, or the usual one).</summary>
    public MenuPref? Menu { get; set; }
    /// <summary>1.3: may not start recordings (operators and editors; administrators always may).</summary>
    public bool NoRecord { get; set; }
    /// <summary>13 Dec 2026 (Sign Pro): the screen groups this person looks after (null = every screen), and whether they
    /// may approve what others publish.</summary>
    public List<string>? SignGroups { get; set; }
    public bool SignApprover { get; set; }
}

/// <summary>0.8: a directory (Active Directory / LDAP) group and what its members may do in Wall Pro.</summary>
public class AccessGroup
{
    public string Id { get; set; } = "";
    public string Name { get; set; } = "";
    /// <summary>The group in the directory: its name (e.g. "VideoWall Operators") or distinguished name.</summary>
    public string Directory { get; set; } = "";
    public string Role { get; set; } = Roles.Operator;
    public List<string>? Sources { get; set; }
    public List<string>? Layouts { get; set; }
    public List<string>? Walls { get; set; }
    /// <summary>1.3: members may not start recordings.</summary>
    public bool NoRecord { get; set; }
}

public class Settings
{
    /// <summary>19 Dec 2026: media library folders, kept even while empty (a file's folder is its Folder).</summary>
    public List<string> MediaFolders { get; set; } = new();
    /// <summary>23 Dec 2026: window styles (label, border, fit, opacity and, if kept, the crop) to give many windows at once.</summary>
    public List<WinStyle> WinStyles { get; set; } = new();
    /// <summary>1 Jan 2027 (Adipoly: "arrange the sources up and down"): source ids in the order they are listed, the same
    /// for everyone; empty = as they were added. Sources not in it (new ones) come after.</summary>
    public List<string> SourceOrder { get; set; } = new();
    public bool AutoStart { get; set; } = true;
    public bool Kiosk { get; set; } = true;
    public string Ntp { get; set; } = "pool.ntp.org";
    public string Lang { get; set; } = "English";
    public int TelnetPort { get; set; } = 23;
    public string? TelnetPassword { get; set; }
    public string? SerialPort { get; set; }
    public int SerialBaud { get; set; } = 9600;
    public string ApiKey { get; set; } = "";
    /// <summary>auto: span all monitors when there are enough, otherwise a preview window. span | window.</summary>
    public string EngineMode { get; set; } = "auto";
    public string OnWall { get; set; } = "";
    public int MasterVolume { get; set; } = 80;
    public bool MasterMute { get; set; }
    /// <summary>Windows audio output endpoint id; empty = the Windows default output.</summary>
    public string AudioOut { get; set; } = "";
    /// <summary>Layout tour: these layouts are recalled in turn, TourSec seconds each, while TourOn.</summary>
    public List<string> TourLayouts { get; set; } = new();
    public int TourSec { get; set; } = 30;
    public bool TourOn { get; set; }
    /// <summary>1.4 control room: a taken wall is released after this many minutes without use (0 = never).</summary>
    public int OwnIdleMin { get; set; } = 30;
    /// <summary>Who may take over a wall someone else controls: admins, higher (a higher role, or an administrator) or anyone.</summary>
    public string OwnTakeover { get; set; } = "higher";
    /// <summary>Telnet, RS232 and the API key also wait for a taken wall (off: control systems always work).</summary>
    public bool OwnControlSystems { get; set; }
    /// <summary>A computer window (KVM) belongs to the last person who used its mouse or keyboard for this many seconds (0 = off).</summary>
    public int KvmLockSec { get; set; } = 30;

    // ---------- meeting room ----------
    public string RoomName { get; set; } = "Meeting room";
    public string RoomWifi { get; set; } = "";
    public string RoomMessage { get; set; } = "Share from a laptop, phone or tablet: scan the code or open the address";
    /// <summary>Change the wall by itself as presenters start and stop sharing.</summary>
    public bool RoomAuto { get; set; } = true;
    /// <summary>auto (by number of presenters), full, side, quad, camera.</summary>
    public string RoomLayout { get; set; } = "auto";
    /// <summary>A camera or HDMI input shown with the presenter in the "camera" room layout.</summary>
    public string? RoomCamera { get; set; }
    /// <summary>The code visitors type to share. Changes at each End meeting.</summary>
    public string RoomCode { get; set; } = "";
    /// <summary>Lets only the engine's own pages (welcome screen, share receivers) read room details.</summary>
    public string RoomToken { get; set; } = "";
    /// <summary>0.9 touch panel: PIN (SHA-256) that opens the panel's settings; empty = settings closed on panels.</summary>
    public string PanelPinHash { get; set; } = "";
    public List<RoomButton> RoomButtons { get; set; } = new();
    /// <summary>1.0 idle screen (signage): plays the playlist on the room screen while the room is idle, within the hours.</summary>
    public bool SignageOn { get; set; }
    public int SignageAfterMin { get; set; } = 2;
    public string SignageFrom { get; set; } = "07:00";
    public string SignageTo { get; set; } = "20:00";
    /// <summary>Days as 0 (Sunday) … 6 (Saturday).</summary>
    public List<int> SignageDays { get; set; } = new() { 0, 1, 2, 3, 4, 5, 6 };
    /// <summary>Keep a small "share to this screen" card with the code in a corner.</summary>
    public bool SignageCorner { get; set; } = true;
    public List<SignageItem> SignageItems { get; set; } = new();
    /// <summary>10 Dec 2026 (notes 14, 15): the playlist the RoomBook door panels play, and the token in their media addresses.</summary>
    public List<SignageItem> DoorSignItems { get; set; } = new();
    public string DoorToken { get; set; } = "";
    /// <summary>0.9 room booking: none, local (Wall Pro's own calendar), ms365, google or ics (published link, read-only).</summary>
    public string CalSource { get; set; } = "none";
    public string CalMsTenant { get; set; } = "";
    public string CalMsClient { get; set; } = "";
    public string? CalMsSecret { get; set; }
    /// <summary>The room's mailbox (Microsoft 365) address, e.g. boardroom@contoso.com.</summary>
    public string CalMailbox { get; set; } = "";
    /// <summary>Google service account key JSON (protected).</summary>
    public string? CalGoogleKey { get; set; }
    public string CalGoogleId { get; set; } = "";
    /// <summary>Optional: the Workspace user the service account acts as (domain-wide delegation).</summary>
    public string CalGoogleUser { get; set; } = "";
    public string? CalIcsUrl { get; set; }
    public bool CalShowTitles { get; set; } = true;
    public bool CalAllowBook { get; set; } = true;
    /// <summary>Minutes after the start to check in before the room is released; 0 = no check-in.</summary>
    public int CalCheckInMin { get; set; }
    public bool CalAutoStart { get; set; } = true;
    public bool CalAutoEnd { get; set; } = true;
    /// <summary>1.9 RoomBook: calendar accounts shared by all bookable spaces (empty = use this room's calendar account).</summary>
    public string BookMsTenant { get; set; } = "";
    public string BookMsClient { get; set; } = "";
    public string? BookMsSecret { get; set; }
    public string? BookGoogleKey { get; set; }
    public string BookGoogleUser { get; set; } = "";
    /// <summary>1.9: logo and colour on door panels; minutes a door panel offers when booking now.</summary>
    public string BookColor { get; set; } = "";
    public List<int> BookLengths { get; set; } = new() { 15, 30, 60 };
    /// <summary>0.9 bring your own meeting: lend the room's camera, microphone and speakers to a laptop.</summary>
    /// <summary>1.6 meeting-room AI: off until an administrator switches it on (and the licence has the AI add-on).</summary>
    public bool AiOn { get; set; }
    public string AiSpeechModel { get; set; } = "";
    public string AiTextModel { get; set; } = "";
    /// <summary>12 Dec 2026, control-room AI phase 2 (vision): on/off, the vision model on this PC, or a separate Hipersign
    /// AI box (its address, e.g. http://192.168.1.50:8090, and key). The AI box is used when its address is set.</summary>
    /// <summary>12 Dec 2026, AI features panel: the text and speech models can be switched off on their own (on by default,
    /// as before), a feature switched on beyond what this PC handles runs until a time and then switches off, and the load
    /// guard switches AI features off when the PC is overloaded. AiBench: the last speed test.</summary>
    public bool AiTextOn { get; set; } = true;
    public bool AiSpeechOn { get; set; } = true;
    public Dictionary<string, DateTime> AiFeatureUntil { get; set; } = new();
    public bool AiGuardOn { get; set; } = true;
    /// <summary>12 Dec 2026, Sign Pro: what every player plays when nothing is scheduled ("layout:ID", "playlist:ID" or "").</summary>
    public string DsDefault { get; set; } = "";
    /// <summary>24 Dec 2026: Sign Pro screen (display) groups made with "+ New group"; kept even while no screen is in them.</summary>
    public List<string> DsGroupNames { get; set; } = new();
    public DsBrand DsBrand { get; set; } = new();
    /// <summary>12 Dec 2026: "now serving" counters shown by counter widgets.</summary>
    public Dictionary<string, string> DsCounters { get; set; } = new();
    /// <summary>18 Dec 2026 (R3 rules): the secret in the webhook address that sets counters and values without signing in
    /// (/signage/hook/{key}/{name}?value=…), for sensors, IFTTT, Zapier, Power Automate and tills.</summary>
    public string? DsHookKey { get; set; }
    /// <summary>18 Dec 2026 (R3): outgoing webhooks (Webhooks.cs).</summary>
    public List<WebhookSub> Webhooks { get; set; } = new();
    /// <summary>18 Dec 2026 (R4): ad sales (DsAds.cs).</summary>
    public DsAdSettings DsAds { get; set; } = new();
    public List<DsAdvertiser> DsAdvertisers { get; set; } = new();
    public List<DsCampaign> DsCampaigns { get; set; } = new();
    public List<DsAdInvoice> DsAdInvoices { get; set; } = new();
    /// <summary>18 Dec 2026 (R4): the on-site image model (SignageAiImage.cs): "openai" or "a1111", its address and key (protected).</summary>
    public string AiImageKind { get; set; } = "openai";
    public string AiImageUrl { get; set; } = "";
    public string? AiImageKey { get; set; }
    /// <summary>13 Dec 2026: who hears about screens that go offline, fill up or run hot, and how (email, WhatsApp).</summary>
    public DsNotify DsNotify { get; set; } = new();
    /// <summary>13 Dec 2026: what editors publish in Sign Pro waits for an approver.</summary>
    public bool DsApproval { get; set; }
    /// <summary>13 Dec 2026: the proof-of-play report emailed every week.</summary>
    public DsReportMail DsReportMail { get; set; } = new();
    public DsPlace DsPlace { get; set; } = new();
    /// <summary>16 Dec 2026 (R1): emergency alert feeds (CAP).</summary>
    public List<DsAlertFeed> DsAlertFeeds { get; set; } = new();
    public Maintenance Maintenance { get; set; } = new();
    /// <summary>12 Dec 2026: the last wireless-share trial notice given (ShareWatch), so each is given once.</summary>
    public string ShareNotice { get; set; } = "";
    public AiBenchResult? AiBench { get; set; }
    public bool AiVisionOn { get; set; }
    public string AiVisionModel { get; set; } = "";
    public string AiVisionUrl { get; set; } = "";
    public string AiVisionKey { get; set; } = "";
    /// <summary>Phase 2: watch the cameras (each one about every AiWatchSec seconds), the sources watched (empty = every
    /// camera, stream and capture input), what to look for, and indexing recordings for plain-word search.</summary>
    public bool AiWatchOn { get; set; }
    public int AiWatchSec { get; set; } = 60;
    public List<string> AiWatchSources { get; set; } = new();
    public List<AiWatchRule> AiWatchRules { get; set; } = new();
    public bool AiIndexRecordings { get; set; } = true;
    public int AiIndexEverySec { get; set; } = 10;
    /// <summary>Use the graphics (Vulkan); off = the processor only.</summary>
    public bool AiGpu { get; set; } = true;
    /// <summary>Days meeting transcripts and notes are kept (1 to 365).</summary>
    public int AiNotesDays { get; set; } = 30;
    /// <summary>Recognising people by face (for "who spoke when"): offered, off unless switched on.</summary>
    public bool AiFaces { get; set; }
    /// <summary>1.6b captions: on by themselves while a meeting runs; the spoken language ("auto" or a code: en, hi,
    /// ar, zh, yue, es, de, it, fr); shown in English instead; the microphone (DirectShow name, empty = the first);
    /// on the wall (which wall, size in % of a display's height, at the top, how many lines).</summary>
    public bool AiCaptionsAuto { get; set; } = true;
    public string AiLanguage { get; set; } = "auto";
    public bool AiCaptionsEnglish { get; set; }
    public string AiMic { get; set; } = "";
    public bool AiCaptionsOnWall { get; set; } = true;
    public string AiCaptionWall { get; set; } = "main";
    public int AiCaptionSize { get; set; } = 5;
    public bool AiCaptionTop { get; set; }
    public int AiCaptionLines { get; set; } = 2;
    /// <summary>1.6c: notes when a meeting ends (from its captions), emailed to these addresses and the booking's
    /// organiser, written in English (or in the meeting's own language).</summary>
    public bool AiNotes { get; set; } = true;
    public bool AiNotesEmail { get; set; } = true;
    public string AiNotesTo { get; set; } = "";
    public bool AiNotesToOrganizer { get; set; } = true;
    public bool AiNotesEnglish { get; set; } = true;
    /// <summary>1.6d: tell speakers apart (Speaker 1, 2... per meeting); remember voices that an administrator names
    /// (voice prints: off unless switched on); put the speaker's name before their captions.</summary>
    public bool AiSpeakers { get; set; } = true;
    public bool AiVoices { get; set; }
    public bool AiCaptionNames { get; set; }
    /// <summary>1.7 smart room: count the people the room camera sees (counts only: no faces kept; the camera stays on,
    /// its light too); wake the room when someone walks in; screens off and an unbooked meeting ended when nobody has
    /// been seen for this many minutes (0 = never).</summary>
    public bool AiPresence { get; set; }
    public bool AiWakeOnEntry { get; set; } = true;
    public int AiEmptyMin { get; set; } = 10;
    /// <summary>1.7b: voice commands ("Wall Pro, start the meeting"); the microphone is listened to all the time, but
    /// only commands are acted on and nothing else is kept outside meetings.</summary>
    public bool AiVoiceCommands { get; set; }
    public string AiWakeWord { get; set; } = "Wall Pro";
    /// <summary>1.7: auto framing (the camera picture cut to the people, on the wall and in the laptop's call), and
    /// presenter tracking with a PTZ camera (ONVIF or VISCA over IP).</summary>
    public bool AiFraming { get; set; }
    public bool AiPtzTrack { get; set; }
    /// <summary>1.8: Hipersign ERP (Frappe/ERPNext) for action items: address, API key and secret (protected), ToDo or
    /// Task, and sending them by themselves after each meeting's notes.</summary>
    public string AiErpUrl { get; set; } = "";
    public string AiErpKey { get; set; } = "";
    public string? AiErpSecret { get; set; }
    public string AiErpDoctype { get; set; } = "ToDo";
    public bool AiErpAuto { get; set; }
    /// <summary>1.8 control rooms: shift changes ("06:00, 14:00, 22:00") when a shift report is written, and emailed.</summary>
    public string AiShiftTimes { get; set; } = "";
    public bool AiShiftEmail { get; set; } = true;
    /// <summary>1.8: the MCP server for AI agents (/mcp, with the API key), and whether agents may read meeting notes
    /// and ask about past meetings.</summary>
    public bool AiMcp { get; set; }
    public bool AiMcpNotes { get; set; }
    public bool ByomOn { get; set; }
    /// <summary>0.9 whiteboard: touches on the room's own touch screen draw on the wall.</summary>
    public bool RoomTouchInk { get; set; }
    /// <summary>1.0 central management: this server is the central console for other controllers (Sites page).</summary>
    public bool CentralOn { get; set; }
    /// <summary>1.0: the central console this controller reports to (https://host:8443), its token (protected), the
    /// certificate seen when joining, this controller's id there, and names for display.</summary>
    public string? CentralUrl { get; set; }
    public string? CentralToken { get; set; }
    public string? CentralPin { get; set; }
    public string? CentralDevice { get; set; }
    public string? CentralName { get; set; }
    /// <summary>1.0: this server's own name when it is the central console.</summary>
    public string? ConsoleName { get; set; }
    public string? CentralSite { get; set; }
    /// <summary>Device labels as the room media window reports them; empty = the system default.</summary>
    public string ByomCamera { get; set; } = "";
    public string ByomMic { get; set; } = "";
    public string ByomSpeaker { get; set; } = "";
    /// <summary>0.4: the host approves each presenter before their screen appears.</summary>
    public bool RoomApprove { get; set; }
    /// <summary>0.4: an HDMI input for a laptop cable; its picture joins the room layout as soon as a signal arrives.</summary>
    public string? RoomHdmi { get; set; }
    /// <summary>0.4: switch the screens on when someone presents, and off at End meeting.</summary>
    public bool RoomScreens { get; set; }
    /// <summary>0.4: minutes with nobody presenting before the screens switch off (0 = never).</summary>
    public int RoomSleepMin { get; set; }
    /// <summary>iPhones, iPads and Macs can mirror with AirPlay (Screen Mirroring) to this room.</summary>
    public bool RoomAirplay { get; set; } = true;
    /// <summary>AirPlay asks for the room's sharing code the first time a device connects in each meeting.</summary>
    public bool RoomAirplayCode { get; set; } = true;
    /// <summary>Android phones and Windows laptops project with Miracast through Windows' Wireless Display app.
    /// Off by default: it needs a Wi-Fi card with Wi-Fi Direct and the Wireless Display Windows feature.</summary>
    public bool RoomMiracast { get; set; }

    // ---------- alerts (0.4) ----------
    public string AlertTo { get; set; } = "";
    public string SmtpHost { get; set; } = "";
    public int SmtpPort { get; set; } = 587;
    public bool SmtpTls { get; set; } = true;
    public string SmtpUser { get; set; } = "";
    public string? SmtpSecret { get; set; }
    public string AlertFrom { get; set; } = "";
    /// <summary>22 Dec 2026: where "Send to support" mails the diagnose file (Hipersign support or the partner).</summary>
    public string SupportEmail { get; set; } = "";
    public string AlertWebhook { get; set; } = "";
    /// <summary>A problem has to last this long before anyone is alerted (cameras often drop for a few seconds).</summary>
    public int AlertDelaySec { get; set; } = 60;
    public bool AlertSources { get; set; } = true;
    public bool AlertEngine { get; set; } = true;
    public bool AlertScreens { get; set; } = true;
    /// <summary>0.8 hardware health limits (0 = no alert) and alerts for them.</summary>
    public bool AlertHardware { get; set; } = true;
    public int HealthCpuTemp { get; set; } = 90;
    public int HealthGpuTemp { get; set; } = 90;
    public int HealthCpuLoad { get; set; }
    public int HealthMemory { get; set; } = 95;
    public int HealthDiskFree { get; set; } = 10;
    /// <summary>0.8 SNMP agent (read-only v1/v2c) and traps.</summary>
    public bool SnmpOn { get; set; }
    public int SnmpPort { get; set; } = 161;
    public string SnmpCommunity { get; set; } = "public";
    public string SnmpTrapHost { get; set; } = "";
    public string SnmpContact { get; set; } = "";
    public string SnmpLocation { get; set; } = "";
    /// <summary>0.4: cross-fade between layouts, milliseconds (0 = cut).</summary>
    public int TransitionMs { get; set; } = 400;
    /// <summary>28 Dec 2026 (more cameras): camera pictures are made only as large as their windows need, before they are
    /// converted (the engine keeps the full picture for recordings and previews that need it). Off = always the full picture.</summary>
    public bool ShrinkPictures { get; set; } = true;
    /// <summary>28 Dec 2026 (more cameras, step 4): cameras with a second stream use it while their biggest window is
    /// narrower than this many pixels (0 = never).</summary>
    public int LowStreamBelow { get; set; } = 960;
    /// <summary>28 Dec 2026: this controller's place in a redundant pair (never copied, never restored from a backup).</summary>
    public PairSettings? Pair { get; set; }
    /// <summary>0.8: window label style for the whole wall (0 = size chosen from each window's height).</summary>
    public int LabelSize { get; set; }
    public string LabelColor { get; set; } = "#ffffff";
    public string LabelBg { get; set; } = "#000000";
    public int LabelBgOpacity { get; set; } = 66;
    /// <summary>0.8: everyone must use two-step sign-in (an authenticator app code after the password).</summary>
    public bool Require2fa { get; set; }
    /// <summary>14 Dec 2026: the menu an administrator set for each role (Operator, Editor…).</summary>
    public Dictionary<string, MenuPref> RoleMenus { get; set; } = new();
    /// <summary>1.2: display outputs seen on this controller (a missing one raises an alert), and picture health alerts:
    /// seconds before a frozen camera or a black picture is reported (0 = off).</summary>
    public List<string> KnownOutputs { get; set; } = new();
    /// <summary>1.2: messages on the walls (one per wall at a time).</summary>
    public List<WallMessage> Messages { get; set; } = new();
    public bool AlertDisplays { get; set; } = true;
    public int AlertFrozenSec { get; set; }
    public int AlertBlackSec { get; set; }
    /// <summary>1.3 recording: folder (empty = "recordings" in the data folder), frame rate, quality
    /// (low, standard, high) and the length of each MP4 piece in minutes.</summary>
    public string? RecordDir { get; set; }
    public int RecordFps { get; set; } = 25;
    public string RecordQuality { get; set; } = "standard";
    public int RecordPieceMin { get; set; } = 10;
    /// <summary>1.3 step 3: record the sound the controller plays (on by default).</summary>
    public bool RecordSound { get; set; } = true;
    /// <summary>1.3 clean-up: delete finished recordings older than this many days (0 = keep), keep the folder under
    /// this many GB (0 = no limit, oldest first), and make room by deleting the oldest when the drive is nearly full.
    /// Recordings marked Keep are never deleted by these rules.</summary>
    public int RecordKeepDays { get; set; } = 30;
    public int RecordMaxGB { get; set; }
    public bool RecordMakeRoom { get; set; } = true;
    /// <summary>1.1 maintenance: regular windows, and maintenance started by hand until this time (UTC).</summary>
    public List<MaintWindow> Maint { get; set; } = new();
    public DateTime? MaintUntil { get; set; }
    public string? MaintBy { get; set; }
    /// <summary>1.1 security: console only over HTTPS (other PCs are sent to port 8443), and an own certificate (PFX, password protected here).</summary>
    public bool HttpsOnly { get; set; }
    public string? CertPassword { get; set; }
    /// <summary>1.1: sign out after this many idle minutes (0 = never) and after this many hours in any case.</summary>
    public int IdleMinutes { get; set; }
    public int SessionHours { get; set; } = 12;
    /// <summary>1.1 password rules for local accounts.</summary>
    public int PwMinLen { get; set; } = 8;
    public bool PwMix { get; set; }
    public bool PwSymbol { get; set; }
    public int PwMaxDays { get; set; }
    /// <summary>1.1: wrong passwords before a sign-in name is locked, and for how many minutes.</summary>
    public int LockFails { get; set; } = 5;
    public int LockMinutes { get; set; } = 5;
    /// <summary>0.8: Active Directory / LDAP sign-in.</summary>
    public bool DirOn { get; set; }
    public string DirServer { get; set; } = "";
    public int DirPort { get; set; } = 389;
    public bool DirSsl { get; set; }
    /// <summary>Domain for short names: "corp.local" (sign in as user@corp.local) or "CORP" (CORP\user).</summary>
    public string DirDomain { get; set; } = "";
    public string DirBaseDn { get; set; } = "";
    /// <summary>Optional service account to look people up (needed for directories that are not Active Directory).</summary>
    public string DirBindUser { get; set; } = "";
    public string? DirBindSecret { get; set; }
    /// <summary>18 Dec 2026 (R3): single sign-on. Kind "oidc" or "saml"; preset "entra", "google" or "" (other).</summary>
    public bool SsoOn { get; set; }
    public string SsoKind { get; set; } = "oidc";
    public string SsoPreset { get; set; } = "";
    public string SsoName { get; set; } = "";
    /// <summary>OpenID: the issuer (https://login.microsoftonline.com/{tenant}/v2.0, https://accounts.google.com…).</summary>
    public string SsoIssuer { get; set; } = "";
    public string SsoClientId { get; set; } = "";
    public string? SsoClientSecret { get; set; }
    /// <summary>SAML: the provider's sign-in address, its Entity ID (optional check) and signing certificate (Base64 or PEM).</summary>
    public string SsoSamlUrl { get; set; } = "";
    public string SsoSamlIssuer { get; set; } = "";
    public string SsoSamlCert { get; set; } = "";
    public string SsoGroupsClaim { get; set; } = "groups";
    /// <summary>Allowed e-mail domains (comma separated); with a default role, anyone from them comes in with that role.</summary>
    public string SsoDomains { get; set; } = "";
    public string SsoDefaultRole { get; set; } = "";
    /// <summary>Hide the user name / password form (local accounts can still sign in from /#local).</summary>
    public bool SsoOnly { get; set; }
    /// <summary>0.8 licensing: the licence key, and when the 30-day trial started (protected).</summary>
    public string? LicenceKey { get; set; }
    /// <summary>10 Dec 2026: 90-day product trial keys (from the licence server, or from Hipersign for a site without internet).</summary>
    public List<string> TrialKeys { get; set; } = new();
    /// <summary>1.4: default language of the console, the wall's own screens and the share pages ("en", "ar").</summary>
    public string? Language { get; set; }
    // 1.4 online activation: the code the key came from (for "Move to another PC" and the daily check-in), the licence
    // server, and the last time it answered.
    public string? LicenceCode { get; set; }
    public string? LicenceServer { get; set; }
    public DateTime? LicenceChecked { get; set; }
    public string? TrialStart { get; set; }
}

public class LogEntry
{
    public long Id { get; set; }
    public string T { get; set; } = "";
    public string User { get; set; } = "";
    public string Cat { get; set; } = "";
    public string Ev { get; set; } = "";
    public string Res { get; set; } = "OK";
}

/// <summary>Who is making a request.</summary>
public record Actor(string Id, string Name, string Role)
{
    public int Level => Roles.Level(Role);
    /// <summary>0.8: sources and layouts this caller may use; null = all (administrators always all).</summary>
    public IReadOnlySet<string>? Srcs { get; init; }
    public IReadOnlySet<string>? Lays { get; init; }
    public IReadOnlySet<string>? WallIds { get; init; }
    public bool CanWall(string? id) => Level >= 3 || WallIds == null || WallIds.Contains(string.IsNullOrEmpty(id) ? "main" : id);
    /// <summary>0.8: signed in, but two-step sign-in must be set up before anything else.</summary>
    public bool Needs2fa { get; init; }
    /// <summary>0.9: a paired touch panel.</summary>
    public bool IsPanel { get; init; }
    public bool CanSource(string id) => Level >= 3 || Srcs == null || Srcs.Contains(id);
    public bool CanLayout(string id) => Level >= 3 || Lays == null || Lays.Contains(id);
    /// <summary>1.3: may start recordings.</summary>
    public bool NoRecord { get; init; }
    public bool CanRecord => Level >= 3 || (Level >= 1 && !NoRecord && !IsPanel);
    public bool Restricted => Level < 3 && (Srcs != null || Lays != null || WallIds != null);
    public static readonly Actor System = new("system", "System", Roles.Admin);
}

/// <summary>How the controller switches one physical screen on and off (0.4).</summary>
public class Screen
{
    public string Id { get; set; } = "";
    public string Name { get; set; } = "";
    /// <summary>pjlink (projectors and many displays), samsung (MDC), lg, or wol (Wake-on-LAN only).</summary>
    public string Protocol { get; set; } = "samsung";
    /// <summary>tcp or serial.</summary>
    public string Transport { get; set; } = "tcp";
    public string Host { get; set; } = "";
    public int Port { get; set; }
    public string? SerialPort { get; set; }
    public int Baud { get; set; } = 9600;
    /// <summary>Samsung MDC display id or LG set id (0 = all displays on the RS232 chain).</summary>
    public int SetId { get; set; } = 1;
    /// <summary>PJLink password (DPAPI-protected on Windows).</summary>
    public string? Secret { get; set; }
    /// <summary>MAC address for Wake-on-LAN, sent before "on" (many displays switch their network off in standby).</summary>
    public string? Mac { get; set; }
    /// <summary>Last known power state: on, off, unknown, error.</summary>
    public string State { get; set; } = "unknown";
    public string Detail { get; set; } = "";
    /// <summary>28 Dec 2026 (redundant pair): the input this screen shows the main controller on, and the backup
    /// controller's input (hdmi1 … hdmi4, dp1, dp2, dvi, or raw:XX for a code of the screen's own). Empty = not switched.</summary>
    public string? Input { get; set; }
    public string? InputBackup { get; set; }
    /// <summary>The controller output that feeds this screen (as the engine names it, e.g. "\\.\DISPLAY3"): when only that
    /// output of the main controller fails, the backup switches this screen alone.</summary>
    public string? Output { get; set; }
    /// <summary>The input the screen said it shows, the last time it was asked.</summary>
    public string? InputNow { get; set; }
}

/// <summary>1.1: a regular maintenance window. While one is on, health alerts are not sent and signal alarms do not start.</summary>
public class MaintWindow
{
    public string Id { get; set; } = "";
    public string Name { get; set; } = "Maintenance";
    public string Days { get; set; } = "Sun";
    public string From { get; set; } = "02:00";
    public string To { get; set; } = "04:00";
    public bool On { get; set; } = true;
}

/// <summary>1.2: a message across a wall: shown on every display over everything else, until cleared or Until.</summary>
/// <summary>14 Dec 2026, System → Maintenance: the walls show black or a maintenance slide (Show = black | slate)
/// while technicians work; layouts and sources can still be changed and show when it ends.</summary>
public class Maintenance { public bool On { get; set; } public string Show { get; set; } = "slate"; public string Text { get; set; } = "Under maintenance. Back shortly."; public DateTime? Since { get; set; } public string By { get; set; } = ""; }
public class WallMessage
{
    public string Wall { get; set; } = "main";
    public string Text { get; set; } = "";
    /// <summary>emergency (red), warning (amber) or info (blue).</summary>
    public string Style { get; set; } = "info";
    /// <summary>top, middle, bottom (a band on each display) or full (each display filled).</summary>
    public string Pos { get; set; } = "bottom";
    public bool Blink { get; set; }
    /// <summary>12 Dec 2026: shown once across the entire wall instead of on each display.</summary>
    public bool Span { get; set; }
    public DateTime? Until { get; set; }
    public string By { get; set; } = "";
    public DateTime Since { get; set; } = DateTime.UtcNow;
}

/// <summary>12 Dec 2026, control-room AI phase 2: something for the AI to look for in the cameras, in plain words.</summary>
public class AiWatchRule
{
    public string Id { get; set; } = "";
    /// <summary>"a person in the car park", "smoke or fire", "a vehicle stopped on the hard shoulder".</summary>
    public string Text { get; set; } = "";
    /// <summary>Sources this rule is for (empty = every watched source).</summary>
    public List<string> Sources { get; set; } = new();
    /// <summary>Only between these times (HH:mm, may cross midnight); empty = always.</summary>
    public string From { get; set; } = "";
    public string To { get; set; } = "";
    /// <summary>1 note, 2 important, 3 urgent.</summary>
    public int Priority { get; set; } = 2;
    /// <summary>Put the camera on the wall at once, without waiting for the operator (off by default).</summary>
    public bool OnWall { get; set; }
    public bool On { get; set; } = true;
}

/// <summary>12 Dec 2026: the AI speed test of this PC (or its AI computer).</summary>
public class AiBenchResult
{
    public DateTime At { get; set; }
    /// <summary>Words a second the text model writes (about), seconds for the speech model to hear 11 s of speech, seconds per camera picture.</summary>
    public double? TextWps { get; set; }
    public double? SpeechSec { get; set; }
    public double? VisionSec { get; set; }
    public string Notes { get; set; } = "";
}

// ---------- 12 Dec 2026: Hipersign Sign Pro ----------

/// <summary>A signage screen: a player (Android, Windows or a browser) paired with a code. Its key is shown once at pairing.</summary>
public class DsPlayer
{
    /// <summary>24 Dec 2026 (Simulator): a virtual screen made by the simulator, drawn in the browser. SimKey is its key
    /// (kept so the simulator page can open it again); it sends no alert emails and is removed with the simulator.</summary>
    public bool Sim { get; set; }
    public string SimKey { get; set; } = "";
    public string Id { get; set; } = "";
    public string Name { get; set; } = "";
    public string KeyHash { get; set; } = "";
    /// <summary>Groups it belongs to ("Kochi branch", "Menu boards"); schedules and alerts can target a group.</summary>
    public List<string> Groups { get; set; } = new();
    /// <summary>landscape, portrait (90° clockwise) or portrait-left (90° anticlockwise): the player turns what it shows.</summary>
    public string Orientation { get; set; } = "landscape";
    /// <summary>What plays when no schedule entry is on: "layout:ID", "playlist:ID" or "" (the default for all players).</summary>
    public string Default { get; set; } = "";
    public string Notes { get; set; } = "";
    /// <summary>15 Dec 2026: the screen's own time zone (IANA, "Asia/Dubai"); "" = the account's (this server's). Its
    /// schedule, on/off hours and daily restart run in this zone.</summary>
    public string Tz { get; set; } = "";
    public DateTime Paired { get; set; } = DateTime.UtcNow;
    public DateTime? LastSeen { get; set; }
    public string Ip { get; set; } = "";
    public string Platform { get; set; } = "";
    public string Version { get; set; } = "";
    public int Width { get; set; }
    public int Height { get; set; }
    /// <summary>13 Dec 2026 (screen control): when the screen shows content (outside: black and dimmed); none = always.</summary>
    public List<DsHours> Hours { get; set; } = new();
    /// <summary>30 Dec 2026: "" = the original video files, 4K and 8K included; "hd" = the lighter Full HD copy, for a weak box.</summary>
    public string Quality { get; set; } = "";
    /// <summary>30 Dec 2026: "" = videos play in the page; "native" = the Android app's own video player (a trial).</summary>
    public string Player { get; set; } = "";
    /// <summary>Sound level 0–100 for items that are not muted.</summary>
    public int Volume { get; set; } = 80;
    /// <summary>HH:mm: the player starts afresh every day at this time; empty = never.</summary>
    public string RestartAt { get; set; } = "";
    /// <summary>18 Dec 2026: seconds the player app may be off the screen before its watchdog brings it back (0 = off).</summary>
    public int Watchdog { get; set; } = 60;
    /// <summary>18 Dec 2026: screens in step: this screen's timing nudge (ms, + = later), and its place in a "moving across"
    /// group (0, 1, 2…: the picture on screen 1 moves to screen 2, then 3); -1 = not moving across.</summary>
    public int Nudge { get; set; }
    public int Chase { get; set; } = -1;
    /// <summary>13 Dec 2026: count the people watching with a USB camera at the screen (Private AI add-on; only numbers kept).</summary>
    public bool Audience { get; set; }
    /// <summary>13 Dec 2026, Sign Pro 3 part 1: screens with the same sync name play their content in step (each item
    /// starts at the same moment, videos kept to the frame). With Span, this screen shows only its part of the picture:
    /// column Col and row Row (from 1) of a Cols × Rows wall of separate screens; Bezel = the gap between two screens'
    /// pictures, in % of a screen's width, hidden like a video wall's bezel.</summary>
    public string Sync { get; set; } = "";
    public DsSpan? Span { get; set; }
}
public class DsNotify
{
    public bool On { get; set; }
    public int OfflineMin { get; set; } = 10;
    public bool Back { get; set; } = true;
    public int StorageMb { get; set; } = 1024;
    public int TempC { get; set; } = 80;
    public List<DsContact> Contacts { get; set; } = new();
    /// <summary>A WhatsApp gateway's address with {to} and {text}, kept protected (it usually holds an API key).</summary>
    public string? WaUrl { get; set; }
    public string WaMethod { get; set; } = "GET";
    /// <summary>For POST: the body with {to} and {text} (JSON-escaped).</summary>
    public string WaBody { get; set; } = "";
    public string Country { get; set; } = "91";
}
/// <summary>13 Dec 2026, smart content: a simple rule on a playlist item, checked by the screen before each item.
///   weather: Is = rain | clear | cloudy | snow (the sky now where the screens are, Settings.DsPlace);
///   temp: Op (above / below) Value °C; counter: a Sign Pro counter's number Op Value (a queue length set by the
///   till or the token machine); audience: people watching this screen now Op Value (the audience counter);
///   time: From–To (HH:mm, over midnight allowed) on Days (0 = Sunday; empty = every day).</summary>
public class DsWhen
{
    public string Kind { get; set; } = "weather";
    public string Is { get; set; } = "";
    public string Op { get; set; } = "above";
    public double Value { get; set; }
    public string Name { get; set; } = "";
    public string From { get; set; } = "";
    public string To { get; set; } = "";
    public List<int> Days { get; set; } = new();
    /// <summary>18 Dec 2026 (R3 rules): a cell of a published sheet ("sheet" rules), the text for "is" / "is not", and
    /// up to three more conditions that must all hold too.</summary>
    public string Url { get; set; } = "";
    public string Cell { get; set; } = "";
    public string Text { get; set; } = "";
    public List<DsWhen>? Also { get; set; }
}
public class DsSpan { public int Cols { get; set; } = 1; public int Rows { get; set; } = 1; public int Col { get; set; } = 1; public int Row { get; set; } = 1; public double Bezel { get; set; }
    /// <summary>18 Dec 2026: pictures and videos on the whole wall: "stretch" (every screen used, shape changed), "cover"
    /// (filled, edges cut) or "" (each item's own fit).</summary>
    public string Fit { get; set; } = ""; }
/// <summary>Where the screens are, for weather rules.</summary>
public class DsPlace { public string Name { get; set; } = ""; public double Lat { get; set; } public double Lon { get; set; } }
public class DsReportMail
{
    public bool On { get; set; }
    /// <summary>0 = Sunday … 6 = Saturday; sent that morning, for the seven days before.</summary>
    public int Day { get; set; } = 1;
    public string To { get; set; } = "";
    /// <summary>Only items whose name has this, or whose media carry this tag (one advertiser), and these groups.</summary>
    public string Q { get; set; } = "";
    public string Tag { get; set; } = "";
    public List<string> Groups { get; set; } = new();
    public string LastSent { get; set; } = "";
}
public class DsContact
{
    public string Name { get; set; } = "";
    public string Email { get; set; } = "";
    public string WhatsApp { get; set; } = "";
    /// <summary>Screen groups this person looks after; empty = every screen.</summary>
    public List<string> Groups { get; set; } = new();
}
public class DsHours
{
    public List<int> Days { get; set; } = new();
    public string On { get; set; } = "08:00";
    public string Off { get; set; } = "22:00";
}

/// <summary>One item of a playlist.</summary>
public class DsItem
{
    public string Id { get; set; } = "";
    /// <summary>media (an image or video from the media library), web (a web page), text (a text slide), playlist (another playlist).</summary>
    public string Kind { get; set; } = "media";
    public string Src { get; set; } = "";
    public string Url { get; set; } = "";
    public string Title { get; set; } = "";
    public string Text { get; set; } = "";
    public string Bg { get; set; } = "#0f2a5c";
    public string Fg { get; set; } = "#ffffff";
    /// <summary>Seconds on screen; 0 for a video = to its end.</summary>
    public int Secs { get; set; } = 10;
    /// <summary>fade, slide or none.</summary>
    public string Transition { get; set; } = "fade";
    /// <summary>cover (fill, crop), contain (whole picture, bars) or stretch.</summary>
    public string Fit { get; set; } = "auto";
    public bool Mute { get; set; } = true;
    /// <summary>Plays only between these dates (yyyy-MM-dd, either may be empty).</summary>
    public string From { get; set; } = "";
    public string Until { get; set; } = "";
    /// <summary>12 Dec 2026: a slide made in the designer (kind "design").</summary>
    public DsDesign? Design { get; set; }
    /// <summary>12 Dec 2026: a widget (kind "widget"): weather, clock, countdown, news, table, YouTube, QR, counter.</summary>
    public DsWidget? Widget { get; set; }
    /// <summary>Web pages: reload every so many minutes (0 = never), zoom in percent, scrolled down so many pixels.</summary>
    public int Refresh { get; set; }
    public int Zoom { get; set; } = 100;
    public int Scroll { get; set; }
    /// <summary>13 Dec 2026: an advertiser's item: each screen keeps a photo of it on screen, once an hour.</summary>
    public bool Proof { get; set; }
    /// <summary>13 Dec 2026 (Sign Pro AI, smart content): plays only when this is true; null = always.</summary>
    public DsWhen? When { get; set; }
    /// <summary>18 Dec 2026 (R4): in the bundle only, a slot of the ad break: the campaign, and its files in turn.</summary>
    public string? Camp { get; set; }
    public List<string>? Rot { get; set; }
}
public class DsWidget
{
    /// <summary>clock, countdown, weather, rss, sheet, youtube, qr, counter.</summary>
    public string Type { get; set; } = "clock";
    public string Title { get; set; } = "";
    public string Url { get; set; } = "";
    public string Place { get; set; } = "";
    public double Lat { get; set; }
    public double Lon { get; set; }
    /// <summary>Countdown target, local time yyyy-MM-ddTHH:mm.</summary>
    public string To { get; set; } = "";
    public string DoneText { get; set; } = "";
    /// <summary>Counter name (now serving).</summary>
    public string Name { get; set; } = "";
    public string Caption { get; set; } = "";
    public string Bg { get; set; } = "#0f2a5c";
    public string Fg { get; set; } = "#ffffff";
    public string Accent { get; set; } = "#f2a20c";
    public bool H24 { get; set; }
    /// <summary>16 Dec 2026: YouTube with sound (the player apps allow it; browsers start it muted).</summary>
    public bool Sound { get; set; }
    // 16 Dec 2026 (R1): fields of the newer widgets.
    /// <summary>Lines of text: ticker messages, notices, people, post links, world clocks, the day's schedule.</summary>
    public string Text { get; set; } = "";
    /// <summary>A choice that depends on the widget: ticker source (text, rss, sheet), prayer method, people source…</summary>
    public string Mode { get; set; } = "";
    /// <summary>A second choice: prayer Asr school (hanafi), date calendars, rates gold on/off…</summary>
    public string Opt { get; set; } = "";
    /// <summary>Rates: the home currency (INR, AED…).</summary>
    public string Base { get; set; } = "";
    /// <summary>Dashboard: reload every N minutes, zoom %, scroll down and right (pixels).</summary>
    public int Refresh { get; set; }
    public int Zoom { get; set; } = 100;
    public int Scroll { get; set; }
    public int Left { get; set; }
    /// <summary>Seconds per page or post (slides, social, notices).</summary>
    public int Every { get; set; }
}

/// <summary>12 Dec 2026: a slide from the Sign Pro designer. Positions in percent of the slide; sizes of text and corners
/// in percent of its height.</summary>
public class DsDesign
{
    public string Name { get; set; } = "";
    public int W { get; set; } = 1920;
    public int H { get; set; } = 1080;
    public string Bg { get; set; } = "#0f2a5c";
    public string BgSrc { get; set; } = "";
    public int BgDim { get; set; }
    public List<DsEl> Els { get; set; } = new();
}
public class DsEl
{
    public string Id { get; set; } = "";
    /// <summary>text, prices, image, logo, qr, shape.</summary>
    public string Type { get; set; } = "text";
    public double X { get; set; }
    public double Y { get; set; }
    public double W { get; set; } = 20;
    public double H { get; set; } = 10;
    public string Text { get; set; } = "";
    public string Src { get; set; } = "";
    public string Url { get; set; } = "";
    public string Color { get; set; } = "#ffffff";
    public string Fill { get; set; } = "";
    public string Accent { get; set; } = "";
    public double Size { get; set; } = 6;
    public string Align { get; set; } = "left";
    public string Valign { get; set; } = "middle";
    public int Weight { get; set; } = 600;
    public string Font { get; set; } = "brand";
    public string Fit { get; set; } = "cover";
    public double Radius { get; set; }
    public double Opacity { get; set; } = 100;
    public bool Shadow { get; set; }
    public List<DsPrice> Rows { get; set; } = new();
}
public class DsPrice { public string Name { get; set; } = ""; public string Price { get; set; } = ""; public string Note { get; set; } = ""; }
/// <summary>12 Dec 2026: the brand kit used by designer templates and logo blocks.</summary>
public class DsBrand
{
    public string Logo { get; set; } = "";
    public string Font { get; set; } = "poppins";
    public List<string> Colors { get; set; } = new() { "#0f2a5c", "#1f6feb", "#f2a20c", "#111827", "#ffffff" };
}

public class DsPlaylist
{
    public string Id { get; set; } = "";
    public string Name { get; set; } = "";
    public List<DsItem> Items { get; set; } = new();
    public bool Shuffle { get; set; }
    public DateTime Updated { get; set; } = DateTime.UtcNow;
    public string By { get; set; } = "";
}

/// <summary>A part of a layout, in percent of the screen.</summary>
public class DsZone
{
    public string Id { get; set; } = "";
    public string Name { get; set; } = "";
    public double X { get; set; }
    public double Y { get; set; }
    public double W { get; set; } = 100;
    public double H { get; set; } = 100;
    /// <summary>playlist, ticker (scrolling text), clock or text.</summary>
    public string Kind { get; set; } = "playlist";
    public string Playlist { get; set; } = "";
    public string Text { get; set; } = "";
    public string Bg { get; set; } = "#000000";
    public string Fg { get; set; } = "#ffffff";
}

/// <summary>A screen layout: zones, from a ready-made template (full, split, L-bar, ticker, portrait…).</summary>
/// <summary>13 Dec 2026, Sign Pro 3 part 2: a touch kiosk. Its home page is a grid of big buttons; each opens a playlist,
/// a picture or video, or a web page, full screen with Home and Back. Nobody touching for IdleSecs: back to the
/// attract loop (a playlist), or to the home page when there is none. Played with the content "kiosk:{id}".</summary>
public class DsKiosk
{
    public string Id { get; set; } = "";
    public string Name { get; set; } = "";
    public string Title { get; set; } = "";
    public string Subtitle { get; set; } = "";
    public string Bg { get; set; } = "#0f172a";
    public string Fg { get; set; } = "#ffffff";
    public string Accent { get; set; } = "#125aa7";
    public string BgSrc { get; set; } = "";
    public bool Logo { get; set; } = true;
    public string Attract { get; set; } = "";
    public int IdleSecs { get; set; } = 60;
    public List<DsKButton> Buttons { get; set; } = new();
    /// <summary>19 Dec 2026 (Adipoly: more design options, and portrait): how the home page looks.</summary>
    public DsKDesign Design { get; set; } = new();
    /// <summary>24 Dec 2026 (Adipoly: improve the kiosks): more pages of buttons, opened by a button with the target
    /// page:{id} (Menu → Starters, Mains, Drinks; Directory → Floor 1, Floor 2). Up to 12 pages, each up to 24 buttons.</summary>
    public List<DsKPage> Pages { get; set; } = new();
    /// <summary>24 Dec 2026: the kiosk's own language (en, ar, zh, hi, ml, ta, fr, es, de, ru, tr, ur): its built-in words
    /// (Back, Home, Still there?, search) in that language, and right to left for Arabic and Urdu.</summary>
    public string Lang { get; set; } = "";
    /// <summary>24 Dec 2026: language buttons on the home page, each opening another kiosk on the same screen (for example
    /// "العربية" opening the Arabic copy). Nobody touching it: back to this kiosk.</summary>
    public List<DsKLang> Langs { get; set; } = new();
    public DateTime Updated { get; set; } = DateTime.UtcNow;
    /// <summary>The buttons of the home page and of every other page.</summary>
    public IEnumerable<DsKButton> AllButtons() => Buttons.Concat((Pages ?? new()).SelectMany(p => p.Buttons ?? new()));
}
/// <summary>Target: playlist:{id}, media:{id} or web:{url}. 19 Dec 2026: Image, a picture from the library on the button.
/// 24 Dec 2026: page:{id} (another page of buttons of this kiosk) and info: (an information card made in the kiosk
/// itself, from Info: text, a picture, a price and a QR code to take on a phone).</summary>
public class DsKButton { public string Id { get; set; } = ""; public string Label { get; set; } = ""; public string Sub { get; set; } = ""; public string Icon { get; set; } = ""; public string Color { get; set; } = ""; public string Target { get; set; } = ""; public string Image { get; set; } = ""; public DsKInfo? Info { get; set; } }
/// <summary>24 Dec 2026: an information card on a kiosk (a dish, a shop, a doctor, a room, a product).</summary>
public class DsKInfo
{
    public string Text { get; set; } = "";       // up to 1500 characters; new lines kept
    public string Price { get; set; } = "";      // shown large, e.g. "AED 24" or "From ₹ 1,499"
    public string Picture { get; set; } = "";    // a picture from the media library
    public string Where { get; set; } = "";      // a short line with a pin: "Level 1 · next to the lifts"
    public string Qr { get; set; } = "";         // a link or text, shown as a QR code to scan with a phone
    public string QrLabel { get; set; } = "";    // the words under it: "Scan to book"
}
public class DsKLang { public string Label { get; set; } = ""; public string Kiosk { get; set; } = ""; }
/// <summary>24 Dec 2026: another page of buttons of a kiosk, with its own title.</summary>
public class DsKPage { public string Id { get; set; } = ""; public string Title { get; set; } = ""; public string Subtitle { get; set; } = ""; public List<DsKButton> Buttons { get; set; } = new(); }
/// <summary>19 Dec 2026: a touch kiosk's design. Shape: any (fits the screen), landscape or portrait (the page keeps that
/// shape, centred on a screen of the other shape). Style: tile, glass, outline, card, list or picture. Columns: 0 = fitted
/// to the screen. Hero: the first button large across the top.</summary>
public class DsKDesign
{
    public string Shape { get; set; } = "any";
    public string Theme { get; set; } = "";
    public string Style { get; set; } = "tile";
    public int Columns { get; set; }
    public bool Hero { get; set; }
    public string Corners { get; set; } = "soft";    // square, soft, round
    public string Gap { get; set; } = "normal";      // tight, normal, wide
    public int TextPct { get; set; } = 100;          // 70-150
    public int IconPct { get; set; } = 100;          // 50-200
    public string Font { get; set; } = "system";     // system, rounded, serif, condensed
    public string Align { get; set; } = "center";    // the title: center or left
    public bool Clock { get; set; }
    public string Banner { get; set; } = "";         // a picture across the top
    public string Bg2 { get; set; } = "";            // a second colour: a gradient
    public int Dim { get; set; }                     // 0-80: darkens the background picture
    public string Footer { get; set; } = "";
    public string HomePos { get; set; } = "bottom-left";   // bottom-left, bottom-center, bottom-right, top-left, top-right
    public string HomeLabel { get; set; } = "";
    public string Hint { get; set; } = "";
    public string Motion { get; set; } = "rise";     // none, fade, rise, pop
    /// <summary>24 Dec 2026: a few seconds before going back, ask "Still there?" with a countdown (on by default).</summary>
    public bool IdleWarn { get; set; } = true;
    /// <summary>24 Dec 2026: on a tall screen, the buttons sit in the lower part, within reach of children and people in a wheelchair.</summary>
    public bool Reach { get; set; }
    public string BackLabel { get; set; } = "";      // the Back button's words (default "Back")
    public string WarnText { get; set; } = "";       // the "Still there?" words, in the kiosk's own language if wished
    /// <summary>24 Dec 2026: a 🔍 search on the home page, with a keyboard on the screen, over every button and card.</summary>
    public bool Search { get; set; }
}
public class DsLayout
{
    public string Id { get; set; } = "";
    public string Name { get; set; } = "";
    public string Template { get; set; } = "full";
    /// <summary>landscape or portrait: the shape it is designed for.</summary>
    public string Shape { get; set; } = "landscape";
    public string Bg { get; set; } = "#000000";
    /// <summary>12 Dec 2026: the screen size it is designed for, in pixels (the parts are kept in percent, so it plays on any
    /// screen of that shape; the size only shapes the editor and shows each part's pixels).</summary>
    public int Width { get; set; } = 1920;
    public int Height { get; set; } = 1080;
    public List<DsZone> Zones { get; set; } = new();
    public DateTime Updated { get; set; } = DateTime.UtcNow;
}

/// <summary>A schedule entry: what plays on which screens, on which days and hours, between which dates.</summary>
public class DsEvent
{
    public string Id { get; set; } = "";
    public string Name { get; set; } = "";
    /// <summary>"layout:ID" or "playlist:ID".</summary>
    public string Content { get; set; } = "";
    /// <summary>Player ids and group names; both empty = every player.</summary>
    public List<string> Players { get; set; } = new();
    public List<string> Groups { get; set; } = new();
    /// <summary>0 = Sunday … 6 = Saturday; empty = every day.</summary>
    public List<int> Days { get; set; } = new();
    /// <summary>HH:mm; both empty = all day. May cross midnight.</summary>
    public string From { get; set; } = "";
    public string To { get; set; } = "";
    public string StartDate { get; set; } = "";
    public string EndDate { get; set; } = "";
    /// <summary>Higher wins when two entries overlap.</summary>
    public int Priority { get; set; } = 1;
    public bool On { get; set; } = true;
    public DateTime Created { get; set; } = DateTime.UtcNow;
    /// <summary>12 Dec 2026, "Play now": plays until this time, over everything else scheduled; removed an hour after.</summary>
    public DateTime? Until { get; set; }
}

/// <summary>An alert that overrides everything on the chosen screens until it is cleared or ends.</summary>
public class DsAlert
{
    public string Id { get; set; } = "";
    public string Text { get; set; } = "";
    /// <summary>emergency (red), warning (amber) or info (blue).</summary>
    public string Style { get; set; } = "emergency";
    /// <summary>full (the whole screen) or band (a band across the bottom, the content keeps playing).</summary>
    public string Pos { get; set; } = "full";
    public List<string> Groups { get; set; } = new();
    public List<string> Players { get; set; } = new();
    public DateTime Since { get; set; } = DateTime.UtcNow;
    public DateTime? Until { get; set; }
    public string By { get; set; } = "";
    /// <summary>16 Dec 2026 (R1): started by an alert feed (its id) and the CAP message's identifier; empty when typed.</summary>
    public string Feed { get; set; } = "";
    public string Key { get; set; } = "";
}

/// <summary>16 Dec 2026 (R1): an emergency alert feed (CAP 1.2, or RSS/Atom carrying CAP) that puts alerts on the screens
/// by itself and takes them down when the feed cancels them or they expire.</summary>
public class DsAlertFeed
{
    public string Id { get; set; } = "";
    public string Name { get; set; } = "";
    public string Url { get; set; } = "";
    public bool On { get; set; } = true;
    /// <summary>The least severe alert shown: Extreme, Severe, Moderate or Minor.</summary>
    public string MinSeverity { get; set; } = "Severe";
    /// <summary>Words of the area (comma between them); an alert is shown when its area mentions one. Empty = any area.</summary>
    public string Area { get; set; } = "";
    /// <summary>Also show messages marked Test or Exercise (for trying the set-up).</summary>
    public bool Tests { get; set; }
    public string Pos { get; set; } = "full";
    public List<string> Groups { get; set; } = new();
    public List<string> Players { get; set; } = new();
    public DateTime? Checked { get; set; }
    public string Error { get; set; } = "";
    public int Active { get; set; }
    /// <summary>Messages someone cleared by hand: not shown again by this feed.</summary>
    public List<string> Dismissed { get; set; } = new();
}

/// <summary>23 Dec 2026: a grid saved with a wall. Either an even grid (C × R) or uneven cells, each [x, y, w, h] as
/// fractions (0–1) of the area: the whole wall (Scope "wall"), every display (Disp 0) or one display (Disp N).</summary>
public class WallGrid
{
    public string Id { get; set; } = "";
    public string Name { get; set; } = "";
    public string Scope { get; set; } = "wall";
    public int Disp { get; set; }
    public int C { get; set; } = 2;
    public int R { get; set; } = 2;
    public List<double[]>? Cells { get; set; }
    public bool Default { get; set; }
}
/// <summary>23 Dec 2026: a window style.</summary>
public class WinStyle
{
    public string Id { get; set; } = "";
    public string Name { get; set; } = "";
    public bool Cap { get; set; } = true;
    public string LabelPos { get; set; } = "tl";
    public bool Border { get; set; }
    public string Bcol { get; set; } = "#e5484d";
    public int BorderW { get; set; }
    public string Fit { get; set; } = "stretch";
    public int Opacity { get; set; } = 100;
    /// <summary>Crop as a window keeps it (percent cut from the left, top, right, bottom), or null to leave each window's own crop.</summary>
    public double[]? Crop { get; set; }
}
