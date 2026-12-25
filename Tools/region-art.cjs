// Run node Tools/region-art.cjs to draw the region tiles and transparent parallax planes.
// Add --preview to export a static scenery sheet to the workspace root.
const fs=require('node:fs'),z=require('node:zlib'),path=require('node:path');
const dir=path.resolve(__dirname,'../Assets/Game/PixelArt/Resources/Sprites');
fs.mkdirSync(dir,{recursive:true});
const W=480,H=270,pixels=new Uint32Array(W*H),tau=2*Math.PI;
let seed=134977;
const rand=()=>((seed=Math.imul(seed,1664525)+1013904223>>>0)/4294967296);
const r=(a,b)=>a+Math.floor(rand()*(b-a+1)),pick=a=>a[r(0,a.length-1)];
const mix=(a,b,t)=>[16,8,0].reduce((v,s)=>v|(Math.max(0,Math.min(255,Math.round((a>>s&255)*(1-t)+(b>>s&255)*t)))<<s),0);
function idx(x,y){return Math.floor(y)*W+((Math.floor(x)%W)+W)%W}
function dot(x,y,c){if(y>=0&&y<H)pixels[idx(x,y)]=c}
function rect(x,y,w,h,c){for(let j=0;j<h;j++)for(let i=0;i<w;i++)dot(x+i,y+j,c)}
function line(x,y,u,v,c){let n=Math.max(1,Math.ceil(Math.hypot(u-x,v-y)));for(let i=0;i<=n;i++)dot(Math.round(x+(u-x)*i/n),Math.round(y+(v-y)*i/n),c)}
function circle(x,y,d,c){for(let j=-d;j<=d;j++){let a=Math.floor(Math.sqrt(d*d-j*j));rect(x-a,y+j,2*a+1,1,c)}}
function grad(y,h,a,b){for(let j=0;j<h;j++)rect(0,y+j,W,1,mix(a,b,Math.floor(j/3)*3/h))}
function glow(x,y,w,h,c,f=.5){for(let j=-h;j<=h;j++)for(let i=-w;i<=w;i++){let d=i*i/(w*w)+j*j/(h*h);if(d<1)dot(x+i,y+j,mix(pixels[idx(x+i,y+j)],c,Math.floor(f*(1-Math.sqrt(d))**2*32)/32))}}
function wire(x,y,w,s,c){for(let i=0;i<w;i++)dot(x+i,y+4*s*i/w*(1-i/w),c)}
const preview=process.argv.includes('--preview'),planes=new Map();
function png(name,alpha=false,width=W,height=H,source=pixels){
  if(preview)planes.set(name,source.slice());
  function word(i){let b=Buffer.alloc(4);b.writeUInt32BE(i>>>0);return b}
  function chunk(tag,body){let raw=Buffer.concat([Buffer.from(tag),body]),crc=-1;
    for(let b of raw){crc^=b;for(let i=0;i<8;i++)crc=(crc>>>1)^((crc&1)?0xedb88320:0)}
    return Buffer.concat([word(body.length),raw,word(~crc)])}
  let stride=alpha?4:3,raw=Buffer.alloc((stride*width+1)*height);
  for(let y=0;y<height;y++)for(let x=0;x<width;x++){
    let c=source[y*width+x],f=Math.max(0,(y-127)/112);
    if(c===0xff000000)continue;
    if(!alpha)c=mix(c,0x0d0a22,Math.min(.84,f*.7));
    let at=y*(stride*width+1)+x*stride+1;raw.writeUIntBE(c,at,3);if(alpha)raw[at+3]=255
  }
  const folder=path.join(dir,require('./sprite-paths.json')[name]||'Misc');
  fs.mkdirSync(folder,{recursive:true});
  fs.writeFileSync(path.join(folder,name+'.png'),Buffer.concat([Buffer.from('89504e470d0a1a0a','hex'),chunk('IHDR',Buffer.concat([word(width),word(height),Buffer.from([8,alpha?6:2,0,0,0])])),chunk('IDAT',z.deflateSync(raw)),chunk('IEND',Buffer.alloc(0))]))
}
const ink=0x100d22,edge=0x51436c,slate=0x252343,rose=0xff548d,blue=0x47d5d8,gold=0xffbb60;
function light(x,y,w,c){glow(x+(w>>1),y,w+10,14,c,.44);rect(x,y,w,2,c);rect(x+1,y,w-2,1,mix(c,0xffffff,.55))}
function clouds(count,c){for(let i=0;i<count;i++){
  let x=r(0,W),y=r(7,105),w=r(16,87);
  for(let j=0;j<7;j++)rect(x+r(-12,8),y+j,Math.floor(w*(1-j/10)),1,mix(pixels[idx(x,y)],c,.45))
}}
function skyline(base,maxHeight,color,lit,step){
 for(let x=0;x<W;){
  let w=r(3,10)*step,h=r(4,maxHeight),y=base-h;
  let c=mix(color,ink,rand()*.28),side=mix(c,0x8272c0,.16);
  rect(x,y,w,h,c);rect(x,y,Math.ceil(w/4),h,side);
  rect(x+1,y-r(2,7),w-3,9,c);rect(x+w-4,y-r(4,17),1,18,c);
  if(w>12&&rand()<.4){rect(x+3,y-17,1,18,c);dot(x+3,y-17,rose)}
  for(let j=y+2;j<base-2;j+=step+2){
   if(rand()<.24){rect(x,j,w,1,mix(side,c,.35));continue}
   for(let i=1;i<w-1;i+=step+1)if(rand()<.33)rect(x+i,j,step,1,pick(lit))
  }
  x+=w+r(0,3)
 }
}
function tower(x,y,w){
 rect(x+5,y-21,w-12,32,slate);rect(x+7,y-32,3,33,ink);
 for(let i=0;i<4;i++)rect(x+11+5*i,y-10,2,12,ink);
 rect(x,y,w,216-y,ink);rect(x+3,y,w-8,216-y,0x262246);
 for(let j=y+3;j<207;j+=9){
  rect(x+2,j,w-4,6,0x161330);
  for(let i=3;i<w-4;i+=5)rect(x+i,j+1,3,3,pick([0x206080,0x182444,0xb63b73,0x5f4494,0x17233c]))
  rect(x-2,j+6,w+5,2,0x372858)
 }
 rect(x+w-9,y,6,200-y,ink);rect(x+w-7,y+3,1,83,blue);
 rect(x-6,y+12,11,45,ink);rect(x-5,y+13,9,43,0x812954);
 for(let j=0;j<5;j++){let a=y+15+j*8;rect(x-4,a,7,1,rose);rect(x-2,a-1,1,6,rose);line(x+1,a+1,x-3,a+5,rose)}
 glow(x,y+30,22,44,rose,.32);light(x+3,y-1,w-11,blue)
}
function surface(){
 grad(0,158,0x151031,0xbd4880);grad(158,112,0xa75287,0x261533);
 glow(325,99,145,120,0xff867b,.8);circle(320,73,28,0xff988b);
 clouds(39,0x562060);skyline(170,103,0x63376d,[0xb07498,0xe47595],1);
 skyline(201,145,0x352556,[0xb0427e,0x336799,0x80669c],2);
 glow(142,136,135,58,0x26bbc3,.6);
 for(let x=0;x<480;x+=80){
  rect(x,139,6,67,slate);line(x,163,x+29,135,slate);
  for(let i=0;i<80;i+=8)rect(x+i,128,1,6,ink)
 }
 rect(0,127,480,1,ink);rect(0,134,480,6,ink);rect(0,136,480,1,0x9a415a);
 skyline(229,78,0x161330,[0x773760,0x33759c],3);
 tower(38,42,39);tower(225,87,32);tower(405,61,45);
 for(let j=0;j<4;j++){wire(65,13+j*3,372,31+j*4,ink);wire(437,13+j*3,108,19+j,ink)}
 for(let i=0;i<125;i++)rect(r(0,479),r(147,201),r(1,15),1,pick([0x3e245b,0x20234c]));
 png('Surface')
}
function bridge(){
 grad(0,139,0x3a163c,0xfe8554);grad(139,131,0x8e4061,0x191735);
 circle(319,79,49,0xffcf78);glow(318,78,124,111,0xffae57,.45);
 for(let y=74;y<125;y+=7)rect(267,y,105,1+Math.floor((y-74)/17),0xef765a);
 clouds(38,0x78234c);skyline(140,46,0x923952,[0xf4936d],1);
 skyline(145,38,0x462445,[0xc96062,0x6e4a77],1);
 for(let i=0;i<810;i++){let x=r(0,479),y=r(145,210);rect(x,y,r(2,16),1,Math.abs(x-311)<r(4,50)?0xf1946c:pick([0x5b335b,0x9f4d65,0x502643]))}
 for(let i=0;i<5;i++)wire(85,-9+i,480,104,ink);
 for(let i=0;i<480;i+=16)rect(85+i,-7+416*i/480*(1-i/480),1,205,0x292039);
 for(let x of [70,92]){
  rect(x,0,13,215,ink);rect(x+1,0,3,210,0x57304a);
  for(let j=0;j<210;j+=21){rect(x-2,j,17,5,0x20162b);rect(x+12,j,2,5,rose);line(x,j,x+13,j+19,slate)}
 }
 for(let j=0;j<174;j+=31){line(80,j,94,j+28,ink);line(94,j,80,j+28,ink)}
 for(let x=0;x<W;x+=40){rect(x,187,4,36,ink);rect(x+12,187,1,36,slate);rect(x+26,187,1,36,slate);light(x,187,4,gold)}
 rect(0,185,480,3,ink);rect(0,198,480,2,ink);png('Bridge')
}
function pipe(y,h,c){
 rect(0,y-1,W,h+4,ink);grad(y,h,c,ink);rect(0,y+1,W,1,mix(c,0xa0e3fa,.24));
 for(let x=0;x<W;x+=60){rect(x,y-2,5,h+5,ink);rect(x+1,y-2,1,h+3,c);dot(x+3,y,blue)}
}
function girder(x,y,h,w,c){
 rect(x-3,y,w+6,h,ink);rect(x,y,w,h,c);rect(x+3,y,w-6,h,mix(ink,c,.36));
 for(let j=0;j<h-10;j+=22){rect(x-1,y+j,w+2,4,ink);dot(x+1,y+j+2,c);dot(x+w-2,y+j+2,c);line(x+2,y+j+4,x+w-3,y+j+18,c)}
}
function tunnel(){
 grad(0,270,0x15152b,0x252044);
 for(let i=0;i<960;i++){let x=r(0,479),y=r(10,212);rect(x,y,r(1,3),r(2,28),pick([0x23233b,0x13182c,0x26263e]))}
 for(let x=60;x<W;x+=120){
  for(let [d,c] of [[55,ink],[53,0x323356],[51,0x1b2b47],[48,0x4b6178],[46,ink],[42,0x283956],[40,0x101125]])circle(x,103,d,c);
  for(let i=0;i<24;i++){
   let a=tau*i/24;
   circle(x+Math.round(Math.cos(a)*49),103+Math.round(Math.sin(a)*49),1,0x0f1629)
  }
  for(let i=0;i<8;i++){
   let a=tau*i/8+(x%71)/11;
   for(let j=8;j<38;j++){let b=a+j*.013;
    line(x+j*Math.cos(b),103+j*Math.sin(b),x+j*Math.cos(b+.42),103+j*Math.sin(b+.42),j<35?0x233555:0x326072)}
  }
  circle(x,103,10,ink);circle(x,103,7,0x51446a);
  for(let y=-36;y<=36;y+=6){let v=Math.floor(Math.sqrt(40**2-y**2));rect(x-v,103+y,v*2,1,ink)}
  rect(x-25,153,49,6,ink);for(let i=-22;i<22;i+=6)line(x+i,153,x+i-4,157,0xbf6834);
  girder(x-66,0,221,12,0x354364);light(x-66,82,12,gold);glow(x-60,82,46,74,0xff682f,.37);
  wire(x-60,30,120,23,ink);wire(x-60,33,120,18,ink)
 }
 pipe(0,17,0x344972);pipe(22,9,0x763551);pipe(166,12,0x45607a);pipe(189,21,0x363859);
 for(let x=0;x<W;x+=120)light(x+29,37,42,blue);
 png('Tunnel')
}
function underground(){
 grad(0,270,0x0f1726,0x13505f);
 for(let y=44;y<194;y+=9)for(let x=0;x<W;x+=16){
  let c=pick([0x226071,0x23576d,0x1e5066,0x184659]);
  rect(x,y,15,8,c);rect(x,y,15,1,mix(c,blue,.15))
 }
 rect(0,68,W,11,0x173550);rect(0,76,W,2,0xdf605b);
 for(let x=0;x<W;x+=160){
  rect(x+18,86,121,111,ink);rect(x+20,87,117,6,0x367184);
  for(let i=0;i<2;i++){
   let a=x+23+i*57;
   gradDoor(a,96,55,96,0x245366);
   rect(a+5,99,44,36,ink);
   for(let j=0;j<28;j++)rect(a+7,102+j,40,1,mix(0x224d68,0x11182c,j/28))
   for(let j=0;j<3;j++)line(a+8+5*j,125,a+23+5*j,102,0x30687b);
   rect(a+1,151,53,4,0x95605a);
   for(let j=0;j<5;j++)rect(a+3,163+3*j,47,1,0x132639)
  }
  for(let j=0;j<3;j++){wire(x,27+j,160,29-j*4,ink)}
  rect(x+48,48,62,18,ink);rect(x+51,51,56,11,0x1c3143);
  for(let j=0;j<17;j++)rect(x+54+3*j,54,2,r(2,5),pick([gold,0x765468]));
  light(x+36,80,83,blue);glow(x+80,84,86,82,0x15ced2,.42)
  girder(x-8,20,180,17,0x36435a);rect(x-12,54,25,5,ink);light(x-6,64,14,gold);
  for(let j=0;j<3;j++){let y=116+j*9;rect(x-8,y,17,6,0x37283d);line(x+5,y,x-5,y+5,rose)}
 }
 pipe(5,13,0x31445b);pipe(25,6,0x2b5266);pipe(194,18,0x35465e);
 for(let x=0;x<W;x+=12)rect(x,187,8,2,0xe68c47);
 png('Underground')
}
function gradDoor(x,y,w,h,c){for(let j=0;j<h;j++)rect(x,y+j,w,1,mix(c,ink,j/h*.75))}
function carriage(){
 grad(0,270,0x583854,0x241930);
 rect(0,51,W,6,ink);rect(0,60,W,1,0xf28361);
 for(let x=0;x<W;x+=240){
  rect(x+12,69,137,73,ink);rect(x+15,72,131,67,0x81617b);rect(x+17,74,127,63,0x102436);
  for(let i=0;i<85;i++)rect(x+r(18,115),r(77,131),r(4,27),1,pick([0x234161,0x2d4861,0x175e7b,0x143348]));
  for(let i=0;i<4;i++)rect(x+26+i*30,90+i*7,23,2,0x41b0bd);
  for(let i=0;i<8;i++)line(x+25+i,132,x+65+i,75,0x275168);
  rect(x+77,74,4,64,ink);rect(x+9,148,143,45,ink);
  for(let i=0;i<5;i++){
   let a=x+12+i*28;gradDoor(a,149,26,27,0xa04d77);rect(a+1,149,24,2,0xc6617b);
   rect(a,178,26,9,0x633455);rect(a+1,178,25,2,0xac5772)
  }
  rect(x+160,44,77,165,ink);
  for(let i=0;i<2;i++){
   let a=x+163+i*36;gradDoor(a,48,34,152,0x815270);rect(a+3,69,28,66,ink);
   rect(a+5,72,24,60,0x1b455c);rect(a+5,97,24,3,blue);
   for(let j=0;j<4;j++)rect(a+3,163+j*4,27,2,ink)
  }
  rect(x+183,43,32,12,ink);light(x+189,47,18,rose);
  for(let i=0;i<4;i++){
   let a=x+30+i*33;rect(a,33,3,20,ink);
   line(a+1,51,a-5,61,gold);line(a+1,51,a+7,61,gold);rect(a-5,61,13,2,gold)
  }
  for(let a of [x+6,x+153]){
   rect(a,28,6,181,ink);rect(a+1,29,3,179,0x81587a);rect(a+2,29,1,169,0xee8f79)
  }
  light(x+32,15,94,0xffb378);glow(x+77,18,106,82,0xff7059,.37);
 }
 pipe(28,5,0xa65f79);pipe(1,6,0x65415c);
 png('Carriage')
}
surface();underground();tunnel();carriage();bridge();

// Separate RGBA strips for parallax, feet and near silhouettes.
const blank=0xff000000,deep=0x100e23,plum=0x352443;
function layer(name,paint){
 pixels.fill(blank);paint();png(name,true)
}
function person(x,y,s,near=false){
 const jacket=near?pick([0x17122b,0x21182f,0x100e20]):pick([0x38435b,0x563651,0x26415c,0x382f55,0x874746]);
 const rim=near?0x53304c:pick([0xba6559,0x4a899b,0x987197]);
 const box=(a,b,w,h,c)=>rect(x+a*s,y+b*s,w*s,h*s,c);
 box(-4,-15,3,15,deep);box(1,-15,3,15,deep);
 box(-5,-2,4,2,ink);box(1,-2,5,2,ink);
 box(-5,-27,10,16,jacket);box(-4,-28,8,2,rim);
 box(-6,-25,2,11,ink);box(4,-25,2,11,ink);box(-5,-24,1,7,rim);
 box(-3,-34,6,6,ink);box(-2,-35,4,2,jacket);box(2,-32,1,4,rim);
 if(rand()<.4){box(-4,-25,8,10,deep);box(-3,-24,6,1,rim)}
 else{box(5,-23,3,4,jacket);box(7,-24,2,3,near?edge:blue)}
}
function palm(x,y){
 rect(x-12,y-11,24,11,deep);rect(x-13,y-12,26,2,edge);
 for(let i=0;i<53;i++){let b=x+Math.sin(i/23)*4;rect(b,y-i-12,5,1,i%4?0x3e3253:0x705065)}
 for(let j=0;j<13;j++){
  let a=j*tau/13;
  for(let i=0;i<26;i++){
   let l=x+6+Math.cos(a)*i*1.25,t=y-64+Math.sin(a)*i*.75+i*i*.021;
   rect(l,t,3,Math.max(1,6-i/5),j%2?0x13505c:0x223952);
   dot(l,t,j%2?0x328687:0x497588)
  }
 }
}
function stall(x,y,w,c){
 rect(x,y-67,w,67,ink);rect(x+4,y-53,w-8,43,0x612f43);
 for(let i=6;i<w-9;i+=7)rect(x+i,y-43,4,28,pick([0x412541,0xab5553,0x854044]));
 for(let i=0;i<3;i++){rect(x+7,y-42+9*i,w-14,2,deep)}
 person(x+Math.floor(w*.4),y-6,1);
 rect(x-3,y-17,w+6,17,0x382139);rect(x-4,y-17,w+8,2,c);
 for(let i=6;i<w-10;i+=15){rect(x+i,y-21,8,4,0xba715c);rect(x+i+1,y-22,6,1,gold)}
 rect(x-4,y-67,w+8,11,0x272139);
 for(let i=2;i<w-6;i+=9){rect(x+i,y-65,6,1,c);rect(x+i+2,y-64,1,5,c);rect(x+i+1,y-62,5,1,c)}
 for(let i=0;i<w;i+=10){rect(x+i,y-56,9,10,i%20?0x8e354a:0xc05349);rect(x+i,y-48,9,1,c)}
 for(let i of [9,w-10]){line(x+i,y-49,x+i,y-42,deep);circle(x+i,y-38,5,c);rect(x+i-3,y-39,7,2,0xffd88a)}
}
layer('StreetWall',()=>{
 for(let x=0;x<480;x+=96){
  let y=r(-20,25),coat=pick([0x362b50,0x20243c,0x392340,0x192139]),c=pick([0x288eac,0xe85281,0xcf725d]);
  rect(x,y,95,199-y,coat);rect(x+1,y,8,194-y,deep);rect(x+91,y,3,199-y,edge);
  for(let v=y+9;v<116;v+=28){
   for(let j=0;j<4;j++){
    let a=x+14+j*18;rect(a,v,14,18,ink);rect(a+1,v+2,12,8,pick([0x285174,0x21435e,0x644356,c]));rect(a+6,v,1,17,coat);
    for(let d=0;d<5;d++)rect(a+1,v+2*d,12,1,coat)
   }
   rect(x+11,v+18,75,3,deep);rect(x+11,v+18,75,1,edge)
  }
  rect(x,139,96,60,ink);rect(x+6,145,82,47,0x263953);
  for(let j=0;j<15;j++)rect(x+6,147+j*3,82,1,deep);
  rect(x+1,134,91,5,deep);rect(x+1,135,90,1,c);
  rect(x+76,64,16,63,deep);rect(x+77,65,14,61,c);rect(x+78,66,12,59,ink);
  for(let v=69;v<120;v+=14){rect(x+80,v,8,2,c);rect(x+83,v,2,10,c);rect(x+80,v+5,9,1,c)}
  wire(x,42,96,r(13,36),deep);wire(x,47,96,r(13,34),deep)
 }
 rect(0,198,480,22,deep);rect(0,199,480,2,edge)
});
layer('StreetNear',()=>{
 for(let x of [51,306]){palm(x,211);rect(x+37,73,4,138,ink);rect(x+38,74,1,127,edge);rect(x+11,72,30,4,ink);rect(x+12,76,21,2,blue)}
 stall(159,205,83,rose);rect(0,209,480,5,ink);
 for(let i=0;i<480;i+=60)rect(i,209,40,1,edge)
});
layer('MetroShops',()=>{
 stall(16,190,92,gold);stall(126,190,70,rose);stall(333,190,113,0xe88063);
 rect(213,125,94,65,ink);rect(218,128,84,48,0x224257);
 for(let i=0;i<15;i++)rect(217+i*5,130+i*3,10,2,0x49717e);
 rect(0,190,480,26,slate);rect(0,190,480,2,edge);
 for(let i=0;i<480;i+=48)line(i,192,i-21,216,ink)
});
layer('MetroNear',()=>{
 for(let i of [28,83,97,286,375])person(i,206,1);
 for(let i of [8,244]){
 rect(i,0,18,213,ink);rect(i+2,0,4,210,0x414066);
 for(let j of [16,54,164,203])rect(i-3,j,24,5,slate);
 rect(i+1,88,16,20,0x137c90);rect(i+3,90,12,1,blue);
 rect(i+18,28,78,16,deep);rect(i+21,31,66,2,gold);
 for(let j=22;j<85;j+=8)rect(i+j,36,5,4,edge)
 }
});
layer('TrainRiders',()=>{
 for(let i=0;i<480;i+=17)if(i%240<164)person(i+6,r(205,213),r(1,2));
 for(let x of [18,132,260,404]){rect(x,72,4,143,ink);rect(x+1,72,1,143,0x927277)}
 rect(0,0,480,116,ink);rect(0,116,480,6,0x593652);rect(0,122,480,3,ink);
 for(let i=0;i<480;i+=40){rect(i+4,95,34,11,slate);for(let a=0;a<5;a++)rect(i+6+a*6,96,3,9,ink)}
 for(let i=0;i<480;i+=80){rect(i+10,118,52,2,0xd58468);rect(i+4,123,2,20,edge);rect(i,141,10,3,gold)}
});
layer('PipeBank',()=>{
 for(let y of [16,26,52,164,173,201]){rect(0,y,480,8,ink);rect(0,y,480,2,0x394263);rect(0,y+3,480,2,0x20213d)}
 for(let x=0;x<480;x+=120){rect(x,0,9,216,deep);rect(x,5,2,201,edge);rect(x,97,20,33,ink);rect(x+3,99,13,2,rose);wire(x,12,120,28,ink)}
});
layer('BridgeTruss',()=>{
 rect(0,73,480,8,ink);rect(0,192,480,18,ink);
 for(let x=0;x<480;x+=160){
  for(let i=0;i<9;i++){line(x+i,192,x+80+i,79,ink);line(x+80+i,79,x+160+i,192,ink)}
  rect(x+77,0,9,212,ink);rect(x+77,3,2,186,edge);rect(x+75,70,14,3,rose);
  wire(x+80,10,160,29,deep)
 }
});

for(let region of ['Surface','Underground','Tunnel','Carriage','Bridge']){
 layer(region+'Floor',()=>{
  let station=region==='Underground',track=region==='Tunnel',train=region==='Carriage',roof=region==='Bridge';
  let c=station?0xffbe56:track?0x98646e:roof?0x4fc9cf:train?0xe38564:0x9e629e;
  rect(0,216,480,54,deep);rect(0,216,480,14,roof?0x445470:station?0x58526a:0x302a49);
  for(let i=0;i<480;i+=24){
   line(i,216,i-6,229,ink);rect(i,217,21,1,c);
   if(station){for(let j=0;j<20;j+=4)rect(i+j,220,2,2,c)}
   if(track||station){rect(i,235,8,35,0x443347);rect(i+1,237,2,31,edge)}
   if(roof){rect(i,228,19,40,0x263953);rect(i,232,18,1,edge);rect(i+6,234,3,2,ink)}
   if(train){rect(i,222,21,3,0x76505c);rect(i,240,21,20,0x21203b)}
  }
  rect(0,216,480,1,c);rect(0,229,480,3,ink);
  if(station||track){
   for(let j of [239,259]){rect(0,j,480,7,0x302740);rect(0,j,480,2,0x9285a0);rect(0,j+2,480,1,0x565172)}
   if(track){rect(0,218,480,4,0x64516b);rect(0,218,480,1,0xc98e85)}
  }else for(let i=0;i<480;i+=120){
    rect(i,236,117,6,ink);rect(i+6,237,44,2,c);
    for(let a=0;a<8;a++)rect(i+63+a*5,239,3,13,deep);
    if(roof)rect(i+2,214,3,55,ink)
  }
 });
 layer(region+'Front',()=>{
  if(region==='Carriage'){
   for(let i of [25,47,146,224,247,278,365,442])person(i,287,3,true);
   for(let x of [70,310]){rect(x,0,9,270,ink);rect(x+6,0,1,270,edge)}
  }else if(region==='Surface'){
   for(let x of [14,68,402]){rect(x,223,6,48,deep);rect(x,227,6,3,0x8c4867)}
   wire(14,230,54,19,ink);wire(402,230,92,16,ink);
   for(let i=0;i<70;i++)rect(r(280,345),r(243,269),r(4,21),r(2,7),pick([ink,0x162338,0x243450]))
  }else if(region==='Bridge'){
   rect(0,253,480,6,ink);
   for(let x=0;x<480;x+=160){rect(x,227,7,43,ink);rect(x,227,7,2,rose);line(x,227,x+160,227,ink)}
  }else{
   rect(0,264,480,6,ink);rect(0,265,480,1,edge);
   for(let x of [77,314]){rect(x,237,14,33,deep);rect(x,238,14,2,region==='Tunnel'?rose:gold);wire(x,245,237,26,ink)}
  }
 })
}
layer('MetroGate',()=>{
 for(let x of [170,299]){rect(x,119,10,97,ink);rect(x+2,119,2,97,edge);rect(x+6,128,2,69,blue)}
 rect(159,106,162,20,ink);rect(160,107,160,2,blue);
 rect(178,113,83,2,edge);rect(178,119,66,2,edge);
 for(let j=0;j<3;j++){line(270+j,120,275+j,112,blue);line(275+j,112,281+j,120,blue);line(281+j,120,287+j,112,blue);line(287+j,112,293+j,120,blue)}
});

if(preview){
 const strips={Surface:['StreetWall','StreetNear'],Underground:['MetroShops','MetroNear'],
 Tunnel:['PipeBank'],Carriage:['TrainRiders'],Bridge:['BridgeTruss']};
 const height=5*H+4*6, sheet=new Uint32Array(W*height).fill(ink);
 let row=0;
 for(const [name,layers] of Object.entries(strips)){
  const stack=[name,...layers,name+'Floor',name+'Front'];
  for(let key of stack){
   let data=planes.get(key);
   for(let i=0;i<data.length;i++){
    let c=data[i];if(c===blank)continue;
    if(key===name)c=mix(c,0x0d0a22,Math.min(.84,Math.max(0,Math.floor(i/W)-127)/112*.7));
    let at=row*W+i;
    sheet[at]=key.endsWith('Front')?mix(sheet[at],c,name==='Carriage'?.45:.86):c
   }
  }
  row+=H+6
 }
 png('../../../../../NeoRunner-Regions',true,W,height,sheet)
}
