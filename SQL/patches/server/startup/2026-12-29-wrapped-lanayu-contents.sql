-- Contents of the Wrapped Lanayu (item 9002434), the reward of the quests "Lanayu, Blessed Frog" (9000224, 9000225).
-- The server table database has no loot packs above 8000000, so the box could not be opened.
-- The description promises Lanayu and their armor. The mount is the one the quests are named after.
-- A pack that already has contents is left alone.
-- Applied once to Data/compact.server.table.sqlite3 by CompactDatabasePatcher.

INSERT INTO loots (id,"group",item_id,drop_rate,min_amount,max_amount,loot_pack_id,grade_id,always_drop)
SELECT 900099500 + column1,0,column2,10000000,column3,column3,9000995,0,'t'
FROM (VALUES
    (1,9002433,1),
    (2,55338,1),
    (3,55339,1),
    (4,55340,1)
)
WHERE NOT EXISTS (SELECT 1 FROM loots WHERE loot_pack_id = 9000995);
