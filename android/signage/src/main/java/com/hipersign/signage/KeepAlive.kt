package com.hipersign.signage

import android.app.ActivityManager
import android.app.AlarmManager
import android.app.Notification
import android.app.NotificationChannel
import android.app.NotificationManager
import android.app.PendingIntent
import android.app.Service
import android.content.BroadcastReceiver
import android.content.Context
import android.content.Intent
import android.os.Build
import android.os.Handler
import android.os.IBinder
import android.os.Looper
import android.os.SystemClock
import org.json.JSONArray
import java.text.SimpleDateFormat
import java.util.Date
import java.util.Locale

/**
 * 18 Dec 2026 (Adipoly's notes of 17 Dec, priority): the player must stay on screen. After a power cut, a network cut,
 * a crash, Android closing it for memory, or someone closing it, it comes back by itself within about a minute, except
 * while someone is in the setup page (it waits until setup has had no touch for 5 minutes). And the screen's log says
 * when and why it stopped.
 *
 * Parts: a foreground service (Android does not close it for memory, and it checks every 20 s), an alarm every minute
 * (brings the process back if it was killed), a heartbeat (how long the screen was dark), Android's own record of why
 * the app last ended (Android 11+), and a handler for crashes. Lines for the log wait in "plog" until the player page
 * takes them (takeLog) and sends them to the controller with the rest of the screen's log.
 *
 * Limit: "Force stop" in Android's Settings cancels the app's alarms; Android then lets nothing bring it back until the
 * box restarts, except when the player is the box's home app or device owner (the setup page offers both).
 */
object Life {
    @Volatile var visible = false
    @Volatile var setupOpen = false
    @Volatile var lastTouch = 0L
    @Volatile var hiddenSince = 0L
    /** 19 Dec 2026: when the page last said it was alive (0: this page does not say), and the activity to repair. */
    @Volatile var aliveAt = 0L
    @Volatile var act: java.lang.ref.WeakReference<MainActivity>? = null
    private val heals = ArrayDeque<Long>()
    const val FROZEN_MS = 120_000L

    /** 19 Dec 2026: the page is on screen but has not said it is alive for 2 minutes (frozen, or stuck on start). */
    fun pageFrozen(c: Context): Boolean {
        val a = aliveAt; if (a == 0L || !visible || setupOpen) return false
        if (System.currentTimeMillis() - prefs(c).getLong("updating", 0) < 3 * 60_000L) return false
        return System.currentTimeMillis() - a > FROZEN_MS
    }
    /** A new page engine; after three in 30 minutes, the whole app starts again (a fresh process). */
    fun heal(c: Context) {
        val now = System.currentTimeMillis(); val secs = (now - aliveAt) / 1000
        synchronized(heals) { heals.addLast(now); while (heals.isNotEmpty() && now - heals.first() > 30 * 60_000L) heals.removeFirst() }
        aliveAt = now
        val a = act?.get()
        if (a != null && heals.size < 3) { Handler(Looper.getMainLooper()).post { a.recreateWeb("Watchdog: the player page stopped answering for $secs s (frozen). A new page engine was started") }; return }
        log(c, "Watchdog ${at(now)}: the player page stopped answering again (${heals.size} times in 30 min). The whole app was started again")
        synchronized(heals) { heals.clear() }
        val pi = PendingIntent.getActivity(c, 1, Intent(c, MainActivity::class.java).addFlags(Intent.FLAG_ACTIVITY_NEW_TASK), PendingIntent.FLAG_IMMUTABLE or PendingIntent.FLAG_CANCEL_CURRENT)
        (c.getSystemService(Context.ALARM_SERVICE) as AlarmManager).set(AlarmManager.RTC, now + 1500, pi)
        Handler(Looper.getMainLooper()).postDelayed({ a?.finishAffinity(); Runtime.getRuntime().exit(0) }, 300)
    }
    const val SETUP_IDLE_MS = 5 * 60_000L   // 18 Dec 2026: 5 minutes (was 10)
    private val fmt get() = SimpleDateFormat("yyyy-MM-dd HH:mm:ss", Locale.US)
    fun at(ms: Long): String = fmt.format(Date(ms))
    fun prefs(c: Context) = c.getSharedPreferences("signage", Context.MODE_PRIVATE)

    /** A line for the screen's log, sent with the next report. */
    @Synchronized fun log(c: Context, line: String) {
        val p = prefs(c); val a = try { JSONArray(p.getString("plog", "[]")) } catch (_: Exception) { JSONArray() }
        a.put(line); while (a.length() > 50) a.remove(0)
        p.edit().putString("plog", a.toString()).apply()
    }
    @Synchronized fun take(c: Context): String { val p = prefs(c); val s = p.getString("plog", "[]") ?: "[]"; p.edit().putString("plog", "[]").apply(); return s }

    /** Seconds the player may be off screen before it is brought back (0 = never). Set from the console; 60 by default. */
    fun watchSec(c: Context): Int = prefs(c).getInt("watchSec", 60)

    /** Whether the player should be brought to the front now. */
    fun shouldComeBack(c: Context): Boolean {
        val w = watchSec(c); if (w <= 0) return false
        val p = prefs(c); if (p.getString("server", null) == null && p.getString("mode", "") != "usb") return false   // not set up yet
        if (System.currentTimeMillis() - p.getLong("updating", 0) < 3 * 60_000L) return false                      // an app update is under way
        if (visible) return false
        if (setupOpen && System.currentTimeMillis() - lastTouch < SETUP_IDLE_MS) return false
        val since = if (hiddenSince > 0) hiddenSince else 0L
        return since == 0L || System.currentTimeMillis() - since >= w * 1000L
    }

    fun beat(c: Context) { prefs(c).edit().putLong("beat", System.currentTimeMillis()).apply() }

    /** On start: what happened since the player last ran. Android 11+ says why the app ended; the heartbeat says how
     *  long the screen was dark; the boot time tells a power cut or restart of the box from a stop of the app. */
    fun recordStart(c: Context) {
        val p = prefs(c); val now = System.currentTimeMillis(); val beat = p.getLong("beat", 0)
        val boot = now - SystemClock.elapsedRealtime()
        val am = c.getSystemService(Context.ACTIVITY_SERVICE) as ActivityManager
        val lines = mutableListOf<String>()
        if (Build.VERSION.SDK_INT >= 30) try {
            val seen = p.getLong("exitSeen", 0); var newest = seen
            for (e in am.getHistoricalProcessExitReasons(c.packageName, 0, 8).sortedBy { it.timestamp }) {
                if (e.timestamp <= seen) continue
                newest = maxOf(newest, e.timestamp)
                val why = when (e.reason) {
                    android.app.ApplicationExitInfo.REASON_CRASH -> "the app crashed"
                    android.app.ApplicationExitInfo.REASON_CRASH_NATIVE -> "the app crashed (native code, often the video or web engine)"
                    android.app.ApplicationExitInfo.REASON_ANR -> "the app stopped answering (Android closed it)"
                    android.app.ApplicationExitInfo.REASON_LOW_MEMORY -> "Android closed it for lack of memory"
                    android.app.ApplicationExitInfo.REASON_USER_REQUESTED -> "someone closed it (Force stop or cleared from recent apps)"
                    android.app.ApplicationExitInfo.REASON_USER_STOPPED -> "someone stopped it"
                    android.app.ApplicationExitInfo.REASON_EXIT_SELF -> "the player closed itself (restart, update or Exit)"
                    android.app.ApplicationExitInfo.REASON_SIGNALED -> "Android ended it (signal ${e.status})"
                    android.app.ApplicationExitInfo.REASON_EXCESSIVE_RESOURCE_USAGE -> "Android closed it for using too much power or memory"
                    android.app.ApplicationExitInfo.REASON_DEPENDENCY_DIED -> "a part it needs stopped (e.g. Android System WebView was updated)"
                    android.app.ApplicationExitInfo.REASON_PERMISSION_CHANGE -> "a permission was changed"
                    android.app.ApplicationExitInfo.REASON_INITIALIZATION_FAILURE -> "it failed to start"
                    else -> if (Build.VERSION.SDK_INT >= 33 && e.reason == android.app.ApplicationExitInfo.REASON_PACKAGE_UPDATED) "the app was updated" else "reason ${e.reason}"
                }
                val desc = (e.description ?: "").take(160).replace('\n', ' ')
                val mem = if (e.pss > 0) ", it used ${e.pss / 1024} MB" else ""
                lines.add("Player stopped ${at(e.timestamp)}: $why${if (desc.isNotEmpty()) " ($desc)" else ""}$mem")
            }
            if (newest > seen) p.edit().putLong("exitSeen", newest).apply()
        } catch (_: Exception) { }
        if (beat > 0) {
            val darkMin = (now - beat) / 60000
            when {
                boot > beat -> lines.add("The box was off or restarting: last seen playing ${at(beat)}, box turned on ${at(boot)} (power cut, switched off, or restarted)")
                lines.isEmpty() && darkMin >= 2 -> lines.add("The player was not running from ${at(beat)} for $darkMin min (Android gave no reason)")
                lines.isNotEmpty() && darkMin >= 1 -> lines.add("Screen without the player for about $darkMin min")
            }
        }
        val mi = ActivityManager.MemoryInfo().also { am.getMemoryInfo(it) }
        lines.add("Box: memory free ${mi.availMem / 1048576} of ${mi.totalMem / 1048576} MB${if (mi.lowMemory) " (low)" else ""}, up ${SystemClock.elapsedRealtime() / 60000} min, ${temperature()} °C")
        lines.forEach { log(c, it) }
        beat(c)
    }

    /** Crashes are written down before the app ends, for the next start's log. */
    fun catchCrashes(c: Context) {
        val prev = Thread.getDefaultUncaughtExceptionHandler()
        Thread.setDefaultUncaughtExceptionHandler { t, e ->
            try { log(c, "Player crashed ${at(System.currentTimeMillis())}: ${e.javaClass.simpleName}: ${(e.message ?: "").take(200)} at ${e.stackTrace.take(3).joinToString(" < ")}") } catch (_: Exception) { }
            try { Alarm.schedule(c, 5_000) } catch (_: Exception) { }
            prev?.uncaughtException(t, e)
        }
    }
}

/** The alarm that brings the process back (every minute; also 5 s after a crash). */
object Alarm {
    fun schedule(c: Context, inMs: Long = 60_000) {
        val pi = PendingIntent.getBroadcast(c, 31, Intent(c, WatchdogReceiver::class.java), PendingIntent.FLAG_IMMUTABLE or PendingIntent.FLAG_UPDATE_CURRENT)
        val am = c.getSystemService(Context.ALARM_SERVICE) as AlarmManager
        val at = SystemClock.elapsedRealtime() + inMs
        if (Build.VERSION.SDK_INT >= 23) am.setAndAllowWhileIdle(AlarmManager.ELAPSED_REALTIME_WAKEUP, at, pi) else am.set(AlarmManager.ELAPSED_REALTIME_WAKEUP, at, pi)
    }
}

class WatchdogReceiver : BroadcastReceiver() {
    override fun onReceive(c: Context, intent: Intent) {
        Alarm.schedule(c)
        KeepAliveService.start(c)
        if (Life.shouldComeBack(c)) { Life.log(c, "Watchdog ${Life.at(System.currentTimeMillis())}: the player was not on screen, brought back"); comeBack(c, false) }
    }
}

/** Keeps the player's process important to Android, writes the heartbeat and checks every 20 s. */
class KeepAliveService : Service() {
    private val h = Handler(Looper.getMainLooper())
    private val tick = object : Runnable {
        override fun run() {
            Life.beat(this@KeepAliveService)
            if (Life.pageFrozen(this@KeepAliveService)) Life.heal(this@KeepAliveService)
            if (Life.shouldComeBack(this@KeepAliveService)) { Life.log(this@KeepAliveService, "Watchdog ${Life.at(System.currentTimeMillis())}: the player was not on screen, brought back"); Life.hiddenSince = 0; comeBack(this@KeepAliveService, false) }
            h.postDelayed(this, 20_000)
        }
    }
    override fun onBind(intent: Intent?): IBinder? = null
    override fun onCreate() {
        super.onCreate()
        try {
            val nm = getSystemService(Context.NOTIFICATION_SERVICE) as NotificationManager
            val n: Notification = if (Build.VERSION.SDK_INT >= 26) {
                nm.createNotificationChannel(NotificationChannel("player", "Player on screen", NotificationManager.IMPORTANCE_MIN))
                Notification.Builder(this, "player").setContentTitle("Hipersign player").setContentText("Keeps the player on screen").setSmallIcon(android.R.drawable.ic_media_play).setOngoing(true).build()
            } else @Suppress("DEPRECATION") Notification.Builder(this).setContentTitle("Hipersign player").setSmallIcon(android.R.drawable.ic_media_play).setOngoing(true).build()
            if (Build.VERSION.SDK_INT >= 34) startForeground(1, n, android.content.pm.ServiceInfo.FOREGROUND_SERVICE_TYPE_SPECIAL_USE) else startForeground(1, n)
        } catch (_: Exception) { }
        h.postDelayed(tick, 20_000)
    }
    override fun onStartCommand(intent: Intent?, flags: Int, startId: Int): Int = START_STICKY
    override fun onDestroy() { h.removeCallbacks(tick); super.onDestroy() }
    companion object {
        fun start(c: Context) {
            try { val i = Intent(c, KeepAliveService::class.java); if (Build.VERSION.SDK_INT >= 26) c.startForegroundService(i) else c.startService(i) } catch (_: Exception) { }
        }
    }
}
