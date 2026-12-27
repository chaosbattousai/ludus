-- One that the user made keeps its games; two with the same name could not be told apart.
UPDATE platforms SET name = name || ' (2)' WHERE name = 'Ubisoft' COLLATE NOCASE;

INSERT INTO platforms (code, name, is_enabled, is_built_in) VALUES ('ubisoft', 'Ubisoft', 1, 1);
