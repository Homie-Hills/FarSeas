"""Bundle the original NASA maps as an offline browsing atlas after collect.py."""
from base64 import b64encode
from html import escape
import json
from pathlib import Path

root = Path(__file__).resolve().parents[2] / '.work'
data = root / 'atlas'
records = json.loads((data/'sites.json').read_text())
codes = list(dict.fromkeys(r['code'] for r in records))
page = ['''<!doctype html><html lang="en"><meta charset="utf-8">
<meta name="viewport" content="width=device-width, initial-scale=1">
<title>Far Seas · Earth atlas</title>
<style>
body{margin:auto;max-width:1420px;background:#101c21;color:#e7f0e7;padding:3vw;font:16px/1.5 system-ui}
h1,h2{font:normal clamp(28px,4vw,62px) Georgia;margin:12px 0}
h2{font-size:32px;margin-top:44px} p{max-width:84ch;color:#b6cccf}
nav{position:sticky;top:0;z-index:2;background:#101c21;padding:14px 0;border-bottom:1px solid #385153}
select,button{margin:4px 10px 4px 0;padding:10px;border:1px solid #698581;color:#e7f0e7;background:#162e32;font:inherit;border-radius:6px;cursor:pointer}
section{display:grid;grid-template-columns:repeat(3,1fr);gap:2vw}figure{margin:0}
img{width:100%;display:block;cursor:zoom-in}figcaption{padding:13px 0;font-size:14px;color:#bdd3cf}
strong{display:block;color:#fff;font-size:18px}small,a{color:#91d9cc}small{letter-spacing:2px}
i{display:inline-block;height:15px;width:24px;vertical-align:middle;border:1px solid #a1b8b6}
.relief,.shade .color{display:none}.shade .relief{display:block}
h2{scroll-margin-top:95px}dialog{max-width:92vw;padding:0;border:0;background:none}dialog img{max-height:89vh;width:auto;max-width:94vw;cursor:zoom-out}
dialog::backdrop{background:#081319ea}@media(max-width:760px){section{grid-template-columns:1fr}h2{scroll-margin-top:160px}}
</style>
<small>FAR SEAS &nbsp; / &nbsp; GEOGRAPHY REFERENCES</small>
<h1>Earth from above</h1>
<p>72 landscapes · 24 terrestrial profiles · 144 map views. Switch between natural color and shaded relief, then select an image to enlarge it.</p>
<p>Maps from <a href="https://nasa-gibs.github.io/gibs-api-docs/access-basics/">NASA GIBS</a>, Blue Marble Next Generation and shaded relief with bathymetry. Each swatch estimates the center color. Elevations from <a href="https://registry.opendata.aws/terrain-tiles/">Mapzen Terrain Tiles</a> show the median and 5th–95th percentile of a central sample clipped to one tile. A view may include several habitats and water.</p>
<nav><select aria-label="Jump to biome" onchange="location.hash=this.value">''']
for code in codes:
    name = next(r['biome'] for r in records if r['code']==code)
    page.append(f'<option value="{code}">{escape(name)}</option>')
page.append('''</select><button onclick="document.body.classList.remove('shade')">Natural color</button><button onclick="document.body.classList.add('shade')">Shaded relief</button></nav>
<dialog onclick="this.close()"><img alt="Enlarged map"></dialog>''')
for i,code in enumerate(codes,1):
    group = [r for r in records if r['code']==code]
    page.append(f'<h2 id="{code}">{i:02} &nbsp; {escape(group[0]["biome"])}</h2><section>')
    for s in group:
        name = escape(s['name'])
        rgb = '#%02x%02x%02x'%tuple(s['rgb'])
        page.append('<figure>')
        for mode in ['color','relief']:
            src = b64encode((data/f'{s["prefix"]}-{mode}.jpg').read_bytes()).decode()
            page.append(f'<img loading="lazy" class="{mode}" alt="{name} {mode}" src="data:image/jpeg;base64,{src}">')
        page.append(f'''<figcaption><strong>{name}</strong>{s['lat']}°, {s['lon']}° · ~{s['width_km']} km across<br>
        <i style="background:{rgb}"></i> {rgb} &nbsp; · &nbsp; {s['median_m']:,} m ({s['low_m']:,} to {s['high_m']:,} m)
        </figcaption></figure>''')
    page.append('</section>')
page.append('''<script>
const zoom=document.querySelector('dialog');
document.querySelectorAll('figure img').forEach(img=>img.onclick=()=>{
 zoom.firstChild.src=img.src;zoom.firstChild.alt=img.alt;zoom.showModal()
})
</script></html>''')
(root/'Biome-atlas.html').write_text('\n'.join(page),encoding='utf-8')
