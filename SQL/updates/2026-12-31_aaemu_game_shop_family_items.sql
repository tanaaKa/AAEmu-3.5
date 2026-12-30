-- AAEmu: transactional
-- Family items that no merchant sells, for loyalty tokens
INSERT INTO `ics_shop_items` (`shop_id`, `name`, `shop_buttons`) VALUES
  (2100044, 'Family Growth Ticket', 0),
  (2100045, 'Family Name Change Ticket', 0);
INSERT INTO `ics_skus` (`sku`, `shop_id`, `item_id`, `is_default`, `currency`, `price`) VALUES
  (1100044, 2100044, 42262, 1, 2, 50),
  (1100045, 2100045, 42620, 1, 2, 50);
INSERT INTO `ics_menu` (`main_tab`, `sub_tab`, `tab_pos`, `shop_id`) VALUES
  (2, 1, 144, 2100044),
  (2, 4, 144, 2100044),
  (2, 1, 145, 2100045),
  (2, 4, 145, 2100045);
