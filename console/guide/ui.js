// 24 Dec 2026: the words of the guide page itself, in each console language, and which language to show.
// The chapters are in content.js (English), content.ar.js and content.zh.js; their pictures in img/, img/ar/, img/zh/.
window.GUIDE_LANGS = { en: { name: 'English', dir: 'ltr' }, ar: { name: 'العربية', dir: 'rtl' }, zh: { name: '简体中文', dir: 'ltr' } };
window.GUIDE_UI = {
  en: { search: 'Search the guide', back: '← Back to Sign Pro', pdf: 'PDF', pdfTitle: 'Download this guide as a PDF', a4: 'most countries', letter: 'USA and Canada', theme: 'Light or dark',
    read: (r, n) => `${r} of ${n} read`, kept: 'Your progress is kept in this browser', home: 'Home', title: 'User Guide', heroH: 'Run every screen<br>from one place.',
    heroP: 'The complete, step-by-step guide to Hipersign Sign Pro, with real screens from the console. Made for your first day, useful every day after.',
    start: '🚀 Start in 10 minutes', tour: 'Tour the console', searchBtn: '🔍 Search', how: 'How Sign Pro works', howSub: 'Five building blocks. A picture and a screen are enough to start.',
    flowHome: [['📁', 'Media', 'Your pictures, videos, PDFs'], ['▶️', 'Playlists', 'What to show, in order'], ['🧩', 'Layouts', 'Split a screen (optional)'], ['📅', 'Schedule', 'When and where'], ['🖥', 'Screens', 'They play it']],
    flow: [['📁', 'Media library', 'Upload pictures, videos, PDFs, PowerPoint'], ['▶️', 'Playlists', 'Put them in order, set the seconds'], ['🧩', 'Layouts', 'Optional: split the screen into parts'], ['📅', 'Schedule', 'Optional: days and hours'], ['🖥', 'Screens', 'Each screen plays its content']],
    min: m => `⏱ ${m} min`, shots: n => `🖼 ${n} real screen${n > 1 ? 's' : ''}`, point: '👆 Point at a number', steps: 'Step by step', done: (d, n) => `${d} of ${n} done`, more: 'More about this →',
    mark: 'Mark done', marked: '✓ Done', readBtn: 'Mark this page as read', readOk: '✓ Read', prev: '← Previous', next: 'Next →', filter: 'Filter the words…',
    sph: 'What do you want to do? e.g. add a screen, schedule, group', none: 'Nothing found. Try another word, for example “screen”, “playlist” or “schedule”.',
    foot: 'Hipersign Sign Pro user guide · December 2026. Pictures show an invented demo company (“Lumen Coffee”); your names and content will differ.',
    pTitle: 'Sign Pro<br>User Guide', pSub: 'Everything a new user needs, step by step, with real screens from the console.', contents: 'Contents', version: 'Version', bar: s => `The guide, ready to save as a PDF (${s}). Choose “Save as PDF” in the print window.`, save: 'Save as PDF', foot2: 'Sign Pro · User Guide' },
  ar: { search: 'ابحث في الدليل', back: 'العودة إلى Sign Pro →', pdf: 'PDF', pdfTitle: 'تنزيل هذا الدليل كملف PDF', a4: 'معظم الدول', letter: 'الولايات المتحدة وكندا', theme: 'فاتح أو داكن',
    read: (r, n) => `قرأت ${r} من ${n}`, kept: 'يُحفظ تقدّمك في هذا المتصفح', home: 'الرئيسية', title: 'دليل المستخدم', heroH: 'أدِر كل شاشاتك<br>من مكان واحد.',
    heroP: 'الدليل الكامل خطوة بخطوة لـ Hipersign Sign Pro، مع صور حقيقية من لوحة التحكم. مصمَّم ليومك الأول، ومفيد في كل يوم بعده.',
    start: '🚀 ابدأ في 10 دقائق', tour: 'جولة في لوحة التحكم', searchBtn: '🔍 بحث', how: 'كيف يعمل Sign Pro', howSub: 'خمس لبنات أساسية. تكفي صورة وشاشة للبدء.',
    flowHome: [['📁', 'الوسائط', 'صورك وفيديوهاتك وملفات PDF'], ['▶️', 'قوائم التشغيل', 'ما يُعرض وبأي ترتيب'], ['🧩', 'التخطيطات', 'تقسيم الشاشة (اختياري)'], ['📅', 'الجدولة', 'متى وأين'], ['🖥', 'الشاشات', 'تعرض المحتوى']],
    flow: [['📁', 'مكتبة الوسائط', 'ارفع الصور والفيديو وPDF وPowerPoint'], ['▶️', 'قوائم التشغيل', 'رتّبها وحدّد الثواني'], ['🧩', 'التخطيطات', 'اختياري: قسّم الشاشة إلى أجزاء'], ['📅', 'الجدولة', 'اختياري: الأيام والساعات'], ['🖥', 'الشاشات', 'كل شاشة تعرض محتواها']],
    min: m => `⏱ ${m} دقيقة`, shots: n => `🖼 ${n} ${n > 1 ? 'صور حقيقية' : 'صورة حقيقية'}`, point: '👆 أشِر إلى رقم', steps: 'خطوة بخطوة', done: (d, n) => `أنجزت ${d} من ${n}`, more: 'المزيد عن هذا ←',
    mark: 'تم الإنجاز', marked: '✓ أُنجز', readBtn: 'علِّم هذه الصفحة كمقروءة', readOk: '✓ مقروءة', prev: 'السابق →', next: '← التالي', filter: 'صفِّ الكلمات…',
    sph: 'ماذا تريد أن تفعل؟ مثلاً: إضافة شاشة، جدولة، مجموعة', none: 'لم يُعثر على شيء. جرّب كلمة أخرى، مثل «شاشة» أو «قائمة تشغيل» أو «جدولة».',
    foot: 'دليل مستخدم Hipersign Sign Pro · ديسمبر 2026. تعرض الصور شركة تجريبية خيالية («Lumen Coffee»)؛ ستختلف الأسماء والمحتوى لديك.',
    pTitle: 'Sign Pro<br>دليل المستخدم', pSub: 'كل ما يحتاجه المستخدم الجديد، خطوة بخطوة، مع صور حقيقية من لوحة التحكم.', contents: 'المحتويات', version: 'الإصدار', bar: s => `الدليل جاهز للحفظ كملف PDF (${s}). اختر «حفظ بتنسيق PDF» في نافذة الطباعة.`, save: 'حفظ كملف PDF', foot2: 'Sign Pro · دليل المستخدم' },
  zh: { search: '搜索指南', back: '← 返回 Sign Pro', pdf: 'PDF', pdfTitle: '将本指南下载为 PDF', a4: '大多数国家', letter: '美国和加拿大', theme: '浅色或深色',
    read: (r, n) => `已读 ${r} / ${n}`, kept: '阅读进度保存在此浏览器中', home: '指南首页', title: '用户指南', heroH: '一处管理<br>所有屏幕。',
    heroP: 'Hipersign Sign Pro 完整的分步指南，配有控制台的真实界面。为您的第一天而写，之后的每一天也都用得上。',
    start: '🚀 10 分钟上手', tour: '浏览控制台', searchBtn: '🔍 搜索', how: 'Sign Pro 如何工作', howSub: '五个基本模块。有一张图片和一块屏幕就能开始。',
    flowHome: [['📁', '媒体', '您的图片、视频、PDF'], ['▶️', '播放列表', '播放什么、按什么顺序'], ['🧩', '布局', '分割屏幕（可选）'], ['📅', '计划', '何时、何地'], ['🖥', '屏幕', '播放内容']],
    flow: [['📁', '媒体库', '上传图片、视频、PDF、PowerPoint'], ['▶️', '播放列表', '排好顺序，设置秒数'], ['🧩', '布局', '可选：把屏幕分成几个部分'], ['📅', '计划', '可选：日期和时间'], ['🖥', '屏幕', '每块屏幕播放其内容']],
    min: m => `⏱ ${m} 分钟`, shots: n => `🖼 ${n} 张真实界面`, point: '👆 将鼠标指向编号', steps: '分步操作', done: (d, n) => `已完成 ${d} / ${n}`, more: '了解更多 →',
    mark: '标记为完成', marked: '✓ 已完成', readBtn: '将本页标记为已读', readOk: '✓ 已读', prev: '← 上一页', next: '下一页 →', filter: '筛选词语…',
    sph: '您想做什么？例如：添加屏幕、计划、分组', none: '没有找到。请换个词试试，例如“屏幕”、“播放列表”或“计划”。',
    foot: 'Hipersign Sign Pro 用户指南 · 2026 年 12 月。图片展示的是一家虚构的演示公司（“Lumen Coffee”）；您的名称和内容会有所不同。',
    pTitle: 'Sign Pro<br>用户指南', pSub: '新用户需要的一切，分步讲解，配有控制台的真实界面。', contents: '目录', version: '版本', bar: s => `本指南可另存为 PDF（${s}）。请在打印窗口中选择“另存为 PDF”。`, save: '另存为 PDF', foot2: 'Sign Pro · 用户指南' }
};
// The language: ?lang=, else the console's own choice (the same browser setting), else the browser's, else English.
window.guideLang = function () {
  const ok = l => l && window.GUIDE_LANGS[l] ? l : null;
  let q = null; try { q = new URLSearchParams(location.search).get('lang'); } catch (e) { }
  let s = null; try { s = localStorage.getItem('wp-lang'); } catch (e) { }
  const n = (navigator.language || '').slice(0, 2).toLowerCase();
  return ok(q) || ok(s) || ok(n) || 'en';
};
// 26 Dec 2026: one guide page for every product. ?p=wall (or a page under /guide/wall/) opens the Wall Pro guide, whose
// chapters, pictures and PDFs live in wall/ (wall/content.js, wall/meta.js, wall/img/, wall/pdf/), and whose own page
// words (product name, home page texts) are in wall/ui.js, laid over the Sign Pro words below. No ?p: Sign Pro.
window.GUIDE_PRODUCTS = { sign: { dir: '', name: 'Sign Pro', pdf: 'Sign-Pro-User-Guide', store: 'spg.', back: '/', live: 'live.html' },
  wall: { dir: 'wall/', name: 'Wall Pro', pdf: 'Wall-Pro-User-Guide', store: 'wpg.', back: '/#wall', live: 'wall/live.html' },
  meet: { dir: 'meet/', name: 'Meet Pro', pdf: 'Meet-Pro-User-Guide', store: 'mpg.', back: '/#room', live: 'meet/live.html' },   // 27 Dec 2026
  book: { dir: 'book/', name: 'Book Pro', pdf: 'Book-Pro-User-Guide', store: 'bpg.', back: '/#booking', live: 'book/live.html' },
  queue: { dir: 'queue/', name: 'Queue Pro', pdf: 'Queue-Pro-User-Guide', store: 'qpg.', back: '/#queue', live: 'queue/live.html' },   // 28 Dec 2026
  way: { dir: 'way/', name: 'Way Pro', pdf: 'Way-Pro-User-Guide', store: 'wyg.', back: '/#way', live: 'way/live.html' },   // 28 Dec 2026
  net: { dir: 'net/', name: 'Net Pro', pdf: 'Net-Pro-User-Guide', store: 'npg.', back: '/', live: 'net/live.html' } };   // 28 Dec 2026: Net Pro is a program of its own; its copy of the guide goes back to its own pages
window.GUIDE_P = (function () { let p = null; try { p = new URLSearchParams(location.search).get('p'); } catch (e) { } return window.GUIDE_PRODUCTS[p] ? p : 'sign'; })();
window.GUIDE_PROD = window.GUIDE_PRODUCTS[window.GUIDE_P];
// Loads content.<lang>.js and meta.<lang>.js (English: content.js, meta.js), and for another product its ui.js first;
// calls back when all are in.
window.guideLoad = function (lang, done) {
  const suf = lang === 'en' ? '' : '.' + lang, D = window.GUIDE_PROD.dir;
  const files = ['content' + suf + '.js', 'meta' + suf + '.js'].map(f => D + f);
  const go = () => { let left = files.length; const one = () => { if (--left === 0) done(); };
    for (const f of files) { const sc = document.createElement('script'); sc.src = f; sc.onload = one; sc.onerror = one; document.head.appendChild(sc); } };
  if (!D) return go();
  const sc = document.createElement('script'); sc.src = D + 'ui.js';
  sc.onload = sc.onerror = () => { const X = window.GUIDE_UI_PRODUCT || {}; for (const l in X) Object.assign(window.GUIDE_UI[l] || {}, X[l]); go(); };
  document.head.appendChild(sc);
};
window.guideImg = (lang, name) => window.GUIDE_PROD.dir + (lang === 'en' ? 'img/' : 'img/' + lang + '/') + name + '.webp';
// The PDF of this product's guide in a language and paper size.
window.guidePdf = (lang, size) => window.GUIDE_PROD.dir + 'pdf/' + window.GUIDE_PROD.pdf + '-' + size + (lang === 'en' ? '' : '-' + lang) + '.pdf';
