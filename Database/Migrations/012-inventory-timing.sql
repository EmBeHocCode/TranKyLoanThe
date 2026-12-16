-- Permanent stacks have no known acquisition time. Never backdate them.
CREATE TABLE IF NOT EXISTS inventory_lots (
    id INTEGER PRIMARY KEY AUTOINCREMENT,
    character_id INTEGER NOT NULL, item_template_id INTEGER NOT NULL CHECK(item_template_id>0),
    quantity INTEGER NOT NULL CHECK(typeof(quantity)='integer' AND quantity>=0),
    acquired_at INTEGER NOT NULL CHECK(acquired_at>0),
    expires_at INTEGER CHECK(expires_at>=acquired_at),
    source_kind TEXT NOT NULL, source_key TEXT NOT NULL, period_key TEXT NOT NULL,
    FOREIGN KEY(character_id,source_kind,source_key,period_key)
        REFERENCES reward_grants(character_id,source_kind,source_key,period_key) ON DELETE CASCADE,
    UNIQUE(character_id,item_template_id,source_kind,source_key,period_key)
);
CREATE TABLE IF NOT EXISTS item_daily_uses (
    character_id INTEGER NOT NULL, request_id TEXT NOT NULL,
    item_template_id INTEGER NOT NULL CHECK(item_template_id>0), game_day INTEGER NOT NULL,
    PRIMARY KEY(character_id,request_id),
    FOREIGN KEY(character_id,request_id) REFERENCES asset_receipts(character_id,request_id)
        ON DELETE CASCADE DEFERRABLE INITIALLY DEFERRED
) WITHOUT ROWID;
CREATE INDEX IF NOT EXISTS item_uses_by_day ON item_daily_uses(character_id,game_day,item_template_id);
