-- AAEmu: transactional
-- First batch of new looks for the marketplace, none of them has stats, skills or a time limit
INSERT INTO `ics_shop_items` (`shop_id`) VALUES
  (2100001),
  (2100002),
  (2100003),
  (2100004),
  (2100005),
  (2100006),
  (2100007),
  (2100008),
  (2100009),
  (2100010),
  (2100011),
  (2100012),
  (2100013),
  (2100014),
  (2100015),
  (2100016),
  (2100017),
  (2100018),
  (2100019),
  (2100020),
  (2100021),
  (2100022),
  (2100023),
  (2100024),
  (2100025),
  (2100026),
  (2100027),
  (2100028),
  (2100029),
  (2100030),
  (2100031),
  (2100032),
  (2100033),
  (2100034),
  (2100035),
  (2100036),
  (2100037),
  (2100038),
  (2100039),
  (2100040);
-- Costumes, dyes and giant plushies for credits
INSERT INTO `ics_skus` (`sku`, `shop_id`, `item_id`, `is_default`, `price`) VALUES
  (1100001, 2100001, 30267, 1, 1500), -- Wedding Ball Attire
  (1100002, 2100002, 8000815, 1, 1500), -- Skyline Waistcoat Ensemble
  (1100003, 2100003, 36873, 1, 1500), -- Crimson Kings Hoodie
  (1100004, 2100004, 36874, 1, 1500), -- Blue Devils Hoodie
  (1100005, 2100005, 36875, 1, 1500), -- Flamewolves Hoodie
  (1100006, 2100006, 39074, 1, 1500), -- Ivory Wavewyrm Costume
  (1100007, 2100007, 40186, 1, 1500), -- Nobles Whimsy Costume
  (1100008, 2100008, 8000812, 1, 1500), -- Midnight Perinoor Cottons
  (1100009, 2100009, 8001412, 1, 1500), -- Lotusmist Costume
  (1100010, 2100010, 8001534, 1, 1500), -- Pumpkin Charmer Costume
  (1100011, 2100011, 8001535, 1, 1500), -- Captains Leathers
  (1100012, 2100012, 8001536, 1, 1500), -- Elite Shadow Daru Uniform
  (1100013, 2100013, 8001739, 1, 1500), -- Nobles Winter Coat
  (1100014, 2100014, 8001967, 1, 1500), -- Flutterdance Robes
  (1100015, 2100015, 8002065, 1, 1500), -- Dairy Farmer Costume
  (1100016, 2100016, 36314, 1, 2000), -- Dragon Cultist Duster
  (1100017, 2100017, 8001290, 1, 2000), -- Royal Assassin Costume
  (1100018, 2100018, 8001640, 1, 2000), -- Dark Shamans Raiment
  (1100019, 2100019, 8001715, 1, 2000), -- Immortal Guardians Robes
  (1100020, 2100020, 8001951, 1, 2000), -- Orchidnas Snakeskin Shroud
  (1100021, 2100021, 36555, 1, 200), -- Storm Cloud Premium Dye
  (1100022, 2100022, 36556, 1, 200), -- Ashen Smoke Premium Dye
  (1100023, 2100023, 36557, 1, 200), -- Ocean Calm Premium Dye
  (1100024, 2100024, 36559, 1, 200), -- Summer Leaf Premium Dye
  (1100025, 2100025, 36558, 1, 200), -- Morning Cocoa Dye
  (1100026, 2100026, 8001665, 1, 200), -- Heather Dye
  (1100027, 2100027, 8001949, 1, 200), -- Abyssal Purple Dye
  (1100028, 2100028, 8002060, 1, 200), -- Clear Ocean Dye
  (1100029, 2100029, 36397, 1, 750), -- Giant Green Elk Plushie
  (1100030, 2100030, 36402, 1, 750), -- Giant Sandmane Snowlion Plushie
  (1100031, 2100031, 36405, 1, 750), -- Giant Dapper Snowlion Plushie
  (1100032, 2100032, 36407, 1, 750), -- Giant Yata Plushie
  (1100033, 2100033, 36408, 1, 750), -- Giant Striped Yata Plushie
  (1100034, 2100034, 36411, 1, 750), -- Giant Rabbit-Yata Plushie
  (1100035, 2100035, 36412, 1, 750), -- Giant Home Sweet Home Plushie
  (1100036, 2100036, 36413, 1, 750), -- Giant Pattie-Pie Cow Plushie
  (1100037, 2100037, 36414, 1, 750), -- Giant Jack-o-Hattern Plushie
  (1100038, 2100038, 36416, 1, 750), -- Giant Baby Narayana Plushie
  (1100039, 2100039, 36418, 1, 750), -- Giant Kobold Shaman Plushie
  (1100040, 2100040, 36419, 1, 750); -- Giant Steamgoggle Daru Plushie
-- Every entry is on the tab of its kind and on the first tab, which shows all kinds
INSERT INTO `ics_menu` (`main_tab`, `sub_tab`, `tab_pos`, `shop_id`)
  SELECT `t`.`main_tab`, `t`.`sub_tab`, 100 + `s`.`shop_id` - 2100000, `s`.`shop_id`
  FROM `ics_shop_items` `s`
  JOIN (SELECT 5 AS `main_tab`, 1 AS `sub_tab`, 2100001 AS `first_id`, 2100028 AS `last_id` UNION ALL
        SELECT 5, 3, 2100001, 2100020 UNION ALL
        SELECT 5, 2, 2100021, 2100028 UNION ALL
        SELECT 4, 1, 2100029, 2100040 UNION ALL
        SELECT 4, 3, 2100029, 2100040) `t` ON `s`.`shop_id` BETWEEN `t`.`first_id` AND `t`.`last_id`;
