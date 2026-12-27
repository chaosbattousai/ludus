-- Null follows the mode of Windows.
ALTER TABLE setting_defaults ADD COLUMN theme TEXT CHECK (theme IN ('light', 'dark'));

ALTER TABLE settings ADD COLUMN theme TEXT CHECK (theme IN ('light', 'dark'));
