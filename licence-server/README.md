# Hipersign licence server

Online activation for Wall Pro (1.4 and later). Hipersign staff create orders in the admin page; each order has an
activation code that customers type into their controller (System → Licence → Activate online).

## What it does
- **Orders:** customer, edition (Controller / Room), tier (Standard / Pro), number of displays, end date, how many PCs may
  use the code, optional white-label brand, a private note.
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
