-- AAEmu: replay-safe
-- What the court needs to remember about crimes and defendants
SET @court_ddl = IF(
  EXISTS (
    SELECT 1 FROM information_schema.COLUMNS
    WHERE TABLE_SCHEMA = DATABASE() AND TABLE_NAME = 'crime' AND COLUMN_NAME = 'judgement_time'
  ),
  'DO 0',
  'ALTER TABLE `crime` ADD COLUMN `judgement_time` datetime NULL DEFAULT NULL'
);
PREPARE court_update FROM @court_ddl;
EXECUTE court_update;
DEALLOCATE PREPARE court_update;

SET @court_ddl = IF(
  EXISTS (
    SELECT 1 FROM information_schema.COLUMNS
    WHERE TABLE_SCHEMA = DATABASE() AND TABLE_NAME = 'characters' AND COLUMN_NAME = 'arrest_count'
  ),
  'DO 0',
  'ALTER TABLE `characters` ADD COLUMN `arrest_count` int NOT NULL DEFAULT 0'
);
PREPARE court_update FROM @court_ddl;
EXECUTE court_update;
DEALLOCATE PREPARE court_update;

SET @court_ddl = IF(
  EXISTS (
    SELECT 1 FROM information_schema.COLUMNS
    WHERE TABLE_SCHEMA = DATABASE() AND TABLE_NAME = 'characters' AND COLUMN_NAME = 'accept_guilty_count'
  ),
  'DO 0',
  'ALTER TABLE `characters` ADD COLUMN `accept_guilty_count` int NOT NULL DEFAULT 0'
);
PREPARE court_update FROM @court_ddl;
EXECUTE court_update;
DEALLOCATE PREPARE court_update;

SET @court_ddl = IF(
  EXISTS (
    SELECT 1 FROM information_schema.COLUMNS
    WHERE TABLE_SCHEMA = DATABASE() AND TABLE_NAME = 'characters' AND COLUMN_NAME = 'accept_trial_count'
  ),
  'DO 0',
  'ALTER TABLE `characters` ADD COLUMN `accept_trial_count` int NOT NULL DEFAULT 0'
);
PREPARE court_update FROM @court_ddl;
EXECUTE court_update;
DEALLOCATE PREPARE court_update;

SET @court_ddl = IF(
  EXISTS (
    SELECT 1 FROM information_schema.COLUMNS
    WHERE TABLE_SCHEMA = DATABASE() AND TABLE_NAME = 'characters' AND COLUMN_NAME = 'not_guilty_count'
  ),
  'DO 0',
  'ALTER TABLE `characters` ADD COLUMN `not_guilty_count` int NOT NULL DEFAULT 0'
);
PREPARE court_update FROM @court_ddl;
EXECUTE court_update;
DEALLOCATE PREPARE court_update;

SET @court_ddl = IF(
  EXISTS (
    SELECT 1 FROM information_schema.COLUMNS
    WHERE TABLE_SCHEMA = DATABASE() AND TABLE_NAME = 'characters' AND COLUMN_NAME = 'guilty_count'
  ),
  'DO 0',
  'ALTER TABLE `characters` ADD COLUMN `guilty_count` int NOT NULL DEFAULT 0'
);
PREPARE court_update FROM @court_ddl;
EXECUTE court_update;
DEALLOCATE PREPARE court_update;

SET @court_ddl = IF(
  EXISTS (
    SELECT 1 FROM information_schema.COLUMNS
    WHERE TABLE_SCHEMA = DATABASE() AND TABLE_NAME = 'characters' AND COLUMN_NAME = 'evidence_reported_count'
  ),
  'DO 0',
  'ALTER TABLE `characters` ADD COLUMN `evidence_reported_count` int NOT NULL DEFAULT 0'
);
PREPARE court_update FROM @court_ddl;
EXECUTE court_update;
DEALLOCATE PREPARE court_update;

SET @court_ddl = IF(
  EXISTS (
    SELECT 1 FROM information_schema.COLUMNS
    WHERE TABLE_SCHEMA = DATABASE() AND TABLE_NAME = 'characters' AND COLUMN_NAME = 'bot_reported_count'
  ),
  'DO 0',
  'ALTER TABLE `characters` ADD COLUMN `bot_reported_count` int NOT NULL DEFAULT 0'
);
PREPARE court_update FROM @court_ddl;
EXECUTE court_update;
DEALLOCATE PREPARE court_update;

SET @court_ddl = IF(
  EXISTS (
    SELECT 1 FROM information_schema.COLUMNS
    WHERE TABLE_SCHEMA = DATABASE() AND TABLE_NAME = 'characters' AND COLUMN_NAME = 'reported_as_bot_count'
  ),
  'DO 0',
  'ALTER TABLE `characters` ADD COLUMN `reported_as_bot_count` int NOT NULL DEFAULT 0'
);
PREPARE court_update FROM @court_ddl;
EXECUTE court_update;
DEALLOCATE PREPARE court_update;

SET @court_ddl = IF(
  EXISTS (
    SELECT 1 FROM information_schema.COLUMNS
    WHERE TABLE_SCHEMA = DATABASE() AND TABLE_NAME = 'characters' AND COLUMN_NAME = 'offline_guilty_time'
  ),
  'DO 0',
  'ALTER TABLE `characters` ADD COLUMN `offline_guilty_time` int NOT NULL DEFAULT 0'
);
PREPARE court_update FROM @court_ddl;
EXECUTE court_update;
DEALLOCATE PREPARE court_update;

SET @court_ddl = IF(
  EXISTS (
    SELECT 1 FROM information_schema.COLUMNS
    WHERE TABLE_SCHEMA = DATABASE() AND TABLE_NAME = 'characters' AND COLUMN_NAME = 'offline_guilty_region'
  ),
  'DO 0',
  'ALTER TABLE `characters` ADD COLUMN `offline_guilty_region` int NOT NULL DEFAULT 0'
);
PREPARE court_update FROM @court_ddl;
EXECUTE court_update;
DEALLOCATE PREPARE court_update;
