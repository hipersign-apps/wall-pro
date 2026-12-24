package com.hipersign.share

import android.Manifest
import android.app.Activity
import android.content.Intent
import android.content.pm.PackageManager
import android.media.projection.MediaProjectionManager
import android.os.Build
import android.os.Bundle
import android.provider.Settings
import android.view.View
import android.widget.Button
import android.widget.EditText
import android.widget.TextView
import androidx.activity.ComponentActivity
import androidx.activity.result.contract.ActivityResultContracts

class MainActivity : ComponentActivity() {
    private lateinit var host: EditText
    private lateinit var code: EditText
    private lateinit var name: EditText
    private lateinit var share: Button
    private lateinit var stop: Button
    private lateinit var status: TextView
    private lateinit var trust: Button
    private lateinit var scan: Button
    private var pending: RoomAddress? = null

    private val prefs get() = getSharedPreferences("main", MODE_PRIVATE)

    private val askCapture = registerForActivityResult(ActivityResultContracts.StartActivityForResult()) { r ->
        val room = pending ?: return@registerForActivityResult
        if (r.resultCode != Activity.RESULT_OK || r.data == null) {
            ShareState.set(ShareState.Phase.IDLE, Tr.t("Sharing was cancelled."))
            return@registerForActivityResult
        }
        val i = Intent(this, ShareService::class.java).setAction(ShareService.ACTION_START)
            .putExtra(ShareService.EXTRA_RESULT, r.resultCode)
            .putExtra(ShareService.EXTRA_DATA, r.data)
            .putExtra(ShareService.EXTRA_HOST, room.host)
            .putExtra(ShareService.EXTRA_PORT, room.port)
            .putExtra(ShareService.EXTRA_CODE, code.text.toString().trim())
            .putExtra(ShareService.EXTRA_NAME, name.text.toString().trim().ifEmpty { Build.MODEL })
        startForegroundService(i)
    }
    private val askNotify = registerForActivityResult(ActivityResultContracts.RequestPermission()) { }
    // The room screen's QR code holds its share page (https://<room>:8443/share?code=1234): fill both in and start.
    private val scanner = registerForActivityResult(com.journeyapps.barcodescanner.ScanContract()) { r ->
        val text = r.contents ?: return@registerForActivityResult
        val u = android.net.Uri.parse(text)
        val room = (if (u.scheme == "hipersignshare") RoomAddress.fromLink(u) else RoomAddress.parse(text))
        if (room == null) { ShareState.set(ShareState.Phase.ERROR, Tr.t("That QR code is not a Hipersign room. Scan the code on the room screen.")); return@registerForActivityResult }
        host.setText(room.hostPort.removeSuffix(":${RoomAddress.SHARE_PORT}"))
        room.code?.let { code.setText(it) }
        if (!code.text.isNullOrBlank()) start() else code.requestFocus()
    }
    // Asked once, before the first share: without it the screen is shared without sound.
    private val askSound = registerForActivityResult(ActivityResultContracts.RequestPermission()) { _ ->
        prefs.edit().putBoolean("askedSound", true).apply()
        askCapture.launch(getSystemService(MediaProjectionManager::class.java).createScreenCaptureIntent())
    }

    private val onState: (ShareState.State) -> Unit = { s -> render(s) }

    override fun onCreate(savedInstanceState: Bundle?) {
        super.onCreate(savedInstanceState)
        setContentView(R.layout.activity_main)
        host = findViewById(R.id.host); code = findViewById(R.id.code); name = findViewById(R.id.name)
        share = findViewById(R.id.share); stop = findViewById(R.id.stop); status = findViewById(R.id.status); trust = findViewById(R.id.trust)

        host.setText(prefs.getString("host", ""))
        name.setText(prefs.getString("name", null) ?: deviceName())
        handleLink(intent)

        scan = findViewById(R.id.scan)
        scan.setOnClickListener {
            scanner.launch(com.journeyapps.barcodescanner.ScanOptions()
                .setDesiredBarcodeFormats(com.journeyapps.barcodescanner.ScanOptions.QR_CODE)
                .setPrompt(Tr.t("Point at the QR code on the room screen"))
                .setBeepEnabled(false).setOrientationLocked(false))
        }
        share.setOnClickListener { start() }
        stop.setOnClickListener { startService(Intent(this, ShareService::class.java).setAction(ShareService.ACTION_STOP)) }
        trust.setOnClickListener {
            ShareState.current.certChangedHost?.let { PinnedTrust.forget(this, it) }
            ShareState.set(ShareState.Phase.IDLE, Tr.t("The new certificate will be trusted. Tap Share my screen again."))
        }
        if (Build.VERSION.SDK_INT >= 33 && checkSelfPermission(Manifest.permission.POST_NOTIFICATIONS) != PackageManager.PERMISSION_GRANTED)
            askNotify.launch(Manifest.permission.POST_NOTIFICATIONS)
    }

    override fun onNewIntent(intent: Intent) {
        super.onNewIntent(intent)
        handleLink(intent)
    }

    override fun onStart() { super.onStart(); ShareState.listen(onState) }
    override fun onStop() { ShareState.unlisten(onState); super.onStop() }

    /** Opened from the room's share page (or its QR code): fill in the address and code. */
    private fun handleLink(i: Intent?) {
        val u = i?.data ?: return
        val room = RoomAddress.fromLink(u) ?: return
        host.setText(room.hostPort.removeSuffix(":${RoomAddress.SHARE_PORT}"))
        room.code?.let { code.setText(it) }
        u.getQueryParameter("name")?.let { if (it.isNotBlank()) name.setText(it) }
        (if (code.text.isNullOrBlank()) code else name).requestFocus()
        // "autostart=1": go straight to Android's "start sharing?" question (used by the automatic test).
        if (u.getQueryParameter("autostart") == "1" && !code.text.isNullOrBlank()) share.post { start() }
    }

    private fun start() {
        val room = RoomAddress.parse(host.text.toString())
        if (room == null) { host.error = Tr.t("Type the address shown on the room screen"); return }
        room.code?.let { if (code.text.isNullOrBlank()) code.setText(it) }
        if (code.text.isNullOrBlank()) { code.error = Tr.t("Type the code shown on the room screen"); return }
        prefs.edit().putString("host", host.text.toString().trim()).putString("name", name.text.toString().trim()).apply()
        pending = room
        if (Build.VERSION.SDK_INT >= 29 && checkSelfPermission(Manifest.permission.RECORD_AUDIO) != PackageManager.PERMISSION_GRANTED && !prefs.getBoolean("askedSound", false)) {
            ShareState.set(ShareState.Phase.IDLE, Tr.t("Allow audio recording so the sound of videos and music on your phone plays in the room."))
            askSound.launch(Manifest.permission.RECORD_AUDIO); return
        }
        val mpm = getSystemService(MediaProjectionManager::class.java)
        askCapture.launch(mpm.createScreenCaptureIntent())
    }

    private fun render(s: ShareState.State) {
        val busy = s.phase == ShareState.Phase.CONNECTING || s.phase == ShareState.Phase.WAITING || s.phase == ShareState.Phase.SHARING
        share.visibility = if (busy) View.GONE else View.VISIBLE
        stop.visibility = if (busy) View.VISIBLE else View.GONE
        listOf(host, code, name).forEach { it.isEnabled = !busy }
        scan.visibility = if (busy) View.GONE else View.VISIBLE
        status.visibility = if (s.message.isEmpty()) View.GONE else View.VISIBLE
        status.text = s.message
        status.setTextColor(getColor(when (s.phase) {
            ShareState.Phase.SHARING -> R.color.ok
            ShareState.Phase.ERROR -> R.color.danger
            else -> R.color.text
        }))
        trust.visibility = if (s.certChangedHost != null) View.VISIBLE else View.GONE
    }

    private fun deviceName(): String =
        (if (Build.VERSION.SDK_INT >= 25) Settings.Global.getString(contentResolver, Settings.Global.DEVICE_NAME) else null)
            ?.takeIf { it.isNotBlank() } ?: Build.MODEL
}
