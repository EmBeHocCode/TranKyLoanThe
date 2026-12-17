-- No backfill: historic creation times are not observed recovery ticks.
CREATE TABLE IF NOT EXISTS execution_clock (
    character_id INTEGER PRIMARY KEY REFERENCES characters(id) ON DELETE CASCADE,
    last_tick INTEGER NOT NULL CHECK(typeof(last_tick)='integer' AND last_tick>0),
    config_revision TEXT NOT NULL CHECK(length(config_revision)=64 AND config_revision NOT GLOB '*[^0-9a-f]*')
);
