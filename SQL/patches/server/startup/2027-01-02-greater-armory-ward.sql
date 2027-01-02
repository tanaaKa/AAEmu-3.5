-- The son of Prince Hieronimus (15711) and the helper that calls him (15712) in the Greater Burnt Castle Armory.
-- They have no skills in the 3.5 data, so the howl of the boss (from 70 % health) killed everybody and no ward came.
-- The same rows as for the son (10802) and the helper (10815) of the normal dungeon, with the Greater skills:
-- 17586 -> 29987 raises the ward, 17636 -> 29990 calls the son, 17673 -> 29992 protects from the howl.
-- An NPC that already has skills is left alone.
-- Applied once to Data/compact.server.table.sqlite3 by CompactDatabasePatcher.

WITH missing(id,owner_id,skill_id,condition_id,param1) AS (
  VALUES (700015711,15711,29987,1,0),
         (700015712,15711,29992,5,1),
         (700015713,15712,29990,1,0),
         (700015714,15712,29992,5,1),
         (700015715,15712,12037,6,1))
INSERT INTO np_skills (id,owner_id,owner_type,skill_id,skill_use_condition_id,skill_use_param1,skill_use_param2)
SELECT id,owner_id,'Npc',skill_id,condition_id,param1,0
FROM missing
WHERE NOT EXISTS (SELECT 1 FROM np_skills WHERE np_skills.owner_id = missing.owner_id);

WITH missing(id,owner_id) AS (VALUES (700015711,15711), (700015712,15712))
INSERT INTO np_passive_buffs (id,owner_id,owner_type,passive_buff_id)
SELECT id,owner_id,'Npc',240
FROM missing
WHERE NOT EXISTS (SELECT 1 FROM np_passive_buffs WHERE np_passive_buffs.owner_id = missing.owner_id);
