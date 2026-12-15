"""Back up the player, config and Phase 2 SQLite databases with SQLite's online API."""
import argparse
import hashlib
import json
import sqlite3
from contextlib import closing
from pathlib import Path

parser = argparse.ArgumentParser(description=__doc__)
parser.add_argument('destination', type=Path)
parser.add_argument('databases', type=Path, nargs='+')
args = parser.parse_args()

sources = [path.resolve(strict=True) for path in args.databases]
if len({path.name for path in sources}) != len(sources):
    raise ValueError('Backup source filenames must be distinct.')

out = args.destination.resolve()
out.mkdir(parents=True, exist_ok=False)
manifest = {}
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
    with target.open('rb') as stream:
        digest = hashlib.file_digest(stream, 'sha256').hexdigest()
    manifest[source.name] = {'sha256': digest, 'bytes': target.stat().st_size,
                             'integrity': 'ok', 'foreign_keys': 'ok'}
with (out / 'manifest.json').open('x', encoding='utf-8') as stream:
    json.dump(manifest, stream, indent=2)
    stream.write('\n')
print(out)
