"""Isolated tests for static inspection, namespaces, partial inputs and cache integrity."""
import hashlib
import json
import sqlite3
import tempfile
import unittest
import zipfile
from contextlib import closing
from pathlib import Path

if __package__:
    from .inventory import scan, summarize
else:
    from inventory import scan, summarize


class InventoryTests(unittest.TestCase):
    def setUp(self):
        temp = tempfile.TemporaryDirectory()
        self.addCleanup(temp.cleanup)
        self.root = Path(temp.name)
        self.cache = self.root / "cache"
        self.base = self.root / "base.apk"
        self.split = self.root / "split.demo.apk"
        self.hot = self.root / "hot"
        self.hot.mkdir()

    @staticmethod
    def apk(path, entries):
        with zipfile.ZipFile(path, "w", compression=zipfile.ZIP_DEFLATED) as archive:
            for key, value in entries.items():
                archive.writestr(key, value)

    def analyze(self, split=False, hot=()):
        apks = [self.base, self.split] if split else [self.base]
        hashes = {p.name: hashlib.sha256(p.read_bytes()).hexdigest() for p in apks}
        for name in hot:
            hashes["hot/" + name] = hashlib.sha256((self.hot / name).read_bytes()).hexdigest()
        return scan(apks, self.hot, self.cache, hashes)

    def test_metadata_and_sha256(self):
        version = 'local v = { script = "1.4.4199", svn = 33, secret = "do-not-retain" }'
        self.apk(self.base, {"assets/scripts/version.lua": version,
                             "assets/scripts/NetConst.lua": 'CS_BUY = "shop.buy"',
                             "assets/scripts/shop.lua": """
                             -- g.network:sendMsg(g.netConst.CS_OTHER)
                             require("shop.View")
                             g.network:sendMsg(g.netConst.CS_BUY, data)
                             if self:isFunctionOpen(51) then return end""",
                             "assets/res/jsonUI/UI_home.pb": b"\x00",
                             "AndroidManifest.xml": b"\x03\x00\x08\x00",
                             "test.proto": "message LevelUp {}"})
        data, stats = self.analyze()
        self.assertEqual(stats["versions"]["assets/scripts/version.lua"],
                         {"script": "1.4.4199", "svn": "33"})
        self.assertNotIn("do-not-retain", json.dumps([data, stats]))
        self.assertEqual(data["assets/scripts/version.lua"]["sha256"],
                         hashlib.sha256(version.encode()).hexdigest())
        self.assertEqual(data["assets/scripts/NetConst.lua"]["message_definitions"],
                         [{"symbol": "CS_BUY", "method": "shop.buy"}])
        shop = data["assets/scripts/shop.lua"]
        self.assertEqual(shop["messages"], ["CS_BUY"])
        self.assertEqual(shop["dependencies"], ["shop.View"])
        self.assertEqual(shop["unlock_calls"], 1)
        self.assertEqual(data["assets/res/jsonUI/UI_home.pb"]["kind"], "ui")
        self.assertEqual(data["test.proto"]["messages"], ["LevelUp"])
        self.assertEqual(summarize(data)["network_calls"], 1)

    @unittest.skipUnless(hasattr(sqlite3.Connection, "deserialize"), "SQLite deserialize unavailable")
    def test_static_table_inspection_without_values(self):
        with closing(sqlite3.connect(":memory:")) as db:
            db.execute("CREATE TABLE item (id INTEGER PRIMARY KEY, name TEXT)")
            db.execute("INSERT INTO item VALUES(1,'do-not-retain')")
            db.execute("CREATE VIEW ignored AS SELECT * FROM item")
            db.commit()
            self.apk(self.base, {"assets/res/database/item.db": db.serialize(),
                                 "assets/opaque.db": b"\x03\x01",
                                 "assets/opaque.lua": b"\x1bLua\x00"})
        data, stats = self.analyze()
        self.assertEqual(data["assets/res/database/item.db"]["tables"],
                         [{"name": "item", "rows": 1, "columns": ["id", "name"]}])
        self.assertEqual(stats["limited"], 2)
        self.assertNotIn("do-not-retain", json.dumps(data))

    def test_changed_archive_and_staged_files(self):
        self.apk(self.base, {"asset.lua": "return 1"})
        self.apk(self.split, {"asset.lua": "return 2"})
        (self.hot / "asset.lua").write_bytes(b"return 3")
        (self.hot / "excluded").write_bytes(b"never inspect")
        hot = ["asset.lua"]
        first, _ = self.analyze(True, hot)
        self.assertEqual(set(first), {"asset.lua", "split/split.demo.apk/asset.lua", "hot/asset.lua"})
        second, stats = self.analyze(True, hot)
        self.assertEqual(first, second)
        self.assertEqual(stats["reused_archives"], 2)
        self.assertEqual(stats["scanned_entries"], 0)
        self.apk(self.base, {"asset.lua": "return 1", "extra.json": "[1,2]"})
        (self.hot / "asset.lua").write_bytes(b"return 4")
        third, stats = self.analyze(True, hot)
        self.assertNotEqual(first["hot/asset.lua"], third["hot/asset.lua"])
        self.assertEqual(third["extra.json"]["records"], 2)
        self.assertEqual(stats["reused_archives"], 1)
        self.assertGreaterEqual(stats["reused_entries"], 2)

    def test_unsafe_names_and_collision(self):
        self.apk(self.base, {"../bad": "bad", "normal": "OK", "/absolute": "bad"})
        data, stats = self.analyze()
        self.assertEqual(stats["unsafe_paths"], 2)
        self.assertEqual(list(data), ["normal"])
        self.apk(self.base, {"split/split.demo.apk/other": "bad"})
        self.apk(self.split, {"other": "other"})
        with self.assertRaises(ValueError):
            self.analyze(True)

    def test_damaged_cache_is_recomputed(self):
        self.apk(self.base, {"assets/example.lua": "return true"})
        original, _ = self.analyze()
        with closing(sqlite3.connect(next(self.cache.glob("*.sqlite3")))) as db, db:
            db.execute("UPDATE results SET payload=X'00'")
        new, stats = self.analyze()
        self.assertEqual(new, original)
        self.assertEqual(stats["reused_archives"], 0)
        self.assertEqual(stats["scanned_entries"], 1)


if __name__ == "__main__":
    unittest.main()
