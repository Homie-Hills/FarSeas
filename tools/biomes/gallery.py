"""Run with one or more procedural survey directories to build an offline map viewer."""
import json
import sys
from pathlib import Path
from base64 import b64encode

worlds = []
for path in map(Path, sys.argv[1:]):
    data = json.loads((path/'Biomes.json').read_text())
    data.update(json.loads((path/'Survey.json').read_text()))
    for layer in ('Biomes','Overview','Terrain'):
        data[layer] = 'data:image/png;base64,' + b64encode((path/f'{layer}.png').read_bytes()).decode()
    worlds.append(data)
if not worlds:
    sys.exit('Pass the directories containing Biomes.json as arguments.')
html = """<!doctype html><html lang="en"><meta charset="utf-8">
<meta name="viewport" content="width=device-width, initial-scale=1">
<title>Far Seas · Mainland survey</title>
<style>
body{background:#0a1d2a;color:#ecede6;max-width:1480px;padding:2vw;margin:auto;font:16px/1.45 system-ui}
h1{font:normal 40px Georgia;margin:5px 0 16px}header,nav,section{display:flex;align-items:center;gap:9px;flex-wrap:wrap}
header{justify-content:space-between}button,select{background:#183746;color:#ecede6;border:1px solid #466376;
font:inherit;border-radius:5px;padding:8px 13px;cursor:pointer}button.on{color:#102833;background:#99ddc6}
article{display:grid;grid-template-columns:minmax(0,1fr) minmax(330px,32%);gap:2vw}
canvas{width:100%;display:block;cursor:crosshair;background:#123b55}aside{min-width:0}
label,small{color:#95d5c0;letter-spacing:.1em;font-size:13px}strong{font-weight:500;font-size:24px}
section{margin:10px 0 22px;justify-content:space-between}p{color:#abc0c9;font-size:15px}
#legend{display:grid;grid-template-columns:auto auto;gap:4px;font-size:13px}
i{display:inline-block;width:14px;height:14px;border:1px solid #edf8fa42;margin-right:6px;vertical-align:middle}
#reading{display:block;min-height:3em;padding-top:8px;color:#95d5c0}
table{width:100%;font-size:14px;text-align:left;border-collapse:collapse}td,th{padding:7px 4px;border-bottom:1px solid #29404c}
@media(max-width:930px){article{grid-template-columns:1fr}nav{margin-bottom:12px}}
</style>
<header><div><small>FAR SEAS &nbsp; / &nbsp; WORLD GENERATION</small><h1>Mainland survey</h1></div>
<nav><label for="seed">SEED</label><select id="seed"></select><button>Biomes</button><button>Overview</button><button>Terrain</button></nav></header>
<article><div><canvas width="1000" height="1000"></canvas><output id="reading"></output></div>
<aside><section id="stats"></section><div id="legend"></div>
<p id="note"></p><table><thead><tr><th>Rank</th><th>Width</th><th>Largest biome</th><th>Share</th></tr></thead><tbody></tbody></table>
<p>Ranked by land area. Width spans the westernmost to easternmost sampled land. The three largest regions on a continent can include smaller patches of other biomes.</p></aside></article>
<script>
const worlds = WORLDS;
const el = q=>document.querySelector(q), sel=el('select'), canvas=el('canvas'), ctx=canvas.getContext('2d',{willReadFrequently:true});
const fmt=n=>Math.round(n).toLocaleString('en-US');
let mode='Biomes', version=0, world, colors, ready=false;
for(const w of worlds)sel.add(new Option(w.seed,sel.length));
function draw(){
 const v=++version;ready=false;world=worlds[+sel.value];
 const w=world, c=w.catalog.filter(b=>b.samples).sort((a,b)=>b.samples-a.samples);
 colors=new Map(c.map(b=>[parseInt(b.color.slice(1),16),b.Name]));
 const name=code=>c.find(b=>b.Code===code).Name;
 const img=new Image();img.onload=()=>{if(v===version){ctx.drawImage(img,0,0);ready=true}};img.src=w[mode];
 for(const b of document.querySelectorAll('button'))b.classList.toggle('on',b.innerText===mode);
 el('#stats').innerHTML=[['CONTINENTS',w.Continents],['MEAN WIDTH',fmt(w.meanContinentWidth)],['WATER',w.oceanPercent.toFixed(1)+'%']].map(([t,n])=>'<div><small>'+t+'</small><br><strong>'+n+'</strong></div>').join('');
 el('#legend').innerHTML=mode==='Biomes'?c.map(b=>'<div><i style="background:'+b.color+'"></i>'+b.Name+'</div>').join(''):'';
 el('#reading').innerText=mode==='Biomes'?'Point at the map to identify a biome.':mode==='Terrain'?'128,000 blocks around estimated Cylinder World spawn. Green indicates woodland potential and white marks peaks.':'Lighter shades trace the coasts. The map covers '+fmt(w.Size)+' blocks per side.';
 el('#note').innerText=fmt(w.Size)+' blocks across · '+w.Islands+' islands · '+fmt(w.minimumContinentGap)+' blocks between the nearest mainlands. Desert cover in strong rain shadows is '+w.leeDesertPercent+'% versus '+w.otherDesertPercent+'% in other lowlands outside the polar regions.';
 el('tbody').innerHTML=w.continents.map((b,i)=>{const [key,p]=Object.entries(b.percent).sort((a,b)=>b[1]-a[1])[0];return '<tr><td>'+b.rank+'</td><td>'+fmt(w.continentWidths[i])+'</td><td>'+name(key)+'</td><td>'+p.toFixed(1)+'%</td></tr>'}).join('');
}
canvas.onpointermove=canvas.onclick=e=>{
 if(!ready||mode!=='Biomes')return;
 const rect=canvas.getBoundingClientRect(),x=Math.floor((e.clientX-rect.left)*1000/rect.width),z=Math.floor((e.clientY-rect.top)*1000/rect.height);
 const [r,g,b]=ctx.getImageData(x,z,1,1).data;
 el('#reading').innerText=(colors.get(r*65536+g*256+b)||'Ocean')+'   ·   X '+fmt((x+.5)*world.step)+'   Z '+fmt((z+.5)*world.step)+'   ·   Survey resolution '+fmt(world.step)+' blocks';
};
sel.onchange=draw;
for(const b of document.querySelectorAll('button'))b.onclick=()=>{mode=b.innerText;draw()};
draw();
</script></html>"""
out = Path(__file__).resolve().parents[2]/'.work'
out.mkdir(exist_ok=True)
(out/'Far-Seas.html').write_text(html.replace('WORLDS',json.dumps(worlds)),encoding='utf-8')
