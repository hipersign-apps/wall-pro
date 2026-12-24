package com.hipersign.share

import android.app.Activity
import android.app.Notification
import android.app.NotificationChannel
import android.app.NotificationManager
import android.app.PendingIntent
import android.app.Service
import android.content.Context
import android.content.Intent
import android.content.pm.ServiceInfo
import android.content.res.Configuration
import android.os.Build
import android.os.Handler
import android.os.HandlerThread
import android.os.IBinder
import android.util.DisplayMetrics
import android.view.WindowManager
import okhttp3.Request
import okhttp3.Response
import okhttp3.WebSocket
import okhttp3.WebSocketListener
import org.json.JSONObject
import org.webrtc.DataChannel
import org.webrtc.DefaultVideoDecoderFactory
import org.webrtc.DefaultVideoEncoderFactory
import org.webrtc.EglBase
import org.webrtc.IceCandidate
import org.webrtc.MediaConstraints
import org.webrtc.MediaStream
import org.webrtc.PeerConnection
import org.webrtc.PeerConnectionFactory
import org.webrtc.RtpParameters
import org.webrtc.RtpReceiver
import org.webrtc.SdpObserver
import org.webrtc.SessionDescription
import org.webrtc.SurfaceTextureHelper
import org.webrtc.AudioSource
import org.webrtc.AudioTrack
import org.webrtc.VideoSource
import org.webrtc.VideoTrack
import java.net.URLEncoder
import javax.net.ssl.SSLHandshakeException
import kotlin.math.max
import kotlin.math.roundToInt

/**
 * Shares the phone's screen with the meeting room. It speaks the same protocol as the browser share page
 * (console/share.html): a WebSocket to wss://<room>:8443/ws/share with the code and name, then a WebRTC offer
 * to the room screen the server assigns. The host's approval, the code and Stop all work as for laptops.
 */
class ShareService : Service() {
    companion object {
        const val ACTION_START = "start"
        const val ACTION_STOP = "stop"
        const val EXTRA_RESULT = "result"
        const val EXTRA_DATA = "data"
        const val EXTRA_HOST = "host"
        const val EXTRA_PORT = "port"
        const val EXTRA_CODE = "code"
        const val EXTRA_NAME = "name"
        private const val CHANNEL = "share"
        private const val NOTE_ID = 1
        private const val MAX_SIDE = 1920
    }

    private val thread = HandlerThread("share").apply { start() }
    private val work = Handler(thread.looper)   // everything below runs on this one thread

    private var egl: EglBase? = null
    private var factory: PeerConnectionFactory? = null
    private var capturer: ScreenCapture? = null
    private var helper: SurfaceTextureHelper? = null
    private var source: VideoSource? = null
    private var track: VideoTrack? = null
    private var sound: PlaybackAudio? = null
    private var soundSource: AudioSource? = null
    private var soundTrack: AudioTrack? = null
    private var pc: PeerConnection? = null
    private var ws: WebSocket? = null
    private var host = ""
    private var ended = true
    private var lastSize = Pair(0, 0)

    override fun onBind(intent: Intent?): IBinder? = null

    override fun onStartCommand(intent: Intent?, flags: Int, startId: Int): Int {
        if (intent?.action == ACTION_STOP) { work.post { finish(ShareState.Phase.IDLE, Tr.t("You stopped sharing.")) }; return START_NOT_STICKY }
        // Android 14: the foreground service must be running before the screen capture starts.
        startAsForeground()
        val result = intent?.getIntExtra(EXTRA_RESULT, 0) ?: 0
        @Suppress("DEPRECATION")
        val data = intent?.getParcelableExtra<Intent>(EXTRA_DATA)
        if (result != Activity.RESULT_OK || data == null) { stopSelf(); return START_NOT_STICKY }
        host = intent.getStringExtra(EXTRA_HOST) ?: ""
        val port = intent.getIntExtra(EXTRA_PORT, RoomAddress.SHARE_PORT)
        val code = intent.getStringExtra(EXTRA_CODE) ?: ""
        val name = intent.getStringExtra(EXTRA_NAME) ?: Build.MODEL
        work.post { start(data, port, code, name) }
        return START_NOT_STICKY
    }

    private fun start(data: Intent, port: Int, code: String, name: String) {
        teardown()
        ended = false
        ShareState.set(ShareState.Phase.CONNECTING, Tr.t("Connecting to the room…"))
        try {
            PeerConnectionFactory.initialize(PeerConnectionFactory.InitializationOptions.builder(applicationContext).createInitializationOptions())
            val e = EglBase.create(); egl = e
            // The phone's sound goes with the screen (Android 10 and later, with the sound permission).
            val pa = if (PlaybackAudio.possible(this)) PlaybackAudio(applicationContext) { capturer?.projection } else null
            sound = pa
            factory = PeerConnectionFactory.builder()
                .setVideoEncoderFactory(DefaultVideoEncoderFactory(e.eglBaseContext, true, true))
                .setVideoDecoderFactory(DefaultVideoDecoderFactory(e.eglBaseContext))
                .apply { if (pa != null) setAudioDeviceModule(pa.create()) }
                .createPeerConnectionFactory()
            val cap = ScreenCapture(data,
                onStopped = { work.post { if (!ended) finish(ShareState.Phase.IDLE, Tr.t("Screen sharing was stopped on the phone.")) } },
                onContentResized = { cw, ch -> work.post { resizeTo(scaled(cw, ch)) } })
            capturer = cap
            helper = SurfaceTextureHelper.create("capture", e.eglBaseContext)
            val src = factory!!.createVideoSource(true); source = src
            cap.initialize(helper!!, applicationContext, src.capturerObserver)
            val (w, h) = captureSize(); lastSize = Pair(w, h)
            cap.startCapture(w, h, 30)
            track = factory!!.createVideoTrack("screen", src)
            if (pa != null) {
                // Music and film sound, not a voice call: no echo cancelling, gain control or noise filtering.
                val mc = MediaConstraints().apply {
                    for (k in listOf("googEchoCancellation", "googAutoGainControl", "googNoiseSuppression", "googHighpassFilter", "googTypingNoiseDetection"))
                        mandatory.add(MediaConstraints.KeyValuePair(k, "false"))
                }
                val asrc = factory!!.createAudioSource(mc); soundSource = asrc
                soundTrack = factory!!.createAudioTrack("sound", asrc)
            }
        } catch (t: Throwable) {
            finish(ShareState.Phase.ERROR, Tr.t("Could not capture the screen: {0}", t.message))
            return
        }

        val trust = PinnedTrust(applicationContext, host)
        val hp = if (host.contains(':')) "[$host]:$port" else "$host:$port"
        val url = "wss://$hp/ws/share?role=send&code=${enc(code)}&name=${enc(name)}"
        ws = trust.client().newWebSocket(Request.Builder().url(url).build(), object : WebSocketListener() {
            override fun onMessage(webSocket: WebSocket, text: String) { work.post { if (webSocket === ws) onSignal(text) } }
            override fun onFailure(webSocket: WebSocket, t: Throwable, response: Response?) {
                work.post {
                    if (webSocket !== ws || ended) return@post
                    val changed = generateSequence(t) { it.cause }.firstOrNull { it is PinnedTrust.Changed } as PinnedTrust.Changed?
                    when {
                        changed != null -> finish(ShareState.Phase.ERROR, Tr.t("This room's security certificate is not the one your phone saw before. If the room's controller was reinstalled, trust the new certificate and try again."), changed.host)
                        t is SSLHandshakeException -> finish(ShareState.Phase.ERROR, Tr.t("Secure connection to the room failed: {0}", t.message))
                        else -> finish(ShareState.Phase.ERROR, Tr.t("Cannot reach the room at {0}. Check the address and that your phone is on the room's Wi-Fi.", hp))
                    }
                }
            }
            override fun onClosed(webSocket: WebSocket, code: Int, reason: String) {
                work.post { if (webSocket === ws && !ended) finish(ShareState.Phase.ERROR, Tr.t("The connection to the room was lost.")) }
            }
        })
    }

    private fun onSignal(text: String) {
        val m = try { JSONObject(text) } catch (_: Exception) { return }
        when (m.optString("type")) {
            "pending" -> ShareState.set(ShareState.Phase.WAITING, Tr.t("Waiting for the host to let you in…"))
            "slot" -> ShareState.set(ShareState.Phase.WAITING, Tr.t("Waiting for screen {0}…", m.optInt("slot")))
            "ready" -> offer()
            "answer" -> pc?.setRemoteDescription(Sdp(), SessionDescription(SessionDescription.Type.ANSWER, m.getString("sdp")))
            "ice" -> m.optJSONObject("candidate")?.let { c ->
                pc?.addIceCandidate(IceCandidate(c.optString("sdpMid", "0"), c.optInt("sdpMLineIndex", 0), c.optString("candidate")))
            }
            "ended" -> finish(ShareState.Phase.IDLE, Tr.t(m.optString("reason", "Sharing ended.")))
        }
    }

    private fun offer() {
        val f = factory ?: return
        pc?.dispose()
        val cfg = PeerConnection.RTCConfiguration(emptyList()).apply {   // same network: no relay servers needed
            sdpSemantics = PeerConnection.SdpSemantics.UNIFIED_PLAN
        }
        val p = f.createPeerConnection(cfg, object : PcObserver() {
            override fun onIceCandidate(c: IceCandidate) {
                val cand = JSONObject().put("candidate", c.sdp).put("sdpMid", c.sdpMid).put("sdpMLineIndex", c.sdpMLineIndex)
                ws?.send(JSONObject().put("type", "ice").put("candidate", cand).toString())
            }
            override fun onConnectionChange(s: PeerConnection.PeerConnectionState) {
                work.post {
                    when (s) {
                        PeerConnection.PeerConnectionState.CONNECTED -> {
                            ShareState.set(ShareState.Phase.SHARING, Tr.t("Your screen is on the room display."))
                            work.postDelayed({ if (!ended) ShareState.set(ShareState.Phase.SHARING, Tr.t("Your screen is on the room display.") + " " + soundText()) }, 4000)
                        }
                        PeerConnection.PeerConnectionState.FAILED -> ShareState.set(ShareState.Phase.ERROR, Tr.t("The connection to the room screen failed. Check that your phone is on the same network as the room."))
                        else -> {}
                    }
                }
            }
        }) ?: return
        pc = p
        val sender = p.addTrack(track, listOf("screen"))
        soundTrack?.let { p.addTrack(it, listOf("screen")) }   // same stream: the wall plays it with the picture
        try {
            val params = sender.parameters
            params.degradationPreference = RtpParameters.DegradationPreference.MAINTAIN_RESOLUTION
            params.encodings.forEach { it.maxBitrateBps = 8_000_000; it.maxFramerate = 30 }
            sender.parameters = params
        } catch (_: Exception) {}
        p.createOffer(object : Sdp() {
            override fun onCreateSuccess(d: SessionDescription) {
                work.post {
                    p.setLocalDescription(object : Sdp() {
                        override fun onSetSuccess() {
                            work.post { ws?.send(JSONObject().put("type", "offer").put("sdp", p.localDescription.description).toString()) }
                        }
                    }, d)
                }
            }
        }, MediaConstraints())
    }

    // The phone turned: capture the new shape so the room screen shows it upright and sharp.
    override fun onConfigurationChanged(newConfig: Configuration) {
        super.onConfigurationChanged(newConfig)
        work.post { resizeTo(captureSize()) }
    }

    private fun resizeTo(size: Pair<Int, Int>) {
        if (ended || size.first <= 0 || size.second <= 0 || size == lastSize) return
        lastSize = size
        try { capturer?.changeCaptureFormat(size.first, size.second, 30) } catch (_: Exception) {}
    }

    private fun scaled(w0: Int, h0: Int): Pair<Int, Int> {
        var w = w0; var h = h0
        val scale = MAX_SIDE.toDouble() / max(w, h)
        if (scale < 1) { w = (w * scale).roundToInt(); h = (h * scale).roundToInt() }
        return Pair(w and 1.inv(), h and 1.inv())
    }

    private fun captureSize(): Pair<Int, Int> {
        val wm = getSystemService(Context.WINDOW_SERVICE) as WindowManager
        var w: Int; var h: Int
        if (Build.VERSION.SDK_INT >= 30) {
            val b = wm.currentWindowMetrics.bounds; w = b.width(); h = b.height()
        } else {
            val dm = DisplayMetrics()
            @Suppress("DEPRECATION") wm.defaultDisplay.getRealMetrics(dm)
            w = dm.widthPixels; h = dm.heightPixels
        }
        return scaled(w, h)
    }

    private fun finish(phase: ShareState.Phase, message: String, certHost: String? = null) {
        if (ended && phase != ShareState.Phase.ERROR) { ShareState.set(phase, message, certHost); stopSelfNow(); return }
        ended = true
        teardown()
        ShareState.set(phase, message, certHost)
        stopSelfNow()
    }

    private fun stopSelfNow() {
        if (Build.VERSION.SDK_INT >= 24) stopForeground(STOP_FOREGROUND_REMOVE) else @Suppress("DEPRECATION") stopForeground(true)
        stopSelf()
    }

    private fun teardown() {
        try { ws?.close(1000, "bye") } catch (_: Exception) {}
        ws = null
        try { pc?.dispose() } catch (_: Exception) {}
        pc = null
        try { capturer?.stopCapture() } catch (_: Exception) {}
        try { capturer?.dispose() } catch (_: Exception) {}
        capturer = null
        try { track?.dispose() } catch (_: Exception) {}
        track = null
        try { soundTrack?.dispose() } catch (_: Exception) {}
        soundTrack = null
        try { soundSource?.dispose() } catch (_: Exception) {}
        soundSource = null
        try { source?.dispose() } catch (_: Exception) {}
        source = null
        try { helper?.dispose() } catch (_: Exception) {}
        helper = null
        try { factory?.dispose() } catch (_: Exception) {}
        factory = null
        sound?.release(); sound = null
        try { egl?.release() } catch (_: Exception) {}
        egl = null
    }

    override fun onDestroy() {
        work.post { if (!ended) { ended = true; teardown() } }
        thread.quitSafely()
        super.onDestroy()
    }

    private fun startAsForeground() {
        val nm = getSystemService(NotificationManager::class.java)
        if (Build.VERSION.SDK_INT >= 26) nm.createNotificationChannel(NotificationChannel(CHANNEL, Tr.t("Screen sharing"), NotificationManager.IMPORTANCE_LOW))
        val open = PendingIntent.getActivity(this, 0, Intent(this, MainActivity::class.java), PendingIntent.FLAG_IMMUTABLE)
        val stop = PendingIntent.getService(this, 1, Intent(this, ShareService::class.java).setAction(ACTION_STOP), PendingIntent.FLAG_IMMUTABLE)
        val n: Notification = Notification.Builder(this, CHANNEL)
            .setSmallIcon(R.drawable.ic_cast)
            .setContentTitle(Tr.t("Sharing your screen"))
            .setContentText(Tr.t("Everything on your screen shows on the room display."))
            .setContentIntent(open)
            .setOngoing(true)
            .addAction(Notification.Action.Builder(null, Tr.t("Stop sharing"), stop).build())
            .build()
        // With the sound permission the service also records (the phone's playback): Android 14 wants it declared.
        val mic = Build.VERSION.SDK_INT >= 30 && PlaybackAudio.possible(this)
        if (Build.VERSION.SDK_INT >= 29) startForeground(NOTE_ID, n, ServiceInfo.FOREGROUND_SERVICE_TYPE_MEDIA_PROJECTION or (if (mic) ServiceInfo.FOREGROUND_SERVICE_TYPE_MICROPHONE else 0))
        else startForeground(NOTE_ID, n)
    }

    /** What happens to the phone's sound, in words for the person sharing. */
    private fun soundText(): String {
        val pa = sound
        return when {
            Build.VERSION.SDK_INT < 29 -> Tr.t("Sound stays on the phone (sending it needs Android 10 or later).")
            pa == null -> Tr.t("Sound stays on the phone: allow Hipersign Share to record audio (Android Settings > Apps > Hipersign Share > Permissions > Microphone), then share again.")
            pa.sending -> Tr.t("Your phone's sound plays in the room. Apps that block recording (some streaming apps) stay silent.")
            pa.problem != null -> Tr.t("Sound is not sent: {0}", pa.problem)
            else -> Tr.t("Sound starts when something plays.")
        }
    }

    private fun enc(s: String) = URLEncoder.encode(s, "UTF-8")

    private open class Sdp : SdpObserver {
        override fun onCreateSuccess(d: SessionDescription) {}
        override fun onSetSuccess() {}
        override fun onCreateFailure(e: String?) { ShareState.set(ShareState.Phase.ERROR, Tr.t("Could not start the video: {0}", e)) }
        override fun onSetFailure(e: String?) { ShareState.set(ShareState.Phase.ERROR, Tr.t("Could not start the video: {0}", e)) }
    }

    private open class PcObserver : PeerConnection.Observer {
        override fun onSignalingChange(s: PeerConnection.SignalingState) {}
        override fun onIceConnectionChange(s: PeerConnection.IceConnectionState) {}
        override fun onIceConnectionReceivingChange(b: Boolean) {}
        override fun onIceGatheringChange(s: PeerConnection.IceGatheringState) {}
        override fun onIceCandidate(c: IceCandidate) {}
        override fun onIceCandidatesRemoved(c: Array<out IceCandidate>) {}
        override fun onAddStream(s: MediaStream) {}
        override fun onRemoveStream(s: MediaStream) {}
        override fun onDataChannel(d: DataChannel) {}
        override fun onRenegotiationNeeded() {}
        override fun onAddTrack(r: RtpReceiver, s: Array<out MediaStream>) {}
    }
}
