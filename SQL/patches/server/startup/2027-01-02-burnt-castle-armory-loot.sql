-- Heat of Eternal Summer (item 24915) for the three bosses of the Burnt Castle Armory.
-- 221 recipes need it, but nothing in the 3.5 data gives it. The bosses still have the group for it, with the same
-- chance as in 1.2 (Sorvell 10 %, Winters 20 %, Hieronimus 30 %), only its item is missing.
-- A group that already has contents is left alone.
-- Applied once to Data/compact.server.table.sqlite3 by CompactDatabasePatcher.

INSERT INTO loots (id,"group",item_id,drop_rate,min_amount,max_amount,loot_pack_id,grade_id,always_drop)
SELECT 700000000 + loot_groups.pack_id,2,24915,1,1,1,loot_groups.pack_id,0,'t'
FROM loot_groups
WHERE loot_groups.pack_id IN (7227,7228,7229) AND loot_groups.group_no = 2
  AND NOT EXISTS (SELECT 1 FROM loots WHERE loots.loot_pack_id = loot_groups.pack_id AND loots."group" = 2);
