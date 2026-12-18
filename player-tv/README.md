# Sign Pro player for Samsung and LG professional displays (R2, 18 Dec 2026)

A thin app around the controller's player page (`/signage`), like the Android and Windows players. The page does the
playing; the app adds what only the display can do: model and firmware for the console, a real screenshot, panel
off outside screen hours, volume, and reboot (restart and app update).

**Status: built and tested in Chrome with stand-ins for the displays' APIs (`tools/tv-shell-test.py`). Not yet tested
on a real display, and not yet signed.** Signing needs Hipersign's partner certificates (Samsung Tizen partner
certificate; LG webOS signage registration). Keep those certificates outside the repository.

## Today, without the app

Both brands can already play Sign Pro with no app: set the display's own browser launcher to the player page.

- **Samsung (SSSP / Tizen, QB, QM, QH…):** Home → URL Launcher → Settings → Install web app → `https://<address>/signage?platform=Samsung`
- **LG (webOS Signage):** Settings → Ez Settings → Server / SI Server → URL → `https://<address>/signage?platform=LG`

That gives playback, offline cache, sync and proof of play, but no screenshot, panel off or remote reboot.

## Build

```
player-tv/build.sh 0.9.231 out
# Samsung: Tizen Studio CLI
tizen package -t wgt -s <Hipersign certificate profile> -- out/tizen      # → SignPlayer.wgt
# LG: copy cordova/ and cordova-cd/ from LG's SCAP kit into out/webos, then
ares-package out/webos                                                    # → com.hipersign.signplayer_0.9.231_all.ipk
```

Put the signed files in the controller's apps folder (`connect\tizen\SignPlayer.wgt`, `connect\HipersignSignPlayer-lg.ipk`;
on Sign Pro Cloud: `/srv/signpro-apps/connect/`). Then:

- **Samsung:** URL Launcher → `https://<address>/app/tizen` (the display reads `sssp_config.xml`, installs the app and
  checks for a newer version at every start; "Update players" in the console restarts it).
- **LG:** install `https://<address>/app/sign-player-lg.ipk` from the display's server / USB app install.

First start: type the controller's address with the remote and press OK. Later, press **5** five times to change it.
