Licence server files on the cloud host (never in Git):
  licence/.env                          LICENCE_ADMIN_PASSWORD=<long password>      chmod 600
  licence/keys/hipersign-online-private.pem   the ONLINE signing key only            chmod 600
  licence/data/licences.db              copied from the old licence server (or empty for a new start)
  sudo chown -R 1654 licence/data licence/keys      (the container runs as user 1654)
