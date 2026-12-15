CREATE TABLE IF NOT EXISTS local_dev_characters (
    uid INTEGER PRIMARY KEY,
    account_id TEXT NOT NULL UNIQUE REFERENCES players(id) ON DELETE CASCADE,
    name TEXT NOT NULL, name_key TEXT NOT NULL UNIQUE,
    template_id INTEGER NOT NULL CHECK(template_id IN (1,2)),
    created_at INTEGER NOT NULL,
    formation_slot INTEGER CHECK(formation_slot IS NULL OR formation_slot=1),
    revision INTEGER NOT NULL DEFAULT 1 CHECK(revision>=1)
);
ALTER TABLE local_dev_characters ADD COLUMN guide_id INTEGER NOT NULL DEFAULT 10601;
ALTER TABLE local_dev_characters ADD COLUMN level INTEGER NOT NULL DEFAULT 1;
ALTER TABLE local_dev_characters ADD COLUMN exp INTEGER NOT NULL DEFAULT 0;
ALTER TABLE local_dev_characters ADD COLUMN execution INTEGER NOT NULL DEFAULT 100;
ALTER TABLE local_dev_characters ADD COLUMN copper INTEGER NOT NULL DEFAULT 0;
ALTER TABLE local_dev_characters ADD COLUMN gold INTEGER NOT NULL DEFAULT 0;
