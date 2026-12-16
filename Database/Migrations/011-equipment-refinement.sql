-- Independent of reinforcement. ArmItem.initBaseData uses zero for absent progress fields.
CREATE TABLE IF NOT EXISTS equipment_refinement (
    equipment_id INTEGER PRIMARY KEY REFERENCES equipment_instances(id) ON DELETE CASCADE,
    progress_level INTEGER NOT NULL CHECK(progress_level>=0),
    total_exp INTEGER NOT NULL CHECK(total_exp>0)
);
CREATE TABLE IF NOT EXISTS refinement_history (
    character_id INTEGER NOT NULL,
    request_id TEXT NOT NULL,
    equipment_id INTEGER NOT NULL CHECK(equipment_id>0),
    template_id INTEGER NOT NULL CHECK(template_id>0),
    steps INTEGER NOT NULL CHECK(steps IN (0,1,10)),
    old_level INTEGER NOT NULL CHECK(old_level>=0),
    new_level INTEGER NOT NULL CHECK(new_level>=old_level),
    old_exp INTEGER NOT NULL CHECK(old_exp>=0),
    new_exp INTEGER NOT NULL CHECK(new_exp>old_exp),
    PRIMARY KEY(character_id,request_id),
    UNIQUE(character_id,equipment_id,new_exp),
    FOREIGN KEY(character_id,request_id) REFERENCES asset_receipts(character_id,request_id)
        ON DELETE CASCADE DEFERRABLE INITIALLY DEFERRED
) WITHOUT ROWID;
