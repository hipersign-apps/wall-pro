package com.hipersign.share

import android.content.Context
import android.net.Uri
import android.os.Handler
import android.os.Looper
import okhttp3.OkHttpClient
import java.security.MessageDigest
import java.security.SecureRandom
import java.security.cert.CertificateException
import java.security.cert.X509Certificate
import java.util.concurrent.TimeUnit
import javax.net.ssl.SSLContext
import javax.net.ssl.X509TrustManager

/** What the app is doing, shown on the main screen. Updated from the share service, read on the main thread. */
object ShareState {
    enum class Phase { IDLE, CONNECTING, WAITING, SHARING, ERROR }
    data class State(val phase: Phase = Phase.IDLE, val message: String = "", val certChangedHost: String? = null)

    private val main = Handler(Looper.getMainLooper())
    private val listeners = mutableListOf<(State) -> Unit>()
    @Volatile var current = State()
        private set

    fun set(phase: Phase, message: String, certChangedHost: String? = null) {
        current = State(phase, message, certChangedHost)
        main.post { listeners.toList().forEach { it(current) } }
    }
    fun listen(l: (State) -> Unit) { listeners += l; l(current) }
    fun unlisten(l: (State) -> Unit) { listeners -= l }
}

/** A room address as typed or scanned: "192.168.1.20", "192.168.1.20:8443", or the share page's URL with ?code=. */
data class RoomAddress(val host: String, val port: Int, val code: String?) {
    val hostPort get() = if (host.contains(':')) "[$host]:$port" else "$host:$port"

    companion object {
        const val SHARE_PORT = 8443

        fun parse(text: String): RoomAddress? {
            var t = text.trim()
            if (t.isEmpty()) return null
            if (!t.contains("://")) t = "https://$t"
            val u = Uri.parse(t)
            val host = u.host?.takeIf { it.isNotBlank() } ?: return null
            val port = if (u.port > 0 && u.port != 8080 && u.port != 443) u.port else SHARE_PORT
            return RoomAddress(host, port, u.getQueryParameter("code"))
        }

        /** hipersignshare://share?host=192.168.1.20:8443&code=1234 (from the room's share page) */
        fun fromLink(u: Uri): RoomAddress? {
            val h = u.getQueryParameter("host") ?: return null
            return parse(h)?.copy(code = u.getQueryParameter("code"))
        }
    }
}

/**
 * The room's sharing address uses a self-signed certificate made by the controller. The app trusts it the first
 * time (like accepting the browser warning) and remembers its fingerprint; a different certificate later is refused
 * until the person confirms it (the controller was reinstalled, or it is not the same room).
 */
class PinnedTrust(private val context: Context, private val host: String) : X509TrustManager {
    class Changed(val host: String) : CertificateException("The room's security certificate has changed")

    private val prefs get() = context.getSharedPreferences("pins", Context.MODE_PRIVATE)

    override fun checkServerTrusted(chain: Array<out X509Certificate>, authType: String?) {
        if (chain.isEmpty()) throw CertificateException("No certificate")
        val fp = fingerprint(chain[0])
        val known = prefs.getString(host, null)
        when {
            known == null -> prefs.edit().putString(host, fp).apply()
            known != fp -> throw Changed(host)
        }
    }
    override fun checkClientTrusted(chain: Array<out X509Certificate>, authType: String?) {}
    override fun getAcceptedIssuers(): Array<X509Certificate> = emptyArray()

    fun client(): OkHttpClient {
        val ssl = SSLContext.getInstance("TLS").apply { init(null, arrayOf(this@PinnedTrust), SecureRandom()) }
        return OkHttpClient.Builder()
            .sslSocketFactory(ssl.socketFactory, this)
            .hostnameVerifier { h, _ -> h.equals(host, ignoreCase = true) }   // the certificate names the PC, not its address
            .connectTimeout(8, TimeUnit.SECONDS)
            .pingInterval(15, TimeUnit.SECONDS)
            .build()
    }

    companion object {
        fun forget(context: Context, host: String) = context.getSharedPreferences("pins", Context.MODE_PRIVATE).edit().remove(host).apply()
        private fun fingerprint(c: X509Certificate) = MessageDigest.getInstance("SHA-256").digest(c.encoded).joinToString("") { "%02x".format(it) }
    }
}
