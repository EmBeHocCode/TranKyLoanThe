"""Tests use temporary files. No interaction with the Android device."""

import hashlib
import json
import tempfile
import unittest
from pathlib import Path

if __package__:
    from .compare import compare, source_inventory
else:
    from compare import compare, source_inventory


def record(data, **fields):
    return {"kind": "lua", "size": len(data), "sha256": hashlib.sha256(data).hexdigest(), **fields}


class CompareTests(unittest.TestCase):
    def setUp(self):
        temp = tempfile.TemporaryDirectory()
        self.addCleanup(temp.cleanup)
        self.root = Path(temp.name)

    def run_diff(self, left, right, target="report", **options):
        folder = self.root / target
        summary = compare(left, right, folder, old_label="trái", new_label="phải", **options)
        self.assertEqual(summary, json.loads((folder / "summary.json").read_text("utf-8")))
        rows = [json.loads(line) for line in (folder / "changes.jsonl").read_text("utf-8").splitlines()]
        self.assertEqual(len(rows) + summary["unchanged"], len(left.keys() | right.keys()))
        self.assertIn("SHA-256", (folder / "diff.md").read_text("utf-8"))
        return summary, {row["path"]: row for row in rows}

    def test_path_and_content(self):
        one, two = record(b"1"), record(b"2")
        left = {"x": one, "ui/menu": two, "ui/same": two, "a": one}
        right = {"x": one, "ui/Menu": two, "ui/same": one, "b": one}
        summary, changes = self.run_diff(left, right)
        self.assertEqual([summary[k] for k in ("added", "removed", "modified", "unchanged")],
                         [2, 2, 1, 1])
        self.assertEqual(summary["reused_paths"], 2)
        self.assertEqual(summary["old_duplicates"], 2)
        self.assertEqual(summary["new_duplicates"], 2)
        self.assertEqual(changes["ui/Menu"]["same_content_in_old"], "ui/menu")
        self.assertEqual(changes["ui/menu"]["same_content_in_new"], "ui/Menu")
        self.assertEqual(changes["ui/same"]["status"], "modified")
        self.assertNotIn("x", changes)
        with self.assertRaises(FileExistsError):
            self.run_diff({}, {})

    def test_hot_coverage_and_missing_hash(self):
        left = {"hot/old": record(b"1"), "hot/same": record(b"a"), "hot/f": record(b"a"),
                "opaque": {"sha256": None, "size": 12, "kind": "lua"}}
        right = {"hot/new": record(b"2"), "hot/same": record(b"a"), "hot/f": record(b"b"),
                 "opaque": {"sha256": None, "size": 12, "kind": "lua"}}
        summary, rows = self.run_diff(left, right)
        self.assertEqual(summary["unknown"], 3)
        self.assertEqual(rows["hot/f"]["status"], "modified")
        self.assertEqual(rows["hot/old"]["reason"], "partial_hot_coverage")
        self.assertEqual(rows["hot/new"]["reason"], "partial_hot_coverage")
        self.assertEqual(rows["opaque"]["reason"], "missing_sha256")
        full, _ = self.run_diff(left, right, "complete", hot_complete=True)
        self.assertEqual((full["added"], full["removed"], full["unknown"]), (1, 1, 1))

    def test_metadata_diff(self):
        before = record(b"a", tables=[{"name": "item", "rows": 1}], messages=["A", "B"],
                        functions=2, dependencies=["skill", "hero"])
        after = record(b"b", tables=[{"name": "item", "rows": 2}], messages=["B", "C"],
                       functions=1, dependencies=["hero", "skill"])
        summary, rows = self.run_diff({"item": before}, {"item": after})
        self.assertEqual(summary["metadata_changes"], 1)
        self.assertEqual(summary["metadata_fields"], {"functions": 1, "tables": 1, "messages": 1})
        delta = rows["item"]["metadata_delta"]
        self.assertEqual(delta["messages"], {"only_old": ["A"], "only_new": ["C"]})
        self.assertEqual(delta["tables"]["new"][0]["rows"], 2)
        self.assertEqual(delta["functions"], {"old": 2, "new": 1})

    def test_source_scope(self):
        keep = {"Client/src/Lua/hello.lua", "Config/Localization/vi_VN.lua", "FEATURE_MATRIX.csv",
                "Resources/sources.json", "Database/Schema/item.sql", "Server/src/Core/Hello.cs",
                "Database/Migrations/001-feature.sql", "Config/Gameplay/Heroes/items.json"}
        skip = {"Build/file.lua", "Client/src/obj/hello.lua", "Server/src/obj/Hello.cs",
                "Config/Gameplay/credentials.json", "Config/Server/password.json",
                "Database/Seeds/players.sql", "Database/Schema/player.db",
                "Config/Gameplay/Examples/item.fixture.json", "Config/Gameplay/Players/one.json",
                "Server/src/bin/ignored.cs", "Client/src/Runtime/prefs.lua"}
        for name in keep | skip:
            path = self.root / name
            path.parent.mkdir(parents=True, exist_ok=True)
            path.write_bytes(b"data")
        files = source_inventory(self.root)
        self.assertEqual(set(files), keep)
        for entry in files.values():
            self.assertEqual(set(entry), {"sha256", "size", "kind"})
            self.assertEqual(entry["sha256"], hashlib.sha256(b"data").hexdigest())

    def test_empty_and_markdown_names(self):
        summary, rows = self.run_diff({}, {})
        self.assertEqual(rows, {})
        self.assertEqual(summary["new_files"], 0)
        name = "=CMD|\n# heading`[bad](example)"
        _, rows = self.run_diff({}, {name: record(b"data")}, "names")
        self.assertIn(name, rows)
        self.assertNotIn("\n# heading", (self.root / "names" / "diff.md").read_text("utf-8"))


if __name__ == "__main__":
    unittest.main()
