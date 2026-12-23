// Rebuild the coastal interface artwork with Node and @resvg/resvg-js 2.6.2.
// The drawings are the original master paths from the coastal concept review.
// Each seal is rendered separately from all interactive data and text.
//   node coastal_panel.cjs path/to/Resources
const fs = require('node:fs');
const path = require('node:path');
const {Resvg} = require('@resvg/resvg-js');
const target=process.argv[2];
if(!target)throw Error('Specify the output folder');

const glyphs={
 home:'M5 26 32 3l27 23-4 4-5-4v31H36V37h-8v20H14V26l-5 4Z',
 magic:'M32 0l4 20L51 7l-7 18 20-3-17 10 17 10-20-3 7 18-15-13-4 20-4-20-15 13 7-18-20 3 17-10L0 22l20 3-7-18 15 13Z',
 tribe:'M15 17a5 5 0 1 1 0-10 5 5 0 0 1 0 10Zm34 0a5 5 0 1 1 0-10 5 5 0 0 1 0 10ZM32 13a6 6 0 1 1 0-12 6 6 0 0 1 0 12ZM6 21q9-5 18 2l-4 11-1 24h-4l-1-17-3 15H7l2-25-5 9-3-1Zm52 0 5 18-3 1-5-9 2 25h-4l-3-15-1 17h-4l-1-24-4-11q9-7 18-2ZM22 18q10-6 20 0l3 22-4 1-4-13 1 17 2 16h-6l-2-17-2 17h-6l2-16 1-17-4 13-4-1Z',
 hut:'M2 21Q9 2 32 2T62 21l-9-2-3-5-3 7-6-2-2-6-5 7h-5l-4-7-3 6-5 2-3-7-3 5Zm6-5h3Q20 6 32 6t21 10h3Q49 5 32 5T8 16ZM11 22Q-4 42 15 60Q2 41 17 22Zm42 0q15 20-4 38 13-19-2-38ZM32 36a6 6 0 1 1 .1 0M17 54q1-16 15-16t15 16l-7-4-8-6-8 6Zm15-6 9 11H23Z',
 lookout:'M4 42q1-7 9-7h39q8 0 8 8Q60 61 32 61T4 42Zm5 0c-1 19 47 18 46 0l-6 3-4-7-4 6-6-1-4-6-5 7-5-5-4 7ZM16 31 9 16 19 3l3 5-6 10 10 7 10-3 18 9-12 1-7-3-4 4zm13-11a7 7 0 1 1 .1 0',
 fighter:'M9 20 28 7 21 0l21 10-7 4-5-2L17 23l8 3L41 24l3 6-16 6 10 9-10 10 6 7H23l-6-9 11-9-11-6-6-10-6-2ZM36 23a6 6 0 1 1 .1 0M48 23l10 6-3 18-8 4-9-14 5-10Z',
 temple:'M32 2q-12 14 0 19 12-5 0-19ZM3 20l14 3 15-1 15 1 14-3-5 5 6 2-8 2 5 5-17-6-5 7 4 8-5 15h-9l-4-15 4-8-5-7-17 6 5-5-8-2 6-2Zm23 6q6 12 12 0ZM20 62q11-8 24 0Z',
 cloak:'M32 2 9 34l14 2 9 9 10-9 13-2Zm-14 24 10 1-2 6Zm28 0-10 1 2 6ZM12 37l9 7-9 6 10 1 3 8-8-5-2 6-3-6-7 4Zm40 0-9 7 9 6-10 1-3 8 8-5 2 6 3-6 7 4Z',
 firehut:'M10 4 2 21q1 8 14 6l8 9-2-12L8 19Zm44 0 8 17q-1 8-14 6l-8 9 2-12 14-5ZM24 3l4 11h8l4-11 3 17-11 10-11-10Zm3 15 6 5 5-5ZM4 31q18-1 28 9 10-10 28-9l-7 28-4-18-10 8-7-2-7 2-10-8-4 18Z',
 boat:'M5 12Q6 33 24 33h19l-6-10-7 6-10-6 12-7 11 3 10 13 6-14Q67 44 33 44 1 45 5 12ZM35 14a6 6 0 1 1 .1 0M1 53l7-7 9 2 6-2-8 7-7-2Zm19 1 7-8 10 3 6-2-8 7-8-2Zm19-1 9-8 9 2 6-2-8 8-9-2ZM9 62l6-7 9 2 6-2-8 7-7-2zm24 0 7-7 8 2 7-2-8 7-8-2Z',
 air:'M26 1Q2 10 7 30q2 16 20 18l-6 12-6 2h10l7-13 7 13h10l-6-2-6-12q18-2 20-18Q62 10 38 1q19 11 9 29Q46 11 33 10q15 14 6 26Q39 20 32 18q-7 2-7 18-9-12 6-26-13 1-14 20Q7 12 26 1Zm6 40a4 4 0 1 1 .01 0',
 camp:'M18 63C-3 35 19 31 19 4l15 17L45 0c1 21 24 32 3 63 12-31-4-35-6-50L33 30 22 16c-3 15-15 18-4 47ZM32 40a5 5 0 1 1 .1 0M30 41h6l6 8-3 2-4-4 4 14h-5l-3-10-4 10h-5l5-14-4 5-3-2Z',
 angel:'M7 7l20 8 5-12 4 12L57 7l-9 9 9 12 6 17-11-10-5 5-6-9-2 10-4-10v14l6 11-9-5-9 5 6-11V31l-4 10-2-10-6 9-5-5L1 45l6-17 9-12Zm11 14L9 32l9-4 5 1-2-7Zm28 0 9 11-9-4-5 1 2-7Z',
 volcano:'M1 56 15 36l7 9 5 13H9Zm18-26L30 9h9l21 45-4 4H31l-5-15 5 2Zm12-16-6 13 8-5 7 6-4-14Z',
 quake:'M41 1 10 15l27 10L9 36l28 11L9 62l47-13-27-14 26-11L30 14Z',
 erode:'M3 28q12-4 29 18 17-22 29-18v6q-15 0-29 22Q18 34 3 34Zm25-23h8l-2 19 6-2-8 13-8-13 6 2Z',
 rain:'M28 2 13 21q-5 16 9 10Zm-6 16-5 11 4-3ZM58 11 40 30q-3 14 10 8Zm-7 14-7 11 6-4ZM32 30 10 49Q6 65 21 58Zm-9 15-10 11 6-3Z',
 wind:'M57 12Q27-1 6 26l8 10q22-22 44-10ZM20 41q12-13 31-9l-3 9q-14-2-22 8Zm15 15a6 6 0 1 1 .01 0',
 swamp:'M7 14q14 2 16 28L7 32l-1 5 17 21 4-7-7-37ZM30 4l7 25-9-6 12 21 6-21-5 5L40 4ZM49 47l-6 6 7 9 12-27-9 9 6-30-8 5Z',
 flatten:'M5 30h54v5H5ZM27 2h10l-2 14 7-2-10 13-10-13 7 2Zm0 60h10l-2-14 7 2-10-13-10 13 7-2Z',
 bridge:'M1 28Q15 30 32 11 48 30 63 28v7Q42 34 32 21 19 34 1 35Zm31 0 11 14-8-3 2 18H27l2-18-8 3Z',
 bolt:'M35 1 12 33l15 1-8 28 34-38-19 1 15-24Z',
 mind:'M29 61C-12 60-4 0 32 2c34 1 41 49 8 52C6 58 7 10 33 13c24 2 24 34 0 31-12-1-12-20 0-20 9 0 10 11 1 11l2-5c-7-3-7 9 0 8 13-1 10-20-3-20-19 0-18 32 4 31 29-2 23-42-4-42C0 6 1 55 29 55Z',
 swarm:'M4 31Q0 9 19 9q7 0 10 8l1-10 6-5 5 5-3 4 8-2-6 10q23 21-4 43 7-26-11-36l3 14L16 26l2 12Z',
 eye:'M0 36Q18 1 53 19L64 27Q46 61 9 43Zm9-2 12 4Q15 29 26 21Zm35 4L55 27l-10-4q4 9-1 15Zm-11 1a9 9 0 1 1 .1 0',
 fist:'M10 26v-8q5-7 9-2v16h3V10q5-6 9 0v21h3V8q5-7 9 0v23h3V13q5-6 9 1v24L43 53v6H21v-8L8 40 4 29q2-4 5-1l12 11h16l2-5H16Z',
 blast:'M34 0q4 14 14 27l2-17q24 49-16 51C12 62-4 44 9 19l6 15Q28 24 21 9l10 10ZM31 55Q47 54 41 37l-6 5-3-15q-2 10-9 15-2 11 8 13Z',
 convert:'M14 1h36l11 60H3Zm3 8-7 37 20-37Zm30 0H36l18 37ZM15 54h34L33 24ZM7 40h50v4H7Z',
}
;

Object.assign(glyphs,{
 select:'M26 1h12v11h12L32 29 14 12h12ZM10 31l18 3-8 7 11 13-5 5-12-13-7 6Zm44 0-18 3 8 7-11 13 5 5 12-13 7 6Z',
 idle:'M3 4h18L9 21h13v5H1l11-17H3Zm23 10h31L36 41h22v6H23l21-27H26ZM3 37h19L10 54h14v5H1l12-17H3Z',
 work:'M25 5l15 1 15 13-1 13-8 9-9 2-14-5-8 9-4 8 25-2 15 4-43 4q-6-1-3-9L20 30 17 16Zm4 7 12 26 6-4-10-22ZM21 26l3 5 22-15-5-3ZM10 15l-6-4 5-5 9 4-3 4Z',
 cross:'M5 5l10 3 35 34 7-6 4 5-7 7 6 9-5 4-8-8-8 7-4-5 6-7L7 15Zm54 0-2 11-16 17-8-8L49 7ZM23 33l8 7-8 8 5 6-5 5-7-7-8 8-5-5 8-8-7-7 5-4 6 6Z',
 sleep:'M29 4 43 18 40 19 57 34 51 36 48 59H17L13 36 6 34l17-15-4-1ZM27 58h11V40H27Z',
 ship:'M29 4 7 39h22Zm5 5v30h19ZM2 44h60L49 58H16Z',
 balloon:'M32 3q20 0 20 17c0 12-8 18-14 25v3H26v-3C19 38 12 32 12 20Q12 3 32 3Zm0 5q-17 10 0 32Q19 18 32 8ZM24 51h16l-2 10H26Z',
 who:'M15 21Q16 4 34 4q15 0 16 12c1 13-15 14-15 26h-9c0-15 15-16 15-24q0-7-8-7-8-1-9 10Zm17 39a6 6 0 1 1 .1 0',
 shaman:'M3 27l9-3-7-4 10-1-4-7 10 1-1-8 8 5 4-10 4 10 8-5-1 8 10-1-4 7 10 1-7 4 9 3-10 6 6 5-9 2 3 6-9-4 1-6 3-14L32 13 17 22l4 18-9 6 3-6-9-2 6-5ZM20 24l12-7 12 7-4 17-8 5-8-5Zm2 4 9 4 3-2 8-3-9 1Zm8 18h5l8 4 5 10H15l5-10Z',
});
const grainDefs=`<filter id="chisel" x="0%" y="0%" width="100%" height="100%"><feTurbulence type="fractalNoise" baseFrequency=".47" numOctaves="3" seed="75" stitchTiles="stitch"/><feColorMatrix type="saturate" values="0"/></filter>
<filter id="veins" x="0%" y="0%" width="100%" height="100%"><feTurbulence type="fractalNoise" baseFrequency=".025" numOctaves="5" seed="41"/><feColorMatrix type="saturate" values="0"/></filter>`
function grad(id,p,h=false){return `<linearGradient id="${id}" x1="0" y1="0" x2="${h?1:0}" y2="${h?0:1}">`+p.map((c,i)=>`<stop offset="${Math.round(100*i/(p.length-1))}%" stop-color="${c}"/>`).join('')+'</linearGradient>'}
const defs=`<defs>
${grad('outer',['#6c472e','#ac7840','#5f3e29','#845128','#63381c','#684126','#56341c'])}
${grad('railBg',['#8c5825','#744214','#a06a31','#95632f','#805026','#68411f','#50301b'])}
${grad('brick',['#b68544','#704521','#623918','#492710'])}
${grad('rim',['#efcb89','#9c6938','#472111','#dab168','#72451d'])}
${grad('flute',['#fada86','#b07639','#815020','#eeb45d','#543219'],true)}
${grad('flame',['#fff58b','#ffc247','#ff8a20','#f44915'])}
${grad('glint',['#ffebac','#fff1b5','#efc27c','#d6953c','#814617'])}
${grad('tile',['#edbf6d','#edbb64','#d89a41','#bd792e'])}
${grad('lighttile',['#fffbbb','#ffdb77','#f4c25d','#d79437'])}
${grad('inset',['#271710','#60412a','#84552c'])}
${grad('tag',['#f5de94','#db9c43','#f9d888'])}
${grad('dimgold',['#a3773d','#c1914e','#a7793e'])}
${grad('barAZ',['#294557','#9df0e9','#4cb6c4','#22516d','#142943'])}
${grad('barHp',['#6d140c','#ce4b1a','#b12f12','#da6826','#701424'],true)}
<radialGradient id="blueGem" cx=".30" cy=".24" r=".80"><stop stop-color="#d0ffff"/><stop offset=".2" stop-color="#3d9ace"/><stop offset=".46" stop-color="#205580"/><stop offset=".75" stop-color="#0a3350"/><stop offset="1" stop-color="#071321"/></radialGradient>
<pattern id="bands" width="4.3" height="8" patternUnits="userSpaceOnUse"><path d="M0 0V8" stroke="#082d36" stroke-width="1.1"/><path d="M1 0V8" stroke="#fffbbe" stroke-opacity=".32" stroke-width=".55"/></pattern>
<pattern id="braid" width="27" height="18" patternUnits="userSpaceOnUse"><path d="M0 11L8 3 17 12 27 2M9 15l-4-4 4-4 5 5-3 3m11 2-4-4 7-7" stroke="#ecc071" fill="none" stroke-width="1"/></pattern>
<pattern id="etch" width="70" height="78" patternUnits="userSpaceOnUse"><path d="M4 6l8 8-8 7-6-6 4-5m31 6-12 9 8 7-3 5-5-6m20 38q-15-19-4-26t17-2q-3 13-10 6m6 18 12-17-8 2m-33 4L8 44q-4 12 7 16t6 13" fill="none" stroke="#edc375" stroke-width="1.9"/></pattern>
${grainDefs}
<clipPath id="glass"><ellipse cx="99" cy="61" rx="96" ry="70"/></clipPath>
<clipPath id="headClip"><rect x="61" y="174" width="51" height="50" rx="2"/></clipPath>
<linearGradient id="shine" x1="0" y1="0" x2=".27" y2=".88"><stop stop-color="#cdf9fb" stop-opacity=".28"/><stop offset=".45" stop-color="#efffff" stop-opacity="0"/><stop offset=".7" stop-color="#16242a" stop-opacity="0"/><stop offset="1" stop-color="#100a02" stop-opacity=".34"/></linearGradient>
<radialGradient id="deepSea"><stop stop-color="#2b657a"/><stop offset="1" stop-color="#102436"/></radialGradient>
</defs>`;
const rect=(x,y,w,h,fill,rx=1,stroke='none',line=1)=>`<rect x="${x}" y="${y}" width="${w}" height="${h}" rx="${rx}" fill="${fill}" stroke="${stroke}" stroke-width="${line}"/>`;
const ball=(x,y,r,fill,stroke='none',sw=1)=>`<circle cx="${x}" cy="${y}" r="${r}" fill="${fill}" stroke="${stroke}" stroke-width="${sw}"/>`
function tile(x,y,w,h,style='tile',r=4.4){
 return rect(x+.1,y+.8,w,h,'#3e210d',r+1,'#40200d',1.1)
  +rect(x+.5,y+.3,w-1,h-1.1,style==='brick'?'url(#rim)':'url(#glint)',r,'#5c3414',.95)
  +rect(x+2.6,y+2.3,w-5.3,h-5.4,'url(#'+style+')',Math.max(r-1.5,1),'#79451e',.7)
  +`<path d="M${x+3.5} ${y+h-4}V${y+5}q0-1.6 2-1.6h${w-10}" stroke="${style==='brick'?'#dea763':'#ffe69f'}" fill="none" stroke-width=".85" opacity=".83"/>`;
}
function embellish(n=40){
 let out='';for(let i=0;i<n;i++){
  let x=(i*47.72+3.4)%198,y=(i*77.481+6)%720,w=1+(i*i*31%10)/2;
  out+=`<path d="M${x} ${y}l${w} -${w*.5}" stroke="${i%3?'#512908':'#fff2b5'}" stroke-width=".58" opacity=".28"/>`
 }return out
}
const patina=`<g style="mix-blend-mode:overlay" opacity=".42" pointer-events="none"><rect width="198" height="720" fill="#765033" filter="url(#chisel)"/><rect width="198" height="720" fill="#ac7131" filter="url(#veins)" opacity=".88"/></g><g pointer-events="none">${embellish(120)}</g>`;
Object.assign(glyphs, {
 ghosts:'M7 55L4 32C1 6 23 8 23 8L18 14Q10 16 11 29V45L15 40 15 52ZM57 55 60 32C63 6 41 8 41 8L46 14Q54 16 53 29V45L49 40 49 52ZM19 61V27C19 5 45 5 45 27V61L36 53 32 61 27 53ZM25 23V32L30 33V27ZM39 23 34 27V33L39 32Z',
 eclipse:'M30 0H34L36 10 44 13 54 8 56 11 51 20 54 28 64 30V34L54 36 51 44 56 53 54 56 44 51 36 54 34 64H30L28 54 20 51 10 56 8 53 13 44 10 36 0 34V30L10 28 13 20 8 11 10 8 20 13 28 10ZM16 32A16 16 0 1 0 48 32 16 16 0 1 0 16 32ZM32 19A13 13 0 1 0 45 32Q27 41 32 19Z',
 frenzy:'M32 0Q29 11 48 28C65 49 45 64 32 64S0 49 16 28Q29 11 32 0ZM32 24 20 38 27 37 31 55 37 34 44 36Z',
 portal:'M4 31Q9 4 33 4L29 0H45L38 14 36 10Q12 10 4 31ZM60 33Q55 60 31 60L35 64H19L26 50 28 54Q52 54 60 33ZM32 13 42 26 51 32 40 37 32 51 23 37 13 32 23 26Z',
 lock:'M13 26H16V18C16-3 48-3 48 18V26H53V60H11V26ZM23 26H41V18C41 6 23 6 23 18ZM30 44 28 53H36L34 44A5 5 0 1 0 30 44Z',
 tree:'M18 52H27L28 37Q-8 38 8 18Q11 4 25 7C30-2 53 1 52 15Q72 32 49 37L38 36 37 52H45L52 59H10ZM17 20L30 34H34L47 15 34 25 31 12 29 28Z'
});

function png(name,w,h,zoom,body) {
 const svg='<svg xmlns="http://www.w3.org/2000/svg" width="'+w*zoom+'" height="'+h*zoom+'" viewBox="0 0 '+w+' '+h+'">'+defs+body+'</svg>';
 fs.writeFileSync(path.join(target,name+'.png'),new Resvg(svg).render().asPng());
}
function border(x,y,w,h,r=3) {
 return rect(x,y,w,h,'url(#inset)',r,'#381f11',1.5)+rect(x+1.1,y+1.1,w-2.2,h-2.2,'none',r-1,'url(#glint)',1.2);
}
function panel(){
 let bg=rect(0,0,198,720,'url(#outer)',0)+rect(0,0,198,720,'url(#braid)')+rect(1,0,196,720,'#512a1788',0,'#382113',2);
 bg+=rect(2,164,194,144,'url(#railBg)',2,'#492810',1.6)+rect(3,164,192,143,'url(#etch)')+rect(3,165,192,141,'#63371985');
 bg+=rect(0,307.2,198,412.8,'url(#railBg)',.1,'#4d2e13',1.7)+'<g opacity=".33">'+rect(3,308,192,409,'url(#etch)')+'</g>';
 bg+='<ellipse cx="99" cy="66" rx="97.6" ry="66.4" fill="url(#deepSea)" stroke="#321b0c" stroke-width="2"/><ellipse cx="99" cy="66" rx="95.5" ry="65.5" fill="none" stroke="url(#rim)" stroke-width="5"/><ellipse cx="99" cy="66" rx="97.6" ry="67.6" fill="none" stroke="#efca8e" stroke-width="1.2"/>';
 bg+=border(57,170,59,57)+rect(60,173,53,51,'#1d2225',2,'#311d12');
 bg+=border(121,171,20,54,2)+rect(124,189,14,33,'#261a10',0,'#b1824d',.8);
 for(let i=0;i<3;i++)bg+=border(146,171+18.7*i,46,17);
 bg+=rect(3,229,192,2.2,'url(#rim)')+rect(4,232,190,55,'#4025115c',1);
 bg+=border(5,234,16,38,2);
 for(let i=0;i<5;i++)bg+=rect(22.8+34.4*i,233.5,32.2,53.1,'#44251882',1.9,'#3a21169c',.75);
 bg+=border(5,289,188,16)+rect(7,291,184,12,'#221612');
 bg+=patina+rect(196.3,0,1.7,720,'url(#flute)',0);
 png('CoastPanel',198,720,3,bg);
}

// Each pointer has the same hot spot. They are intentionally different
// profiles, with the coloured spell seal drawn independently at its heel.
function arrow(shape,fill,inlay,facet){
 return '<path d="'+shape+'" fill="'+fill+'" stroke="#211710" stroke-width="7.8" stroke-linejoin="round"/>'+
   '<path d="'+shape+'" fill="'+fill+'" stroke="#ffecac" stroke-width="2.2" stroke-linejoin="round"/>'+
   '<path d="'+inlay+'" fill="'+facet+'"/>';
}
const pointers=[
 arrow('M5 5L55 26 39 32 51 52 41 59 27 37 15 49Z','url(#glint)','M5 5L38 31 52 26 30 24ZM5 5 27 37 16 46 17 30ZM30 35 42 57 47 53Z','#704017'),
 arrow('M5 5Q26 20 59 22L35 33 44 53 28 38 21 58Q21 23 5 5Z','url(#tile)','M6 6Q30 26 55 23L30 32 23 51Q23 24 6 6Z','#391d18')+ball(29,30,5,'url(#blueGem)','#ffe5a6',1.5),
 arrow('M5 5L57 29 34 32 29 58Z','url(#barAZ)','M6 6 53 28 30 29 29 54Z','#e1fcfc'),
 arrow('M5 5 48 20 24 26 18 47Z','url(#inset)','M6 6 45 20 24 23 18 44Z','#f8d698')
];
// Portraits at 30 px. Keep the warm highlight and blue cloth common to
// the set. The silhouettes and the main props must also read in greyscale.
function portraits() {
 const ink='#281414',shadow='#703120',skin='#c56231',tan='#ffad5d',light='#ffe8a4',
       gold='#d99137',sea='#2879bb',night='#15233f',ice='#8fe2ff',bone='#fff8d3';
 const p=(d,fill,line='none',w=2)=>'<path d="'+d+'" fill="'+fill+'" stroke="'+line+'" stroke-width="'+w+'" stroke-linejoin="round" stroke-linecap="round"/>';
 const edge=(body)=>'<g stroke-linejoin="round">'+body+'</g>';
 const face=(eyes=ink)=>p('M19 23L24 14H39L44 28L40 39L32 44L23 39Z',shadow,ink,3)
  +p('M21 23L23 16L38 19L36 33L30 40L25 37Z',skin)+p('M22 25L24 21L26 27L31 28L26 33Z M31 26L33 31L30 32Z',tan)
  +p('M21 24L29 26L28 29L23 28Z M33 26L41 23L39 28L34 29Z M28 35L36 34L35 36L29 37Z',eyes);
 const brave=edge(
    // Blue shoulder sash, high tied hair and a log across the shoulder.
    p('M9 40L47 17Q60 13 61 33L26 53Z',shadow,ink,3)
   +p('M15 39L49 18L53 24L22 44Z',tan)+p('M29 43L51 29',ink,ink,3)
   +ball(52,26,9,gold,ink,3)+ball(52,25,5,light,'#8f4626',2)+ball(52,25,2,shadow)
   +p('M3 53Q3 39 19 36L27 33L39 35L51 39Q58 42 60 54L45 59L27 62L12 57Z',skin,ink,3.5)
   +p('M6 51Q6 38 23 39L26 44L13 44Z M27 47L35 46L28 53L16 48Z',tan)
   +p('M11 56L15 46L17 53L29 58L40 48L56 46L58 53L35 61L23 61Z',shadow)
   +face()+p('M18 32Q10 13 24 12Q40 5 44 19L46 35L39 30L36 21L27 20L21 25L20 31Z',ink)
   +ball(28,8,6,ink)+p('M22 15L29 11L36 13L26 14Z M23 8Q25 3 30 5Z','#986047')
   +p('M21 14L29 11L35 12L37 15L24 17Z',light)
   +p('M17 22Q28 14 43 19L44 23Q34 20 18 26Z M24 58L44 37L52 40L34 61Z',sea,ink,2.2)
   +p('M18 22L34 18L28 21L18 24Z M29 56L45 38L48 39Z',ice)+ball(18,32,2.6,light));
 const war=edge(
    p('M5 56L7 42L27 34H40L56 45L52 56L31 61Z',shadow,ink,4)
   +p('M7 50L10 42L20 38L27 45L15 44Z M9 54L24 47L32 57L20 59Z',tan)
   +p('M19 18L34 10L46 21L43 38L33 46L17 40Z',ink,ink,4)
   +p('M19 29L25 35L38 33L42 26L40 40L30 45L20 39Z',skin)
   +p('M17 16Q34 2 46 17L44 27L34 24L32 33L27 33L26 24L17 27Z',sea,ink,3)
   +p('M18 18L31 9L40 12L26 15L20 22Z',ice)
   +p('M29 10H34L32 29L28 30Z M15 19L45 18V23L16 24Z',gold,ink,1.7)
   +p('M18 17Q9 14 10 3Q-3 15 15 27L20 26Z M44 17Q55 14 53 3Q66 13 48 27L43 26Z',light,ink,3.5)
   +p('M7 10Q6 21 17 23L14 19Z M56 9L54 17L46 22Q55 22 56 9Z','#bf7732')
   +p('M18 26L26 28L23 30Z M35 28L43 26L38 30Z M31 13L33 17L30 19L28 17Z',bone)
   +ball(46,45,15,sea,ink,3)+ball(46,45,12,night,light,2)
   +p('M46 34L56 46L46 56L36 45Z',sea)+ball(46,45,5,gold,ink,2)+ball(44,43,2.5,light));
 const fire=edge(
    p('M2 53L6 43L18 37L25 36L43 39L54 54L28 62Z',shadow,ink,3)
   +p('M4 52Q7 41 19 40L15 47L20 57Z M23 46L34 48L36 56L29 53Z',tan)
   +p('M8 45L24 60L31 60L37 43L31 41L26 55L14 41Z',sea,ink,2)
   +'<g transform="translate(-4 3)">'+face()+'</g>'
   +p('M12 39Q5 30 12 18L18 13L23 15L17 6Q33 3 37 12L42 26L35 34L31 23L19 27L18 35Z',ink)
   +p('M17 24Q7 18 12 9L19 16Q18 7 29 2L30 10L36 6L38 18L31 23Z','#ca3020',ink,2.5)
   +p('M17 20L14 13L23 18L27 7L30 17L35 12L33 21L25 22Z','#ffad22')
   +p('M13 26L35 20L37 25L14 31Z',gold,ink,2)+p('M14 26L29 23L16 28Z',bone)
   +p('M36 49L39 40L47 41L54 37L59 40L54 55L46 59Z',skin,ink,3)
   +p('M45 44L54 41L58 43L55 52L43 56Z',gold,ink,2)+p('M46 45L56 43L51 47Z',bone)
   +p('M50 42C33 40 37 22 44 18L44 25Q53 18 48 10Q60 15 57 28L61 24Q64 40 50 42Z','#ed4417',ink,3)
   +p('M50 40Q39 35 44 28L47 31L54 20Q55 31 58 31Q57 39 50 40Z','#ffad28')
   +p('M50 40Q46 36 51 29L54 36L53 39Z',bone));
 const priest=edge(
    p('M4 55L10 41L13 26Q18 7 31 9Q42 9 45 31L50 42L55 55L33 62L18 60Z',bone,ink,3.6)
   +p('M9 54L14 37L23 44L18 57Z M38 17L43 36L53 51L40 54L31 47Z','#bf9463')
   +p('M15 25Q14 10 27 9Q42 6 41 28L32 41L24 39L17 34Z',skin,ink,3)
   +p('M17 21Q19 7 30 11L34 18L27 23L28 29L21 30Z',tan)
   +p('M19 17Q24 9 30 13L26 15L24 19Z',light)
   +p('M16 23L26 26L25 29L20 28Z M30 26L40 22L37 28L31 29Z M21 32L33 31L34 35L25 39Z',ink)
   +p('M17 31L27 35L36 30L32 43L26 47L20 39Z',bone,ink,1.6)
   +p('M10 36L26 45L43 34L46 42L30 51L29 60L23 59L22 50L9 43Z',sea,ink,2.4)
   +ball(26,49,4,gold,ink,1.3)+ball(25,48,1.8,light)
   +p('M51 5L56 4L55 13L62 12V19H55L53 57H47L49 19H42V13H50Z',gold,ink,3)
   +p('M51 13L51 7L54 6L53 16L44 16L44 14Z',bone)
   +p('M44 50Q39 41 53 40L57 44L55 49L48 52Z',skin,ink,2.8)+p('M45 46L46 43L54 42L54 44Z',tan));
 const spy=edge(
    p('M4 55Q2 44 13 36L11 21Q22 4 34 4Q48 5 54 29L49 37L60 45L61 54L34 62L18 59Z',night,ink,4)
   +p('M12 31L13 19Q27 4 34 6L41 11L30 10L21 22L20 31Z M45 14L53 28L48 36L41 32Z M33 59L48 40L56 45Z','#435e90')
   +p('M15 20L21 14L17 24L17 32L12 27Z M32 7L39 9L28 11L20 20Z M4 50L12 39L18 45Z','#90bfde')
   +p('M13 26L33 15L51 26L43 39L31 52L13 36Z','#100e18')
   +p('M15 24L33 17L50 24L45 29L32 26L20 30Z','#ae593a')
   +p('M17 24L28 26L25 29L20 28Z M34 26L45 23L40 28L35 29Z',bone)
   +p('M15 33L31 29L47 32L36 39L20 39Z M22 40L36 42L31 48Z M7 43L15 38L33 59L22 60Z',sea,ink,1.8)
   +p('M19 33L31 30L41 32L29 33L21 36Z M11 43L15 39L18 46Z',ice)
   +p('M25 16L33 10L39 16L33 21Z M38 54L50 40L53 45L38 57Z',gold,ink,1.8)+ball(33,16,2,light));
 return [brave,war,fire,priest,spy];
}

function seals() {
 const list=Object.values(glyphs).map(d=>'<path fill="white" fill-rule="evenodd" transform="translate(2 2) scale(.9375)" d="'+d+'"/>');
 list.splice(28,0,...portraits());
 if(list.length!==48)throw Error('Update the numbered atlas entries');
 for(const g of ['tile','lighttile','brick','dimgold'])
   list.push(tile(1.8,1.45,60.25,60.1,g,4.6)+'<rect x="5" y="5" width="54" height="53" filter="url(#chisel)" opacity=".058"/>');
 list.push(ball(32,32,30,'#452610')+ball(32,31,25,'url(#blueGem)','#ffe8a6',3));
 list.push(rect(0,0,64,64,'url(#barAZ)',0)+rect(0,0,64,64,'url(#bands)',0));
 list.push(rect(0,0,64,64,'url(#barHp)',0));
 list.push(ball(32,32,27,'#af743762','#ffe6a6',7)+ball(32,32,23,'none','#6b3c1c',6));
 // Orders use a simple ink silhouette on the same amber keys as the plans.
 for(const path of [
    'M1 32Q31-11 63 32Q31 76 1 32ZM13 32Q32 55 51 32Q32 9 13 32ZM32 21A11 11 0 1 1 31.8 21Z',
    'M4 35L29 11 29 3 61 4 60 35 54 35 54 17 24 47 17 40 46 11 35 11 9 40ZM34 44 42 52 50 44 56 50 45 62 29 47ZM3 54 13 43 21 51 10 62Z',
    'M16 53Q11 47 2 30Q2 23 8 25L16 32V12Q17 5 23 8L24 27H27V6Q31 0 35 6V26H38V9Q42 3 46 10V29H49V17Q53 11 57 18L57 36Q55 47 47 54V61H16ZM28 35L35 45 42 35Z',
    'M5 10L32 2 59 10Q60 47 32 63Q4 47 5 10ZM13 16Q15 39 32 54Q49 39 51 16L32 10ZM27 17H37V28H45V36H37V43L32 48 27 43V36H19V28H27Z'
 ])list.push('<path fill="white" fill-rule="evenodd" d="'+path+'"/>');
 list.push(tile(2,2,60,59,'inset',7)+ball(32,32,24,'url(#blueGem)','#ffd56e',2)+
    '<path d="M10 28L25 13 30 21 45 15 42 26 28 30 21 26 17 33ZM28 35L45 30 41 43 32 52 24 43Z" fill="#b2b86a"/>'+ball(23,20,4,'#fcffff'));
 list.push('<path d="M25 4H5V24M39 4H59V24M5 40V59H25M59 40V59H39" stroke="white" fill="none" stroke-width="5"/>');
 list.push('<path d="M29 4H35V24H55V30H35V52H29V30H9V24H29Z" fill="white"/>');
 list.push('<path d="M9 25H55V32H9Z" fill="white"/>');
 png('CoastSeals',512,512,3,list.map((s,i)=>'<g transform="translate('+(i%8*64)+' '+(Math.floor(i/8)*64)+')">'+s+'</g>').join(''));
}
panel();
seals();

// Five pointer families. Layout in each 32-tile block is
// 12 actions followed by the twenty spells in simulation order.
// Same hit point as the spell emblems. A blade and chips above the
// trunk mean fell the tree. A pair of cut logs means collect the pile.
function timber(fell) {
 const dark='#231209',edge='#ffe7a4';
 const p=(d,f,e=dark,n=3.5)=>'<path d="'+d+'" fill="'+f+'" stroke-linejoin="round" stroke="'+e+'" stroke-width="'+n+'"/>';
 const log=p('M4 39L41 27C51 25 62 33 60 44L22 59Z','#b8642a')
   +p('M7 40L43 28Q51 28 54 33L16 47Z','#f8bb63',edge,1.4)
   +p('M24 50L59 38L57 43L24 55Z','#64321c',dark,1.4)
   +ball(14,48,11,'#ffdc8b',dark,4)+ball(14,48,6,'#fcbd62','#a65323',2.25)+ball(14,48,2,dark);
 if(!fell)return '<g transform="translate(5 -17) scale(.88)">'+log+'</g>'+log;
 return log+p('M8 21L53 3L59 10L11 29Z','#c46826',dark,4)
   +p('M31 14L52 5L55 8L34 16Z','#ffdf80',edge,1.2)
   +p('M13 10L26 6L31 19Q32 25 45 25Q38 39 17 40Q23 29 18 21Z','#57748e',dark,4.3)
   +p('M21 31Q33 31 41 26Q35 36 20 38Z','#f3ffff','#f8f9e5',1)
   +p('M16 11L24 8L27 16L19 18Z','#cce6fb',dark,1.5)
   +p('M3 31L11 30L16 36Z M12 12L7 5L3 14Z M45 23L56 15L55 23Z',edge,dark,2.4);
}
const action = [
 '', null,null,
 'M4 3L30 6 44 19 36 28 20 19 8 26ZM24 28 35 34 16 62 4 53Z',
 'M4 10H39V21H15V43H39V54H4ZM28 27H43V16L62 32 43 48V37H28Z',
 null, glyphs.magic, glyphs.cross, glyphs.who, glyphs.hut,null,null
];
const order=['blast','bolt','wind','swarm','eye','mind','rain','ghosts','erode','swamp','bridge','angel','quake',
 'flatten','volcano','convert','eclipse','fist','frenzy','portal'];
const infill=['#ffad32','#9ae5ff','#f7e3bc','#ffdf6a','#acefeb','#ff8cde','#ff803a','#dcf6ff','#e6be6b','#a6e66a','#94ffd4',
 '#f7ddff','#ffc472','#b7f47c','#ff823a','#8eeff8','#ebbabe','#8fdfff','#ff7c72','#bfb6ff'];
function cursor(style,i,plan=null) {
 const icon=style===4;
 if(icon && i===0)return '<g transform="scale(.76)">'+pointers[1]+'</g>';
 const arrow=i===11 || icon?'':'<g transform="scale('+(i==0?.76:(style===3?.47:style===1?.52:.55))+')">'+pointers[style]+'</g>';
 if(i===0)return arrow;
 if(i===1||i===5) {
   const zoom=icon?.85:.56,shift=icon?32:style===3?38:42;
   return '<g transform="translate('+shift+' '+shift+') scale('+zoom+') translate(-32 -32)">'+timber(i===5)+'</g>'+arrow;
 }
 if(i===11)return '<path d="M32 3 20 17H27V27H17V20L3 32 17 44V37H27V47H20L32 61 44 47H37V37H47V44L61 32 47 20V27H37V17H44Z" fill="url(#glint)" stroke="#29160b" stroke-width="3"/>';
 const seal=plan ?? (i<12?action[i]:glyphs[order[i-12]]);
 const fire=i===12;
 const size=icon?(fire?33:i===7?36:39):(i<12?29:[25,28,22,33][style])-(fire?3:0);
 const shade=i<12?['','#d7f28b','','#ffdf77','#acfcdd','#cff878','#fddb85','#ff7963','#95edff','#ffe5ad'][i]:infill[i-12];
 const tint=style===0||style===2?'#17101a':'#100e11';
 function shape(stroke,w,c) {
  return '<path d="'+seal+'" transform="translate(-'+size/2+' -'+size/2+') scale('+size/64+')" fill="'+c+'" fill-rule="evenodd" stroke-linejoin="round" stroke="'+stroke+'" stroke-width="'+w+'"/>';
 }
 let piece;
 if(i===2 || i===10)piece=ball(0,0,12,'#271611','#210f07',7)+ball(0,0,12,'none','#ff7258',3.5)+
   '<path d="M-9 9L9 -9" stroke="#ff7258" stroke-width="4"/>';
 else if(style===0 || style===2){
  piece=(style===0?ball(0,0,17,'url(#brick)','#2f1509',3.2)+ball(0,0,15,'#29180f','#ffe09e',1.65):
     '<path d="M0-19L19-4 15 10 0 19 -15 10 -19-4Z" fill="#1a2437" stroke="#16121c" stroke-width="5"/><path d="M0-19L19-4 15 10 0 19 -15 10 -19-4Z" fill="#1a2437" stroke="#a5eaff" stroke-width="2"/>');
  piece+=shape('none',0,shade);
 }else if(icon){
   piece=shape('#140e0a',9,'#140e0a')+shape('#ffedbb',1.6,fire?'url(#flame)':shade);
   if(fire)piece+='<path d="M-1 12Q-8 11 -4 5L0 0 1 6 5 3Q9 10 -1 12Z" fill="#fff7a1"/>';
 }else{
   piece=shape(tint,10,tint)+shape(shade,1,shade);
   if(fire)piece+='<path d="M-4 9Q-8 6 -2 -4Q-2 4 1 1L4-3Q8 8 0 10Z" fill="#fff3a5"/>';
 }
 const shift=icon?32:style===3?38:42;
 return '<g transform="translate('+shift+' '+shift+')">'+piece+'</g>'+arrow;
}
let hands='';
for(let style=0;style<5;style++)
 for(let slot=0;slot<32;slot++)
    hands+='<g transform="translate('+(slot%8)*64+' '+(Math.floor(slot/8)+style*4)*64+')">'+cursor(style,slot)+'</g>';
// The household uses slot 9. The remaining plans follow the same order
// as the eight seals after it in the build panel.
const plans=Object.values(glyphs).slice(4,12);
plans.forEach((plan,i)=>hands+='<g transform="translate('+(i*64)+' 1280)">'+cursor(4,9,plan)+'</g>');
// Role actions. Keep the hit point at the heart of an isolated emblem,
// or at the tip of the pointer when the player chooses a pointer family.
function badge(style,slot){
 const gold='#ffedba',ink='#1c1213';
 function metal(d,c,edge=gold){
  return '<path d="'+d+'" fill="'+c+'" stroke="'+ink+'" stroke-width="7" stroke-linejoin="round"/>'+
   '<path d="'+d+'" fill="'+c+'" stroke="'+edge+'" stroke-width="2.15" stroke-linejoin="round"/>';
 }
 const fill=(d,c)=>'<path d="'+d+'" fill="'+c+'"/>';
 let art;
 if(slot===0){
  // A two-facet blue shield with a white sun at its heart.
  art=metal('M32 4Q41 12 55 12L53 35Q50 49 32 60Q14 49 11 35L9 12Q23 12 32 4Z','#efb446')+
    fill('M32 10Q39 16 50 17L48 34Q45 45 32 54Q19 45 16 34L14 17Q25 16 32 10Z','#125f93')+
    fill('M32 10Q25 16 14 17L16 34Q19 45 32 54Z','#38bddb')+
    fill('M32 13L36 26 46 30 36 34 32 47 28 34 18 30 28 26Z','#fffde4');
 }else if(slot===1){
  // A carved theatrical mask with negative eye sockets.
  art=metal('M5 9L22 16 32 9 42 16 59 9 54 39 42 50 32 58 22 50 10 39Z','#f1d5fd')+
   fill('M32 11L42 18 57 12 52 38 41 48 32 55Z','#b074d0')+
   fill('M11 22Q22 22 29 31L26 36Q13 35 11 22ZM53 22Q42 22 35 31L38 36Q51 35 53 22ZM24 46L32 40 40 46 32 44Z',ink)+
   fill('M32 10L37 18 32 26 27 18Z','#ffad33');
 }else if(slot===2){
  // A tall scarlet torch with a second, smaller white-hot core.
  art=metal('M32 59C12 57 3 40 15 22Q15 32 22 32C29 26 21 15 34 3Q34 12 44 21L47 14C66 41 48 59 32 59Z','#ff5520')+
   fill('M32 57C20 53 16 45 22 36L27 42Q33 34 32 22Q52 41 42 52L37 56Z','#ffbb27')+
   fill('M32 57Q24 51 34 39Q35 46 40 48Q39 55 32 57Z','#fff9b0');
 }else{
  // An orator, arms raised, with two waves of sound.
  art=metal('M6 25L12 20Q24 36 32 34Q41 36 52 20L58 25Q50 39 40 41L44 57H20L24 41Q14 39 6 25Z','#f5c451')+
   ball(32,23,9,ink,ink,5)+ball(32,23,7,'#ffffce',gold,2)+
   metal('M12 16Q31-6 52 16L48 20Q32 5 16 20Z','#ffbc49');
 }
 const icon=style===4;
 const size=icon?.81:.56,shift=icon?32:style===3?39:43;
 const hand=icon?'':'<g transform="scale('+(style===3?.47:style===1?.52:.55)+')">'+pointers[style]+'</g>';
 return '<g transform="translate('+shift+' '+shift+') scale('+size+') translate(-32 -32)">'+art+'</g>'+hand;
}
for(let style=0;style<5;style++)
 for(let action=0;action<4;action++){
  const tile=168+4*style+action;
  hands+='<g transform="translate('+(tile%8)*64+' '+Math.floor(tile/8)*64+')">'+badge(style,action)+'</g>';
 }
png('CoastPointers',512,1536,2,hands);
