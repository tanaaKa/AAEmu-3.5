-- Contents of the four kits the Adventurer's Guide gives as rewards.
-- The server table database has no loot packs above 8000000, so these boxes would give nothing.
-- The amounts follow the description of the kits in the client.
-- A pack that already has contents is left alone.
-- Applied once to Data/compact.server.table.sqlite3 by CompactDatabasePatcher.

-- Grand Adventurer's Kit (item 9001458)
INSERT INTO loots (id,"group",item_id,drop_rate,min_amount,max_amount,loot_pack_id,grade_id,always_drop)
SELECT 900084500 + column1,0,column2,10000000,column3,column3,9000845,column4,'t'
FROM (VALUES
    (1,8001964,5,0),
    (2,8001120,50,0),
    (3,9001477,1,0),
    (4,39079,4,6),
    (5,29730,50,0)
)
WHERE NOT EXISTS (SELECT 1 FROM loots WHERE loot_pack_id = 9000845);

-- Rare Adventurer's Kit (item 9001478)
INSERT INTO loots (id,"group",item_id,drop_rate,min_amount,max_amount,loot_pack_id,grade_id,always_drop)
SELECT 900084600 + column1,0,column2,10000000,column3,column3,9000846,column4,'t'
FROM (VALUES
    (1,8001964,5,0),
    (2,8001120,25,0),
    (3,32488,1,0),
    (4,29730,50,0),
    (5,9001479,1,0)
)
WHERE NOT EXISTS (SELECT 1 FROM loots WHERE loot_pack_id = 9000846);

-- Arcane Adventurer's Kit (item 9001480)
INSERT INTO loots (id,"group",item_id,drop_rate,min_amount,max_amount,loot_pack_id,grade_id,always_drop)
SELECT 900084700 + column1,0,column2,10000000,column3,column3,9000847,column4,'t'
FROM (VALUES
    (1,8001114,1,0),
    (2,29730,50,0),
    (3,26059,50,0),
    (4,9001482,10,0)
)
WHERE NOT EXISTS (SELECT 1 FROM loots WHERE loot_pack_id = 9000847);

-- Heroic Adventurer's Kit (item 9001481)
INSERT INTO loots (id,"group",item_id,drop_rate,min_amount,max_amount,loot_pack_id,grade_id,always_drop)
SELECT 900084800 + column1,0,column2,10000000,column3,column3,9000848,column4,'t'
FROM (VALUES
    (1,8001964,16,0),
    (2,8001120,100,0),
    (3,29730,100,0),
    (4,8000884,1,0)
)
WHERE NOT EXISTS (SELECT 1 FROM loots WHERE loot_pack_id = 9000848);
