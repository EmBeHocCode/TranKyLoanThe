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


class GameplayInputTests(unittest.TestCase):
    def test_default_fashion_requires_matched_lists_heroes_and_art(self):
        # Parser fixture only. Never added to a release or a player account.
        cfg=dict(id=1,male_hero_protagonist="32",female_hero_protagonist="7",
                 default_fashion_map="8|10",default_fashion_ids="10")
        tables=dict(current_config=[cfg],hero=[dict(id=32,sex="1",init_quality="8"),
            dict(id=7,sex="2",init_quality="8")],fashion=[dict(id=10,model="m,f",head_pic="hero/m,hero/f")])
        with tempfile.TemporaryDirectory() as root:
            file=Path(root)/"input.json"
            def read(rows,missing=None):
                raw=json.dumps(dict(version="1.4.4199",missing=missing or {},tables=rows)).encode()
                file.write_bytes(raw)
                return content.default_fashion(file,hashlib.sha256(raw).hexdigest())
            self.assertEqual([dict(maleTemplateId=32,femaleTemplateId=7,initialQuality=8,fashionId=10)],
                             read(tables)["defaultFashion"])
            with self.assertRaises(ValueError):
                content.default_fashion(file,"0"*64)
            with self.assertRaises(ValueError):
                read(tables,["fashion"])
            for name,field,value in (("hero","sex","2"),("hero","init_quality","1"),
                    ("fashion","head_pic","hero/f"),("fashion","model","m,../f"),
                    ("current_config","default_fashion_map","8|10,8|10"),
                    ("current_config","default_fashion_ids","8"),("current_config","female_hero_protagonist","32")):
                bad=copy.deepcopy(tables)
                bad[name][0][field]=value
                with self.subTest(field=field),self.assertRaises(ValueError):
                    read(bad)

    def test_wardrobe_excludes_defaults_and_requires_explicit_lifetime(self):
        cfg=dict(id=1,male_hero_protagonist="1",female_hero_protagonist="2",
                 default_fashion_map="2|7",default_fashion_ids="7")
        tables=dict(current_config=[cfg],hero=[dict(id=i,sex=str(i),init_quality="2") for i in (1,2)],
                    level_limit=[dict(id=1,fashion_enhance_lv_factor="20000,0,300")],
                    fashion=[dict(id=7,model="m,f",head_pic="hero/m,hero/f",is_infinite="1"),
                             dict(id=9,is_infinite="0",time="20",is_strength="0")])
        with tempfile.TemporaryDirectory() as folder:
            file=Path(folder)/"reader.json"
            def project():
                raw=json.dumps(dict(version="1.4.4199",missing=[],tables=tables)).encode()
                file.write_bytes(raw)
                return content.default_fashion(file,hashlib.sha256(raw).hexdigest())
            rules=project()
            self.assertEqual([0,20],[x["seconds"] for x in rules["wardrobe"]["outfits"]])
            self.assertEqual([True,False],[x["builtIn"] for x in rules["wardrobe"]["outfits"]])
            for row in tables["fashion"]:
                row["quality"]="5"
            tables.update(bright_book_tab=[dict(id=1,low_quality="5",gift2_num="0",gift_id="1|90")],
                bright_book_map=[dict(id=i,book_id="1",attr=str(i),type="1",quality="5") for i in (1,2)]+[
                    dict(id=3,book_id="1",attr="3",type="2",line_link_square="1,2")],
                bright_book_attr=[dict(id=i,book_id="1",attr="11|100,11|5") for i in (1,2,3)],
                bright_book_gift=[dict(id=1)],herogift=[dict(id=90,attri_ids="")])
            self.assertEqual(rules,project())  # r12 lacks gift_type
            tables["herogift"][0]["gift_type"]="2"
            self.assertEqual([],project()["brightBook"]["pages"][0]["gifts"][0]["affixes"])
            self.assertEqual([[11,100],[11,5]],project()["brightBook"]["cells"][0]["affixes"])
            for broken in ("1,1","1,3","1,4","2"):
                tables["bright_book_map"][2]["line_link_square"]=broken
                with self.assertRaisesRegex(ValueError,"endpoints"):
                    project()
            tables["bright_book_map"][2]["line_link_square"]="1,2"
            tables["bright_book_attr"][0]["book_id"]="2"
            with self.assertRaisesRegex(ValueError,"owner"):
                project()
            tables["bright_book_attr"][0]["book_id"]="1"
            for seconds in ("0","-1","",None):
                tables["fashion"][1]["time"]=seconds
                with self.assertRaises(ValueError):
                    project()

    def test_fashion_strength_requires_verified_curve_and_permanent_grants(self):
        cfg=dict(id=1,male_hero_protagonist="1",female_hero_protagonist="2",
                 default_fashion_map="2|7",default_fashion_ids="7")
        row=dict(is_infinite="1",is_strength="1",strength_item_use="41|0,41|0",
                 strength_item_num="1|0,3|0",strength_copper_num="25,75")
        tables=dict(current_config=[cfg],hero=[dict(id=i,sex=str(i),init_quality="2") for i in (1,2)],
            level_limit=[dict(id=1,fashion_enhance_lv_factor="20000,0,3")],item_normal=[dict(id=41)],
            fashion=[dict(id=7,model="m,f",head_pic="hero/m,hero/f",is_infinite="1"),
                     dict(id=8,is_infinite="1",is_strength="0"),dict(id=9,**row),dict(id=12,**row)])
        with tempfile.TemporaryDirectory() as folder:
            file=Path(folder)/"reader.json"
            def project(change=None,index=3,cap=3):
                doc=json.loads(json.dumps(tables))
                doc["fashion"][index].update(change or {})
                doc["level_limit"][0]["fashion_enhance_lv_factor"]="20000,0,"+str(cap)
                raw=json.dumps(dict(version="1.4.4199",missing=[],tables=doc)).encode()
                file.write_bytes(raw)
                return content.default_fashion(file,hashlib.sha256(raw).hexdigest())
            self.assertEqual(dict(steps=[[41,1,25],[41,3,75]],templates=[9,12]),project()["fashionStrength"])
            for change in (dict(is_infinite="0",time="5"),dict(strength_item_use="40|0,41|0"),
                           dict(strength_item_num="1|0"),dict(strength_item_num="1|0,2|0"),
                           dict(strength_item_use="41|1,41|0"),dict(strength_copper_num=None),
                           dict(strength_copper_num="0,75")):
                with self.subTest(change=change), self.assertRaises(ValueError):
                    project(change)
            with self.assertRaisesRegex(ValueError,"entitlement"):
                project(row,index=0)
            for cap in (1,4,10001):
                with self.subTest(cap=cap), self.assertRaises(ValueError):
                    project(cap=cap)

    def test_opt_in_fashion_boxes_bind_two_pinned_readers_and_keep_choice_indices(self):
        # Parser fixtures only. Invalid or unsupported options must reject the entire
        # item, not alter the selected index sent by the stock BagItemPanel.
        cfg=dict(id=1,male_hero_protagonist="1",female_hero_protagonist="2",
                 default_fashion_map="2|7",default_fashion_ids="7")
        choice=dict(id=20001,level="1",type="3",choose_type="1",choose="26|12|1,26|9|1")
        fixed=dict(id=20002,level="1",type="1",reward="26|9|1")
        direct=[choice,fixed,dict(id=20003,choose="4|11|1,4|8|1")]
        invalid=[dict(choose=value) for value in ("26|7|1","26|8|1","26|9|1,26|9|1","26|9|1,4|11|1",
                     "26|9|1,26|55|1","26|9|2","26|9|1,","26|9|1,26|8|1")]
        invalid += [dict(level="2"),dict(choose_type="0"),dict(daily_limit="1"),dict(delay_day="1"),
                    dict(use_bag_ids="1"),dict(select_max_num="1"),dict(unknown_gate="0"),dict(reward="26|9|1")]
        direct.extend(choice|dict(id=20100+i)|change for i,change in enumerate(invalid))
        direct.extend([fixed|dict(id=20200,limit_use="1"),fixed|dict(id=20201,reward="26|12|1,26|9|1"),
                       fixed|dict(id=20202)])
        tables=dict(current_config=[cfg],hero=[dict(id=i,sex=str(i),init_quality="2") for i in (1,2)],
                    level_limit=[dict(id=1,fashion_enhance_lv_factor="20000,0,300")],item_direct=direct,
                    fashion=[dict(id=7,model="m,f",head_pic="hero/m,hero/f",is_infinite="1"),
                             dict(id=8,is_infinite="0",time="20",is_strength="0"),
                             dict(id=9,is_infinite="1",is_strength="0"),dict(id=12,is_infinite="1",is_strength="0")])
        witness=dict(templateId=20003,bagInputLimit=15,
                     rewards=[dict(type=4,templateId=i,amount=1) for i in (11,8)])
        gameplay=dict(version="1.4.4199",choiceCandidates=[witness],
                      oneClickObservations=dict(templateIds=[20002,20200,20201]))
        with tempfile.TemporaryDirectory() as folder:
            source,other=Path(folder)/"appearance.json",Path(folder)/"gameplay.json"
            source.write_bytes(json.dumps(dict(version="1.4.4199",missing=[],tables=tables)).encode())
            sha=hashlib.sha256(source.read_bytes()).hexdigest()
            def project(doc,pin=None):
                other.write_bytes(json.dumps(doc).encode())
                return content.default_fashion(source,sha,choice_reader=other,
                    choice_sha256=pin or hashlib.sha256(other.read_bytes()).hexdigest())
            original=content.default_fashion(source,sha)
            self.assertNotIn("directUse",original)
            result=project(gameplay)
            rules=result.pop("directUse")
            self.assertEqual(original,result)
            self.assertEqual([dict(templateId=20001,minimumLevel=1,mode="choice",bagInputLimit=15,
                             rewards=[dict(type=26,templateId=i,amount=1) for i in (12,9)]),
                             dict(templateId=20002,minimumLevel=1,mode="fixedUnrestricted",limitUse=False,
                             rewards=[dict(type=26,templateId=9,amount=1)])],rules)
            with self.assertRaisesRegex(ValueError,"choice reader hash"):
                project(gameplay,"0"*64)
            with self.assertRaisesRegex(ValueError,"pinned"):
                content.default_fashion(source,sha,choice_reader=other)
            with self.assertRaisesRegex(ValueError,"incomplete choice"):
                project(gameplay|dict(version="1.4.4264"))
            mismatch=witness|dict(templateId=20001,bagInputLimit=9,rewards=rules[0]["rewards"])
            for anchors in ([],[witness,witness],[witness,mismatch],[witness|dict(bagInputLimit=True)],
                            [witness|dict(rewards=witness["rewards"][::-1])]):
                with self.subTest(anchors=anchors), self.assertRaises(ValueError):
                    project(gameplay|dict(choiceCandidates=anchors))

    def test_execution_consumables_require_exact_reward_level_and_ungated_rows(self):
        # Parser fixture with synthetic values. The catalog does not use the
        # recovery ceiling, displayed price, or one-click list as a payout.
        items={tid:dict(id=tid,type="1",level=str(level),bag_type="1|0",item_baseprice="123",
                        count=str(amount),reward=f"14|0|{amount}")
               for tid,level,amount in ((22101,1,3),(22102,2,8),(22103,6,14),(22104,9,33),(22109,1,18))}
        witness=dict(templateId=22102,kind="item_direct",choice=False,gates=dict(level=2))
        result=content.execution_items(items,[witness])
        self.assertEqual([r["templateId"] for r in result],[22101,22102,22103,22104])
        self.assertEqual([r["minimumLevel"] for r in result],[1,2,6,9])
        self.assertEqual(result[1]["rewards"],[dict(type=14,templateId=0,amount=8)])
        self.assertTrue(all(r["mode"]=="fixedUnrestricted" and r["limitUse"] is False for r in result))
        for change in (dict(limit_use="1"),dict(daily_limit="1"),dict(delay_day="1"),dict(user_level_max="8"),
                       dict(choose="14|0|8"),dict(level="3"),dict(count="7"),dict(reward="14|0|8,14|0|8"),
                       dict(level="0"),dict(count="00"),dict(reward="14|22102|8"),dict(type="3"),dict(extra="0")):
            with self.subTest(change=change), self.assertRaises(ValueError):
                content.execution_items(items|{22102:items[22102]|change},[witness])
        for evidence in (None,[],[witness,witness],[witness|dict(choice=True)],
                         [witness|dict(gates=dict(level=2,user_level_max=8))]):
            with self.subTest(evidence=evidence), self.assertRaises(ValueError):
                content.execution_items(items,evidence)

    def test_review_requires_exact_bytes_origin_and_linked_groups(self):
        with tempfile.TemporaryDirectory() as folder:
            path=Path(folder)/"rules.json"
            def review(doc, pin=None):
                path.write_bytes(doc.encode())
                return content.release_rules(path,pin or hashlib.sha256(path.read_bytes()).hexdigest())
            sample='{"version":"1.4.4199","origin":"authored","directUse":[],"oneClickBoxes":{},"itemSales":{}}'
            result=review(sample)
            self.assertEqual(["direct_use","item_sales"],result["heads"])
            recruitment='{"version":"1.4.4199","origin":"authored","recruitment":{}}'
            self.assertEqual(["recruitment"],review(recruitment)["heads"])
            with self.assertRaises(ValueError):
                review(recruitment.replace("authored","fixture"))
            campaign='{"version":"1.4.4199","origin":"authored","campaign":{"sweepItemId":10010}}'
            for value in ("10010","null"):
                self.assertEqual(["campaign","campaign_sweep"],review(campaign.replace("10010",value))["heads"])
            for value in ("0","-1","2147483648","true","1.5",'"10010"'):
                with self.subTest(value=value), self.assertRaises(ValueError):
                    review(campaign.replace("10010",value))
            self.assertEqual("baseline",review(sample.replace("authored","baseline"))["origin"])
            mapped='{"version":"1.4.4199","origin":"authored","battleSkills":[],"battleDamage":{},"battleGrid":[6,0,24,8,11,17]}'
            self.assertEqual(["battle_skills"],review(mapped)["heads"])
            self.assertEqual(["default_fashion"], review(
                '{"version":"1.4.4199","origin":"baseline","defaultFashion":[]}')["heads"])
            self.assertEqual(["battle_skills"],review(mapped.replace('"battleDamage":{}','"battleHeroes":[],"battleDamage":{}'))["heads"])
            with self.assertRaises(ValueError):
                review(sample.replace('directUse','battleHeroes').replace('"oneClickBoxes":{},',''))
            for invalid in (mapped.replace('"battleDamage":{},',''),mapped.replace('"battleSkills":[],',''),
                            mapped.replace('0,24','0,25'),mapped.replace('6,0','6,6'),mapped.replace('6,0','6'),
                            mapped.replace('6,0','true,0'),mapped.replace('6,0','-1,0')):
                with self.subTest(invalid=invalid), self.assertRaises(ValueError):
                    review(invalid)
            with self.assertRaises(ValueError):
                review(sample+" ",result["sha256"])
            for rejected in (sample.replace('authored','fixture'),sample.replace('4199','4264'),
                             sample.replace('"directUse":[],',''),sample.replace('itemSales','itemSale'),
                             sample.replace('[]','[{"origin":"fixture"}]'),sample.replace('[]','[{"testOnly":true}]'),
                             sample.replace('{}','{"id":1,"Id":2}'), sample.replace('{}','{"id":1,"id":2}'),
                             sample.replace('{}','{"limit":NaN}'),sample.replace('itemSales','oneClickObservations')):
                with self.subTest(rejected=rejected), self.assertRaises(ValueError):
                    review(rejected)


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

    def test_motion_is_case_sensitive_bound_to_hero_and_part_of_revision(self):
        hero=next(t for t in self.pack["templates"] if t["kind"]=="hero")
        self.assertRegex(hero["motionSha256"],r"^[0-9a-f]{64}$")
        for change in ({"motionKey":"../hero"},{"motionKey":hero["motionKey"].upper()},
                       {"motionKey":"nanzhu_ZB26"},{"modelDisplay":{"bag":{"scale":2}}},
                       {"modelDisplay":{"detail":{"crop":[0,0,2,2]}}}):
            doc=copy.deepcopy(self.source)
            doc["templates"][1].update(change)
            with self.subTest(change=change),self.assertRaises(ValueError):
                content.compile_pack(doc,content.root())
        with tempfile.TemporaryDirectory() as work:
            invalid=Path(work)/"tampered.json"
            hero["motionSha256"]="0"*64
            invalid.write_text(content.canonical(self.pack),encoding="utf8")
            with self.assertRaisesRegex(ValueError,"changed resource"):
                content.verified(invalid)
        self.source["templates"][0]["motionKey"]="nanzhu"
        with self.assertRaisesRegex(ValueError,"requires hero"):
            content.compile_pack(self.source,content.root())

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

    def test_atlas_gap_lookup_is_case_sensitive_read_only_and_rejects_stale_metadata(self):
        with tempfile.TemporaryDirectory() as folder:
            raw=Path(folder)
            index=raw/"index.db"
            layout="jsonUI/UI_case.pb"
            version="test"
            frame={"frame":"{{0,0},{5,2}}","rotated":True,"sourceSize":"{7,4}",
                   "sourceColorRect":"{{1,1},{5,2}}","offset":"{-1,0.5}"}
            atlas={"metadata":{"textureFileName":"case.pvr.ccz","size":"{2,5}"},"frames":{"a.png":frame}}
            data=plistlib.dumps(atlas)
            package="jsonUI/uiSourcePkg/case.plist"
            texture="jsonUI/uiSourcePkg/case.pvr.ccz"
            (raw/package).parent.mkdir(parents=True)
            def resolve():
                return resource_index.atlas_gaps(index,raw,version,content.checked_plist,layout)
            from contextlib import closing
            with closing(sqlite3.connect(index)) as db:
                db.executescript("""
                    CREATE TABLE metadata(key,value);
                    INSERT INTO metadata VALUES('baseline','test'),('library_revision','fixture');
                    CREATE TABLE resources(layer,path,sha256,status);
                    CREATE TABLE links(parent,target,kind);
                    CREATE TABLE issues(path,reason,detail);
                """)
                for ref in ["uiSource/case/a.png","uiSource/case/A.png","uiSource/../a.png"]:
                    db.execute("INSERT INTO issues VALUES(?,'layout_unresolved_file_or_frame',?)",(layout,ref))
                db.execute("INSERT INTO resources VALUES('baseline',?,'','indexed')",(layout,))
                db.execute("INSERT INTO resources VALUES('baseline',?,'','opaque')",(texture,))
                def register(path):
                    (raw/path).write_bytes(data)
                    db.execute("INSERT INTO resources VALUES('baseline',?,?,'indexed')",(path,hashlib.sha256(data).hexdigest()))
                    db.execute("INSERT INTO links VALUES(?,?,'atlas')",(path,texture))
                    db.commit()
                register(package)
                digest=hashlib.sha256(index.read_bytes()).digest()
                found=resolve()
                self.assertFalse(found["runtimeVerified"])
                self.assertEqual({"unresolved":2,"frame_texture_opaque":1},found["counts"])
                self.assertEqual(frame,next(row["geometry"] for row in found["matches"] if "geometry" in row))
                self.assertEqual(digest,hashlib.sha256(index.read_bytes()).digest())
                register(package.replace("case.plist","UI_case.plist"))
                self.assertEqual(1,resolve()["counts"]["ambiguous"])
                (raw/package).write_bytes(data+b" ")
                self.assertEqual(2,resolve()["counts"]["metadata_unverified"])
                with self.assertRaises(ValueError):
                    resource_index.atlas_gaps(index,raw,version,content.checked_plist,"../wrong.pb")

    def test_library_keeps_original_and_processed_separate(self):
        with tempfile.TemporaryDirectory() as work:
            folder=Path(work)
            source=folder/"source"
            local=folder/"local"
            local.mkdir()
            db=folder/"index.sqlite3"
            icon=next(t for t in self.pack["templates"] if t["kind"]=="hero")
            paths=resource_index.motion_paths(icon["motionKey"])
            for path in paths:
                dest=source/"assets/res"/path
                dest.parent.mkdir(parents=True,exist_ok=True)
                dest.write_bytes((content.root()/"assets/res"/path).read_bytes())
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
            references=search(key=icon["key"])[0]["links"]
            self.assertEqual(set(paths),{x["target"] for x in references if x["kind"]=="hero_motion"})
            hud={"version":content.SOURCES["baselineVersion"],"entries":{
                 "button:1/1":{"name":"town","node":133,"paths":[rel,"missing.png"]}}}
            before=hashlib.sha256(db.read_bytes()).digest()
            match=search(hud=hud,key="button:1/1",name="town")
            self.assertEqual(["missing","png_checked"],[m["status"] for m in match])
            self.assertEqual(133,match[1]["node"])
            self.assertEqual(before,hashlib.sha256(db.read_bytes()).digest())
            self.assertEqual(b"\xfe"*4,original.read_bytes())
            validation=resource_index.validate_index(db)
            self.assertTrue(validation["structurallyValid"])
            self.assertFalse(validation["ok"])
            self.assertGreater(validation["counts"]["issues"],0)
            self.assertIn("extension_mismatch", validation["issues"])
            with self.assertRaisesRegex(ValueError,"release-ready"):
                resource_index.validate_index(db,strict=True)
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
        idle={"tracks":[]}
        motion["textures"]=[{"name":"already.png"}]
        self.assertIsNone(resource_index.unresolved_frames(motion,"actor",idle,{"already.png"}))
        self.assertIsNotNone(resource_index.unresolved_frames(motion,"actor",idle,{"Already.png"}))
        motion["textures"].append({"name":"extra.png"})
        self.assertIsNone(resource_index.unresolved_frames(motion,"actor",idle,{"already.png","extra.png.png"}))
        with self.assertRaises(ValueError):
            resource_index.unresolved_frames(motion,"actor",idle,{"already.png","extra.png","extra.png.png"})
        motion["textures"].append({"name":"extra"})
        self.assertIsNone(resource_index.unresolved_frames(motion,"actor",idle,{"already.png","extra.png","extra.png.png"}))
        self.assertEqual(["extra.png"],resource_index.unresolved_frames(
            motion,"actor",idle,{"already.png","extra.png"})["missing"])

    def test_idle_tracks_follow_explicit_children_and_terminate_cycles(self):
        def arm(name,displays):
            return dict(name=name,bones=[dict(name="part",displays=displays)])
        def clip(name,frames):
            return dict(name=name,tracks=[dict(bone="part",frames=frames)])
        idle=clip("STAND",[[0,"swing"],[0,""],[-1,"hidden"]])
        child=clip("swing",[[0,""],[1,"STAND"]])
        motion=dict(textures=[dict(name="tail")],frame_columns=["display_index","extra_string"],
            armatures=[arm("hero",[dict(name="cape",type=1)]),
                       arm("cape",[dict(name="tail",type=0),dict(name="hero",type=1)])],
            animations=[dict(name="hero",movements=[idle]),dict(name="cape",movements=[child])])
        check=lambda frames:resource_index.unresolved_frames(motion,"hero",idle,frames)
        result=check(set())
        self.assertEqual(["tail"],result["nestedIdle"])
        self.assertEqual([],result["directIdle"])
        self.assertEqual(["cape"],result["implicitChildren"])
        self.assertEqual(1,result["childClips"])
        self.assertIsNone(check({"tail.png"}))
        idle["tracks"][0]["frames"].extend([[0,"missing"],[2,""]])
        self.assertEqual(["cape/missing","hero/part#2"],check({"tail.png"})["unresolvedSelectors"])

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

    def test_layout_atlas_links_preserve_opaque_texture_state(self):
        rows=[dict(path="jsonUI/head.pb",dependencies=[]),
              dict(path="main.plist",status="frame_bounds_checked",frames={"head.png":{}},dependencies=["main.pvr.ccz"]),
              dict(path="main.pvr.ccz",status="opaque")]
        link=dict(plist="main.plist",texture="main.pvr.ccz",frame="head.png")
        ref="jsonUI/uiSource/main/head.png"
        links={"jsonUI/head.pb":{ref:link}}
        content.link_layout_frames(rows,links)
        self.assertEqual("opaque",rows[0]["atlasFrames"][ref]["textureStatus"])
        self.assertEqual(["main.plist","main.pvr.ccz"],rows[0]["dependencies"])
        with self.assertRaises(ValueError):
            content.link_layout_frames(rows,{"jsonUI/head.pb":{ref.replace("/main/","/other/"):link}})
        for field,bad in (("frame","Head.png"),("texture","other.pvr.ccz"),("plist","missing.plist")):
            with self.subTest(field=field),self.assertRaises(ValueError):
                content.link_layout_frames(rows,{"jsonUI/head.pb":{ref:dict(link,**{field:bad})}})

    def test_legacy_icon_only_csv_still_compiles(self):
        with tempfile.TemporaryDirectory() as folder:
            target=Path(folder)/"legacy.csv"
            with target.open("w",encoding="utf8",newline="") as out:
                writer=csv.DictWriter(out,fieldnames=content.COLUMNS[:-2])
                writer.writeheader()
                row=dict(self.source["templates"][0],origin="fixture",version=self.source["version"])
                row["display"]=json.dumps(row["display"])
                writer.writerow(row)
            self.assertEqual([next(t for t in self.pack["templates"] if t["kind"]=="item")],
                             content.compile_pack(content.read_source(target),content.root())["templates"])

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
