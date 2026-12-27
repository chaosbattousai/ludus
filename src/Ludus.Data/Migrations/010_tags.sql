-- Without code it is one of the user. Without name the program names it, in the language in use.
CREATE TABLE tags (
    id INTEGER PRIMARY KEY AUTOINCREMENT,
    code TEXT UNIQUE,
    name TEXT NOT NULL DEFAULT '' COLLATE NOCASE,
    CHECK (code IS NOT NULL OR name <> '')
);

CREATE UNIQUE INDEX ux_tags_name ON tags (name) WHERE name <> '';

-- The tags of Steam that put each tag. Steam owns its ids, so they point to no table.
CREATE TABLE tag_steam_tags (
    tag_id INTEGER NOT NULL REFERENCES tags (id) ON DELETE CASCADE,
    steam_tag_id INTEGER NOT NULL,
    PRIMARY KEY (tag_id, steam_tag_id)
) WITHOUT ROWID;

-- The names that Steam gives to its tags, in each language asked for.
CREATE TABLE steam_tags (
    id INTEGER NOT NULL,
    language TEXT NOT NULL,
    name TEXT NOT NULL,
    PRIMARY KEY (language, id)
) WITHOUT ROWID;

-- Local time. The last answer of Steam about the tags of a game, even if it had none.
CREATE TABLE game_steam_requests (
    game_id INTEGER NOT NULL PRIMARY KEY REFERENCES games (id) ON DELETE CASCADE,
    asked_at TEXT NOT NULL
);

-- The most voted has the position 0.
CREATE TABLE game_steam_tags (
    game_id INTEGER NOT NULL REFERENCES games (id) ON DELETE CASCADE,
    steam_tag_id INTEGER NOT NULL,
    position INTEGER NOT NULL,
    PRIMARY KEY (game_id, steam_tag_id)
) WITHOUT ROWID;

-- What the user put or took off, which wins over what Steam says.
CREATE TABLE game_tag_decisions (
    game_id INTEGER NOT NULL REFERENCES games (id) ON DELETE CASCADE,
    tag_id INTEGER NOT NULL REFERENCES tags (id) ON DELETE CASCADE,
    is_on INTEGER NOT NULL CHECK (is_on IN (0, 1)),
    PRIMARY KEY (game_id, tag_id)
) WITHOUT ROWID;

CREATE INDEX ix_game_tag_decisions_tag_id ON game_tag_decisions (tag_id);

ALTER TABLE setting_defaults ADD COLUMN steam_tag_limit INTEGER NOT NULL DEFAULT 10 CHECK (steam_tag_limit BETWEEN 1 AND 20);

ALTER TABLE settings ADD COLUMN steam_tag_limit INTEGER NOT NULL DEFAULT 10 CHECK (steam_tag_limit BETWEEN 1 AND 20);

INSERT INTO tags (code) VALUES
    ('action'), ('adventure'), ('rpg'), ('strategy'), ('rts'), ('racing'), ('platformer'), ('shooter'), ('fighting'), ('puzzle'),
    ('horror'), ('survival'), ('sports'), ('simulation'), ('open_world'), ('stealth'), ('roguelike'), ('rhythm'), ('multiplayer'), ('coop');

WITH feeds (code, steam_tag_id) AS (VALUES
    ('action', 19),
    ('adventure', 21), ('adventure', 4106),
    ('rpg', 122), ('rpg', 4231), ('rpg', 4434), ('rpg', 4474), ('rpg', 10695), ('rpg', 17305), ('rpg', 21725),
    ('strategy', 9), ('strategy', 1741), ('strategy', 14139), ('strategy', 1670), ('strategy', 4364),
    ('rts', 1676), ('rts', 1723), ('rts', 3813),
    ('racing', 699), ('racing', 1644), ('racing', 4102), ('racing', 1100687),
    ('platformer', 1625), ('platformer', 5379), ('platformer', 5395), ('platformer', 3877), ('platformer', 5537),
    ('shooter', 1774), ('shooter', 1663), ('shooter', 3814), ('shooter', 4637),
    ('fighting', 1743), ('fighting', 4736), ('fighting', 6506), ('fighting', 4158), ('fighting', 4777),
    ('puzzle', 1664), ('puzzle', 5537),
    ('horror', 1667), ('horror', 1721), ('horror', 3978),
    ('survival', 1662), ('survival', 1100689), ('survival', 3978),
    ('sports', 701), ('sports', 1746), ('sports', 1254546), ('sports', 1254552), ('sports', 5914), ('sports', 7038),
    ('simulation', 599), ('simulation', 1100687), ('simulation', 35079), ('simulation', 10235),
    ('open_world', 1695),
    ('stealth', 1687),
    ('roguelike', 1716), ('roguelike', 3959), ('roguelike', 42804), ('roguelike', 1091588),
    ('rhythm', 1752),
    ('multiplayer', 3859), ('multiplayer', 7368), ('multiplayer', 128),
    ('coop', 1685), ('coop', 3841), ('coop', 3843), ('coop', 4508))
INSERT INTO tag_steam_tags (tag_id, steam_tag_id)
SELECT tags.id, feeds.steam_tag_id FROM feeds JOIN tags ON tags.code = feeds.code;
