-- New characters bound to a known campaign only. Never infer old daily state.
CREATE TABLE IF NOT EXISTS campaign_daily_windows (
    character_id INTEGER PRIMARY KEY REFERENCES campaign_state(character_id),
    valid_until INTEGER NOT NULL CHECK(typeof(valid_until)='integer' AND valid_until>0 AND valid_until%86400=57600)
);
