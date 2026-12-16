-- Static templates only. The player database retains instance ownership.
CREATE TABLE IF NOT EXISTS content_templates (
    revision_id TEXT NOT NULL REFERENCES catalog_revisions(id),
    kind TEXT NOT NULL CHECK(kind IN ('item','hero','equipment')),
    template_id INTEGER NOT NULL CHECK(template_id>0),
    resource_key TEXT NOT NULL,
    definition_json TEXT NOT NULL CHECK(json_valid(definition_json)),
    PRIMARY KEY(revision_id,kind,template_id),
    UNIQUE(revision_id,resource_key)
) WITHOUT ROWID;
