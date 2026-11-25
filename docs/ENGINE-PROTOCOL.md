# Engine protocol

The wall engine connects to the control server at `127.0.0.1:5251` (TCP). Each message is one JSON object on
one line (`\n`). If the connection drops, the engine keeps showing the last scene and reconnects every second.

## Server → engine

### `scene`
Sent on connect and after any change to the wall, sources, layouts or the layout on the wall. It replaces the
previous scene completely.

```json
{"type":"scene","layout":"Operations","mode":"auto",
 "wall":{"name":"Main wall","cols":2,"rows":2,"dw":1920,"dh":1080,"bg":"#000000","bezel":0},
 "windows":[{"id":"w1","x":0,"y":0,"w":1920,"h":1080,"z":1,"caption":"Gate camera","border":"#e5484d",
   "crop":[0,0,0,0],"audio":false,
   "src":{"id":"s1","type":"stream","name":"Gate camera","uri":"rtsp://10.20.1.21/main","backup":null,
          "transport":"TCP","lowLatency":true,"reconnectSec":5,"reload":0,"zoom":100,
          "user":null,"secret":null,"width":1920,"height":1080,"audioDevice":null}}],
 "audio":{"volume":80,"mute":false,"out":""}}
```

Coordinates are wall pixels: `0..cols*dw` by `0..rows*dh`. `caption` and `border` are omitted when off.
`mode`: `auto` (span all monitors when there are at least as many as displays, else a preview window),
`span` or `window`. `audio` on a window turns on that source's sound; `audio.out` is a Windows render endpoint id
(empty = default). `width`/`height` set the render size of web, VNC and RDP sources. `secret` is the decrypted
VNC/RDP password; it only ever travels over the loopback link. Source `type`: `hdmi` (uri = capture device name), `stream`, `media` / `image`
(uri = file path), `pattern` (uri = `bars`, `grid`, `motion`, `ident`), `web`, `vnc`, `rdp`.

### `snapshot`
`{"type":"snapshot","width":960}`: reply with a JPEG of the wall at that width.

### `quit`
Exit cleanly. The server's supervisor starts the engine again.

## Engine → server

| Message | When | Body |
| --- | --- | --- |
| `hello` | on connect | `version`, `gpu`, `gstreamer` |
| `hello` extras | on connect | `rdp`: helper present |
| `devices` | on connect and when devices change (checked every 30 s) | `list: [{name}]` video capture (new names become HDMI sources), `audioIn` / `audioOut: [{id,name}]` |
| `status` | every second | `fps`, `mode`, `gpu`, `video` (GStreamer found), `web` (WebView2 state), `layout`, `outputs: [{name,x,y,w,h,primary}]`, `sources: [{id,state,fmt,audio}]` |
| `snapshot` | reply | `jpeg`: base64 |
| `log` | optional | `text`, `level` (`info`/`warn`), written to the event log |

Source `state`: `playing`, `connecting`, `nosignal`, `error`, `unsupported`.
