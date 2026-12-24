// 24 Dec 2026 (Adipoly: every feature in Arabic and Simplified Chinese): Room Connect's own words follow the language of
// Windows. Lx.T("English {0}", value) gives the Arabic or Chinese text when Windows is set to one of them, else the English.
using System.Collections.Generic;
using System.Globalization;

internal static class Lx
{
    static readonly Dictionary<string, string> AR = new()
    {
        ["Open room"] = "فتح الغرفة",
        ["Play the meeting only in the room (mute this laptop)"] = "شغّل الاجتماع في الغرفة فقط (كتم هذا الحاسوب المحمول)",
        ["Room microphone: arrives with the Hipersign audio driver (next update). Until then, your meeting app uses this laptop's microphone."] = "ميكروفون الغرفة: يصل مع برنامج تشغيل الصوت من Hipersign (التحديث القادم). حتى ذلك الحين يستخدم تطبيق الاجتماع ميكروفون هذا الحاسوب المحمول.",
        ["Room address"] = "عنوان الغرفة",
        ["Show"] = "إظهار",
        ["Quit"] = "خروج",
        ["The room at {0} shows a different security certificate than last time.\n\nThis is expected after Wall Pro was reinstalled. Otherwise, another device may be pretending to be the room.\n\nConnect anyway?"] = "الغرفة على {0} تعرض شهادة أمان مختلفة عن المرة السابقة.\n\nهذا متوقع بعد إعادة تثبيت Wall Pro. وإلا فقد يكون جهاز آخر ينتحل صفة الغرفة.\n\nهل تريد الاتصال على أي حال؟",
        ["Could not open the room at {0} ({1}). Check the address and that this laptop is on the room's network."] = "تعذر فتح الغرفة على {0} ({1}). تحقق من العنوان ومن أن هذا الحاسوب المحمول على شبكة الغرفة.",
        ["Room camera: \"Hipersign Room Camera\" is ready to choose in your meeting app"] = "كاميرا الغرفة: «Hipersign Room Camera» جاهزة للاختيار في تطبيق الاجتماع",
        ["Room camera: {0}"] = "كاميرا الغرفة: {0}",
        ["Room camera: in use by your meeting app"] = "كاميرا الغرفة: يستخدمها تطبيق الاجتماع",
        ["Draw on the room screen - Hipersign Room Connect"] = "الرسم على شاشة الغرفة - Hipersign Room Connect",
        ["The drawing page cannot be opened: {0}"] = "تعذر فتح صفحة الرسم: {0}",
        ["Use a meeting room's camera and speakers"] = "استخدم كاميرا غرفة الاجتماعات وسماعاتها",
        ["Type the room's address above, as shown on the room screen (for example <b>192.168.1.50</b>), then press <b>Open room</b> and type the room code."] = "اكتب عنوان الغرفة في الأعلى كما يظهر على شاشة الغرفة (مثلًا <b>192.168.1.50</b>)، ثم اضغط <b>فتح الغرفة</b> واكتب رمز الغرفة.",
        ["In Teams, Zoom, Meet or Webex choose the camera <b>Hipersign Room Camera</b>. Your meeting sound plays in the room."] = "في Teams أو Zoom أو Meet أو Webex اختر الكاميرا <b>Hipersign Room Camera</b>. يُشغَّل صوت الاجتماع في الغرفة.",
        ["Type the room's address first."] = "اكتب عنوان الغرفة أولًا.",
        ["Connected to {0}"] = "متصل بـ {0}",
        ["Choose \"Hipersign Room Camera\" in your meeting app. Your meeting sound plays in the room."] = "اختر «Hipersign Room Camera» في تطبيق الاجتماع. يُشغَّل صوت الاجتماع في الغرفة.",
        ["Joining {0}"] = "الانضمام إلى {0}",
        ["the meeting"] = "الاجتماع",
        ["In the meeting app choose the camera \"Hipersign Room Camera\"; the sound plays in the room."] = "في تطبيق الاجتماع اختر الكاميرا «Hipersign Room Camera»؛ ويُشغَّل الصوت في الغرفة.",
        ["Disconnect from the room and quit?\n\nChoose No to keep the room connected in the background."] = "هل تريد قطع الاتصال بالغرفة والخروج؟\n\nاختر «لا» لإبقاء الغرفة متصلة في الخلفية.",
        ["Hipersign Room Connect is already running (see the notification area)."] = "Hipersign Room Connect يعمل بالفعل (انظر منطقة الإشعارات).",
        ["The room camera needs Windows 11 (virtual cameras are not available on Windows 10)."] = "تحتاج كاميرا الغرفة إلى Windows 11 (الكاميرات الافتراضية غير متاحة في Windows 10).",
        ["The room camera is not installed. Reinstall Hipersign Room Connect."] = "كاميرا الغرفة غير مثبتة. أعد تثبيت Hipersign Room Connect.",
        ["Windows did not add the room camera ({0})."] = "لم يُضف Windows كاميرا الغرفة ({0}).",
        ["HipersignRoomCamera.dll is missing. Reinstall Hipersign Room Connect."] = "الملف HipersignRoomCamera.dll مفقود. أعد تثبيت Hipersign Room Connect.",
        ["Windows does not support virtual cameras here."] = "لا يدعم Windows الكاميرات الافتراضية هنا.",
        ["Could not capture this laptop's sound: {0}"] = "تعذر التقاط صوت هذا الحاسوب المحمول: {0}"
    };
    static readonly Dictionary<string, string> ZH = new()
    {
        ["Open room"] = "打开会议室",
        ["Play the meeting only in the room (mute this laptop)"] = "仅在会议室播放会议声音（此笔记本电脑静音）",
        ["Room microphone: arrives with the Hipersign audio driver (next update). Until then, your meeting app uses this laptop's microphone."] = "会议室麦克风：将随 Hipersign 音频驱动提供（下次更新）。在此之前，您的会议应用使用此笔记本电脑的麦克风。",
        ["Room address"] = "会议室地址",
        ["Show"] = "显示",
        ["Quit"] = "退出",
        ["The room at {0} shows a different security certificate than last time.\n\nThis is expected after Wall Pro was reinstalled. Otherwise, another device may be pretending to be the room.\n\nConnect anyway?"] = "{0} 的会议室显示的安全证书与上次不同。\n\n重新安装 Wall Pro 后出现这种情况是正常的。否则，可能有其他设备在冒充会议室。\n\n仍要连接吗？",
        ["Could not open the room at {0} ({1}). Check the address and that this laptop is on the room's network."] = "无法打开 {0} 的会议室（{1}）。请检查地址，并确认此笔记本电脑在会议室的网络中。",
        ["Room camera: \"Hipersign Room Camera\" is ready to choose in your meeting app"] = "会议室摄像头：“Hipersign Room Camera”已可在会议应用中选择",
        ["Room camera: {0}"] = "会议室摄像头：{0}",
        ["Room camera: in use by your meeting app"] = "会议室摄像头：正在被会议应用使用",
        ["Draw on the room screen - Hipersign Room Connect"] = "在会议室屏幕上绘图 - Hipersign Room Connect",
        ["The drawing page cannot be opened: {0}"] = "无法打开绘图页面：{0}",
        ["Use a meeting room's camera and speakers"] = "使用会议室的摄像头和扬声器",
        ["Type the room's address above, as shown on the room screen (for example <b>192.168.1.50</b>), then press <b>Open room</b> and type the room code."] = "在上方输入会议室屏幕上显示的地址（例如 <b>192.168.1.50</b>），然后点击<b>打开会议室</b>并输入会议室代码。",
        ["In Teams, Zoom, Meet or Webex choose the camera <b>Hipersign Room Camera</b>. Your meeting sound plays in the room."] = "在 Teams、Zoom、Meet 或 Webex 中选择摄像头 <b>Hipersign Room Camera</b>。会议声音将在会议室播放。",
        ["Type the room's address first."] = "请先输入会议室地址。",
        ["Connected to {0}"] = "已连接到 {0}",
        ["Choose \"Hipersign Room Camera\" in your meeting app. Your meeting sound plays in the room."] = "请在会议应用中选择“Hipersign Room Camera”。会议声音将在会议室播放。",
        ["Joining {0}"] = "正在加入 {0}",
        ["the meeting"] = "会议",
        ["In the meeting app choose the camera \"Hipersign Room Camera\"; the sound plays in the room."] = "在会议应用中选择摄像头“Hipersign Room Camera”；声音将在会议室播放。",
        ["Disconnect from the room and quit?\n\nChoose No to keep the room connected in the background."] = "断开与会议室的连接并退出？\n\n选择“否”可在后台保持会议室连接。",
        ["Hipersign Room Connect is already running (see the notification area)."] = "Hipersign Room Connect 已在运行（请查看通知区域）。",
        ["The room camera needs Windows 11 (virtual cameras are not available on Windows 10)."] = "会议室摄像头需要 Windows 11（Windows 10 不支持虚拟摄像头）。",
        ["The room camera is not installed. Reinstall Hipersign Room Connect."] = "未安装会议室摄像头。请重新安装 Hipersign Room Connect。",
        ["Windows did not add the room camera ({0})."] = "Windows 未添加会议室摄像头（{0}）。",
        ["HipersignRoomCamera.dll is missing. Reinstall Hipersign Room Connect."] = "缺少 HipersignRoomCamera.dll。请重新安装 Hipersign Room Connect。",
        ["Windows does not support virtual cameras here."] = "此处的 Windows 不支持虚拟摄像头。",
        ["Could not capture this laptop's sound: {0}"] = "无法采集此笔记本电脑的声音：{0}"
    };
    public static string Lang => CultureInfo.CurrentUICulture.TwoLetterISOLanguageName;
    public static bool Rtl => Lang == "ar";
    public static string T(string en, params object?[] a)
    {
        var d = Lang == "ar" ? AR : Lang == "zh" ? ZH : null;
        var s = d != null && d.TryGetValue(en, out var t) ? t : en;
        for (int i = 0; i < a.Length; i++) s = s.Replace("{" + i + "}", a[i]?.ToString() ?? "");
        return s;
    }
}
