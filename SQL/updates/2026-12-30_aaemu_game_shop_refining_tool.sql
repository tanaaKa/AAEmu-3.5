-- AAEmu: transactional
-- The refining tool for 5 Honorforged Medals
-- The name holds the price because the client has no icon for medals
INSERT INTO `ics_shop_items` (`shop_id`, `name`, `shop_buttons`) VALUES
  (2100042, 'Refining Item (5 Honorforged Medals)', 3);
INSERT INTO `ics_skus` (`sku`, `shop_id`, `item_id`, `is_default`, `currency`, `price`, `pay_item_type`) VALUES
  (1100042, 2100042, 42268, 1, 3, 5, 40491);
INSERT INTO `ics_menu` (`main_tab`, `sub_tab`, `tab_pos`, `shop_id`) VALUES
  (2, 1, 142, 2100042),
  (2, 4, 142, 2100042);
