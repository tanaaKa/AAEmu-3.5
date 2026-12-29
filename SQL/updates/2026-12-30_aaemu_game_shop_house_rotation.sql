-- AAEmu: transactional
-- The Housing Rotation Certificate, which the game data gives out nowhere
INSERT INTO `ics_shop_items` (`shop_id`, `name`, `shop_buttons`) VALUES
  (2100043, 'Housing Rotation Certificate', 0);
INSERT INTO `ics_skus` (`sku`, `shop_id`, `item_id`, `is_default`, `currency`, `price`) VALUES
  (1100043, 2100043, 9002635, 1, 0, 300);
INSERT INTO `ics_menu` (`main_tab`, `sub_tab`, `tab_pos`, `shop_id`) VALUES
  (2, 1, 143, 2100043),
  (2, 4, 143, 2100043);
