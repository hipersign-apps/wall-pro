package com.hipersign.signage

import android.app.Activity
import android.content.Context
import android.graphics.Bitmap
import android.graphics.Canvas
import android.media.MediaCodecInfo
import android.media.MediaCodecList
import android.net.Uri
import android.os.Build
import android.os.Handler
import android.os.Looper
import android.util.Base64
import android.view.Gravity
import android.view.PixelCopy
import android.view.SurfaceView
import android.view.View
import android.webkit.WebResourceRequest
import android.webkit.WebResourceResponse
import android.widget.FrameLayout
import androidx.annotation.OptIn
import androidx.media3.common.C
import androidx.media3.common.MediaItem
import androidx.media3.common.PlaybackException
import androidx.media3.common.Player
import androidx.media3.common.VideoSize
import androidx.media3.common.util.UnstableApi
import androidx.media3.exoplayer.DefaultLoadControl
import androidx.media3.exoplayer.DefaultRenderersFactory
import androidx.media3.exoplayer.ExoPlayer
import org.json.JSONArray
import org.json.JSONObject
import java.io.File
import java.io.FileInputStream
import java.io.InputStream
import java.io.RandomAccessFile
import java.net.HttpURLConnection
import java.net.URL
import java.security.MessageDigest
import java.security.cert.X509Certificate
import javax.net.ssl.HttpsURLConnection
import javax.net.ssl.SSLContext
import javax.net.ssl.TrustManagerFactory
import javax.net.ssl.X509TrustManager

const val VIDEO_HOST = "video.hipersign.local"

/**
 * 30 Dec 2026 (Adipoly): the app's own video player, inside the same app (a trial, switched on per screen in the console).
 * The picture is drawn by the box's video decoder on a layer of its own (a SurfaceView) behind the page; the page leaves
 * a hole for it and keeps drawing everything else on top. The page decides what plays and when; it calls nvPlay, nvQueue
 * and nvStop, and is told "first" (the first picture is up), "ended", "error" and "stats" through window.hsNv.
 * Two videos after each other run without a gap: the next one is queued while the first plays.
 */
@OptIn(UnstableApi::class)
class NativeVideo(private val act: Activity, private val root: FrameLayout, private val tell: (JSONObject) -> Unit) {
    private class Item(val key: String, val fit: String, val mute: Boolean)
    private var player: ExoPlayer? = null
    private var view: SurfaceView? = null
    private var now: Item? = null
    private var ahead = false            // the player went on to the queued video by itself; the page has not asked for it yet
    private var firstTold = false
    private var size: VideoSize? = null
    private var dropped = 0; private var shown0 = 0; private var began = 0L

    private fun ready(): ExoPlayer {
        player?.let { return it }
        val v = SurfaceView(act); view = v
        root.addView(v, 0, FrameLayout.LayoutParams(-1, -1, Gravity.CENTER))
        // Files on the box itself: a small buffer is enough, and 4K or 8K must not fill the app's memory.
        val load = DefaultLoadControl.Builder().setBufferDurationsMs(2500, 10_000, 250, 500).setTargetBufferBytes(32 * 1048576).setPrioritizeTimeOverSizeThresholds(false).build()
        val p = ExoPlayer.Builder(act, DefaultRenderersFactory(act).setEnableDecoderFallback(true)).setLoadControl(load).build(); player = p
        p.setVideoSurfaceView(v)
        p.addListener(object : Player.Listener {
            override fun onRenderedFirstFrame() { began = System.currentTimeMillis(); if (!ahead) first() }
            override fun onVideoSizeChanged(s: VideoSize) { size = s; lay() }
            override fun onMediaItemTransition(item: MediaItem?, reason: Int) {
                val it = item?.localConfiguration?.tag as? Item ?: return
                if (reason == Player.MEDIA_ITEM_TRANSITION_REASON_AUTO) {
                    val was = now; now = it; ahead = true; firstTold = false; p.volume = if (it.mute) 0f else 1f; lay()
                    stats(was, true)
                    if (p.currentMediaItemIndex > 0) p.removeMediaItems(0, p.currentMediaItemIndex)
                }
            }
            override fun onPlaybackStateChanged(s: Int) { if (s == Player.STATE_ENDED) stats(now, true) }
            override fun onPlayerError(e: PlaybackException) {
                // The video that failed can be the queued one, while the one before it is still on.
                val k = (e as? androidx.media3.exoplayer.ExoPlaybackException)?.mediaPeriodId?.let { id -> try { val t = p.currentTimeline; val i = t.getIndexOfPeriod(id.periodUid); if (i >= 0) p.getMediaItemAt(t.getPeriod(i, androidx.media3.common.Timeline.Period()).windowIndex).mediaId else null } catch (_: Exception) { null } } ?: now?.key ?: ""
                tell(JSONObject().put("ev", "error").put("key", k).put("why", "${e.errorCodeName} ${e.cause?.message ?: ""}".trim().take(200)))
            }
        })
        p.addAnalyticsListener(object : androidx.media3.exoplayer.analytics.AnalyticsListener {
            override fun onDroppedVideoFrames(t: androidx.media3.exoplayer.analytics.AnalyticsListener.EventTime, n: Int, ms: Long) { dropped += n }
        })
        return p
    }
    private fun first() { if (firstTold) return; firstTold = true; tell(JSONObject().put("ev", "first").put("key", now?.key ?: "").put("w", size?.width ?: 0).put("h", size?.height ?: 0).put("decoder", decoder())) }
    private fun decoder(): String = try { player?.videoFormat?.sampleMimeType?.substringAfter('/') ?: "" } catch (_: Exception) { "" }
    /** The dropped and shown pictures since the last video, for the console ("not smooth on this box"). */
    private fun stats(it: Item?, ended: Boolean) {
        val p = player ?: return; val c = p.videoDecoderCounters; c?.ensureUpdated(); val shown = c?.renderedOutputBufferCount ?: 0
        val n = if (shown >= shown0) shown - shown0 else shown
        tell(JSONObject().put("ev", if (ended) "ended" else "stats").put("key", it?.key ?: "").put("dropped", dropped).put("shown", n).put("ms", if (began > 0) System.currentTimeMillis() - began else 0))
        dropped = 0; shown0 = shown; began = System.currentTimeMillis()
    }
    private fun item(o: JSONObject): Pair<Item, MediaItem>? {
        val it = Item(o.optString("key"), o.optString("fit"), o.optBoolean("mute", true)); val f = Files.file(act, it.key) ?: return null
        return it to MediaItem.Builder().setUri(Uri.fromFile(f)).setMediaId(it.key).setTag(it).build()
    }
    fun play(json: String) {
        val o = JSONObject(json); val pr = item(o)
        if (pr == null) { tell(JSONObject().put("ev", "error").put("key", o.optString("key")).put("why", "the file is not on this box")); return }
        val p = ready(); val (it, mi) = pr
        if (ahead && now?.key == it.key && p.playerError == null) { ahead = false; first(); return }   // already running, without a gap
        if (now != null && p.playbackState == Player.STATE_READY && !ahead) stats(now, false)
        ahead = false; firstTold = false; now = it; p.volume = if (it.mute) 0f else 1f
        view?.visibility = View.VISIBLE
        val nx = p.nextMediaItemIndex
        if (p.playerError == null && nx != C.INDEX_UNSET && p.getMediaItemAt(nx).mediaId == it.key) { p.seekToNextMediaItem(); p.removeMediaItems(0, p.currentMediaItemIndex) }
        else { p.setMediaItem(mi); p.prepare() }
        p.playWhenReady = true; lay()
    }
    fun queue(json: String) {
        val p = player ?: return; if (now == null) return
        val nx = p.currentMediaItemIndex + 1; if (p.mediaItemCount > nx) p.removeMediaItems(nx, p.mediaItemCount)
        if (json.isNotEmpty()) item(JSONObject(json))?.let { p.addMediaItem(it.second) }
    }
    fun stop() { val p = player ?: return; if (now != null && !ahead) stats(now, false); now = null; ahead = false; p.stop(); p.clearMediaItems(); view?.visibility = View.GONE }
    fun pause(on: Boolean) { player?.playWhenReady = !on }
    fun release() { player?.release(); player = null; view?.let { root.removeView(it) }; view = null; now = null }
    val playing: String get() = now?.key ?: ""

    /** Where the picture goes: whole picture, filled (edges cut) or stretched. */
    private fun lay() {
        val v = view ?: return; val s = size; val W = root.width; val H = root.height; if (W <= 0 || H <= 0) return
        var w = W; var h = H; val fit = now?.fit ?: ""
        if (s != null && s.width > 0 && s.height > 0 && fit != "stretch") {
            val a = s.width * s.pixelWidthHeightRatio / s.height; val wide = a > W.toFloat() / H
            if (wide == (fit != "cover")) h = Math.round(W / a) else w = Math.round(H * a)
        }
        val lp = v.layoutParams as FrameLayout.LayoutParams
        if (lp.width != w || lp.height != h) { lp.width = w; lp.height = h; lp.gravity = Gravity.CENTER; v.layoutParams = lp }
    }
    /** The console's picture of the screen: the video layer first, then the page over it. */
    fun under(full: Bitmap, main: Handler, then: () -> Unit) {
        val v = view
        if (Build.VERSION.SDK_INT < 26 || v == null || now == null || v.width <= 0 || !v.holder.surface.isValid) { then(); return }
        val b = Bitmap.createBitmap(minOf(v.width, 1920), minOf(v.height, 1080), Bitmap.Config.ARGB_8888)
        try {
            PixelCopy.request(v, b, { r ->
                if (r == PixelCopy.SUCCESS) {
                    val out = Bitmap.createBitmap(full.width, full.height, Bitmap.Config.ARGB_8888); val c = Canvas(out); c.drawColor(android.graphics.Color.BLACK)
                    c.drawBitmap(b, null, android.graphics.RectF(v.left.toFloat(), v.top.toFloat(), v.right.toFloat(), v.bottom.toFloat()), android.graphics.Paint(android.graphics.Paint.FILTER_BITMAP_FLAG))
                    c.drawBitmap(full, 0f, 0f, null); Canvas(full).drawBitmap(out, 0f, 0f, null); out.recycle()
                }
                b.recycle(); then()
            }, main)
        } catch (_: Exception) { b.recycle(); then() }
    }

    /** The videos kept in the app's own storage, fetched in one go that goes on where it stopped. */
    object Files {
        private val okKey = Regex("^[A-Za-z0-9_-]{1,60}@[A-Za-z0-9_.-]{1,60}$")
        private fun dir(c: Context) = File(c.filesDir, "video").also { it.mkdirs() }
        fun file(c: Context, key: String): File? = if (okKey.matches(key)) File(dir(c), key).takeIf { it.isFile } else null
        fun list(c: Context): String = JSONArray(dir(c).listFiles()?.filter { it.isFile && okKey.matches(it.name) && !it.name.endsWith(".part") }?.map { it.name } ?: emptyList<String>()).toString()
        fun drop(c: Context, key: String) { if (okKey.matches(key)) { if (job?.key == key) job?.stop = true; File(dir(c), key).delete(); File(dir(c), "$key.part").delete() } }
        fun tidy(c: Context, keep: Set<String>) { dir(c).listFiles()?.forEach { if (it.name.endsWith(".part") && it.name.removeSuffix(".part") !in keep && job?.key != it.name.removeSuffix(".part")) it.delete() } }

        private class Job(val key: String, val size: Long) { @Volatile var got = 0L; @Volatile var state = "run"; @Volatile var why = ""; @Volatile var stop = false }
        @Volatile private var job: Job? = null
        fun state(): String { val j = job ?: return "{}"; return JSONObject().put("key", j.key).put("state", j.state).put("why", j.why).put("pct", if (j.size > 0) j.got * 100 / j.size else 0).toString() }
        fun cancel() { job?.stop = true }
        /** One file at a time. A piece that is there already is kept: a cut line or a restart goes on from it. */
        @Synchronized fun fetch(c: Context, key: String, url: String, size: Long, pin: String?): Boolean {
            if (!okKey.matches(key) || size <= 0) return false
            job?.let { if (it.state == "run") { if (it.key == key && !it.stop) return true; it.stop = true } }
            val j = Job(key, size); job = j; val part = File(dir(c), "$key.part")
            Thread {
                var bad = 0
                while (!j.stop) {
                    try {
                        if (part.length() > size) part.delete()
                        val at = part.length(); j.got = at
                        if (at < size) {
                            if (dir(c).usableSpace < size - at + 200L * 1048576) { j.why = "full"; j.state = "error"; return@Thread }
                            val h = open(url, pin); h.connectTimeout = 15_000; h.readTimeout = 30_000; h.setRequestProperty("Accept-Encoding", "identity")
                            if (at > 0) h.setRequestProperty("Range", "bytes=$at-")
                            try {
                                val code = h.responseCode
                                if (code != 200 && code != 206) { if (code in 400..499) { j.why = "HTTP $code"; j.state = "error"; return@Thread }; throw Exception("HTTP $code") }
                                if (code == 206 && h.getHeaderField("Content-Range")?.substringAfter('/')?.toLongOrNull().let { it != null && it != size }) { part.delete(); j.why = "the file changed"; j.state = "error"; return@Thread }
                                RandomAccessFile(part, "rw").use { f ->
                                    if (code == 200) f.setLength(0) else f.seek(at)
                                    j.got = f.filePointer; val buf = ByteArray(256 * 1024)
                                    h.inputStream.use { i -> while (!j.stop) { val n = i.read(buf); if (n < 0) break; f.write(buf, 0, n); j.got += n; if (j.got > at + 1048576) bad = 0 } }
                                }
                            } finally { h.disconnect() }
                        }
                        if (j.stop) break
                        if (part.length() == size) { val to = File(dir(c), key); to.delete(); if (part.renameTo(to)) j.state = "done" else { j.why = "could not be saved"; j.state = "error" }; return@Thread }
                        throw Exception("cut off")
                    } catch (e: Exception) { if (++bad >= 6) { j.why = e.message ?: "error"; j.state = "error"; return@Thread }; try { Thread.sleep(2000L * bad) } catch (_: Exception) { } }
                }
                j.why = "stopped"; j.state = "stopped"
            }.start()
            return true
        }
        /** The controller's own certificate, pinned by the page's first connection, is accepted here as well (and only it). */
        private fun open(url: String, pin: String?): HttpURLConnection {
            val h = URL(url).openConnection() as HttpURLConnection
            if (h is HttpsURLConnection && pin != null) {
                val std = TrustManagerFactory.getInstance(TrustManagerFactory.getDefaultAlgorithm()).apply { init(null as java.security.KeyStore?) }.trustManagers.first { it is X509TrustManager } as X509TrustManager
                var own = false
                val tm = object : X509TrustManager {
                    override fun checkClientTrusted(a: Array<X509Certificate>, t: String) = throw java.security.cert.CertificateException()
                    override fun getAcceptedIssuers(): Array<X509Certificate> = std.acceptedIssuers
                    override fun checkServerTrusted(a: Array<X509Certificate>, t: String) {
                        own = Base64.encodeToString(MessageDigest.getInstance("SHA-256").digest(a[0].encoded), Base64.NO_WRAP) == pin
                        if (!own) std.checkServerTrusted(a, t)
                    }
                }
                h.sslSocketFactory = SSLContext.getInstance("TLS").apply { init(null, arrayOf(tm), null) }.socketFactory
                val names = HttpsURLConnection.getDefaultHostnameVerifier(); h.setHostnameVerifier { n, s -> own || names.verify(n, s) }
            }
            return h
        }
        /** The same files for the page (a layout part, a kiosk, screens in step still play in the page). */
        fun serve(c: Context, req: WebResourceRequest): WebResourceResponse {
            val none = { code: Int, why: String -> WebResourceResponse("text/plain", "utf-8", code, why, mapOf("Access-Control-Allow-Origin" to "*"), "".byteInputStream()) }
            val f = file(c, req.url.lastPathSegment ?: "") ?: return none(404, "Not found"); val len = f.length()
            val m = Regex("bytes=(\\d+)-(\\d*)").find(req.requestHeaders.entries.firstOrNull { it.key.equals("Range", true) }?.value ?: "")
            val from = m?.groupValues?.get(1)?.toLongOrNull() ?: 0L; val to = minOf(len - 1, m?.groupValues?.get(2)?.toLongOrNull() ?: (len - 1))
            if (from > to) return none(416, "Range")
            val s = FileInputStream(f); s.channel.position(from)
            val head = mutableMapOf("Accept-Ranges" to "bytes", "Content-Length" to "${to - from + 1}", "Cache-Control" to "no-store", "Access-Control-Allow-Origin" to "*")
            if (m != null) head["Content-Range"] = "bytes $from-$to/$len"
            return WebResourceResponse("video/mp4", null, if (m != null) 206 else 200, if (m != null) "Partial Content" else "OK", head, Part(s, to - from + 1))
        }
        private class Part(val s: FileInputStream, var left: Long) : InputStream() {
            override fun read(): Int { if (left <= 0) return -1; val b = s.read(); if (b >= 0) left--; return b }
            override fun read(b: ByteArray, o: Int, l: Int): Int { if (left <= 0) return -1; val n = s.read(b, o, minOf(l.toLong(), left).toInt()); if (n > 0) left -= n; return n }
            override fun available(): Int = minOf(left, Int.MAX_VALUE.toLong()).toInt()
            override fun close() = s.close()
        }
    }

    companion object {
        /** What the box's own video chip says it plays, for the console: "H.265 4K 60 · H.264 4K 30". */
        val caps: String by lazy {
            val out = mutableListOf<String>()
            try {
                val all = MediaCodecList(MediaCodecList.REGULAR_CODECS).codecInfos.filter { !it.isEncoder }
                for ((mime, name) in listOf("video/hevc" to "H.265", "video/avc" to "H.264", "video/av01" to "AV1", "video/x-vnd.on2.vp9" to "VP9")) {
                    val hw = all.filter { c -> c.supportedTypes.any { it.equals(mime, true) } && chip(c) }.mapNotNull { try { it.getCapabilitiesForType(mime).videoCapabilities } catch (_: Exception) { null } }
                    val best = listOf(Triple(7680, 4320, "8K"), Triple(3840, 2160, "4K"), Triple(1920, 1080, "Full HD")).firstNotNullOfOrNull { (w, h, n) ->
                        listOf(60, 50, 30, 24).firstOrNull { r -> hw.any { it != null && try { it.areSizeAndRateSupported(w, h, r.toDouble()) } catch (_: Exception) { false } } }?.let { "$n $it" } }
                    if (best != null) out.add("$name $best")
                }
            } catch (_: Exception) { }
            out.joinToString(" · ")
        }
        private fun chip(c: MediaCodecInfo) = if (Build.VERSION.SDK_INT >= 29) c.isHardwareAccelerated else !c.name.lowercase().let { it.startsWith("omx.google.") || it.startsWith("c2.android.") }
        fun output(a: Activity): String = try { @Suppress("DEPRECATION") val m = a.windowManager.defaultDisplay.mode; "${m.physicalWidth}×${m.physicalHeight} ${Math.round(m.refreshRate)} Hz" } catch (_: Exception) { "" }
    }
}
