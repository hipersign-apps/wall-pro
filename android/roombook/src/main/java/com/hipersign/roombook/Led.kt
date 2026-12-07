package com.hipersign.roombook

import android.content.Context
import android.content.Intent
import android.graphics.Color
import java.io.File

/**
 * The panel's LED bar. RoomBook Panel works on any Android device: the room's colour always shows round the screen's
 * edge (drawn by the page), and an LED bar is lit as well where the panel has one the app can reach.
 *
 *  - "none": screen only.
 *  - "sysfs:<path>=<value>;<path>=<value>…" with {r} {g} {b} (0–255) and {on} (1 or 0) in the values, for panels whose
 *    maker exposes the LEDs as writable files (as in many commercial Android panels' developer kits).
 *  - "intent:<action>": a broadcast with extras color (#rrggbb), r, g, b, for panels whose maker supplies a small
 *    LED service app.
 *  - "auto": the common Linux LED class files (red/green/blue) if this app may write them; otherwise screen only.
 * The exact setting for a panel model comes from its maker's developer kit and is entered in Wall Pro (Room booking →
 * door panel → LED bar); it is not guessed.
 */
class Led(private val ctx: Context, spec: String) {
    private sealed class Mode {
        object None : Mode()
        class Files(val writes: List<Pair<String, String>>, val label: String) : Mode()
        class Broadcast(val action: String) : Mode()
    }
    private val mode: Mode = parse(spec)
    private var last = ""

    private fun parse(spec: String): Mode = when {
        spec == "none" -> Mode.None
        spec.startsWith("sysfs:") -> Mode.Files(spec.removePrefix("sysfs:").split(';').mapNotNull { p -> p.split('=', limit = 2).takeIf { it.size == 2 }?.let { it[0].trim() to it[1].trim() } }, "custom files")
        spec.startsWith("intent:") -> Mode.Broadcast(spec.removePrefix("intent:").trim())
        else -> autodetect()
    }

    private fun autodetect(): Mode {
        val sets = listOf(
            listOf("red", "green", "blue"), listOf("led_r", "led_g", "led_b"), listOf("r", "g", "b"),
            listOf("led-red", "led-green", "led-blue"), listOf("red_led", "green_led", "blue_led"))
        for (s in sets) {
            val files = s.map { File("/sys/class/leds/$it/brightness") }
            if (files.all { it.exists() && it.canWrite() })
                return Mode.Files(listOf(files[0].path to "{r}", files[1].path to "{g}", files[2].path to "{b}"), "LED files ${s.joinToString("/")}")
        }
        return Mode.None
    }

    fun describe(): String = when (val m = mode) {
        is Mode.None -> "screen only"
        is Mode.Files -> m.label
        is Mode.Broadcast -> "broadcast ${m.action}"
    }

    fun set(color: String) {
        if (color == last) return
        last = color
        val c = try { Color.parseColor(color) } catch (_: Exception) { return }
        val r = Color.red(c); val g = Color.green(c); val b = Color.blue(c)
        when (val m = mode) {
            is Mode.None -> { }
            is Mode.Files -> for ((path, v) in m.writes) try {
                File(path).writeText(v.replace("{r}", "$r").replace("{g}", "$g").replace("{b}", "$b").replace("{on}", if (r + g + b > 0) "1" else "0"))
            } catch (_: Exception) { }
            is Mode.Broadcast -> try {
                ctx.sendBroadcast(Intent(m.action).putExtra("color", color).putExtra("r", r).putExtra("g", g).putExtra("b", b))
            } catch (_: Exception) { }
        }
    }

    fun off() { set("#000000") }
}
