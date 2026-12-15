-- Additive V4 module. Independent marker allows an existing V4 database to upgrade once.
CREATE TABLE IF NOT EXISTS asset_schema (
    id INTEGER PRIMARY KEY CHECK(id=1), version INTEGER NOT NULL CHECK(version=1)
);
CREATE TABLE IF NOT EXISTS equipment_instances (
    id INTEGER PRIMARY KEY,
    character_id INTEGER NOT NULL REFERENCES characters(id) ON DELETE CASCADE,
    template_id INTEGER NOT NULL CHECK(template_id>0),
    level INTEGER CHECK(level>=0),
    hero_id INTEGER,
    position INTEGER CHECK(position BETWEEN 1 AND 9),
    revision INTEGER NOT NULL DEFAULT 1 CHECK(revision>=1),
    CHECK((hero_id IS NULL) = (position IS NULL)),
    FOREIGN KEY(character_id,hero_id) REFERENCES hero_instances(character_id,id),
    UNIQUE(character_id,hero_id,position)
);
CREATE TABLE IF NOT EXISTS character_bag_limits (
    character_id INTEGER NOT NULL REFERENCES characters(id) ON DELETE CASCADE,
    bag TEXT NOT NULL CHECK(bag IN ('hero','equipment')),
    capacity INTEGER NOT NULL CHECK(capacity>=0),
    PRIMARY KEY(character_id,bag)
) WITHOUT ROWID;
CREATE TABLE IF NOT EXISTS asset_receipts (
    character_id INTEGER NOT NULL REFERENCES characters(id) ON DELETE CASCADE,
    request_id TEXT NOT NULL, fingerprint TEXT NOT NULL,
    operation TEXT NOT NULL, config_revision TEXT NOT NULL,
    result_json TEXT NOT NULL, created_at INTEGER NOT NULL,
    PRIMARY KEY(character_id,request_id)
) WITHOUT ROWID;
CREATE TABLE IF NOT EXISTS asset_changes (
    character_id INTEGER NOT NULL, request_id TEXT NOT NULL,
    kind TEXT NOT NULL CHECK(kind IN ('item','hero','equipment','frame')),
    template_id INTEGER NOT NULL CHECK(template_id>0),
    instance_id INTEGER NOT NULL CHECK(instance_id>=0),
    delta INTEGER NOT NULL CHECK(typeof(delta)='integer' AND delta<>0),
    FOREIGN KEY(character_id,request_id) REFERENCES asset_receipts(character_id,request_id) ON DELETE CASCADE
      DEFERRABLE INITIALLY DEFERRED,
    PRIMARY KEY(character_id,request_id,kind,template_id,instance_id)
) WITHOUT ROWID;
CREATE INDEX IF NOT EXISTS asset_history ON asset_receipts(character_id,created_at);
INSERT OR IGNORE INTO asset_schema VALUES(1,1);
