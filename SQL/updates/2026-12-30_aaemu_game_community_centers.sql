-- AAEmu: replay-safe
-- Progress of objects that players build up with donations, by the place they stand at
CREATE TABLE IF NOT EXISTS `donation_objects` (
  `template_id` int unsigned NOT NULL,
  `x`           int NOT NULL,
  `y`           int NOT NULL,
  `phase`       int unsigned NOT NULL,
  `progress`    int NOT NULL DEFAULT 0,
  `phase_time`  datetime NOT NULL,
  PRIMARY KEY (`template_id`, `x`, `y`)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COMMENT='Progress of community centers and other donation objects';

-- Fees that wait for the next dividend, in copper
CREATE TABLE IF NOT EXISTS `resident_zones` (
  `zone_group` int unsigned NOT NULL,
  `fees`       bigint NOT NULL DEFAULT 0,
  PRIMARY KEY (`zone_group`)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COMMENT='Fees of the zones with a community center';

-- Residency itself follows from the houses, only the points need a row
CREATE TABLE IF NOT EXISTS `resident_members` (
  `character_id` int unsigned NOT NULL,
  `zone_group`   int unsigned NOT NULL,
  `points`       int NOT NULL DEFAULT 0,
  PRIMARY KEY (`character_id`, `zone_group`)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COMMENT='Contribution points of residents';

-- Houses with a raised furniture limit
CREATE TABLE IF NOT EXISTS `housing_deco_limits` (
  `housing_id`     int unsigned NOT NULL,
  `expanded_limit` int NOT NULL,
  PRIMARY KEY (`housing_id`)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COMMENT='Raised furniture limits of houses';
