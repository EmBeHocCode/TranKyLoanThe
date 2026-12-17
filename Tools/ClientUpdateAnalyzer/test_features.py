"""Small isolated tests for confidence boundaries and feature group comparisons."""
import hashlib
import tempfile
import unittest
from pathlib import Path

if __package__:
    from . import features
else:
    import features


def entry(text="code", kind="lua", **fields):
    return {"sha256": hashlib.sha256(text.encode()).hexdigest(), "kind": kind, **fields}


class FeatureTests(unittest.TestCase):
    def setUp(self):
        tmp = tempfile.TemporaryDirectory()
        self.addCleanup(tmp.cleanup)
        self.root = Path(tmp.name)
        self.file = "assets/scripts/game/modules/hero/HeroProxy.lua"
        self.base = {self.file: entry(functions=1, network_calls=1, messages=["CS_HERO"])}
        self.sources = {}

    def report(self, old=None, dev=None):
        return features.analyze(self.root, "1.2.3", self.base, dev or {}, old, self.sources)

    def add_source(self, name, text):
        path = self.root / name
        path.parent.mkdir(parents=True, exist_ok=True)
        path.write_bytes(text.encode())
        self.sources[name] = entry(text)

    def test_first_snapshot_no_inferred_gap_or_upgrade(self):
        report = self.report()
        self.assertEqual(report["summary"]["confirmed_gaps"], 0)
        item = report["features"][0]
        self.assertIsNone(item["dev"])
        self.assertEqual(item["delta"]["status"], "first_observation")
        self.assertEqual(item["category"], features.NETWORK)
        self.assertIn("Chưa có danh mục APK Dev", features._markdown(report))

    def test_namespaces_and_changes(self):
        tm = "hot/patch/scripts/game/game_TM/modules_TM/hero/A.lua"
        ui = "assets/res/jsonUI/example.pb"
        self.base.update({tm: entry(), ui: entry(kind="ui")})
        old = {self.file: entry("old"), ui: entry("old", kind="ui"),
               "assets/scripts/game/modules/gone/Gone.lua": entry()}
        report = self.report(old, dev={self.file: self.base[self.file]})
        grouped = {f["id"]: f for f in report["features"]}
        self.assertEqual(grouped["main/hero"]["delta"]["status"], "changed_candidate")
        self.assertEqual(grouped["tm/hero"]["delta"]["status"], "incomplete_coverage")
        self.assertEqual(self.report(old={})["summary"]["new_candidates"], 2)
        self.assertEqual(grouped["common/layouts"]["delta"]["status"], "assets_or_config_only")
        self.assertEqual(grouped["main/hero"]["dev"]["same"], 1)
        self.assertEqual(grouped["tm/hero"]["dev"]["absent_path"], 1)
        self.assertEqual(report["removed_groups"], ["main/gone"])
        self.assertEqual(grouped["common/layouts"]["category"], features.STATIC)

    def test_gap_needs_matrix_and_current_lua_and_handler(self):
        rule = features.GAPS[0]
        client = "Client/src/Lua/" + rule.client
        ref = "assets/scripts/game/modules/" + rule.reference
        self.add_source("FEATURE_MATRIX.csv",
                        "id,milestone2_status\npanel:bagSoulPanel/" + rule.suffix + ",BLOCKED\n")
        self.add_source(client, "else notice(vi.stock) end")
        self.assertFalse(self.report()["gaps"])
        self.base[ref] = entry(functions=1)
        self.assertEqual(self.report()["gaps"][0]["line"], 1)
        apk = "assets/scripts/" + rule.client
        self.assertTrue(self.report(dev={apk: self.sources[client]})["gaps"][0]["dev_apk_matches_source"])
        self.assertFalse(self.report(dev={apk: entry("different")})["gaps"][0]["dev_apk_matches_source"])
        self.add_source(client, "-- else notice(vi.stock) end")
        self.assertFalse(self.report()["gaps"])
        (self.root / client).write_bytes(b"changed")
        with self.assertRaises(OSError):
            self.report()

    def test_output_is_immutable_and_project_untouched(self):
        out = self.root / "reports"
        args = self.root, out, "1.2.3", self.base, {}, None
        features.generate(*args, sources={})
        self.assertEqual(sorted(p.name for p in out.iterdir()),
                         ["TASKS.proposed.md", "features.json", "features.md"])
        self.assertFalse((self.root / "TASKS.md").exists())
        with self.assertRaises(FileExistsError):
            features.generate(*args, sources={})


if __name__ == "__main__":
    unittest.main()
