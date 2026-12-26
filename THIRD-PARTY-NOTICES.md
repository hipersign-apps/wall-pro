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
| [three.js](https://threejs.org/) r170 (three.module.min.js, CSS3DRenderer) | The 3D rooms of the Sign Pro live guide (`console/vendor/three`) | MIT |
| [UxPlay](https://github.com/FDH2/UxPlay) 1.74 | AirPlay receiver (`airplay\uxplay.exe`). A **separate program** that Wall Pro starts and talks to over its standard input and output; not linked into Wall Pro. Built with a small patch (`airplay/uxplay-wallpro.patch`) that reports connections and asks Wall Pro to approve devices. | **GPL 3.0**. Complete corresponding source, the patch and the build script are installed in `airplay\source`. |
| GStreamer, GLib, OpenSSL, libplist, FFmpeg (MSYS2 builds) | Runtime of the AirPlay receiver, in `airplay\` only | LGPL 2.1+ (GStreamer, GLib, libplist), LGPL or GPL as built by MSYS2 (FFmpeg), Apache 2.0 (OpenSSL); sources at https://packages.msys2.org |
| [whisper.cpp](https://github.com/ggml-org/whisper.cpp) 1.9.5 and [llama.cpp](https://github.com/ggml-org/llama.cpp) b12939, with ggml | Meeting-room AI (1.6): separate programs in the AI pack (`whisper-server`, `llama-server`), installed in the data folder | MIT |
| [Whisper](https://github.com/openai/whisper) models (ggml format) | Speech to text, downloaded by the administrator | MIT |
| [Qwen](https://huggingface.co/Qwen) 3.5 and 3.6 models (GGUF by Unsloth) | Meeting notes, downloaded by the administrator | Apache 2.0 |
| [sherpa-onnx](https://github.com/k2-fsa/sherpa-onnx) 1.13.7, with [ONNX Runtime](https://github.com/microsoft/onnxruntime) | Who spoke when (1.6d): voice prints, in the AI pack's speakers folder | Apache 2.0 (ONNX Runtime: MIT) |
| [3D-Speaker](https://github.com/modelscope/3D-Speaker) CAM++ voice model (zh/en, 16 kHz) | Who spoke when | Apache 2.0 |
| [YuNet](https://github.com/opencv/opencv_zoo/tree/main/models/face_detection_yunet) face detector (2023mar) | Who was in the room (1.6e), in the AI pack's faces folder | MIT |
| [SFace](https://github.com/opencv/opencv_zoo/tree/main/models/face_recognition_sface) face recognition model (2021dec) | Who was in the room | Apache 2.0 |
| [ONNX Runtime](https://github.com/microsoft/onnxruntime) .NET bindings (Microsoft.ML.OnnxRuntime.Managed 1.27.1) | Runs the face models with the ONNX Runtime from the AI pack | MIT |
| jfk.wav (whisper.cpp sample, a 1961 speech) | "Test the AI" | Public domain |
| [AndroidX WebKit](https://developer.android.com/jetpack/androidx/releases/webkit) 1.12, AndroidX Core, [OkHttp](https://square.github.io/okhttp/) 4.12 | RoomBook Panel Android app (1.9): the door page and its requests to the server | Apache 2.0 |
| [QR Code Generator](https://github.com/kazuhikoarase/qrcode-generator) 1.5 by Kazuhiko Arase | QR code on the meeting room welcome screen (`console/vendor/qrcode`) | MIT |
| [hls.js](https://github.com/video-dev/hls.js) 1.7.5 (light build) | Live streams (HLS) on Sign Pro players (`console/vendor/hls`) | Apache 2.0 |

The source of GStreamer, including any version shipped with this installer, is available from
https://gstreamer.freedesktop.org/src/. The MIT licence texts are included with the respective packages.

AirPlay is a trademark of Apple Inc. The AirPlay receiver is not certified by Apple; it is based on the
independent, open-source UxPlay project. Hipersign will provide the corresponding source of UxPlay as
shipped, on request, for at least three years from the date of the release.
