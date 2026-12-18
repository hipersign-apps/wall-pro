# Hipersign Sign Pro: support guide (customer-safe, 18 Dec 2026)

## Adding a screen
Sign Pro → Screens → Add screen. Choose what the screen is; each choice shows its own steps:
1. HS-Media Box or another Android box: install the Sign Pro player app from the link shown, open it and type the controller's address. It starts by itself when the box powers on.
2. Windows PC: install the Sign Pro player for Windows from the link shown. The file name carries the controller's address, so nothing has to be typed. It opens full screen and starts with Windows.
3. Linux PC or Raspberry Pi (Debian, Ubuntu, Raspberry Pi OS 64-bit): run the one command shown in a terminal, then restart. The Hipersign Sign Player OS image for Raspberry Pi: write it to the card, then type the controller's address in hipersign.txt on the card's boot drive.
4. Samsung (Tizen) or LG (webOS) professional display: use the display's URL Launcher or server setting with the address shown.
5. Fire TV or Google TV stick: install the Android player with the Downloader app and the address shown.
6. Any browser: open the controller's /signage page and press OK once for full screen.
The screen then shows a 6-digit pairing code: type it in Add screen and give the screen a name.

## The controller's address
Sign Pro Cloud: yourcompany.signpro.hipersign.com (https). Your own controller on the network: its IP address, for example 192.168.1.20 (port 8080 is added by itself). A player's address can be changed in its setup menu (Android: press the screen 5 times, or OK five times on a remote; Windows: right-click 5 times or Ctrl+Shift+S).

## Content: media, playlists, layouts, widgets
Upload pictures, videos and PDFs in Media. A playlist plays items one after another, each for a number of seconds (videos play to the end). A layout splits the screen into zones, each with its own playlist. Widgets show live information: clock, weather, forecast, air quality, sunrise and sunset, map, news (RSS), Google Sheets, menu boards, prices, currency and gold rates, prayer times, countdown, queue numbers (Now serving), queue board, opening hours, month calendar, analog clock, quote of the day, guest Wi-Fi QR code, review-us QR code, goal progress, KPI tiles, leaderboard, camera picture, YouTube, web pages and dashboards (Power BI, Looker Studio, Grafana, Tableau), social posts, birthdays and welcome boards, safety boards, notices, today's schedule, big announcements and live numbers from sensors.
Templates: Design → New slide → choose a template (40+ in English, Arabic, Hindi, Malayalam and Tamil).

## What plays and when
Each screen plays, in order of priority: Play now (until stopped or a set time), the schedule, the screen's own default, then the default for all screens. "What's playing" on a screen card explains why. Schedules run in each screen's own time zone. Screen hours turn the screen off outside opening hours.

## Playing in step (sync) and video walls
Select screens → Play in step. The screens set their clocks against the controller and show the same item at the same moment. For a video wall made of several screens, set the wall in the screen settings (rows, columns, bezel). "Sync now" sets the clocks again. The screen card shows how far in step each screen is.

## Updating the players
Screens → select screens → Update app. Android boxes ask "Install?" once on screen (press Install with the remote or a touch). Windows players download and install by themselves; the screen card shows "downloading the new app 40 %", then the player restarts on the new version within a few minutes. Linux players install a new version by themselves within 15 minutes. If a Windows download shows "Insecure download blocked" in Chrome, open the address with https:// in front, or choose Keep.

## The player closes or the screen goes black
The players come back by themselves: Android within about a minute (keep-alive and watchdog), Windows within a minute (the watchdog task created by the installer), Linux within seconds. The player's setup menu goes back to the show after 5 minutes without a touch. If an Android box keeps closing, update its app (older apps did not have the keep-alive) and update "Android System WebView" on the box. The page also starts fresh every 4 hours between two items to keep memory low.

## Storage and offline playback
Players keep their media stored and play without the network. Clean up storage (on a screen card or for selected screens) removes files the screen no longer plays; what it plays now and has scheduled stays stored. A screen shows "media 5/5 stored" when everything is ready.

## Screenshots, logs and remote help
Screenshot on a screen card shows what the screen shows now. Log shows the player's recent events (starts, updates, crashes). For help from Hipersign, send the Diagnose file (System → Diagnose) with your ticket.

## Users, roles and approvals
System → Users: admins, editors (content) and viewers. Approvals: content from some users can wait for an admin's approval before it plays. Every change is in the activity log.

## Licences and renewals
A licence counts player screens. Sign Pro Cloud is billed yearly or monthly per player licence; Hipersign sends an invoice with a payment link (UPI, cards and net banking in India; cards elsewhere) before the plan ends. After the end date there are a few grace days before the service is limited.

## Emergency alerts
Alerts take over chosen screens at once (fire, evacuation, weather). Alert feeds (CAP, for example India's SACHET feed) can start alerts by themselves for your area.

## Meeting rooms (Meet Pro) and room booking (Book Pro)
The room screen shows a QR code, the address and a 4-digit code to share a laptop or phone screen wirelessly; Windows can also use Win+K (Miracast) and Apple devices AirPlay. Room panels at the door show the room's bookings from Microsoft 365 or Google calendars.
