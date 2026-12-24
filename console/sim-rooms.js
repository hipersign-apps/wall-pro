// 24 Dec 2026 (Adipoly: the Simulator): the Meet Pro and Book Pro parts of simulator.html.
// Meet Pro: the room's screen is the virtual wall; share this computer's screen as a guest's laptop would (the real
// share page), the room's welcome screen, the room control page, and a demo meeting layout.
// Book Pro: virtual door panels (the real door panel page, paired at once) on the simulator's demo room with today's
// meetings, or on this controller's own meeting room.
(function () {
  const $ = s => document.querySelector(s), $$ = s => [...document.querySelectorAll(s)];
  const esc = s => String(s ?? '').replace(/[&<>"]/g, c => ({ '&': '&amp;', '<': '&lt;', '>': '&gt;', '"': '&quot;' }[c]));
  async function api(m, p, b) { const r = await fetch(p, { method: m, credentials: 'same-origin', headers: b ? { 'Content-Type': 'application/json' } : {}, body: b ? JSON.stringify(b) : undefined });
    const t = await r.text(); let j = null; try { j = t ? JSON.parse(t) : null; } catch (e) { } if (!r.ok) throw new Error((j && (j.error || j.title)) || t || r.statusText); return j; }
  const say = t => { const e = $('#toast'); e.textContent = t; e.style.display = 'block'; clearTimeout(e._t); e._t = setTimeout(() => e.style.display = 'none', 3000); };
  const sim = async () => { const r = await api('GET', '/api/sim'); window.SIMSTATE = r; return r; };

  async function meet() {
    const S = await sim(), room = S.room || {}, code = room.code || '';
    const cards = [
      ['🖥 The room’s screen', 'The virtual wall below is the meeting room’s screen. Show the welcome screen guests see when they walk in, with the room’s name, Wi-Fi and share code.', '<button class="hb pri" data-m="welcome">Show the welcome screen</button>'],
      ['💻 Share as a guest', `A guest shares a laptop’s screen without a cable: open the share page, choose a screen or a tab, and it appears on the room’s screen.${code ? ` Room code <b>${esc(code)}</b>.` : ''}`, '<button class="hb pri" data-m="share">Share this computer’s screen</button>'],
      ['🎛 Room control', 'The touch panel on the meeting table: sources, layouts, sound, lights and the end of the meeting. Here it opens as on a tablet.', '<button class="hb" data-m="control">Open the room control</button>'],
      ['🎬 A meeting in progress', 'A demo layout with a presenter’s laptop, the room camera and a TV channel, all simulated.', '<button class="hb" data-m="demo">Put the meeting layout on the screen</button>']];
    $('#mCards').innerHTML = cards.map(c => `<div class="card"><h3>${c[0]}</h3><p>${c[1]}</p>${c[2]}</div>`).join('') + '<div class="card" id="mCtl" hidden><h3>Room control</h3><div id="mCtlF" style="position:relative;width:100%;aspect-ratio:16/10;border-radius:10px;overflow:hidden;outline:8px solid #1a1f2c;background:#000"></div></div>';
    $$('[data-m]').forEach(b => b.onclick = async () => { try {
      const m = b.dataset.m;
      if (m === 'welcome') { await api('POST', '/api/recall', { id: 'L-room' }); say('The welcome screen is on the room’s screen'); }
      if (m === 'share') open('/share?code=' + encodeURIComponent(code) + '&name=' + encodeURIComponent('Guest laptop (simulator)'), '_blank', 'width=980,height=760');
      if (m === 'control') { $('#mCtl').hidden = false; const f = $('#mCtlF'); if (!f.firstChild) { const i = document.createElement('iframe'); i.src = '/room'; i.title = 'Room control'; Object.assign(i.style, { position: 'absolute', left: 0, top: 0, width: '1280px', height: '800px', border: 0, transformOrigin: '0 0' }); f.appendChild(i);
        const fit = () => { i.style.transform = `scale(${f.clientWidth / 1280})`; }; new ResizeObserver(fit).observe(f); fit(); } $('#mCtl').scrollIntoView({ behavior: 'smooth', block: 'nearest' }); }
      if (m === 'demo') { let S2 = await sim(); if (!(S2.layouts || []).length) { await api('POST', '/api/sim/sources'); S2 = await sim(); }
        const l = S2.layouts.find(x => /meeting/i.test(x.name)) || S2.layouts[0]; await api('POST', '/api/recall', { id: l.id }); say('A meeting in progress, on the room’s screen'); }
    } catch (e) { say(e.message); } });
  }

  async function book() {
    const S = await sim(), P = S.panels || [];
    $('#bCards').innerHTML = `<div class="card"><h3>＋ A door panel for a demo room</h3><p>The simulator’s “Boardroom”, with three meetings today: the panel shows it free, then busy, the next meeting and the day’s list.</p><button class="hb pri" data-b="demo">Add a door panel</button></div>`
      + (S.only ? '' : `<div class="card"><h3>＋ A door panel for this meeting room</h3><p>The room this controller runs (${esc((S.room || {}).name || 'Meeting room')}), with its own calendar.</p><button class="hb" data-b="room">Add a door panel</button></div>`)
      + `<div class="card"><h3>Try it</h3><p>Touch Book now for 15, 30 or 60 minutes, end a meeting early or extend it. The colours and the meeting list change at once, and the booking shows in Book Pro.</p></div>`;
    $$('[data-b]').forEach(b => b.onclick = async () => { try { await api('POST', '/api/sim/doorpanel', b.dataset.b === 'room' ? { space: 'room' } : {}); say('Door panel added'); book(); } catch (e) { say(e.message); } });
    const box = $('#bDevs'), have = new Set();
    for (const p of P) { have.add(p.id); let d = box.querySelector(`[data-id="${p.id}"]`);
      if (!d) { d = document.createElement('div'); d.className = 'dev'; d.dataset.id = p.id;
        d.innerHTML = `<div class="nm"><b></b></div><div class="fr" style="width:512px;height:320px;border-radius:14px;outline:14px solid #23262f"><iframe title="Virtual door panel" style="width:1280px;height:800px;transform:scale(.4)"></iframe></div>
          <div class="acts"><button data-a="open">⛶ Full size</button><button data-a="rm">✕ Remove</button></div>`;
        box.appendChild(d); d.querySelector('iframe').src = '/door?simkey=' + encodeURIComponent(p.key);
        d.querySelector('[data-a=open]').onclick = () => open('/door?simkey=' + encodeURIComponent(p.key), '_blank');
        d.querySelector('[data-a=rm]').onclick = async () => { await api('DELETE', '/api/sim/panels/' + p.id); d.remove(); }; }
      d.querySelector('.nm b').textContent = p.name.replace(/^🧪 /, ''); }
    box.querySelectorAll('.dev').forEach(d => { if (!have.has(d.dataset.id)) d.remove(); });
  }
  window.SIMROOM = { meet, book };
  // The tab may already be open when this file arrives.
  const h = location.hash.slice(1); if (h === 'meet') meet(); if (h === 'book') book();
})();
