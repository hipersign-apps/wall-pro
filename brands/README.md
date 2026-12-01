# White-label partners

One folder per partner, named by its brand id (the same id as in its licences):

    brands/acme/partner.json   {"product": "Acme VisionWall", "short": "VisionWall", "company": "Acme AV",
                                "url": "https://acme.example", "out": "AcmeVisionWall-Setup"}
    brands/acme/acme.hwb       the signed branding package (tools/make-brand.py; safe to keep here, it is signed)

Build the partner's installer: GitHub → Actions → Build → Run workflow, partner = acme. The artifact
HipersignWallPro-Setup then holds both installers. Licences for the partner's customers carry the same brand id
(licence server order "Brand", or make-licence.py --brand acme).
