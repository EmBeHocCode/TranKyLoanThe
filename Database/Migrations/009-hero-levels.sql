-- Additive to V4. Never delete audit entries when a hero leaves the roster.
CREATE TABLE IF NOT EXISTS hero_level_changes (
    character_id INTEGER NOT NULL,
    request_id TEXT NOT NULL,
    hero_id INTEGER NOT NULL CHECK(hero_id>0),
    template_id INTEGER NOT NULL CHECK(template_id>0),
    mode TEXT NOT NULL CHECK(mode IN ('single','auto')),
    old_level INTEGER NOT NULL CHECK(old_level>=1),
    new_level INTEGER NOT NULL CHECK(new_level>old_level),
    old_exp INTEGER NOT NULL CHECK(old_exp>=0),
    new_exp INTEGER NOT NULL CHECK(new_exp>old_exp),
    PRIMARY KEY(character_id,request_id),
    UNIQUE(character_id,hero_id,new_level),
    FOREIGN KEY(character_id,request_id) REFERENCES asset_receipts(character_id,request_id)
        ON DELETE CASCADE DEFERRABLE INITIALLY DEFERRED
) WITHOUT ROWID;
