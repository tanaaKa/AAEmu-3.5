-- Trade packs made with Gilda Dust need level 30, and quests from that level on ask for them.
-- Grinding Gilda Stars into the dust needed level 55 and ancestral level 5, so nobody below could craft those packs.
UPDATE unit_reqs SET value1 = 30
WHERE owner_type = 'Skill' AND owner_id IN (8000016, 8000920) AND kind_id = 1 AND value1 = 55;
DELETE FROM unit_reqs
WHERE owner_type = 'Skill' AND owner_id IN (8000016, 8000920) AND kind_id = 100 AND value1 = 5;
