CREATE TABLE players (
    id TEXT PRIMARY KEY,
    username TEXT NOT NULL COLLATE NOCASE UNIQUE,
    password_hash TEXT NOT NULL,
    coins INTEGER NOT NULL DEFAULT 0 CHECK (coins >= 0),
    lineup TEXT NOT NULL,
    created_at INTEGER NOT NULL
);
CREATE TABLE sessions (
    token_hash TEXT PRIMARY KEY,
    player_id TEXT NOT NULL REFERENCES players(id) ON DELETE CASCADE,
    expires_at INTEGER NOT NULL
);
CREATE INDEX sessions_expiry ON sessions(expires_at);
CREATE TABLE rooms (
    id TEXT PRIMARY KEY,
    invite_code TEXT NOT NULL UNIQUE,
    host_id TEXT NOT NULL REFERENCES players(id),
    guest_id TEXT REFERENCES players(id),
    host_lineup TEXT NOT NULL,
    guest_lineup TEXT,
    replay TEXT,
    host_reward INTEGER,
    guest_reward INTEGER,
    created_at INTEGER NOT NULL,
    finished_at INTEGER,
    CHECK (guest_id IS NULL OR guest_id <> host_id)
);
CREATE TABLE rewards (
    room_id TEXT NOT NULL REFERENCES rooms(id),
    player_id TEXT NOT NULL REFERENCES players(id),
    coins INTEGER NOT NULL CHECK (coins > 0),
    PRIMARY KEY (room_id, player_id)
);
