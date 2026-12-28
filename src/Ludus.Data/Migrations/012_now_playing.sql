ALTER TABLE settings ADD COLUMN now_playing_compact INTEGER NOT NULL DEFAULT 0 CHECK (now_playing_compact IN (0, 1));
ALTER TABLE setting_defaults ADD COLUMN now_playing_compact INTEGER NOT NULL DEFAULT 0 CHECK (now_playing_compact IN (0, 1));
