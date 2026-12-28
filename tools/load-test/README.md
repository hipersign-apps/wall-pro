# Wall Pro camera load test

Measures how many cameras a V-Server really shows smoothly, with the Wall Pro version being sold. Step 1 of
"Wall Pro: more cameras and controller redundancy" (28 Dec 2026): measure before any client is given a number.

## What it does

1. On this PC (a second PC on the V-Server's network, **not** the V-Server) it starts test cameras: MediaMTX serves
   `rtsp://<this PC>:8554/lo1`, `/lo2` … (640×360), `/fhd1` … (1920×1080) and `/uhd1` … (3840×2160), all 25 pictures a
   second, H.264, a moving pattern with a clock. Every address is a separate camera for the V-Server.
2. It signs in to the V-Server (an administrator account), adds the test cameras ("LT lo 001" …), puts them on the
   wall in a grid, and waits for them to start.
3. Every 2 seconds it reads `/api/engine/perf`: per camera the pictures it sends, the pictures the wall draws and
   the ones it misses; for the engine its processor use, memory, slowest loop and data loaded onto the graphics cards.
4. It shows the earlier layout again and deletes the test layout and cameras.

## Running it

Windows: `LoadTest.cmd 192.168.1.50` (the first run downloads MediaMTX and ffmpeg from GitHub into this folder).
Anywhere with Python 3:

```
python camera-load-test.py --server https://192.168.1.50:8443 --case lo:200
python camera-load-test.py --server ... --case fhd:32 --case uhd:8 --case mix:184lo+16fhd
python camera-load-test.py --server ... --ramp fhd:16,24,32,48,64     stops after the first count that does not keep up
python camera-load-test.py --server ... --case fhd:32 --compare-shrink   with "Camera pictures: only as large as their windows" on and off
python camera-load-test.py --server ... --case fhd:64 --two-streams     Full HD cameras with a small second stream (sub-stream), as most IP cameras have
python camera-load-test.py --server ... --case lo:200 --minutes 4320    the 72-hour test
python camera-load-test.py --server ... --cameras-from "rtsp://user:pass@192.168.1.20/ch{n}" --case fhd:32   real cameras or a recorder
```

The firewall of this PC must let the V-Server reach TCP port 8554.

## Results

A folder `results-<date>` with `report.md` (one line per test), `summary.json`, and `samples-*.csv` (every 2 s).
"Keeps up" means: cameras drawn at 90 % or more of the 25 pictures a second they send, all of them playing 98 % of the
time, and no engine loop longer than one second.

The goals in the note (each for 72 hours on the V-Server model being sold): 200 then 300 low-resolution cameras,
32 then 64 Full HD, 8 then 16 4K, and 184 low-resolution with 16 Full HD.
