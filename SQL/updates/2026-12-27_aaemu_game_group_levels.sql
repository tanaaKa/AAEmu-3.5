-- AAEmu: replay-safe
SET @group_levels_ddl = IF(
  EXISTS (
    SELECT 1 FROM information_schema.COLUMNS
    WHERE TABLE_SCHEMA = DATABASE() AND TABLE_NAME = 'characters' AND COLUMN_NAME = 'leadership_point'
  ),
  'DO 0',
  'ALTER TABLE `characters` ADD COLUMN `leadership_point` int NOT NULL DEFAULT 0 AFTER `vocation_point`'
);
PREPARE group_levels_update FROM @group_levels_ddl;
EXECUTE group_levels_update;
DEALLOCATE PREPARE group_levels_update;

SET @group_levels_ddl = IF(
  EXISTS (
    SELECT 1 FROM information_schema.COLUMNS
    WHERE TABLE_SCHEMA = DATABASE() AND TABLE_NAME = 'expeditions' AND COLUMN_NAME = 'level'
  ),
  'DO 0',
  'ALTER TABLE `expeditions` ADD COLUMN `level` tinyint unsigned NOT NULL DEFAULT 1'
);
PREPARE group_levels_update FROM @group_levels_ddl;
EXECUTE group_levels_update;
DEALLOCATE PREPARE group_levels_update;

SET @group_levels_ddl = IF(
  EXISTS (
    SELECT 1 FROM information_schema.COLUMNS
    WHERE TABLE_SCHEMA = DATABASE() AND TABLE_NAME = 'expeditions' AND COLUMN_NAME = 'exp'
  ),
  'DO 0',
  'ALTER TABLE `expeditions` ADD COLUMN `exp` int unsigned NOT NULL DEFAULT 0'
);
PREPARE group_levels_update FROM @group_levels_ddl;
EXECUTE group_levels_update;
DEALLOCATE PREPARE group_levels_update;

SET @group_levels_ddl = IF(
  EXISTS (
    SELECT 1 FROM information_schema.COLUMNS
    WHERE TABLE_SCHEMA = DATABASE() AND TABLE_NAME = 'expeditions' AND COLUMN_NAME = 'daily_exp'
  ),
  'DO 0',
  'ALTER TABLE `expeditions` ADD COLUMN `daily_exp` int unsigned NOT NULL DEFAULT 0'
);
PREPARE group_levels_update FROM @group_levels_ddl;
EXECUTE group_levels_update;
DEALLOCATE PREPARE group_levels_update;

SET @group_levels_ddl = IF(
  EXISTS (
    SELECT 1 FROM information_schema.COLUMNS
    WHERE TABLE_SCHEMA = DATABASE() AND TABLE_NAME = 'expeditions' AND COLUMN_NAME = 'exp_updated_at'
  ),
  'DO 0',
  'ALTER TABLE `expeditions` ADD COLUMN `exp_updated_at` datetime NOT NULL DEFAULT ''1970-01-01 00:00:00'''
);
PREPARE group_levels_update FROM @group_levels_ddl;
EXECUTE group_levels_update;
DEALLOCATE PREPARE group_levels_update;

CREATE TABLE IF NOT EXISTS `families` (
  `id` int unsigned NOT NULL,
  `exp` int unsigned NOT NULL DEFAULT '0',
  PRIMARY KEY (`id`) USING BTREE
) ENGINE=InnoDB DEFAULT CHARSET=utf8 COMMENT='Experience of families';
