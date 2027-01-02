"""Requires the installed VS 1.22.8 game, PowerShell 7 and .NET 10."""
import base64
import json
from pathlib import Path
import subprocess
import tempfile
import unittest
import zlib

ROOT = Path(__file__).resolve().parents[1]


class VanillaTests(unittest.TestCase):
    def check_drainage(self, model):
        packed = zlib.decompress(base64.b64decode(model['Biomes']['Packed']))
        self.assertEqual(len(packed), 6000000)
        shelter = packed[1000000:2000000]
        self.assertLess(min(shelter), 100)
        self.assertGreater(max(shelter), 216)
        flow = packed[2000000:]
        steps = (1, 2001, 2000, 1999, -1, -2001, -2000, -1999)
        incoming = bytearray(len(flow))
        for k, value in enumerate(flow):
            if not value:
                continue
            dest = k + steps[value & 7]
            incoming[dest] += 1
            # Encoded area cannot shrink along a tributary before its outlet.
            if flow[dest] and flow[dest] >> 3 < value >> 3:
                self.fail(f'Basin shrinks from {k} to {dest}')
        self.assertGreater(incoming.count(2), 500)
        self.assertGreater(max(flow) >> 3, 25)

    def survey(self, seed, **overrides):
        with tempfile.TemporaryDirectory() as folder:
            dest = Path(folder)
            cfg = json.loads((ROOT / 'Server/Procedural.json').read_text())
            cfg.update(Mode='Vanilla', ContinentCount=25, MinimumContinentGap=0,
                       ContinentCountTolerance=0, Size=1024000, MinimumMeanContinentWidth=0)
            cfg.update(overrides)
            source = dest / 'settings.json'
            source.write_text(json.dumps(cfg))
            subprocess.run(['pwsh', '-NoProfile', '-File', str(ROOT / 'New-Map.ps1'),
                            '-OutputDirectory', folder, '-Seed', str(seed), '-Settings', str(source)],
                           check=True, timeout=120)
            if cfg['Mode'] == 'Continental':
                model = json.loads((dest / 'ModConfig/continental.json').read_text())
                self.assertEqual(model['Grouping'], cfg['Grouping'])
                self.assertEqual(model['Seed'], seed)
                self.assertTrue(model['WarpedMargins'])
                self.assertEqual(model['Terrain'], cfg.get('Terrain'))
                self.assertTrue(list((dest / 'Mods').glob('farseas_*.zip')))
            else:
                self.assertFalse((dest / 'Mods').exists())
            world = json.loads((dest / 'World.json').read_text())
            regional = cfg['Mode'] == 'Continental' and cfg.get('Terrain') is not None
            self.assertEqual(world['MapSizeY'], 512 if regional else 256)
            self.assertEqual(world['WorldConfig']['WorldConfiguration']['worldHeight'], world['MapSizeY'])
            self.assertEqual((dest / 'Terrain.png').exists(), regional)
            biomes = regional and cfg['Terrain'].get('RegionalBiomes', False)
            self.assertEqual((dest / 'Biomes.json').exists(), biomes)
            if biomes:
                self.assertEqual(world['WorldConfig']['WorldConfiguration']['polarEquatorDistance'],
                                 str(cfg['Size']//2))
                info = json.loads((dest / 'Biomes.json').read_text())
                catalog = {b['Code'] for b in info['catalog']}
                self.assertEqual(catalog, {s.split('|')[0] for s in
                    (ROOT / 'tools/biomes/sites.txt').read_text().splitlines()})
                self.assertEqual(len(catalog), 24)
                self.assertGreater(info['leeDesertPercent'], info['otherDesertPercent'])
                self.assertEqual(set(model['Biomes']['Codes']), catalog)
                self.check_drainage(model)
                for body in info['continents']:
                    self.assertEqual(len(set(body['primary'])), 3)
                    self.assertAlmostEqual(sum(body['percent'].values()), 100, delta=.15)
                    self.assertGreaterEqual(sum(25 <= body['percent'].get(t, 0) <= 50
                                                for t in body['primary']), 2)
                self.seen.update(b['Code'] for b in info['catalog'] if b['samples'])
                self.assertEqual((dest / 'Biomes.png').read_bytes(),
                                 (ROOT / f'docs/seeds/{seed}-biomes.png').read_bytes())
            if regional:
                terrain = json.loads((dest / 'Terrain.json').read_text())
                self.assertEqual(terrain['Seed'], seed)
                self.assertGreater(terrain['landSamples'], 0)
                if seed == 715193:
                    self.assertGreater(terrain['peakAboveSea'], 220)
                    self.assertGreater(terrain['openLowlandSamples'], 20000)
                    self.assertGreater(terrain['woodedSamples'], 20000)
                    self.assertGreater(terrain['highReliefSamples'], 3000)
            return (world,
                    json.loads((dest / 'Survey.json').read_text()),
                    (dest / 'Overview.png').read_bytes())

    def test_vanilla_and_reproducibility(self):
        world, survey, map_bytes = self.survey(715191)
        self.assertEqual((world, survey, map_bytes), self.survey(715191))
        self.assertEqual(world['WorldConfig']['Seed'], '715191')
        self.assertEqual(world['MapSizeX'], 1024000)
        config = world['WorldConfig']['WorldConfiguration']
        self.assertEqual((config['landcover'], config['oceanscale']), ('0.28', '54'))
        self.assertEqual((survey['Continents'], survey['Islands']), (25, 60))
        self.assertNotIn('Bodies', json.dumps(world))
        self.assertNotEqual(map_bytes, self.survey(715192)[2])

    def test_greater_crossing_target(self):
        _, survey, _ = self.survey(715191, AverageOceanGap=19000)
        self.assertGreater(survey['meanGap'], 6946)

    def test_continental_without_minimum_gap(self):
        opts = dict(Mode='Continental', Grouping=.95, OceanFraction=.8, Terrain=None)
        world, report, chart = self.survey(715193, **opts)
        self.assertEqual((world, report, chart), self.survey(715193, **opts))
        self.assertEqual(world['WorldConfig']['WorldConfiguration']['oceanscale'], '5')
        self.assertAlmostEqual(report['oceanPercent'], 80, delta=1)
        # The old square falloff put 25.5% of this seed's land in the
        # outer tenth of the map, with long coasts parallel to its edges.
        self.assertLess(report['outerLandPercent'], 10)
        self.assertGreater(report['openSquareBlocks'], 300000)
        self.assertGreater(report['Islands'], 50)
        self.assertGreater(report['centerLandSamples'], 3000)
        self.assertGreater(sum(report['largestAreas'][:4]), 130000)
        self.assertEqual(report['cylinderSpawn'], 'north')
        self.assertNotEqual(chart, self.survey(715191, **opts)[2])

    def test_separated_gallery(self):
        cfg = json.loads((ROOT / 'Server/Procedural.json').read_text())
        gallery = ROOT / 'docs/seeds'
        self.assertEqual(cfg, json.loads((gallery / 'settings.json').read_text()))
        self.seen = set()
        for seed in range(715193, 715199):
            with self.subTest(seed=seed):
                _, report, chart = self.survey(seed, **cfg)
                self.assertTrue(6 <= report['Continents'] <= 10)
                self.assertGreaterEqual(report['minimumContinentGap'], 192000)
                widths = report['continentWidths']
                self.assertEqual(len(widths), report['Continents'])
                self.assertGreaterEqual(sum(widths)/len(widths), 500000)
                self.assertGreater(sum(w >= 500000 for w in widths), len(widths)/2)
                self.assertGreaterEqual(report['centerLandSamples'], 3000)
                self.assertIn(report['cylinderSpawn'], ('north', 'south'))
                self.assertAlmostEqual(report['oceanPercent'], 80, delta=3)
                self.assertEqual(chart, (gallery / f'{seed}.png').read_bytes())
        self.assertEqual(len(self.seen), 24)


if __name__ == '__main__':
    unittest.main()
