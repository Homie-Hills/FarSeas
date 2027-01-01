"""Requires the installed VS 1.22.8 game, PowerShell 7 and .NET 10."""
import json
from pathlib import Path
import subprocess
import tempfile
import unittest

ROOT = Path(__file__).resolve().parents[1]


class VanillaTests(unittest.TestCase):
    def survey(self, seed, **overrides):
        with tempfile.TemporaryDirectory() as folder:
            dest = Path(folder)
            cfg = json.loads((ROOT / 'Server/Procedural.json').read_text())
            cfg['Mode'] = 'Vanilla'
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
                self.assertTrue(list((dest / 'Mods').glob('farseas_*.zip')))
            else:
                self.assertFalse((dest / 'Mods').exists())
            return (json.loads((dest / 'World.json').read_text()),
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

    def test_continental(self):
        opts = dict(Mode='Continental', Grouping=.95, OceanFraction=.8)
        world, report, chart = self.survey(715193, **opts)
        self.assertEqual((world, report, chart), self.survey(715193, **opts))
        self.assertEqual(world['WorldConfig']['WorldConfiguration']['oceanscale'], '5')
        self.assertAlmostEqual(report['oceanPercent'], 80, delta=1)
        self.assertGreater(report['openSquareBlocks'], 300000)
        self.assertGreater(report['Islands'], 50)
        self.assertGreater(report['centerLandSamples'], 3000)
        self.assertGreater(sum(report['largestAreas'][:4]), 130000)
        self.assertEqual(report['cylinderSpawn'], 'north')
        self.assertNotEqual(chart, self.survey(715191, **opts)[2])


if __name__ == '__main__':
    unittest.main()
