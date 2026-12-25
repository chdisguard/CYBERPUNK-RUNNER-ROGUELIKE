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

function png(name,alpha=false,width=W,height=H,source=pixels){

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

// Native scale scenery. Local coordinates in a small tile, y increases down.
const air=0xff000000, K=0x100c23,D=0x241839,V=0x483057,F=0x735074,
 ice=0x56cfdb, coral=0xea416e, amber=0xffab57, violet=0x945ac9;
function save(name,w,h,paint){
 pixels.fill(air);paint();
 let data=new Uint32Array(w*h);
 for(let y=0;y<h;y++)data.set(pixels.subarray(y*W,y*W+w),y*w);
 png(name,true,w,h,data)
}
const R=rect,L=line;
function human(x,y,i){
 let a=[ice,coral,amber,violet,0x68b397,0xe68793,0x769feb][i%7],b=mix(a,K,.54),s=i%3?0xd28272:0x9c5e65;
 function B(u,v,w,h,c){R(x+u,y-v-h,w,h,c)}
 for(let j=0;j<2;j++){
  let dx=j?1:-4;
  B(dx,1,3,14,K);B(dx,0,5,2,K);B(dx,0,4,1,b);B(dx,7,2,6,V);
  if(j)B(dx+2,4,1,5,b)
 }
 B(-5,12,10,12,K);B(-4,14,8,10,b);B(-2,14,4,9,D);
 B(-4,22,8,2,a);B(-3,24,6,6,K);B(0,24,3,4,s);B(2,26,2,1,a);
 B(-3,28,7,2,b);B(-2,30,4,1,a);
 B(-6,15,3,7,K);B(-5,17,2,4,b);B(4,16,2,6,K);
 if(i%2){B(-7,13,4,7,D);B(-7,19,3,1,a);B(5,18,3,2,s);B(7,19,1,4,ice)}
 if(i%4===0){B(-5,27,10,2,a);B(-4,23,3,6,b);B(-3,26,7,1,K)}
 if(i%4===1){B(-5,25,2,5,a);B(-4,30,3,2,b);B(-6,22,2,4,b)}
 if(i%4===2){B(-2,29,2,3,a);B(0,30,2,2,a);B(-4,26,2,2,ice)}
 if(i%4===3){B(-4,29,8,2,K);B(-1,28,6,1,a);B(-4,24,2,4,V)}
 if(i>6){B(-5,8,4,8,b);B(2,9,3,7,b);B(-5,9,1,8,a)}
 if(i%3==0){B(-3,21,8,2,coral);B(-6,20,3,2,coral)}
}
for(let i=0;i<14;i++)save('Commuter'+i,16,32,()=>human(8,32,i));
const signs=['RAMEN','MOD','RX','CHIP','BUN','TEA','CELL','INK','TAPE','PARTS'];
const glyph={A:'25755',B:'65656',C:'34443',D:'65556',E:'74647',F:'74644',H:'55755',I:'72227',K:'55655',L:'44447',M:'57755',N:'57775',O:'25552',P:'65644',R:'65655',S:'34216',T:'72222',U:'55557',X:'55255'};
function text5(x,y,str,c){
 for(let l of str){let a=glyph[l];for(let j=0;j<5;j++)for(let k=0;k<3;k++)if(+a[j]&(4>>k))dot(x+k,y+j,c);x+=4}
}
for(let i=0;i<10;i++)save('Shop'+i,80,68,()=>{
 let a=[coral,ice,0x53dfaa,violet,amber,0xf57599,0x589afe,coral,0xbe6fe7,amber][i],b=mix(a,K,.63);
 let y=[18,11,15,20,25,17,9,19,13,21][i],p=i%2?7:4;
 R(p,y,76-p,68-y,K);R(p+2,y+2,72-p,63-y,V);
 R(11,y+10,58,43-y,D);R(12,y+11,56,40-y,b);
 for(let j=0;j<38;j++)R(r(13,64),r(y+11,49),r(1,3),2,pick([K,D,V,b]));
 for(let j=0;j<3;j++){R(12,y+11+j*7,56,1,K)}
 R(8,y-5,19,6,K);R(9,y-4,17,4,V);for(let j=10;j<24;j+=3)R(j,y-3,1,3,D);
 R(60,y-8,3,9,K);R(64,y-6,5,9,D);wire(25,y-3,37,5,K);
 R(3,y,74,10,K);R(4,y+1,72,1,F);R(6,y+9,68,1,a);
 text5(i%2?14:38,y+3,signs[i],a);
 for(let j=0;j<3;j++)R(71-j*3,y+3,1,4,j==1?V:b);
 R(8,53,64,15,K);R(10,55,60,10,b);R(10,55,60,1,F);
 for(let j=0;j<7;j++)R(12+j*8,57,6,7,D);
 R(5,50,69,4,K);R(6,50,67,1,a);
 if([0,4,5].includes(i)){
  for(let j=5;j<72;j+=9){R(j,y+10,8,6,b);R(j,y+10,8,2,a);R(j+2,y+13,3,2,F)}
  for(let j of [9,68]){R(j,y+13,1,6,K);R(j-2,y+18,5,7,a);R(j-1,y+19,3,5,amber)}
  for(let j of [18,43]){R(j,56,2,12,K);R(j-4,55,10,3,K);R(j-3,55,8,1,a);R(j-2,66,6,2,K)}
  R(27,41,9,9,D);R(29,36,6,6,K);R(30,38,5,3,0xcf8265);R(28,36,8,2,amber);
  for(let j=41;j<64;j+=8){R(j,47,5,3,F);R(j-1,46,7,1,amber);if(i==5)R(j+1,43,2,4,ice)}
  if(i==0){R(13,y-4,13,4,coral);R(15,y,9,2,coral);R(11,y-5,17,1,amber);L(18,y-5,23,y-13,amber);L(21,y-5,27,y-13,amber)}
  if(i==4)for(let j=18;j<60;j+=9)circle(j,44,3,amber)
  if(i==5){R(50,5,10,10,a);R(55,1,2,6,ice);R(49,4,12,2,K)}
 }else if(i==2){
  R(15,27,19,22,K);R(22,29,5,16,a);R(17,34,15,5,a);
  for(let j=40;j<65;j+=6)for(let t of [32,40,47])R(j,t-3,4,5,pick([a,F,ice]))
 }else if(i==3||i==8||i==6){
  for(let j=13;j<64;j+=14)for(let t=30;t<=42;t+=11){
   R(j,t,13,10,K);R(j+2,t+1,9,6,pick([b,V,a]));
   if(i==8){R(j+3,t+3,7,2,K);R(j+4,t+6,5,1,amber)}
   else {R(j+3,t+3,5,1,ice);R(j+9,t+8,2,1,a)}
  }
  if(i==6)for(let j=14;j<65;j+=13){R(j,56,10,9,K);R(j+2,57,6,6,ice)}
 }else{
  for(let j=14;j<68;j+=13){R(j,y+10,1,13,K);circle(j,39,5,K);circle(j,39,3,i==7?b:F);circle(j,39,1,a)}
  if(i==1){R(44,23,5,14,ice);R(41,32,11,9,ice);R(43,39,7,4,K)}
  if(i==7){L(19,22,31,43,a);L(31,22,19,43,a)}
  if(i==9)for(let j=3;j<24;j+=9){circle(j+5,61,6,K);circle(j+5,61,3,V)}
 }
 R(71,43,7,16,K);R(72,44,5,8,b);R(73,45,3,1,a);R(72,54,4,2,F);
 for(let j=0;j<4;j++)R(r(36,68),r(56,63),2,2,pick([b,F,K]))
});

for(let id of ['Surface','Underground','Tunnel','Carriage','Bridge'])save(id+'Deck',480,54,()=>{
 R(0,0,480,54,K);
 let rail=id=='Tunnel'||id=='Underground',c=id=='Underground'?amber:id=='Surface'?0x955279:0x567398;
 for(let x=0;x<480;x+=48){
  R(x,0,47,10,V);R(x,0,47,1,F);R(x,8,47,2,D);
  R(x,3,47,2,c);R(x,11,45,7,D);R(x,12,16,1,F);
  for(let j=0;j<6;j++)R(x+3+j*7,4,2,1,K);
  if(rail){
   R(x+7,22,10,32,0x443044);R(x+8,22,1,32,F);
   R(x+32,22,10,32,0x443044);
  }else{
   R(x,20,46,22,D);R(x+3,23,39,14,K);R(x+3,24,39,1,c);
   for(let j=0;j<8;j++)R(x+4+j*5,28,2,8,V);
   R(x,46,48,3,V)
  }
 }
 if(rail)for(let y of [24,43]){
  R(0,y,480,6,D);R(0,y,480,1,0x8c7093);R(0,y+1,480,1,F);
  for(let x=4;x<480;x+=24)R(x,y+3,7,2,K)
 }
});
save('Pavement',320,32,()=>{
 R(0,0,320,32,0x211933);
 for(let j=0;j<3;j++)for(let x=0;x<320;x+=40){
  let a=x+j*13;R(a,j*11,39,10,pick([0x36253f,0x302440,0x38283f]));
  R(a,j*11,37,1,0x49314e);
  for(let k=0;k<6;k++)R(a+r(2,29),j*11+r(1,8),r(1,7),1,pick([0x282039,0x402c4b]))
 }
 R(0,0,320,2,F);R(0,2,320,1,K);R(0,30,320,2,D)
});
save('Overhead',320,40,()=>{
 R(0,0,320,40,K);
 for(let x=0;x<320;x+=64){
 R(x,7,62,18,D);R(x,10,61,1,V);R(x+3,14,30,9,K);
 for(let j=0;j<7;j++)R(x+5+j*4,15,2,6,V);
 R(x+40,13,16,3,F);R(x+45,18,8,2,0xb36a59);
 R(x,29,63,5,V);R(x,33,63,1,F)
 }
 R(0,38,320,1,0x73506a)
});

const iron=0x32304e,rust=0x754251,dusk=0x19162d,trim=0x595171;
save('Bore',480,270,()=>{
 grad(0,270,K,0x25203b);
 for(let x=0;x<480;x+=60){
  R(x,27,59,157,dusk);
  for(let y=28;y<182;y+=26){
   R(x+1,y,57,24,pick([0x29233e,0x302440,0x232039]));
   R(x+1,y,56,1,iron);R(x+2,y+2,2,2,K);R(x+54,y+2,2,2,K);
   for(let j=0;j<16;j++)R(x+r(3,49),y+r(3,18),r(1,5),r(1,4),pick([dusk,iron]))
  }
 }
 for(let y of [5,17,40,49,61,163,180,192]){
  R(0,y,480,9,K);R(0,y+1,480,5,iron);R(0,y+2,480,1,y==49?rust:trim);
  for(let x=9;x<480;x+=80){R(x,y,5,8,K);R(x+1,y,2,7,V)}
 }
 for(let x of [30,259]){
  R(x,85,81,75,K);R(x+3,88,75,71,iron);
  for(let y=92;y<152;y+=5){R(x+6,y,69,4,K);R(x+7,y,68,1,F)}
  for(let i=0;i<8;i++)R(x+6+i*9,155,4,3,rust)
 }
 for(let x of [163,385]){
  R(x,75,46,87,K);R(x+3,78,40,83,V);R(x+5,79,36,81,dusk);R(x+6,81,34,10,iron);
  R(x+6,84,31,2,0x297589);R(x+10,118,6,2,F);R(x+19,99,9,13,0x985e3f);
  for(let j=0;j<4;j++)L(x+7+j*8,150,x+10+j*8,143,rust)
 }
 for(let x=0;x<480;x+=120){
  wire(x,18,120,31,K);wire(x,21,120,36,K);
  R(x+34,60,44,8,K);R(x+36,63,40,3,ice);glow(x+55,65,58,66,0x20b2de,.32);
  R(x,187,120,29,K);R(x,191,119,4,iron);
  for(let j=0;j<6;j++){R(x+j*20,201,17,3,V);R(x+j*20,202,9,1,trim)}
 }
 for(let x=0;x<480;x+=12){R(x,217,9,53,D);R(x,219,2,47,V)}
});
save('TunnelRib',48,216,()=>{
 for(let y=0;y<216;y++){
  let x=4+Math.floor(23*Math.pow(Math.max(0,1-y/76),2));
  R(x,y,16,1,K);R(x+2,y,12,1,iron);R(x+3,y,2,1,trim);R(x+9,y,4,1,dusk);
  if(y%22<3)R(x,y,16,2,V)
 }
 R(1,184,23,32,K);R(4,187,17,27,iron);R(1,206,23,3,rust);
 R(2,89,20,34,K);R(4,91,16,30,V);R(6,93,12,26,K);
 for(let y of [100,112])circle(12,y,4,y==100?coral:iron)
});
save('TrackBed',480,54,()=>{
 R(0,0,480,54,K);
 for(let x=0;x<480;x+=24){
  R(x,0,12,54,iron);R(x+1,0,3,54,V);
  for(let j=0;j<15;j++)R(x+r(13,22),r(1,51),2,2,pick([iron,D,V]))
 }
 for(let y of [0,32]){R(0,y,480,10,dusk);R(0,y,480,3,trim);R(0,y,480,1,0xb38ab1);
 for(let x=2;x<480;x+=24){R(x,y+5,9,4,K);R(x+1,y+5,6,1,rust)}}
});
function coach(nose){
 R(0,0,nose?144:192,92,K);R(0,2,nose?144:192,78,iron);
 for(let x=0;x<(nose?144:192);x+=48){
  R(x,3,47,5,trim);R(x,6,46,2,V);R(x,10,48,1,coral);
  R(x+1,13,46,57,V);R(x+2,14,44,3,F);R(x+3,18,42,30,K);
  for(let j=0;j<2;j++){
   let a=x+5+j*20;R(a,20,18,24,0x164460);R(a,21,18,3,0x358996);R(a,20,18,1,ice);
   for(let k=0;k<4;k++)L(a+2+k,36,a+10+k,25,0x285979);
   R(a,39,18,5,0x1e2846)
  }
  R(x,51,48,3,rust);R(x,54,48,1,coral);R(x+4,62,18,3,iron);R(x+24,62,10,3,trim);
  R(x,71,48,4,D);R(x+6,77,32,5,iron);circle(x+24,84,7,dusk);circle(x+24,84,3,trim)
 }
 if(nose){
  for(let y=0;y<83;y++){
   let w=Math.min(48,Math.floor(y*.94)+2);
   R(143,y,w,1,K);R(143,y,w-3,1,y<14?trim:y<43?0x13516c:y<55?V:iron)
  }
  R(157,50,27,6,amber);R(158,51,26,2,0xfff2ae);R(168,63,18,5,K)
 }
}
save('Coach',192,92,()=>coach(false));
save('Cab',192,92,()=>coach(true));
save('OpenDoor',56,78,()=>{
 R(0,0,56,78,K);R(2,3,52,73,trim);R(5,6,46,69,0x15233f);R(8,8,40,5,ice);
 R(9,14,38,52,0x27405f);R(10,16,36,27,0x237685);R(12,18,31,2,ice);
 R(10,49,36,10,V);R(10,49,36,2,coral);
 for(let x of [6,47])R(x,9,2,62,amber);
 R(3,72,50,4,amber);for(let x=4;x<50;x+=7)L(x,75,x+3,72,K)
});
save('Hatch',46,104,()=>{
 R(0,0,46,8,K);R(1,1,43,3,amber);
 for(let x of [7,35]){R(x,3,4,101,K);R(x,4,2,100,F)}
 for(let y=9;y<104;y+=9){R(8,y,30,4,K);R(9,y,29,2,trim);R(11,y,24,1,ice)}
});

for(let i=0;i<4;i++)save('Climb'+i,32,32,()=>{
 const pink=0xf31c62,blue=0x34efff,purple=0x461596;
 for(let side of [-1,1]){
  let arm=5+side*[4,1,-4,-1][i],knee=23-side*[3,0,-3,0][i],foot=Math.min(31,knee+6);
  for(let n=0;n<3;n++){
   L(15+n,18,15+n+side*5,knee,purple);
   L(15+n+side*5,knee,15+n+side*4,foot,K);
   L(15+n+side*3,11,15+n+side*6,arm+2,n==2?blue:purple)
  }
  R(14+side*4,foot,5,1,blue);R(14+side*6,arm,4,3,0xffcf89)
 }
 R(12,9,9,10,K);R(12,10,2,7,blue);R(18,10,3,6,purple);R(12,17,9,2,pink);
 R(13,4,8,6,K);R(14,3,7,4,pink);R(19,6,3,2,blue);
 for(let j=0;j<3;j++)L(14,4+j,3+i,5+j+i%2,pink);
 L(7,22,22,9,K);L(8,22,22,10,0x7142b7);R(19,11,4,2,amber)
});
