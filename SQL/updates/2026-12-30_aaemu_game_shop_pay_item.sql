-- AAEmu: replay-safe
-- Lets the marketplace sell goods for items, such as Honorforged Medals
SET @pay_item_ddl = IF(
  EXISTS (
    SELECT 1 FROM information_schema.COLUMNS
    WHERE TABLE_SCHEMA = DATABASE() AND TABLE_NAME = 'ics_skus' AND COLUMN_NAME = 'pay_item_type'
  ),
  'DO 0',
  'ALTER TABLE `ics_skus` ADD COLUMN `pay_item_type` INT UNSIGNED NOT NULL DEFAULT 0'
);
PREPARE pay_item_update FROM @pay_item_ddl;
EXECUTE pay_item_update;
DEALLOCATE PREPARE pay_item_update;
