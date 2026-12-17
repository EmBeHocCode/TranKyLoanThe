-- A built-in outfit comes from the protagonist template. Only earned rights live here.
-- Keep the granting receipt even after expiration. Selection is bound to a grant,
-- so a later acquisition cannot silently restore an expired selection.
CREATE TABLE IF NOT EXISTS wardrobe_grants (
    character_id INTEGER NOT NULL,
    fashion_id INTEGER NOT NULL CHECK(fashion_id BETWEEN 1 AND 2147483647),
    source_kind TEXT NOT NULL, source_key TEXT NOT NULL, period_key TEXT NOT NULL,
    catalog_revision TEXT NOT NULL CHECK(length(catalog_revision)=64),
    acquired_at INTEGER NOT NULL CHECK(acquired_at>=0),
    expires_at INTEGER CHECK(expires_at>acquired_at),
    level INTEGER NOT NULL DEFAULT 1 CHECK(level>=1),
    equipped_visual INTEGER NOT NULL DEFAULT 0 CHECK(equipped_visual IN (0,1)),
    equipped_attribute INTEGER NOT NULL DEFAULT 0 CHECK(equipped_attribute IN (0,1)),
    PRIMARY KEY(character_id,fashion_id,source_kind,source_key,period_key),
    FOREIGN KEY(character_id,source_kind,source_key,period_key)
        REFERENCES reward_grants(character_id,source_kind,source_key,period_key) ON DELETE CASCADE
) WITHOUT ROWID;
CREATE UNIQUE INDEX IF NOT EXISTS wardrobe_visual ON wardrobe_grants(character_id) WHERE equipped_visual=1;
CREATE UNIQUE INDEX IF NOT EXISTS wardrobe_attribute ON wardrobe_grants(character_id) WHERE equipped_attribute=1;
CREATE INDEX IF NOT EXISTS wardrobe_expiry ON wardrobe_grants(character_id,expires_at);

CREATE TABLE IF NOT EXISTS wardrobe_selections (
    character_id INTEGER NOT NULL REFERENCES characters(id) ON DELETE CASCADE,
    from_revision INTEGER NOT NULL CHECK(from_revision>0),
    slot TEXT NOT NULL CHECK(slot IN ('visual','attribute')),
    fashion_id INTEGER NOT NULL CHECK(fashion_id BETWEEN 1 AND 2147483647),
    catalog_revision TEXT NOT NULL CHECK(length(catalog_revision)=64),
    selected_at INTEGER NOT NULL CHECK(selected_at>=0),
    PRIMARY KEY(character_id,from_revision)
) WITHOUT ROWID;
