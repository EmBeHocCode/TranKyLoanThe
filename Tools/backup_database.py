"""Back up the player, config and Phase 2 SQLite databases with SQLite's online API."""
import argparse
import hashlib
import json
import sqlite3
import shutil
import tempfile
from contextlib import closing
from pathlib import Path

parser = argparse.ArgumentParser(description=__doc__)
parser.add_argument('destination', type=Path)
parser.add_argument('databases', type=Path, nargs='*')
parser.add_argument('--restore', type=Path)
parser.add_argument('--deployment', type=Path)
args = parser.parse_args()

def sha(path):
    with path.open("rb") as stream:
        return hashlib.file_digest(stream,'sha256').hexdigest()


def restore(folder, deployment, output):
    if output.exists() or output.is_symlink() or output.name!="Runtime" or output.parent!=deployment.parent:
        raise ValueError("Restore requires an unused Runtime directory in this package.")
    manifest=json.loads((folder/"manifest.json").read_bytes())
    pair={"players.sqlite3":"Players","catalog.sqlite3":"Config"}
    if set(manifest)!=set(pair) | {"deployment_sha256"} or manifest["deployment_sha256"]!=sha(deployment):
        raise ValueError("Backup does not match this release.")
    expected=json.loads(deployment.read_bytes())
    with tempfile.TemporaryDirectory(prefix="restore-",dir=output.parent) as temp:
        staging=Path(temp)/"Runtime"
        staging.mkdir()
        for name,sub in pair.items():
            src=folder/name
            dest=staging/sub/name
            dest.parent.mkdir()
            if src.is_symlink() or not src.is_file():
                raise ValueError("Invalid backup file.")
            shutil.copyfile(src,dest)
            if dest.stat().st_size!=manifest[name]["bytes"] or sha(dest)!=manifest[name]["sha256"]:
                raise ValueError("Backup checksum mismatch: "+name)
            with closing(sqlite3.connect(dest.as_uri()+"?mode=ro&immutable=1",uri=True)) as db:
                if db.execute("PRAGMA integrity_check").fetchall()!=[("ok",)] or db.execute("PRAGMA foreign_key_check").fetchone():
                    raise ValueError("Invalid backup: "+name)
                if sub=="Players":
                    if db.execute("SELECT version FROM local_dev_schema WHERE id=1").fetchone()!=(expected["playerSchema"],):
                        raise ValueError("Incompatible player schema.")
                elif dict(db.execute("SELECT feature,revision_id FROM active_config"))!=expected["catalog"]:
                    raise ValueError("Incompatible catalog.")
        if output.exists():
            raise FileExistsError(output)
        staging.rename(output)
    print(output)


if args.restore:
    if args.databases or not args.deployment:
        parser.error("restore requires --deployment and no database arguments")
    restore(args.restore.resolve(strict=True),args.deployment.resolve(strict=True),args.destination.absolute())
    raise SystemExit()
if not args.databases:
    parser.error("provide database sources")
sources = [path.resolve(strict=True) for path in args.databases]
if len({path.name for path in sources}) != len(sources):
    raise ValueError('Backup source filenames must be distinct.')

out = args.destination.resolve()
out.mkdir(parents=True, exist_ok=False)
manifest = {}
if args.deployment:
    manifest["deployment_sha256"]=sha(args.deployment)
for source in sources:
    target = out / source.name
    with closing(sqlite3.connect(source.as_uri() + '?mode=ro', uri=True)) as original:
        with closing(sqlite3.connect(target)) as backup:
            original.backup(backup)
            backup.execute('PRAGMA journal_mode=DELETE')
            if backup.execute('PRAGMA integrity_check').fetchone() != ('ok',):
                raise RuntimeError(f'Integrity check failed for {source.name}.')
            if backup.execute('PRAGMA foreign_key_check').fetchone() is not None:
                raise RuntimeError(f'Foreign key check failed for {source.name}.')
    manifest[source.name] = {'sha256': sha(target), 'bytes': target.stat().st_size,
                             'integrity': 'ok', 'foreign_keys': 'ok'}
with (out / 'manifest.json').open('x', encoding='utf-8') as stream:
    json.dump(manifest, stream, indent=2)
    stream.write('\n')
print(out)
