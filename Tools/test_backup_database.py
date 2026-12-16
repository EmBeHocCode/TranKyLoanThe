"""Isolated SQLite package tests. No runtime or reference input."""
import json
import sqlite3
import shutil
import tempfile
import unittest
from unittest.mock import patch
from contextlib import closing
from pathlib import Path

import backup_database as backup


class StandalonePairTests(unittest.TestCase):
    def test_restore_checks_structure_even_with_valid_file_hashes(self):
        with tempfile.TemporaryDirectory() as temp:
            root=Path(temp)
            deployment=root/"deployment.json"
            pair=root/"pair"
            pair.mkdir()
            output=root/"Runtime"
            player=pair/"players.sqlite3"
            catalog=pair/"catalog.sqlite3"
            with closing(sqlite3.connect(player)) as db, db:
                db.executescript("""
                    PRAGMA user_version=2;
                    CREATE TABLE local_dev_schema(id INTEGER PRIMARY KEY,version INTEGER); INSERT INTO local_dev_schema VALUES(1,4);
                    CREATE TABLE asset_schema(id INTEGER PRIMARY KEY,version INTEGER); INSERT INTO asset_schema VALUES(1,1);
                    CREATE TABLE sample(id INTEGER PRIMARY KEY, label TEXT); CREATE INDEX idx_sample ON sample(label);
                """)
                digest=backup.player_schema_hash(db)
                self.assertEqual("93ad46d7ae39595f0e538cc113568a7ef8bfa5d9e67f9fd0b5f8d6ba9024a095",digest)
            with closing(sqlite3.connect(catalog)) as db, db:
                db.executescript("""
                    CREATE TABLE active_config(feature TEXT,revision_id TEXT);
                    CREATE TABLE rates(kind TEXT,fee INTEGER);
                    INSERT INTO rates VALUES('a',1),('a',1),('b',2);
                """)
            seed=root/"Database"/"catalog.sqlite3"
            seed.parent.mkdir()
            shutil.copyfile(catalog,seed)
            deployment.write_text(json.dumps(dict(playerSchema=4,accountSchema=2,assetSchema=1,
                playerSchemaSha256=digest,catalog={},files={"Database/catalog.sqlite3":backup.sha(seed).upper()})),encoding="utf8")

            def restore():
                manifest={"deployment_sha256":backup.sha(deployment)}
                for file in (player,catalog):
                    manifest[file.name]={"bytes":file.stat().st_size,"sha256":backup.sha(file)}
                (pair/"manifest.json").write_text(json.dumps(manifest),encoding="utf8")
                backup.restore(pair,deployment,output)

            for change,revert in [
                ("PRAGMA user_version=1","PRAGMA user_version=2"),
                ("UPDATE asset_schema SET version=9","UPDATE asset_schema SET version=1"),
                ("UPDATE local_dev_schema SET version=3","UPDATE local_dev_schema SET version=4"),
                ("CREATE INDEX extra ON sample(id)","DROP INDEX extra")]:
                with closing(sqlite3.connect(player)) as db, db:
                    db.execute(change)
                with self.assertRaisesRegex(ValueError,"Incompatible player schema"):
                    restore()
                self.assertFalse(output.exists())
                with closing(sqlite3.connect(player)) as db, db:
                    db.execute(revert)
            for change,reason in [
                ("UPDATE rates SET fee=5 WHERE kind='a'","catalog data"),
                ("UPDATE rates SET kind='b',fee=2 WHERE rowid=1","catalog data"),
                ("CREATE INDEX extra ON rates(kind)","catalog schema"),
                ("DELETE FROM rates WHERE rowid=1","catalog data")]:
                with closing(sqlite3.connect(catalog)) as db, db:
                    db.execute(change)
                with self.assertRaisesRegex(ValueError,reason):
                    restore()
                self.assertFalse(output.exists())
                with patch("sys.argv",["backup_database.py",str(root/"snapshot"),str(player),str(catalog),
                                       "--deployment",str(deployment)]):
                    with self.assertRaisesRegex(ValueError,reason):
                        backup.main()
                self.assertFalse((root/"snapshot").exists())
                self.assertFalse(list(root.glob("snapshot-*")))
                shutil.copyfile(seed,catalog)
            with closing(sqlite3.connect(catalog)) as db, db:
                db.executescript("DELETE FROM rates; INSERT INTO rates VALUES('b',2),('a',1),('a',1);")
            with seed.open("ab") as stream:
                stream.write(b"damaged")
            with self.assertRaisesRegex(ValueError,"seed checksum"):
                restore()
            self.assertFalse(output.exists())
            seed.write_bytes(seed.read_bytes()[:-7])
            with patch("sys.argv",["backup_database.py",str(root/"snapshot"),str(player),str(catalog),
                                   "--deployment",str(deployment)]):
                backup.main()
                with self.assertRaises(FileExistsError):
                    backup.main()
            self.assertTrue((root/"snapshot"/"manifest.json").is_file())
            restore()
            self.assertEqual(backup.sha(player),backup.sha(output/"Players"/player.name))
            self.assertEqual(backup.sha(catalog),backup.sha(output/"Config"/catalog.name))
            with self.assertRaisesRegex(ValueError,"unused Runtime"):
                restore()
