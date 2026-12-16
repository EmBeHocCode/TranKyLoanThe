-- Additive to V4. Keep the pre-change identifiers even after a material hero is consumed.
CREATE TABLE IF NOT EXISTS hero_evolutions (
    character_id INTEGER NOT NULL,
    request_id TEXT NOT NULL,
    hero_id INTEGER NOT NULL CHECK(hero_id>0),
    old_template INTEGER NOT NULL CHECK(old_template>0),
    new_template INTEGER NOT NULL CHECK(new_template>0),
    new_step INTEGER NOT NULL CHECK(new_step>0),
    rule_id INTEGER NOT NULL CHECK(rule_id>0),
    copper_spent INTEGER NOT NULL CHECK(copper_spent>=0),
    copper_after INTEGER NOT NULL CHECK(copper_after>=0),
    PRIMARY KEY(character_id,request_id),
    UNIQUE(character_id,hero_id,new_step),
    FOREIGN KEY(character_id,request_id) REFERENCES asset_receipts(character_id,request_id)
        ON DELETE CASCADE DEFERRABLE INITIALLY DEFERRED
) WITHOUT ROWID;
-- An old composition receipt must never identify a newly issued hero.
CREATE INDEX IF NOT EXISTS consumed_hero_ids ON asset_changes(instance_id)
    WHERE kind='hero' AND delta<0;
