#!/bin/bash -e
# The Sign Pro player (built by player-linux/build-deb.sh and put in files/ by the image workflow).
install -m 644 files/hipersign-sign-player.deb "${ROOTFS_DIR}/tmp/hipersign-sign-player.deb"
on_chroot <<'CHROOT'
apt-get install -y /tmp/hipersign-sign-player.deb && rm -f /tmp/hipersign-sign-player.deb
# Sign in on the first screen by itself and start a bare desktop (Openbox) that runs only the player.
raspi-config nonint do_boot_behaviour B2
raspi-config nonint do_blanking 1 || true
U=signage; H=/home/$U
mkdir -p $H/.config/openbox
cat > $H/.config/openbox/autostart <<'A'
xset s off; xset -dpms; xset s noblank
/opt/hipersign-sign-player/hs-player &
A
cat >> $H/.bash_profile <<'B'
# Hipersign Sign Player OS: the first screen starts the player.
if [ -z "$DISPLAY" ] && [ "$(tty)" = /dev/tty1 ]; then exec startx /usr/bin/openbox-session -- -nocursor >/dev/null 2>&1; fi
B
chown -R $U:$U $H/.config $H/.bash_profile
systemctl enable hipersign-sign-player-boot.service hipersign-sign-player-update.timer
CHROOT
# The file to edit on any PC after writing the card.
cat > "${ROOTFS_DIR}/boot/firmware/hipersign.txt" <<'T'
# Hipersign Sign Player OS: type this screen's controller on the line below, then put the card in the Raspberry Pi.
# Sign Pro Cloud: yourcompany.signpro.hipersign.com      Your own controller: its address, e.g. 192.168.1.20
T
