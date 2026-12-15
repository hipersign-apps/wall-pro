# Hipersign Sign Pro Cloud host (Phase A, 15 Dec 2026)

One Linux server runs many Sign Pro Cloud customers. Each customer gets:
- their own container (Sign Pro only, `WALLPRO_ROLE=signage-cloud`);
- their own data volume;
- their own address: `https://<name>.signpro.<DOMAIN>`.

Caddy in front gets a Let's Encrypt certificate for each one.

> **Use new servers bought for Sign Pro Cloud only.** Never install this on the server that hosts the ERP
> customers (decided by Adipoly, 15 Dec 2026). The plan starts with one server in India and one in the Gulf.

## What the customer sees

- Sign Pro and the shared pages (Users & access, Licence & features, Event log, System, API).
- Wall Pro, Meet Pro and Book Pro are off.
- The server's own updates, engine, maintenance, branding, SNMP, power and certificate settings belong to Hipersign. The console hides them and the server refuses them ("Hipersign runs this part of Sign Pro Cloud for you").
- The account's time zone is the container's `TZ`. Each screen can still have its own time zone (Screens → Settings, or List → select → Time zone…).

## Server

- Ubuntu 24.04 LTS, 4 vCPU / 8 GB RAM / 160 GB SSD to start. That is roughly 40–60 customers at about 75 MB idle each, plus their media. Grow by adding servers.
- Install Docker Engine with the compose plugin, and a firewall that allows only 22 (from Hipersign's IPs), 80 and 443.
- DNS: a wildcard A record `*.signpro.<DOMAIN>` pointing to the server's public IP (one region per server). For a second region, use a second name, e.g. `*.signpro-ae.<DOMAIN>`, and set `DOMAIN`/`REGION` to match.

## Setting up the host

```
git clone … && cd deploy/signpro-cloud
cp host.env.example host.env            # domain, ACME email, region, image, limits, backup folder
# player apps for the screens to download (from the Wall Pro CI build):
#   apps/android/HipersignSignPlayer.apk   apps/connect/HipersignSignPlayer-Setup.exe
docker build -f deploy/signpro-cloud/Dockerfile -t hipersign/signpro-cloud:<version> ../..
docker compose --env-file host.env up -d
```

## Customers

| Task | Command |
|---|---|
| New customer | `./new-customer.sh acme "Acme Foods" Asia/Dubai` → `https://acme.signpro.<DOMAIN>` |
| List | `./customers.sh` |
| Suspend / resume (unpaid, on request) | `./suspend-customer.sh acme` / `./suspend-customer.sh acme resume` |
| Remove (data volume kept for 30 days) | `./remove-customer.sh acme` |
| Update everyone to a new version | `./update-all.sh hipersign/signpro-cloud:<new> 5` (first 5 as a wave), then again without the number |
| Backups (cron `30 21 * * *`, 03:00 IST) | `./backup.sh`, then `rclone sync` to storage in another region |

After `new-customer.sh`:
1. On the licence server, make a Sign Pro order for the customer with **any PC**. Set the tier and number of screens, and for a yearly or monthly plan an end date.
2. The customer opens their address, signs in with admin / admin (a new password is required), and enters the activation code under **Licence & features**.
3. Screens:
   - **Android:** install the player app from `https://<name>.signpro.<DOMAIN>/app/sign-player.apk` and type `https://<name>.signpro.<DOMAIN>` in its setup.
   - **Windows:** download the setup from Screens → Add screen. Its file name already carries the address.

   Each screen then shows a pairing code, which is typed under Screens → Add screen.

## Checked on 15 Dec 2026 (test machine, not a real server)

- The image builds and runs: role "signage", cloud on, the time zone from `TZ`, blocked parts refused, about 73 MB of memory.
- `run-customer.sh`, `customers.sh`, `update-all.sh` (moved one customer to a new image) and `backup.sh` all ran.
- **Not yet checked:** Caddy and Let's Encrypt on a real DNS name; the player apps over https on a real box.

## Not in Phase A yet

- **Media in object storage with a CDN.** Today media stays in the customer's volume, which is fine for pilot customers. This waits for the hosting provider to be chosen.
- **Zero-touch pairing** (Phase B), the **portal** (Phase C) and **billing** (Phase D): see `claude/sign-pro-cloud-plan.md` in the project.
- **Licence page and Machine ID.** The Licence page still shows wall features and the container's Machine ID. Cloud keys should be "any PC" so a container move needs no new key.
