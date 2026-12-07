# Hipersign RoomBook server (1.9)

The same control server as Wall Pro, started in its **booking-only role** (`WALLPRO_ROLE=booking`). The web console
then shows only Room booking, Users, Event log, System and API. Door panels (RoomBook Panel on any Android 8 or later
device, or `/door` in a browser) connect to it.

**Where it runs**

- **On a Wall Pro controller or central console (Windows):** nothing extra to install. Use the Room booking page.
- **On-premise Linux server:** `docker compose up -d roombook` (port 8080), or run `dotnet WallPro.Server.dll` with
  `WALLPRO_ROLE=booking` and `WALLPRO_DATA=/var/lib/roombook`.
- **Hipersign cloud:** one container per customer behind HTTPS: `ROOMBOOK_HOST=<name> docker compose up -d`.
  Each customer's data stays in its own volume.

**Licence**

The licence key carries the number of door panels (`tools/make-licence.py --doors N`, with the server's Machine ID
from System → Licence). The 30-day trial allows any number of panels.

**Calendars**

Room booking → Calendar accounts holds one Microsoft 365 app (Calendars.ReadWrite, application permission) or one
Google service account for all rooms. Each room then names its own room mailbox or room calendar. A room can also
use a published ICS link (read-only) or Wall Pro's own calendar.

**Backups**

Everything is in the data folder (`wallpro.db`). Back up the volume.

**Test**

`python tools/roombook-test.py --base http://<server>:8080 --mock http://<calendar-mock>:8098` runs the end-to-end
check against `tools/calendar-mock.py`.
