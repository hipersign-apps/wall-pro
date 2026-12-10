package com.hipersign.roombook

import android.annotation.SuppressLint
import android.app.Activity
import android.app.PendingIntent
import android.app.admin.DeviceAdminReceiver
import android.app.admin.DevicePolicyManager
import android.content.BroadcastReceiver
import android.content.ComponentName
import android.content.Context
import android.content.pm.ActivityInfo
import android.content.Intent
import android.content.pm.PackageInstaller
import android.graphics.Color
import android.net.Uri
import android.os.Build
import android.os.Bundle
import android.os.Handler
import android.os.Looper
import android.util.Base64
import android.view.View
import android.view.WindowInsets
import android.view.WindowInsetsController
import android.view.WindowManager
import android.webkit.JavascriptInterface
import android.webkit.WebResourceRequest
import android.webkit.WebView
import android.webkit.WebViewClient
import androidx.webkit.WebViewAssetLoader
import okhttp3.MediaType.Companion.toMediaType
import okhttp3.OkHttpClient
import okhttp3.Request
import okhttp3.RequestBody.Companion.toRequestBody
import org.json.JSONObject
import java.io.File
import java.security.KeyStore
import java.security.MessageDigest
import java.security.cert.CertificateException
import java.security.cert.X509Certificate
import java.util.concurrent.Executors
import java.util.concurrent.TimeUnit
import javax.net.ssl.SSLContext
import javax.net.ssl.TrustManagerFactory
import javax.net.ssl.X509TrustManager

/**
 * RoomBook Panel: shows the bundled door page (assets/door.html, the same file the server serves at /door) full screen,
 * and gives it a bridge (window.RoomBook) for what a web page cannot do on its own: requests to a server with a
 * self-signed certificate (pinned on first use), the panel's LED bar, settings that survive a reinstall of the page,
 * kiosk mode and updates of the app from the server.
 */
class MainActivity : Activity() {
    private lateinit var web: WebView
    private val prefs by lazy { getSharedPreferences("roombook", Context.MODE_PRIVATE) }
    private val io = Executors.newFixedThreadPool(4)
    private val main = Handler(Looper.getMainLooper())
    private lateinit var led: Led

    @SuppressLint("SetJavaScriptEnabled")
    override fun onCreate(savedInstanceState: Bundle?) {
        super.onCreate(savedInstanceState)
        window.addFlags(WindowManager.LayoutParams.FLAG_KEEP_SCREEN_ON or WindowManager.LayoutParams.FLAG_SHOW_WHEN_LOCKED or WindowManager.LayoutParams.FLAG_TURN_SCREEN_ON)
        // An installer (or the CI test) can hand over the server address: adb shell am start … --es server 192.168.1.20:8080
        intent?.getStringExtra("server")?.takeIf { it.isNotBlank() }?.let { a ->
            val u = (if (a.startsWith("http")) a else "http://$a").trimEnd('/')
            prefs.edit().putString("v:server", u).apply()
        }
        led = Led(this, prefs.getString("ledDriver", "auto") ?: "auto")
        requestedOrientation = orientationOf(prefs.getString("orient", "auto"))
        val loader = WebViewAssetLoader.Builder().addPathHandler("/assets/", WebViewAssetLoader.AssetsPathHandler(this)).build()
        web = WebView(this)
        web.setBackgroundColor(Color.BLACK)
        web.settings.javaScriptEnabled = true
        web.settings.domStorageEnabled = true
        web.settings.mediaPlaybackRequiresUserGesture = false
        // 10 Dec 2026 (notes 14, 15): signage pictures and videos come straight from the RoomBook server (http, or https
        // with its own certificate), so the bundled page may load them.
        web.settings.mixedContentMode = android.webkit.WebSettings.MIXED_CONTENT_ALWAYS_ALLOW
        web.webViewClient = object : WebViewClient() {
            override fun shouldInterceptRequest(view: WebView, request: WebResourceRequest) = loader.shouldInterceptRequest(request.url)
            // The server's own certificate is accepted for signage media only when it is the one pinned for that server.
            override fun onReceivedSslError(view: WebView, handler: android.webkit.SslErrorHandler, error: android.net.http.SslError) {
                try {
                    val host = android.net.Uri.parse(error.url).host ?: ""
                    val c = error.certificate
                    val der = android.net.http.SslCertificate.saveState(c).getByteArray("x509-certificate")
                    val fp = if (der != null) Base64.encodeToString(MessageDigest.getInstance("SHA-256").digest(der), Base64.NO_WRAP) else ""
                    val pin = prefs.getString("pin:$host", null)
                    if (pin != null && pin == fp) handler.proceed() else handler.cancel()
                } catch (_: Exception) { handler.cancel() }
            }
            // Only the bundled page: never navigate anywhere else on a door panel.
            override fun shouldOverrideUrlLoading(view: WebView, request: WebResourceRequest) = request.url.host != "appassets.androidplatform.net"
        }
        web.addJavascriptInterface(Bridge(), "RoomBook")
        setContentView(web)
        web.loadUrl("https://appassets.androidplatform.net/assets/door.html")
        kiosk()
    }

    override fun onResume() { super.onResume(); immersive() }
    override fun onWindowFocusChanged(hasFocus: Boolean) { super.onWindowFocusChanged(hasFocus); if (hasFocus) immersive() }
    @Deprecated("Back does nothing on a door panel")
    override fun onBackPressed() { }
    override fun onDestroy() { led.off(); super.onDestroy() }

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

    private fun orientationOf(o: String?): Int = when (o) {
        "landscape" -> ActivityInfo.SCREEN_ORIENTATION_LANDSCAPE
        "portrait" -> ActivityInfo.SCREEN_ORIENTATION_PORTRAIT
        "landscape-180" -> ActivityInfo.SCREEN_ORIENTATION_REVERSE_LANDSCAPE
        "portrait-180" -> ActivityInfo.SCREEN_ORIENTATION_REVERSE_PORTRAIT
        else -> ActivityInfo.SCREEN_ORIENTATION_UNSPECIFIED
    }

    private fun appVersion(): Int = try { packageManager.getPackageInfo(packageName, 0).longVersionCode.toInt() } catch (_: Exception) { 0 }
    private fun versionName(): String = try { packageManager.getPackageInfo(packageName, 0).versionName ?: "" } catch (_: Exception) { "" }

    // ---------- requests: system certificates, or the server's own certificate pinned the first time it is seen ----------
    private fun clientFor(host: String): OkHttpClient {
        val tmf = TrustManagerFactory.getInstance(TrustManagerFactory.getDefaultAlgorithm()).apply { init(null as KeyStore?) }
        val sys = tmf.trustManagers.filterIsInstance<X509TrustManager>().first()
        var pinnedUse = false
        val tm = object : X509TrustManager {
            override fun getAcceptedIssuers(): Array<X509Certificate> = sys.acceptedIssuers
            override fun checkClientTrusted(chain: Array<X509Certificate>, authType: String) = sys.checkClientTrusted(chain, authType)
            override fun checkServerTrusted(chain: Array<X509Certificate>, authType: String) {
                try { sys.checkServerTrusted(chain, authType); return } catch (_: CertificateException) { }
                val fp = Base64.encodeToString(MessageDigest.getInstance("SHA-256").digest(chain[0].encoded), Base64.NO_WRAP)
                val pin = prefs.getString("pin:$host", null)
                if (pin == null) prefs.edit().putString("pin:$host", fp).apply()
                else if (pin != fp) throw CertificateException("The server's certificate changed. Unpair and pair the panel again if this is expected.")
                pinnedUse = true
            }
        }
        val ctx = SSLContext.getInstance("TLS").apply { init(null, arrayOf(tm), null) }
        return OkHttpClient.Builder().connectTimeout(8, TimeUnit.SECONDS).readTimeout(20, TimeUnit.SECONDS)
            .sslSocketFactory(ctx.socketFactory, tm)
            .hostnameVerifier { h, s -> pinnedUse || javax.net.ssl.HttpsURLConnection.getDefaultHostnameVerifier().verify(h, s) }
            .build()
    }
    private val clients = HashMap<String, OkHttpClient>()

    private fun reply(id: Int, status: Int, text: String) =
        main.post { web.evaluateJavascript("window.__rb($id,$status,${JSONObject.quote(text)})", null) }

    // ---------- updates of the app from the server (silent when the app is the device owner) ----------
    private var updating = 0L
    private fun update(url: String, code: Int) {
        if (code <= appVersion() || System.currentTimeMillis() - updating < 3_600_000) return
        updating = System.currentTimeMillis()
        io.execute {
            try {
                val host = Uri.parse(url).host ?: return@execute
                val c = synchronized(clients) { clients.getOrPut(host) { clientFor(host) } }
                val f = File(cacheDir, "update.apk")
                c.newCall(Request.Builder().url(url).build()).execute().use { r -> if (!r.isSuccessful) return@execute; f.outputStream().use { r.body!!.byteStream().copyTo(it) } }
                val pi = packageManager.packageInstaller
                val params = PackageInstaller.SessionParams(PackageInstaller.SessionParams.MODE_FULL_INSTALL)
                val sid = pi.createSession(params)
                pi.openSession(sid).use { s ->
                    s.openWrite("roombook.apk", 0, f.length()).use { o -> f.inputStream().use { it.copyTo(o) }; s.fsync(o) }
                    val flags = if (Build.VERSION.SDK_INT >= 31) PendingIntent.FLAG_MUTABLE else 0
                    s.commit(PendingIntent.getBroadcast(this, sid, Intent(this, InstallResult::class.java), flags).intentSender)
                }
            } catch (_: Exception) { }
        }
    }

    inner class Bridge {
        @JavascriptInterface fun get(k: String): String = prefs.getString("v:$k", "") ?: ""
        @JavascriptInterface fun set(k: String, v: String) { prefs.edit().putString("v:$k", v).apply() }
        @JavascriptInterface fun version(): Int = appVersion()
        @JavascriptInterface fun info(): String = JSONObject()
            .put("app", "${versionName()} (${appVersion()})")
            .put("device", "${Build.MANUFACTURER} ${Build.MODEL}".trim())
            .put("os", "Android ${Build.VERSION.RELEASE}")
            .put("led", led.describe()).toString()
        @JavascriptInterface fun setLed(color: String) { led.set(color) }
        @JavascriptInterface fun setLedDriver(spec: String) {
            if (spec == prefs.getString("ledDriver", "auto")) return
            prefs.edit().putString("ledDriver", spec).apply()
            main.post { led.off(); led = Led(this@MainActivity, spec) }
        }
        // 10 Dec 2026 (note 16): the screen is turned to how the panel is mounted (set in Wall Pro or the panel settings).
        @JavascriptInterface fun setOrientation(o: String) {
            prefs.edit().putString("orient", o).apply()
            main.post { requestedOrientation = orientationOf(o) }
        }
        @JavascriptInterface fun update(url: String, code: Int) = this@MainActivity.update(url, code)
        @JavascriptInterface fun request(id: Int, method: String, url: String, headers: String, body: String) {
            io.execute {
                try {
                    val host = Uri.parse(url).host ?: throw IllegalArgumentException("no host")
                    val c = synchronized(clients) { clients.getOrPut(host) { clientFor(host) } }
                    val b = Request.Builder().url(url)
                    val h = JSONObject(headers); for (k in h.keys()) b.header(k, h.getString(k))
                    val rb = if (method == "GET" || method == "HEAD") null else body.toRequestBody("application/json".toMediaType())
                    b.method(method, rb)
                    c.newCall(b.build()).execute().use { r -> reply(id, r.code, r.body?.string() ?: "") }
                } catch (e: Exception) { reply(id, 0, "") }
            }
        }
    }
}

class BootReceiver : BroadcastReceiver() {
    override fun onReceive(context: Context, intent: Intent) {
        try { context.startActivity(Intent(context, MainActivity::class.java).addFlags(Intent.FLAG_ACTIVITY_NEW_TASK)) } catch (_: Exception) { }
    }
}

/** Device admin, only for the optional full kiosk (device owner, set once with adb). */
class Admin : DeviceAdminReceiver()

/** The result of an app update: if Android asks the person to confirm (not device owner), show its screen. */
class InstallResult : BroadcastReceiver() {
    override fun onReceive(context: Context, intent: Intent) {
        if (intent.getIntExtra(PackageInstaller.EXTRA_STATUS, -99) == PackageInstaller.STATUS_PENDING_USER_ACTION) {
            @Suppress("DEPRECATION")
            val confirm = intent.getParcelableExtra<Intent>(Intent.EXTRA_INTENT) ?: return
            try { context.startActivity(confirm.addFlags(Intent.FLAG_ACTIVITY_NEW_TASK)) } catch (_: Exception) { }
        }
    }
}
