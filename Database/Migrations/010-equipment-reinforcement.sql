-- Additive V4. Retain the price and outcome even after an item leaves the bag.
CREATE TABLE IF NOT EXISTS equipment_reinforcements (
    character_id INTEGER NOT NULL,
    request_id TEXT NOT NULL,
    equipment_id INTEGER NOT NULL CHECK(equipment_id>0),
    template_id INTEGER NOT NULL CHECK(template_id>0),
    mode TEXT NOT NULL CHECK(mode IN ('single','multi')),
    old_level INTEGER NOT NULL CHECK(old_level>=0),
    new_level INTEGER NOT NULL CHECK(new_level>old_level),
    copper_spent INTEGER NOT NULL CHECK(copper_spent>0),
    copper_after INTEGER NOT NULL CHECK(copper_after>=0),
    PRIMARY KEY(character_id,request_id),
    UNIQUE(character_id,equipment_id,new_level),
    FOREIGN KEY(character_id,request_id) REFERENCES asset_receipts(character_id,request_id)
        ON DELETE CASCADE DEFERRABLE INITIALLY DEFERRED
) WITHOUT ROWID;
