-- A missing counter is unknown. Do not initialize free draws from the VIP cap.
CREATE TABLE IF NOT EXISTS recruitment_counters (
    character_id INTEGER NOT NULL REFERENCES characters(id) ON DELETE CASCADE,
    pool_id INTEGER NOT NULL CHECK(pool_id IN (1,2)),
    config_revision TEXT NOT NULL CHECK(length(config_revision)=64),
    used_free INTEGER NOT NULL CHECK(used_free BETWEEN 0 AND 2147483647),
    last_free INTEGER NOT NULL CHECK(last_free>=0),
    last_recovery INTEGER NOT NULL CHECK(last_recovery>=0),
    draw_count INTEGER NOT NULL CHECK(draw_count BETWEEN 0 AND 2147483647),
    revision INTEGER NOT NULL CHECK(revision>0),
    PRIMARY KEY(character_id,pool_id)
) STRICT, WITHOUT ROWID;
