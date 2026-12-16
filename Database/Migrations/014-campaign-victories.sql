-- Only settled victories. Never infer stars or balances from old pass counts.
CREATE TABLE IF NOT EXISTS campaign_victories (
    battle_id TEXT PRIMARY KEY CHECK(length(battle_id)=32),
    character_id INTEGER NOT NULL,
    chapter_id INTEGER NOT NULL,
    stage_id INTEGER NOT NULL CHECK(stage_id>0),
    report_hash TEXT NOT NULL CHECK(length(report_hash)=64),
    config_revision TEXT NOT NULL CHECK(length(config_revision)=64),
    owner_revision INTEGER NOT NULL CHECK(owner_revision>0),
    stars INTEGER NOT NULL CHECK(stars BETWEEN 1 AND 3),
    elite_bits INTEGER NOT NULL CHECK(elite_bits BETWEEN 0 AND 7),
    best_stars INTEGER NOT NULL CHECK(best_stars BETWEEN stars AND 3),
    best_bits INTEGER NOT NULL CHECK(best_bits BETWEEN 0 AND 7),
    spent INTEGER NOT NULL CHECK(spent>=0),
    execution_after INTEGER NOT NULL CHECK(execution_after>=0),
    remaining INTEGER NOT NULL CHECK(remaining>=0),
    settled_at INTEGER NOT NULL,
    UNIQUE(character_id,owner_revision),
    FOREIGN KEY(character_id,chapter_id) REFERENCES campaign_chapters(character_id,chapter_id),
    FOREIGN KEY(character_id,battle_id) REFERENCES asset_receipts(character_id,request_id)
        DEFERRABLE INITIALLY DEFERRED
) WITHOUT ROWID;
CREATE INDEX IF NOT EXISTS campaign_stage_history
    ON campaign_victories(character_id,stage_id,owner_revision DESC);
