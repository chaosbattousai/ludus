-- In seconds. Steam says the ones of its games, and Ludus counts the rest.
ALTER TABLE games ADD COLUMN play_seconds INTEGER NOT NULL DEFAULT 0 CHECK (play_seconds >= 0);

-- "Driving" is also in games of building and of trucks, and the ones of racing have "Racing".
DELETE FROM tag_steam_tags WHERE steam_tag_id = 1644 AND tag_id IN (SELECT id FROM tags WHERE code = 'racing');
