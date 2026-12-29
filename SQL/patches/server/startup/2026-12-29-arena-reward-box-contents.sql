-- Contents of the Arena Participation Reward Box (item 9001254), which the arenas send by mail.
-- The server table database has no loot packs above 8000000, so the box could not be opened.
-- The amount follows the description of the box in the client, 2 to 4 Warrior's Medals.
-- A pack that already has contents is left alone.
-- Applied once to Data/compact.server.table.sqlite3 by CompactDatabasePatcher.

INSERT INTO loots (id,"group",item_id,drop_rate,min_amount,max_amount,loot_pack_id,grade_id,always_drop)
SELECT 900083301,0,29730,10000000,2,4,9000833,0,'t'
WHERE NOT EXISTS (SELECT 1 FROM loots WHERE loot_pack_id = 9000833);
