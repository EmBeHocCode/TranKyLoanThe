CREATE TABLE IF NOT EXISTS fragment_rules (
    revision_id TEXT NOT NULL REFERENCES catalog_revisions(id),
    source_id INTEGER NOT NULL CHECK(source_id>0),
    kind TEXT NOT NULL CHECK(kind IN ('hero','equipment','item')),
    target_id INTEGER NOT NULL CHECK(target_id>0),
    required INTEGER CHECK(required>0),
    prototype_id INTEGER CHECK(prototype_id>0),
    PRIMARY KEY(revision_id,source_id)
) WITHOUT ROWID;
CREATE TABLE IF NOT EXISTS formation_discharge (
    revision_id TEXT PRIMARY KEY REFERENCES catalog_revisions(id),
    min_level INTEGER NOT NULL CHECK(min_level>0)
) WITHOUT ROWID;
CREATE TABLE IF NOT EXISTS hero_level_rules (
    revision_id TEXT PRIMARY KEY REFERENCES catalog_revisions(id),
    rules_json TEXT NOT NULL CHECK(json_valid(rules_json))
) WITHOUT ROWID;
