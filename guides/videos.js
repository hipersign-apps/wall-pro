// 29 Dec 2026: the guide videos (a voice in each language), one per place of the live guide. They are too large to ship
// with the software, so they are played from the Hipersign website; the website's own copy plays them from beside it.
window.GUIDE_VIDEO_BASE = window.GUIDE_VIDEO_BASE || 'https://hipersign.com/guides/videos/';
window.GUIDE_PRODUCTS.wall.videos = [['control', { en: 'Security control room', ar: 'غرفة التحكم الأمني', zh: '安保监控室' }, 'Wall-Pro'],
  ['ops', { en: 'Operations centre', ar: 'مركز العمليات', zh: '运营中心' }, 'Wall-Pro'], ['admin', { en: 'IT office', ar: 'مكتب تقنية المعلومات', zh: 'IT 办公室' }, 'Wall-Pro']];
window.GUIDE_PRODUCTS.sign.videos = [['lobby', { en: 'Hotel lobby', ar: 'ردهة فندق', zh: '酒店大堂' }, 'Sign-Pro'],
  ['restaurant', { en: 'Restaurant', ar: 'مطعم', zh: '餐厅' }, 'Sign-Pro'], ['retail', { en: 'Retail shop', ar: 'متجر تجزئة', zh: '零售店' }, 'Sign-Pro'],
  ['office', { en: 'Corporate office', ar: 'مكتب شركة', zh: '企业办公室' }, 'Sign-Pro'], ['admin', { en: 'Head office', ar: 'المكتب الرئيسي', zh: '总部' }, 'Sign-Pro']];
