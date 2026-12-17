-- A book operation can move an existing right only. A retry must match the
-- original actor, state, catalog and complete operation including source slot.
CREATE TABLE IF NOT EXISTS bright_book_changes (
    character_id INTEGER NOT NULL REFERENCES characters(id) ON DELETE CASCADE,
    from_revision INTEGER NOT NULL CHECK(from_revision>0),
    book_id INTEGER NOT NULL CHECK(book_id>0),
    slot_id INTEGER NOT NULL CHECK(slot_id>0),
    fashion_id INTEGER NOT NULL CHECK(fashion_id>=0),
    source_slot_id INTEGER NOT NULL CHECK(source_slot_id>=0 AND source_slot_id<>slot_id),
    catalog_revision TEXT NOT NULL CHECK(length(catalog_revision)=64),
    changed_at INTEGER NOT NULL,
    PRIMARY KEY(character_id,from_revision),
    CHECK(source_slot_id=0 OR fashion_id=0)
) WITHOUT ROWID;
