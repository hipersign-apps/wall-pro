package com.hipersign.signage

import android.annotation.SuppressLint
import android.app.Activity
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
class MainActivity : Activity() {
    private lateinit var web: WebView
    private val prefs by lazy { getSharedPreferences("signage", Context.MODE_PRIVATE) }
    private val main = Handler(Looper.getMainLooper())
    private var server: String? = null
    private var loadedOk = false
    private var taps = 0
    private var lastTap = 0L

    @SuppressLint("SetJavaScriptEnabled")
    override fun onCreate(savedInstanceState: Bundle?) {
        super.onCreate(savedInstanceState)
        window.addFlags(WindowManager.LayoutParams.FLAG_KEEP_SCREEN_ON or WindowManager.LayoutParams.FLAG_SHOW_WHEN_LOCKED or WindowManager.LayoutParams.FLAG_TURN_SCREEN_ON)
        // An installer (or a test) can hand over the server: adb shell am start -n com.hipersign.signage/.MainActivity --es server 192.168.1.20:8080
        intent?.getStringExtra("server")?.takeIf { it.isNotBlank() }?.let { prefs.edit().putString("server", normal(it)).apply() }
        server = prefs.getString("server", null)
        web = WebView(this)
        web.setBackgroundColor(Color.BLACK)
        with(web.settings) {
            javaScriptEnabled = true
            domStorageEnabled = true
            databaseEnabled = true
            mediaPlaybackRequiresUserGesture = false
            mixedContentMode = WebSettings.MIXED_CONTENT_ALWAYS_ALLOW
            cacheMode = WebSettings.LOAD_DEFAULT
            useWideViewPort = true
            loadWithOverviewMode = true
        }
        web.webViewClient = object : WebViewClient() {
            override fun onPageFinished(view: WebView, url: String) { if (url.contains("/signage")) loadedOk = true }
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
                return !(u.startsWith("file:///android_asset/") || (server != null && u.startsWith(server!!)))
            }
        }
        web.addJavascriptInterface(Bridge(), "HipersignPlayer")
        setContentView(web)
        if (server == null) setup() else web.loadUrl(playerUrl())
        kiosk()
    }

    private fun normal(a: String): String = (if (a.startsWith("http")) a else "http://$a").trimEnd('/')
    private fun playerUrl(): String {
        val p = URLEncoder.encode("Hipersign player (Android, ${Build.MANUFACTURER} ${Build.MODEL})", "UTF-8")
        return "$server/signage?platform=$p"
    }
    private fun setup() { loadedOk = false; web.settings.cacheMode = WebSettings.LOAD_DEFAULT; web.loadUrl("file:///android_asset/setup.html") }

    override fun onResume() { super.onResume(); immersive() }
    override fun onWindowFocusChanged(hasFocus: Boolean) { super.onWindowFocusChanged(hasFocus); if (hasFocus) immersive() }
    @Deprecated("Back does nothing on a signage screen")
    override fun onBackPressed() { }

    override fun dispatchKeyEvent(event: KeyEvent): Boolean {
        if (event.action == KeyEvent.ACTION_UP && (event.keyCode == KeyEvent.KEYCODE_MENU || event.keyCode == KeyEvent.KEYCODE_SETTINGS)) { setup(); return true }
        return super.dispatchKeyEvent(event)
    }
    override fun dispatchTouchEvent(ev: MotionEvent): Boolean {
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
            val u = normal(a.trim()); prefs.edit().putString("server", u).apply(); server = u
            main.post { loadedOk = false; web.settings.cacheMode = WebSettings.LOAD_DEFAULT; web.loadUrl(playerUrl()) }
        }
        @JavascriptInterface fun back() { if (server != null) main.post { web.loadUrl(playerUrl()) } }
        @JavascriptInterface fun info(): String = JSONObject()
            .put("app", try { packageManager.getPackageInfo(packageName, 0).versionName ?: "" } catch (_: Exception) { "" })
            .put("device", "${Build.MANUFACTURER} ${Build.MODEL}".trim())
            .put("os", "Android ${Build.VERSION.RELEASE}").toString()
        @JavascriptInterface fun paired(key: String) { prefs.edit().putString("key", key).apply() }
    }
}

class BootReceiver : BroadcastReceiver() {
    override fun onReceive(context: Context, intent: Intent) {
        try { context.startActivity(Intent(context, MainActivity::class.java).addFlags(Intent.FLAG_ACTIVITY_NEW_TASK)) } catch (_: Exception) { }
    }
}

/** Device admin, only for the optional full kiosk (device owner, set once with adb). */
class Admin : DeviceAdminReceiver()
