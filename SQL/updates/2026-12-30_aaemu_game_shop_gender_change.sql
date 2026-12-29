-- AAEmu: transactional
-- The Gender Swap Certificate works now, so it is back in the marketplace next to the salon goods
INSERT INTO `ics_shop_items` (`shop_id`) VALUES (2100041);
INSERT INTO `ics_skus` (`sku`, `shop_id`, `item_id`, `is_default`, `price`) VALUES
  (1100041, 2100041, 30810, 1, 1500); -- Gender Swap Certificate
INSERT INTO `ics_menu` (`main_tab`, `sub_tab`, `tab_pos`, `shop_id`) VALUES
  (2, 1, 141, 2100041),
  (2, 4, 141, 2100041);
