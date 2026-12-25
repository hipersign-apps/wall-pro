// Ready-made starting points for a new branch. Names are [English, Arabic, Chinese].
// svc: [prefix, names, average minutes, share of visitors, search words]
// counters: list of the services each counter can serve (index into svc)
window.VENUES=[
{id:'hospital',ic:'plus',n:['Hospital','مستشفى','医院'],pt:['Room','غرفة','诊室'],
 svc:[['R',['Registration','التسجيل','挂号'],3,30,'new file card register تسجيل ملف 挂号'],['D',['General doctor','طبيب عام','全科医生'],9,28,'doctor fever pain sick طبيب ألم حرارة 医生 发烧'],['L',['Laboratory','المختبر','化验室'],5,16,'blood test lab sample دم تحليل 抽血 化验'],['X',['X-ray','الأشعة','放射科'],8,8,'scan bone xray أشعة 拍片'],['P',['Pharmacy','الصيدلية','药房'],4,18,'medicine drug prescription دواء وصفة 取药 药']],
 cn:[[0],[0,4],[1],[1],[1],[2],[3],[4,0]],jr:[[['Doctor visit','زيارة الطبيب','看诊流程'],[0,1,4]],[['Full check-up','فحص شامل','全面体检'],[0,2,3,1,4]]]},
{id:'bank',ic:'bank',n:['Bank','بنك','银行'],pt:['Counter','شباك','窗口'],
 svc:[['A',['Cash and deposits','النقد والإيداع','现金存取'],4,42,'cash deposit withdraw cheque نقد إيداع سحب 存款 取款'],['B',['Cards and accounts','البطاقات والحسابات','银行卡和账户'],8,26,'card account open lost بطاقة حساب 卡 开户'],['C',['Loans','القروض','贷款'],15,10,'loan mortgage finance قرض تمويل 贷款'],['D',['Business banking','خدمات الشركات','企业业务'],10,12,'company business شركة 企业 公司'],['E',['Transfers','التحويلات','汇款'],6,10,'transfer send money تحويل 汇款 转账']],
 cn:[[0,4],[0],[0,1],[1],[1,2],[2,3],[3,4]],jr:[[['Open an account','فتح حساب','开户流程'],[1,0]],[['Home loan','قرض منزل','住房贷款'],[2,1,0]]]},
{id:'gov',ic:'gov',n:['Government centre','مركز حكومي','政务中心'],pt:['Counter','شباك','窗口'],
 svc:[['A',['ID and passport','الهوية والجواز','身份证和护照'],8,34,'id passport هوية جواز 身份证 护照'],['B',['Licences and permits','الرخص والتصاريح','执照和许可'],10,24,'licence permit trade رخصة تصريح 执照 许可'],['C',['Payments','المدفوعات','缴费'],3,22,'pay fine fee دفع غرامة 缴费 罚款'],['D',['Document collection','استلام المستندات','领取证件'],3,20,'collect pick up استلام 领取']],
 cn:[[0],[0,3],[0,1],[1],[1,2],[2,3],[2]],jr:[[['New passport','جواز جديد','办理新护照'],[0,2,3]],[['Trade licence','رخصة تجارية','办理营业执照'],[1,2,3]]]},
{id:'telecom',ic:'phone',n:['Telecom shop','متجر اتصالات','电信营业厅'],pt:['Desk','مكتب','柜台'],
 svc:[['N',['New line','خط جديد','办理新号'],10,26,'sim new number خط شريحة 新号 办卡'],['B',['Bill and payment','الفاتورة والدفع','账单缴费'],4,30,'bill pay فاتورة 账单 缴费'],['T',['Technical help','الدعم الفني','技术支持'],12,22,'internet slow broken إنترنت عطل 网络 故障'],['U',['Upgrade a phone','ترقية الهاتف','换购手机'],14,22,'upgrade phone ترقية هاتف 换机']],
 cn:[[0,1],[1],[2],[2,3],[3,0],[0,1,3]],jr:[[['Switch to us','الانتقال إلينا','携号转网'],[0,1]]]},
{id:'retail',ic:'bag',n:['Retail store','متجر تجزئة','零售商店'],pt:['Desk','مكتب','服务台'],
 svc:[['R',['Returns and refunds','الإرجاع والاسترداد','退换货'],5,34,'return refund إرجاع 退货 退款'],['C',['Click and collect','الطلب والاستلام','到店自提'],3,34,'collect order استلام طلب 自提 取货'],['W',['Warranty','الضمان','保修'],8,14,'warranty repair ضمان إصلاح 保修 维修'],['G',['Gift wrapping','تغليف الهدايا','礼品包装'],4,18,'gift wrap هدية 礼品 包装']],
 cn:[[0],[0,1],[1],[2,0],[3,1]],jr:[[['Return and exchange','إرجاع واستبدال','退货换新'],[0,1]]]},
{id:'food',ic:'food',n:['Restaurant','مطعم','餐厅'],pt:['Table','طاولة','餐桌'],
 svc:[['S',['Table for 1–2','طاولة لـ 1–2','1–2人桌'],38,38,'two couple small شخصين 两人 小桌'],['M',['Table for 3–4','طاولة لـ 3–4','3–4人桌'],46,34,'four family أربعة عائلة 四人 中桌'],['L',['Table for 5 or more','طاولة لـ 5 أو أكثر','5人以上大桌'],55,12,'big group large مجموعة كبيرة 大桌'],['T',['Takeaway','طلبات خارجية','外带'],9,16,'takeaway pick up سفري 外带 打包']],
 cn:[[0],[0],[0],[0,1],[1],[1],[1],[1,2],[2],[3]],jr:[]},
{id:'pharmacy',ic:'pill',n:['Pharmacy','صيدلية','药店'],pt:['Counter','شباك','窗口'],
 svc:[['P',['Drop off a prescription','تسليم وصفة','递交处方'],3,38,'prescription وصفة 处方'],['C',['Collect medicine','استلام الدواء','取药'],3,38,'collect medicine دواء 取药'],['A',['Ask the pharmacist','استشارة الصيدلي','咨询药师'],7,16,'advice question استشارة 咨询'],['V',['Vaccination','التطعيم','疫苗接种'],9,8,'vaccine flu تطعيم لقاح 疫苗']],
 cn:[[0],[0,1],[1],[2,3]],jr:[[['Prescription','صرف الوصفة','处方取药'],[0,1]]]},
{id:'university',ic:'cap',n:['University','جامعة','大学'],pt:['Desk','مكتب','柜台'],
 svc:[['A',['Admissions','القبول','招生入学'],10,28,'apply admission قبول 入学 招生'],['F',['Fees and finance','الرسوم والمالية','学费财务'],7,30,'fee pay رسوم 学费'],['S',['Student ID','بطاقة الطالب','学生证'],4,20,'id card بطاقة 学生证'],['C',['Career advice','الإرشاد المهني','就业指导'],16,10,'job career وظيفة 就业'],['T',['Transcripts','كشف الدرجات','成绩单'],5,12,'transcript درجات 成绩']],
 cn:[[0],[0,4],[1],[1,2],[2,4],[3]],jr:[[['New student','طالب جديد','新生报到'],[0,1,2]]]},
{id:'visa',ic:'globe',n:['Visa centre','مركز تأشيرات','签证中心'],pt:['Counter','شباك','窗口'],
 svc:[['V',['Visa application','طلب تأشيرة','签证申请'],11,40,'visa apply تأشيرة 签证 申请'],['B',['Fingerprints and photo','البصمة والصورة','指纹和照片'],5,28,'biometric finger photo بصمة صورة 指纹 照片'],['C',['Passport collection','استلام الجواز','领取护照'],3,22,'collect passport استلام جواز 领取'],['H',['Help and documents','المساعدة والمستندات','咨询和材料'],7,10,'help document مساعدة 咨询 材料']],
 cn:[[0],[0],[0,3],[1],[1],[2,3],[0]],jr:[[['Visa visit','زيارة التأشيرة','签证办理流程'],[0,1]]]},
{id:'airport',ic:'plane',n:['Airport','مطار','机场'],pt:['Desk','مكتب','柜台'],
 svc:[['C',['Check-in','إنهاء إجراءات السفر','值机'],4,46,'check in bag تسجيل حقيبة 值机 行李'],['S',['Ticket sales','بيع التذاكر','售票'],9,14,'ticket buy تذكرة 买票'],['B',['Baggage service','خدمة الأمتعة','行李服务'],8,16,'lost bag أمتعة مفقودة 行李'],['L',['Lounge','الصالة','贵宾厅'],3,24,'lounge صالة 贵宾']],
 cn:[[0],[0],[0,1],[1,2],[2],[3],[0,3]],jr:[[['Buy and check in','شراء وإنهاء الإجراءات','购票并值机'],[1,0]]]},
{id:'auto',ic:'car',n:['Car service centre','مركز خدمة سيارات','汽车服务中心'],pt:['Bay','حارة','工位'],
 svc:[['S',['Regular service','صيانة دورية','常规保养'],24,40,'service oil صيانة زيت 保养 机油'],['T',['Tyres and brakes','الإطارات والمكابح','轮胎和刹车'],18,26,'tyre brake إطار مكابح 轮胎 刹车'],['I',['Inspection','الفحص','车辆检测'],14,20,'inspection test فحص 检测 年检'],['P',['Pick up a car','استلام السيارة','取车'],6,14,'pick up car استلام 取车']],
 cn:[[0],[0],[0,1],[1],[2,3],[2],[0,2]],jr:[[['Service and collect','صيانة واستلام','保养后取车'],[0,3]]]},
{id:'salon',ic:'cut',n:['Salon and spa','صالون وسبا','美容美发'],pt:['Chair','كرسي','座位'],
 svc:[['H',['Haircut','قص الشعر','剪发'],24,46,'hair cut قص شعر 剪发 理发'],['C',['Colour','صبغ الشعر','染发'],50,14,'colour dye صبغة 染发'],['N',['Nails','العناية بالأظافر','美甲'],30,22,'nail manicure أظافر 美甲'],['F',['Face care','العناية بالبشرة','面部护理'],35,18,'face skin بشرة 面部 护肤']],
 cn:[[0],[0],[0,1],[1,0],[2],[2,3],[3]],jr:[[['Colour and cut','صبغ وقص','染发加剪发'],[1,0]]]}
];
// Priority classes and channels
const CLS={std:['Standard','عادي','普通'],senior:['Senior or pregnant','كبار السن أو حامل','老人或孕妇'],access:['Accessible service','خدمة ذوي الإعاقة','无障碍服务'],vip:['VIP','كبار العملاء','贵宾'],urgent:['Urgent','عاجل','紧急']};
const CH={kiosk:['Kiosk','الكشك','自助机'],phone:['Phone (QR or web)','الهاتف (رمز أو ويب)','手机（扫码/网页）'],chat:['WhatsApp chat','محادثة واتساب','WhatsApp 聊天'],desk:['Reception','الاستقبال','前台'],booked:['Appointment','موعد','预约']};
const MODE={here:['In person','حضوري','到场'],video:['Video call','مكالمة فيديو','视频通话'],back:['Call me back','اتصلوا بي','电话回拨']};
