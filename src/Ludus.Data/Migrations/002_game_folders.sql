ALTER TABLE games ADD COLUMN is_target_custom INTEGER NOT NULL DEFAULT 0 CHECK (is_target_custom IN (0, 1));

-- UTC. Last time the folder of the game was searched for its program.
ALTER TABLE games ADD COLUMN program_searched_at TEXT;

ALTER TABLE setting_defaults ADD COLUMN mark_adult INTEGER NOT NULL DEFAULT 1 CHECK (mark_adult IN (0, 1));

ALTER TABLE settings ADD COLUMN mark_adult INTEGER NOT NULL DEFAULT 1 CHECK (mark_adult IN (0, 1));

-- Programs whose file name contains one of these never start a game.
CREATE TABLE excluded_programs (
    id INTEGER PRIMARY KEY AUTOINCREMENT,
    text TEXT NOT NULL COLLATE NOCASE UNIQUE
);

INSERT INTO excluded_programs (text) VALUES
    ('unins'), ('setup'), ('install'), ('redist'), ('dotnet'), ('windowsdesktop'), ('directx'), ('crashreport'), ('crashhandler'),
    ('easyanticheat'), ('beservice'), ('cleanup'), ('touchup'), ('unarc'), ('launchhelper'), ('prereq'), ('physx');
