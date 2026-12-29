-- AAEmu: replay-safe
-- Merit quests of a character for one day, state 1 = unlocked, 2 = accepted, 3 = completed
CREATE TABLE IF NOT EXISTS `character_today_assignments` (
  `owner` int unsigned NOT NULL,
  `step_id` int unsigned NOT NULL,
  `group_id` int unsigned NOT NULL,
  `quest_id` int unsigned NOT NULL,
  `state` tinyint unsigned NOT NULL,
  `day` date NOT NULL,
  PRIMARY KEY (`owner`, `step_id`)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COMMENT='Merit quests of the day (3.5)';
