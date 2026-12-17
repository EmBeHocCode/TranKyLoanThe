CREATE TABLE IF NOT EXISTS protagonist_appearance_rules (
    revision_id TEXT PRIMARY KEY REFERENCES catalog_revisions(id),
    rules_json TEXT NOT NULL CHECK(json_valid(rules_json) AND json_type(rules_json)='array')
) WITHOUT ROWID;
CREATE TABLE IF NOT EXISTS item_sale_rules (
    revision_id TEXT PRIMARY KEY REFERENCES catalog_revisions(id),
    rules_json TEXT NOT NULL CHECK(json_valid(rules_json))
) WITHOUT ROWID;
CREATE TABLE IF NOT EXISTS direct_use_rules (
    revision_id TEXT PRIMARY KEY REFERENCES catalog_revisions(id),
    rules_json TEXT NOT NULL CHECK(json_valid(rules_json))
) WITHOUT ROWID;
CREATE TABLE IF NOT EXISTS growth_rules (
    revision_id TEXT PRIMARY KEY REFERENCES catalog_revisions(id),
    rules_json TEXT NOT NULL CHECK(json_valid(rules_json))
) WITHOUT ROWID;
CREATE TABLE IF NOT EXISTS bag_rules (
    revision_id TEXT PRIMARY KEY REFERENCES catalog_revisions(id),
    rules_json TEXT NOT NULL CHECK(json_valid(rules_json))
) WITHOUT ROWID;
CREATE TABLE IF NOT EXISTS fragment_rules (
    revision_id TEXT NOT NULL REFERENCES catalog_revisions(id),
    source_id INTEGER NOT NULL CHECK(source_id>0),
    kind TEXT NOT NULL CHECK(kind IN ('hero','equipment','item')),
    target_id INTEGER NOT NULL CHECK(target_id>0),
    required INTEGER CHECK(required>0),
    prototype_id INTEGER CHECK(prototype_id>0),
    PRIMARY KEY(revision_id,source_id)
) WITHOUT ROWID;
-- If a source does not specify a level, leave it unknown on the new instance.
CREATE TABLE IF NOT EXISTS fragment_equipment_levels (
    revision_id TEXT NOT NULL,
    source_id INTEGER NOT NULL,
    initial_level INTEGER NOT NULL CHECK(initial_level>=0),
    PRIMARY KEY(revision_id,source_id),
    FOREIGN KEY(revision_id,source_id) REFERENCES fragment_rules(revision_id,source_id)
) WITHOUT ROWID;
CREATE TABLE IF NOT EXISTS formation_discharge (
    revision_id TEXT PRIMARY KEY REFERENCES catalog_revisions(id),
    min_level INTEGER NOT NULL CHECK(min_level>0)
) WITHOUT ROWID;
CREATE TABLE IF NOT EXISTS attribute_rules (
    revision_id TEXT PRIMARY KEY REFERENCES catalog_revisions(id),
    rules_json TEXT NOT NULL CHECK(json_valid(rules_json))
) WITHOUT ROWID;
CREATE TABLE IF NOT EXISTS evolution_rules (
    revision_id TEXT PRIMARY KEY REFERENCES catalog_revisions(id),
    rules_json TEXT NOT NULL CHECK(json_valid(rules_json))
) WITHOUT ROWID;
CREATE TABLE IF NOT EXISTS refinement_rules (
    revision_id TEXT PRIMARY KEY REFERENCES catalog_revisions(id),
    rules_json TEXT NOT NULL CHECK(json_valid(rules_json))
) WITHOUT ROWID;
CREATE TABLE IF NOT EXISTS reinforcement_rules (
    revision_id TEXT PRIMARY KEY REFERENCES catalog_revisions(id),
    rules_json TEXT NOT NULL CHECK(json_valid(rules_json))
) WITHOUT ROWID;
CREATE TABLE IF NOT EXISTS recruitment_rules (
    revision_id TEXT PRIMARY KEY REFERENCES catalog_revisions(id),
    rules_json TEXT NOT NULL CHECK(json_valid(rules_json))
) WITHOUT ROWID;
CREATE TABLE IF NOT EXISTS hero_level_rules (
    revision_id TEXT PRIMARY KEY REFERENCES catalog_revisions(id),
    rules_json TEXT NOT NULL CHECK(json_valid(rules_json))
) WITHOUT ROWID;
CREATE TABLE IF NOT EXISTS equipment_rules (
    revision_id TEXT NOT NULL REFERENCES catalog_revisions(id),
    template_id INTEGER NOT NULL CHECK(template_id>0),
    arm_type INTEGER NOT NULL CHECK(arm_type BETWEEN 1 AND 4),
    equippable INTEGER NOT NULL CHECK(equippable IN (0,1)),
    PRIMARY KEY(revision_id,template_id)
) WITHOUT ROWID;
CREATE TABLE IF NOT EXISTS campaign_rules (
    revision_id TEXT PRIMARY KEY REFERENCES catalog_revisions(id),
    rules_json TEXT NOT NULL CHECK(json_valid(rules_json))
) WITHOUT ROWID;
CREATE TABLE IF NOT EXISTS campaign_sweep_rules (
    revision_id TEXT PRIMARY KEY REFERENCES catalog_revisions(id),
    campaign_revision TEXT NOT NULL REFERENCES campaign_rules(revision_id),
    ticket_id INTEGER CHECK(ticket_id>0)
) WITHOUT ROWID;
CREATE TABLE IF NOT EXISTS battle_skill_rules (
    revision_id TEXT PRIMARY KEY REFERENCES catalog_revisions(id),
    rules_json TEXT NOT NULL CHECK(json_valid(rules_json))
) WITHOUT ROWID;
CREATE TABLE IF NOT EXISTS campaign_opponents (
    revision_id TEXT NOT NULL REFERENCES catalog_revisions(id),
    campaign_revision TEXT NOT NULL REFERENCES campaign_rules(revision_id),
    stage_id INTEGER NOT NULL CHECK(stage_id>0),
    team_id INTEGER NOT NULL CHECK(team_id>0),
    members_json TEXT NOT NULL CHECK(json_valid(members_json)),
    PRIMARY KEY(revision_id,stage_id)
) WITHOUT ROWID;

CREATE TABLE IF NOT EXISTS wardrobe_rules (
    revision_id TEXT PRIMARY KEY REFERENCES catalog_revisions(id),
    rules_json TEXT NOT NULL CHECK(json_valid(rules_json))
) WITHOUT ROWID;

CREATE TABLE IF NOT EXISTS bright_book_rules (
    revision_id TEXT PRIMARY KEY REFERENCES catalog_revisions(id),
    wardrobe_revision TEXT NOT NULL REFERENCES wardrobe_rules(revision_id),
    rules_json TEXT NOT NULL CHECK(json_valid(rules_json))
) WITHOUT ROWID;

CREATE TABLE IF NOT EXISTS fashion_strength_rules (
    revision_id TEXT PRIMARY KEY REFERENCES catalog_revisions(id),
    wardrobe_revision TEXT NOT NULL REFERENCES wardrobe_rules(revision_id),
    rules_json TEXT NOT NULL CHECK(json_valid(rules_json))
) WITHOUT ROWID;
