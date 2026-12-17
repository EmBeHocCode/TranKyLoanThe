"""Isolated checks for storage and read boundaries. Never connect to MSI."""
from pathlib import Path
from tempfile import TemporaryDirectory
import unittest
import zipfile

from collect import write, read
from device import digest, instances, allowed_static, valid_part, Device, BASE
from snapshot import verify, publish, snapshots, select
from inventory import scan, summarize

class SnapshotTests(unittest.TestCase):
    def setUp(self):
        tmp=TemporaryDirectory()
        self.addCleanup(tmp.cleanup)
        self.root=Path(tmp.name)
        self.project=self.root/"project"
        self.project.mkdir()

    def stage(self,n):
        stage=self.root/f".pending-test{n}"
        (stage/"apk").mkdir(parents=True)
        (stage/"manifests").mkdir()
        apk=stage/"apk/base.apk"
        with zipfile.ZipFile(apk,"w") as z:
            z.writestr("AndroidManifest.xml",b"<manifest/>")
            z.writestr("assets/scripts/game/modules/hero/main.lua",f"return {n}")
        (stage/"manifests/base.apk.AndroidManifest.xml").write_bytes(b"<manifest/>")
        hashes={"base.apk":digest(apk)}
        inv,analysis=scan([apk],None,self.root/".cache",hashes)
        app={"versionName":"1.0","versionCode":"1","package":"test.example",
             "analysis":analysis,"apks":["base.apk"],"sha256":hashes,"summary":summarize(inv)}
        write(stage/"base.json",inv)
        write(stage/"dev.json",inv)
        write(stage/"capture.json",{"captured_utc":f"2026-01-0{n}T12:00:00+00:00",
            "device":{"instance":"Test","android":"0"},"base":app,"dev":app,
            "hot":{"private":"outside-scope","roots":{},"excluded":0}})
        return stage

    def test_history_and_same_version_new_content(self):
        first=publish(self.stage(1),self.project,self.root,None)
        saved=digest(first/"SHA256SUMS")
        second=publish(self.stage(2),self.project,self.root,first)
        self.assertEqual(verify(second)["previous"],first.name)
        self.assertEqual(read(second/"reports/previous/summary.json")["modified"],1)
        self.assertEqual(read(second/"reports/previous-sources/summary.json")["modified"],0)
        self.assertEqual(verify(second)["features"]["changed_candidates"],1)
        self.assertEqual(digest(first/"SHA256SUMS"),saved)
        self.assertEqual(snapshots(self.root),[first,second])
        self.assertEqual(select(self.root,"latest"),second)
        with self.assertRaises(FileExistsError):
            publish(self.stage(1),self.project,self.root,None)
        with self.assertRaises(ValueError):
            select(self.root,"../project")

    def test_reject_added_removed_or_changed_file(self):
        folder=publish(self.stage(1),self.project,self.root,None)
        extra=folder/"unexpected"
        extra.write_text("extra")
        with self.assertRaises(ValueError):
            verify(folder)
        extra.unlink()
        target=folder/"apk/base.apk"
        target.write_bytes(b"corrupt")
        with self.assertRaises(ValueError):
            verify(folder)
        target.unlink()
        with self.assertRaises(ValueError):
            verify(folder)

    def test_msi_port_and_narrow_paths(self):
        conf=self.root/"msi.conf"
        conf.write_text('bst.instance.Pie64.status.adb_port="5565"\nbst.instance.Pie64.adb_port="5555"\n')
        self.assertEqual(instances(conf),{"Pie64":5565})
        self.assertTrue(allowed_static("Resources/scripts/version.lua"))
        for path in ("../evil.lua","a/../evil.lua","save/a.png","account/p.png",
                     "foo/session.json","log/event.lua","data.db","profile.png","dir/link:evil.png",
                     "chat/private.png","user/x.lua","system/token.lua","NUL.png","a\\b.lua"):
            self.assertFalse(allowed_static(path),path)
        self.assertFalse(valid_part("'abc"))
        with self.assertRaises(ValueError):
            Device.package(None,BASE+"; echo bad")

    def test_public_roots_filter(self):
        class Public:
            def shell(self,cmd,timeout=60):
                if cmd.startswith("ls -ld "):
                    return "Permission denied"
                if cmd.startswith("find "):
                    root=cmd.split("'")[1]
                    return f"{root}/scripts/version.lua\n{root}/user/save.lua\n{root}/res/UI_main.pb"
                if "/files'" in cmd:
                    return "Resources\nbugly\nsession"
                return "No such file or directory"
        coverage,files=Device.public(Public(),BASE)
        self.assertFalse(coverage["complete"])
        self.assertEqual([k for k,p in files],["data/files/Resources/scripts/version.lua","data/files/Resources/res/UI_main.pb"])
        self.assertEqual(coverage["private"],"permission-denied")
