-- Local time. The seconds leave out the time that the computer slept.
CREATE TABLE play_sessions (
    id INTEGER PRIMARY KEY AUTOINCREMENT,
    game_id INTEGER NOT NULL REFERENCES games (id) ON DELETE CASCADE,
    started_at TEXT NOT NULL,
    ended_at TEXT NOT NULL,
    seconds INTEGER NOT NULL CHECK (seconds > 0)
);

CREATE INDEX ix_play_sessions_started_at ON play_sessions (started_at);
CREATE INDEX ix_play_sessions_game_id ON play_sessions (game_id);

-- How long the summary stays when a game ends; 0 for none.
ALTER TABLE setting_defaults ADD COLUMN summary_seconds INTEGER NOT NULL DEFAULT 15 CHECK (summary_seconds BETWEEN 0 AND 60);
ALTER TABLE settings ADD COLUMN summary_seconds INTEGER NOT NULL DEFAULT 15 CHECK (summary_seconds BETWEEN 0 AND 60);

ALTER TABLE setting_defaults ADD COLUMN check_updates INTEGER NOT NULL DEFAULT 1 CHECK (check_updates IN (0, 1));
ALTER TABLE settings ADD COLUMN check_updates INTEGER NOT NULL DEFAULT 1 CHECK (check_updates IN (0, 1));
