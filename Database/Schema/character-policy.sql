CREATE TABLE IF NOT EXISTS character_rename_prices (
    revision_id TEXT NOT NULL REFERENCES catalog_revisions(id),
    attempts_before INTEGER NOT NULL CHECK(attempts_before>0),
    gold_cost INTEGER NOT NULL CHECK(gold_cost>=0),
    PRIMARY KEY(revision_id,attempts_before)
) WITHOUT ROWID;
