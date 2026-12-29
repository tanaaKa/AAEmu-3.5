-- Contents of the eleven boxes that achievements give as rewards.
-- The server table database has no loot packs above 8000000, so these boxes could not be opened.
-- The amounts follow the description of the boxes in the client.
-- A pack that already has contents is left alone.
-- Applied once to Data/compact.server.table.sqlite3 by CompactDatabasePatcher.

-- Daru Contract Reward (item 8001173)
INSERT INTO loots (id,"group",item_id,drop_rate,min_amount,max_amount,loot_pack_id,grade_id,always_drop)
SELECT 800041900 + column1,0,column2,10000000,column3,column3,8000419,0,'t'
FROM (VALUES
    (1,29730,3),
    (2,23633,3),
    (3,32492,1)
)
WHERE NOT EXISTS (SELECT 1 FROM loots WHERE loot_pack_id = 8000419);

-- 9th Daru Contract Reward (item 8001174)
INSERT INTO loots (id,"group",item_id,drop_rate,min_amount,max_amount,loot_pack_id,grade_id,always_drop)
SELECT 800042000 + column1,0,column2,10000000,column3,column3,8000420,0,'t'
FROM (VALUES
    (1,29730,3),
    (2,23633,3),
    (3,32492,1),
    (4,37508,10)
)
WHERE NOT EXISTS (SELECT 1 FROM loots WHERE loot_pack_id = 8000420);

-- 10th Daru Contract Reward (item 8001175)
INSERT INTO loots (id,"group",item_id,drop_rate,min_amount,max_amount,loot_pack_id,grade_id,always_drop)
SELECT 800042100 + column1,0,column2,10000000,column3,column3,8000421,0,'t'
FROM (VALUES
    (1,29730,5),
    (2,23633,5),
    (3,32492,2),
    (4,8000156,2)
)
WHERE NOT EXISTS (SELECT 1 FROM loots WHERE loot_pack_id = 8000421);

-- 9th Ayanad Contract Reward Chest (item 8001176)
INSERT INTO loots (id,"group",item_id,drop_rate,min_amount,max_amount,loot_pack_id,grade_id,always_drop)
SELECT 800042200 + column1,0,column2,10000000,column3,column3,8000422,0,'t'
FROM (VALUES
    (1,29730,3),
    (2,23633,3),
    (3,32492,1),
    (4,37508,10)
)
WHERE NOT EXISTS (SELECT 1 FROM loots WHERE loot_pack_id = 8000422);

-- 10th Ayanad Contract Reward Chest (item 8001177)
INSERT INTO loots (id,"group",item_id,drop_rate,min_amount,max_amount,loot_pack_id,grade_id,always_drop)
SELECT 800042300 + column1,0,column2,10000000,column3,column3,8000423,0,'t'
FROM (VALUES
    (1,29730,5),
    (2,23633,5),
    (3,32492,2),
    (4,38908,1)
)
WHERE NOT EXISTS (SELECT 1 FROM loots WHERE loot_pack_id = 8000423);

-- 8th Dungeon Death Warrant Chest (item 8001178)
INSERT INTO loots (id,"group",item_id,drop_rate,min_amount,max_amount,loot_pack_id,grade_id,always_drop)
SELECT 800042400 + column1,0,column2,10000000,column3,column3,8000424,0,'t'
FROM (VALUES
    (1,38250,1),
    (2,39795,1)
)
WHERE NOT EXISTS (SELECT 1 FROM loots WHERE loot_pack_id = 8000424);

-- 9th Dungeon Death Warrant Chest (item 8001179)
INSERT INTO loots (id,"group",item_id,drop_rate,min_amount,max_amount,loot_pack_id,grade_id,always_drop)
SELECT 800042500 + column1,0,column2,10000000,column3,column3,8000425,0,'t'
FROM (VALUES
    (1,38250,1),
    (2,36606,1)
)
WHERE NOT EXISTS (SELECT 1 FROM loots WHERE loot_pack_id = 8000425);

-- 10th Dungeon Death Warrant Chest (item 8001180)
INSERT INTO loots (id,"group",item_id,drop_rate,min_amount,max_amount,loot_pack_id,grade_id,always_drop)
SELECT 800042600 + column1,0,column2,10000000,column3,column3,8000426,0,'t'
FROM (VALUES
    (1,38250,1),
    (2,36605,1)
)
WHERE NOT EXISTS (SELECT 1 FROM loots WHERE loot_pack_id = 8000426);

-- Archeum Spectrum Crate (item 8001740)
INSERT INTO loots (id,"group",item_id,drop_rate,min_amount,max_amount,loot_pack_id,grade_id,always_drop)
SELECT 800060700 + column1,0,column2,10000000,column3,column3,8000607,0,'t'
FROM (VALUES
    (1,16350,3),
    (2,16351,3),
    (3,16352,3),
    (4,8000156,1)
)
WHERE NOT EXISTS (SELECT 1 FROM loots WHERE loot_pack_id = 8000607);

-- Guild XP Chest (item 8001741)
INSERT INTO loots (id,"group",item_id,drop_rate,min_amount,max_amount,loot_pack_id,grade_id,always_drop)
SELECT 800060800 + column1,0,column2,10000000,column3,column3,8000608,0,'t'
FROM (VALUES
    (1,8001740,1),
    (2,8001743,1)
)
WHERE NOT EXISTS (SELECT 1 FROM loots WHERE loot_pack_id = 8000608);

-- Sunlight Archeum Chest (item 8001744)
INSERT INTO loots (id,"group",item_id,drop_rate,min_amount,max_amount,loot_pack_id,grade_id,always_drop)
SELECT 800060900 + column1,0,column2,10000000,column3,column3,8000609,0,'t'
FROM (VALUES
    (1,16350,3),
    (2,8000156,1)
)
WHERE NOT EXISTS (SELECT 1 FROM loots WHERE loot_pack_id = 8000609);
