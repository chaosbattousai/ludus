-- Null follows the language of Windows.
ALTER TABLE setting_defaults ADD COLUMN language TEXT;

ALTER TABLE settings ADD COLUMN language TEXT;

-- The program names it in the language in use, unless the user renamed it.
UPDATE platforms SET name = '' WHERE code = 'none' AND name = 'Sin plataforma';
