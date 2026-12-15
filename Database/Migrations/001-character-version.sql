CREATE TABLE IF NOT EXISTS local_dev_schema (
    id INTEGER PRIMARY KEY CHECK(id = 1), version INTEGER NOT NULL
);
INSERT OR IGNORE INTO local_dev_schema(id, version) VALUES(1,0);
