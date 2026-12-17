-- A slot is never an ownership grant. A later acquisition must not revive an old placement.
CREATE TABLE IF NOT EXISTS bright_book_slots (
    character_id INTEGER NOT NULL,
    book_id INTEGER NOT NULL CHECK(book_id BETWEEN 1 AND 2147483647),
    slot_id INTEGER NOT NULL CHECK(slot_id BETWEEN 1 AND 2147483647),
    fashion_id INTEGER NOT NULL,
    source_kind TEXT NOT NULL, source_key TEXT NOT NULL, period_key TEXT NOT NULL,
    PRIMARY KEY(character_id,book_id,slot_id),
    UNIQUE(character_id,fashion_id),
    FOREIGN KEY(character_id,fashion_id,source_kind,source_key,period_key)
        REFERENCES wardrobe_grants(character_id,fashion_id,source_kind,source_key,period_key) ON DELETE CASCADE
) WITHOUT ROWID;
