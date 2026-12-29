// Logo: een plaat in de avondlucht, met de zonsondergang op het label. Kleine maten krijgen een groter label en minder groeven.
// Maken: PWC=<map van playwright-core> LO='{"executablePath":"<chrome.exe>"}' node icon.cjs, daarna python icon.py
const {chromium}=require(process.env.PWC),fs=require('fs');
// k: klein (minder, dikkere groeven)
const plaat=(k,o)=>{const R=o.R,cx=o.cx,cy=o.cy;let g='';const n=k>1?0:k?7:34,r0=R*(o.lab+.09),r1=R*.955;for(let i=0;i<n;i++){const r=r0+(r1-r0)*i/(n-1),gap=!k&&[9,10,21,22].includes(i);g+=`<circle cx="${cx}" cy="${cy}" r="${r.toFixed(1)}" fill="none" stroke="${gap?'#000':'#fff'}" stroke-opacity="${gap?.75:k?.13:.055+.05*((i*7)%5)/4}" stroke-width="${k?7:gap?7:2.4}"/>`}return g};
const V={
 e:{R:392,cx:512,cy:528,lab:.40,bg:'radial-gradient(circle at 50% 100%, rgba(255,214,120,.9) 0%, transparent 52%),linear-gradient(180deg,#5b1236 0%,#c42f34 38%,#f6652f 70%,#ffb347 100%)'}
};
const html=(o,k)=>{if(k)o={...o,R:k>1?430:412,cy:512,lab:k>1?.5:.46};const {R,cx,cy,lab}=o,L=R*lab;return `<style>*{margin:0}body{width:1024px;height:1024px;background:transparent}.i{position:absolute;inset:${k?16:40}px;border-radius:${k?210:216}px;overflow:hidden;background:${o.bg}}.w{position:absolute;left:${k?-16:-40}px;top:${k?-16:-40}px;width:1024px;height:1024px}.d{position:absolute;left:${cx-R}px;top:${cy-R}px;width:${2*R}px;height:${2*R}px;border-radius:50%}</style>
<div class="i"><div class="w">
<div class="d" style="box-shadow:0 0 ${k?0:90}px 26px rgba(255,214,120,.55),0 40px 90px rgba(60,5,15,.55)"></div>
<div class="d" style="background:radial-gradient(circle,#2a2223 0,#17120f 55%,#0c0908 100%)"></div>
<div class="d" style="background:conic-gradient(from 20deg,transparent 0 6deg,rgba(255,190,120,.62) 26deg,rgba(255,240,215,.75) 33deg,rgba(255,170,100,.5) 41deg,transparent 66deg 176deg,rgba(255,110,70,.45) 204deg,rgba(255,200,150,.55) 213deg,rgba(255,110,70,.38) 222deg,transparent 250deg 360deg);opacity:${k>1?.55:.8}"></div>
<svg class="w" style="left:0;top:0" viewBox="0 0 1024 1024">
<defs><radialGradient id="l" cx=".38" cy=".28" r=".9"><stop offset="0" stop-color="#fff0c2"/><stop offset=".4" stop-color="#ffc24d"/><stop offset="1" stop-color="#f2622e"/></radialGradient><linearGradient id="r" x1="0" y1="0" x2="0" y2="1"><stop offset="0" stop-color="#ffe3a6" stop-opacity=".95"/><stop offset=".45" stop-color="#ff9a55" stop-opacity=".25"/><stop offset="1" stop-color="#ff6a3a" stop-opacity=".05"/></linearGradient></defs>
${plaat(k,o)}
<circle cx="${cx}" cy="${cy}" r="${R-3}" fill="none" stroke="url(#r)" stroke-width="${k?12:7}"/>
<circle cx="${cx}" cy="${cy}" r="${L+(k?0:14)}" fill="#0d0908"/><circle cx="${cx}" cy="${cy}" r="${L*(k>1?1.08:1)}" fill="url(#l)"/>
${k?'':`<defs><clipPath id="c"><circle cx="${cx}" cy="${cy}" r="${L}"/></clipPath><linearGradient id="h" x1="0" y1="0" x2="0" y2="1"><stop offset="0" stop-color="#ffe9ad"/><stop offset=".5" stop-color="#ffb545"/><stop offset="1" stop-color="#f4622f"/></linearGradient><linearGradient id="z" x1="0" y1="0" x2="0" y2="1"><stop offset="0" stop-color="#b32735"/><stop offset="1" stop-color="#4d0f2a"/></linearGradient><linearGradient id="y" x1="0" y1="0" x2="0" y2="1"><stop offset="0" stop-color="#fffbe6"/><stop offset="1" stop-color="#ffd766"/></linearGradient></defs>
<g clip-path="url(#c)"><rect x="${cx-L}" y="${cy-L}" width="${2*L}" height="${2*L}" fill="url(#h)"/><circle cx="${cx}" cy="${cy+L*.22}" r="${L*.74}" fill="#fff2c0" opacity=".32"/><circle cx="${cx}" cy="${cy+L*.22}" r="${L*.56}" fill="url(#y)"/><rect x="${cx-L}" y="${cy+L*.22}" width="${2*L}" height="${L}" fill="url(#z)"/>
${[[.30,.50],[.41,.40],[.52,.30],[.63,.20],[.74,.11]].map(([y,w])=>`<rect x="${cx-L*w}" y="${cy+L*y}" width="${2*L*w}" height="${L*.05}" rx="${L*.025}" fill="#ffd27a" opacity="${1.05-y}"/>`).join('')}</g><circle cx="${cx}" cy="${cy}" r="${L-2}" fill="none" stroke="#fff3cf" stroke-opacity=".55" stroke-width="4"/>`}
<circle cx="${cx}" cy="${cy}" r="${k>1?44:k?34:15}" fill="#1a0f0c"/>${k?'':`<circle cx="${cx-4}" cy="${cy-5}" r="6" fill="#ffe9c4" opacity=".7"/>`}</svg></div>
${k?'':'<div style="position:absolute;inset:0;border-radius:inherit;box-shadow:inset 0 3px 2px rgba(255,255,255,.45),inset 0 -5px 14px rgba(60,0,10,.4)"></div>'}</div>`};
(async()=>{const b=await chromium.launch(JSON.parse(process.env.LO||'{}')),p=await b.newPage({viewport:{width:1024,height:1024}});
for(const k of [0,1,2]){await p.setContent(html(V.e,k));await p.screenshot({omitBackground:true,path:process.argv[2]+'/logo'+k+'.png'})}await b.close()})();
