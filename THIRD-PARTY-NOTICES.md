# Third-party components

Hipersign Wall Pro is proprietary software of Hipersign. It uses these components under their own licences.

| Component | Use | Licence |
| --- | --- | --- |
| [GStreamer](https://gstreamer.freedesktop.org) runtime | Video and stream decoding. Installed separately by the official runtime installer and loaded as separate DLLs; not modified. | LGPL 2.1 or later |
| [nlohmann/json](https://github.com/nlohmann/json) 3.11.3 | JSON in the wall engine | MIT |
| [.NET](https://dot.net) 8 runtime and ASP.NET Core | Control server | MIT |
| [Microsoft.Data.Sqlite](https://github.com/dotnet/efcore) / SQLite | Configuration database | MIT / public domain |
| System.IO.Ports | RS232 control | MIT |

The source of GStreamer, including any version shipped with this installer, is available from
https://gstreamer.freedesktop.org/src/. The MIT licence texts are included with the respective packages.
