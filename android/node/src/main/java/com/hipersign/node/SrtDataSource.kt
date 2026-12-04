@file:OptIn(UnstableApi::class)

package com.hipersign.node

import android.net.Uri
import androidx.annotation.OptIn
import androidx.media3.common.C
import androidx.media3.common.util.UnstableApi
import androidx.media3.datasource.BaseDataSource
import androidx.media3.datasource.DataSpec
import io.github.thibaultbee.srtdroid.core.enums.SockOpt
import io.github.thibaultbee.srtdroid.core.enums.Transtype
import io.github.thibaultbee.srtdroid.core.models.SrtSocket
import java.io.IOException
import kotlin.math.min

/**
 * Reads the controller's MPEG-TS stream over SRT (caller, live mode, AES with the node's passphrase) for ExoPlayer.
 * SRT hands each packet over at its send time + the latency, so the displays of one wall stay in step.
 */
class SrtDataSource(private val pass: String, private val latencyMs: Int) : BaseDataSource(true) {
    private var socket: SrtSocket? = null
    private var uri: Uri? = null
    private val packet = ByteArray(1500)
    private var pos = 0
    private var len = 0

    override fun open(dataSpec: DataSpec): Long {
        uri = dataSpec.uri
        transferInitializing(dataSpec)
        val host = dataSpec.uri.host ?: throw IOException("No controller address")
        val port = dataSpec.uri.port
        val s = SrtSocket()
        try {
            s.setSockFlag(SockOpt.TRANSTYPE, Transtype.LIVE)
            s.setSockFlag(SockOpt.LATENCY, latencyMs)
            s.setSockFlag(SockOpt.PAYLOADSIZE, 1316)
            if (pass.isNotEmpty()) {
                s.setSockFlag(SockOpt.PASSPHRASE, pass)
                s.setSockFlag(SockOpt.PBKEYLEN, 16)
            }
            s.setSockFlag(SockOpt.CONNTIMEO, 5000)
            s.setSockFlag(SockOpt.RCVTIMEO, 5000)   // a stream that stops is an error, so the player tries again
            s.connect(host, port)
        } catch (e: Exception) {
            try { s.close() } catch (_: Exception) { }
            throw IOException("Cannot connect to $host:$port: ${e.message}", e)
        }
        socket = s
        pos = 0; len = 0
        transferStarted(dataSpec)
        return C.LENGTH_UNSET.toLong()
    }

    override fun read(buffer: ByteArray, offset: Int, length: Int): Int {
        if (length == 0) return 0
        val s = socket ?: throw IOException("Not connected")
        if (pos >= len) {
            // In live mode each recv returns one whole packet (up to 1316 bytes of MPEG-TS).
            len = try { s.recv(packet, 0, packet.size) } catch (e: Exception) { throw IOException("Stream stopped: ${e.message}", e) }
            pos = 0
        }
        val n = min(length, len - pos)
        System.arraycopy(packet, pos, buffer, offset, n)
        pos += n
        bytesTransferred(n)
        return n
    }

    override fun getUri(): Uri? = uri

    override fun close() {
        val s = socket; socket = null
        if (s != null) {
            try { s.close() } catch (_: Exception) { }
            transferEnded()
        }
        uri = null
    }
}
