ALTER TABLE games ADD COLUMN is_favorite INTEGER NOT NULL DEFAULT 0 CHECK (is_favorite IN (0, 1));

-- The order of the drawer. SQLite cannot change a check later, so it already admits the hours played.
ALTER TABLE setting_defaults ADD COLUMN game_order TEXT NOT NULL DEFAULT 'last_played' CHECK (game_order IN ('last_played', 'name', 'play_time'));

ALTER TABLE settings ADD COLUMN game_order TEXT NOT NULL DEFAULT 'last_played' CHECK (game_order IN ('last_played', 'name', 'play_time'));
