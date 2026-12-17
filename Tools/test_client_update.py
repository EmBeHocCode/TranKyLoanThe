import base64
import json
import tempfile
import unittest
from pathlib import Path
from unittest.mock import patch
from zipfile import ZipFile

from client_update import prepare


class ClientUpdateTests(unittest.TestCase):
    def setUp(self):
        temp=tempfile.TemporaryDirectory()
        self.addCleanup(temp.cleanup)
        self.root=Path(temp.name)
        self.apk=self.root/"client.apk"
        self.bundle=self.root/"live.zip"
        self.stage=self.root/"candidate.zip"
        self.key=base64.b64encode(b"fixture")
        with ZipFile(self.apk,"w") as base:
            base.writestr("assets/update-public.der",b"fixture")
            base.writestr("assets/update-base.txt","a"*64)
            base.writestr("assets/scripts/entry.lua",b"return 1")

    def pack(self,files,seq=1):
        with patch("client_update.inputs",return_value=files):
            return prepare(self.apk,self.bundle,self.stage,seq,self.root,self.key)

    def test_only_changed_bytes_and_deduplication(self):
        raw=self.pack([("scripts/entry.lua",b"return 1"),("res/icon/a.png",b"abc"),("res/icon/b.png",b"abc")])
        manifest=json.loads(base64.b64decode(raw))
        self.assertEqual(manifest["bytes"],6)
        self.assertEqual(len(manifest["files"]),2)
        with ZipFile(self.stage) as z:
            self.assertEqual(len(z.namelist()),1)
            self.assertEqual(z.read(z.namelist()[0]),b"abc")

    def test_unchanged_has_zero_bytes(self):
        raw=self.pack([("scripts/entry.lua",b"return 1")])
        self.assertEqual(json.loads(base64.b64decode(raw))["files"],[])

    def test_blocks_traversal_code_outside_lua_and_protected_bootstrap(self):
        for name in ["res/../app.png","scripts/main.lua","scripts/bootstrap.lua","res/game.dex",
                     "lib/runtime.so","res/database/campaign.db","/res/a.png","res/a.apk"]:
            with self.subTest(name=name),self.assertRaises(ValueError):
                self.pack([(name,b"data")])
            self.stage.unlink(missing_ok=True)

    def test_monotonic_sequence_and_key(self):
        raw=self.pack([])
        with ZipFile(self.bundle,"w") as z:
            z.writestr("manifest",json.dumps({"payload":raw}))
        self.stage.unlink()
        with self.assertRaises(ValueError): self.pack([],1)
        self.key=base64.b64encode(b"other")
        with self.assertRaises(ValueError): self.pack([],2)


if __name__=="__main__":
    unittest.main()
