CREATE TABLE IF NOT EXISTS main_formation_slot_rules (
    revision_id TEXT NOT NULL REFERENCES catalog_revisions(id),
    slot INTEGER NOT NULL CHECK(slot>0),
    min_level INTEGER NOT NULL CHECK(min_level>0),
    PRIMARY KEY(revision_id,slot)
) WITHOUT ROWID;
CREATE TABLE IF NOT EXISTS battle_position_rules (
    revision_id TEXT NOT NULL REFERENCES catalog_revisions(id),
    position INTEGER NOT NULL CHECK(position IN (2,3,5,6,8,9)),
    min_level INTEGER NOT NULL CHECK(min_level>0),
    PRIMARY KEY(revision_id,position)
) WITHOUT ROWID;
