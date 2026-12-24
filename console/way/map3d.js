/* Hipersign Way Pro (24 Dec 2026): the 3D and 2D map. Draws a compiled venue (core.js), its route, visitors and labels.
   One drawing for both looks: 2D is the same scene seen from above with the walls laid flat. */
(function(root){'use strict';
const C=root.WayCore,{lerp,clamp,hyp,Curve,inside,simplify}=C;
/* ---------- mesh builder ---------- */
const hex=h=>{const n=parseInt(h.slice(1),16);return[(n>>16&255)/255,(n>>8&255)/255,(n&255)/255].map(c=>c<.04045?c/12.92:((c+.055)/1.055)**2.4)};
const mixHex=(a,b,t)=>{const p=h=>[1,3,5].map(i=>parseInt(h.slice(i,i+2),16)),x=p(a),y=p(b);return'#'+x.map((c,i)=>Math.round(lerp(c,y[i],t)).toString(16).padStart(2,'0')).join('')};
class Mesh3{constructor(){this.p=[];this.n=[];this.c=[]}
 quad(a,b,c,d,n,col){const ux=b[0]-a[0],uy=b[1]-a[1],uz=b[2]-a[2],vx=c[0]-a[0],vy=c[1]-a[1],vz=c[2]-a[2];const k=(uy*vz-uz*vy)*n[0]+(uz*vx-ux*vz)*n[1]+(ux*vy-uy*vx)*n[2];const o=k>=0?[a,b,c,a,c,d]:[a,c,b,a,d,c];for(const q of o){this.p.push(...q);this.n.push(...n);this.c.push(...col)}}
 box(x,y,z,w,h,d,r,col){col=typeof col==='string'?hex(col):col;const c=Math.cos(r),s=Math.sin(r),P=(lx,ly,lz)=>[x+lx*c+lz*s,y+ly,z-lx*s+lz*c],W=w/2,D=d/2,X=[c,0,-s],Z=[s,0,c],g=n=>n.map(v=>-v);
  this.quad(P(-W,h,-D),P(W,h,-D),P(W,h,D),P(-W,h,D),[0,1,0],col);this.quad(P(-W,0,D),P(W,0,D),P(W,h,D),P(-W,h,D),Z,col);this.quad(P(-W,0,-D),P(W,0,-D),P(W,h,-D),P(-W,h,-D),g(Z),col);this.quad(P(W,0,-D),P(W,0,D),P(W,h,D),P(W,h,-D),X,col);this.quad(P(-W,0,-D),P(-W,0,D),P(-W,h,D),P(-W,h,-D),g(X),col)}
 tube(a,b,r0,r1,n,col,cap=1){col=typeof col==='string'?hex(col):col;const A=new THREE.Vector3(...a),B=new THREE.Vector3(...b),d=B.clone().sub(A).normalize(),u=Math.abs(d.y)>.9?new THREE.Vector3(1,0,0):new THREE.Vector3(0,1,0),e=new THREE.Vector3().crossVectors(d,u).normalize(),f=new THREE.Vector3().crossVectors(d,e);
  const pt=(C,r,t)=>{const k=e.clone().multiplyScalar(Math.cos(t)*r).add(f.clone().multiplyScalar(Math.sin(t)*r)).add(C);return[k.x,k.y,k.z]};
  for(let i=0;i<n;i++){const t=i/n*6.2832,q=(i+1)/n*6.2832,m=(t+q)/2,no=e.clone().multiplyScalar(Math.cos(m)).add(f.clone().multiplyScalar(Math.sin(m)));this.quad(pt(A,r0,t),pt(A,r0,q),pt(B,r1,q),pt(B,r1,t),[no.x,no.y,no.z],col);if(cap&&r1>.01)this.quad([B.x,B.y,B.z],pt(B,r1,t),pt(B,r1,q),pt(B,r1,q),[d.x,d.y,d.z],col)}}
 cyl(x,y,z,r0,r1,h,n,col){this.tube([x,y,z],[x,y+h,z],r0,r1,n,col)}
 ball(x,y,z,r,col,sy=1){const N=7,K=4,c=hex(col),P=(i,j)=>{const a=i/N*6.2832,b=j/K*3.1416;return[x+Math.cos(a)*Math.sin(b)*r,y+Math.cos(b)*r*sy,z+Math.sin(a)*Math.sin(b)*r]};for(let j=0;j<K;j++)for(let i=0;i<N;i++){const a=(i+.5)/N*6.2832,b=(j+.5)/K*3.1416;this.quad(P(i,j),P(i+1,j),P(i+1,j+1),P(i,j+1),[Math.cos(a)*Math.sin(b),Math.cos(b),Math.sin(a)*Math.sin(b)],c)}}
 poly(pts,y0,y1,col,top){col=hex(col);const A=pts.reduce((s,p,i)=>{const q=pts[(i+1)%pts.length];return s+p[0]*q[1]-q[0]*p[1]},0)>0?1:-1;pts.forEach((p,i)=>{const q=pts[(i+1)%pts.length],l=hyp(p,q)||1;this.quad([p[0],y0,p[1]],[q[0],y0,q[1]],[q[0],y1,q[1]],[p[0],y1,p[1]],[(q[1]-p[1])/l*A,0,-(q[0]-p[0])/l*A],col)});if(top){for(const t of THREE.ShapeUtils.triangulateShape(pts.map(p=>new THREE.Vector2(p[0],p[1])),[])){const[a,b,c]=t.map(i=>[pts[i][0],y1,pts[i][1]]);this.quad(a,b,c,c,[0,1,0],col)}}}
 geo(){const g=new THREE.BufferGeometry();g.setAttribute('position',new THREE.Float32BufferAttribute(this.p,3));g.setAttribute('normal',new THREE.Float32BufferAttribute(this.n,3));g.setAttribute('color',new THREE.Float32BufferAttribute(this.c,3));return g}
 get empty(){return!this.p.length}}
/* ---------- furniture ---------- */
let seed=7;const rnd=()=>(seed=(seed*16807)%2147483647)/2147483647, pick=a=>a[Math.floor(rnd()*a.length)];
const POP=['#ef6a5a','#f2b134','#4bb3a4','#5b8def','#9a7cf0','#f08fb4','#f4efe6'];
function furnish(r,B,G){const{W,D,at}=r,col=r.col,fits=(x,z,w,d,a)=>{const c=Math.cos(a),s=Math.sin(a);for(const i of[-1,1])for(const j of[-1,1]){const lx=i*w*.46,lz=j*d*.46;if(!inside(r.poly,x+lx*c+lz*s,z-lx*s+lz*c))return false}return true};
 const b=(u,v,w,h,d,c,y=0)=>{if(w>2.4){const n=Math.ceil(w/1.4);for(let i=0;i<n;i++){const q=at(u-w/2+(i+.5)*w/n,v);if(fits(q.x,q.z,w/n,d,q.r))B.box(q.x,y,q.z,w/n+.04,h,d,q.r,c)}return}const q=at(u,v);if(fits(q.x,q.z,w,d,q.r))B.box(q.x,y,q.z,w,h,d,q.r,c)};
 const cy=(u,v,r0,h,c,y=0,n=10)=>{const q=at(clamp(u,.3,W-.3),v);if(fits(q.x,q.z,r0*2,r0*2,q.r))B.cyl(q.x,y,q.z,r0,r0,h,n,c)};
 const grid=(du,dv,v0,f,mu=1.2,mv=.8)=>{const nu=Math.floor((W-2*mu)/du)+1,nv=Math.floor((D-mv-v0)/dv)+1;for(let i=0;i<nu;i++)for(let j=0;j<nv;j++)f(W/2+(i-(nu-1)/2)*du,v0+j*dv,i,j)};
 const wood='#d9b48a',wh='#ffffff',dk='#4a4160',gy='#c9c4da';
 const plant=(u,v)=>{const q=at(u,v);if(!fits(q.x,q.z,.8,.8,q.r))return;B.cyl(q.x,0,q.z,.28,.34,.45,8,wh);B.ball(q.x,.95,q.z,.5,'#4fae78',1.2)};
 const K={
 shop(){grid(2.6,2.4,2.6,(u,v,i,j)=>{if((i+j)%3===2)b(u,v,1.3,.75,.8,wood);else{b(u,v,1.7,.08,.08,dk,1.3);for(let k=0;k<5;k++)b(u-.64+k*.32,v,.24,.85,.5,pick(POP),.42)}});b(W/2,D-.5,W-1.2,1.9,.45,mixHex(col,'#ffffff',.3));b(W-1.6,1.6,1.4,.95,.6,dk)},
 food(){grid(2.9,2.7,2,(u,v)=>{if(v>D-2.6)return;cy(u,v,.55,.75,wh);for(const[a,c]of[[-.95,0],[.95,0],[0,-.95],[0,.95]])b(u+a,v+c,.45,.45,.45,pick([wood,col,'#ef8f5a']))});b(W/2,D-1.7,Math.max(2,W-2),1,.6,wood);b(W/2,D-.4,Math.max(2,W-1.4),1.8,.4,'#6b4a3a')},
 grocer(){grid(3,D,2.4,(u,v)=>{const l=D-4.4;for(let s=0;s<l;s+=1.1)b(u,v+s,1.1,1.5,1,pick(POP))});grid(2.4,9,1.3,(u,v)=>b(u,v,.7,.9,1,dk));b(W/2,D-.5,W-1,1.7,.5,'#7cc7e8')},
 tech(){grid(3.2,2.8,2.4,(u,v)=>{b(u,v,2.1,.8,.95,wh);for(const k of[-.7,0,.7])b(u+k,v,.42,.06,.3,dk,.8)});b(W/2,D-.35,W-1.4,1.5,.2,'#2b2350',.5);b(W/2,D-.5,W*.4,1,.1,'#56b6f7',.8)},
 shelf(){grid(2.8,2.6,2.3,(u,v)=>{b(u,v,2,.2,.6,wh);for(let k=0;k<5;k++)b(u-.8+k*.4,v,.34,.5+rnd()*.6,.5,pick(POP),.2)});b(W/2,D-.4,W-1,2,.45,mixHex(col,'#ffffff',.35));b(1.6,1.4,1.6,1,.6,dk)},
 cinema(){for(let v=2.4,k=0;v<D-3;v+=1.5,k++)for(let u=1.2;u<W-1;u+=.85)b(u,v,.65,.85,.7,k%2?'#c84a5c':'#a83a50');b(W/2,D-.6,W-3,2,.15,wh,.4)},
 play(){for(let k=0;k<W*D/9;k++)cy(1+rnd()*(W-2),1.6+rnd()*(D-2.8),.35+rnd()*.5,.3+rnd()*1.3,pick(POP));for(let k=0;k<8;k++){const q=at(1+rnd()*(W-2),1.6+rnd()*(D-3));if(inside(r.poly,q.x,q.z))B.ball(q.x,.4,q.z,.4,pick(POP))}},
 ward(){grid(2.7,Math.max(4,D-4.2),2.2,(u,v)=>{b(u,v,1.15,.55,2.1,wh);b(u,v+.7,.8,.16,.45,'#bfe3f5',.55);b(u,v-.35,1.17,.05,1.2,col,.55);b(u+.95,v+.8,.4,.7,.4,wood)})},
 clinic(){grid(5,5.5,2.6,(u,v)=>{b(u-1,v+.6,1.7,.75,.8,wood);b(u-1,v+1.6,.55,.55,.55,dk);b(u+1.3,v+.4,.85,.6,2,wh);b(u+1.3,v+1.1,.7,.12,.45,col,.6)},2.4)},
 wait(){grid(.85,1.9,2,(u,v)=>{b(u,v,.65,.42,.6,col);b(u,v+.28,.65,.4,.12,col,.42)});plant(1,D-1);plant(W-1,D-1)},
 lab(){grid(W,2.4,2.4,(u,v)=>{b(W/2,v,W-2.2,.9,.8,wh);for(let u2=1.6;u2<W-1.4;u2+=.9)cy(u2,v,.12,.3,pick(POP),.9,6)})},
 counter(){b(W/2,D*.5,W-1.4,1.05,.7,wood);b(W/2,D*.5,W-1.4,.08,.85,wh,1.05);for(let u=1.5;u<W-1;u+=2){b(u,D*.5,.5,.4,.08,dk,1.13);if(D>4)b(u,D*.5+1.2,.55,.55,.55,col)}if(D>7){b(W/2,D-.4,W-1.4,1.7,.3,mixHex(col,'#ffffff',.3));for(let u=1.4;u<W-1;u+=1.3)b(u,1.8,.7,.42,.6,gy)}},
 pray(){grid(1,1.7,2,(u,v,i,j)=>b(u,v,.75,.04,1.3,(i+j)%2?'#4bb3a4':'#7ccabd'))},
 wc(){const n=Math.max(1,Math.floor((W-1)/1.3));for(let i=0;i<n;i++){const u=W/2+(i-(n-1)/2)*1.3;b(u,D-1,.5,.45,.6,wh);b(u+.62,D-1.1,.06,1.7,1.8,gy)}b(W/2,2.2,W-1.4,.85,.55,'#bfe3f5')},
 desks(){grid(3.2,3,2.4,(u,v)=>{b(u,v,2.4,.72,1.3,wh);for(const s of[-.6,.6]){b(u+s,v,.7,.42,.06,dk,.8);b(u+s,v+.95,.5,.5,.5,col);b(u+s,v-.95,.5,.5,.5,col)}})},
 meet(){const l=Math.max(1.6,W-4),d=Math.min(1.7,D*.25);b(W/2,D/2,l,.75,d,wood);for(let u=W/2-l/2+.5;u<W/2+l/2;u+=1){b(u,D/2-d/2-.6,.55,.5,.5,col);b(u,D/2+d/2+.6,.55,.5,.5,col)}b(W/2,D-.3,Math.min(3,W-2),1.2,.12,dk,.7)},
 class(){for(let v=2.2;v<D-3;v+=1.6){b(W/2,v+.45,W-2.6,.7,.45,wood);for(let u=1.8;u<W-1.6;u+=.95)b(u,v-.15,.5,.5,.5,col)}b(W/2,D-1.4,Math.min(7,W-2),.25,1.8,'#8a6a4a');b(W/2,D-.3,Math.min(8,W-2),1.7,.12,wh,.5)},
 gym(){grid(2.4,2.8,2.2,(u,v)=>{b(u,v,.9,.25,1.8,dk);b(u,v+.8,.8,1.2,.12,col,.25)})},
 gallery(){grid(4.6,4,3,(u,v,i,j)=>{if((i+j)%2){b(u,v,1.4,.9,1.4,wh);const q=at(u,v);B.ball(q.x,1.4,q.z,.55,pick(POP),1.3)}else b(u,v,2.8,1.9,.2,mixHex(col,'#ffffff',.55))});for(let u=1.6;u<W-1;u+=2.4)b(u,D-.2,1.5,1.1,.1,pick(POP),.8)},
 booth(){b(W/2,D-.35,W-.8,2.5,.25,col);b(.4,D*.6,.2,2.3,D*.7,mixHex(col,'#ffffff',.3));b(W*.32,2,1.8,1,.7,wh);cy(W*.68,D*.45,.5,.95,wood);b(W*.5,D-.6,W*.4,1.1,.1,'#2b2350',.9);plant(W-.8,1)},
 belt(){grid(9,12,3,(u,v)=>{b(u,v+2,1.1,.5,D-5,dk);b(u+2.6,v+2,1.1,.5,D-5,dk);b(u+1.3,v+2-(D-5)/2+.5,3.7,.5,1,dk);for(let k=0;k<6;k++)b(u+(k%2)*2.6,v+.2+k*.75,.7,.45,.5,pick(POP),.5)},3,2)},
 scan(){b(W/2,D*.55,1.2,.8,3,wh);const q=at(W/2,D*.62);B.box(q.x,0,q.z,2.6,2.1,.9,q.r,'#e6f3fb');B.box(q.x,.7,q.z,1.2,.9,.95,q.r,dk);b(1.8,D-1.3,1.8,.8,.7,wood);if(W>11){b(W-3,D*.5,1.4,.8,2.4,wh)}},
 bed(){b(W*.5,D-2.2,2,.55,2.3,wh);b(W*.5,D-2.6,2.02,.06,1.4,col,.55);b(W*.5-.5,D-1.3,.7,.16,.4,'#e8e2f6',.55);b(W*.5+.5,D-1.3,.7,.16,.4,'#e8e2f6',.55);b(1,D-1.2,.5,.5,.5,wood);b(1.4,2.2,1.4,.75,.6,wood);b(W-1.3,D-4.5,.9,.6,.9,dk)},
 aisle(){for(let u=.8;u<W-.5;u+=1.05){b(u,2,.95,1.7,.9,pick(POP));b(u,D-.9,.95,1.7,.9,pick(POP))}b(W/2,D/2-.2,W-.3,.12,.2,wh,1.72)},
 block(){for(let k=0,v=.9;v<D;v+=1.15,k++)for(let u=.6;u<W-.4;u+=.95)b(u,v,.72,.5,.6,(k%3)?col:mixHex(col,'#ffffff',.4),Math.max(0,(D-v)*.22))},
 park(){const n=Math.floor((W-1)/2.7);for(const[v,s]of[[4,1],[D-4,-1]])for(let i=0;i<n;i++){const u=1.9+i*2.7;b(u-1.35,v,.08,.03,4.6,wh,.05);if(rnd()<.72){const c=pick(['#e8e6ef','#2f7de1','#c8414b','#3b3650','#9aa3b5','#f2b134']);b(u,v,1.8,.75,4.1,c,.25);b(u,v-.1*s,1.55,.55,2.1,'#2b2f45',1)}}},
 entry(){b(W/2,3,Math.min(5,W-2),.05,3,dk);plant(1,2);plant(W-1,2);plant(1,D-2);plant(W-1,D-2)},
 open(){for(let u=2;u<W-1.5;u+=3.4)b(u,D*.4,1.7,.45,.5,wood)},
 stairs(){const n=9;for(let i=0;i<n;i++)b(W/2,1.8+i*(D-2.6)/n,W-1,.28*(i+1),(D-2.6)/n,i%2?'#e9e5f5':'#d6d0ea')},
 esc(){const n=12;for(const s of[-1,1]){for(let i=0;i<n;i++)b(W/2+s*W*.22,1.6+i*(D-2.4)/n,W*.32,.12+.24*i,(D-2.4)/n,i%2?'#59527a':'#6f6796')}},
 lift(){const w=Math.min(2.4,W-.8);const q=at(W/2,Math.min(2.6,D/2));B.box(q.x,.05,q.z,w,.1,2.4,q.r,dk);B.box(q.x,2.3,q.z,w,.18,2.4,q.r,dk);G.box(q.x,.15,q.z,w-.1,2.1,2.3,q.r,'#8fd3ff')}};
  const nm={shop:1};K.ramp=()=>{const n=10;for(let i=0;i<n;i++)b(W/2,1.2+i*(D-1.6)/n,W-.8,.05+.14*i,(D-1.6)/n+.05,'#d6d0ea')};K.office=K.desks;K.empty=()=>{};K.storage=()=>{for(let v=1.6;v<D-1;v+=2)b(W/2,v,W-2,1.8,.7,'#b9b4d0')};K.pool=()=>{b(W/2,D/2,W-2,.12,D-3,'#45bdf0')};K.kitchen=()=>{b(W/2,D-.5,W-1,.95,.7,'#e6e3ef');b(W/2,D*.45,W*.5,.95,1,'#cfcadd')};
 if(W>1.2&&D>1.2)(K[r.kind]||K.shelf)()}
const KINDS=['shop','food','grocer','tech','shelf','counter','office','meet','class','lab','clinic','ward','scan','wait','bed','gallery','booth','cinema','play','gym','pray','wc','kitchen','storage','belt','aisle','block','park','pool','open','entry','empty'];
/* ---------- scene ---------- */
class WayMap{ static get kinds(){return KINDS}
 constructor(box,labels,cb){Object.assign(this,{box,labels,cb,k3:1,k3g:1,st:0,stg:0,fl:0,rev:0,sel:null,time:0,people:true,groups:[]});
  this.r=new THREE.WebGLRenderer({antialias:true,alpha:false,powerPreference:'high-performance'});this.r.setPixelRatio(Math.min(devicePixelRatio||1,2));this.r.shadowMap.enabled=true;this.r.shadowMap.type=THREE.PCFSoftShadowMap;this.r.shadowMap.autoUpdate=false;box.prepend(this.r.domElement);
  this.s=new THREE.Scene();this.th={bg:'#1c1245',route:'#ff4a1c',ground:'#35276f',floor:'#f3effb'};this.s.background=new THREE.Color(this.th.bg);this.cam=new THREE.PerspectiveCamera(32,1,1,900);
  this.s.add(new THREE.HemisphereLight('#ffffff','#8f7fd0',1.75));const d=this.sun=new THREE.DirectionalLight('#fff3e0',2.3);d.position.set(-45,80,38);d.castShadow=true;d.shadow.mapSize.set(2048,2048);Object.assign(d.shadow.camera,{left:-75,right:75,top:75,bottom:-75,near:10,far:230});d.shadow.bias=-.0006;d.shadow.normalBias=.25;this.s.add(d,d.target);
  this.c={x:0,z:0,y:0,az:.5,pol:.95,d:170};this.g={...this.c};this.need=3;
  this.rm=new THREE.MeshBasicMaterial({side:THREE.DoubleSide});this.paintRoute();
  this.gest();this.ro=new ResizeObserver(()=>this.size());this.ro.observe(box);this.size();
  let last=0;const loop=t=>{if(this.stopped)return;requestAnimationFrame(loop);const dt=Math.min(.05,(t-last)/1000||.016);last=t;this.step(dt)};this.loop=loop;requestAnimationFrame(loop)}
 paintRoute(){const tx=document.createElement('canvas');tx.width=64;tx.height=64;const x=tx.getContext('2d');x.fillStyle=this.th.route;x.fillRect(0,0,64,64);x.strokeStyle='#fff';x.lineWidth=9;x.lineCap='round';x.lineJoin='round';x.beginPath();x.moveTo(18,20);x.lineTo(32,38);x.lineTo(46,20);x.stroke();this.tex?.dispose();this.tex=new THREE.CanvasTexture(tx);this.tex.wrapS=this.tex.wrapT=THREE.RepeatWrapping;this.tex.colorSpace=THREE.SRGBColorSpace;this.tex.anisotropy=4;this.rm.map=this.tex;this.rm.needsUpdate=true}
 destroy(){this.stopped=true;this.ro.disconnect();this.clear();this.r.dispose();this.r.forceContextLoss?.();this.r.domElement.remove();this.labels.innerHTML=''}
 size(){const w=this.box.clientWidth,h=this.box.clientHeight;if(!w||!h)return;this.r.setSize(w,h,false);this.w=w;this.h=h;this.cam.aspect=w/h;const o=this.off=w>620?62:30;this.cam.setViewOffset(w,h,o,0,w,h);this.cam.updateProjectionMatrix();if(!this.touched&&this.M)this.cb.refit?.();this.need=3}
 clear(){for(const g of this.groups){this.s.remove(g);g.traverse(o=>{o.geometry?.dispose();if(o.material&&o.material!==this.rm)[].concat(o.material).forEach(m=>m.dispose())})}this.groups=[];this.routeOff();if(this.site){this.s.remove(this.site);this.site=null}}
 venue(M,th={}){Object.assign(this.th,th);this.s.background.set(this.th.bg);this.paintRoute();this.clear();this.M=M;const k0=M.v.kiosks?.[0]||{f:0,x:0,z:0,face:0};this.fl=clamp(k0.f,0,M.floors.length-1);seed=7+(M.v.id||'').length*31;const lam=o=>new THREE.MeshLambertMaterial(o),fc=this.th.floor;
  this.siteF=M.floors.findIndex(f=>f.F.site);
  M.floors.forEach(f=>{const g=new THREE.Group(),up=new THREE.Group(),fur=new THREE.Group();up.name='up';
   const sh=new THREE.Shape(f.out.map(p=>new THREE.Vector2(p[0],-p[1])));for(const h of f.F.holes||[])if(h.length>2)sh.holes.push(new THREE.Path(h.map(p=>new THREE.Vector2(p[0],-p[1]))));
   const sg=new THREE.ExtrudeGeometry(sh,{depth:.6,bevelEnabled:false});sg.rotateX(-Math.PI/2);sg.translate(0,-.6,0);const slab=new THREE.Mesh(sg,[lam({color:fc}),lam({color:mixHex(this.th.bg,'#b9aef0',.5)})]);slab.receiveShadow=true;g.add(slab);
   const Wl=new Mesh3,Gl=new Mesh3,B=new Mesh3,H=2.5;
   for(const h of f.F.holes||[])for(let i=0;i<h.length;i++){const a=h[i],b=h[(i+1)%h.length],l=hyp(a,b);if(l>.05)Gl.box((a[0]+b[0])/2,0,(a[1]+b[1])/2,l,1.1,.1,Math.atan2(-(b[1]-a[1]),b[0]-a[0]),'#8fd3ff')}
   for(const w of f.F.walls||[])for(let i=1;i<w.length;i++){const a=w[i-1],b=w[i],l=hyp(a,b);if(l>.05)Wl.box((a[0]+b[0])/2,0,(a[1]+b[1])/2,l+.1,H,.18,Math.atan2(-(b[1]-a[1]),b[0]-a[0]),'#ffffff')}
   f.mesh=[];
   for(const r of f.units){const cat=M.cats[r.p?.cat],col=r.col=cat?.color||(r.link?'#b9b4d0':r.exit?'#a9b8dd':'#d5d0e6'),quiet=!cat||r.link||r.p?.minor||cat.id==='service';
    const s=new THREE.Shape(r.poly.map(p=>new THREE.Vector2(p[0],-p[1]))),fg=new THREE.ShapeGeometry(s);fg.rotateX(-Math.PI/2);const base=mixHex(col,'#ffffff',quiet?.55:.42);
    const fm=new THREE.Mesh(fg,lam({color:base}));fm.position.y=.04;fm.receiveShadow=true;g.add(fm);
    const eg=new THREE.ExtrudeGeometry(s,{depth:H+.3,bevelEnabled:false});eg.rotateX(-Math.PI/2);const hm=new THREE.Mesh(eg,new THREE.MeshBasicMaterial({color:this.th.route,transparent:true,opacity:.34,depthWrite:false}));hm.visible=false;hm.position.y=.05;up.add(hm);hm.userData.r=r;fm.userData.r=r;r.fm=fm;r.hm=hm;r.base=base;f.mesh.push(hm);
    const kd=r.kind,noW=C.OPEN[kd]||kd==='esc'||kd==='ramp',low=kd==='booth'||kd==='aisle',n=r.poly.length,ccw=C.area(r.poly);
    const wall=(a,b,h,th,c,m,y=0)=>{const l=hyp(a,b);if(l>.05)m.box((a[0]+b[0])/2,y,(a[1]+b[1])/2,l+th*.6,h,th,Math.atan2(-(b[1]-a[1]),b[0]-a[0]),c)};
    if(!noW&&!low){const E=r.poly.map((a,i)=>{const b=r.poly[(i+1)%n],l=hyp(a,b)||1;return{a,b,l,t:[(b[0]-a[0])/l,(b[1]-a[1])/l]}});
     /* the glass front: the door's side and the sides that carry on nearly straight from it (curved fronts) */
     const front=new Set([r.door.e]);for(const d of[1,-1]){let i=r.door.e;for(let k=0;k<n;k++){const j=(i+d+n)%n,p=E[i].t,q=E[j].t;if(front.has(j)||p[0]*q[0]+p[1]*q[1]<.9)break;front.add(j);i=j}}
     const back=new Set;if(r.exit){let bi=-1,bd=-1;E.forEach((e,i)=>{if(front.has(i))return;const d=hyp([(e.a[0]+e.b[0])/2,(e.a[1]+e.b[1])/2],[r.door.x,r.door.z])+e.l*.2;if(d>bd){bd=d;bi=i}});back.add(bi)}
     E.forEach((e,i)=>{const at=q=>[lerp(e.a[0],e.b[0],q/e.l),lerp(e.a[1],e.b[1],q/e.l)];
      if(!front.has(i)&&!back.has(i))return wall(e.a,e.b,H,.16,'#ffffff',Wl);
      const m=i===r.door.e?r.door.t*e.l:e.l/2,gp=i===r.door.e?Math.min(r.exit?e.l*.7:2.6,e.l*.6):back.has(i)?Math.min(5,e.l*.6):0;
      if(gp){wall(e.a,at(Math.max(0,m-gp/2)),H*.85,.12,'#8fd3ff',Gl);wall(at(Math.min(e.l,m+gp/2)),e.b,H*.85,.12,'#8fd3ff',Gl)}else wall(e.a,e.b,H*.85,.12,'#8fd3ff',Gl);
      if(!r.link&&front.has(i))wall(e.a,e.b,.42,.24,col,B,H*.85)})}
    furnish(r,B,Gl)}
   for(const o of f.F.objs||[])this.obj(o,B,Gl);
   /* plants along the corridors */
   {let last=[];for(let t=0;t<900&&last.length<10;t++){const k=Math.floor(rnd()*f.g.length);if(!f.g[k]||f.cl[k]<1||f.cl[k]>1.5)continue;const p=f.pos(k);if(last.some(q=>hyp(p,q)<14)||f.units.some(u=>hyp(p,[u.door.x,u.door.z])<3.2)||(M.v.kiosks||[]).some(q=>q.f===f.i&&hyp(p,[q.x,q.z])<4))continue;last.push(p);B.cyl(p[0],0,p[1],.25,.3,.4,7,'#ffffff');B.ball(p[0],.85,p[1],.42,'#4fae78',1.2)}}
   const wm=new THREE.Mesh(Wl.geo(),lam({color:'#ffffff'}));wm.castShadow=wm.receiveShadow=true;up.add(wm);f.wm=wm;
   const bm=new THREE.Mesh(B.geo(),lam({vertexColors:true}));bm.castShadow=bm.receiveShadow=true;fur.add(bm);
   const gm=new THREE.Mesh(Gl.geo(),new THREE.MeshLambertMaterial({color:'#8fd3ff',transparent:true,opacity:.36,depthWrite:false}));up.add(gm);
   up.add(fur);g.add(up);f.up=up;f.fur=fur;f.g3=g;this.s.add(g);this.groups.push(g)});
  if(this.siteF>=0)this.makeSite(M);this.makePeople();this.makeKiosk();this.shadow=2;this.place();this.mkLabels();this.need=3}
 obj(o,B,G){const k=o.t,x=o.x,z=o.z,c=o.c||'#7b4df0',r=o.r||0,z1=o.s||1,co=Math.cos(r),si=Math.sin(r),bx=(lx,y,lz,w,h,d,cl)=>B.box(x+(lx*co+lz*si)*z1,y*z1,z+(-lx*si+lz*co)*z1,w*z1,h*z1,d*z1,r,cl);
  if(k==='tree'){B.cyl(x,0,z,.16,.12,1.4*z1,5,'#8a6a4a');B.ball(x,2*z1,z,1.2*z1,'#3fa57a',1.15)}if(k==='plant'){B.cyl(x,0,z,.28*z1,.34*z1,.45*z1,8,'#ffffff');B.ball(x,.95*z1,z,.5*z1,'#4fae78',1.2)}if(k==='bench'){bx(0,.35,0,1.8,.12,.6,'#d9b48a');bx(-.7,0,0,.12,.35,.5,'#4a4160');bx(.7,0,0,.12,.35,.5,'#4a4160')}if(k==='desk'){bx(0,0,0,3,1.05,.8,'#d9b48a');bx(0,1.05,0,3.1,.08,.95,'#ffffff');bx(-.6,1.13,0,.5,.4,.08,'#4a4160')}if(k==='totem'){bx(0,0,0,.8,2.2,.25,'#2b1c66');bx(0,.5,.14,.66,1.5,.03,c)}if(k==='sofa'){bx(0,0,0,2.2,.42,.9,c);bx(0,.42,-.35,2.2,.4,.2,c)}if(k==='car'){bx(0,.22,0,1.8,.7,4.1,c);bx(0,.92,-.1,1.55,.5,2,'#2b2f45')}if(k==='stall'){bx(0,0,0,2.6,1,1,'#ffffff');bx(0,2.2,0,3,.15,2.2,c);for(const i of[-1,1])for(const j of[-1,1])bx(i*1.35,0,j*.95,.08,2.2,.08,'#4a4160')}if(k==='gate'){for(let i=-1.5;i<=1.5;i++)bx(i,0,0,.25,1,1.2,'#4a4160');for(let i=-1;i<=1;i++)bx(i,.7,0,.7,.08,.06,c)}if(k==='bin'){B.cyl(x,0,z,.28,.28,.8,8,'#6d6590')}if(k==='sculpture'){B.box(x,0,z,1.6*z1,.7,1.6*z1,r,'#e2dcf4');B.tube([x,.7,z],[x+.5,2.6*z1,z+.3],.5*z1,.15,7,c);B.ball(x+.5,2.9*z1,z+.3,.45*z1,c)}if(k==='pool'){B.box(x,-.02,z,38*z1,.1,18*z1,r,'#e9dcc0');B.box(x,.06,z,34*z1,.06,14*z1,r,'#45bdf0')}if(k==='plane')this.plane(B,x,z,Math.cos(r)<0?-1:1);
  this.prop(k,x,z,B,G,c)}
 prop(k,x,z,B,G,c){if(k==='fountain'){B.cyl(x,0,z,5,5,.5,24,'#e2dcf4');B.cyl(x,.5,z,4.5,4.5,.06,24,'#6ecbf5');B.cyl(x,.5,z,1.4,1,1.1,12,'#ffffff');B.cyl(x,1.6,z,2,2.2,.12,16,'#6ecbf5');B.cyl(x,1.7,z,.25,.05,2.2,6,'#c8ecfb')}
  if(k==='statue'){B.cyl(x,0,z,4,4,.35,24,'#e2dcf4');B.box(x,.35,z,3.4,1,1.8,0,'#cbbfe8');/* sauropod skeleton, simple */const w='#f5ead2';B.tube([x-2.4,2.4,z],[x+1.4,2.7,z],.45,.65,8,w);B.tube([x+1.4,2.7,z],[x+3.4,5.6,z],.5,.2,8,w);B.tube([x+3.2,5.6,z],[x+4.5,5.4,z],.38,.15,8,w);B.tube([x-2.4,2.4,z],[x-5.6,1.1,z],.42,.05,8,w);for(const a of[-1.7,1])for(const s of[-.5,.5])B.tube([x+a,2.5,z+s],[x+a,1.3,z+s*1.4],.2,.15,6,w)}
  if(k==='train'){B.box(x,.01,z,90,.04,3.3,0,'#4a4160');for(let i=-2;i<=2;i++){const a=x+i*15.4;B.box(a,.35,z,14.9,2.2,2.5,0,'#f7f5fc');B.box(a,.9,z,14.95,.35,2.56,0,c);for(let u=-6;u<=6;u+=2)B.box(a+u,1.45,z,1.4,.75,2.58,0,'#2b2f45')}}
  if(k==='pitch'){const st=(i)=>i%2?'#58b368':'#4aa35b';for(let i=0;i<10;i++)B.box(x-25.2+i*5.6,.03,z,5.6,.06,34,0,st(i));const w='#ffffff',l=(a,b,c2,d)=>B.box(x+a,.1,z+b,c2,.03,d,0,w);l(0,-16,54,.25);l(0,16,54,.25);l(-27,0,.25,32);l(27,0,.25,32);l(0,0,.25,32);for(const s of[-1,1]){l(s*20,-8,14,.25);l(s*20,8,14,.25);l(s*13,0,.25,16);B.box(x+s*27.5,0,z,.15,2,5,0,w)}for(let i=0;i<24;i++){const a=i/24*6.2832;B.box(x+Math.cos(a)*5,.1,z+Math.sin(a)*5,1.35,.03,.25,-a-1.5708,w)}}}
 makeSite(M){const f=M.floors[this.siteF],kind=f.F.site,B=new Mesh3,bb=f.bb,px=22,pz=20,rr=16;const X=Math.max(-bb[0],bb[2])+px,Z0=bb[1]-pz,Z1=bb[3]+pz,o=[];for(const[cx,cz,a0]of[[X-rr,Z1-rr,0],[-X+rr,Z1-rr,1],[-X+rr,Z0+rr,2],[X-rr,Z0+rr,3]])for(let i=0;i<=8;i++){const a=(a0+i/8)*1.5708;o.push([cx+Math.cos(a)*rr,cz+Math.sin(a)*rr])}
  B.poly(o,-1.6,-.62,this.th.ground,1);
  const inside=(x,z,m)=>{let c=false;const p=f.out;for(let i=0,j=p.length-1;i<p.length;j=i++){const a=p[i],b=p[j];if(hyp(a,[x,z])<m)return true;if((a[1]>z)!==(b[1]>z)&&x<(b[0]-a[0])*(z-a[1])/(b[1]-a[1])+a[0])c=!c}return c};
  /* paths out of every exit */
  const ex=f.units.filter(r=>r.exit||r.kind==='entry');for(const r of ex){const a=r.at(r.W/2,r.D),n=r.at(r.W/2,r.D+30),l=16;const ux=(n.x-a.x),uz=(n.z-a.z),q=Math.hypot(ux,uz)||1;const w=r.at(r.W/2,0),dx=(a.x-w.x)/r.D,dz=(a.z-w.z)/r.D;B.box(a.x+dx*l/2,-.6,a.z+dz*l/2,Math.min(9,r.W),.05,l,Math.atan2(dx,dz),mixHex(this.th.ground,'#ffffff',.35))}
  const nearExit=(x,z)=>ex.some(r=>{const w=r.at(r.W/2,0),a=r.at(r.W/2,r.D),dx=(a.x-w.x)/r.D,dz=(a.z-w.z)/r.D,t=(x-a.x)*dx+(z-a.z)*dz,s=Math.abs((x-a.x)*dz-(z-a.z)*dx);return t>-2&&s<6.5});
  const blocked=[];
  if(kind==='planes')for(const[x,z,s]of[[-33,-22,1],[-33,-50,1],[33,-22,-1],[33,-50,-1]]){this.plane(B,x,z,s);blocked.push([x,z,20])}
  if(kind==='pool'){const z=bb[3]+3;blocked.push([0,z,24]);const p=[];for(let i=0;i<40;i++){const a=i/40*6.2832;p.push([Math.cos(a)*17+Math.cos(2*a)*3,z+Math.sin(a)*7.5])}B.poly(p.map(q=>[q[0]*1.13,z+(q[1]-z)*1.2]),-.62,-.5,'#e9dcc0',1);B.poly(p,-.62,-.42,'#45bdf0',1);for(let i=-4;i<=4;i++){B.box(i*4.6,-.5,z+11.2,1,.4,2.2,0,'#ffffff');if(i%2){B.cyl(i*4.6+1.4,-.5,z+11.2,.06,.06,2.4,5,'#ffffff');B.cyl(i*4.6+1.4,1.7,z+11.2,1.6,.05,.7,8,pick(['#ff7a59','#fbbf24','#56b6f7']))}}}
  const cars=(z,x0,x1)=>{for(let x=x0;x<x1;x+=3.1)if(!nearExit(x,z)&&!inside(x,z,4)&&rnd()<.75){const c=pick(['#e8e6ef','#2f7de1','#c8414b','#6d6590','#9aa3b5','#f2b134']);B.box(x,-.4,z,1.8,.7,4.1,0,c);B.box(x,.3,z-.1,1.55,.5,2,0,'#2b2f45')}};
  if(kind==='cars'||kind==='mall'){cars(Z1-9,-X+rr,X-rr);blocked.push(...Array.from({length:30},(_,i)=>[-X+rr+i*(2*X-2*rr)/29,Z1-9,4]))}
  for(let i=0,t=0;i<(kind==='garden'?95:62)&&t<900;t++){const x=(rnd()*2-1)*(X-4),z=lerp(Z0+4,Z1-4,rnd());if(inside(x,z,3.4)||nearExit(x,z)||blocked.some(b=>Math.hypot(b[0]-x,b[1]-z)<b[2]))continue;const q=Math.min(X-Math.abs(x),Math.min(z-Z0,Z1-z));if(q<3.5&&Math.abs(x)>X-rr)continue;const s=.8+rnd()*.7;B.cyl(x,-.62,z,.18,.14,1.3*s,5,'#8a6a4a');B.ball(x,1.8*s,z,1.35*s,pick(['#3fa57a','#57b98a','#2f8f6c']),1.15);i++}
  const m=new THREE.Mesh(B.geo(),new THREE.MeshLambertMaterial({vertexColors:true}));m.receiveShadow=m.castShadow=true;this.site=m;this.s.add(m)}
 plane(B,x,z,s){const w='#f7f5fc';const y=2.2;B.tube([x-s*13,y,z],[x+s*11,y,z],1.5,1.7,12,w);B.tube([x+s*11,y,z],[x+s*14,y-.2,z],1.7,.4,12,w);B.tube([x-s*13,y,z],[x-s*17,y+.8,z],1.5,.2,12,w);const c=hex('#cfc7ea'),t=hex('#7b4df0');for(const k of[-1,1]){B.quad([x+s*3,y-.3,z+k*1.4],[x-s*2.5,y-.3,z+k*1.4],[x-s*7.5,y+.3,z+k*13],[x-s*5.5,y+.3,z+k*13],[0,1,0],c);B.quad([x-s*13,y+.6,z+k*.5],[x-s*16,y+.6,z+k*.5],[x-s*17.5,y+.9,z+k*5],[x-s*16.3,y+.9,z+k*5],[0,1,0],c);B.tube([x-s*.5,y-1,z+k*5],[x+s*2.5,y-1,z+k*5],.6,.8,10,'#7b4df0')}
  for(const n of[1,-1])B.quad([x-s*12,y+1.3,z],[x-s*16.5,y+1,z],[x-s*18,y+6,z],[x-s*16,y+6,z],[0,0,n],t)}
 pawn(col,head){const B=new Mesh3;B.cyl(0,0,0,.34,.2,1.15,8,col);B.ball(0,1.45,0,.27,head);return B.geo()}
 makePeople(){this.ppl?.geometry.dispose();const n=30;this.ppl=new THREE.InstancedMesh(this.pawn('#ffffff','#f1c9a5'),new THREE.MeshLambertMaterial({vertexColors:true}),n);this.ppl.frustumCulled=false;const C=['#7b5cf0','#2f9be0','#f08fb4','#4bb3a4','#f2b134','#6d6590'];for(let i=0;i<n;i++)this.ppl.setColorAt(i,new THREE.Color(C[i%6]));this.scatter()}
 scatter(){if(!this.ppl)return;const f=this.M.floors[this.fl],free=[];for(let k=0;k<f.g.length;k+=3)if(f.g[k]&&f.cl[k]>.9&&f.sizes[f.lab[k]]>200)free.push(k);this.walkers=free.length?Array.from({length:30},()=>{const p=f.pos(free[Math.floor(Math.random()*free.length)]);return{x:p[0],z:p[1],a:Math.random()*6.283,sp:.7+Math.random()*.7}}):[];f.g3.add(this.ppl);this.ppl.count=this.walkers.length;this.ppl.visible=this.people}
 makeKiosk(){this.km?.removeFromParent();const B=new Mesh3;B.cyl(0,0,0,.9,.9,.12,20,'#2b1c66');B.box(0,.1,0,1.1,2.3,.3,0,'#2b1c66');B.box(0,.55,.17,.9,1.6,.04,0,'#56b6f7');const g=this.km=new THREE.Group();g.add(new THREE.Mesh(B.geo(),new THREE.MeshLambertMaterial({vertexColors:true})));
  const ring=this.ring=new THREE.Mesh(new THREE.RingGeometry(1.2,1.6,32),new THREE.MeshBasicMaterial({color:'#2f7dff',transparent:true,opacity:.9}));ring.rotation.x=-Math.PI/2;ring.position.y=.12;g.add(ring);this.setKiosk((this.M.v.kiosks||[])[0]||{f:0,x:0,z:0,face:0,none:1})}
 setKiosk(k){this.k=k;const F=this.M.floors[k.f]||this.M.floors[0];F.g3.add(this.km);this.km.visible=!k.none;this.km.position.set(k.x,.02,k.z);this.km.rotation.y=k.face||0;this.need=3;this.shadow=1}
 place(){const n=this.M.floors.length;this.M.floors.forEach((f,i)=>{f.y=(i-(n-1)/2)*18*this.st;f.g3.position.y=f.y+(i===this.fl?this.drop||0:0);f.g3.visible=this.st>.03||i===this.fl;f.up.scale.y=Math.max(.012,this.k3);f.fur.visible=this.k3>.25;f.wm.material.color.set(mixHex('#6a55b5','#ffffff',clamp(this.k3,0,1)))});
  if(this.site){const sf=this.M.floors[this.siteF];this.site.position.y=sf.y;this.site.visible=(this.st>.03?this.siteF===0||this.st<.25&&this.fl===this.siteF:this.fl===this.siteF)&&this.k3>.25}if(this.links)for(const l of this.links){l.visible=this.st>.4;const a=this.M.floors[l.userData.a].y,b=this.M.floors[l.userData.b].y;l.position.y=(a+b)/2;l.scale.y=Math.max(.01,Math.abs(b-a))}}
 floor(i,quiet){if(i===this.fl&&!quiet)return;const up=i>this.fl;this.fl=i;if(!quiet&&this.st<.5&&!matchMedia('(prefers-reduced-motion:reduce)').matches)this.drop=up?9:-9;this.scatter();this.shadow=2;this.need=3;this.place()}
 mode(d3){if(this.flat)d3=false;this.k3g=d3?1:0;this.g.pol=d3?.86:.012;if(!d3)this.stg=0;this.need=3}
 stack(on){if(this.flat)on=false;this.stg=on?1:0;this.need=3}
 highlight(r){if(this.hr){this.hr.fm?.material.color.set(this.hr.base);if(this.hr.hm)this.hr.hm.visible=false}this.hr=r;if(r?.fm){r.fm.material.color.set(mixHex(this.th.route,'#ffffff',.4));r.hm.visible=true}this.need=3}
 routeOff(){if(this.rt)for(const m of this.rt){m.removeFromParent();m.geometry.dispose()}if(this.links)for(const m of this.links){m.removeFromParent();m.geometry.dispose()}this.rt=this.links=null;this.rtR=null;this.av?.removeFromParent();this.wk=null;this.need=3}
 showRoute(R,evac){this.routeOff();this.rtR=R;this.rt=[];this.links=[];this.rm.color.set(evac?'#ff9090':'#ffffff');
  R.legs.forEach((l,li)=>{const c=l.c=new Curve(l.pts.length>1?l.pts:[l.pts[0],[l.pts[0][0]+.1,l.pts[0][1]]]);const n=Math.max(2,Math.ceil(c.len/.5)),p=[],u=[],ix=[],w=.72;for(let i=0;i<=n;i++){const q=c.at(c.len*i/n,w),r=c.at(c.len*i/n,-w);p.push(q.x,0,q.z,r.x,0,r.z);const v=-c.len*i/n/1.7;u.push(0,v,1,v);if(i<n){const a=i*2;ix.push(a,a+1,a+2,a+1,a+3,a+2)}}
   const g=new THREE.BufferGeometry();g.setAttribute('position',new THREE.Float32BufferAttribute(p,3));g.setAttribute('uv',new THREE.Float32BufferAttribute(u,2));g.setIndex(ix);const m=new THREE.Mesh(g,this.rm);m.position.y=.16;m.renderOrder=2;m.userData.n=ix.length;this.M.floors[l.f].g3.add(m);this.rt.push(m);
   const nx=R.legs[li+1];if(nx){const e=l.pts.at(-1),y=new THREE.Mesh(new THREE.CylinderGeometry(.55,.55,1,10),new THREE.MeshBasicMaterial({color:this.th.route}));y.position.set(e[0],0,e[1]);y.userData={a:l.f,b:nx.f};this.s.add(y);this.links.push(y)}});
  this.grow=0;this.place();this.need=3}
 fit(o={}){const f=this.M.floors[this.fl],all=this.stg>.5,az=o.az??this.k?.face??0;let x0,z0,x1,z1;const leg=o.leg;
  if(leg){const p=leg.pts;x0=Math.min(...p.map(q=>q[0]))-7;x1=Math.max(...p.map(q=>q[0]))+7;z0=Math.min(...p.map(q=>q[1]))-7;z1=Math.max(...p.map(q=>q[1]))+7}else[x0,z0,x1,z1]=f.bb;
  const c=Math.abs(Math.cos(az)),s=Math.abs(Math.sin(az)),hw=((x1-x0)*c+(z1-z0)*s)/2,hd=((x1-x0)*s+(z1-z0)*c)/2,t=Math.tan(this.cam.fov*Math.PI/360),pol=this.k3g?(all?1.08:.86):.012,as=this.cam.aspect*(1-2*(this.off||0)/(this.w||1));
  const H=all?(this.M.floors.length-1)*18/2:1.5;const d=Math.max(hw/(t*as)+hd*Math.sin(pol),(hd*Math.cos(pol)+H*Math.sin(pol))/t+hd*Math.sin(pol)*.7)*(o.k??1.04);
  Object.assign(this.g,{x:(x0+x1)/2,z:(z0+z1)/2,y:0,az:this.near(az),pol,d:clamp(d,leg?48:30,420)});this.touched=false;this.need=3}
 near(a){const c=this.g.az;return a+Math.round((c-a)/6.28319)*6.28319}
 look(x,z,d){Object.assign(this.g,{x,z});if(d)this.g.d=Math.min(this.g.d,d);this.need=3}
 zoom(k){this.g.d=clamp(this.g.d*k,18,420);this.touched=true;this.need=3}
 turn(a){this.g.az+=a;this.touched=true;this.need=3}
 snap(){Object.assign(this.c,this.g);this.k3=this.k3g;this.st=this.stg;this.drop=0;this.place();this.need=3}
 startWalk(on){if(!this.rtR)return;if(!on){if(this.wk)this.wk.run=false;this.need=3;return}if(!this.av){this.av=new THREE.Mesh(this.pawn(this.th.route,'#ffd9b8'),new THREE.MeshLambertMaterial({vertexColors:true}));this.av.scale.setScalar(1.5)}
  if(!this.wk||this.wk.end)this.wk={li:0,s:0,hold:.5};this.wk.run=true;this.stg=0;this.k3g=1;this.enter()}
 enter(){const w=this.wk,l=this.rtR.legs[w.li];if(this.fl!==l.f){this.floor(l.f);this.cb.floor(l.f)}this.M.floors[l.f].g3.add(this.av);this.need=3}
 stepWalk(dt){const w=this.wk,l=this.rtR.legs[w.li],c=l.c;if(w.hold>0)w.hold-=dt;else w.s+=dt*6.2;const s=Math.min(w.s,c.len),q=c.at(s),a=c.at(Math.min(c.len,s+5));this.av.position.set(q.x,.1+Math.abs(Math.sin(this.time*9))*.12,q.z);
  const dx=a.x-q.x,dz=a.z-q.z;if(Math.hypot(dx,dz)>1){const az=Math.atan2(-dx,-dz);this.g.az=this.near(az)}Object.assign(this.g,{x:q.x+dx*.8,z:q.z+dz*.8,d:46,pol:.98});this.cb.progress?.(w.li,s);
  if(w.s>=c.len){if(w.li<this.rtR.legs.length-1){if(!w.out){w.out=1;w.hold=.9}else if(w.hold<=0){w.li++;w.s=0;w.out=0;w.hold=.7;this.enter()}}else{w.run=false;w.end=true;this.cb.arrived?.()}}}
 step(dt){if(!this.M||!this.w)return;this.time+=dt;const c=this.c,g=this.g,e=1-Math.exp(-dt*5.5);
  if(this.spin){g.az+=dt*.09;this.need=2}
  if(this.wk?.run){this.stepWalk(dt);this.need=2}
  let mv=0;for(const k in g){const d=g[k]-c[k];c[k]+=d*e;mv+=Math.abs(d)/(k==='d'?50:k==='az'||k==='pol'?.5:10)}
  for(const[k,q]of[['k3','k3g'],['st','stg']])if(Math.abs(this[k]-this[q])>.001){this[k]+=(this[q]-this[k])*e;if(Math.abs(this[k]-this[q])<.004)this[k]=this[q];this.place();this.shadow=1;mv+=1}
  if(this.drop){this.drop*=1-e*1.3;if(Math.abs(this.drop)<.03)this.drop=0;this.place();this.shadow=1;mv+=1}
  const calm=this.calm??=matchMedia('(prefers-reduced-motion:reduce)').matches;
  if(this.rt){if(this.grow<1){this.grow=calm?1:Math.min(1,this.grow+dt*.9);mv+=1}const tot=this.rt.length;this.rt.forEach((m,i)=>{const f=clamp(this.grow*tot-i,0,1);m.geometry.setDrawRange(0,Math.floor(m.userData.n*f/6)*6)});if(!calm){this.tex.offset.y+=dt*1.1;mv+=1}}
  const alive=this.people&&this.k3>.5&&!calm&&!this.slow;this.ppl.visible=this.people&&this.k3>.5;if(alive){this.crowd(dt);mv+=1}
  if(!calm){const s=1+(this.time*.8%1)*1.3;this.ring.scale.set(s,s,1);this.ring.material.opacity=.9*(1-(this.time*.8%1))}
  if(mv>.002)this.need=Math.max(this.need,2);if(this.need<=0)return;this.need--;this.render()}
 crowd(dt){const f=this.M.floors[this.fl],o=this.o3??=new THREE.Object3D(),free=(x,z)=>{const k=f.cellAt(x,z);return k>=0&&f.g[k]&&f.cl[k]>.7};this.walkers.forEach((w,i)=>{const d=w.sp*dt,c=Math.cos(w.a),s=Math.sin(w.a);if(!free(w.x+c*1.6,w.z+s*1.6)){let b=0,bs=-1;for(const q of[.4,-.4,.9,-.9,1.6,-1.6,3.1]){const X=w.x+Math.cos(w.a+q)*2.2,Z=w.z+Math.sin(w.a+q)*2.2,k=f.cellAt(X,Z);if(k>=0&&f.g[k]){const v=Math.min(f.cl[k],2.5)-Math.abs(q)*.5+Math.random()*.4;if(v>bs){bs=v;b=q}}}w.a+=b*Math.min(1,dt*5)}else w.a+=(Math.random()-.5)*dt*1.2;const nx=w.x+Math.cos(w.a)*d,nz=w.z+Math.sin(w.a)*d,k=f.cellAt(nx,nz);if(k>=0&&f.g[k]){w.x=nx;w.z=nz}o.position.set(w.x,Math.abs(Math.sin(this.time*6+i))*.07,w.z);o.updateMatrix();this.ppl.setMatrixAt(i,o.matrix)});this.ppl.instanceMatrix.needsUpdate=true}
 render(){const c=this.c,sp=Math.sin(c.pol),y=c.y;this.cam.position.set(c.x+c.d*sp*Math.sin(c.az),y+c.d*Math.cos(c.pol),c.z+c.d*sp*Math.cos(c.az));this.cam.lookAt(c.x,y,c.z);this.cam.updateMatrixWorld();
  if(this.shadow){const f=this.M.floors[this.fl];this.sun.position.set(-45,80+(f.y||0),38);this.sun.target.position.y=f.y||0;this.sun.target.updateMatrixWorld();this.r.shadowMap.needsUpdate=true;this.shadow=0}
  const t=performance.now();this.r.render(this.s,this.cam);this.drawLabels();
  /* weak hardware: lower the resolution, then drop the crowd */
  const n=performance.now(),g=n-(this.lf||n);this.lf=n;if(g<400){this.av2=lerp(this.av2??20,g,.05);if(this.av2>55&&this.time>6&&!this.slow){if(this.r.getPixelRatio()>1){this.r.setPixelRatio(1);this.size();this.av2=20;this.time=0}else{this.slow=true;this.av2=20}}}}
 /* ---------- labels ---------- */
 mkLabels(){const M0=this.M,T=this.cb.text,ico=this.cb.icon,esc=x=>String(x).replace(/[&<>"']/g,c=>'&#'+c.charCodeAt(0)+';'),lx=this.cb.lang();this.labels.innerHTML='';this.lb=[];const add=(o)=>{const d=document.createElement(o.tag||'div');d.className='lb '+(o.cls||'');d.innerHTML=o.h;this.labels.append(d);d.dir='auto';this.lb.push({...o,d})};
  for(const f of this.M.floors){for(const r of f.units){const cat=M0.cats[r.p?.cat],nm=C.name(r.p?.name,lx)||(r.link?T('k_'+r.kind):r.exit?T('exit'):'');if(!nm)continue;const mini=!!r.link||!!r.p?.minor||!r.p,ic=r.link?r.kind:r.p?.icon||(r.kind==='wc'?'wc':r.kind==='pray'?'pray':r.exit?'entry':cat?.icon||'pin');
    const col=!cat||cat.id==='service'?'#4b3a8f':mixHex(cat.color,'#1c1245',.42);add({r,f:f.i,x:r.x,z:r.z,y:2.9,pr:(mini?2:3)+Math.min(1,(r.W||4)/40),cls:mini?'mini':'',h:`<i style="background:${col}">${ico(ic,13)}</i>${mini?'':`<b>${esc(nm.split(' · ').pop())}</b>`}`,sm:mini})}
   add({tag:'button',floor:f.i,x:f.bb[0],z:f.bb[3],y:0,f:f.i,cls:'fl',h:esc(C.name(f.name,lx)||f.c),pr:9})}
  add({you:1,cls:'you',h:T('you'),pr:20,y:3.4});add({pin:1,cls:'pin',h:'',pr:19,y:3.6});add({nextf:1,tag:'button',cls:'nx',h:'',pr:18,y:3.2});
  for(const l of this.lb){if(l.floor!==undefined)l.d.onclick=()=>this.cb.pickFloor(l.floor);if(l.nextf)l.d.onclick=()=>this.cb.nextFloor()}this.need=3}
 drawLabels(){if(!this.lb)return;const ico=this.cb.icon,esc=x=>String(x).replace(/[&<>"']/g,c=>'&#'+c.charCodeAt(0)+';'),nmU=r=>C.name(r.p?.name,this.cb.lang())||(r.link?this.cb.text('k_'+r.kind):this.cb.text('exit'));const v=this.v3??=new THREE.Vector3(),out=[],W=this.w,H=this.h,st=this.st>.35,all=this.lb;
  for(const l of all){let x=l.x,z=l.z,y=l.y*this.k3+.2,f=l.f,show=true;
   if(l.floor!==undefined)show=st;else if(l.you){x=this.k.x;z=this.k.z;f=this.k.f;show=(st||f===this.fl)&&!this.spin&&!this.k.none}
   else if(l.pin){const r=this.hr;show=!!r&&(st||r.f===this.fl);if(r){x=r.x;z=r.z;f=r.f;if(l.key!==r.id+this.cb.lang()){l.key=r.id+this.cb.lang();l.d.innerHTML=ico('pin',18)+`<b>${esc(nmU(r))}</b>`;l.wd=0}}}
   else if(l.nextf){const R=this.rtR,i=R?R.legs.findIndex(q=>q.f===this.fl):-1;show=!st&&i>=0&&i<R.legs.length-1&&!this.wk?.run;if(show){const e=R.legs[i].pts.at(-1);x=e[0];z=e[1];f=this.fl;const k='n'+R.legs[i+1].f+this.cb.lang();if(l.key!==k){l.key=k;const up=R.legs[i+1].f>this.fl;l.d.innerHTML=`<span style="display:inline-flex;transform:rotate(${up?0:180}deg)">${ico('up',17)}</span> ${esc(C.name(this.M.floors[R.legs[i+1].f].name,this.cb.lang()).split(' · ')[0])}`;l.wd=0}}}
   else show=!st&&f===this.fl&&this.hr!==l.r&&!this.spin;
   if(show){v.set(x,this.M.floors[f].g3.position.y+y,z).project(this.cam);const sx=(v.x+1)/2*W,sy=(1-v.y)/2*H;if(v.z<1&&sx>-40&&sx<W+40&&sy>-10&&sy<H+20){if(!l.wd){l.d.style.display='';l.wd=l.d.offsetWidth;l.ht=l.d.offsetHeight}out.push({l,sx,sy,p:l.pr})}else show=false}
   if(!show&&l.on!==0){l.d.style.opacity=0;l.d.style.pointerEvents='none';l.on=0}}
  out.sort((a,b)=>b.p-a.p);const used=[];for(const o of out){const l=o.l,w=l.wd,h=l.ht,x=clamp(o.sx-w/2,l.pr>8?6:-1e4,l.pr>8?W-w-6:1e4),y=o.sy-h;const hit=used.some(u=>x<u[2]+2&&x+w>u[0]-2&&y<u[3]+1&&y+h>u[1]-1);if(hit&&l.pr<8){if(l.on!==0){l.d.style.opacity=0;l.d.style.pointerEvents='none';l.on=0}continue}used.push([x,y,x+w,y+h]);l.d.style.transform=`translate(${x.toFixed(1)}px,${y.toFixed(1)}px)`;if(l.on!==1){l.d.style.opacity=1;l.d.style.pointerEvents='';l.on=1}}}
 /* ---------- touch ---------- */
 gest(){const el=this.r.domElement,P=new Map;let moved=0,mid=null;el.style.touchAction='none';const two=()=>{const[a,b]=[...P.values()];return{x:(a.x+b.x)/2,y:(a.y+b.y)/2,d:Math.hypot(a.x-b.x,a.y-b.y),a:Math.atan2(b.y-a.y,b.x-a.x)}};
  el.addEventListener('contextmenu',e=>e.preventDefault());
  el.addEventListener('pointerdown',e=>{this.cb.touch?.();try{el.setPointerCapture(e.pointerId)}catch{}P.set(e.pointerId,{x:e.clientX,y:e.clientY});if(P.size===1)moved=0;if(P.size===2){mid=two();moved=99}});
  el.addEventListener('pointermove',e=>{const p=P.get(e.pointerId);if(!p)return;const dx=e.clientX-p.x,dy=e.clientY-p.y;p.x=e.clientX;p.y=e.clientY;const g=this.g,s=2*g.d*Math.tan(this.cam.fov*Math.PI/360)/this.box.getBoundingClientRect().height;
   if(P.size===1){moved+=Math.abs(dx)+Math.abs(dy);if(moved<7)return;if(e.buttons===2||e.shiftKey){g.az-=dx*.006;if(this.k3g)g.pol=clamp(g.pol-dy*.004,.2,1.25)}else{const c=Math.cos(g.az),n=Math.sin(g.az),fy=dy*s/Math.max(.45,Math.cos(g.pol)),fx=dx*s;g.x+=-c*fx-n*fy;g.z+=n*fx-c*fy;const b=this.M.floors[this.fl].bb;g.x=clamp(g.x,b[0]-10,b[2]+10);g.z=clamp(g.z,b[1]-10,b[3]+10)}}
   else if(P.size===2){const t=two();g.d=clamp(g.d*mid.d/(t.d||1),18,420);let da=t.a-mid.a;if(da>3.14)da-=6.283;if(da<-3.14)da+=6.283;g.az+=da;if(this.k3g)g.pol=clamp(g.pol-(t.y-mid.y)*.004,.2,1.25);mid=t}
   this.touched=true;this.need=3;this.cb.touch?.()});
  const up=e=>{if(!P.has(e.pointerId))return;P.delete(e.pointerId);if(moved<7&&e.type==='pointerup'&&P.size===0)this.tap(e.clientX,e.clientY);if(P.size===2)mid=two()};el.addEventListener('pointerup',up);el.addEventListener('pointercancel',up);
  el.addEventListener('wheel',e=>{e.preventDefault();this.zoom(Math.exp(e.deltaY*.0012))},{passive:false})}
 tap(cx,cy){const b=this.r.domElement.getBoundingClientRect(),m=new THREE.Vector2((cx-b.left)/b.width*2-1,1-(cy-b.top)/b.height*2),rc=new THREE.Raycaster;rc.setFromCamera(m,this.cam);
  if(this.st>.5){let best=null;for(const f of this.M.floors){const h=rc.intersectObject(f.g3.children[0],false)[0];if(h&&(!best||h.distance<best[1]))best=[f.i,h.distance]}if(best)this.cb.pickFloor(best[0]);return}
  const h=rc.intersectObjects(this.M.floors[this.fl].mesh,false)[0];if(h&&h.object.userData.r.p)this.cb.pick(h.object.userData.r)}
}
root.WayMap=WayMap;root.WayMix=mixHex;
})(window);
