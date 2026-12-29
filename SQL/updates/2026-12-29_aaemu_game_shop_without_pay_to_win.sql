-- AAEmu: transactional
-- Takes goods out of the marketplace that sell an advantage for credits
-- Goods for loyalty tokens stay because tokens are only earned by playing
DELETE FROM `ics_skus` WHERE `currency` IN (0, 1) AND `item_id` IN (
  500, -- Coin
  8000055, -- Thunderstruck Log
  11123, 31145, -- Small Labor Potion, Elating Dawn with 1000 labor
  34823, 34824, -- Wagon and vehicle upgrade tickets
  34031, 34032, 34033, 34034, 34035, 34036, 34037, 34038, 34039, -- Prime boost scrolls for vocations
  34040, 34041, 34042, 34043, 34044, 34045, 34046, 34047, 34048,
  34152, 34355, -- Vocation Tonic, Professional Tonic
  8000018, 33965, 34024, 34026, -- Immortal XP Tonic, XP restoration scrolls
  18456, 34018, 32568, -- Resurrection scrolls
  28359, -- Pet Healing Potion
  28300, 28308, -- Lucky Sunpoint, Lucky Moonpoint
  31892, 34765, 28085, -- Bound Tax Certificate, land expansion, Building Management Title
  28449, 29767, -- Purebred certificates
  29844, 29845, 29846, 29847, -- Service uniforms with a bonus for cooking
  27700, 28000, 28347 -- Fir coats with a skill that throws enemies into the air
);
-- Goods that do nothing on this server
DELETE FROM `ics_skus` WHERE `bonus_item_id` = 30810 OR `item_id` IN (
  8000002, 30810, -- Character Slot Scroll, Gender Swap Certificate
  28344, -- Shy Rabbit Giftpack without contents
  3363, 3364, 3365, 3366, 3367, 3369, 3370, 3371, 3372, 3373 -- Unreleased dyes without a name
);
-- Entries that have nothing left to sell
DELETE FROM `ics_menu` WHERE `shop_id` NOT IN (SELECT `shop_id` FROM `ics_skus`);
DELETE FROM `ics_shop_items` WHERE `shop_id` NOT IN (SELECT `shop_id` FROM `ics_skus`);
