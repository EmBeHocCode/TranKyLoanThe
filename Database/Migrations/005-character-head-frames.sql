-- Entitlements are server-owned. Selecting frame zero clears the current selection.
CREATE TABLE character_head_frames (
    character_id INTEGER NOT NULL REFERENCES characters(id) ON DELETE CASCADE,
    frame_id INTEGER NOT NULL CHECK(frame_id BETWEEN 1 AND 2147483647),
    equipped INTEGER NOT NULL DEFAULT 0 CHECK(equipped IN (0,1)),
    PRIMARY KEY(character_id,frame_id)
) WITHOUT ROWID;
CREATE UNIQUE INDEX character_head_frame_equipped ON character_head_frames(character_id) WHERE equipped=1;
UPDATE local_dev_schema SET version=4 WHERE id=1;
