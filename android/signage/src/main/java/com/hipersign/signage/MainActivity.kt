package com.hipersign.signage

import android.annotation.SuppressLint
import android.app.Activity
import android.app.AlarmManager
import android.app.PendingIntent
import android.content.pm.PackageInstaller
import android.content.pm.PackageManager
import android.graphics.ImageFormat
import android.hardware.camera2.CameraCaptureSession
import android.hardware.camera2.CameraCharacteristics
import android.hardware.camera2.CameraDevice
import android.hardware.camera2.CameraManager
import android.hardware.camera2.CaptureRequest
import android.media.ImageReader
import android.os.HandlerThread
import android.content.IntentFilter
import android.os.storage.StorageManager
import android.provider.DocumentsContract
import android.webkit.WebResourceResponse
import java.io.FileInputStream
import android.media.AudioManager
import android.os.StatFs
import android.os.SystemClock
import java.io.File
import java.net.HttpURLConnection
import java.net.URL
import android.app.admin.DeviceAdminReceiver
import android.app.admin.DevicePolicyManager
import android.content.BroadcastReceiver
import android.content.ComponentName
import android.content.Context
import android.content.Intent
import android.graphics.Color
import android.net.Uri
import android.net.http.SslError
import android.os.Build
import android.os.Bundle
import android.os.Handler
import android.os.Looper
import android.util.Base64
import android.view.KeyEvent
import android.view.MotionEvent
import android.view.View
import android.view.WindowInsets
import android.view.WindowInsetsController
import android.view.WindowManager
import android.webkit.JavascriptInterface
import android.webkit.SslErrorHandler
import android.webkit.WebResourceError
import android.webkit.WebResourceRequest
import android.webkit.WebSettings
import android.webkit.WebView
import android.webkit.WebViewClient
import org.json.JSONObject
import java.net.URLEncoder
import java.security.MessageDigest

/**
 * 12 Dec 2026: Hipersign Sign Pro player for Android (HS-Media Box, Android TV boxes and sticks, commercial displays).
 * It plays the server's /signage page full screen. The page keeps the schedule and media in its own storage, so it
 * keeps playing when the network goes; the app adds what a browser cannot: start on boot, kiosk, the page itself from
 * the cache after a power cut when the server cannot be reached, and a self-signed server certificate pinned on first use.
 * Settings (the server address): the MENU key on a remote, or five quick taps in the top-left corner.
 */
const val USB_HOST = "usb.hipersign.local"
const val USB_ORIGIN = "https://$USB_HOST"

class MainActivity : Activity() {
    private lateinit var web: WebView
    // 30 Dec 2026: the page sits in a frame; the app's own video player (NativeVideo.kt) puts its picture behind it.
    private lateinit var root: android.widget.FrameLayout
    private val nv by lazy { NativeVideo(this, root) { o -> try { web.evaluateJavascript("window.hsNv && hsNv($o)", null) } catch (_: Exception) { } } }
    private var nvUsed = false
    private val prefs by lazy { getSharedPreferences("signage", Context.MODE_PRIVATE) }
    private val main = Handler(Looper.getMainLooper())
    private var server: String? = null
    private var pendingMedia: Pair<android.webkit.PermissionRequest, Array<String>>? = null
    private var loadedOk = false
    private var taps = 0
    private var lastTap = 0L

    @SuppressLint("SetJavaScriptEnabled")
    override fun onCreate(savedInstanceState: Bundle?) {
        super.onCreate(savedInstanceState)
        // 18 Dec 2026: why it stopped last time, crashes written down, and the watchdog (KeepAlive.kt).
        Life.catchCrashes(applicationContext)
        Life.recordStart(this)
        KeepAliveService.start(this)
        Alarm.schedule(this)
        window.addFlags(WindowManager.LayoutParams.FLAG_KEEP_SCREEN_ON or WindowManager.LayoutParams.FLAG_SHOW_WHEN_LOCKED or WindowManager.LayoutParams.FLAG_TURN_SCREEN_ON)
        // An installer (or a test) can hand over the server: adb shell am start -n com.hipersign.signage/.MainActivity --es server 192.168.1.20:8080
        intent?.getStringExtra("server")?.takeIf { it.isNotBlank() }?.let { prefs.edit().putString("server", normal(it)).apply() }
        server = prefs.getString("server", null)
        Life.act = java.lang.ref.WeakReference(this)
        web = makeWeb()
        root = android.widget.FrameLayout(this); root.setBackgroundColor(Color.BLACK)
        root.addView(web, android.widget.FrameLayout.LayoutParams(-1, -1)); setContentView(root)
        if (prefs.getString("mode", "") == "usb" && File(usbDir, "bundle.json").exists()) web.loadUrl("$USB_ORIGIN/signage.html?usb=1&platform=" + URLEncoder.encode("Hipersign player (Android, USB)", "UTF-8"))
        else if (server == null) setup() else web.loadUrl(playerUrl())
        kiosk()
        // A USB stick with content: now (if one is in) and whenever one is plugged in.
        try { registerReceiver(usbReceiver, IntentFilter(Intent.ACTION_MEDIA_MOUNTED).apply { addDataScheme("file") }) } catch (_: Exception) { }
        if (Build.VERSION.SDK_INT in 23..32 && checkSelfPermission(android.Manifest.permission.READ_EXTERNAL_STORAGE) != PackageManager.PERMISSION_GRANTED)
            requestPermissions(arrayOf(android.Manifest.permission.READ_EXTERNAL_STORAGE), 8)
        else Thread { scanUsb() }.start()
    }

    /** 19 Dec 2026: the page engine is made here, so a frozen one can be thrown away and a new one made (recreateWeb). */
    @SuppressLint("SetJavaScriptEnabled")
    private fun makeWeb(): WebView {
        val web = WebView(this)
        web.setBackgroundColor(Color.BLACK)
        with(web.settings) {
            javaScriptEnabled = true
            domStorageEnabled = true
            databaseEnabled = true
            mediaPlaybackRequiresUserGesture = false
            mixedContentMode = WebSettings.MIXED_CONTENT_ALWAYS_ALLOW
            cacheMode = WebSettings.LOAD_DEFAULT
            useWideViewPort = true
            // 15 Dec 2026: no zooming out to fit wide content. With overview mode, a screen that once showed its part
            // of a picture across several screens (a stage wider than the screen) stayed zoomed out after leaving it.
            loadWithOverviewMode = false
            setSupportZoom(false)
            builtInZoomControls = false
            textZoom = 100
        }
        web.setInitialScale(0)
        // 18 Dec 2026 (Sign Pro R3, live input): a USB HDMI capture stick is a camera; the player page may use it (and its
        // sound) for its own controller only.
        web.webChromeClient = object : android.webkit.WebChromeClient() {
            override fun onPermissionRequest(req: android.webkit.PermissionRequest) {
                main.post {
                    val host = try { android.net.Uri.parse(server ?: "").host } catch (e: Exception) { null }
                    if (host == null || !host.equals(req.origin.host, true)) { req.deny(); return@post }
                    val want = req.resources.filter { it == android.webkit.PermissionRequest.RESOURCE_VIDEO_CAPTURE || it == android.webkit.PermissionRequest.RESOURCE_AUDIO_CAPTURE }.toTypedArray()
                    if (want.isEmpty()) { req.deny(); return@post }
                    val need = mutableListOf<String>()
                    if (want.contains(android.webkit.PermissionRequest.RESOURCE_VIDEO_CAPTURE) && checkSelfPermission(android.Manifest.permission.CAMERA) != PackageManager.PERMISSION_GRANTED) need.add(android.Manifest.permission.CAMERA)
                    if (want.contains(android.webkit.PermissionRequest.RESOURCE_AUDIO_CAPTURE) && checkSelfPermission(android.Manifest.permission.RECORD_AUDIO) != PackageManager.PERMISSION_GRANTED) need.add(android.Manifest.permission.RECORD_AUDIO)
                    if (need.isEmpty()) req.grant(want) else { pendingMedia = req to want; requestPermissions(need.toTypedArray(), 9) }
                }
            }
        }
        web.webViewClient = object : WebViewClient() {
            override fun onPageStarted(view: WebView, url: String, icon: android.graphics.Bitmap?) { if (nvUsed) nv.stop() }
            override fun onPageFinished(view: WebView, url: String) { if (url.contains("/signage")) loadedOk = true; Life.setupOpen = url.contains("android_asset/setup") }
            // 18 Dec 2026: the page engine (Android System WebView) crashed or was closed for memory. Without this the
            // whole app ends; now it is written down and the player starts again.
            override fun onRenderProcessGone(view: WebView, detail: android.webkit.RenderProcessGoneDetail): Boolean {
                Life.log(this@MainActivity, "Page engine (WebView) ${if (Build.VERSION.SDK_INT >= 26 && detail.didCrash()) "crashed" else "was closed by Android for memory"} ${Life.at(System.currentTimeMillis())}: the player was started again")
                try { (view.parent as? android.view.ViewGroup)?.removeView(view); view.destroy() } catch (_: Exception) { }
                comeBack(this@MainActivity, false); finish()
                return true
            }
            override fun onReceivedError(view: WebView, request: WebResourceRequest, error: WebResourceError) {
                if (!request.isForMainFrame) return
                // The server cannot be reached: play the page from the cache (its media are in its own storage), and
                // try the network again in 30 s.
                if (view.settings.cacheMode != WebSettings.LOAD_CACHE_ELSE_NETWORK) {
                    view.settings.cacheMode = WebSettings.LOAD_CACHE_ELSE_NETWORK
                    view.loadUrl(playerUrl())
                } else main.postDelayed({ view.settings.cacheMode = WebSettings.LOAD_DEFAULT; if (!loadedOk) view.loadUrl(playerUrl()) }, 30_000)
            }
            override fun onReceivedSslError(view: WebView, handler: SslErrorHandler, error: SslError) {
                // The server's own certificate: pinned the first time, refused if it changes afterwards.
                try {
                    val host = Uri.parse(error.url).host ?: ""
                    val der = android.net.http.SslCertificate.saveState(error.certificate).getByteArray("x509-certificate")
                    val fp = if (der != null) Base64.encodeToString(MessageDigest.getInstance("SHA-256").digest(der), Base64.NO_WRAP) else ""
                    val pin = prefs.getString("pin:$host", null)
                    if (host == Uri.parse(server ?: "").host && (pin == null || pin == fp)) { if (pin == null) prefs.edit().putString("pin:$host", fp).apply(); handler.proceed() } else handler.cancel()
                } catch (_: Exception) { handler.cancel() }
            }
            // The player page and its media only; web pages in playlists open inside the page (iframes).
            override fun shouldOverrideUrlLoading(view: WebView, request: WebResourceRequest): Boolean {
                val u = request.url.toString()
                return !(u.startsWith("file:///android_asset/") || u.startsWith(USB_ORIGIN) || (server != null && u.startsWith(server!!)))
            }
            // 13 Dec 2026: content copied from a USB stick, served to the page as its own little web site.
            override fun shouldInterceptRequest(view: WebView, request: WebResourceRequest): WebResourceResponse? {
                if (request.url.host == VIDEO_HOST) return NativeVideo.Files.serve(this@MainActivity, request)
                if (request.url.host != USB_HOST) return null
                return usbFile(request.url.path ?: "/")
            }
        }
        // 19 Dec 2026: Android 10+ says when the page engine stops answering; it is ended, and onRenderProcessGone
        // starts the player again.
        if (Build.VERSION.SDK_INT >= 29) try {
            web.setWebViewRenderProcessClient(object : android.webkit.WebViewRenderProcessClient() {
                override fun onRenderProcessUnresponsive(view: WebView, renderer: android.webkit.WebViewRenderProcess?) {
                    Life.log(this@MainActivity, "Page engine stopped answering ${Life.at(System.currentTimeMillis())}: ended, the player starts again")
                    try { renderer?.terminate() } catch (_: Exception) { }
                }
                override fun onRenderProcessResponsive(view: WebView, renderer: android.webkit.WebViewRenderProcess?) { }
            })
        } catch (_: Exception) { }
        web.addJavascriptInterface(Bridge(), "HipersignPlayer")
        return web
    }

    /** 19 Dec 2026 (Adipoly: two Android screens offline for hours with the network fine; "exit and connect again"
     *  fixed them). The same, done by the player: the old page engine goes and a new one starts the page. Called by
     *  the page itself (its connection or storage is stuck, or a fresh start for memory) and by the watchdog when the
     *  page stopped answering. */
    fun recreateWeb(why: String) {
        if (isFinishing) return
        Life.log(this, "${Life.at(System.currentTimeMillis())} $why")
        Life.aliveAt = System.currentTimeMillis()
        val old = web
        try { old.stopLoading(); (old.parent as? android.view.ViewGroup)?.removeView(old); old.removeJavascriptInterface("HipersignPlayer"); old.destroy() } catch (_: Exception) { }
        loadedOk = false
        if (nvUsed) nv.stop()
        web = makeWeb(); root.addView(web, android.widget.FrameLayout.LayoutParams(-1, -1)); immersive()
        if (prefs.getString("mode", "") == "usb" && File(usbDir, "bundle.json").exists()) web.loadUrl("$USB_ORIGIN/signage.html?usb=1&platform=" + URLEncoder.encode("Hipersign player (Android, USB)", "UTF-8"))
        else if (server != null) web.loadUrl(playerUrl()) else setup()
    }

    private val cam by lazy { Cam() }

    // ---------- 13 Dec 2026, Sign Pro 3: content from a USB stick (sites without a network) ----------
    // The console makes a zip with one folder, hipersign-signage (the player page, bundle.json, media). Found on a
    // stick, it is copied into the app's own storage (the stick can then go) and played; a stick with a newer bundle
    // replaces it. Where Android does not let the app read the stick by itself, the setup page offers "Choose the USB
    // folder" (the system's folder picker).
    private val usbDir by lazy { File(filesDir, "usb/hipersign-signage") }
    private val usbReceiver = object : BroadcastReceiver() {
        override fun onReceive(context: Context, intent: Intent) { val path = intent.data?.path ?: return; Thread { tryUsbFolder(File(path, "hipersign-signage")) }.start() }
    }
    private fun scanUsb() {
        val roots = mutableListOf<File>()
        try { if (Build.VERSION.SDK_INT >= 30) (getSystemService(Context.STORAGE_SERVICE) as StorageManager).storageVolumes.filter { it.isRemovable }.mapNotNull { it.directory }.forEach { roots.add(it) } } catch (_: Exception) { }
        try { File("/storage").listFiles()?.filter { it.isDirectory && it.name != "emulated" && it.name != "self" }?.forEach { roots.add(it) } } catch (_: Exception) { }
        try { File("/mnt/media_rw").listFiles()?.forEach { roots.add(it) } } catch (_: Exception) { }
        for (r in roots.distinctBy { it.absolutePath }) if (tryUsbFolder(File(r, "hipersign-signage"))) return
    }
    private fun versionOf(bundle: String): String = try { JSONObject(bundle).optString("v") } catch (_: Exception) { "" }
    @Synchronized private fun tryUsbFolder(dir: File): Boolean {
        val b = File(dir, "bundle.json"); if (!b.canRead()) return false
        val v = versionOf(b.readText()); if (v.isEmpty()) return false
        val have = File(usbDir, "bundle.json").let { if (it.exists()) versionOf(it.readText()) else "" }
        if (v != have) {
            notify(Tr.t("Copying content from the USB stick…"))
            val tmp = File(filesDir, "usb/incoming"); tmp.deleteRecursively()
            if (!dir.copyRecursively(tmp, overwrite = true)) { notify(Tr.t("The USB stick could not be read")); return false }
            // 16 Dec 2026 (R1): the copy is checked, not the stick, so it cannot change between the check and the copy.
            val why = usbCheck(tmp)
            if (why != null) { tmp.deleteRecursively(); notify(why); return false }
            usbDir.deleteRecursively(); tmp.renameTo(usbDir)
        }
        usePlayUsb(); return true
    }
    // 16 Dec 2026 (R1): a stick is taken only if it is signed by this box's controller. The controller's key comes with
    // its bundle (online) or, on a box that never was online, from the first signed stick. Unsigned sticks (made by
    // controllers before this) are taken only by a box that knows no key yet. Returns null when good, else the reason.
    private fun usbCheck(dir: File): String? {
        val pinned = prefs.getString("usbKey", "") ?: ""
        val mf = File(dir, "manifest.json"); val sf = File(dir, "manifest.sig")
        if (!mf.isFile || !sf.isFile) return if (pinned.isEmpty()) null else Tr.t("This USB stick is not signed by your Sign Pro: not played. Make a new stick from your console.")
        return try {
            val bytes = mf.readBytes(); val m = JSONObject(String(bytes, Charsets.UTF_8)); val key = m.getString("key")
            if (pinned.isNotEmpty() && key != pinned) return Tr.t("This USB stick was made by another Sign Pro: not played.")
            val pub = java.security.KeyFactory.getInstance("EC").generatePublic(java.security.spec.X509EncodedKeySpec(Base64.decode(key, Base64.DEFAULT)))
            val sig = java.security.Signature.getInstance("SHA256withECDSA"); sig.initVerify(pub); sig.update(bytes)
            if (!sig.verify(Base64.decode(sf.readText().trim(), Base64.DEFAULT))) return Tr.t("This USB stick's signature is wrong: not played.")
            val files = m.getJSONObject("files"); val base = dir.canonicalPath.length + 1
            val have = dir.walkTopDown().filter { it.isFile }.map { it.canonicalPath.substring(base).replace('\\', '/') }.filter { it != "manifest.json" && it != "manifest.sig" }.toList()
            if (have.size != files.length() || have.any { !files.has(it) }) return Tr.t("Files on this USB stick were added or removed after it was made: not played.")
            val md = java.security.MessageDigest.getInstance("SHA-256")
            for (f in have) {
                md.reset(); FileInputStream(File(dir, f)).use { i -> val buf = ByteArray(1 shl 16); while (true) { val n = i.read(buf); if (n <= 0) break; md.update(buf, 0, n) } }
                if (md.digest().joinToString("") { "%02x".format(it) } != files.getString(f)) return "A file on this USB stick was changed after it was made: not played."
            }
            if (pinned.isEmpty()) prefs.edit().putString("usbKey", key).apply()
            null
        } catch (e: Exception) { Tr.t("This USB stick could not be checked: {0}", e.message ?: "") }
    }
    private fun usePlayUsb() {
        prefs.edit().putString("mode", "usb").apply()
        main.post { loadedOk = true; web.loadUrl("$USB_ORIGIN/signage.html?usb=1&platform=" + URLEncoder.encode("Hipersign player (Android, USB)", "UTF-8")) }
    }
    private fun notify(t: String) { main.post { web.evaluateJavascript("typeof status === 'function' && status(${JSONObject.quote(t)}, 8000)", null) } }
    private fun usbFile(path: String): WebResourceResponse {
        val rel = path.trimStart('/').ifEmpty { "signage.html" }
        val f = File(usbDir, rel).canonicalFile
        if (!f.path.startsWith(usbDir.canonicalPath) || !f.isFile) return WebResourceResponse("text/plain", "utf-8", 404, "Not found", mapOf("Access-Control-Allow-Origin" to "*"), "".byteInputStream())
        val mime = when (f.extension.lowercase()) { "html" -> "text/html"; "js", "mjs" -> "text/javascript"; "css" -> "text/css"; "json" -> "application/json"; "png" -> "image/png"; "jpg", "jpeg" -> "image/jpeg"; "gif" -> "image/gif"; "webp" -> "image/webp"; "svg" -> "image/svg+xml"
            "mp4", "m4v" -> "video/mp4"; "webm" -> "video/webm"; "mov" -> "video/quicktime"; "pdf" -> "application/pdf"; "woff2" -> "font/woff2"; "woff" -> "font/woff"; "ttf" -> "font/ttf"; else -> "application/octet-stream" }
        return WebResourceResponse(mime, if (mime.startsWith("text/") || mime.endsWith("json")) "utf-8" else null, 200, "OK", mapOf("Cache-Control" to "no-store", "Access-Control-Allow-Origin" to "*"), FileInputStream(f))
    }
    // The folder picker: the person chooses hipersign-signage on the stick; it is copied through the documents API.
    @Deprecated("Activity result API needs androidx; this app has no androidx")
    override fun onActivityResult(requestCode: Int, resultCode: Int, data: Intent?) {
        @Suppress("DEPRECATION") super.onActivityResult(requestCode, resultCode, data)
        if (requestCode != 9 || resultCode != RESULT_OK) return
        val tree = data?.data ?: return
        Thread {
            try {
                notify(Tr.t("Copying content from the USB stick…"))
                val tmp = File(filesDir, "usb/incoming"); tmp.deleteRecursively(); tmp.mkdirs()
                copyTree(tree, DocumentsContract.getTreeDocumentId(tree), tmp)
                val dir = if (File(tmp, "bundle.json").exists()) tmp else File(tmp, "hipersign-signage")
                if (!File(dir, "bundle.json").exists()) { notify(Tr.t("That folder has no Hipersign content (choose the hipersign-signage folder)")); return@Thread }
                usbCheck(dir)?.let { why -> tmp.deleteRecursively(); notify(why); return@Thread }
                usbDir.deleteRecursively(); usbDir.parentFile?.mkdirs(); dir.renameTo(usbDir); tmp.deleteRecursively(); usePlayUsb()
            } catch (e: Exception) { notify(Tr.t("The USB stick could not be read: {0}", e.message ?: "")) }
        }.start()
    }
    private fun copyTree(tree: Uri, docId: String, to: File) {
        val kids = DocumentsContract.buildChildDocumentsUriUsingTree(tree, docId)
        contentResolver.query(kids, arrayOf(DocumentsContract.Document.COLUMN_DOCUMENT_ID, DocumentsContract.Document.COLUMN_DISPLAY_NAME, DocumentsContract.Document.COLUMN_MIME_TYPE), null, null, null)?.use { c ->
            while (c.moveToNext()) {
                val id = c.getString(0); val name = c.getString(1).replace("/", "_"); val mime = c.getString(2)
                if (mime == DocumentsContract.Document.MIME_TYPE_DIR) { val d = File(to, name); d.mkdirs(); copyTree(tree, id, d) }
                else contentResolver.openInputStream(DocumentsContract.buildDocumentUriUsingTree(tree, id))?.use { i -> File(to, name).outputStream().use { o -> i.copyTo(o) } }
            }
        }
    }
    override fun onRequestPermissionsResult(requestCode: Int, permissions: Array<out String>, grantResults: IntArray) {
        super.onRequestPermissionsResult(requestCode, permissions, grantResults)
        if (requestCode == 7 && grantResults.firstOrNull() == PackageManager.PERMISSION_GRANTED) cam.start()
        if (requestCode == 8) Thread { scanUsb() }.start()
        if (requestCode == 9) pendingMedia?.let { (req, want) -> pendingMedia = null
            val ok = want.filter { (it == android.webkit.PermissionRequest.RESOURCE_VIDEO_CAPTURE && checkSelfPermission(android.Manifest.permission.CAMERA) == PackageManager.PERMISSION_GRANTED) ||
                (it == android.webkit.PermissionRequest.RESOURCE_AUDIO_CAPTURE && checkSelfPermission(android.Manifest.permission.RECORD_AUDIO) == PackageManager.PERMISSION_GRANTED) }.toTypedArray()
            if (ok.isEmpty()) req.deny() else req.grant(ok) }
    }

    /** The camera for the audience counter: a USB (external) camera first, then the front one; 640×480 JPEG kept in
     *  memory only (the latest picture), refreshed about once a second. */
    inner class Cam {
        private var dev: CameraDevice? = null; private var session: CameraCaptureSession? = null; private var reader: ImageReader? = null
        private var thread: HandlerThread? = null; @Volatile private var last: ByteArray? = null; @Volatile private var opening = false
        fun start(): Boolean {
            if (dev != null || opening) return true
            if (checkSelfPermission(android.Manifest.permission.CAMERA) != PackageManager.PERMISSION_GRANTED) { main.post { requestPermissions(arrayOf(android.Manifest.permission.CAMERA), 7) }; return true }
            val cm = getSystemService(Context.CAMERA_SERVICE) as CameraManager
            val ids = try { cm.cameraIdList.toList() } catch (_: Exception) { emptyList() }
            if (ids.isEmpty()) return false
            val facing = { id: String -> try { cm.getCameraCharacteristics(id).get(CameraCharacteristics.LENS_FACING) } catch (_: Exception) { null } }
            val id = ids.firstOrNull { facing(it) == CameraCharacteristics.LENS_FACING_EXTERNAL } ?: ids.firstOrNull { facing(it) == CameraCharacteristics.LENS_FACING_FRONT } ?: ids.first()
            val t = HandlerThread("cam").also { it.start() }; thread = t; val h = Handler(t.looper)
            val r = ImageReader.newInstance(640, 480, ImageFormat.JPEG, 2); reader = r
            r.setOnImageAvailableListener({ ir -> try { ir.acquireLatestImage()?.use { img -> val b = img.planes[0].buffer; last = ByteArray(b.remaining()).also { b.get(it) } } } catch (_: Exception) { } }, h)
            opening = true
            try {
                @SuppressLint("MissingPermission")
                cm.openCamera(id, object : CameraDevice.StateCallback() {
                    override fun onOpened(d: CameraDevice) {
                        dev = d; opening = false
                        @Suppress("DEPRECATION")
                        d.createCaptureSession(listOf(r.surface), object : CameraCaptureSession.StateCallback() {
                            override fun onConfigured(s: CameraCaptureSession) {
                                session = s
                                val req = d.createCaptureRequest(CameraDevice.TEMPLATE_PREVIEW).apply { addTarget(r.surface); set(CaptureRequest.JPEG_QUALITY, 75.toByte()) }.build()
                                // A picture a second is plenty for counting people (the page sends one every 3 s).
                                val again = object : Runnable { override fun run() { try { s.capture(req, null, h); h.postDelayed(this, 1000) } catch (_: Exception) { } } }
                                h.post(again)
                            }
                            override fun onConfigureFailed(s: CameraCaptureSession) { stop() }
                        }, h)
                    }
                    override fun onDisconnected(d: CameraDevice) { stop() }
                    override fun onError(d: CameraDevice, error: Int) { stop() }
                }, h)
            } catch (_: Exception) { opening = false; stop(); return false }
            return true
        }
        fun jpeg(): String { val b = last ?: return ""; return "data:image/jpeg;base64," + Base64.encodeToString(b, Base64.NO_WRAP) }
        fun stop() {
            opening = false
            try { session?.close() } catch (_: Exception) { }; try { dev?.close() } catch (_: Exception) { }; try { reader?.close() } catch (_: Exception) { }
            session = null; dev = null; reader = null; last = null; thread?.quitSafely(); thread = null
        }
    }

    private fun normal(a: String): String = (if (a.startsWith("http")) a else "http://$a").trimEnd('/')
    private fun playerUrl(): String {
        val p = URLEncoder.encode("Hipersign player (Android, ${Build.MANUFACTURER} ${Build.MODEL})", "UTF-8")
        return "$server/signage?platform=$p"
    }
    private fun setup() { Life.setupOpen = true; Life.lastTouch = System.currentTimeMillis(); loadedOk = false; web.settings.cacheMode = WebSettings.LOAD_DEFAULT; web.loadUrl("file:///android_asset/setup.html") }

    override fun onResume() { super.onResume(); immersive() }
    // 18 Dec 2026: the watchdog knows whether the player is on screen; setup goes back to the show after 5 minutes
    // without a touch.
    override fun onStart() { super.onStart(); if (nvUsed) nv.pause(false); Life.visible = true; Life.hiddenSince = 0; main.removeCallbacks(setupIdle); main.postDelayed(setupIdle, 30_000) }
    override fun onDestroy() { if (nvUsed) nv.release(); super.onDestroy() }
    override fun onStop() { super.onStop(); if (nvUsed) nv.pause(true); Life.visible = false; Life.hiddenSince = System.currentTimeMillis(); main.removeCallbacks(setupIdle) }
    private val setupIdle = object : Runnable {
        override fun run() {
            if (Life.setupOpen && System.currentTimeMillis() - Life.lastTouch > Life.SETUP_IDLE_MS && (server != null || prefs.getString("mode", "") == "usb")) {
                Life.setupOpen = false; Life.log(this@MainActivity, "Setup had no touch for 5 minutes: back to the show")
                if (prefs.getString("mode", "") == "usb" && File(usbDir, "bundle.json").exists()) usePlayUsb() else web.loadUrl(playerUrl())
            }
            main.postDelayed(this, 30_000)
        }
    }
    override fun onWindowFocusChanged(hasFocus: Boolean) { super.onWindowFocusChanged(hasFocus); if (hasFocus) immersive() }
    // 14 Dec 2026: Back once does nothing on a signage screen (a passer-by cannot stop it), but Back five times within
    // three seconds opens the setup page, for remotes without a Menu key. 16 Dec 2026: five, not three (Adipoly: a mouse's
    // right click is Back, and two or three clicks opened the setup by accident). One Back takes a kiosk to its home page.
    @Volatile private var shotUrl = ""
    private var backs = 0
    private var lastBack = 0L
    @Deprecated("Back does nothing on a signage screen")
    override fun onBackPressed() {
        val now = System.currentTimeMillis()
        backs = if (now - lastBack < 3000) backs + 1 else 1; lastBack = now
        if (backs >= 5) { backs = 0; setup(); return }
        try { web.evaluateJavascript("window.hsBack && hsBack()", null) } catch (_: Exception) { }
    }
    /** True when this app is the box's home app (the Home key then comes back here). */
    private fun isHomeApp(): Boolean = try {
        val r = packageManager.resolveActivity(Intent(Intent.ACTION_MAIN).addCategory(Intent.CATEGORY_HOME), PackageManager.MATCH_DEFAULT_ONLY)
        r?.activityInfo?.packageName == packageName
    } catch (_: Exception) { false }
    private fun isOwner(): Boolean = try { (getSystemService(Context.DEVICE_POLICY_SERVICE) as DevicePolicyManager).isDeviceOwnerApp(packageName) } catch (_: Exception) { false }
    private fun leaveKiosk() {
        try { if (Build.VERSION.SDK_INT >= 23) { val am = getSystemService(Context.ACTIVITY_SERVICE) as android.app.ActivityManager; if (am.lockTaskModeState != android.app.ActivityManager.LOCK_TASK_MODE_NONE) stopLockTask() } } catch (_: Exception) { }
    }

    override fun dispatchKeyEvent(event: KeyEvent): Boolean {
        Life.lastTouch = System.currentTimeMillis()
        if (event.action == KeyEvent.ACTION_UP && (event.keyCode == KeyEvent.KEYCODE_MENU || event.keyCode == KeyEvent.KEYCODE_SETTINGS)) { setup(); return true }
        return super.dispatchKeyEvent(event)
    }
    override fun dispatchTouchEvent(ev: MotionEvent): Boolean {
        Life.lastTouch = System.currentTimeMillis()
        if (ev.action == MotionEvent.ACTION_DOWN && ev.x < 120 && ev.y < 120) {
            val now = System.currentTimeMillis()
            taps = if (now - lastTap < 800) taps + 1 else 1; lastTap = now
            if (taps >= 5) { taps = 0; setup(); return true }
        }
        return super.dispatchTouchEvent(ev)
    }

    private fun immersive() {
        if (Build.VERSION.SDK_INT >= 30) {
            window.insetsController?.let { it.hide(WindowInsets.Type.systemBars()); it.systemBarsBehavior = WindowInsetsController.BEHAVIOR_SHOW_TRANSIENT_BARS_BY_SWIPE }
        } else {
            @Suppress("DEPRECATION")
            window.decorView.systemUiVisibility = View.SYSTEM_UI_FLAG_IMMERSIVE_STICKY or View.SYSTEM_UI_FLAG_FULLSCREEN or View.SYSTEM_UI_FLAG_HIDE_NAVIGATION or View.SYSTEM_UI_FLAG_LAYOUT_STABLE
        }
    }

    /** Full kiosk when the app is the device owner (set once with adb); otherwise the home-app setting keeps it in front. */
    private fun kiosk() {
        try {
            val dpm = getSystemService(Context.DEVICE_POLICY_SERVICE) as DevicePolicyManager
            if (dpm.isDeviceOwnerApp(packageName)) {
                dpm.setLockTaskPackages(ComponentName(this, Admin::class.java), arrayOf(packageName))
                startLockTask()
            }
        } catch (_: Exception) { }
    }

    inner class Bridge {
        @JavascriptInterface fun server(): String = server ?: ""
        @JavascriptInterface fun setServer(a: String) {
            val u = normal(a.trim()); prefs.edit().putString("server", u).putString("mode", "server").apply(); server = u
            main.post { loadedOk = false; web.settings.cacheMode = WebSettings.LOAD_DEFAULT; web.loadUrl(playerUrl()) }
        }
        @JavascriptInterface fun back() { if (server != null) main.post { web.loadUrl(playerUrl()) } }
        /** 14 Dec 2026: leave the player for the box's own menu. As the home app, Android's home screen chooser opens
         *  (Home would only bring the player back); the player starts again at the next power-on. */
        /** 14 Dec 2026: a real picture of the screen for the console (what the WebView actually drew), as a JPEG data URL.
         *  The page's own drawing showed slides correctly even when an old WebView laid them out wrongly. */
        @JavascriptInterface fun shotStart() {
            shotUrl = ""
            main.post {
                try {
                    val v = window.decorView; val w = v.width; val h = v.height; if (w <= 0 || h <= 0) return@post
                    val k = minOf(1f, 960f / maxOf(w, h)); val bw = (w * k).toInt().coerceAtLeast(1); val bh = (h * k).toInt().coerceAtLeast(1)
                    val full = android.graphics.Bitmap.createBitmap(w, h, android.graphics.Bitmap.Config.ARGB_8888)
                    val done = { ok: Boolean ->
                        if (ok) { val small = android.graphics.Bitmap.createScaledBitmap(full, bw, bh, true); val o = java.io.ByteArrayOutputStream()
                            small.compress(android.graphics.Bitmap.CompressFormat.JPEG, 70, o); shotUrl = "data:image/jpeg;base64," + Base64.encodeToString(o.toByteArray(), Base64.NO_WRAP); small.recycle() }
                        else shotUrl = "-"
                        full.recycle()
                    }
                    if (Build.VERSION.SDK_INT >= 26) android.view.PixelCopy.request(window, full, { r -> if (nvUsed && r == android.view.PixelCopy.SUCCESS) nv.under(full, main) { done(true) } else done(r == android.view.PixelCopy.SUCCESS) }, main)
                    else { v.draw(android.graphics.Canvas(full)); done(true) }
                } catch (_: Exception) { shotUrl = "-" }
            }
        }
        /** "" while still taking it, "-" when it failed, otherwise the picture. */
        @JavascriptInterface fun shotGet(): String = shotUrl
        /** 16 Dec 2026 (R1): the controller's USB signing key, from its bundle (not from USB content). */
        @JavascriptInterface fun usbTrust(key: String) {
            if (prefs.getString("mode", "") == "usb" || key.length !in 60..400 || !Regex("^[A-Za-z0-9+/=]+$").matches(key)) return
            if (prefs.getString("usbKey", "") != key) prefs.edit().putString("usbKey", key).apply()
        }
        // 30 Dec 2026: the app's own video player and its files (NativeVideo.kt), used by the page when the console says so.
        @JavascriptInterface fun nvVersion(): Int = 1
        @JavascriptInterface fun nvFiles(): String = NativeVideo.Files.list(this@MainActivity)
        @JavascriptInterface fun nvFetch(key: String, url: String, size: String): Boolean {
            val srv = server ?: return false; if (!url.startsWith("$srv/")) return false
            return NativeVideo.Files.fetch(this@MainActivity, key, url, size.toLongOrNull() ?: 0, prefs.getString("pin:" + Uri.parse(srv).host, null))
        }
        @JavascriptInterface fun nvFetchState(): String = NativeVideo.Files.state()
        @JavascriptInterface fun nvCancel() = NativeVideo.Files.cancel()
        @JavascriptInterface fun nvDrop(key: String) { main.post { if (!nvUsed || nv.playing != key) NativeVideo.Files.drop(this@MainActivity, key) } }
        @JavascriptInterface fun nvTidy(keep: String) { NativeVideo.Files.tidy(this@MainActivity, keep.split(' ').toSet()) }
        @JavascriptInterface fun nvPlay(json: String) { main.post { nvUsed = true; web.setBackgroundColor(Color.TRANSPARENT); try { nv.play(json) } catch (e: Exception) { web.evaluateJavascript("window.hsNv && hsNv(${JSONObject().put("ev", "error").put("why", e.message ?: "error")})", null) } } }
        @JavascriptInterface fun nvQueue(json: String) { main.post { if (nvUsed) try { nv.queue(json) } catch (_: Exception) { } } }
        @JavascriptInterface fun nvStop() { main.post { if (nvUsed) nv.stop() } }
        @JavascriptInterface fun homeApp(): Boolean = isHomeApp()
        /** 15 Dec 2026: may the player start itself from the background (after an update, from a schedule)? */
        @JavascriptInterface fun canComeBack(): Boolean = isHomeApp() || canDrawOverlay(this@MainActivity) || isOwner()
        @JavascriptInterface fun askOverlay() { main.post { try { startActivity(Intent(android.provider.Settings.ACTION_MANAGE_OVERLAY_PERMISSION, android.net.Uri.parse("package:$packageName")).addFlags(Intent.FLAG_ACTIVITY_NEW_TASK)) } catch (_: Exception) { try { startActivity(Intent(android.provider.Settings.ACTION_MANAGE_OVERLAY_PERMISSION).addFlags(Intent.FLAG_ACTIVITY_NEW_TASK)) } catch (_: Exception) { } } } }
        @JavascriptInterface fun askHome() { main.post { leaveKiosk(); listOf(android.provider.Settings.ACTION_HOME_SETTINGS, android.provider.Settings.ACTION_SETTINGS).any { a -> try { startActivity(Intent(a).addFlags(Intent.FLAG_ACTIVITY_NEW_TASK)); true } catch (_: Exception) { false } } } }
        @JavascriptInterface fun exitToAndroid() {
            main.post {
                leaveKiosk()
                if (isHomeApp()) {
                    val ok = listOf(android.provider.Settings.ACTION_HOME_SETTINGS, android.provider.Settings.ACTION_SETTINGS).any { a ->
                        try { startActivity(Intent(a).addFlags(Intent.FLAG_ACTIVITY_NEW_TASK)); true } catch (_: Exception) { false } }
                    if (!ok) moveTaskToBack(true)
                } else { moveTaskToBack(true); finishAffinity() }
            }
        }
        @JavascriptInterface fun androidSettings() {
            main.post { leaveKiosk(); try { startActivity(Intent(android.provider.Settings.ACTION_SETTINGS).addFlags(Intent.FLAG_ACTIVITY_NEW_TASK)) } catch (_: Exception) { } }
        }
        /** 14 Dec 2026: Diagnose on the setup page: this box, its network and the way to the controller, with what to do. */
        @JavascriptInterface fun diagnose(): String {
            val sb = StringBuilder(); val todo = mutableListOf<String>()
            val st = try { StatFs(filesDir.path) } catch (_: Exception) { null }
            sb.append("Hipersign Sign Pro player ").append(try { packageManager.getPackageInfo(packageName, 0).versionName } catch (_: Exception) { "?" })
              .append(" on ${Build.MANUFACTURER} ${Build.MODEL}, Android ${Build.VERSION.RELEASE}\n")
            sb.append("Web view: ").append(try { if (Build.VERSION.SDK_INT >= 26) WebView.getCurrentWebViewPackage()?.let { "${it.packageName} ${it.versionName}" } ?: "?" else "?" } catch (_: Exception) { "?" }).append("\n")
            val free = st?.let { it.availableBytes / 1048576 } ?: -1
            sb.append(Tr.t("Storage free: {0} MB", free)).append("\n"); if (free in 0..1023) todo.add(Tr.t("Storage is nearly full: remove big videos from this screen's playlists."))
            sb.append("Mode: ${prefs.getString("mode", "server")}, controller: ${server ?: "(not set)"}, paired: ${if ((prefs.getString("key", "") ?: "").isNotEmpty()) "yes" else "no"}, USB content: ${if (File(usbDir, "bundle.json").exists()) "yes" else "no"}\n")
            try { java.net.NetworkInterface.getNetworkInterfaces()?.toList()?.filter { it.isUp && !it.isLoopback }?.forEach { ni -> sb.append("Network ${ni.name}: ${ni.inetAddresses.toList().joinToString(", ") { it.hostAddress ?: "" }}\n") } } catch (_: Exception) { }
            val srv = server
            if (srv == null) todo.add(Tr.t("Type the controller's address on this page."))
            else try {
                val c = (java.net.URL("$srv/signage/api/time").openConnection() as java.net.HttpURLConnection).apply { connectTimeout = 4000; readTimeout = 4000 }
                val code = c.responseCode; c.disconnect()
                sb.append(Tr.t("The controller answers: {0}", code)).append("\n"); if (code != 200) todo.add(Tr.t("The controller answers but not as expected ({0}): check the address and port.", code))
            } catch (e: Exception) {
                sb.append(Tr.t("The controller does not answer: {0}", e.message)).append("\n")
                todo.add(Tr.t("Check the network cable or Wi-Fi, that the controller is on, and its address and port (usually 8080)."))
            }
            sb.append("\n").append(if (todo.isEmpty()) Tr.t("Nothing wrong found here. This screen's log also goes to the controller: System → Diagnose → Download the diagnose file.") else Tr.t("What to do:") + "\n" + todo.joinToString("\n") { "- $it" })
            return sb.toString()
        }
        @JavascriptInterface fun info(): String {
            // 13 Dec 2026: what the console shows about the box: storage, temperature, memory, how long it has run.
            val st = try { StatFs(filesDir.path) } catch (_: Exception) { null }
            val mem = android.app.ActivityManager.MemoryInfo().also { (getSystemService(Context.ACTIVITY_SERVICE) as android.app.ActivityManager).getMemoryInfo(it) }
            return JSONObject()
                .put("app", try { packageManager.getPackageInfo(packageName, 0).versionName ?: "" } catch (_: Exception) { "" })
                .put("device", "${Build.MANUFACTURER} ${Build.MODEL}".trim())
                .put("os", "Android ${Build.VERSION.RELEASE}")
                // 14 Dec 2026: the box's built-in browser (Android System WebView); old ones need care.
                .put("webview", try { if (Build.VERSION.SDK_INT >= 26) android.webkit.WebView.getCurrentWebViewPackage()?.let { "${it.packageName} ${it.versionName}" } ?: "" else "" } catch (_: Exception) { "" })
                .put("freeMb", st?.let { it.availableBytes / 1048576 } ?: -1)
                .put("totalMb", st?.let { it.totalBytes / 1048576 } ?: -1)
                .put("ramFreeMb", mem.availMem / 1048576).put("ramMb", mem.totalMem / 1048576)
                .put("tempC", temperature())
                .put("upMin", SystemClock.elapsedRealtime() / 60000)
                .put("nv", 1).put("video", NativeVideo.caps).put("output", NativeVideo.output(this@MainActivity))
                .put("home", isHomeApp()).put("overlay", canDrawOverlay(this@MainActivity)).put("owner", isOwner()).toString()
        }
        /** Screen hours: black and dimmed outside them (a TV on HDMI stays on but shows black). */
        @JavascriptInterface fun sleep(on: Boolean) { main.post { val lp = window.attributes; lp.screenBrightness = if (on) 0f else WindowManager.LayoutParams.BRIGHTNESS_OVERRIDE_NONE; window.attributes = lp } }
        @JavascriptInterface fun setVolume(pct: Int) {
            try { val am = getSystemService(Context.AUDIO_SERVICE) as AudioManager; val mx = am.getStreamMaxVolume(AudioManager.STREAM_MUSIC)
                am.setStreamVolume(AudioManager.STREAM_MUSIC, (mx * pct.coerceIn(0, 100) + 50) / 100, 0) } catch (_: Exception) { }
        }
        /** Restarts the app (a fresh start of the player, as after a power cut). */
        @JavascriptInterface fun restart() {
            val i = PendingIntent.getActivity(this@MainActivity, 1, Intent(this@MainActivity, MainActivity::class.java).addFlags(Intent.FLAG_ACTIVITY_NEW_TASK), PendingIntent.FLAG_IMMUTABLE or PendingIntent.FLAG_CANCEL_CURRENT)
            (getSystemService(Context.ALARM_SERVICE) as AlarmManager).set(AlarmManager.RTC, System.currentTimeMillis() + 1500, i)
            main.postDelayed({ finishAffinity(); Runtime.getRuntime().exit(0) }, 300)
        }
        /** Downloads the player app from the controller and installs it: silently on a box set up as kiosk (device owner),
         *  otherwise Android asks once on the screen. */
        @JavascriptInterface fun update(url: String) {
            val srv = server ?: return; if (!url.startsWith(srv)) return
            // 15 Dec 2026: the player must come back by itself after the update (one box landed on the Android menu).
            prefs.edit().putLong("updating", System.currentTimeMillis()).apply()
            Thread {
                try {
                    val pi = packageManager.packageInstaller
                    val sid = pi.createSession(PackageInstaller.SessionParams(PackageInstaller.SessionParams.MODE_FULL_INSTALL))
                    pi.openSession(sid).use { s ->
                        val c = URL(url).openConnection() as HttpURLConnection; c.connectTimeout = 15000; c.readTimeout = 60000
                        c.inputStream.use { inp -> s.openWrite("player.apk", 0, -1).use { out -> inp.copyTo(out); s.fsync(out) } }
                        val pend = PendingIntent.getBroadcast(this@MainActivity, sid, Intent(this@MainActivity, InstallReceiver::class.java),
                            PendingIntent.FLAG_UPDATE_CURRENT or (if (Build.VERSION.SDK_INT >= 31) PendingIntent.FLAG_MUTABLE else 0))
                        s.commit(pend.intentSender)
                    }
                } catch (e: Exception) { main.post { web.evaluateJavascript("window.plog && plog('App update failed: ' + ${JSONObject.quote(e.message ?: "error")})", null) } }
            }.start()
        }
        @JavascriptInterface fun paired(key: String) { prefs.edit().putString("key", key).apply() }
        /** 18 Dec 2026: lines for the screen's log written while the page was not running (why it stopped, the watchdog). */
        /** 18 Dec 2026: storage clean-up from the console: the page engine's own cache. */
        @JavascriptInterface fun clearCache() { main.post { try { web.clearCache(true) } catch (_: Exception) { } } }
        @JavascriptInterface fun takeLog(): String = Life.take(this@MainActivity)
        /** 19 Dec 2026: the page says it is alive (every 15 s); the watchdog starts a new page engine when it stops. */
        @JavascriptInterface fun alive() { Life.aliveAt = System.currentTimeMillis() }
        /** 19 Dec 2026: can the box itself reach the controller (outside the page engine)? true: the network is fine,
         *  so a page that cannot is stuck; false: the network or the controller is down, keep playing from storage. */
        @JavascriptInterface fun probe(): Boolean {
            val srv = server ?: return false
            return try { val c = (URL("$srv/signage/api/time").openConnection() as HttpURLConnection).apply { connectTimeout = 6000; readTimeout = 6000; useCaches = false }
                val ok = c.responseCode in 200..499; c.disconnect(); ok } catch (_: Exception) { false }
        }
        /** 19 Dec 2026: a fresh start in a new page engine (the old one's memory really goes, unlike a reload). */
        @JavascriptInterface fun freshPage(why: String) { main.post { recreateWeb(why.take(200).ifBlank { "Fresh start of the page" }) } }
        /** Seconds the player may be off screen before the watchdog brings it back (0 = off), from the console. */
        @JavascriptInterface fun setWatchdog(sec: Int) { val v = sec.coerceIn(0, 3600); if (Life.watchSec(this@MainActivity) != v) prefs.edit().putInt("watchSec", v).apply() }
        /** The setup page: play from a USB stick (the folder picker), or back to a server. */
        @JavascriptInterface fun usbPick() { main.post { try { @Suppress("DEPRECATION") startActivityForResult(Intent(Intent.ACTION_OPEN_DOCUMENT_TREE), 9) } catch (_: Exception) { } } }
        @JavascriptInterface fun usbHas(): Boolean = File(usbDir, "bundle.json").exists()
        @JavascriptInterface fun usbPlay() { if (File(usbDir, "bundle.json").exists()) usePlayUsb() }
        // 13 Dec 2026, Sign Pro audience counter: a small picture from the camera at the screen (a USB camera, or the
        // display's own), taken by the app because the page cannot use a camera over http. The page sends it to the
        // controller, which counts the faces and keeps no picture.
        @JavascriptInterface fun cameraStart(): Boolean = cam.start()
        @JavascriptInterface fun cameraJpeg(): String = cam.jpeg()
        @JavascriptInterface fun cameraStop() { cam.stop() }
    }
}

/** The temperature of the box: the warmest thermal zone (many TV boxes), or the battery sensor; -1 when unknown. */
fun temperature(): Double {
    var best = -1.0
    try { File("/sys/class/thermal").listFiles()?.filter { it.name.startsWith("thermal_zone") }?.forEach { z ->
        val v = File(z, "temp").readText().trim().toDoubleOrNull() ?: return@forEach; val c = if (v > 1000) v / 1000 else v; if (c in 1.0..150.0 && c > best) best = c } } catch (_: Exception) { }
    return Math.round(best * 10) / 10.0
}

/** Android's answer to an app update: asks on screen when it must, starts the player again when done. */
class InstallReceiver : BroadcastReceiver() {
    override fun onReceive(context: Context, intent: Intent) {
        when (intent.getIntExtra(PackageInstaller.EXTRA_STATUS, -999)) {
            PackageInstaller.STATUS_PENDING_USER_ACTION -> {
                @Suppress("DEPRECATION") val confirm = intent.getParcelableExtra<Intent>(Intent.EXTRA_INTENT)
                confirm?.addFlags(Intent.FLAG_ACTIVITY_NEW_TASK)?.let { try { context.startActivity(it) } catch (_: Exception) { } }
                // 18 Dec 2026 (Adipoly): Android's Install window stays 2 minutes at most. If nobody presses Install, the
                // update is called off, the box keeps its version and goes back to playing.
                val sid = intent.getIntExtra(PackageInstaller.EXTRA_SESSION_ID, -1); val app = context.applicationContext
                android.os.Handler(android.os.Looper.getMainLooper()).postDelayed({
                    val p = Life.prefs(app)
                    if (System.currentTimeMillis() - p.getLong("updating", 0) < 10 * 60_000L) {
                        try { if (sid >= 0) app.packageManager.packageInstaller.abandonSession(sid) } catch (_: Exception) { }
                        p.edit().putLong("updating", 0).apply()
                        Life.log(app, "Update waiting: nobody pressed Install within 2 minutes. The update was called off, the player keeps its version (send it again from the console)")
                        comeBack(app, false)
                    }
                }, 120_000)
            }
            // 15 Dec 2026: cancelled, or failed: back to the player at once (instead of staying on Android's screen).
            PackageInstaller.STATUS_FAILURE, PackageInstaller.STATUS_FAILURE_ABORTED, PackageInstaller.STATUS_FAILURE_BLOCKED,
            PackageInstaller.STATUS_FAILURE_CONFLICT, PackageInstaller.STATUS_FAILURE_INCOMPATIBLE, PackageInstaller.STATUS_FAILURE_INVALID,
            PackageInstaller.STATUS_FAILURE_STORAGE -> { Life.prefs(context).edit().putLong("updating", 0).apply(); Life.log(context, "App update not installed (${intent.getStringExtra(PackageInstaller.EXTRA_STATUS_MESSAGE) ?: "cancelled or failed"})"); comeBack(context, false) }
        }
    }
}

class BootReceiver : BroadcastReceiver() {
    override fun onReceive(context: Context, intent: Intent) {
        // 18 Dec 2026: the keep-alive service and the watchdog's alarm start with the box too.
        if (intent.action == Intent.ACTION_MY_PACKAGE_REPLACED) { Life.prefs(context).edit().putLong("updating", 0).apply(); Life.log(context, "App updated ${Life.at(System.currentTimeMillis())}") }
        KeepAliveService.start(context); Alarm.schedule(context)
        comeBack(context, intent.action == Intent.ACTION_MY_PACKAGE_REPLACED)
    }
}

fun canDrawOverlay(c: Context): Boolean = Build.VERSION.SDK_INT < 23 || android.provider.Settings.canDrawOverlays(c)

/** 15 Dec 2026: start the player again after a power cut or an app update. Android 10 and later block an app in the
 *  background from opening its screen, unless it may draw over other apps, is the home app or device owner; an alarm
 *  that opens the player is tried as well, as it works on most boxes. */
fun comeBack(c: Context, afterUpdate: Boolean) {
    val i = Intent(c, MainActivity::class.java).addFlags(Intent.FLAG_ACTIVITY_NEW_TASK or Intent.FLAG_ACTIVITY_REORDER_TO_FRONT)
    try { c.startActivity(i) } catch (_: Exception) { }
    try {
        val pi = PendingIntent.getActivity(c, 7, i, PendingIntent.FLAG_IMMUTABLE or PendingIntent.FLAG_UPDATE_CURRENT)
        val am = c.getSystemService(Context.ALARM_SERVICE) as AlarmManager
        am.set(AlarmManager.RTC, System.currentTimeMillis() + (if (afterUpdate) 2500L else 4000L), pi)
    } catch (_: Exception) { }
}

/** Device admin, only for the optional full kiosk (device owner, set once with adb). */
class Admin : DeviceAdminReceiver()
