-- AAEmu: replay-safe
CREATE TABLE IF NOT EXISTS `character_arena_ratings` (
  `character_id` int unsigned NOT NULL,
  `battlefield_id` int unsigned NOT NULL,
  `rating` int NOT NULL,
  PRIMARY KEY (`character_id`, `battlefield_id`)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COMMENT='Arena rating of a character (3.5)';
