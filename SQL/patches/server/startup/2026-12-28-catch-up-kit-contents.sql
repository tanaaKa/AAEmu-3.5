-- Contents of the Catch Up Items Kit (item 9000066) and of the three armor sets inside it.
-- The server table database has no loot packs above 8000000, so these boxes were used up and gave nothing.
-- The amounts follow the description of the kit in the client.
-- A pack that already has contents is left alone.
-- Applied once to Data/compact.server.table.sqlite3 by CompactDatabasePatcher.

-- Soulforged Plate Set
INSERT INTO loots (id,"group",item_id,drop_rate,min_amount,max_amount,loot_pack_id,grade_id,always_drop)
SELECT 900002400 + column1,0,column2,10000000,column3,column3,9000024,0,'t'
FROM (VALUES
    (1,38100,1),
    (2,38101,1),
    (3,38102,1),
    (4,38103,1),
    (5,38104,1)
)
WHERE NOT EXISTS (SELECT 1 FROM loots WHERE loot_pack_id = 9000024);

-- Soulforged Leather Set
INSERT INTO loots (id,"group",item_id,drop_rate,min_amount,max_amount,loot_pack_id,grade_id,always_drop)
SELECT 900002500 + column1,0,column2,10000000,column3,column3,9000025,0,'t'
FROM (VALUES
    (1,38105,1),
    (2,38106,1),
    (3,38107,1),
    (4,38108,1),
    (5,38109,1)
)
WHERE NOT EXISTS (SELECT 1 FROM loots WHERE loot_pack_id = 9000025);

-- Soulforged Cloth Set
INSERT INTO loots (id,"group",item_id,drop_rate,min_amount,max_amount,loot_pack_id,grade_id,always_drop)
SELECT 900002600 + column1,0,column2,10000000,column3,column3,9000026,0,'t'
FROM (VALUES
    (1,38110,1),
    (2,38111,1),
    (3,38112,1),
    (4,38113,1),
    (5,38114,1)
)
WHERE NOT EXISTS (SELECT 1 FROM loots WHERE loot_pack_id = 9000026);

-- Catch Up Items Kit
INSERT INTO loots (id,"group",item_id,drop_rate,min_amount,max_amount,loot_pack_id,grade_id,always_drop)
SELECT 900002700 + column1,0,column2,10000000,column3,column3,9000027,0,'t'
FROM (VALUES
    (1,9000062,3),
    (2,9000069,1),
    (3,9000063,1),
    (4,9000064,1),
    (5,9000065,1),
    (6,32492,6),
    (7,8001895,5),
    (8,29730,100),
    (9,34355,10),
    (10,8000221,30),
    (11,9000058,1),
    (12,9000059,1),
    (13,9000060,1),
    (14,9000061,1),
    (15,9000067,10),
    (16,9000068,10)
)
WHERE NOT EXISTS (SELECT 1 FROM loots WHERE loot_pack_id = 9000027);
