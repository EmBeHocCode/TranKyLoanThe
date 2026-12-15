CREATE TABLE characters (
    id INTEGER PRIMARY KEY,
    account_id TEXT NOT NULL UNIQUE REFERENCES players(id) ON DELETE CASCADE,
    name TEXT NOT NULL, name_key TEXT NOT NULL UNIQUE,
    template_id INTEGER NOT NULL CHECK(template_id>0),
    created_at INTEGER NOT NULL,
    revision INTEGER NOT NULL DEFAULT 1 CHECK(revision>=1),
    guide_id INTEGER NOT NULL, level INTEGER NOT NULL CHECK(level>=1),
    exp INTEGER NOT NULL CHECK(exp>=0)
);
CREATE TABLE wallet_balances (
    character_id INTEGER NOT NULL REFERENCES characters(id) ON DELETE CASCADE,
    currency_id TEXT NOT NULL,
    balance INTEGER NOT NULL CHECK(typeof(balance)='integer' AND balance>=0),
    PRIMARY KEY(character_id, currency_id)
) WITHOUT ROWID;
CREATE TABLE inventory_stacks (
    character_id INTEGER NOT NULL REFERENCES characters(id) ON DELETE CASCADE,
    item_template_id INTEGER NOT NULL CHECK(item_template_id>0),
    quantity INTEGER NOT NULL CHECK(typeof(quantity)='integer' AND quantity>0),
    PRIMARY KEY(character_id,item_template_id)
) WITHOUT ROWID;
CREATE TABLE hero_instances (
    id INTEGER PRIMARY KEY,
    character_id INTEGER NOT NULL REFERENCES characters(id) ON DELETE CASCADE,
    template_id INTEGER NOT NULL CHECK(template_id>0),
    prototype_id INTEGER NOT NULL CHECK(prototype_id>0),
    is_main INTEGER NOT NULL CHECK(is_main IN (0,1)),
    level INTEGER NOT NULL DEFAULT 1 CHECK(level>=1),
    exp INTEGER NOT NULL DEFAULT 0 CHECK(exp>=0),
    evolve_step INTEGER NOT NULL DEFAULT 0 CHECK(evolve_step>=0),
    star INTEGER NOT NULL DEFAULT 0 CHECK(star>=0),
    revision INTEGER NOT NULL DEFAULT 1 CHECK(revision>=1),
    UNIQUE(character_id,id)
);
CREATE UNIQUE INDEX hero_main_per_character ON hero_instances(character_id) WHERE is_main=1;
CREATE TABLE formation_slots (
    character_id INTEGER NOT NULL REFERENCES characters(id) ON DELETE CASCADE,
    mode TEXT NOT NULL, slot INTEGER NOT NULL CHECK(slot>0),
    hero_instance_id INTEGER NOT NULL,
    FOREIGN KEY(character_id,hero_instance_id)
        REFERENCES hero_instances(character_id,id) ON DELETE CASCADE,
    PRIMARY KEY(character_id,mode,slot),
    UNIQUE(character_id,mode,hero_instance_id)
) WITHOUT ROWID;
CREATE TABLE reward_grants (
    character_id INTEGER NOT NULL REFERENCES characters(id) ON DELETE CASCADE,
    source_kind TEXT NOT NULL, source_key TEXT NOT NULL, period_key TEXT NOT NULL,
    payload_hash TEXT NOT NULL, created_at INTEGER NOT NULL,
    PRIMARY KEY(character_id,source_kind,source_key,period_key)
) WITHOUT ROWID;
CREATE TABLE economy_entries (
    id INTEGER PRIMARY KEY,
    character_id INTEGER NOT NULL, source_kind TEXT NOT NULL,
    source_key TEXT NOT NULL, period_key TEXT NOT NULL,
    asset_type TEXT NOT NULL CHECK(asset_type IN ('currency','item')),
    asset_id TEXT NOT NULL, delta INTEGER NOT NULL CHECK(delta>0),
    result_balance INTEGER NOT NULL CHECK(result_balance>=delta),
    FOREIGN KEY(character_id,source_kind,source_key,period_key)
        REFERENCES reward_grants(character_id,source_kind,source_key,period_key) ON DELETE CASCADE
);
CREATE INDEX economy_by_character ON economy_entries(character_id,id);

INSERT INTO characters(id,account_id,name,name_key,template_id,created_at,revision,guide_id,level,exp)
SELECT uid,account_id,name,name_key,template_id,created_at,revision,guide_id,level,exp
FROM local_dev_characters;
INSERT INTO hero_instances(character_id,template_id,prototype_id,is_main,level,exp)
SELECT uid,template_id,template_id,1,level,exp FROM local_dev_characters ORDER BY uid;
INSERT INTO formation_slots(character_id,mode,slot,hero_instance_id)
SELECT c.uid,'main',c.formation_slot,h.id FROM local_dev_characters c
JOIN hero_instances h ON h.character_id=c.uid AND h.is_main=1
WHERE c.formation_slot IS NOT NULL;
INSERT INTO wallet_balances(character_id,currency_id,balance)
SELECT uid,'execution',execution FROM local_dev_characters
UNION ALL SELECT uid,'copper',copper FROM local_dev_characters
UNION ALL SELECT uid,'gold',gold FROM local_dev_characters;
ALTER TABLE local_dev_characters RENAME TO legacy_phase2_characters;
UPDATE local_dev_schema SET version=2 WHERE id=1;
