package com.hipersign.share

import android.content.Context
import android.content.Intent
import android.hardware.display.DisplayManager
import android.hardware.display.VirtualDisplay
import android.media.projection.MediaProjection
import android.media.projection.MediaProjectionManager
import android.os.Handler
import android.os.Looper
import android.view.Surface
import org.webrtc.CapturerObserver
import org.webrtc.SurfaceTextureHelper
import org.webrtc.VideoCapturer
import org.webrtc.VideoFrame
import org.webrtc.VideoSink

/**
 * Screen capture for WebRTC that survives the phone turning.
 *
 * WebRTC's own ScreenCapturerAndroid changes size by releasing its VirtualDisplay and creating a new one.
 * From Android 14 a MediaProjection may create only one VirtualDisplay, so the second one stops the
 * projection and the share drops as soon as the phone turns to landscape. This capturer keeps the one
 * VirtualDisplay and resizes it. It also follows Android 14's onCapturedContentResize, which reports the
 * new shape after a rotation even when the service gets no configuration change.
 */
class ScreenCapture(
    private val permission: Intent,
    private val onStopped: () -> Unit,
    private val onContentResized: (Int, Int) -> Unit,
) : VideoCapturer, VideoSink {
    private var helper: SurfaceTextureHelper? = null
    private var observer: CapturerObserver? = null
    /** The running screen capture; also used to capture the phone's sound. */
    @Volatile var projection: MediaProjection? = null; private set
    private var display: VirtualDisplay? = null
    private var surface: Surface? = null
    private var context: Context? = null
    private var width = 0
    private var height = 0
    private var disposed = false

    private val callback = object : MediaProjection.Callback() {
        override fun onStop() { onStopped() }
        override fun onCapturedContentResize(w: Int, h: Int) { onContentResized(w, h) }
    }

    @Synchronized
    override fun initialize(helper: SurfaceTextureHelper, context: Context, observer: CapturerObserver) {
        this.helper = helper; this.context = context; this.observer = observer
    }

    @Synchronized
    override fun startCapture(w: Int, h: Int, fps: Int) {
        check(!disposed) { "capturer disposed" }
        width = w; height = h
        val mgr = context!!.getSystemService(Context.MEDIA_PROJECTION_SERVICE) as MediaProjectionManager
        val p = mgr.getMediaProjection(android.app.Activity.RESULT_OK, permission)
            ?: throw IllegalStateException(Tr.t("Screen capture permission was not granted."))
        projection = p
        p.registerCallback(callback, Handler(Looper.getMainLooper()))   // Android 14: before createVirtualDisplay
        val h2 = helper!!
        h2.setTextureSize(width, height)
        val s = Surface(h2.surfaceTexture); surface = s
        display = p.createVirtualDisplay("HipersignShare", width, height, DENSITY,
            DisplayManager.VIRTUAL_DISPLAY_FLAG_AUTO_MIRROR, s, null, null)
        observer?.onCapturerStarted(true)
        h2.startListening(this)
    }

    /** New size without a new VirtualDisplay (the projection allows only one). */
    @Synchronized
    override fun changeCaptureFormat(w: Int, h: Int, fps: Int) {
        if (disposed || (w == width && h == height)) return
        width = w; height = h
        val d = display ?: return
        val h2 = helper ?: return
        h2.handler.post {
            synchronized(this) {
                if (disposed) return@post
                h2.setTextureSize(width, height)
                d.resize(width, height, DENSITY)
            }
        }
    }

    @Synchronized
    override fun stopCapture() {
        helper?.stopListening()
        observer?.onCapturerStopped()
        try { display?.release() } catch (_: Exception) {}
        display = null
        try { surface?.release() } catch (_: Exception) {}
        surface = null
        projection?.let { p ->
            try { p.unregisterCallback(callback) } catch (_: Exception) {}
            try { p.stop() } catch (_: Exception) {}
        }
        projection = null
    }

    @Synchronized
    override fun dispose() { disposed = true }

    override fun isScreencast(): Boolean = true

    override fun onFrame(frame: VideoFrame) { observer?.onFrameCaptured(frame) }

    private companion object { const val DENSITY = 400 }
}
