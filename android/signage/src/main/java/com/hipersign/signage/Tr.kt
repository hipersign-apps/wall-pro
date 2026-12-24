package com.hipersign.signage

import java.util.Locale

// 24 Dec 2026 (Adipoly: every feature in Arabic and Simplified Chinese): the app's words follow the box's language.
// Tr.t("English {0}", value): the Arabic or Chinese text when the box is set to one of them, else the English.
object Tr {
    private val AR = mapOf(
        "Copying content from the USB stick…" to "جارٍ نسخ المحتوى من وحدة USB…",
        "The USB stick could not be read" to "تعذرت قراءة وحدة USB",
        "This USB stick is not signed by your Sign Pro: not played. Make a new stick from your console." to "وحدة USB هذه غير موقّعة من Sign Pro الخاص بك: لم تُشغَّل. أنشئ وحدة جديدة من وحدة التحكم.",
        "This USB stick was made by another Sign Pro: not played." to "وحدة USB هذه أنشأها Sign Pro آخر: لم تُشغَّل.",
        "This USB stick's signature is wrong: not played." to "توقيع وحدة USB هذه خاطئ: لم تُشغَّل.",
        "Files on this USB stick were added or removed after it was made: not played." to "أُضيفت ملفات إلى وحدة USB هذه أو حُذفت منها بعد إنشائها: لم تُشغَّل.",
        "This USB stick could not be checked: {0}" to "تعذر فحص وحدة USB هذه: {0}",
        "That folder has no Hipersign content (choose the hipersign-signage folder)" to "لا يحتوي هذا المجلد على محتوى Hipersign (اختر المجلد hipersign-signage)",
        "The USB stick could not be read: {0}" to "تعذرت قراءة وحدة USB: {0}",
        "Storage free: {0} MB" to "المساحة الحرة: {0} ميغابايت",
        "Storage is nearly full: remove big videos from this screen's playlists." to "التخزين ممتلئ تقريبًا: أزل مقاطع الفيديو الكبيرة من قوائم تشغيل هذه الشاشة.",
        "Type the controller's address on this page." to "اكتب عنوان وحدة التحكم في هذه الصفحة.",
        "The controller answers: {0}" to "وحدة التحكم تستجيب: {0}",
        "The controller answers but not as expected ({0}): check the address and port." to "وحدة التحكم تستجيب لكن ليس كما هو متوقع ({0}): تحقق من العنوان والمنفذ.",
        "The controller does not answer: {0}" to "وحدة التحكم لا تستجيب: {0}",
        "Check the network cable or Wi-Fi, that the controller is on, and its address and port (usually 8080)." to "تحقق من كابل الشبكة أو الواي فاي، ومن أن وحدة التحكم تعمل، ومن عنوانها ومنفذها (عادةً 8080).",
        "Nothing wrong found here. This screen's log also goes to the controller: System → Diagnose → Download the diagnose file." to "لم يُعثر على أي خلل هنا. يُرسل سجل هذه الشاشة أيضًا إلى وحدة التحكم: النظام ← التشخيص ← تنزيل ملف التشخيص.",
        "What to do:" to "ما يجب فعله:")
    private val ZH = mapOf(
        "Copying content from the USB stick…" to "正在从 U 盘复制内容…",
        "The USB stick could not be read" to "无法读取 U 盘",
        "This USB stick is not signed by your Sign Pro: not played. Make a new stick from your console." to "此 U 盘未经您的 Sign Pro 签名：不会播放。请从控制台制作新的 U 盘。",
        "This USB stick was made by another Sign Pro: not played." to "此 U 盘由另一个 Sign Pro 制作：不会播放。",
        "This USB stick's signature is wrong: not played." to "此 U 盘的签名不正确：不会播放。",
        "Files on this USB stick were added or removed after it was made: not played." to "此 U 盘制作后有文件被添加或删除：不会播放。",
        "This USB stick could not be checked: {0}" to "无法检查此 U 盘：{0}",
        "That folder has no Hipersign content (choose the hipersign-signage folder)" to "该文件夹中没有 Hipersign 内容（请选择 hipersign-signage 文件夹）",
        "The USB stick could not be read: {0}" to "无法读取 U 盘：{0}",
        "Storage free: {0} MB" to "可用存储：{0} MB",
        "Storage is nearly full: remove big videos from this screen's playlists." to "存储空间即将用完：请从此屏幕的播放列表中移除较大的视频。",
        "Type the controller's address on this page." to "请在此页面输入控制器的地址。",
        "The controller answers: {0}" to "控制器有响应：{0}",
        "The controller answers but not as expected ({0}): check the address and port." to "控制器有响应但不符合预期（{0}）：请检查地址和端口。",
        "The controller does not answer: {0}" to "控制器无响应：{0}",
        "Check the network cable or Wi-Fi, that the controller is on, and its address and port (usually 8080)." to "请检查网线或 Wi-Fi、控制器是否开机，以及其地址和端口（通常为 8080）。",
        "Nothing wrong found here. This screen's log also goes to the controller: System → Diagnose → Download the diagnose file." to "未发现问题。此屏幕的日志也会发送到控制器：系统 → 诊断 → 下载诊断文件。",
        "What to do:" to "处理方法：")
    fun t(en: String, vararg args: Any?): String {
        val l = Locale.getDefault().language
        var s = (if (l == "ar") AR[en] else if (l == "zh") ZH[en] else null) ?: en
        args.forEachIndexed { i, a -> s = s.replace("{" + i + "}", a?.toString() ?: "") }
        return s
    }
}
