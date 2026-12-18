' Hipersign Sign Pro player for BrightSign (Series 4 and 5, BrightSignOS 8 or later). 18 Dec 2026, Sign Pro R4.
'
' Copy the files of HipersignSignPlayer-brightsign.zip to the root of an SD card (FAT32 or exFAT), optionally with a
' hipersign.txt that holds one line "server=adipoly.signpro.hipersign.com" (or an address such as 192.168.1.20), put
' the card in the player and power it on. The player opens the Hipersign player page (hipersign/index.html), which
' shows the controller's /signage page and asks for the address if hipersign.txt has none.
'
' The page sends {hs: "reboot" | "volume" | "panel"} through BSMessagePort; everything else (pairing, playlists,
' offline cache, screenshots) is the same player page as on Android and Windows.
'
' NOT YET TESTED ON A REAL BRIGHTSIGN PLAYER: it follows BrightSign's documentation.

Sub Main()
    port = CreateObject("roMessagePort")
    mode = CreateObject("roVideoMode")
    w = mode.GetResX() : h = mode.GetResY()
    if w = 0 then w = 1920 : h = 1080

    ' The controller from hipersign.txt on the card (optional).
    server = ""
    txt = ReadAsciiFile("SD:/hipersign.txt")
    if txt <> "" then
        for each line in txt.Tokenize(chr(10) + chr(13))
            l = line.Trim()
            if lcase(left(l, 7)) = "server=" then server = mid(l, 8).Trim()
        end for
    end if

    url = "file:///sd:/hipersign/index.html"
    if server <> "" then url = url + "?server=" + Escape(server)

    cfg = {
        url: url,
        mouse_enabled: false,
        javascript_enabled: true,
        nodejs_enabled: true,
        brightsign_js_objects_enabled: true,
        hwz_default: "on",
        storage_path: "SD:/hipersign-storage",
        storage_quota: 4294967296,
        security_params: { websecurity: false },
        port: port
    }
    rect = CreateObject("roRectangle", 0, 0, w, h)
    html = CreateObject("roHtmlWidget", rect, cfg)
    html.Show()

    audio = CreateObject("roAudioOutput", "hdmi")
    while true
        ev = wait(0, port)
        if type(ev) = "roHtmlWidgetEvent" then
            d = ev.GetData()
            if d.reason = "message" and d.message <> invalid then
                m = d.message
                if m.hs = "reboot" then
                    RebootSystem()
                else if m.hs = "volume" and audio <> invalid then
                    audio.SetVolume(int(val(m.v)))
                else if m.hs = "panel" then
                    if m.on = "1" then mode.SetPowerSaveMode(false) else mode.SetPowerSaveMode(true)
                end if
            else if d.reason = "load-error" then
                ' The local page could not load: try again in 10 seconds.
                sleep(10000) : html.SetUrl(url)
            end if
        end if
    end while
End Sub

Function Escape(s as String) as String
    u = CreateObject("roUrlTransfer")
    return u.Escape(s)
End Function
