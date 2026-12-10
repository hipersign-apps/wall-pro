# Hipersign licence server

Online activation for the Hipersign products: Video Wall, Meeting Rooms, Room Booking and (later) Digital Signage. Hipersign
staff create orders in the admin page; each order has an activation code that customers type into their controller
(System → Licence → Activate online). Customers can also start a 90-day trial of a product from the controller.

## What it does
- **Orders (licence key v2, 10 Dec 2026):** customer, how many PCs may use the code, optional white-label brand, a private
  note, and one line per product bought:

  | Product | Tiers | Quantity | Extras |
  |---|---|---|---|
  | Video Wall | Standard, Pro | displays (0 = any) | end date, AI add-on until |
  | Meeting Rooms | Standard, Pro | rooms | end date, AI add-on until |
  | Room Booking | Standard, Pro, Workplace | door panels | end date |
  | Digital Signage | Standard, Pro | players | end date |

  Orders made before v2 (edition, tier, displays) keep working and show as product lines.
- **Trials:** "Try free for 90 days" on a controller asks `/v1/trial` for a trial key of one product, once per PC and
  product (asking again during the trial gives the same key back, so a reinstall does not restart it). The Trials tab
  lists them, and makes trial keys for sites without internet (also longer ones Hipersign agrees to).
- **Activation:** a controller sends the code and its Machine ID and gets a licence key signed for that PC.
- **Daily check-in:** each controller checks in once a day. Change an order (renew, upgrade to Pro, more displays) and the
  new key reaches the PCs by itself. Withdraw an order and the PCs lose the licence (the wall shows "Unlicensed copy").
- **Move to another PC:** the customer releases the old PC (System → Licence → Move to another PC), or Hipersign releases
  it in the admin page; the place on the code becomes free.
- **No internet:** `/offline` makes a licence file from the controller's request file (or the code and Machine ID).

## Keys
Keys are signed with Hipersign's **online signing key** (`hipersign-online-private.pem`), not the master licence key.
Wall Pro trusts both. Keep the master key offline; if this server is ever compromised, make a new online key and ship a
Wall Pro update that trusts the new one.

## Running it (Docker)
On the server that will answer `licence.hipersignerp.cloud`:

    git clone https://github.com/hipersign-apps/wall-pro && cd wall-pro/licence-server
    mkdir -p keys data && cp /safe/place/hipersign-online-private.pem keys/ && chmod 600 keys/*.pem && sudo chown -R 1654 data keys
    echo "LICENCE_ADMIN_PASSWORD=choose-a-long-password" > .env && chmod 600 .env
    docker compose up -d --build

It listens on 127.0.0.1:8095. Put HTTPS in front, for example nginx:

    server {
        server_name licence.hipersignerp.cloud;
        listen 443 ssl;   # certificate from certbot
        location / { proxy_pass http://127.0.0.1:8095; proxy_set_header Host $host;
                     proxy_set_header X-Forwarded-For $remote_addr; proxy_set_header X-Forwarded-Proto https; }
    }

Admin page: https://licence.hipersignerp.cloud/admin. Offline page for customers: https://licence.hipersignerp.cloud/offline.

**Back up `data/licences.db`** (all orders and activations) and keep a copy of the online key somewhere safe.

## API (used by Wall Pro)
- `POST /v1/activate {code, machine, name, version}` → `{key}` or `{error}`
- `POST /v1/refresh {keyId, machine, name, version}` → `{status: ok | updated (+key) | revoked | released | unknown}`
- `POST /v1/release {keyId, machine}`
- `POST /v1/trial {machine, product, name, version}` → `{key, until}` (`again: true` when the trial was already running) or `{error}`
