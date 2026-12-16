-- Only internally simulated victories have a replay. A missing record is
-- expected for old receipts and cannot be reconstructed from a star count.
CREATE TABLE IF NOT EXISTS campaign_replays (
    battle_id TEXT PRIMARY KEY REFERENCES campaign_victories(battle_id),
    recording BLOB NOT NULL CHECK(typeof(recording)='blob' AND length(recording)>0),
    boundary BLOB NOT NULL CHECK(typeof(boundary)='blob' AND length(boundary)>0)
) WITHOUT ROWID;
