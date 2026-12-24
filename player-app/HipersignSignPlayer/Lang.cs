// 24 Dec 2026 (Adipoly: every feature in Arabic and Simplified Chinese): The Sign Pro player for Windows's own words follow the language of
// Windows. Lx.T("English {0}", value) gives the Arabic or Chinese text when Windows is set to one of them, else the English.
using System.Collections.Generic;
using System.Globalization;

internal static class Lx
{
    static readonly Dictionary<string, string> AR = new()
    {
        ["Hipersign Sign Pro player"] = "مشغل Hipersign Sign Pro",
        ["Type the address of the Hipersign controller (it is shown in the console under Sign Pro → Screens → Add screen), for example 192.168.20.8:8080, or for Sign Pro Cloud yourname.signpro.hipersign.com."] = "اكتب عنوان وحدة تحكم Hipersign (يظهر في وحدة التحكم ضمن Sign Pro ← الشاشات ← إضافة شاشة)، مثلًا 192.168.20.8:8080، أو لـ Sign Pro Cloud ‏yourname.signpro.hipersign.com.",
        ["Start"] = "بدء",
        ["◀ Back to the player"] = "◀ العودة إلى المشغل",
        ["🩺 Diagnose file"] = "🩺 ملف التشخيص",
        ["Close the player"] = "إغلاق المشغل",
        ["While playing: five quick right-clicks (or five taps in the top-left corner) or Ctrl+Shift+S open this page, Ctrl+Shift+D saves a diagnose file on the Desktop, Ctrl+Shift+Q closes the player."] = "أثناء التشغيل: خمس نقرات سريعة بزر الفأرة الأيمن (أو خمس لمسات في الزاوية العلوية اليسرى) أو Ctrl+Shift+S تفتح هذه الصفحة، وCtrl+Shift+D يحفظ ملف تشخيص على سطح المكتب، وCtrl+Shift+Q يغلق المشغل.",
        ["That is not an address. Examples: 192.168.20.8:8080, or yourname.signpro.hipersign.com"] = "هذا ليس عنوانًا. أمثلة: 192.168.20.8:8080 أو yourname.signpro.hipersign.com",
        ["The player page stopped. Starting it again…"] = "توقفت صفحة المشغل. جارٍ بدئها مجددًا…",
        ["Starting…"] = "جارٍ البدء…",
        ["USB stick found: copying its content…"] = "عُثر على وحدة USB: جارٍ نسخ محتواها…",
        ["This USB stick is not signed by your Sign Pro: not played. Make a new stick from your console."] = "وحدة USB هذه غير موقّعة من Sign Pro الخاص بك: لم تُشغَّل. أنشئ وحدة جديدة من وحدة التحكم.",
        ["This USB stick was made by another Sign Pro: not played."] = "وحدة USB هذه أنشأها Sign Pro آخر: لم تُشغَّل.",
        ["This USB stick's signature is wrong: not played."] = "توقيع وحدة USB هذه خاطئ: لم تُشغَّل.",
        ["Files on this USB stick were added or removed after it was made: not played."] = "أُضيفت ملفات إلى وحدة USB هذه أو حُذفت منها بعد إنشائها: لم تُشغَّل.",
        ["Player {0} · {1}"] = "المشغل {0} · {1}",
        ["Checking {0} …"] = "جارٍ فحص {0} …",
        ["Cannot reach {0}. Check the address and the network, then try again."] = "تعذر الوصول إلى {0}. تحقق من العنوان والشبكة ثم حاول مجددًا.",
        [" or "] = " أو ",
        ["The Microsoft WebView2 Runtime is needed (it comes with Windows 11 and Microsoft Edge). Install it from Microsoft, then start the player again."] = "يلزم Microsoft WebView2 Runtime (يأتي مع Windows 11 وMicrosoft Edge). ثبّته من Microsoft ثم شغّل المشغل مجددًا.",
        ["Cannot reach the Hipersign controller at {0}.\nTrying again in a few seconds…\n\nCtrl+Shift+S to change the address"] = "تعذر الوصول إلى وحدة تحكم Hipersign على {0}.\nإعادة المحاولة خلال ثوانٍ…\n\nCtrl+Shift+S لتغيير العنوان",
        ["The USB stick could not be read: {0}"] = "تعذرت قراءة وحدة USB: {0}",
        ["The screen keeps its last content."] = "تحتفظ الشاشة بآخر محتوى لها."
    };
    static readonly Dictionary<string, string> ZH = new()
    {
        ["Hipersign Sign Pro player"] = "Hipersign Sign Pro 播放器",
        ["Type the address of the Hipersign controller (it is shown in the console under Sign Pro → Screens → Add screen), for example 192.168.20.8:8080, or for Sign Pro Cloud yourname.signpro.hipersign.com."] = "输入 Hipersign 控制器的地址（显示在控制台的 Sign Pro → 屏幕 → 添加屏幕中），例如 192.168.20.8:8080，Sign Pro 云端则为 yourname.signpro.hipersign.com。",
        ["Start"] = "开始",
        ["◀ Back to the player"] = "◀ 返回播放器",
        ["🩺 Diagnose file"] = "🩺 诊断文件",
        ["Close the player"] = "关闭播放器",
        ["While playing: five quick right-clicks (or five taps in the top-left corner) or Ctrl+Shift+S open this page, Ctrl+Shift+D saves a diagnose file on the Desktop, Ctrl+Shift+Q closes the player."] = "播放时：快速右键单击五次（或点击左上角五次）或按 Ctrl+Shift+S 打开此页面，Ctrl+Shift+D 在桌面保存诊断文件，Ctrl+Shift+Q 关闭播放器。",
        ["That is not an address. Examples: 192.168.20.8:8080, or yourname.signpro.hipersign.com"] = "这不是有效地址。示例：192.168.20.8:8080，或 yourname.signpro.hipersign.com",
        ["The player page stopped. Starting it again…"] = "播放器页面已停止。正在重新启动…",
        ["Starting…"] = "正在启动…",
        ["USB stick found: copying its content…"] = "发现 U 盘：正在复制其内容…",
        ["This USB stick is not signed by your Sign Pro: not played. Make a new stick from your console."] = "此 U 盘未经您的 Sign Pro 签名：不会播放。请从控制台制作新的 U 盘。",
        ["This USB stick was made by another Sign Pro: not played."] = "此 U 盘由另一个 Sign Pro 制作：不会播放。",
        ["This USB stick's signature is wrong: not played."] = "此 U 盘的签名不正确：不会播放。",
        ["Files on this USB stick were added or removed after it was made: not played."] = "此 U 盘制作后有文件被添加或删除：不会播放。",
        ["Player {0} · {1}"] = "播放器 {0} · {1}",
        ["Checking {0} …"] = "正在检查 {0} …",
        ["Cannot reach {0}. Check the address and the network, then try again."] = "无法连接 {0}。请检查地址和网络，然后重试。",
        [" or "] = " 或 ",
        ["The Microsoft WebView2 Runtime is needed (it comes with Windows 11 and Microsoft Edge). Install it from Microsoft, then start the player again."] = "需要 Microsoft WebView2 Runtime（Windows 11 和 Microsoft Edge 自带）。请从 Microsoft 安装后重新启动播放器。",
        ["Cannot reach the Hipersign controller at {0}.\nTrying again in a few seconds…\n\nCtrl+Shift+S to change the address"] = "无法连接 {0} 的 Hipersign 控制器。\n几秒后重试…\n\n按 Ctrl+Shift+S 更改地址",
        ["The USB stick could not be read: {0}"] = "无法读取 U 盘：{0}",
        ["The screen keeps its last content."] = "屏幕保留其最后的内容。"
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
