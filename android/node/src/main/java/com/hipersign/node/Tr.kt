package com.hipersign.node

import java.util.Locale

// 24 Dec 2026 (Adipoly: every feature in Arabic and Simplified Chinese): the app's words follow the box's language.
// Tr.t("English {0}", value): the Arabic or Chinese text when the box is set to one of them, else the English.
object Tr {
    private val AR = mapOf(
        "Wall Pro controller" to "وحدة تحكم Wall Pro",
        "Address of the Wall Pro controller that feeds this display:" to "عنوان وحدة تحكم Wall Pro التي تغذي هذه الشاشة:",
        "Save" to "حفظ",
        "Cancel" to "إلغاء",
        "192.168.1.20 or 192.168.1.20:8080" to "192.168.1.20 أو 192.168.1.20:8080",
        "Press Menu (or hold OK) and type the address of the Wall Pro controller." to "اضغط القائمة (أو اضغط مطولًا على OK) واكتب عنوان وحدة تحكم Wall Pro.",
        "\"{0}\" is not an address. Press Menu to correct it." to "«{0}» ليس عنوانًا. اضغط القائمة لتصحيحه.",
        "Connecting to {0}…" to "جارٍ الاتصال بـ {0}…",
        "Cannot reach the controller at {0} ({1}). Trying again…" to "تعذر الوصول إلى وحدة التحكم على {0} ({1}). جارٍ إعادة المحاولة…",
        "Approve this display" to "وافق على هذه الشاشة",
        "In the Wall Pro console on {0}, open Displays → Display nodes, check this code and approve {1}." to "في وحدة تحكم Wall Pro على {0}، افتح الشاشات ← عُقد العرض، وتحقق من هذا الرمز ووافق على {1}.",
        "Display" to "شاشة",
        "Not connected" to "غير متصل",
        "The controller refused this display." to "رفضت وحدة التحكم هذه الشاشة.",
        "Starting the picture…" to "جارٍ بدء الصورة…",
        "Waiting for the picture… ({0})" to "بانتظار الصورة… ({0})")
    private val ZH = mapOf(
        "Wall Pro controller" to "Wall Pro 控制器",
        "Address of the Wall Pro controller that feeds this display:" to "为此显示屏提供画面的 Wall Pro 控制器地址：",
        "Save" to "保存",
        "Cancel" to "取消",
        "192.168.1.20 or 192.168.1.20:8080" to "192.168.1.20 或 192.168.1.20:8080",
        "Press Menu (or hold OK) and type the address of the Wall Pro controller." to "按菜单键（或长按 OK）并输入 Wall Pro 控制器的地址。",
        "\"{0}\" is not an address. Press Menu to correct it." to "“{0}”不是有效地址。请按菜单键修改。",
        "Connecting to {0}…" to "正在连接 {0}…",
        "Cannot reach the controller at {0} ({1}). Trying again…" to "无法连接 {0} 的控制器（{1}）。正在重试…",
        "Approve this display" to "批准此显示屏",
        "In the Wall Pro console on {0}, open Displays → Display nodes, check this code and approve {1}." to "在 {0} 上的 Wall Pro 控制台中，打开“显示屏 → 显示节点”，核对此代码并批准 {1}。",
        "Display" to "显示屏",
        "Not connected" to "未连接",
        "The controller refused this display." to "控制器拒绝了此显示屏。",
        "Starting the picture…" to "正在启动画面…",
        "Waiting for the picture… ({0})" to "正在等待画面…（{0}）")
    fun t(en: String, vararg args: Any?): String {
        val l = Locale.getDefault().language
        var s = (if (l == "ar") AR[en] else if (l == "zh") ZH[en] else null) ?: en
        args.forEachIndexed { i, a -> s = s.replace("{" + i + "}", a?.toString() ?: "") }
        return s
    }
}
