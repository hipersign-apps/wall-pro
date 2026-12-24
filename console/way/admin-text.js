/* Hipersign Way Pro: the words of the manager. One line each: key|English|Arabic|Simplified Chinese */
(function(root){const RAW=`
venues|Venues|المواقع|场馆
screens|Kiosk screens|شاشات الأكشاك|终端屏幕
settings|Settings|الإعدادات|设置
map|Map|الخريطة|地图
places|Places|الأماكن|地点
list|Live list|القائمة المباشرة|实时列表
tours|Tours|الجولات|导览路线
kiosks|Kiosks|الأكشاك|终端
look|Look|المظهر|外观
insights|Insights|الإحصاءات|数据分析
versions|Versions|الإصدارات|版本
newv|New venue|موقع جديد|新建场馆
newvT|Start a new venue|ابدأ موقعًا جديدًا|新建场馆
newvS|Choose a ready-made building close to yours and change it, or start from an empty floor.|اختر مبنى جاهزًا قريبًا من مبناك وعدّله، أو ابدأ من طابق فارغ.|选择与您的建筑相近的模板再修改，或从空白楼层开始。
blank|Empty floor|طابق فارغ|空白楼层
blankS|Draw it, or put your own floor plan under it.|ارسمه أو ضع مخطط طابقك تحته.|自行绘制，或导入您的平面图。
fromfile|From a venue file|من ملف موقع|从场馆文件导入
sampleN|Sample names and data: replace them with your own.|أسماء وبيانات تجريبية: استبدلها ببياناتك.|示例名称与数据，请替换为您自己的。
novenues|No venues yet|لا توجد مواقع بعد|还没有场馆
novenuesS|Make your first map from one of twelve ready-made buildings, or from your own floor plan.|أنشئ أول خريطة من أحد اثني عشر مبنى جاهزًا أو من مخطط طابقك.|用十二种现成建筑之一或您自己的平面图制作第一张地图。
floorsN|Floors: {n}|الطوابق: {n}|楼层：{n}
placesN|Places: {n}|الأماكن: {n}|地点：{n}
kiosksN|Screens: {n}|الشاشات: {n}|屏幕：{n}
draft|Not published yet|لم يُنشر بعد|尚未发布
pubN|Version {n} is live|الإصدار {n} منشور|版本 {n} 已上线
pubCh|Version {n} is live, with newer changes waiting|الإصدار {n} منشور وتوجد تغييرات أحدث بانتظار النشر|版本 {n} 已上线，另有未发布的修改
publish|Publish|نشر|发布
publishT|Publish to the kiosks|النشر على الأكشاك|发布到终端
publishS|Every kiosk and phone of this venue gets the new map within seconds.|تصل الخريطة الجديدة إلى كل كشك وهاتف في هذا الموقع خلال ثوانٍ.|本场馆的所有终端和手机将在几秒内收到新地图。
note|Note for the version list (optional)|ملاحظة لقائمة الإصدارات (اختياري)|版本备注（可选）
published|Published as version {n}|نُشر بالإصدار {n}|已发布为版本 {n}
preview|Preview|معاينة|预览
previewT|Preview: how visitors will see it|معاينة: كما سيراها الزوار|预览：访客看到的效果
saved|Saved|تم الحفظ|已保存
saving|Saving…|جارٍ الحفظ…|正在保存…
unsaved|Not saved: trying again|لم يُحفظ: تُعاد المحاولة|未保存，正在重试
undo|Undo|تراجع|撤销
redo|Redo|إعادة|重做
back|Back|رجوع|返回
cancel|Cancel|إلغاء|取消
ok|OK|موافق|确定
close|Close|إغلاق|关闭
del|Delete|حذف|删除
add|Add|إضافة|添加
edit|Edit|تعديل|编辑
copy|Copy|نسخ|复制
copied|Copied|تم النسخ|已复制
search|Search|بحث|搜索
name|Name|الاسم|名称
all|All|الكل|全部
none|None|لا شيء|无
yes|Yes|نعم|是
no|No|لا|否
on|On|تشغيل|开
off|Off|إيقاف|关
more|More|المزيد|更多
download|Download|تنزيل|下载
signin|Sign in to open Way Pro|سجّل الدخول لفتح Way Pro|请登录以打开 Way Pro
signinB|Sign in|تسجيل الدخول|登录
changedT|Someone else changed this venue|عدّل شخص آخر هذا الموقع|其他人已修改此场馆
changedS|{x} saved it after you opened it. Load their version, or keep yours and replace theirs?|حفظه {x} بعد أن فتحته. هل تحمّل نسخته أم تبقي نسختك وتستبدل نسخته؟|{x} 在您打开后保存了修改。加载对方版本，还是保留您的版本并覆盖？
theirs|Load theirs|تحميل نسخته|加载对方版本
mine|Keep mine|إبقاء نسختي|保留我的
viewonly|Your role can look but not change the map.|دورك يسمح بالعرض دون تعديل الخريطة.|您的角色只能查看，不能修改地图。
t_select|Select and move|تحديد ونقل|选择与移动
t_room|Room, point by point|غرفة نقطة بنقطة|逐点画房间
t_rect|Room, as a rectangle|غرفة مستطيلة|矩形房间
t_wand|Trace a room from the plan|تتبّع غرفة من المخطط|从平面图识别房间
t_lift|Lift|مصعد|电梯
t_stairs|Stairs|درج|楼梯
t_esc|Escalator|سلم كهربائي|自动扶梯
t_ramp|Ramp|منحدر|坡道
t_kiosk|Kiosk position|موقع كشك|终端位置
t_qr|QR sticker point|نقطة ملصق QR|二维码贴点
t_obj|Object|عنصر|物件
t_wall|Wall|جدار|墙
t_block|No-walk area|منطقة ممنوعة|禁行区
t_hole|Opening in the floor|فتحة في الطابق|楼板开口
t_outline|Floor outline|حدود الطابق|楼层轮廓
t_scale|Set the scale|ضبط المقياس|设置比例
t_route|Test a route|اختبار طريق|测试路线
h_select|Click to select. Drag to move. Drag empty space to pan, scroll or pinch to zoom.|انقر للتحديد. اسحب للنقل. اسحب مساحة فارغة للتحريك، واستخدم العجلة أو إصبعين للتكبير.|单击选择，拖动移动；拖动空白处平移，滚轮或双指缩放。
h_poly|Click each corner; click the first corner, press Enter or double-click to finish. Backspace removes the last corner.|انقر كل زاوية؛ انقر الزاوية الأولى أو اضغط Enter أو انقر مرتين للإنهاء. يحذف Backspace آخر زاوية.|依次单击各角；单击第一个角、按回车或双击完成。退格键删除上一个角。
h_rect|Drag from corner to corner.|اسحب من زاوية إلى أخرى.|从一角拖到另一角。
h_wand|Click inside a room of the floor plan.|انقر داخل غرفة في مخطط الطابق.|在平面图的房间内单击。
h_line|Click the points of the wall; press Enter or double-click to finish.|انقر نقاط الجدار؛ اضغط Enter أو انقر مرتين للإنهاء.|单击墙的各点；按回车或双击完成。
h_place|Click where it stands.|انقر مكان وضعه.|单击放置位置。
h_scale|Drag along something you know the length of, such as a wall or a door.|اسحب على طول شيء تعرف طوله مثل جدار أو باب.|沿已知长度的对象（如墙或门）拖动。
h_route|Choose where to go in the panel, or click a room.|اختر الوجهة من اللوحة أو انقر غرفة.|在面板中选择目的地，或单击房间。
floor|Floor|الطابق|楼层
addfloor|Add a floor|إضافة طابق|添加楼层
fcode|Short sign (button)|رمز قصير (زر)|简称（按钮）
fname|Floor name|اسم الطابق|楼层名称
fdup|Copy this floor|نسخ هذا الطابق|复制此楼层
fup|Move up|نقل لأعلى|上移
fdown|Move down|نقل لأسفل|下移
fdel|Delete this floor|حذف هذا الطابق|删除此楼层
fdelS|Its rooms and kiosk positions are deleted too. The places stay in the directory.|تُحذف غرفه ومواقع أكشاكه أيضًا. تبقى الأماكن في الدليل.|其房间和终端位置也会删除，地点仍保留在目录中。
site|Outside the building|خارج المبنى|建筑外部
s_|Nothing|لا شيء|无
s_garden|Trees|أشجار|树木
s_cars|Car park|موقف سيارات|停车场
s_pool|Pool|مسبح|泳池
s_planes|Aircraft|طائرات|飞机
plan|Floor plan under the map|مخطط الطابق تحت الخريطة|底图平面图
planAdd|Add a floor plan|إضافة مخطط طابق|添加平面图
planS|PNG, JPG, WebP, SVG, PDF or DXF. It helps you draw and is never shown to visitors.|PNG أو JPG أو WebP أو SVG أو PDF أو DXF. يساعدك على الرسم ولا يظهر للزوار.|PNG、JPG、WebP、SVG、PDF 或 DXF。仅用于辅助绘制，访客看不到。
planOp|Strength|الوضوح|清晰度
planShow|Show the plan|إظهار المخطط|显示平面图
planDel|Remove the plan|إزالة المخطط|移除平面图
planRot|Turn 90°|تدوير 90°|旋转 90°
planMove|Move the plan by dragging|نقل المخطط بالسحب|拖动平面图
planRead|Reading the floor plan…|جارٍ قراءة المخطط…|正在读取平面图…
planBad|This file could not be read as a floor plan.|تعذرت قراءة هذا الملف كمخطط طابق.|无法将此文件读取为平面图。
planScale|Now set the scale: drag along a wall or door you know the length of.|اضبط المقياس الآن: اسحب على طول جدار أو باب تعرف طوله.|现在设置比例：沿已知长度的墙或门拖动。
planDxf|The drawing has its own scale: {w} × {h} m. Check it with one known wall.|للرسم مقياسه الخاص: {w} × {h} م. تحقق منه بجدار معروف.|图纸自带比例：{w} × {h} 米。请用一面已知的墙核对。
find|Find the rooms by itself|إيجاد الغرف تلقائيًا|自动识别房间
findS|Looks for closed rooms in the plan and draws them. Set the scale first. Check the result; furniture and thin lines can confuse it.|يبحث عن الغرف المغلقة في المخطط ويرسمها. اضبط المقياس أولًا وتحقق من النتيجة؛ قد يربكه الأثاث والخطوط الرفيعة.|在平面图中查找封闭房间并绘制。请先设置比例，并检查结果；家具和细线可能造成误判。
findDoor|Widest door gap (m)|أعرض فتحة باب (م)|最宽门洞（米）
findDark|How dark a wall is|درجة دكنة الجدار|墙体深度
findAuto|Automatic|تلقائي|自动
findGo|Find rooms|إيجاد الغرف|识别房间
found|{n} rooms found. Undo takes them away.|عُثر على {n} غرفة. يزيلها «تراجع».|找到 {n} 个房间，可撤销。
found0|No closed rooms found. Try a wider door gap or a different wall darkness.|لم يُعثر على غرف مغلقة. جرّب فتحة باب أوسع أو درجة دكنة أخرى.|未找到封闭房间，请调大门洞或调整墙体深度。
wand0|No closed room here.|لا توجد غرفة مغلقة هنا.|此处没有封闭房间。
scaleQ|How long is this in metres?|كم طول هذا بالأمتار؟|实际长度是多少米？
scaleAll|Resize my drawing with the plan|تغيير حجم رسمي مع المخطط|同时缩放我的绘图
room|Room|غرفة|房间
rooms|{n} selected|{n} محدد|已选 {n} 项
rplace|Which place is this?|أي مكان هذا؟|这是哪个地点？
rnew|Type a new name, or choose a place|اكتب اسمًا جديدًا أو اختر مكانًا|输入新名称或选择地点
rkind|What it looks like inside|شكله من الداخل|内部样式
rexit|This is a way out of the building|هذا مخرج من المبنى|这是建筑出口
rdoor|Door: drag the orange mark along the walls.|الباب: اسحب العلامة البرتقالية على الجدران.|门：沿墙拖动橙色标记。
rauto|Choose the door by itself|اختيار الباب تلقائيًا|自动选择门
rsize|{w} × {d} m, {a} m²|{w} × {d} م، {a} م²|{w} × {d} 米，{a} 平方米
rdup|Duplicate|تكرار|复制一份
rrot|Turn 15°|تدوير 15°|旋转 15°
rsquare|Straighten the walls|تقويم الجدران|拉直墙体
rmerge|Join into one room|دمج في غرفة واحدة|合并为一个房间
rmergeNo|Only rooms that touch can be joined.|يمكن دمج الغرف المتلاصقة فقط.|只能合并相邻的房间。
openplace|Edit this place|تعديل هذا المكان|编辑此地点
lname|Its sign (the same sign on every floor joins them)|رمزه (الرمز نفسه في كل طابق يربطها)|编号（各层相同编号即相连）
lfloors|Also on these floors|موجود أيضًا في هذه الطوابق|同时位于以下楼层
ldir|Direction|الاتجاه|方向
d_both|Up and down|صعودًا ونزولًا|上下行
d_up|Up only|صعودًا فقط|仅上行
d_down|Down only|نزولًا فقط|仅下行
kname|Name of the position|اسم الموقع|位置名称
kface|The kiosk screen faces the visitor; the arrow shows where the visitor looks. Drag the blue dot to turn it.|شاشة الكشك تواجه الزائر؛ يوضح السهم اتجاه نظر الزائر. اسحب النقطة الزرقاء للتدوير.|箭头表示访客面向的方向，拖动蓝点旋转。
obj|Object|عنصر|物件
osize|Size|الحجم|大小
ocolor|Colour|اللون|颜色
o_fountain|Fountain|نافورة|喷泉
o_statue|Skeleton exhibit|هيكل معروض|骨架展品
o_sculpture|Sculpture|منحوتة|雕塑
o_tree|Tree|شجرة|树
o_plant|Plant|نبتة|盆栽
o_bench|Bench|مقعد|长椅
o_sofa|Sofa|أريكة|沙发
o_desk|Desk|مكتب|服务台
o_stall|Stall|كشك بيع|摊位
o_gate|Gates|بوابات عبور|闸机
o_totem|Sign totem|لوحة إرشاد|立式标牌
o_bin|Bin|سلة مهملات|垃圾桶
o_car|Car|سيارة|汽车
o_plane|Aircraft|طائرة|飞机
o_train|Train|قطار|列车
o_pitch|Football pitch|ملعب كرة قدم|足球场
o_pool|Pool|مسبح|泳池
u_shop|Shop|متجر|商店
u_food|Restaurant or café|مطعم أو مقهى|餐饮
u_grocer|Supermarket|سوبرماركت|超市
u_tech|Display tables|طاولات عرض|展示台
u_shelf|Shelves|رفوف|货架
u_counter|Service counter|كاونتر خدمة|服务柜台
u_office|Office|مكتب|办公室
u_meet|Meeting room|غرفة اجتماعات|会议室
u_class|Hall with seats|قاعة بمقاعد|带座大厅
u_lab|Laboratory|مختبر|实验室
u_clinic|Consulting room|غرفة استشارة|诊室
u_ward|Beds|أسرّة|病床
u_scan|Scanner|جهاز مسح|扫描设备
u_wait|Waiting area|منطقة انتظار|等候区
u_bed|Hotel room|غرفة فندق|客房
u_gallery|Gallery|قاعة عرض|展厅
u_booth|Exhibition stand|جناح معرض|展位
u_cinema|Cinema|سينما|影院
u_play|Play area|منطقة لعب|游乐区
u_gym|Gym|نادٍ رياضي|健身房
u_pray|Prayer room|مصلى|祈祷室
u_wc|Toilets|دورات المياه|洗手间
u_kitchen|Kitchen|مطبخ|厨房
u_storage|Storage|مخزن|仓库
u_belt|Baggage belts|سيور أمتعة|行李转盘
u_aisle|Shop aisle|ممر متجر|货架通道
u_block|Seating block|مدرج جلوس|座位区
u_park|Parking bays|مواقف سيارات|停车位
u_pool|Pool|مسبح|泳池
u_open|Open area|منطقة مفتوحة|开放区域
u_entry|Entrance|مدخل|出入口
u_empty|Empty|فارغ|空
view3d|3D beside|ثلاثي الأبعاد بجانبه|并排 3D
fitv|Fit|ملاءمة|适合窗口
snap|Snap|محاذاة|吸附
checks|Checks|الفحوص|检查
checkOk|No problems found|لا توجد مشكلات|未发现问题
checkN|{n} to look at|{n} للمراجعة|{n} 项需查看
c_nofloor|The venue has no floor.|لا يوجد طابق في الموقع.|场馆没有楼层。
c_nokiosk|There is no kiosk position yet.|لا يوجد موقع كشك بعد.|还没有终端位置。
c_nooutline|This floor has no outline.|لا حدود لهذا الطابق.|此楼层没有轮廓。
c_noplace|{p} is in the directory but not on the map.|{p} في الدليل لكنه ليس على الخريطة.|{p} 在目录中但不在地图上。
c_noname|{p} has no name in {l}.|{p} بلا اسم باللغة {l}.|{p} 缺少{l}名称。
c_empty|A room has no place yet.|غرفة بلا مكان بعد.|有房间尚未指定地点。
c_blocked|No walkway reaches a door here.|لا يصل أي ممر إلى الباب هنا.|没有通道可到达此处的门。
c_onelink|{x} is on one floor only, so it leads nowhere.|{x} في طابق واحد فقط ولا يؤدي إلى مكان.|{x} 仅在一层，无法通往其他楼层。
c_noexit|No room is marked as a way out, so evacuation cannot show a route.|لا توجد غرفة معلّمة كمخرج، فلا يمكن عرض طريق الإخلاء.|没有标记出口，疏散时无法显示路线。
c_kiosk|A kiosk position is not on a walkway.|موقع كشك ليس على ممر.|有终端位置不在通道上。
c_noway|{p} cannot be reached from {k}.|لا يمكن الوصول إلى {p} من {k}.|从 {k} 无法到达 {p}。
c_nostepfree|{p} has no step-free route from {k}.|لا طريق بدون سلالم إلى {p} من {k}.|从 {k} 到 {p} 没有无障碍路线。
c_noevac|There is no way out from {k} without lifts.|لا مخرج من {k} دون مصاعد.|从 {k} 出发没有不用电梯的疏散路线。
from|From|من|起点
to|To|إلى|终点
stepfree|Step-free|بدون سلالم|无障碍
evacT|Way out|طريق الخروج|疏散路线
noroute|No route.|لا يوجد طريق.|没有路线。
routeIs|{m} m, about {n} min|{m} م، نحو {n} دقيقة|{m} 米，约 {n} 分钟
newplace|New place|مكان جديد|新建地点
cat|Category|الفئة|类别
cats|Categories|الفئات|类别
newcat|New category|فئة جديدة|新建类别
nocat|No category|بلا فئة|无类别
icon|Icon|الرمز|图标
desc|Description|الوصف|说明
kw|Search words (what visitors may type)|كلمات البحث (ما قد يكتبه الزائر)|搜索词（访客可能输入）
hours|Opening hours, such as 10:00-22:00|ساعات العمل، مثل 10:00-22:00|营业时间，如 10:00-22:00
hdays|Different on each day|تختلف كل يوم|每天不同
hbad|Write hours as 10:00-22:00. Use a comma between two periods.|اكتب الساعات بهذا الشكل 10:00-22:00 واستخدم فاصلة بين فترتين.|请按 10:00-22:00 填写，两段时间用逗号分隔。
phoneNo|Phone number|رقم الهاتف|电话号码
ref|Its number in your own system (for live lists)|رقمه في نظامك (للقوائم المباشرة)|您系统中的编号（用于实时列表）
picture|Picture|صورة|图片
choose|Choose a picture|اختيار صورة|选择图片
remove|Remove|إزالة|移除
minor|Everyday service, such as toilets (small icon on the map, offered as “nearest”)|خدمة يومية مثل دورات المياه (رمز صغير على الخريطة ويُعرض ضمن «الأقرب»)|日常设施，如洗手间（地图上显示小图标，列入“最近”）
featured|Show it higher in search|إظهاره أعلى في البحث|搜索中优先显示
hidden|Hide it from the directory|إخفاؤه من الدليل|在目录中隐藏
people|People here (doctors, staff)|الأشخاص هنا (أطباء، موظفون)|此处人员（医生、员工）
role|Role|الدور|职务
addperson|Add a person|إضافة شخص|添加人员
onmap|On the map|على الخريطة|在地图上
notonmap|Not on the map yet|ليس على الخريطة بعد|尚未在地图上
showmap|Show on the map|إظهار على الخريطة|在地图上查看
csvOut|Download as CSV|تنزيل CSV|下载 CSV
csvIn|Import CSV|استيراد CSV|导入 CSV
csvS|Columns: id, category, name_en, name_ar, name_zh, search_words, hours, phone, description_en. A row with a known id or name updates that place.|الأعمدة: id, category, name_en, name_ar, name_zh, search_words, hours, phone, description_en. الصف الذي يحمل id أو اسمًا معروفًا يحدّث ذلك المكان.|列：id、category、name_en、name_ar、name_zh、search_words、hours、phone、description_en。id 或名称已存在的行会更新该地点。
csvDone|{a} added, {b} updated|أُضيف {a} وحُدّث {b}|新增 {a}，更新 {b}
csvBad|No name column was found in this file.|لم يُعثر على عمود اسم في هذا الملف.|文件中没有名称列。
pdel|Delete this place?|حذف هذا المكان؟|删除此地点？
pdelS|Its rooms stay on the map without a name.|تبقى غرفه على الخريطة بلا اسم.|其房间仍保留在地图上，但没有名称。
listS|What is on today: offers, doctors, departures, meetings. It shows on the kiosk and a touch leads to the place.|ما يجري اليوم: عروض وأطباء ومغادرات واجتماعات. يظهر على الكشك وتقود لمسة إلى المكان.|今日内容：优惠、医生、航班、会议。显示在终端上，触摸即可前往。
ltitle|Heading on the kiosk|العنوان على الكشك|终端上的标题
when|When|متى|时间
text|Text|النص|内容
lplace|Leads to|يقود إلى|通往
lfrom|Show from|يظهر من|开始显示
lto|Show until|يظهر حتى|结束显示
newline|New line|سطر جديد|新增一行
feeds|From another system|من نظام آخر|来自其他系统
feedsS|The server reads a web address (JSON, CSV or a shared Google Sheet) and keeps the list up to date. The last good list stays if the other system is down.|يقرأ الخادم عنوان ويب (JSON أو CSV أو جدول Google مشترك) ويحدّث القائمة. تبقى آخر قائمة سليمة إذا تعطل النظام الآخر.|服务器读取网址（JSON、CSV 或共享的 Google 表格）并保持更新；对方系统中断时保留最后一次有效列表。
addfeed|Add a web address|إضافة عنوان ويب|添加网址
addbook|Today's meetings from Book Pro|اجتماعات اليوم من Book Pro|来自 Book Pro 的今日会议
bookS|Rooms are matched by name: a place named like the Book Pro room.|تُطابق الغرف بالاسم: مكان يحمل اسم غرفة Book Pro.|按名称匹配：地点名称与 Book Pro 会议室相同。
url|Web address|عنوان الويب|网址
fpath|Where the rows are, such as data.items (JSON only)|موضع الصفوف مثل data.items (لملفات JSON فقط)|数据行位置，如 data.items（仅 JSON）
fcols|Column names|أسماء الأعمدة|列名
fmins|Read every (minutes)|القراءة كل (دقائق)|读取间隔（分钟）
fhead|Header name, if it needs a key|اسم الترويسة إذا احتاج مفتاحًا|请求头名称（如需密钥）
fsecret|The key (kept on the server, never shown again)|المفتاح (يُحفظ على الخادم ولا يُعرض ثانية)|密钥（保存在服务器，不再显示）
fkept|Stored|محفوظ|已保存
ftest|Try it|تجربة|测试
ftestN|{n} lines. The first ones:|{n} أسطر. أولها:|{n} 行，前几行：
fok|Working: {n} lines|يعمل: {n} أسطر|正常：{n} 行
tourS|A visitor follows the stops one after another.|يتبع الزائر المحطات واحدة تلو الأخرى.|访客按顺序依次前往各站。
newtour|New tour|جولة جديدة|新建导览路线
stops|Stops|المحطات|站点
addstop|Add a stop|إضافة محطة|添加站点
posT|Positions on the map|المواقع على الخريطة|地图上的位置
posS|Where a kiosk stands, or where a QR sticker is on the wall.|مكان الكشك أو مكان ملصق QR على الجدار.|终端所在位置，或墙上二维码贴纸的位置。
addpos|Add on the map|إضافة على الخريطة|在地图上添加
pair|Pair a screen|إقران شاشة|配对屏幕
pairS|On the kiosk, open this address in a full-screen browser or as a web page in Sign Pro. It shows a six-digit code.|على الكشك افتح هذا العنوان في متصفح بملء الشاشة أو كصفحة ويب في Sign Pro. سيظهر رمز من ستة أرقام.|在终端上用全屏浏览器打开此地址，或在 Sign Pro 中作为网页播放，屏幕会显示六位代码。
code|Six-digit code|الرمز من ستة أرقام|六位代码
where|Where it stands|مكانه|所在位置
paired|{x} is paired|تم إقران {x}|{x} 已配对
online|Online|متصل|在线
offline|Offline since {t}|غير متصل منذ {t}|离线，自 {t}
never|Never seen|لم يظهر بعد|从未连接
reload|Reload|إعادة تحميل|重新加载
reloaded|The kiosk reloads within a few seconds.|يُعاد تحميل الكشك خلال ثوانٍ.|终端将在几秒内重新加载。
noscreens|No kiosk screen is paired yet.|لا توجد شاشة كشك مقترنة بعد.|还没有配对的终端屏幕。
overlic|Over the licence: shows a mark|فوق حد الترخيص: تظهر علامة|超出授权：显示标记
novenue|No venue|بلا موقع|无场馆
kdel|Remove this kiosk screen?|إزالة شاشة الكشك هذه؟|移除此终端屏幕？
kdelS|It shows a pairing code again.|ستعرض رمز إقران من جديد.|它会重新显示配对代码。
stickers|Print QR stickers|طباعة ملصقات QR|打印二维码贴纸
stickersS|A visitor scans one with the phone and the map opens at that spot. No app and no beacons.|يمسح الزائر الملصق بهاتفه فتفتح الخريطة من ذلك الموضع. بلا تطبيق وبلا أجهزة إرسال.|访客用手机扫码，地图即从该位置打开。无需应用，也无需信标。
stickersOff|Switch the phone map on first (Look).|شغّل خريطة الهاتف أولًا (المظهر).|请先开启手机地图（外观）。
print|Print|طباعة|打印
scanme|Scan for the way|امسح لمعرفة الطريق|扫码查路线
langs|Languages on the kiosk (the first is the one it starts in)|لغات الكشك (الأولى لغة البداية)|终端语言（第一个为默认语言）
vname|Name of the venue|اسم الموقع|场馆名称
colours|Colours|الألوان|颜色
co_bg|Background|الخلفية|背景
co_accent|Buttons|الأزرار|按钮
co_route|Route|الطريق|路线
co_floor|Floor|الأرضية|地面
resetc|Hipersign colours|ألوان Hipersign|Hipersign 配色
logo|Logo on the kiosk|الشعار على الكشك|终端标志
behave|How the kiosk behaves|سلوك الكشك|终端行为
start2d|Start with the 2D map|البدء بالخريطة ثنائية الأبعاد|默认显示 2D 地图
crowd|Moving visitors on the 3D map|زوار متحركون على الخريطة ثلاثية الأبعاد|3D 地图上的动态访客
mic|Search by voice (needs a microphone and internet: the browser's own speech service is used)|البحث بالصوت (يحتاج ميكروفونًا وإنترنت: تُستخدم خدمة الكلام في المتصفح)|语音搜索（需要麦克风和互联网，使用浏览器自带的语音服务）
idle|Back to the start after (seconds)|العودة إلى البداية بعد (ثوانٍ)|无操作返回首页（秒）
phoneT|Map on visitors' phones|الخريطة على هواتف الزوار|访客手机地图
phoneOn|Let visitors take the map on their phone|السماح للزوار بأخذ الخريطة على هواتفهم|允许访客在手机上使用地图
phoneS|Anyone with this address can see the published map. Phones must be able to reach this server: on the same Wi-Fi, or through a public address (Settings).|يمكن لأي شخص يملك هذا العنوان رؤية الخريطة المنشورة. يجب أن تصل الهواتف إلى هذا الخادم: على شبكة Wi-Fi نفسها أو عبر عنوان عام (الإعدادات).|知道此地址的人都能查看已发布的地图。手机须能访问本服务器：在同一 Wi-Fi，或通过公网地址（见设置）。
phoneOff|When it is off, the QR code holds the steps as text, which works on any phone.|عند إيقافه يحمل رمز QR الخطوات نصًا، ويعمل على أي هاتف.|关闭时，二维码内含文字步骤，任何手机都能读取。
newaddr|Make a new address|إنشاء عنوان جديد|生成新地址
newaddrS|The old address and the printed stickers stop working.|يتوقف العنوان القديم والملصقات المطبوعة عن العمل.|旧地址和已打印的贴纸将失效。
visits|Visitors helped|زوار استعانوا بالخريطة|服务访客
routes|Routes shown|طرق معروضة|显示路线
onphone|On phones|على الهواتف|手机访问
freeN|Step-free routes|طرق بدون سلالم|无障碍路线
last7|7 days|7 أيام|7 天
last30|30 days|30 يومًا|30 天
last90|90 days|90 يومًا|90 天
byday|Visitors by day|الزوار حسب اليوم|每日访客
byhour|Busiest hours|أكثر الساعات ازدحامًا|高峰时段
topplaces|Most wanted places|أكثر الأماكن طلبًا|最热门地点
topsearch|What visitors type|ما يكتبه الزوار|访客搜索内容
nores|Searched but not found|بحثوا عنه ولم يُعثر عليه|搜索无结果
noresS|Add the word to a place and the next visitor finds it.|أضف الكلمة إلى مكان ليجده الزائر التالي.|把该词加到某个地点，下一位访客就能找到。
addto|Add to…|إضافة إلى…|添加到…
bylang|Languages used|اللغات المستخدمة|使用语言
nodata|No visits in this period yet.|لا زيارات في هذه الفترة بعد.|此期间暂无访问。
privacy|Only counts are kept. No names, pictures or phone numbers of visitors.|تُحفظ الأعداد فقط، بلا أسماء أو صور أو أرقام هواتف للزوار.|仅保存计数，不保存访客的姓名、照片或电话。
restore|Put this version back|استعادة هذا الإصدار|恢复此版本
restoreS|It is published again as a new version, and your draft becomes this version.|يُنشر من جديد كإصدار جديد وتصبح مسودتك هذا الإصدار.|将作为新版本重新发布，草稿也会变为此版本。
live|Live now|منشور الآن|当前上线
noversions|Nothing has been published yet.|لم يُنشر شيء بعد.|尚未发布任何版本。
export|Download the venue file|تنزيل ملف الموقع|下载场馆文件
exportS|The whole venue in one file, to keep or to open on another server.|الموقع كله في ملف واحد للاحتفاظ به أو فتحه على خادم آخر.|整个场馆保存为一个文件，可留存或在其他服务器打开。
vdel|Delete this venue|حذف هذا الموقع|删除此场馆
vdelS|The map, its versions and its figures are deleted for good. Type the name to confirm:|تُحذف الخريطة وإصداراتها وإحصاءاتها نهائيًا. اكتب الاسم للتأكيد:|地图、版本和数据将被永久删除。请输入名称确认：
control|Live control|التحكم المباشر|实时控制
controlS|These reach the kiosks within seconds, without publishing.|تصل هذه إلى الأكشاك خلال ثوانٍ دون نشر.|无需发布，几秒内生效。
evacuate|Evacuation|الإخلاء|紧急疏散
evacS|Every kiosk of this venue shows the way to the nearest exit, without lifts.|يعرض كل كشك في هذا الموقع الطريق إلى أقرب مخرج دون مصاعد.|本场馆所有终端显示前往最近出口的路线，不使用电梯。
evacStart|Start evacuation|بدء الإخلاء|启动疏散
evacStop|End evacuation|إنهاء الإخلاء|结束疏散
evacOn|Evacuation is on|الإخلاء قيد التشغيل|疏散进行中
evacSure|Show the evacuation route on every kiosk of this venue now?|عرض طريق الإخلاء على كل أكشاك هذا الموقع الآن؟|现在在本场馆所有终端显示疏散路线？
evacLegal|This supports the building's fire plan and does not replace fire alarms or exit signs. Have it approved by the fire authority.|هذا يدعم خطة الحريق في المبنى ولا يحل محل أجهزة الإنذار أو لافتات الخروج. احصل على موافقة جهة الدفاع المدني.|此功能用于辅助消防预案，不能替代火灾报警或出口标志，须经消防部门批准。
evacApi|A fire panel can start it by itself with this address:|يمكن للوحة الحريق تشغيله تلقائيًا بهذا العنوان:|消防主机可通过此地址自动触发：
notice|Notice on the kiosks|إشعار على الأكشاك|终端通知
closures|Closed lifts, stairs and escalators|المصاعد والسلالم المغلقة|停用的电梯、楼梯和扶梯
closuresS|Routes go round them.|تتجنبها الطرق.|路线会自动绕行。
inuse|In use|يعمل|运行中
closedN|Closed|مغلق|停用
cfrom|Closed from|مغلق من|停用开始
cto|Closed until|مغلق حتى|停用结束
shutP|Places closed today|أماكن مغلقة اليوم|今日关闭的地点
apply|Apply now|تطبيق الآن|立即应用
applied|Sent to the kiosks|أُرسل إلى الأكشاك|已发送到终端
addressT|Public address of this server|العنوان العام لهذا الخادم|本服务器的公网地址
addressS|Used in QR codes for phones, such as https://way.example.com. Leave empty to use the address the kiosk itself uses.|يُستخدم في رموز QR للهواتف مثل https://way.example.com. اتركه فارغًا لاستخدام عنوان الكشك نفسه.|用于手机二维码，如 https://way.example.com。留空则使用终端自身的地址。
save|Save|حفظ|保存
licT|Licence|الترخيص|授权
licTrial|Trial: {n} days left, any number of kiosks|تجربة: بقي {n} يومًا، أي عدد من الأكشاك|试用：剩余 {n} 天，终端数量不限
licOk|Licensed for {n} kiosks|مرخص لعدد {n} من الأكشاك|已授权 {n} 台终端
licAny|Licensed for any number of kiosks|مرخص لأي عدد من الأكشاك|已授权，终端数量不限
licFlat|This licence has the 2D map. The 3D map is in the Plus tier.|يشمل هذا الترخيص الخريطة ثنائية الأبعاد. الخريطة ثلاثية الأبعاد في فئة Plus.|此授权包含 2D 地图，3D 地图属于 Plus 版。
licEnd|The licence has ended. Kiosks keep working with a mark; changes are locked.|انتهى الترخيص. تستمر الأكشاك في العمل مع علامة، والتغييرات مقفلة.|授权已结束。终端继续工作但显示标记，修改已锁定。
help|Guide|الدليل|指南
demoT|Demonstration: everything is kept in this browser only.|عرض توضيحي: كل شيء محفوظ في هذا المتصفح فقط.|演示版：所有内容仅保存在此浏览器中。
openk|Open this kiosk|فتح هذا الكشك|打开此终端
shape|Screen|الشاشة|屏幕
sh_full|Whole window|النافذة كلها|整个窗口
sh_land|Landscape kiosk|كشك أفقي|横屏终端
sh_port|Portrait kiosk|كشك عمودي|竖屏终端
sh_phone|Phone|هاتف|手机
e_signin|Please sign in again.|يرجى تسجيل الدخول من جديد.|请重新登录。
e_role|Your role cannot do that.|دورك لا يسمح بذلك.|您的角色无此权限。
e_venue|This is not a venue file.|هذا ليس ملف موقع.|这不是场馆文件。
e_many|There are too many venues.|عدد المواقع كبير جدًا.|场馆数量过多。
e_gone|It no longer exists.|لم يعد موجودًا.|已不存在。
e_url|That is not a web address.|هذا ليس عنوان ويب.|这不是有效网址。
e_big|The file is too big.|الملف كبير جدًا.|文件过大。
e_picture|Use a PNG, JPG or WebP picture.|استخدم صورة PNG أو JPG أو WebP.|请使用 PNG、JPG 或 WebP 图片。
e_path|No rows were found there.|لم يُعثر على صفوف هناك.|该位置没有数据行。
e_feed|The other system did not answer as expected.|لم يستجب النظام الآخر كما هو متوقع.|对方系统未按预期响应。
e_code|That code is wrong or too old. Look at the kiosk again.|الرمز خاطئ أو قديم. انظر إلى الكشك من جديد.|代码错误或已过期，请再看一下终端。
e_wait|Too many tries. Wait a minute.|محاولات كثيرة. انتظر دقيقة.|尝试次数过多，请稍等一分钟。
e_state|Use on or off.|استخدم on أو off.|请使用 on 或 off。
e_unpaired|This kiosk is no longer paired.|لم يعد هذا الكشك مقترنًا.|此终端已取消配对。
e_net|The server did not answer. Your changes are kept here and saved when it is back.|لم يستجب الخادم. تُحفظ تغييراتك هنا وترسل عند عودته.|服务器无响应，您的修改暂存于此，恢复后自动保存。
e_other|Something went wrong. Please try again.|حدث خطأ. يرجى المحاولة من جديد.|出现错误，请重试。
mo|Mon|الإثنين|周一
tu|Tue|الثلاثاء|周二
we|Wed|الأربعاء|周三
th|Thu|الخميس|周四
fr|Fri|الجمعة|周五
sa|Sat|السبت|周六
su|Sun|الأحد|周日
`;
const A={};for(const l of RAW.trim().split('\n')){const a=l.split('|');A[a[0]]=a.slice(1)}
root.WayAdmin={A,L:['en','ar','zh']};if(typeof module!=='undefined'&&module.exports)module.exports=root.WayAdmin;
})(typeof window!=='undefined'?window:globalThis);
