-- AAEmu: replay-safe
-- Guild message, interests, recruitment board and wars, names, texts, roles and size of families
CREATE TABLE IF NOT EXISTS `expedition_recruitments` (
  `expedition_id` int unsigned NOT NULL,
  `interest`      smallint NOT NULL,
  `introduction`  varchar(1000) NOT NULL,
  `created_at`    datetime NOT NULL,
  `expires_at`    datetime NOT NULL,
  PRIMARY KEY (`expedition_id`)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COMMENT='Notices on the guild recruitment board';

CREATE TABLE IF NOT EXISTS `expedition_applications` (
  `expedition_id` int unsigned NOT NULL,
  `character_id`  int unsigned NOT NULL,
  `name`          varchar(128) NOT NULL,
  `level`         tinyint unsigned NOT NULL,
  `heir_level`    tinyint unsigned NOT NULL DEFAULT 0,
  `side`          int unsigned NOT NULL,
  `memo`          varchar(1000) NOT NULL,
  `applied_at`    datetime NOT NULL,
  PRIMARY KEY (`expedition_id`, `character_id`)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COMMENT='Applications of players to guilds';

CREATE TABLE IF NOT EXISTS `expedition_wars` (
  `id`             int unsigned NOT NULL AUTO_INCREMENT,
  `declarer_id`    int unsigned NOT NULL COMMENT '0 once the guild is gone',
  `declarer_name`  varchar(128) NOT NULL,
  `defender_id`    int unsigned NOT NULL COMMENT '0 once the guild is gone',
  `defender_name`  varchar(128) NOT NULL,
  `declared_at`    datetime NOT NULL,
  `ends_at`        datetime NOT NULL,
  `declarer_kills` int unsigned NOT NULL DEFAULT 0,
  `defender_kills` int unsigned NOT NULL DEFAULT 0,
  `finished`       tinyint(1) NOT NULL DEFAULT 0,
  PRIMARY KEY (`id`)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COMMENT='Running and finished guild wars';

CREATE TABLE IF NOT EXISTS `group_rejoin_waits` (
  `character_id` int unsigned NOT NULL,
  `kind`         tinyint unsigned NOT NULL COMMENT '0 guild, 1 family',
  `until`        datetime NOT NULL,
  PRIMARY KEY (`character_id`, `kind`)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COMMENT='Who still has to wait before joining a guild or family again';

SET @interest_ddl = IF(
  EXISTS (
    SELECT 1 FROM information_schema.COLUMNS
    WHERE TABLE_SCHEMA = DATABASE() AND TABLE_NAME = 'expeditions' AND COLUMN_NAME = 'interest'
  ),
  'DO 0',
  'ALTER TABLE `expeditions` ADD COLUMN `interest` smallint NOT NULL DEFAULT 0'
);
PREPARE interest_update FROM @interest_ddl;
EXECUTE interest_update;
DEALLOCATE PREPARE interest_update;

SET @motd_title_ddl = IF(
  EXISTS (
    SELECT 1 FROM information_schema.COLUMNS
    WHERE TABLE_SCHEMA = DATABASE() AND TABLE_NAME = 'expeditions' AND COLUMN_NAME = 'motd_title'
  ),
  'DO 0',
  'ALTER TABLE `expeditions` ADD COLUMN `motd_title` varchar(255) CHARACTER SET utf8mb4 COLLATE utf8mb4_general_ci NOT NULL DEFAULT '''''
);
PREPARE motd_title_update FROM @motd_title_ddl;
EXECUTE motd_title_update;
DEALLOCATE PREPARE motd_title_update;

SET @motd_content_ddl = IF(
  EXISTS (
    SELECT 1 FROM information_schema.COLUMNS
    WHERE TABLE_SCHEMA = DATABASE() AND TABLE_NAME = 'expeditions' AND COLUMN_NAME = 'motd_content'
  ),
  'DO 0',
  'ALTER TABLE `expeditions` ADD COLUMN `motd_content` varchar(1000) CHARACTER SET utf8mb4 COLLATE utf8mb4_general_ci NOT NULL DEFAULT '''''
);
PREPARE motd_content_update FROM @motd_content_ddl;
EXECUTE motd_content_update;
DEALLOCATE PREPARE motd_content_update;

SET @protect_until_ddl = IF(
  EXISTS (
    SELECT 1 FROM information_schema.COLUMNS
    WHERE TABLE_SCHEMA = DATABASE() AND TABLE_NAME = 'expeditions' AND COLUMN_NAME = 'protect_until'
  ),
  'DO 0',
  'ALTER TABLE `expeditions` ADD COLUMN `protect_until` datetime NULL DEFAULT NULL'
);
PREPARE protect_until_update FROM @protect_until_ddl;
EXECUTE protect_until_update;
DEALLOCATE PREPARE protect_until_update;

SET @family_level_ddl = IF(
  EXISTS (
    SELECT 1 FROM information_schema.COLUMNS
    WHERE TABLE_SCHEMA = DATABASE() AND TABLE_NAME = 'families' AND COLUMN_NAME = 'level'
  ),
  'DO 0',
  'ALTER TABLE `families` ADD COLUMN `level` tinyint unsigned NOT NULL DEFAULT 1'
);
PREPARE family_level_update FROM @family_level_ddl;
EXECUTE family_level_update;
DEALLOCATE PREPARE family_level_update;

SET @family_name_ddl = IF(
  EXISTS (
    SELECT 1 FROM information_schema.COLUMNS
    WHERE TABLE_SCHEMA = DATABASE() AND TABLE_NAME = 'families' AND COLUMN_NAME = 'name'
  ),
  'DO 0',
  'ALTER TABLE `families` ADD COLUMN `name` varchar(128) CHARACTER SET utf8mb4 COLLATE utf8mb4_general_ci NOT NULL DEFAULT '''''
);
PREPARE family_name_update FROM @family_name_ddl;
EXECUTE family_name_update;
DEALLOCATE PREPARE family_name_update;

SET @family_content1_ddl = IF(
  EXISTS (
    SELECT 1 FROM information_schema.COLUMNS
    WHERE TABLE_SCHEMA = DATABASE() AND TABLE_NAME = 'families' AND COLUMN_NAME = 'content1'
  ),
  'DO 0',
  'ALTER TABLE `families` ADD COLUMN `content1` varchar(1000) CHARACTER SET utf8mb4 COLLATE utf8mb4_general_ci NOT NULL DEFAULT '''''
);
PREPARE family_content1_update FROM @family_content1_ddl;
EXECUTE family_content1_update;
DEALLOCATE PREPARE family_content1_update;

SET @family_content2_ddl = IF(
  EXISTS (
    SELECT 1 FROM information_schema.COLUMNS
    WHERE TABLE_SCHEMA = DATABASE() AND TABLE_NAME = 'families' AND COLUMN_NAME = 'content2'
  ),
  'DO 0',
  'ALTER TABLE `families` ADD COLUMN `content2` varchar(1000) CHARACTER SET utf8mb4 COLLATE utf8mb4_general_ci NOT NULL DEFAULT '''''
);
PREPARE family_content2_update FROM @family_content2_ddl;
EXECUTE family_content2_update;
DEALLOCATE PREPARE family_content2_update;

SET @family_extra_ddl = IF(
  EXISTS (
    SELECT 1 FROM information_schema.COLUMNS
    WHERE TABLE_SCHEMA = DATABASE() AND TABLE_NAME = 'families' AND COLUMN_NAME = 'extra_members'
  ),
  'DO 0',
  'ALTER TABLE `families` ADD COLUMN `extra_members` int NOT NULL DEFAULT 0'
);
PREPARE family_extra_update FROM @family_extra_ddl;
EXECUTE family_extra_update;
DEALLOCATE PREPARE family_extra_update;

SET @family_renamed_ddl = IF(
  EXISTS (
    SELECT 1 FROM information_schema.COLUMNS
    WHERE TABLE_SCHEMA = DATABASE() AND TABLE_NAME = 'families' AND COLUMN_NAME = 'renamed_at'
  ),
  'DO 0',
  'ALTER TABLE `families` ADD COLUMN `renamed_at` datetime NULL DEFAULT NULL'
);
PREPARE family_renamed_update FROM @family_renamed_ddl;
EXECUTE family_renamed_update;
DEALLOCATE PREPARE family_renamed_update;

SET @member_role_time_ddl = IF(
  EXISTS (
    SELECT 1 FROM information_schema.COLUMNS
    WHERE TABLE_SCHEMA = DATABASE() AND TABLE_NAME = 'family_members' AND COLUMN_NAME = 'role_changed_at'
  ),
  'DO 0',
  'ALTER TABLE `family_members` ADD COLUMN `role_changed_at` datetime NULL DEFAULT NULL'
);
PREPARE member_role_time_update FROM @member_role_time_ddl;
EXECUTE member_role_time_update;
DEALLOCATE PREPARE member_role_time_update;

SET @member_login_day_ddl = IF(
  EXISTS (
    SELECT 1 FROM information_schema.COLUMNS
    WHERE TABLE_SCHEMA = DATABASE() AND TABLE_NAME = 'family_members' AND COLUMN_NAME = 'login_reward_day'
  ),
  'DO 0',
  'ALTER TABLE `family_members` ADD COLUMN `login_reward_day` date NULL DEFAULT NULL'
);
PREPARE member_login_day_update FROM @member_login_day_ddl;
EXECUTE member_login_day_update;
DEALLOCATE PREPARE member_login_day_update;
