-- AAEmu: replay-safe
-- Remembers which logins of the Login Tracker were rewarded
SET @attendance_ddl = IF(
  EXISTS (
    SELECT 1 FROM information_schema.COLUMNS
    WHERE TABLE_SCHEMA = DATABASE() AND TABLE_NAME = 'account_attendance' AND COLUMN_NAME = 'rewarded'
  ),
  'DO 0',
  'ALTER TABLE `account_attendance` ADD COLUMN `rewarded` tinyint(1) NOT NULL DEFAULT 0'
);
PREPARE attendance_update FROM @attendance_ddl;
EXECUTE attendance_update;
DEALLOCATE PREPARE attendance_update;
