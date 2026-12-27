-- One that the user made keeps its games; two with the same name could not be told apart.
UPDATE platforms SET name = name || ' (2)' WHERE name = 'Xbox' COLLATE NOCASE;

INSERT INTO platforms (code, name, is_enabled, is_built_in) VALUES ('xbox', 'Xbox', 1, 1);

-- The folder of the game when its store names it apart; the cover is also looked up by it.
ALTER TABLE games ADD COLUMN folder_name TEXT;
