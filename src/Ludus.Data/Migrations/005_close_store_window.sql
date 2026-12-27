ALTER TABLE setting_defaults ADD COLUMN close_store_window INTEGER NOT NULL DEFAULT 1 CHECK (close_store_window IN (0, 1));

ALTER TABLE settings ADD COLUMN close_store_window INTEGER NOT NULL DEFAULT 1 CHECK (close_store_window IN (0, 1));
