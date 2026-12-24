// 24 Dec 2026 (Adipoly: every feature in Arabic and Simplified Chinese): The Display Node's own words follow the language of
// Windows. Lx.T("English {0}", value) gives the Arabic or Chinese text when Windows is set to one of them, else the English.
using System.Collections.Generic;
using System.Globalization;

internal static class Lx
{
    static readonly Dictionary<string, string> AR = new()
    {
        ["F2: controller address"] = "F2: عنوان وحدة التحكم",
        ["F3: diagnose"] = "F3: تشخيص",
        ["Ctrl+Shift+Q: quit"] = "Ctrl+Shift+Q: خروج",
        ["Diagnose"] = "تشخيص",
        ["Nothing wrong found here."] = "لم يُعثر على أي خلل هنا.",
        ["The diagnose file is on the Desktop:"] = "ملف التشخيص على سطح المكتب:",
        ["Send it to Hipersign support."] = "أرسله إلى دعم Hipersign.",
        ["Press F2 and type the controller's address."] = "اضغط F2 واكتب عنوان وحدة التحكم.",
        ["Press F2 and correct the address."] = "اضغط F2 وصحّح العنوان.",
        ["Use the controller's IP address instead of its name (F2)."] = "استخدم عنوان IP لوحدة التحكم بدلًا من اسمها (F2).",
        ["Check that the controller is on and on the same network."] = "تحقق من أن وحدة التحكم تعمل وعلى الشبكة نفسها.",
        ["Approve this display on the controller: Displays → Network displays, type the code shown here."] = "وافق على هذه الشاشة في وحدة التحكم: الشاشات ← شاشات الشبكة، واكتب الرمز الظاهر هنا.",
        ["Controller"] = "وحدة التحكم",
        ["Address of the Wall Pro controller (for example 192.168.1.20 or 192.168.1.20:8080):"] = "عنوان وحدة تحكم Wall Pro (مثلًا 192.168.1.20 أو 192.168.1.20:8080):",
        ["Save"] = "حفظ",
        ["Cancel"] = "إلغاء",
        ["Press F2 and type the address of the Wall Pro controller."] = "اضغط F2 واكتب عنوان وحدة تحكم Wall Pro.",
        ["\"{0}\" is not an address. Press F2 to correct it."] = "«{0}» ليس عنوانًا. اضغط F2 لتصحيحه.",
        ["Connecting to {0}…"] = "جارٍ الاتصال بـ {0}…",
        ["Cannot reach the controller at {0} ({1}). Trying again…"] = "تعذر الوصول إلى وحدة التحكم على {0} ({1}). جارٍ إعادة المحاولة…",
        ["Approve this display"] = "وافق على هذه الشاشة",
        ["In the Wall Pro console on {0}, open Display nodes, check this code and approve {1}."] = "في وحدة تحكم Wall Pro على {0}، افتح عُقد العرض، وتحقق من هذا الرمز ووافق على {1}.",
        ["Display"] = "شاشة",
        ["Not connected"] = "غير متصل",
        ["The controller refused this display."] = "رفضت وحدة التحكم هذه الشاشة.",
        ["Starting the picture…"] = "جارٍ بدء الصورة…"
    };
    static readonly Dictionary<string, string> ZH = new()
    {
        ["F2: controller address"] = "F2：控制器地址",
        ["F3: diagnose"] = "F3：诊断",
        ["Ctrl+Shift+Q: quit"] = "Ctrl+Shift+Q：退出",
        ["Diagnose"] = "诊断",
        ["Nothing wrong found here."] = "未发现问题。",
        ["The diagnose file is on the Desktop:"] = "诊断文件在桌面上：",
        ["Send it to Hipersign support."] = "请将其发送给 Hipersign 支持。",
        ["Press F2 and type the controller's address."] = "按 F2 并输入控制器的地址。",
        ["Press F2 and correct the address."] = "按 F2 并修改地址。",
        ["Use the controller's IP address instead of its name (F2)."] = "请使用控制器的 IP 地址而不是名称（F2）。",
        ["Check that the controller is on and on the same network."] = "请检查控制器是否开机并在同一网络中。",
        ["Approve this display on the controller: Displays → Network displays, type the code shown here."] = "在控制器上批准此显示屏：显示屏 → 网络显示屏，输入此处显示的代码。",
        ["Controller"] = "控制器",
        ["Address of the Wall Pro controller (for example 192.168.1.20 or 192.168.1.20:8080):"] = "Wall Pro 控制器的地址（例如 192.168.1.20 或 192.168.1.20:8080）：",
        ["Save"] = "保存",
        ["Cancel"] = "取消",
        ["Press F2 and type the address of the Wall Pro controller."] = "按 F2 并输入 Wall Pro 控制器的地址。",
        ["\"{0}\" is not an address. Press F2 to correct it."] = "“{0}”不是有效地址。请按 F2 修改。",
        ["Connecting to {0}…"] = "正在连接 {0}…",
        ["Cannot reach the controller at {0} ({1}). Trying again…"] = "无法连接 {0} 的控制器（{1}）。正在重试…",
        ["Approve this display"] = "批准此显示屏",
        ["In the Wall Pro console on {0}, open Display nodes, check this code and approve {1}."] = "在 {0} 上的 Wall Pro 控制台中打开“显示节点”，核对此代码并批准 {1}。",
        ["Display"] = "显示屏",
        ["Not connected"] = "未连接",
        ["The controller refused this display."] = "控制器拒绝了此显示屏。",
        ["Starting the picture…"] = "正在启动画面…"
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
