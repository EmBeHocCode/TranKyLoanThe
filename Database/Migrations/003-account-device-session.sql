-- A device can renew only its own session. Revocation removes both hashes.
ALTER TABLE sessions ADD COLUMN device_hash TEXT CHECK(device_hash IS NULL OR length(device_hash)=64);
CREATE UNIQUE INDEX sessions_device ON sessions(device_hash) WHERE device_hash IS NOT NULL;
PRAGMA user_version = 3;
