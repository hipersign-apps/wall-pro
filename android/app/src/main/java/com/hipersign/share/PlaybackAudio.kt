package com.hipersign.share

import android.Manifest
import android.annotation.SuppressLint
import android.content.Context
import android.content.pm.PackageManager
import android.media.AudioAttributes
import android.media.AudioFormat
import android.media.AudioPlaybackCaptureConfiguration
import android.media.AudioRecord
import android.media.projection.MediaProjection
import android.os.Build
import android.util.Log
import org.webrtc.audio.JavaAudioDeviceModule

/**
 * Sends the phone's own sound (videos, music, games: what plays on the phone) to the room with the shared screen.
 *
 * WebRTC records from the microphone. When it starts recording, its microphone recorder is replaced by a recorder of
 * the phone's playback (Android 10 and later, through the same screen-capture permission), in the same format, so the
 * sound WebRTC sends is what the phone plays. The microphone is never sent: if the swap fails the sound is muted.
 * Apps can refuse to be captured (some streaming apps do); their sound then stays on the phone.
 */
class PlaybackAudio(private val context: Context, private val projection: () -> MediaProjection?) {
    var adm: JavaAudioDeviceModule? = null; private set
    @Volatile var problem: String? = null; private set
    /** True once the phone's playback (not the microphone) is what WebRTC sends. */
    @Volatile var sending = false; private set

    companion object {
        private const val TAG = "HipersignShare"
        fun possible(c: Context) = Build.VERSION.SDK_INT >= 29 &&
            c.checkSelfPermission(Manifest.permission.RECORD_AUDIO) == PackageManager.PERMISSION_GRANTED
    }

    fun create(): JavaAudioDeviceModule {
        val m = JavaAudioDeviceModule.builder(context)
            .setUseHardwareAcousticEchoCanceler(false)
            .setUseHardwareNoiseSuppressor(false)
            .setUseStereoInput(true)
            .setAudioRecordStateCallback(object : JavaAudioDeviceModule.AudioRecordStateCallback {
                override fun onWebRtcAudioRecordStart() { swap() }
                override fun onWebRtcAudioRecordStop() {}
            })
            .setAudioRecordErrorCallback(object : JavaAudioDeviceModule.AudioRecordErrorCallback {
                override fun onWebRtcAudioRecordInitError(e: String) { problem = e }
                override fun onWebRtcAudioRecordStartError(c: JavaAudioDeviceModule.AudioRecordStartErrorCode, e: String) { problem = e }
                override fun onWebRtcAudioRecordError(e: String) { problem = e }
            })
            .createAudioDeviceModule()
        adm = m
        return m
    }

    /** On WebRTC's recording thread, just before it starts reading. */
    @SuppressLint("MissingPermission")
    private fun swap() {
        val m = adm ?: return
        try {
            if (Build.VERSION.SDK_INT < 29) throw IllegalStateException("needs Android 10")
            val p = projection() ?: throw IllegalStateException("no screen capture")
            // WebRtcAudioRecord is package-private: reach its recorder by reflection (the app is not minified).
            val input = JavaAudioDeviceModule::class.java.getDeclaredField("audioInput").apply { isAccessible = true }.get(m)
                ?: throw IllegalStateException("no WebRTC recorder")
            val f = input.javaClass.getDeclaredField("audioRecord").apply { isAccessible = true }
            val mic = f.get(input) as AudioRecord
            val rate = mic.sampleRate; val channels = mic.channelCount
            val mask = if (channels == 2) AudioFormat.CHANNEL_IN_STEREO else AudioFormat.CHANNEL_IN_MONO
            val cfg = AudioPlaybackCaptureConfiguration.Builder(p)
                .addMatchingUsage(AudioAttributes.USAGE_MEDIA)
                .addMatchingUsage(AudioAttributes.USAGE_GAME)
                .addMatchingUsage(AudioAttributes.USAGE_UNKNOWN)
                .build()
            val min = AudioRecord.getMinBufferSize(rate, mask, AudioFormat.ENCODING_PCM_16BIT)
            val rec = AudioRecord.Builder()
                .setAudioFormat(AudioFormat.Builder().setEncoding(AudioFormat.ENCODING_PCM_16BIT).setSampleRate(rate).setChannelMask(mask).build())
                .setBufferSizeInBytes(maxOf(min * 2, rate * channels * 2 / 5))   // 200 ms
                .setAudioPlaybackCaptureConfig(cfg)
                .build()
            if (rec.state != AudioRecord.STATE_INITIALIZED) { rec.release(); throw IllegalStateException("playback capture not available") }
            rec.startRecording()
            if (rec.recordingState != AudioRecord.RECORDSTATE_RECORDING) { rec.release(); throw IllegalStateException("playback capture did not start") }
            f.set(input, rec)
            try { mic.stop() } catch (_: Exception) {}
            try { mic.release() } catch (_: Exception) {}
            problem = null; sending = true
            Log.i(TAG, "Sending the phone's sound: ${rate} Hz, $channels channel(s)")
        } catch (t: Throwable) {
            problem = t.message ?: t.toString()
            Log.w(TAG, "Phone sound not sent: $problem")
            try { m.setMicrophoneMute(true) } catch (_: Exception) {}   // never the microphone
        }
    }

    fun release() { try { adm?.release() } catch (_: Exception) {}; adm = null }
}
