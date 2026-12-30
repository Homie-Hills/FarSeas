"""Run after Source/Build.ps1. All survey output goes to a temporary kit."""
import json
from pathlib import Path
import shutil
import subprocess
import tempfile
import unittest


ROOT = Path(__file__).resolve().parents[1]


class LayoutTests(unittest.TestCase):
    def setUp(self):
        tmp = tempfile.TemporaryDirectory()
        self.addCleanup(tmp.cleanup)
        self.base = Path(tmp.name)
        self.config = self.base / "Server/ModConfig/farseas.json"
        self.config.parent.mkdir(parents=True)
        (self.base / "Preview").mkdir()
        for name in ("Server/World.json", "Preview/Survey.dll", "Preview/Survey.runtimeconfig.json"):
            shutil.copy2(ROOT / name, self.base / name)
        self.preset = json.loads((ROOT / "Server/ModConfig/farseas.json").read_bytes())

    def survey(self, c, i, gap, error=None):
        settings = self.preset.copy()
        for key, value in zip(("ContinentCount", "IslandCount", "AverageOceanGap"), (c, i, gap)):
            if value is None:
                settings.pop(key)
            else:
                settings[key] = value
        self.config.write_text(json.dumps(settings), encoding="utf-8")
        run = subprocess.run(["dotnet", str(self.base / "Preview/Survey.dll")],
                             capture_output=True, text=True, timeout=90)
        if error:
            self.assertNotEqual(run.returncode, 0)
            self.assertIn(error, run.stderr)
            return
        self.assertEqual(run.returncode, 0, run.stderr)
        return json.loads((self.base / "Preview/Survey.json").read_bytes())

    def test_legacy_layout(self):
        old = self.survey(None, None, None)
        self.assertEqual(old, self.survey(7, 9, 0))
        self.assertAlmostEqual(old["ocean"], 93.209, places=3)
        self.assertEqual(round(old["mean"]), 940032)

    def test_counts_and_spacing(self):
        for c, i, gap in [(1, 0, 0), (1, 1, 50000), (3, 2, 0), (4, 0, 1000000),
                          (5, 3, 800000), (7, 9, 400000), (9, 12, 300000),
                          (10, 14, 0), (1, 99, 0), (100, 0, 0)]:
            with self.subTest(c=c, i=i, gap=gap):
                data = self.survey(c, i, gap)
                self.assertEqual((data["continents"], data["islands"]), (c, i))
                self.assertEqual(len(data["sites"]), c + i)
                self.assertEqual(len(data["routes"]), c+i if c+i > 1 else 0)
                if gap:
                    self.assertAlmostEqual(data["MeanGap"], gap, delta=gap * 0.01)

    def test_invalid_settings(self):
        for args in [(0, 1, 0, "at least one"), (1, -1, 0, "zero or more"),
                     (70, 31, 0, "100 total"), (1, 0, 50000, "two landmasses"),
                     (4, 3, -1, "AverageOceanGap"), (3, 9, 5000000, "maximum")]:
            with self.subTest(args=args):
                self.survey(*args)


if __name__ == "__main__":
    unittest.main()
