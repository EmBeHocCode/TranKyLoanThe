ALTER TABLE characters ADD COLUMN rename_count INTEGER NOT NULL DEFAULT 0 CHECK(rename_count>=0);
CREATE TABLE character_renames (
    character_id INTEGER NOT NULL REFERENCES characters(id) ON DELETE CASCADE,
    from_revision INTEGER NOT NULL CHECK(from_revision>=1),
    new_name TEXT NOT NULL,
    gold_cost INTEGER NOT NULL CHECK(gold_cost>=0),
    gold_after INTEGER NOT NULL CHECK(gold_after>=0),
    rule_revision TEXT NOT NULL,
    created_at INTEGER NOT NULL,
    PRIMARY KEY(character_id,from_revision)
) WITHOUT ROWID;
UPDATE local_dev_schema SET version=3 WHERE id=1;
