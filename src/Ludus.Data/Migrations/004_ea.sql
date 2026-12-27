-- One that the user made keeps its games; two with the same name could not be told apart.
UPDATE platforms SET name = name || ' (2)' WHERE name = 'EA' COLLATE NOCASE;

INSERT INTO platforms (code, name, is_enabled, is_built_in) VALUES ('ea', 'EA', 1, 1);
