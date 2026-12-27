CREATE TABLE schema_versions (
    name TEXT NOT NULL PRIMARY KEY,
    applied_at TEXT NOT NULL
);

CREATE TABLE platforms (
    id INTEGER PRIMARY KEY AUTOINCREMENT,
    code TEXT NOT NULL UNIQUE,
    name TEXT NOT NULL,
    is_enabled INTEGER NOT NULL CHECK (is_enabled IN (0, 1)),
    is_built_in INTEGER NOT NULL CHECK (is_built_in IN (0, 1))
);

CREATE TABLE library_folders (
    id INTEGER PRIMARY KEY AUTOINCREMENT,
    platform_id INTEGER NOT NULL REFERENCES platforms (id) ON DELETE RESTRICT,
    path TEXT NOT NULL COLLATE NOCASE UNIQUE,
    is_enabled INTEGER NOT NULL CHECK (is_enabled IN (0, 1)),
    is_detected INTEGER NOT NULL CHECK (is_detected IN (0, 1))
);

CREATE INDEX ix_library_folders_platform_id ON library_folders (platform_id);

CREATE TABLE games (
    id INTEGER PRIMARY KEY AUTOINCREMENT,
    platform_id INTEGER NOT NULL REFERENCES platforms (id) ON DELETE RESTRICT,
    library_folder_id INTEGER REFERENCES library_folders (id) ON DELETE SET NULL,
    external_id TEXT,
    name TEXT NOT NULL,
    is_name_custom INTEGER NOT NULL CHECK (is_name_custom IN (0, 1)),
    launch_target TEXT NOT NULL,
    launch_arguments TEXT,
    cover_file TEXT,
    is_cover_custom INTEGER NOT NULL CHECK (is_cover_custom IN (0, 1)),
    store_attempted_at TEXT,
    last_played_at TEXT,
    is_installed INTEGER NOT NULL CHECK (is_installed IN (0, 1)),
    is_hidden INTEGER NOT NULL CHECK (is_hidden IN (0, 1)),
    is_nsfw INTEGER NOT NULL CHECK (is_nsfw IN (0, 1)),
    is_nsfw_decided INTEGER NOT NULL CHECK (is_nsfw_decided IN (0, 1)),
    is_detected INTEGER NOT NULL CHECK (is_detected IN (0, 1)),
    -- Games added by hand have no external id, and SQLite allows any number of nulls here.
    UNIQUE (platform_id, external_id)
);

CREATE INDEX ix_games_library_folder_id ON games (library_folder_id);

CREATE TABLE meters (
    id INTEGER PRIMARY KEY AUTOINCREMENT,
    code TEXT NOT NULL UNIQUE,
    is_enabled INTEGER NOT NULL CHECK (is_enabled IN (0, 1)),
    position INTEGER NOT NULL
);

-- Holds the single row that "restore defaults" copies into settings.
CREATE TABLE setting_defaults (
    id INTEGER NOT NULL PRIMARY KEY CHECK (id = 1),
    monitor_id TEXT,
    columns INTEGER NOT NULL,
    meter_interval_seconds INTEGER NOT NULL,
    start_with_windows INTEGER NOT NULL CHECK (start_with_windows IN (0, 1)),
    max_pin_attempts INTEGER NOT NULL,
    pin_wait_seconds INTEGER NOT NULL
);

CREATE TABLE settings (
    id INTEGER NOT NULL PRIMARY KEY CHECK (id = 1),
    monitor_id TEXT,
    columns INTEGER NOT NULL,
    meter_interval_seconds INTEGER NOT NULL,
    start_with_windows INTEGER NOT NULL CHECK (start_with_windows IN (0, 1)),
    max_pin_attempts INTEGER NOT NULL,
    pin_wait_seconds INTEGER NOT NULL
);

-- One row while there is a PIN, none otherwise. locked_until is UTC.
CREATE TABLE nsfw_lock (
    id INTEGER NOT NULL PRIMARY KEY CHECK (id = 1),
    hash BLOB NOT NULL,
    salt BLOB NOT NULL,
    iterations INTEGER NOT NULL,
    failed_attempts INTEGER NOT NULL,
    locked_until TEXT
);

INSERT INTO platforms (code, name, is_enabled, is_built_in) VALUES
    ('steam', 'Steam', 1, 1),
    ('none', 'Sin plataforma', 1, 1);

INSERT INTO meters (code, is_enabled, position) VALUES ('cpu', 1, 1), ('gpu', 1, 2), ('ram', 1, 3), ('fps', 1, 4);

INSERT INTO setting_defaults VALUES (1, NULL, 3, 2, 0, 5, 60);

INSERT INTO settings SELECT * FROM setting_defaults;
