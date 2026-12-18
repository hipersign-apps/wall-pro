# Hipersign Sign Player OS (Raspberry Pi 4 / 5)

Raspberry Pi OS Lite (64-bit, Bookworm) with the Sign Pro player: it signs in by itself, starts a bare desktop that
runs only the player full screen, keeps the screen on, comes back if the player closes, and updates the player from
its controller.

**Status (18 Dec 2026): the build files are ready; the image has not been built or tried on a Pi yet.**

## Make the image

GitHub → Actions → "Hipersign Sign Player OS image" → Run workflow (about an hour). Download
`HipersignSignPlayerOS.img.xz` from the run.

## Set up a Pi

1. Write the image with Raspberry Pi Imager (Choose OS → Use custom). In Imager's settings add the Wi-Fi name and
   password if the Pi is not on a cable.
2. Before taking the card out, open its boot drive on the PC, edit **hipersign.txt** and type the controller on the
   empty line: `yourcompany.signpro.hipersign.com` (Sign Pro Cloud) or the controller's IP address.
3. Put the card in the Pi and switch it on: it shows the pairing code. Add it in the console under Sign Pro → Screens.

To move a Pi to another controller later, edit hipersign.txt again (or run `sudo hs-player-setup <address>`).
