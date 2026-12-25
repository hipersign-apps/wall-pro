// Hipersign Queue Pro: words, small helpers and the queue's rules for the pages. The server decides (server/Queue.cs);
// the pages use the same order and wait estimate to explain and to try things out. tools/queue-test.py checks both agree.
const $=s=>document.querySelector(s),h=x=>String(x??'').replace(/[&<>"']/g,c=>({'&':'&amp;','<':'&lt;','>':'&gt;','"':'&quot;',"'":'&#39;'}[c]));
let cur='en';const LI={en:0,ar:1,zh:2},LN={en:'English',ar:'العربية',zh:'简体中文'},missT=new Set();
const n3=a=>!a?'':a[LI[cur]]||a.find(x=>x)||'';
function t(s,v){let r=cur==='en'?s:I18NQ[s]?.[LI[cur]-1];if(r==null){missT.add(s);r=s}return v?r.replace(/\{(\w+)\}/g,(_,k)=>v[k]??''):r}
// messages from the server, some with a name or a number in them
function te(m){if(I18NQ[m]||cur==='en')return t(m);for(const [re,k] of [[/^Please fill in: (.+)$/,'Please fill in: {a}'],[/^(.+) is working at this counter\.$/,'{a} is working at this counter.'],[/^The Queue Pro licence is for (\d+) open counters\. Close one, or ask your supplier for more\.$/,'The Queue Pro licence is for {a} open counters. Close one, or ask your supplier for more.'],[/^The Queue Pro licence has ended/,'The Queue Pro licence has ended, so changes are locked. Renew it under System → Licence, or ask your supplier.']]){const x=m.match(re);if(x)return t(k,{a:x[1]})}return t(m)}
const inL=(l,f)=>{const o=cur;cur=l;try{return f()}finally{cur=o}},dirOf=l=>l==='ar'?'rtl':'ltr';
const hm=m=>{m=Math.floor(m);return String(Math.floor(m/60)%24).padStart(2,'0')+':'+String(m%60).padStart(2,'0')};
const mn=x=>x==null?'–':x<1?t('under 1 min'):t('{n} min',{n:Math.round(x)}),ab=e=>e==null?t('no open counter'):e<1?t('under 1 min'):t('about {n}',{n:mn(e)});
const CLS={std:['Standard','عادي','普通'],senior:['Senior or pregnant','كبار السن أو حامل','老人或孕妇'],access:['Accessible service','خدمة ذوي الإعاقة','无障碍服务'],vip:['VIP','كبار العملاء','贵宾'],urgent:['Urgent','عاجل','紧急']};
const CH={kiosk:['Kiosk','الكشك','自助机'],phone:['Phone (QR or web)','الهاتف (رمز أو ويب)','手机（扫码/网页）'],chat:['WhatsApp chat','محادثة واتساب','WhatsApp 聊天'],desk:['Reception','الاستقبال','前台'],booked:['Appointment','موعد','预约']};
const MODE={here:['In person','حضوري','到场'],video:['Video call','مكالمة فيديو','视频通话'],back:['Call me back','اتصلوا بي','电话回拨']};
const IC={over:'M4 13h6V4H4zM14 20h6V4h-6zM4 20h6v-3H4z',kiosk:'M7 3h10v12H7zM12 15v4M8 21h8M10 7h4M10 10h4',phone:'M8 3h8v18H8zM11 18h2',tv:'M3 5h18v11H3zM8 20h8',count:'M4 20v-6h16v6M8 14V8h8v6M12 4v4',desk:'M3 18h18M5 18a7 7 0 0114 0M12 11V8M10 8h4',cal:'M4 6h16v14H4zM4 10h16M8 3v4M16 3v4',flow:'M5 6h5v5H5zM14 13h5v5h-5zM10 8.5h6V13',rule:'M4 7h10M18 7h2M4 17h2M10 17h10M16 5v4M8 15v4',plan:'M4 19V5M4 19h16M7 15l4-5 3 3 5-7',rep:'M5 20V10M12 20V4M19 20v-7',site:'M12 21s7-6 7-11a7 7 0 10-14 0c0 5 7 11 7 11zM12 12a2 2 0 100-4 2 2 0 000 4z',gear:'M12 15a3 3 0 100-6 3 3 0 000 6zM12 3v3M12 18v3M3 12h3M18 12h3M5.6 5.6l2.1 2.1M16.3 16.3l2.1 2.1M5.6 18.4l2.1-2.1M16.300 7.700l2.100-2.100',bell:'M6 16V11a6 6 0 0112 0v5l2 2H4zM10 21h4',star:'M12 3l2.8 5.8 6.2.9-4.500 4.400 1 6.300L12 17.400 6.500 20.400l1-6.300L3 9.700l6.200-.9z',vol:'M4 10v4h4l5 4V6l-5 4zM17 9a4 4 0 010 6',next:'M5 12h14M13 6l6 6-6 6',x:'M6 6l12 12M18 6L6 18',up:'M12 19V5M6 11l6-6 6 6',spark:'M12 3l2 6 6 2-6 2-2 6-2-6-6-2 6-2z',help:'M12 21a9 9 0 100-18 9 9 0 000 18zM9.500 9.500a2.500 2.500 0 114 2c-1 .7-1.500 1.200-1.500 2.500M12 17v.01',link:'M10 14a4 4 0 005.700 0l3-3a4 4 0 00-5.700-5.700l-1 1M14 10a4 4 0 00-5.700 0l-3 3a4 4 0 005.700 5.700l1-1',msg:'M4 5h16v11H9l-5 4z'};
const ic=(k,c='')=>`<svg class="i ${c}" viewBox="0 0 24 24" aria-hidden="true"><path d="${IC[k]}"/></svg>`;
const b=(a,l,c='',i='',x='')=>`<button type="button" class="b ${c}" data-a="${h(a)}" ${x}>${i?ic(i):''}${l}</button>`;
const sw=(a,on,l,dis)=>`<button type="button" class="sw ${on?'on':''}" role="switch" aria-checked="${!!on}" aria-label="${h(l)}" data-a="${h(a)}" ${dis?'disabled':''}></button>`;
const pl=(x,c='')=>`<span class="pl ${c}">${x}</span>`,opt=(v,l,s)=>`<option value="${h(v)}" ${String(v)===String(s)?'selected':''}>${h(l)}</option>`;
const toast=x=>{const e=$('#toast');e.textContent=x;e.classList.add('on');clearTimeout(toast.t);toast.t=setTimeout(()=>e.classList.remove('on'),3200)};
const get=k=>{try{return localStorage.getItem(k)}catch{return null}},put=(k,v)=>{try{v==null?localStorage.removeItem(k):localStorage.setItem(k,v)}catch{}};
async function call(url,body,o={}){let r;try{r=await fetch(url,{method:o.method||(body?'POST':'GET'),credentials:'same-origin',headers:{...(body?{'Content-Type':'application/json'}:{}),...(o.key?{'X-Queue-Key':o.key}:{})},body:body?JSON.stringify(body):undefined,signal:o.signal})}catch(e){if(e.name==='AbortError')throw e;const x=new Error('No connection to the server.');x.off=true;throw x}
  const d=(r.headers.get('content-type')||'').includes('json')?await r.json():null;if(!r.ok){const e=new Error(d?.error||(r.status===429?'Please wait a moment.':'Something went wrong. Please try again.'));e.status=r.status;throw e}return d}
function qrSvg(x){const q=qrcode(0,'M');q.addData(x);q.make();const n=q.getModuleCount();let p='';for(let r=0;r<n;r++)for(let c=0;c<n;c++)if(q.isDark(r,c))p+=`M${c} ${r}h1v1h-1z`;return`<svg viewBox="-2 -2 ${n+4} ${n+4}" class="qr" role="img" aria-label="QR"><rect x="-2" y="-2" width="${n+4}" height="${n+4}" fill="#fff"/><path d="${p}" fill="#000"/></svg>`}

/* ---- the branch as the server sends it; S.now runs on between answers ---- */
let S=null;const BIN=30,BINS=48;
function merge(d){if(d.full||!S||S.id!==d.cfg?.id&&d.cfg)S={tk:[],ap:[],days:[]};if(d.cfg)Object.assign(S,d.cfg);if(!d.full&&d.day!==S.day)S.tk=[];const m=new Map(S.tk.map((x,i)=>[x.id,i]));for(const x of d.tk||[])m.has(x.id)?S.tk[m.get(x.id)]=x:S.tk.push(x);if(d.ap)S.ap=d.ap;if(d.days)S.days=d.days;for(const k of['rev','now','day','calls','ev','prio','alert','occ','joinOpen','cn','speed'])S[k]=d[k];S.at=performance.now();S.n0=S.now}
const tickNow=()=>{if(S)S.now=S.n0+Math.min(90,(performance.now()-S.at)/1000)*(S.demo?S.speed:1)/60};
const T=id=>S.tk.find(x=>x.id===id),live=()=>S.tk.filter(x=>x.st==='wait'),svcOf=x=>S.svc[x.s],svcs=()=>S.svc.map((s,i)=>[i,s]).filter(x=>!x[1].del),cns=()=>S.cn.map((c,i)=>[i,c]).filter(x=>!x[1].del),jrs=()=>S.jr.map((j,i)=>[i,j]).filter(x=>!x[1].del);
const pt=i=>S.cn[i]?.label||n3(S.pt)+' '+S.cn.slice(0,i+1).filter(c=>!c.del).length;
const hoursToday=()=>{const x=S.demo?{o:480,c:1080}:S.hours[new Date(S.day+'T12:00').getDay()];return[Math.floor(x.o/BIN),Math.ceil(x.c/BIN)]};

/* ---- smart order: every point has a reason ---- */
function why(x){const r=S.rules,w=Math.max(0,S.now-x.tq),o=[['Minutes waited',w]];if(x.cls!=='std')o.push([CLS[x.cls][0],r[x.cls]]);if(x.ap&&S.now>=x.ap-5)o.push(['Appointment time reached',r.booked]);if(x.hist.length)o.push(['Next step of a visit',r.journey]);if(w>r.sla)o.push(['Over the waiting target',(w-r.sla)*r.esc]);if(x.back)o.push(['Asked for more time',-x.back]);if(x.top)o.push(['Moved up by staff',300]);return o}
const score=x=>S.set.smart?why(x).reduce((a,y)=>a+y[1],0):S.now-x.tq+(x.top?300:0),can=(c,x,i)=>x.only!=null?x.only===i:c.sk.includes(x.s);
function order(i){const c=S.cn[i];let q=live().filter(x=>i==null||can(c,x,i)).map(x=>[score(x),x]).sort((a,z)=>z[0]-a[0]).map(x=>x[1]);
  if(i!=null&&S.set.smart&&S.rules.fair&&S.prio>=S.rules.fair&&q.length>1){const old=q.filter(x=>x.cls!=='urgent').sort((a,z)=>a.tq-z.tq)[0];if(old&&q[0].cls!=='urgent'){q=q.filter(x=>x!==old);q.unshift(old);q.guard=true}}return q}
function eta(me,q=order()){const f=S.cn.map(c=>{if(!c.open||c.del)return 1e9;let x=S.now+(c.pause?5:0);const k=c.cur!=null&&T(c.cur);if(k){const a=S.svc[k.s].avg;x=S.now+(k.st==='serving'?Math.max(a*.25,a-(S.now-k.ts)):a)}return x});
  for(const x of q){let z=-1;S.cn.forEach((c,i)=>{if(c.open&&!c.del&&can(c,x,i)&&(z<0||f[i]<f[z]))z=i});if(x===me)return z<0?null:Math.max(0,f[z]-S.now);if(z>=0)f[z]+=S.svc[x.s].avg+.5}return null}
const etaS=s=>{const g={id:-1,s,cls:'std',tq:S.now,hist:[],only:null,back:0};return eta(g,[...order(),g])},ahead=x=>Math.max(0,order().filter(y=>y.s===x.s).indexOf(x));

/* ---- numbers ---- */
function stats(){const d=S.tk.filter(x=>x.w1!=null),w=live(),av=a=>a.length?a.reduce((x,y)=>x+y,0)/a.length:0,r=S.tk.filter(x=>x.rate);
  return{wait:w.length,avgW:av(d.map(x=>x.w1)),long:w.length?Math.max(...w.map(x=>S.now-x.tq)):0,sla:d.length?100*d.filter(x=>x.w1<=S.rules.sla).length/d.length:100,done:S.tk.filter(x=>x.st==='done').length,left:S.tk.filter(x=>x.st==='left').length,nos:S.tk.filter(x=>x.st==='noshow').length,all:S.tk.length,csat:av(r.map(x=>x.rate)),inside:Math.max(0,S.occ+S.tk.filter(x=>['wait','called','serving','hold'].includes(x.st)&&x.mode==='here').reduce((a,x)=>a+x.grp,0))}}
const todayRow=()=>{const a=Array(BINS).fill(0);for(const x of S.tk)a[Math.max(0,Math.min(47,Math.floor(x.t0/BIN)))]++;return a};
// the usual day: earlier days with the same weekday if there are any, else all earlier days
function forecast(){const wd=new Date(S.day+'T12:00').getDay();let ds=S.days.filter(d=>d.wd===wd||d.wd===-1);if(ds.length<2)ds=S.days;ds=ds.slice(0,8);const m=Array.from({length:BINS},(_,i)=>ds.reduce((a,d)=>a+d.a[i],0)/(ds.length||1)),today=todayRow(),k=Math.min(47,Math.floor(S.now/BIN));let a=0,u=0;for(let i=0;i<k;i++){a+=today[i];u+=m[i]}const f=ds.length?Math.max(.7,Math.min(1.4,u>5?a/u:1)):0;return{usual:m,today,f,k,n:ds.length,next:m.map((x,i)=>i<k?today[i]:x*f)}}
function erlang(l,mu,c){const a=l/mu;if(c<=a)return Infinity;let s=1,x=1;for(let n=1;n<c;n++){x*=a/n;s+=x}x*=a/c;const p=x*c/(c-a);return p/(s+p)/(c*mu-l)}
// average minutes at a counter: what was measured today when there is enough of it, else the set-up
const meanS=()=>{let n=0,m=0;for(const x of S.tk)for(const z of x.hist)if(z.te>z.ts&&z.ts){n++;m+=z.te-z.ts}if(n>=20)return m/n*(1+(S.tk.reduce((a,x)=>a+x.hist.length,0)/Math.max(1,S.tk.filter(x=>x.hist.length).length)-1))+.7;const v=svcs().map(x=>x[1]);return v.reduce((a,s)=>a+s.avg*s.sh,0)/v.reduce((a,s)=>a+s.sh,0)+.7};
function need(perBin,target=S.rules.sla/3){let c=1;while(c<80&&erlang(perBin/BIN||.001,1/meanS(),c)>target)c++;return c}
function whatIf(c,da,ds){const F=forecast(),ms=meanS()*(1+ds/100),end=hoursToday()[1]*BIN;let sd=4242,W=0,N=0,P=0,E=0,O=0;const rnd=()=>{sd=(sd*1664525+1013904223)%4294967296;return sd/4294967296},ex=m=>-Math.log(1-rnd())*m;
  for(let r=0;r<60;r++){const f=Array.from({length:c},()=>S.now+rnd()*ms),arr=live().map(x=>x.tq);let x=S.now;while(x<end-10){const i=Math.min(47,Math.floor(x/BIN)),g=ex(BIN/Math.max(.05,F.next[i]*(1+da/100)));x+=g;if(x<end-10)arr.push(x)}
    const st=[];for(const a of arr){let j=0;for(let i=1;i<c;i++)if(f[i]<f[j])j=i;const s0=Math.max(a,f[j]);st.push(s0);f[j]=s0+(ex(ms)+ex(ms)+ex(ms))/3;W+=s0-Math.max(a,S.now);N++;if(s0-a<=S.rules.sla)O++}
    let pk=0;arr.forEach((a,i)=>{let q=0;for(let k=Math.max(0,i-80);k<=i;k++)if(st[k]>a)q++;pk=Math.max(pk,q)});P+=pk;E+=arr.length?Math.max(...f):S.now}return{w:N?W/N:0,peak:P/60,end:E/60,ok:N?100*O/N:100}}
/* ---- suggestions: each has a reason and one press to do it ---- */
function advice(){const o=[],q=order(),sla=S.rules.sla,by=svcs().filter(x=>x[1].on).map(([i])=>({i,n:q.filter(x=>x.s===i).length,e:etaS(i)})),bad=by.filter(x=>x.n&&(x.e==null||x.e>sla*.8)).sort((a,z)=>(z.e??999)-(a.e??999))[0];
  if(bad){const cl=cns(),shut=cl.find(([,c])=>!c.open&&c.sk.includes(bad.i)),any=cl.find(([,c])=>!c.open),pick=(shut||any)?.[0],test=(f,u)=>{f();const e=etaS(bad.i);u();return e};
    if(pick!=null){const c=S.cn[pick],had=c.sk.includes(bad.i),e=test(()=>{c.open=true;had||c.sk.push(bad.i)},()=>{c.open=false;had||c.sk.pop()});o.push({k:'open',c:pick,s:bad.i,a:bad.e,b:e})}
    let best=null;for(const[i,c]of cl){if(!c.open||c.sk.includes(bad.i))continue;const e=test(()=>c.sk.push(bad.i),()=>c.sk.pop());if(e!=null&&(best==null||e<best.b))best={k:'skill',c:i,s:bad.i,a:bad.e,b:e}}if(best&&(bad.e==null||best.b<bad.e-2))o.push(best)}
  const lg=q.slice().sort((a,z)=>a.tq-z.tq)[0];if(lg&&S.now-lg.tq>sla*1.3&&!lg.top)o.push({k:'top',id:lg.id,no:lg.no,a:S.now-lg.tq});
  const F=forecast(),z=F.k+1;if(F.n&&z<hoursToday()[1]){const nd=need(F.next[z]),op=cns().filter(x=>x[1].open).length;if(nd>op)o.push({k:'peak',t:z*BIN,n:nd,op,a:F.next[z]})}return o}
/* ---- finds the service from plain words (same as the server) ---- */
function matchSvc(list,q){q=q.toLowerCase();let z=-1,m=0;for(const s of list){let k=0;for(const w of(s.n.join(' ')+' '+(s.kw||'')).toLowerCase().split(/\s+/))if(w.length>1&&!['and','the','في','من'].includes(w)&&(q.includes(w)||(w.length>4&&q.includes(w.slice(0,4)))))k+=w.length;if(k>m){m=k;z=s.i}}return z}
const ALR=['Please leave the building calmly by the nearest exit.','The system is paused for a few minutes. Please keep your ticket.','We are closing in 15 minutes.'],alertT=x=>/^#\d$/.test(x)?t(ALR[+x[1]]||''):x;
// screens and phones know their language's name of a counter from the server: [English, Arabic, Chinese]
const spell=(no,c,l)=>inL(l,()=>t('Ticket {n}, please go to {c}.',{n:[...no].join(' '),c:n3(c)}));
const ARR=()=>dirOf(cur)==='rtl'?' ← ':' → ';
