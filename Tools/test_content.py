"""Exercise the local importer against approved reference icons, without writing to them."""
import copy
import plistlib
import tempfile
import unittest
from pathlib import Path

import content


class CatalogTests(unittest.TestCase):
    def setUp(self):
        self.source = content.read_source(content.ROOT / "Config/Gameplay/Examples/loadout.fixture.json")
        self.pack = content.compile_pack(self.source,content.root())

    def test_roundtrip(self):
        with tempfile.TemporaryDirectory() as work:
            for ext in (".sql",".csv",".json"):
                dest=Path(work)/("items"+ext)
                content.export(self.pack,dest)
                self.assertEqual(content.canonical(self.pack),content.canonical(
                    content.compile_pack(content.read_source(dest),content.root())))
                with self.assertRaises(FileExistsError):
                    content.export(self.pack,dest)
                single=Path(work)/("hero"+ext)
                content.export(self.pack,single,"hero")
                self.assertEqual(["hero"],[r["kind"] for r in content.read_source(single)["templates"]])

    def test_invalid_templates(self):
        for change in ({"path":"../x.png"},{"path":"gameImage/icon/item/missing-test.png"},
                       {"path":"gameImage/icon/item/CHONGWUSHENGJINDAN.png"},
                       {"key":"fixture.hero.900001"},{"templateId":10010},{"templateId":True},
                       {"display":{"bag":{"crop":[0,0,1500,120]}}},{"bagType":7},{"quality":1.5}):
            doc=copy.deepcopy(self.source)
            doc["templates"][0].update(change)
            with self.subTest(change=change),self.assertRaises(ValueError):
                content.compile_pack(doc,content.root())

    def test_corruption_and_sql(self):
        with tempfile.TemporaryDirectory() as work:
            dest=Path(work)/"example.sql"
            dest.write_text("DROP TABLE content_input;",encoding="utf8")
            with self.assertRaises(ValueError):
                content.read_source(dest)
            data=content.image_path(self.pack["templates"][0]["path"]).read_bytes()
            with self.assertRaises(ValueError):
                content.png(data[:-1]+bytes([data[-1]^1]))
            changed=Path(work)/"changed.json"
            self.pack["templates"][0]["sha256"]="f"*64
            changed.write_text(content.canonical(self.pack),encoding="utf8")
            with self.assertRaises(ValueError):
                content.verified(changed)

    def test_rotated_frame_bounds_preserve_offsets(self):
        frame={"frame":"{{0,0},{5,2}}","rotated":True,"sourceSize":"{7,4}",
               "sourceColorRect":"{{1,1},{5,2}}","offset":"{-1,0.5}"}
        atlas={"metadata":{"textureFileName":"a.png","size":"{2,5}"},"frames":{"piece":frame}}
        dep,info=content.checked_plist("ui/a.plist",plistlib.dumps(atlas))
        self.assertEqual("ui/a.png",dep)
        self.assertEqual(frame,info["frames"]["piece"])
        frame["rotated"]=False
        with self.assertRaises(ValueError):
            content.checked_plist("ui/a.plist",plistlib.dumps(atlas))


if __name__=="__main__":
    unittest.main()
