"""Collect unmodified NASA WMS map exports and sample public Terrain Tiles.
Run with Python, requests, Pillow and numpy. The download cache stays local."""
import csv
import json
import math
import time
from concurrent.futures import ThreadPoolExecutor
from io import BytesIO
from pathlib import Path

import numpy as np
import requests
from PIL import Image

HERE = Path(__file__).resolve().parent
ROOT = HERE.parents[1]
OUT = ROOT / '.work' / 'atlas'
WMS = 'https://gibs.earthdata.nasa.gov/wms/epsg4326/best/wms.cgi'
TILES = 'https://s3.amazonaws.com/elevation-tiles-prod/terrarium'


def fetch(name, url):
    dest = OUT / name
    for attempt in range(4):
        try:
            if not dest.exists():
                res = requests.get(url, timeout=40)
                res.raise_for_status()
                Image.open(BytesIO(res.content)).verify()
                dest.write_bytes(res.content)
            with Image.open(dest) as im:
                return np.array(im.convert('RGB'), dtype=float)
        except (OSError, requests.RequestException):
            if attempt == 3:
                raise
            time.sleep(2**attempt)


def map_site(args):
    code, label, num, site = args
    title, lat, lon, span = site.split(',')
    lat, lon, span = map(float, (lat, lon, span))
    prefix = f'{code}-{num}'
    width = span / math.cos(math.radians(lat))
    box = [lon-width/2, lat-span/2, lon+width/2, lat+span/2]
    urls = []
    for layer, suffix in [('BlueMarble_NextGeneration', 'color'),
                          ('BlueMarble_ShadedRelief_Bathymetry', 'relief')]:
        url = (WMS + '?SERVICE=WMS&request=GetMap&version=1.1.1&layers=' + layer +
               '&styles=&srs=EPSG:4326&bbox=' + ','.join(f'{v:.6f}' for v in box) +
               '&width=640&height=640&format=image/jpeg')
        urls.append(url)
        view = fetch(f'{prefix}-{suffix}.jpg', url)
        if suffix == 'color':
            # Exclude obviously marine pixels, then measure the center quarter.
            sample = view[160:480,160:480]
            land = sample[sample[:,:,2] < sample[:,:,0]*1.25 + 15]
            if len(land) < 200:
                land = sample.reshape(-1,3)
            rgb = np.median(land, axis=0).round().astype(int).tolist()
    zoom = max(3, round(math.log2(360/width)))
    x = (lon+180)/360 * 2**zoom
    y = (1-math.asinh(math.tan(math.radians(lat)))/math.pi)/2 * 2**zoom
    url = f'{TILES}/{zoom}/{int(x)}/{int(y)}.png'
    tile = fetch(f'{prefix}-dem.png', url)
    height = tile[:,:,0]*256+tile[:,:,1]+tile[:,:,2]/256-32768
    # Only use the part of the centered sample box available in this tile.
    i,j = int(256*(x%1)),int(256*(y%1))
    r = round(64*width*2**zoom/360)
    inset = height[max(0,j-r):j+r,max(0,i-r):i+r]
    a,b,c = np.percentile(inset,[5,50,95]).round().astype(int).tolist()
    return dict(code=code, biome=label, name=title, prefix=prefix, lat=lat, lon=lon,
                width_km=round(111.2*span), rgb=rgb, low_m=a, median_m=b, high_m=c,
                color=urls[0], relief=urls[1], dem=url)


def main():
    OUT.mkdir(parents=True, exist_ok=True)
    jobs = []
    for line in (HERE/'sites.txt').read_text().splitlines():
        code, label, *sites = line.split('|')
        jobs.extend((code,label,num,site) for num,site in enumerate(sites,1))
    with ThreadPoolExecutor(4) as workers:
        records = list(workers.map(map_site, jobs))
    (OUT/'sites.json').write_text(json.dumps(records, indent=2))
    with (OUT/'sites.csv').open('w',newline='') as f:
        w = csv.DictWriter(f,fieldnames=records[0].keys())
        w.writeheader()
        w.writerows(records)
    for code in dict.fromkeys(s['code'] for s in records):
        sites = [s for s in records if s['code']==code]
        rgb = np.median([s['rgb'] for s in sites],axis=0).astype(int)
        rel = np.median([s['high_m']-s['low_m'] for s in sites])
        print(code,'#%02x%02x%02x'%tuple(rgb),int(rel))

if __name__ == '__main__':
    main()
