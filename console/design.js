// 12 Dec 2026: Sign Pro slides made in the designer. One drawing routine for the screens (signage.html), the editor and
// the console's thumbnails, so a slide looks the same everywhere. Sizes are in percent of the slide: positions of its
// width and height, text and corners of its height, so a slide fits any screen of its shape (and the font follows the
// size of the part it plays in). Fonts are served by the controller (/vendor/fonts), so screens work offline.
(function () {
  const SCRIPTS = "'HS Malayalam','HS Tamil','HS Devanagari','HS Arabic'";
  const FONTS = {
    poppins: { name: 'Modern (Poppins)', css: `'HS Poppins',${SCRIPTS},system-ui,sans-serif` },
    noto: { name: 'Clean (Noto Sans)', css: `'HS Noto',${SCRIPTS},system-ui,sans-serif` },
    playfair: { name: 'Elegant (Playfair)', css: `'HS Playfair',${SCRIPTS},Georgia,serif` },
    bebas: { name: 'Bold headline (Bebas Neue)', css: `'HS Bebas',${SCRIPTS},Impact,sans-serif` },
  };
  const BRAND0 = { logo: '', font: 'poppins', colors: ['#0f2a5c', '#1f6feb', '#f2a20c', '#111827', '#ffffff'] };
  const fontCss = (f, brand) => (FONTS[f === 'brand' || !f ? (brand && brand.font) || 'poppins' : f] || FONTS.poppins).css;
  let fontsLinked = false;
  function linkFonts() {
    if (fontsLinked || typeof document === 'undefined') return; fontsLinked = true;
    if (document.querySelector('link[href="/vendor/fonts/fonts.css"]')) return;
    const l = document.createElement('link'); l.rel = 'stylesheet'; l.href = '/vendor/fonts/fonts.css'; document.head.appendChild(l);
  }
  const esc = s => String(s == null ? '' : s).replace(/[&<>"']/g, c => ({ '&': '&amp;', '<': '&lt;', '>': '&gt;', '"': '&quot;', "'": '&#39;' })[c]);
  const num = (v, d) => (typeof v === 'number' && isFinite(v) ? v : d);

  function setSrc(img, src, ctx) {
    if (!src) return false;
    const u = ctx && ctx.media ? ctx.media(src) : '/api/media/' + encodeURIComponent(src) + '/file';
    if (u && typeof u.then === 'function') u.then(x => { if (x) img.src = x; }).catch(() => { }); else if (u) img.src = u; else return false;
    return true;
  }

  // Text that is too big for its box gets smaller until it fits (never below a third of its size).
  // The text is measured in an inner wrapper: centred flex content that overflows upwards is not counted by scrollHeight.
  function shrink(box, base, inner) {
    let s = base; box.style.fontSize = s + 'em'; if (!box.clientHeight) return;
    const cs = getComputedStyle(box), padV = parseFloat(cs.paddingTop) + parseFloat(cs.paddingBottom), padH = parseFloat(cs.paddingLeft) + parseFloat(cs.paddingRight);
    const over = () => inner.scrollHeight > box.clientHeight - padV + 1 || inner.scrollWidth > box.clientWidth - padH + 1;
    for (let i = 0; i < 28 && s > base / 3 && over(); i++) { s *= 0.93; box.style.fontSize = s + 'em'; }
  }

  function element(e, ctx, brand) {
    const d = document.createElement('div'); d.className = 'hsd-el hsd-' + e.type; d.dataset.id = e.id || '';
    d.style.cssText = `position:absolute;left:${num(e.x, 0)}%;top:${num(e.y, 0)}%;width:${num(e.w, 20)}%;height:${num(e.h, 10)}%;box-sizing:border-box;overflow:hidden;` +
      `border-radius:${num(e.radius, 0)}em;opacity:${num(e.opacity, 100) / 100};` + (e.fill ? `background:${e.fill};` : '');
    const color = e.color || '#ffffff', font = fontCss(e.font, brand);
    if (e.type === 'text') {
      const t = document.createElement('div');
      t.style.cssText = `width:100%;height:100%;box-sizing:border-box;padding:${e.fill ? '.25em .45em' : '0'};display:flex;flex-direction:column;justify-content:${{ top: 'flex-start', bottom: 'flex-end' }[e.valign] || 'center'};` +
        `text-align:${e.align || 'left'};color:${color};font-family:${font};font-weight:${e.weight || 600};line-height:1.12;white-space:pre-wrap;overflow-wrap:anywhere;unicode-bidi:plaintext;` + (e.shadow ? 'text-shadow:0 .04em .12em rgba(0,0,0,.55);' : '');
      const tx = document.createElement('div'); tx.textContent = e.text || ''; tx.style.unicodeBidi = 'plaintext'; t.appendChild(tx); d.appendChild(t); d._fit = () => shrink(t, num(e.size, 6), tx);
      t.style.fontSize = num(e.size, 6) + 'em';
    } else if (e.type === 'prices') {
      const t = document.createElement('div');
      t.style.cssText = `width:100%;height:100%;box-sizing:border-box;padding:${e.fill ? '.3em .5em' : '0'};display:flex;flex-direction:column;justify-content:center;color:${color};font-family:${font};line-height:1.1`;
      const tx = document.createElement('div'); tx.style.cssText = 'display:grid;height:100%;align-content:space-evenly;gap:.3em'; t.appendChild(tx);
      // 16 Dec 2026: rows in Arabic (or Hebrew, Urdu) read right to left: name on the right, price on the left.
      tx.innerHTML = (e.rows || []).map(r => `<div style="display:flex;align-items:baseline;gap:.35em${/[\u0590-\u08ff]/.test(r.name || '') ? ';direction:rtl' : ''}"><div style="min-width:0"><div style="font-weight:${e.weight || 600}">${esc(r.name)}</div>${r.note ? `<div style="font-size:.55em;opacity:.8;font-weight:400">${esc(r.note)}</div>` : ''}</div>` +
        `<div style="flex:1;border-bottom:.08em dotted currentColor;opacity:.45;transform:translateY(-.25em)"></div><div style="font-weight:800;color:${e.accent || color};white-space:nowrap">${esc(r.price)}</div></div>`).join('');
      d.appendChild(t); d._fit = () => shrink(t, num(e.size, 4.5), tx); t.style.fontSize = num(e.size, 4.5) + 'em';
    } else if (e.type === 'image' || e.type === 'logo') {
      const src = e.type === 'logo' ? (e.src || (brand && brand.logo)) : e.src;
      const img = document.createElement('img'); img.alt = ''; img.style.cssText = `width:100%;height:100%;display:block;object-fit:${e.type === 'logo' ? 'contain' : e.fit || 'cover'}`;
      if (setSrc(img, src, ctx)) d.appendChild(img);
      else if (ctx && ctx.edit) { d.style.background = 'repeating-linear-gradient(45deg,#ffffff22 0 .6em,#ffffff10 .6em 1.2em)'; d.style.outline = '.1em dashed #ffffff88'; d.innerHTML = `<div style="display:grid;place-items:center;height:100%;color:#fff;font:600 2.2em system-ui;opacity:.8">${e.type === 'logo' ? 'Logo (Brand kit)' : 'Choose a picture'}</div>`; }
    } else if (e.type === 'qr') {
      d.style.background = e.fill || '#ffffff'; d.style.padding = '.6em';
      try { const q = qrcode(0, 'M'); q.addData(e.url || 'https://hipersign.com'); q.make(); d.innerHTML = q.createSvgTag({ cellSize: 4, margin: 0, scalable: true }); const s = d.firstElementChild; s.style.width = '100%'; s.style.height = '100%'; s.querySelectorAll('path,rect').forEach(p => { if (p.getAttribute('fill') !== '#ffffff' && p.getAttribute('fill') !== 'white') p.setAttribute('fill', e.color || '#000000'); }); }
      catch (er) { d.textContent = 'QR'; }
    } else if (e.type === 'shape') {
      if (!e.fill) d.style.background = color;
    }
    return d;
  }

  /** Draws a design into el (which it fills). ctx: { media(id) → url or promise, brand, edit }. Returns { fit(), stop() }. */
  function render(el, design, ctx) {
    linkFonts(); ctx = ctx || {}; const brand = Object.assign({}, BRAND0, ctx.brand || {}); const D = design || {};
    const root = document.createElement('div'); root.className = 'hsd-root';
    root.style.cssText = `position:absolute;top:0;right:0;bottom:0;left:0;overflow:hidden;background:${D.bg || '#0f2a5c'};font-size:10px;container-type:size`;
    if (D.bgSrc) { const img = document.createElement('img'); img.alt = ''; img.style.cssText = 'position:absolute;top:0;right:0;bottom:0;left:0;width:100%;height:100%;object-fit:cover'; if (setSrc(img, D.bgSrc, ctx)) root.appendChild(img);
      if (D.bgDim) { const m = document.createElement('div'); m.style.cssText = `position:absolute;top:0;right:0;bottom:0;left:0;background:#000;opacity:${Math.min(85, D.bgDim) / 100}`; root.appendChild(m); } }
    const els = (D.els || []).map(e => element(e, ctx, brand)); els.forEach(x => root.appendChild(x));
    el.appendChild(root);
    const fit = () => { const h = root.clientHeight; if (!h) return; root.style.fontSize = h / 100 + 'px'; els.forEach(x => x._fit && x._fit()); };
    fit(); let ro = null;
    if (typeof ResizeObserver !== 'undefined') { ro = new ResizeObserver(() => fit()); ro.observe(root); }
    // Fonts arrive after the first drawing (Malayalam, Tamil... only when such text is shown): fit again then.
    if (document.fonts) { document.fonts.ready.then(fit).catch(() => { }); const lf = () => fit(); document.fonts.addEventListener('loadingdone', lf); const st0 = ro; ro = { disconnect() { if (st0) st0.disconnect(); document.fonts.removeEventListener('loadingdone', lf); } }; }
    return { root, fit, stop() { if (ro) ro.disconnect(); } };
  }

  // ---- ready-made slides; colours come from the brand kit when the slide is made ----
  let n = 0; const id = () => 'e' + (++n).toString(36) + Math.random().toString(36).slice(2, 6);
  const T = (o) => Object.assign({ id: id(), x: 0, y: 0, w: 50, h: 10, radius: 0, opacity: 100, font: 'brand' }, o);
  function templates(b) {
    b = Object.assign({}, BRAND0, b || {}); const [P, S, A, K, L] = b.colors.concat(BRAND0.colors.slice(b.colors.length));
    const land = (bg, els) => ({ w: 1920, h: 1080, bg, bgSrc: '', bgDim: 0, els }), por = (bg, els) => ({ w: 1080, h: 1920, bg, bgSrc: '', bgDim: 0, els });
    return [
      { id: 'menu3', name: 'Menu: 3 dishes with pictures', d: land(K, [
        T({ type: 'text', text: "Today's specials", x: 4, y: 5, w: 70, h: 13, size: 9, weight: 800, color: L }),
        T({ type: 'logo', x: 82, y: 4, w: 14, h: 14 }),
        ...[0, 1, 2].map(i => T({ type: 'image', x: 4 + i * 31.5, y: 23, w: 29, h: 46, radius: 2 })),
        ...[['Chicken biryani', '₹180'], ['Paneer butter masala', '₹160'], ['Fresh lime soda', '₹60']].map(([nm, pr], i) => T({ type: 'prices', x: 4 + i * 31.5, y: 72, w: 29, h: 12, size: 4.4, color: L, accent: A, rows: [{ name: nm, price: pr, note: '' }] })),
        T({ type: 'shape', x: 0, y: 90, w: 100, h: 10, fill: P }),
        T({ type: 'text', text: 'Order at the counter · Open till 11 pm', x: 4, y: 90, w: 92, h: 10, size: 4.2, weight: 600, color: L, align: 'center' })]) },
      { id: 'menu6', name: 'Menu: price list (2 columns)', d: land(P, [
        T({ type: 'text', text: 'Menu', x: 5, y: 5, w: 60, h: 14, size: 11, weight: 800, color: L }),
        T({ type: 'logo', x: 82, y: 5, w: 13, h: 13 }),
        T({ type: 'prices', x: 5, y: 24, w: 41, h: 66, size: 4.6, color: L, accent: A, rows: [{ name: 'Masala dosa', price: '₹70', note: 'with chutney and sambar' }, { name: 'Idli (2)', price: '₹40', note: '' }, { name: 'Poori masala', price: '₹65', note: '' }] }),
        T({ type: 'prices', x: 54, y: 24, w: 41, h: 66, size: 4.6, color: L, accent: A, rows: [{ name: 'Filter coffee', price: '₹25', note: '' }, { name: 'Masala tea', price: '₹20', note: '' }, { name: 'Fresh juice', price: '₹60', note: 'seasonal fruit' }] })]) },
      { id: 'offer', name: 'Offer of the day', d: land(A, [
        T({ type: 'image', x: 50, y: 0, w: 50, h: 100 }),
        T({ type: 'text', text: 'TODAY ONLY', x: 5, y: 10, w: 42, h: 9, size: 5, weight: 800, color: K }),
        T({ type: 'text', text: '20% OFF', x: 5, y: 22, w: 44, h: 30, size: 20, weight: 800, color: L, shadow: true }),
        T({ type: 'text', text: 'On all biryanis and family meals', x: 5, y: 54, w: 42, h: 16, size: 5.5, weight: 600, color: K }),
        T({ type: 'text', text: 'Ask our staff', x: 5, y: 76, w: 24, h: 10, size: 4, weight: 700, color: L, fill: K, radius: 5, align: 'center' })]) },
      { id: 'welcome', name: 'Welcome a guest', d: land(P, [
        T({ type: 'logo', x: 41, y: 9, w: 18, h: 20 }),
        T({ type: 'text', text: 'Welcome', x: 10, y: 35, w: 80, h: 16, size: 13, weight: 800, color: L, align: 'center' }),
        T({ type: 'text', text: 'Mr. Rahul Menon and the team from Kochi Metro', x: 10, y: 54, w: 80, h: 14, size: 6, weight: 600, color: A, align: 'center' }),
        T({ type: 'text', text: 'We are glad to have you with us today', x: 10, y: 74, w: 80, h: 8, size: 3.8, weight: 400, color: L, align: 'center' })]) },
      { id: 'notice', name: 'Notice board', d: land(L, [
        T({ type: 'shape', x: 0, y: 0, w: 2.2, h: 100, fill: P }),
        T({ type: 'text', text: 'NOTICE', x: 7, y: 8, w: 40, h: 8, size: 4.5, weight: 800, color: S }),
        T({ type: 'text', text: 'Fire drill on Friday at 11 am', x: 7, y: 19, w: 86, h: 18, size: 9, weight: 800, color: K }),
        T({ type: 'text', text: 'Please leave the building by the nearest exit when the alarm sounds and gather at the front car park. The drill takes about 15 minutes.', x: 7, y: 42, w: 70, h: 36, size: 4.4, weight: 400, color: K, valign: 'top' }),
        T({ type: 'logo', x: 82, y: 78, w: 12, h: 14 })]) },
      { id: 'token', name: 'Now serving (token number)', d: land(K, [
        T({ type: 'text', text: 'Now serving', x: 5, y: 10, w: 90, h: 12, size: 8, weight: 600, color: L, align: 'center' }),
        T({ type: 'text', text: 'A 042', x: 15, y: 26, w: 70, h: 42, size: 30, weight: 800, color: A, align: 'center' }),
        T({ type: 'text', text: 'Counter 3', x: 30, y: 72, w: 40, h: 12, size: 6.5, weight: 700, color: K, fill: L, radius: 6, align: 'center' })]) },
      { id: 'events', name: 'Events today', d: land(P, [
        T({ type: 'text', text: "Today's events", x: 5, y: 6, w: 70, h: 12, size: 9, weight: 800, color: L }),
        T({ type: 'logo', x: 83, y: 5, w: 12, h: 13 }),
        T({ type: 'prices', x: 5, y: 24, w: 90, h: 64, size: 5, color: L, accent: A, rows: [{ name: 'Board meeting', price: '10:00', note: 'Conference room 2' }, { name: 'Training: new ERP', price: '14:00', note: 'Training hall' }, { name: 'Team dinner', price: '19:30', note: 'Rooftop' }] })]) },
      { id: 'birthday', name: 'Happy birthday', d: land(S, [
        T({ type: 'text', text: 'Happy birthday!', x: 8, y: 16, w: 50, h: 20, size: 11, weight: 800, color: L }),
        T({ type: 'text', text: 'Anjali Nair', x: 8, y: 40, w: 50, h: 14, size: 8, weight: 700, color: A }),
        T({ type: 'text', text: 'Wishing you a wonderful year from all of us', x: 8, y: 58, w: 48, h: 14, size: 4.2, weight: 400, color: L }),
        T({ type: 'image', x: 62, y: 12, w: 30, h: 76, radius: 4 })]) },
      { id: 'closed', name: 'Holiday / closed notice', d: land(K, [
        T({ type: 'logo', x: 44, y: 8, w: 12, h: 14 }),
        T({ type: 'text', text: 'We are closed on 25 December', x: 8, y: 30, w: 84, h: 24, size: 9.5, weight: 800, color: L, align: 'center' }),
        T({ type: 'text', text: 'Merry Christmas! We open again on 26 December at 9 am.', x: 12, y: 60, w: 76, h: 14, size: 4.8, weight: 400, color: A, align: 'center' })]) },
      { id: 'poster', name: 'Portrait offer poster', d: por(P, [
        T({ type: 'image', x: 0, y: 0, w: 100, h: 48 }),
        T({ type: 'text', text: 'Weekend offer', x: 7, y: 51, w: 86, h: 8, size: 4.4, weight: 700, color: A }),
        T({ type: 'text', text: 'Buy 1 get 1 free', x: 7, y: 60, w: 86, h: 18, size: 7.5, weight: 800, color: L }),
        T({ type: 'text', text: 'On all pizzas, Saturday and Sunday', x: 7, y: 79, w: 86, h: 7, size: 3, weight: 400, color: L }),
        T({ type: 'qr', x: 7, y: 88, w: 9, h: 9 * 1080 / 1920 * 1.0, url: 'https://example.com/order' }),
        T({ type: 'logo', x: 76, y: 88, w: 17, h: 9 })]) },
      { id: 'blank', name: 'Blank (landscape)', d: land(P, []) },
      { id: 'blankp', name: 'Blank (portrait)', d: por(P, []) },
    ];
  }
  window.HSDesign = { render, templates, FONTS, BRAND0, fontCss, newId: id };
})();
