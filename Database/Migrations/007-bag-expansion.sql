-- Only bags initialized from a reviewed policy have a known purchase count.
-- Existing explicit limits remain intact, with no inferred purchase history.
CREATE TABLE IF NOT EXISTS bag_progress (
    character_id INTEGER NOT NULL,
    bag TEXT NOT NULL CHECK(bag IN ('hero','equipment')),
    purchases INTEGER NOT NULL CHECK(purchases>=0),
    vip_level INTEGER NOT NULL CHECK(vip_level>=0),
    policy_revision TEXT NOT NULL,
    PRIMARY KEY(character_id,bag),
    FOREIGN KEY(character_id,bag) REFERENCES character_bag_limits(character_id,bag) ON DELETE CASCADE
) WITHOUT ROWID;
CREATE TABLE IF NOT EXISTS bag_expansions (
    character_id INTEGER NOT NULL, bag TEXT NOT NULL,
    purchase_number INTEGER NOT NULL CHECK(purchase_number>0),
    request_id TEXT NOT NULL,
    gold_spent INTEGER NOT NULL CHECK(gold_spent>=0),
    gold_after INTEGER NOT NULL CHECK(gold_after>=0),
    capacity_after INTEGER NOT NULL CHECK(capacity_after>0),
    PRIMARY KEY(character_id,bag,purchase_number),
    UNIQUE(character_id,request_id),
    FOREIGN KEY(character_id,bag) REFERENCES bag_progress(character_id,bag) ON DELETE CASCADE,
    FOREIGN KEY(character_id,request_id) REFERENCES asset_receipts(character_id,request_id)
        ON DELETE CASCADE DEFERRABLE INITIALLY DEFERRED
) WITHOUT ROWID;
