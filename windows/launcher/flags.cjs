const fs=require('fs'),path=require('path'),{spawnSync}=require('child_process');
const dir='UserGuard VPN/data/flutter_assets/packages/dash_flags/assets/svgs/flags/countries';
const root=fs.mkdtempSync(path.resolve('build/flags-'));
const urls={};
for(const name of fs.readdirSync(dir)){
 const m=/^country_(?:c_)?([a-z]{2})\.svg$/.exec(name);
 if(m)urls[m[1]]='data:image/svg+xml;base64,'+fs.readFileSync(path.join(dir,name)).toString('base64');
}
const file=path.join(root,'atlas.html');
fs.writeFileSync(file,`<body><canvas width="1872" height="1352"></canvas><script>
const ctx=document.querySelector('canvas').getContext('2d');
for(const [key,url] of Object.entries(${JSON.stringify(urls)})){
 let img=new Image();
 img.onload=()=>ctx.drawImage(img,(key.charCodeAt(0)-97)*72,(key.charCodeAt(1)-97)*52,72,52);
 img.src=url;
}
window.onload=()=>document.body.textContent=ctx.canvas.toDataURL();
</script></body>`);
const p=spawnSync(process.env['ProgramFiles(x86)']+'/Microsoft/Edge/Application/msedge.exe',['--headless=new','--disable-gpu','--no-first-run','--disable-background-networking','--user-data-dir='+path.join(root,'edge'),'--dump-dom',require('url').pathToFileURL(file).href],{encoding:'utf8',maxBuffer:8e6,windowsHide:true,timeout:25000});
const match=p.stdout?.match(/<body>data:image\/png;base64,([^<]+)/);
if(!match)throw Error(p.stderr.slice(-300));
fs.writeFileSync('windows/launcher/Flags.png',Buffer.from(match[1],'base64'));
console.log(Object.keys(urls).length,match[1].length);
