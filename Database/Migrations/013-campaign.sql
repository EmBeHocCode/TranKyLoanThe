-- No backfill. Absence on legacy characters means unknown progress.
CREATE TABLE IF NOT EXISTS campaign_state (
    character_id INTEGER PRIMARY KEY REFERENCES characters(id),
    claimed_milestones INTEGER NOT NULL CHECK(claimed_milestones>=0),
    peak_force INTEGER CHECK(peak_force>=0),
    catalog_revision TEXT CHECK(length(catalog_revision)=64),
    CHECK(claimed_milestones=0 OR catalog_revision IS NOT NULL)
);
CREATE TABLE IF NOT EXISTS campaign_chapters (
    character_id INTEGER NOT NULL REFERENCES campaign_state(character_id),
    chapter_id INTEGER NOT NULL CHECK(chapter_id>0),
    passed INTEGER NOT NULL CHECK(passed>=0),
    PRIMARY KEY(character_id,chapter_id)
) WITHOUT ROWID;
CREATE TABLE IF NOT EXISTS campaign_attempts (
    character_id INTEGER NOT NULL,
    chapter_id INTEGER NOT NULL,
    stage_id INTEGER NOT NULL CHECK(stage_id>0),
    resets INTEGER NOT NULL CHECK(resets>=0),
    passes INTEGER NOT NULL CHECK(passes>=0),
    valid_until INTEGER NOT NULL CHECK(valid_until>0),
    PRIMARY KEY(character_id,stage_id),
    FOREIGN KEY(character_id,chapter_id) REFERENCES campaign_chapters(character_id,chapter_id)
) WITHOUT ROWID;
