"""Exercise the local importer against approved reference icons, without writing to them."""
import copy
import csv
import hashlib
import io
import json
import zipfile
import plistlib
import sqlite3
import tempfile
import unittest
from pathlib import Path

import content
import resource_index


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

    def test_library_keeps_original_and_processed_separate(self):
        with tempfile.TemporaryDirectory() as work:
            folder=Path(work)
            source=folder/"source"
            local=folder/"local"
            local.mkdir()
            db=folder/"index.sqlite3"
            icon=self.pack["templates"][0]
            rel=icon["path"]
            original=source/"assets/res"/rel
            original.parent.mkdir(parents=True)
            original.write_bytes(b"\xfe"*4)
            exported=source/"exported/res"/rel
            exported.parent.mkdir(parents=True)
            exported.write_bytes(content.image_path(rel).read_bytes())
            (local/"broken.png").write_bytes(b"damaged")
            inventory=source/"reports/decode_all.csv"
            inventory.parent.mkdir()
            with inventory.open("w",newline="") as f:
                writer=csv.writer(f)
                writer.writerow("path source_bytes source_sha256 signature status width height outputs".split())
                writer.writerow([rel,4,hashlib.sha256(original.read_bytes()).hexdigest(),
                                 "FEFEFEFE","complete","","","exported/res/"+rel])
            def build():
                resource_index.build_index(db,source,local,content.SOURCES,dict(self.pack,templates=[icon]),
                    "test",content.category,content.png,content.checked_plist)
            build()
            with self.assertRaises(FileExistsError):
                build()
            def search(**filters):
                return resource_index.lookup(db,**filters)["matches"]
            self.assertEqual(["opaque","png_checked"],[x["status"] for x in search(asset=rel)])
            self.assertEqual("extension_mismatch",search(name="broken")[0]["status"])
            self.assertEqual(1,len(search(template=icon["templateId"],key=icon["key"],
                name=icon["name"],module=icon["kind"],category=content.category(rel))))
            self.assertEqual([],search(key="' OR 1=1 --"))
            hud={"version":content.SOURCES["baselineVersion"],"entries":{
                 "button:1/1":{"name":"town","node":133,"paths":[rel,"missing.png"]}}}
            before=hashlib.sha256(db.read_bytes()).digest()
            match=search(hud=hud,key="button:1/1",name="town")
            self.assertEqual(["missing","png_checked"],[m["status"] for m in match])
            self.assertEqual(133,match[1]["node"])
            self.assertEqual(before,hashlib.sha256(db.read_bytes()).digest())
            self.assertEqual(b"\xfe"*4,original.read_bytes())
            with self.assertRaises(ValueError):
                search(limit=0)
            with sqlite3.connect(db) as conn:
                self.assertEqual("ok",conn.execute("PRAGMA integrity_check").fetchone()[0])
            conn.close()

    def test_missing_idle_frame_is_distinct_from_other_atlas_dependencies(self):
        motion={"textures":[{"name":"a"},{"name":"b"},{"name":"c"}],
            "armatures":[{"name":"actor","bones":[{"name":"head","displays":[
                {"name":"a","type":0},{"name":"b","type":0},{"name":"c","type":1}]}]}],
            "frame_columns":["display_index"]}
        idle={"tracks":[{"bone":"head","frames":[[0],[1],[-1],[2]]}]}
        result=resource_index.unresolved_frames(motion,"actor",idle,{"a.png"})
        self.assertEqual(["b","c"],result["missing"])
        self.assertEqual(["b"],result["directIdle"])
        self.assertIsNone(resource_index.unresolved_frames(motion,"actor",idle,{"a.png","b.png","c.png"}))

    def test_hud_projection_ignores_unrelated_data_and_guards_identifiers(self):
        with tempfile.TemporaryDirectory() as work:
            path=Path(work)/"runtime.json"
            doc={"version":"1.4.4199","unrelated":"excluded","function_node":[
                {"id":133,"require_lv":"80","icon_open":"castle"},{"id":4,"require_lv":"1"}],
                "function_button":[{"id":1,"button_number":"2",
                    "button_1":"menu.png,0,town,133,1,0,80",
                    "button_2":"anim|21|0|0|0|1|0|0,42,fx,4,1,0,1"}]}
            def project(obj):
                path.write_text(json.dumps(obj),encoding="utf8")
                return resource_index.hud_mapping(path,"1.4.4199")
            valid=project(doc)
            self.assertNotIn("excluded",json.dumps(valid))
            self.assertEqual(["gameImage/icon/achieve/castle.png"],valid["entries"]["unlock:133"]["paths"])
            self.assertTrue(valid["entries"]["button:1/2"]["unresolvedLabel"])
            self.assertEqual(3,len(valid["entries"]["button:1/2"]["paths"]))
            doc["function_node"].reverse()
            doc["unrelated"]="changed"
            self.assertEqual(valid,project(doc))
            for mutation in ("traversal","unknown","missing","duplicate","version","gate"):
                bad=copy.deepcopy(doc)
                row=bad["function_button"][0]
                if mutation=="traversal": row["button_1"]="../"+row["button_1"]
                if mutation=="unknown": row["button_1"]=row["button_1"].replace(",133,",",999,")
                if mutation=="missing": row["button_number"]="3"
                if mutation=="duplicate": bad["function_node"].append(bad["function_node"][0])
                if mutation=="version": bad["version"]="other"
                if mutation=="gate": bad["function_node"][0]["require_lv"]="2+3"
                with self.subTest(mutation=mutation),self.assertRaises(ValueError):
                    project(bad)

    def test_hud_archive_evidence_checks_actual_bytes_and_reference_revision(self):
        path=self.pack["templates"][0]["path"]
        mapping={"entries":{"button:1/1":{"paths":[path]}}}
        digest=resource_index.hud_revision(mapping)
        def check(buf,rev=digest):
            with zipfile.ZipFile(io.BytesIO(),"w") as archive:
                archive.writestr("assets/hud.json",json.dumps({"mapping":mapping,"revision":rev}))
                if buf is not None:
                    archive.writestr("assets/res/"+path,buf)
                return resource_index.packaged_hud(archive,content.png)[1]
        icon=content.image_path(path).read_bytes()
        self.assertEqual({"button:1/1":"PNG_CHECKED"},check(icon))
        with self.assertRaises(ValueError): check(icon,"stale")
        with self.assertRaises(ValueError): check(b"bad png")
        with self.assertRaises(KeyError): check(None)

    def test_unsafe_index_references(self):
        for name in ("../file","/root/file","C:/file","folder\\item","a/../item",""):
            self.assertFalse(resource_index.safe(name))
        self.assertTrue(resource_index.safe("jsonUI/UI_main_head.pb"))

    def test_display_contexts_and_limits(self):
        content.display_rules({"roster":{"crop":[0,1,80,79]},"equipment":{"offset":[-1,1]},
                               "reward":{"scale":0.5,"anchor":[0,1]}},80,80)
        for rule in ({"scale":True},{"anchor":[0,2]},{"crop":[0,1,80,80]},
                     {"offset":[0]},{"aspect":"skew"},{"size":[0,1]}):
            with self.subTest(rule=rule),self.assertRaises(ValueError):
                content.display_rules({"roster":rule},80,80)


if __name__=="__main__":
    unittest.main()
