CREATE TABLE IF NOT EXISTS catalog_revisions (
    id TEXT PRIMARY KEY, client_build TEXT NOT NULL, source_kind TEXT NOT NULL
);
CREATE TABLE IF NOT EXISTS starter_templates (
    revision_id TEXT NOT NULL REFERENCES catalog_revisions(id),
    template_id INTEGER NOT NULL CHECK(template_id>0),
    PRIMARY KEY(revision_id,template_id)
) WITHOUT ROWID;
CREATE TABLE IF NOT EXISTS feature_unlocks (
    revision_id TEXT NOT NULL REFERENCES catalog_revisions(id),
    node_id INTEGER NOT NULL CHECK(node_id>0),
    required_level INTEGER CHECK(required_level>=0),
    required_stage INTEGER CHECK(required_stage>=0),
    required_vip INTEGER CHECK(required_vip>=0),
    PRIMARY KEY(revision_id,node_id)
) WITHOUT ROWID;
CREATE TABLE IF NOT EXISTS active_config (
    feature TEXT PRIMARY KEY, revision_id TEXT NOT NULL REFERENCES catalog_revisions(id)
);
