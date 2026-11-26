# Third-party components

Hipersign Wall Pro is proprietary software of Hipersign. It uses these components under their own licences.

| Component | Use | Licence |
| --- | --- | --- |
| [GStreamer](https://gstreamer.freedesktop.org) runtime | Video and stream decoding. Installed separately by the official runtime installer and loaded as separate DLLs; not modified. | LGPL 2.1 or later |
| [Microsoft Edge WebView2](https://developer.microsoft.com/microsoft-edge/webview2/) SDK and loader | Web page sources. The runtime is Microsoft's own and installed by its official installer. | BSD 3-clause (SDK) |
| [FreeRDP](https://www.freerdp.com) 3 | RDP helper (WallRdp.exe), statically linked | Apache 2.0 |
| [OpenSSL](https://www.openssl.org) 3 | Encryption in the RDP helper | Apache 2.0 |
| [nlohmann/json](https://github.com/nlohmann/json) 3.11.3 | JSON in the wall engine | MIT |
| [.NET](https://dot.net) 8 runtime and ASP.NET Core | Control server | MIT |
| [Microsoft.Data.Sqlite](https://github.com/dotnet/efcore) / SQLite | Configuration database | MIT / public domain |
| System.IO.Ports | RS232 control | MIT |
| [PDF.js](https://mozilla.github.io/pdf.js/) 4.10 (pdfjs-dist) | Showing PDF documents on the wall (`console/vendor/pdfjs`) | Apache 2.0 |
| [UxPlay](https://github.com/FDH2/UxPlay) 1.74 | AirPlay receiver (`airplay\uxplay.exe`). A **separate program** that Wall Pro starts and talks to over its standard input and output; not linked into Wall Pro. Built with a small patch (`airplay/uxplay-wallpro.patch`) that reports connections and asks Wall Pro to approve devices. | **GPL 3.0**. Complete corresponding source, the patch and the build script are installed in `airplay\source`. |
| GStreamer, GLib, OpenSSL, libplist, FFmpeg (MSYS2 builds) | Runtime of the AirPlay receiver, in `airplay\` only | LGPL 2.1+ (GStreamer, GLib, libplist), LGPL or GPL as built by MSYS2 (FFmpeg), Apache 2.0 (OpenSSL); sources at https://packages.msys2.org |
| [QR Code Generator](https://github.com/kazuhikoarase/qrcode-generator) 1.5 by Kazuhiko Arase | QR code on the meeting room welcome screen (`console/vendor/qrcode`) | MIT |

The source of GStreamer, including any version shipped with this installer, is available from
https://gstreamer.freedesktop.org/src/. The MIT licence texts are included with the respective packages.

AirPlay is a trademark of Apple Inc. The AirPlay receiver is not certified by Apple; it is based on the
independent, open-source UxPlay project. Hipersign will provide the corresponding source of UxPlay as
shipped, on request, for at least three years from the date of the release.
