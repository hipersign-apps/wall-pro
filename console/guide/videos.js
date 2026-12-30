// 29 Dec 2026: the guide videos (a voice in each language), one per place of the live guide. They are too large to ship
// with the software, so they are played from the Hipersign website; the website's own copy plays them from beside it.
// 30 Dec 2026: on Sign Pro Cloud (…signpro.hipersign.com) they play from the cloud server's own copy (publish-guide.sh),
// so customers' viewing never loads the website; if that copy is missing, the guide falls back to the website.
window.GUIDE_VIDEO_BASE = window.GUIDE_VIDEO_BASE || (/(^|\.)signpro\.hipersign\.com$/.test(location.hostname) ? 'https://signpro.hipersign.com/guide/videos/' : 'https://hipersign.com/guides/videos/');
window.GUIDE_PRODUCTS.wall.videos = [['control', { en: 'Security control room', ar: 'غرفة التحكم الأمني', zh: '安保监控室' }, 'Wall-Pro'],
  ['ops', { en: 'Operations centre', ar: 'مركز العمليات', zh: '运营中心' }, 'Wall-Pro'], ['admin', { en: 'IT office', ar: 'مكتب تقنية المعلومات', zh: 'IT 办公室' }, 'Wall-Pro']];
window.GUIDE_PRODUCTS.sign.videos = [['lobby', { en: 'Hotel lobby', ar: 'ردهة فندق', zh: '酒店大堂' }, 'Sign-Pro'],
  ['restaurant', { en: 'Restaurant', ar: 'مطعم', zh: '餐厅' }, 'Sign-Pro'], ['retail', { en: 'Retail shop', ar: 'متجر تجزئة', zh: '零售店' }, 'Sign-Pro'],
  ['office', { en: 'Corporate office', ar: 'مكتب شركة', zh: '企业办公室' }, 'Sign-Pro'], ['admin', { en: 'Head office', ar: 'المكتب الرئيسي', zh: '总部' }, 'Sign-Pro']];
