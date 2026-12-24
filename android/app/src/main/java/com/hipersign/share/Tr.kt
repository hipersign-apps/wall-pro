package com.hipersign.share

import java.util.Locale

// 24 Dec 2026 (Adipoly: every feature in Arabic and Simplified Chinese): the app's words follow the phone's language.
// Tr.t("English {0}", value): the Arabic or Chinese text when the phone is set to one of them, else the English.
object Tr {
    private val AR = mapOf(
        "Sharing was cancelled." to "تم إلغاء المشاركة.",
        "That QR code is not a Hipersign room. Scan the code on the room screen." to "رمز QR هذا ليس لغرفة Hipersign. امسح الرمز الظاهر على شاشة الغرفة.",
        "Point at the QR code on the room screen" to "وجّه الكاميرا نحو رمز QR على شاشة الغرفة",
        "The new certificate will be trusted. Tap Share my screen again." to "سيتم الوثوق بالشهادة الجديدة. اضغط «شارك شاشتي» مرة أخرى.",
        "Type the address shown on the room screen" to "اكتب العنوان الظاهر على شاشة الغرفة",
        "Type the code shown on the room screen" to "اكتب الرمز الظاهر على شاشة الغرفة",
        "Allow audio recording so the sound of videos and music on your phone plays in the room." to "اسمح بتسجيل الصوت ليُشغَّل صوت الفيديو والموسيقى من هاتفك في الغرفة.",
        "Screen capture permission was not granted." to "لم يُمنح إذن التقاط الشاشة.",
        "You stopped sharing." to "لقد أوقفت المشاركة.",
        "Connecting to the room…" to "جارٍ الاتصال بالغرفة…",
        "Screen sharing was stopped on the phone." to "أُوقفت مشاركة الشاشة من الهاتف.",
        "Could not capture the screen: {0}" to "تعذر التقاط الشاشة: {0}",
        "This room's security certificate is not the one your phone saw before. If the room's controller was reinstalled, trust the new certificate and try again." to "شهادة أمان هذه الغرفة ليست التي رآها هاتفك من قبل. إذا أُعيد تثبيت وحدة تحكم الغرفة، فثق بالشهادة الجديدة وحاول مجددًا.",
        "Secure connection to the room failed: {0}" to "فشل الاتصال الآمن بالغرفة: {0}",
        "Cannot reach the room at {0}. Check the address and that your phone is on the room's Wi-Fi." to "تعذر الوصول إلى الغرفة على {0}. تحقق من العنوان ومن أن هاتفك متصل بشبكة واي فاي الغرفة.",
        "The connection to the room was lost." to "انقطع الاتصال بالغرفة.",
        "Waiting for the host to let you in…" to "بانتظار أن يسمح لك المضيف بالدخول…",
        "Waiting for screen {0}…" to "بانتظار الشاشة {0}…",
        "Sharing ended." to "انتهت المشاركة.",
        "Your screen is on the room display." to "شاشتك معروضة على شاشة الغرفة.",
        "The connection to the room screen failed. Check that your phone is on the same network as the room." to "فشل الاتصال بشاشة الغرفة. تحقق من أن هاتفك على الشبكة نفسها التي عليها الغرفة.",
        "Screen sharing" to "مشاركة الشاشة",
        "Sharing your screen" to "تتم مشاركة شاشتك",
        "Everything on your screen shows on the room display." to "كل ما على شاشتك يظهر على شاشة الغرفة.",
        "Stop sharing" to "إيقاف المشاركة",
        "Sound stays on the phone (sending it needs Android 10 or later)." to "يبقى الصوت على الهاتف (إرساله يتطلب Android 10 أو أحدث).",
        "Sound stays on the phone: allow Hipersign Share to record audio (Android Settings > Apps > Hipersign Share > Permissions > Microphone), then share again." to "يبقى الصوت على الهاتف: اسمح لـ Hipersign Share بتسجيل الصوت (إعدادات Android > التطبيقات > Hipersign Share > الأذونات > الميكروفون)، ثم شارك مجددًا.",
        "Your phone's sound plays in the room. Apps that block recording (some streaming apps) stay silent." to "صوت هاتفك يُشغَّل في الغرفة. التطبيقات التي تمنع التسجيل (بعض تطبيقات البث) تبقى صامتة.",
        "Sound is not sent: {0}" to "الصوت لا يُرسل: {0}",
        "Sound starts when something plays." to "يبدأ الصوت عند تشغيل شيء ما.",
        "Could not start the video: {0}" to "تعذر بدء الفيديو: {0}")
    private val ZH = mapOf(
        "Sharing was cancelled." to "已取消共享。",
        "That QR code is not a Hipersign room. Scan the code on the room screen." to "此二维码不是 Hipersign 会议室的。请扫描会议室屏幕上的二维码。",
        "Point at the QR code on the room screen" to "对准会议室屏幕上的二维码",
        "The new certificate will be trusted. Tap Share my screen again." to "将信任新证书。请再次点击“共享我的屏幕”。",
        "Type the address shown on the room screen" to "输入会议室屏幕上显示的地址",
        "Type the code shown on the room screen" to "输入会议室屏幕上显示的代码",
        "Allow audio recording so the sound of videos and music on your phone plays in the room." to "请允许录音，以便手机上视频和音乐的声音在会议室播放。",
        "Screen capture permission was not granted." to "未授予屏幕截取权限。",
        "You stopped sharing." to "您已停止共享。",
        "Connecting to the room…" to "正在连接会议室…",
        "Screen sharing was stopped on the phone." to "已在手机上停止屏幕共享。",
        "Could not capture the screen: {0}" to "无法截取屏幕：{0}",
        "This room's security certificate is not the one your phone saw before. If the room's controller was reinstalled, trust the new certificate and try again." to "此会议室的安全证书与您的手机之前看到的不同。如果会议室控制器已重新安装，请信任新证书后重试。",
        "Secure connection to the room failed: {0}" to "与会议室的安全连接失败：{0}",
        "Cannot reach the room at {0}. Check the address and that your phone is on the room's Wi-Fi." to "无法连接到 {0} 的会议室。请检查地址，并确认手机已连接会议室的 Wi-Fi。",
        "The connection to the room was lost." to "与会议室的连接已断开。",
        "Waiting for the host to let you in…" to "正在等待主持人允许您进入…",
        "Waiting for screen {0}…" to "正在等待屏幕 {0}…",
        "Sharing ended." to "共享已结束。",
        "Your screen is on the room display." to "您的屏幕已显示在会议室屏幕上。",
        "The connection to the room screen failed. Check that your phone is on the same network as the room." to "与会议室屏幕的连接失败。请确认手机与会议室在同一网络中。",
        "Screen sharing" to "屏幕共享",
        "Sharing your screen" to "正在共享您的屏幕",
        "Everything on your screen shows on the room display." to "您屏幕上的所有内容都会显示在会议室屏幕上。",
        "Stop sharing" to "停止共享",
        "Sound stays on the phone (sending it needs Android 10 or later)." to "声音保留在手机上（发送声音需要 Android 10 或更高版本）。",
        "Sound stays on the phone: allow Hipersign Share to record audio (Android Settings > Apps > Hipersign Share > Permissions > Microphone), then share again." to "声音保留在手机上：请允许 Hipersign Share 录音（Android 设置 > 应用 > Hipersign Share > 权限 > 麦克风），然后重新共享。",
        "Your phone's sound plays in the room. Apps that block recording (some streaming apps) stay silent." to "手机的声音会在会议室播放。阻止录音的应用（部分流媒体应用）将保持静音。",
        "Sound is not sent: {0}" to "声音未发送：{0}",
        "Sound starts when something plays." to "播放内容时声音才会开始。",
        "Could not start the video: {0}" to "无法启动视频：{0}")
    fun t(en: String, vararg args: Any?): String {
        val l = Locale.getDefault().language
        var s = (if (l == "ar") AR[en] else if (l == "zh") ZH[en] else null) ?: en
        args.forEachIndexed { i, a -> s = s.replace("{" + i + "}", a?.toString() ?: "") }
        return s
    }
}
