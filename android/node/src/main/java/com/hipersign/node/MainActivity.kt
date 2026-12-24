@file:OptIn(UnstableApi::class)

package com.hipersign.node

import android.app.Activity
import android.app.AlertDialog
import android.content.BroadcastReceiver
import android.content.Context
import android.content.Intent
import android.graphics.Color
import android.net.Uri
import android.os.Build
import android.os.Bundle
import android.os.Handler
import android.os.Looper
import android.text.InputType
import android.util.TypedValue
import android.view.Gravity
import android.view.KeyEvent
import android.view.View
import android.view.WindowManager
import android.widget.EditText
import android.widget.FrameLayout
import android.widget.LinearLayout
import android.widget.TextView
import androidx.annotation.OptIn
import androidx.media3.common.MediaItem
import androidx.media3.common.PlaybackException
import androidx.media3.common.PlaybackParameters
import androidx.media3.common.Player
import androidx.media3.common.util.UnstableApi
import androidx.media3.exoplayer.DefaultLoadControl
import androidx.media3.exoplayer.ExoPlayer
import androidx.media3.exoplayer.source.ProgressiveMediaSource
import androidx.media3.extractor.Extractor
import androidx.media3.extractor.ExtractorsFactory
import androidx.media3.extractor.ts.TsExtractor
import androidx.media3.ui.AspectRatioFrameLayout
import androidx.media3.ui.PlayerView
import okhttp3.OkHttpClient
import okhttp3.Request
import okhttp3.Response
import okhttp3.WebSocket
import okhttp3.WebSocketListener
import org.json.JSONObject
import java.security.SecureRandom
import java.util.concurrent.TimeUnit

/**
 * Hipersign Display Node for Android boxes. Pairs with a Wall Pro controller (its own id and key, a six-digit code
 * approved in the console), then plays its part of a wall full screen: H.264 in MPEG-TS over SRT, decoded by the
 * box's hardware. The same messages as the Windows Display Node app (see server/Nodes.cs).
 */
class MainActivity : Activity() {
    private val ui = Handler(Looper.getMainLooper())
    private val http = OkHttpClient.Builder().pingInterval(10, TimeUnit.SECONDS).connectTimeout(8, TimeUnit.SECONDS).build()
    private lateinit var prefs: android.content.SharedPreferences
    private lateinit var playerView: PlayerView
    private lateinit var overlay: LinearLayout
    private lateinit var title: TextView
    private lateinit var code: TextView
    private lateinit var text: TextView
    private lateinit var foot: TextView
    private var player: ExoPlayer? = null
    private var ws: WebSocket? = null
    private var wsGen = 0
    private var wait = 2L
    private var play: Play? = null
    private var lastError = ""
    private var stopped = false
    private var dialog: AlertDialog? = null

    data class Play(val host: String, val port: Int, val pass: String, val latency: Int, val label: String)

    override fun onCreate(savedInstanceState: Bundle?) {
        super.onCreate(savedInstanceState)
        window.addFlags(WindowManager.LayoutParams.FLAG_KEEP_SCREEN_ON or WindowManager.LayoutParams.FLAG_FULLSCREEN)
        prefs = getSharedPreferences("node", MODE_PRIVATE)
        if (prefs.getString("id", "").isNullOrEmpty()) {
            val r = SecureRandom()
            fun hex(n: Int) = ByteArray(n).also { r.nextBytes(it) }.joinToString("") { "%02x".format(it) }
            prefs.edit().putString("id", hex(8)).putString("key", hex(24)).apply()
        }
        takeController(intent)
        buildUi()
        hideBars()
        if (controller().isEmpty()) askController() else connect()
        ui.postDelayed(object : Runnable { override fun run() { sendState(); ui.postDelayed(this, 3000) } }, 3000)
    }

    private fun controller() = prefs.getString("controller", "") ?: ""

    // The address can also come with the start: adb shell am start -n com.hipersign.node/.MainActivity --es controller 192.168.1.20
    // (handy when setting up many boxes, or from a device manager).
    private fun takeController(i: Intent?): Boolean {
        val c = i?.getStringExtra("controller")?.trim().orEmpty()
        if (c.isEmpty() || c == controller()) return false
        prefs.edit().putString("controller", c).apply()
        return true
    }
    override fun onNewIntent(intent: Intent) { super.onNewIntent(intent); setIntent(intent); if (takeController(intent)) reconnect() }

    // ---------- screen ----------
    private fun buildUi() {
        val root = FrameLayout(this).apply { setBackgroundColor(Color.BLACK) }
        playerView = PlayerView(this).apply {
            useController = false
            resizeMode = AspectRatioFrameLayout.RESIZE_MODE_FILL
            setShutterBackgroundColor(Color.BLACK)
            keepScreenOn = true
            visibility = View.GONE
        }
        root.addView(playerView, FrameLayout.LayoutParams(-1, -1))
        fun tv(sp: Float, color: Int, bold: Boolean = false) = TextView(this).apply {
            setTextSize(TypedValue.COMPLEX_UNIT_SP, sp); setTextColor(color); gravity = Gravity.CENTER
            if (bold) setTypeface(typeface, android.graphics.Typeface.BOLD)
            setPadding(40, 10, 40, 10)
        }
        title = tv(30f, Color.WHITE, true).apply { text = getString(R.string.app_name) }
        code = tv(80f, Color.rgb(255, 200, 60), true)
        text = tv(18f, Color.rgb(220, 220, 220))
        overlay = LinearLayout(this).apply {
            orientation = LinearLayout.VERTICAL; gravity = Gravity.CENTER
            setBackgroundColor(Color.BLACK)
            addView(title); addView(code); addView(text)
        }
        root.addView(overlay, FrameLayout.LayoutParams(-1, -1))
        foot = tv(12f, Color.GRAY).apply { text = "${Build.MODEL} · Menu or long press OK: controller address" }
        root.addView(foot, FrameLayout.LayoutParams(-1, -2, Gravity.BOTTOM))
        setContentView(root)
    }

    @Suppress("DEPRECATION")
    private fun hideBars() {
        window.decorView.systemUiVisibility = (View.SYSTEM_UI_FLAG_FULLSCREEN or View.SYSTEM_UI_FLAG_HIDE_NAVIGATION or
            View.SYSTEM_UI_FLAG_IMMERSIVE_STICKY or View.SYSTEM_UI_FLAG_LAYOUT_FULLSCREEN or View.SYSTEM_UI_FLAG_LAYOUT_HIDE_NAVIGATION)
    }

    override fun onWindowFocusChanged(hasFocus: Boolean) { super.onWindowFocusChanged(hasFocus); if (hasFocus) hideBars() }

    private fun say(t: String, c: String, x: String) = ui.post {
        title.text = t; code.text = c; text.text = x
        code.visibility = if (c.isEmpty()) View.GONE else View.VISIBLE
        if (play == null) { overlay.visibility = View.VISIBLE; foot.visibility = View.VISIBLE }
    }

    private fun askController() {
        if (dialog?.isShowing == true) return
        val e = EditText(this).apply {
            setText(controller()); inputType = InputType.TYPE_CLASS_TEXT or InputType.TYPE_TEXT_VARIATION_URI
            hint = Tr.t("192.168.1.20 or 192.168.1.20:8080"); setSingleLine()
        }
        dialog = AlertDialog.Builder(this)
            .setTitle(Tr.t("Wall Pro controller"))
            .setMessage(Tr.t("Address of the Wall Pro controller that feeds this display:"))
            .setView(e)
            .setPositiveButton(Tr.t("Save")) { _, _ ->
                val v = e.text.toString().trim()
                if (v.isNotEmpty()) { prefs.edit().putString("controller", v).apply(); reconnect() }
            }
            .setNegativeButton(Tr.t("Cancel")) { _, _ -> if (controller().isEmpty()) say(getString(R.string.app_name), "", Tr.t("Press Menu (or hold OK) and type the address of the Wall Pro controller.")) }
            .create()
        dialog!!.show()
    }

    override fun onKeyDown(keyCode: Int, event: KeyEvent): Boolean {
        if (keyCode == KeyEvent.KEYCODE_MENU || keyCode == KeyEvent.KEYCODE_SETTINGS) { askController(); return true }
        if (keyCode == KeyEvent.KEYCODE_DPAD_CENTER || keyCode == KeyEvent.KEYCODE_ENTER) { event.startTracking(); return true }
        return super.onKeyDown(keyCode, event)
    }
    override fun onKeyLongPress(keyCode: Int, event: KeyEvent): Boolean {
        if (keyCode == KeyEvent.KEYCODE_DPAD_CENTER || keyCode == KeyEvent.KEYCODE_ENTER) { askController(); return true }
        return super.onKeyLongPress(keyCode, event)
    }
    @Deprecated("Back stays on the display")
    override fun onBackPressed() { /* a display node stays on its picture */ }

    // ---------- controller connection ----------
    private fun wsUrl(c: String): String {
        var s = c.trim().trimEnd('/')
        if (!s.contains("://")) s = "http://$s"
        val u = Uri.parse(s)
        val https = u.scheme == "https"
        val port = if (u.port > 0) u.port else if (https) 443 else 8080
        return "${if (https) "wss" else "ws"}://${u.host}:$port/ws/node"
    }

    private fun reconnect() { wait = 2; ws?.cancel(); ws = null; connect() }

    private fun connect() {
        if (stopped) return
        val c = controller()
        if (c.isEmpty()) { say(getString(R.string.app_name), "", Tr.t("Press Menu (or hold OK) and type the address of the Wall Pro controller.")); return }
        val url = try { wsUrl(c) } catch (e: Exception) { say("Hipersign Display Node", "", Tr.t("\"{0}\" is not an address. Press Menu to correct it.", c)); return }
        val host = Uri.parse(url).host ?: ""
        if (play == null) say(getString(R.string.app_name), "", Tr.t("Connecting to {0}…", host))
        val gen = ++wsGen
        ws = http.newWebSocket(Request.Builder().url(url).build(), object : WebSocketListener() {
            override fun onOpen(webSocket: WebSocket, response: Response) {
                wait = 2
                val dm = screenSize()
                webSocket.send(JSONObject().put("t", "hello").put("id", prefs.getString("id", "")).put("key", prefs.getString("key", ""))
                    .put("machine", "${Build.MANUFACTURER} ${Build.MODEL}".trim()).put("kind", "android")
                    .put("version", packageManager.getPackageInfo(packageName, 0).versionName ?: "")
                    .put("screenW", dm.first).put("screenH", dm.second).toString())
            }
            override fun onMessage(webSocket: WebSocket, text: String) {
                val m = try { JSONObject(text) } catch (e: Exception) { return }
                ui.post { if (gen == wsGen) onMessage(m, host) }
            }
            override fun onFailure(webSocket: WebSocket, t: Throwable, response: Response?) { lost(gen, host, t.message ?: "no answer") }
            override fun onClosed(webSocket: WebSocket, code: Int, reason: String) { lost(gen, host, reason) }
        })
    }

    private fun lost(gen: Int, host: String, why: String) = ui.post {
        if (gen != wsGen || stopped) return@post
        if (play == null) say(getString(R.string.app_name), "", Tr.t("Cannot reach the controller at {0} ({1}). Trying again…", host, why))
        val w = wait; wait = minOf(wait * 2, 15)
        ui.postDelayed({ if (gen == wsGen) connect() }, w * 1000)
    }

    @Suppress("DEPRECATION")
    private fun screenSize(): Pair<Int, Int> {
        val d = windowManager.defaultDisplay
        val m = d.mode
        val w = maxOf(m.physicalWidth, m.physicalHeight); val h = minOf(m.physicalWidth, m.physicalHeight)
        return Pair(w, h)
    }

    private fun onMessage(m: JSONObject, host: String) {
        when (m.optString("t")) {
            "pair" -> {
                stopPlay()
                val c = m.optString("code")
                say(Tr.t("Approve this display"), if (c.length == 6) c.substring(0, 3) + " " + c.substring(3) else c,
                    Tr.t("In the Wall Pro console on {0}, open Displays → Display nodes, check this code and approve {1}.", m.optString("controller", host), Build.MODEL))
            }
            "idle" -> { stopPlay(); say(m.optString("name", Tr.t("Display")), "", m.optString("text")) }
            "denied" -> { stopPlay(); say(Tr.t("Not connected"), "", Tr.t(m.optString("text", "The controller refused this display."))) }
            "play" -> startPlay(Play(host, m.optInt("port"), m.optString("pass"), m.optInt("latency", 120), m.optString("label")), m.optString("name"))
            "identify" -> identify(m.optString("name", Build.MODEL))
        }
    }

    private fun send(o: JSONObject) { ws?.send(o.toString()) }

    private fun sendState() {
        val p = player
        val vs = p?.videoSize
        send(JSONObject().put("t", "state").put("playing", p?.isPlaying == true && play != null)
            .put("fmt", if (vs != null && vs.width > 0) "${vs.width}×${vs.height}" else "")
            .put("fps", 0).put("error", if (p?.isPlaying == true) "" else lastError))
    }

    // ---------- the picture ----------
    private fun startPlay(p: Play, name: String) {
        if (p == play && player != null) return   // the same picture: nothing to do
        play = p
        say(name.ifEmpty { Tr.t("Display") }, "", Tr.t("Starting the picture…"))
        val pl = player ?: ExoPlayer.Builder(this)
            // Live: start at once and keep very little buffered, so the picture stays close to the wall.
            .setLoadControl(DefaultLoadControl.Builder().setBufferDurationsMs(200, 2000, 60, 120).setPrioritizeTimeOverSizeThresholds(true).build())
            .build().also { player = it; playerView.player = it; it.addListener(listener) }
        val src = ProgressiveMediaSource.Factory({ SrtDataSource(p.pass, p.latency) }, ExtractorsFactory { arrayOf<Extractor>(TsExtractor()) })
            .createMediaSource(MediaItem.fromUri("srt://${p.host}:${p.port}"))
        pl.setMediaSource(src)
        pl.playWhenReady = true
        pl.prepare()
    }

    private val listener = object : Player.Listener {
        override fun onIsPlayingChanged(isPlaying: Boolean) {
            if (isPlaying) { lastError = ""; overlay.visibility = View.GONE; foot.visibility = View.GONE; playerView.visibility = View.VISIBLE }
        }
        override fun onPlayerError(error: PlaybackException) {
            lastError = (error.cause?.message ?: error.message ?: "error").take(180)
            val p = play ?: return
            if (overlay.visibility == View.VISIBLE) say(title.text.toString(), "", Tr.t("Waiting for the picture… ({0})", lastError))
            ui.postDelayed({ if (play == p) player?.let { it.prepare(); it.playWhenReady = true } }, 1000)   // try again
        }
    }

    // Keep the delay small: if the buffer grows (network hiccup), play a little faster until it is back.
    private val catchUp = object : Runnable {
        override fun run() {
            player?.let { pl ->
                if (pl.isPlaying) {
                    val ahead = pl.totalBufferedDuration
                    val want = if (ahead > 400) 1.05f else 1.0f
                    if (pl.playbackParameters.speed != want) pl.playbackParameters = PlaybackParameters(want)
                }
            }
            ui.postDelayed(this, 500)
        }
    }

    private fun stopPlay() {
        play = null
        player?.let { it.stop(); it.clearMediaItems() }
        playerView.visibility = View.GONE
        overlay.visibility = View.VISIBLE; foot.visibility = View.VISIBLE
    }

    private fun identify(name: String) {
        val wasPlaying = play != null
        val keep = Triple(title.text.toString(), code.text.toString(), text.text.toString())
        title.text = name; code.text = ""; code.visibility = View.GONE; text.text = Build.MODEL
        overlay.setBackgroundColor(Color.argb(200, 0, 0, 0)); overlay.visibility = View.VISIBLE
        ui.postDelayed({
            overlay.setBackgroundColor(Color.BLACK)
            if (wasPlaying && play != null) overlay.visibility = View.GONE
            else say(keep.first, keep.second, keep.third)
        }, 10000)
    }

    override fun onStart() { super.onStart(); ui.post(catchUp) }
    override fun onStop() { super.onStop(); ui.removeCallbacks(catchUp) }
    override fun onDestroy() {
        stopped = true; wsGen++
        ws?.close(1000, "closing"); player?.release(); player = null
        super.onDestroy()
    }
}

/** Starts the display after the box boots (works when the app is the home app, or the box allows it). */
class BootReceiver : BroadcastReceiver() {
    override fun onReceive(context: Context, intent: Intent) {
        try { context.startActivity(Intent(context, MainActivity::class.java).addFlags(Intent.FLAG_ACTIVITY_NEW_TASK)) } catch (_: Exception) { }
    }
}
