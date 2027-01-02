# Playerbot features

What the player bots can do on the ArcheAge 3.5 server. They came over from the 1.2 server on 2026-12-26.

**The marks in this list are from the 1.2 server.** On 3.5 only the basics were tried so far, 14 bots that quest, hunt and level up on the real game data. Items marked **verified** were tried in game there. Items marked **untested** build and pass their unit tests but were not tried in game there either. The dungeons, boss hunts, rifts, wagons, sport fishing, ships and battles were also played through by bots in a test program that runs the real server code and maps without a client or a database, with the data of 1.2.

On the files of a 3.5 client the routes, the ground heights and the dungeon maps were checked, and the public farms and housing areas are found.

## Different from 1.2

- **Pets.** A pet that dies disappears at once and is worn out for 5 minutes. A bot makes it well again with a recovery potion or waits.
- **Coming back after a death.** The game lets a character wait longer after each death, up to 4 minutes, and forgets it after 5 minutes without dying. Bots wait like players.
- **Races.** Dwarves and Warborn are created as well when the server allows them.
- **Things looked up by number.** Skills, items, NPCs and dungeons that the bots know by their id were taken over from 1.2. They mean the same in the 3.5 database. Of the 122 skill names in the fight tables 113 exist there, against 112 on 1.2. A bot skips what it does not find.

## Foundation (verified)

- Bots are real characters with their own accounts, logged in by the server without a client.
- They persist in the database and level up over time.
- They log back in automatically after a server restart.
- Load at 50 bots was about 1.6 ms per movement pass and 1.0 ms per decision pass.
- Bots with no player nearby think half as often, to save server time with a large population (untested).

## Movement

- Walk to a point, follow a player, stop (verified).
- Routes that follow the game's navigation data instead of straight lines, searched over its triangles (new search untested in game).
- Roam around a home area and walk back after a death (verified).
- Sprint on long walks, stopping near the goal, in a fight or when mana runs low (untested).
- Ride a mount on long trips: call it, get on, get off near the goal or when a fight starts (untested).
- **Ride along with a player** (`PartyRideAlong`, on by default). Bots that follow a player in their party mount up when the player does, on a mount, a wagon or a car, and dismount when the player does or loses the mount. They keep up on the way and do not stop for monsters or herbs. On the order `attack` they get off, fight and mount again. A bot told to `stay` stays on foot (tried on a party of five in the test bench, not yet in game).

## Combat

- Defend themselves, attack a target on command, and hunt on their own (verified).
- Auto attack, skill use, rest at low health, revive after death (verified).
- Skill rotations per skill tree: heals when hurt, buffs, attacks in a set order (untested).
- Boneyard, the ring of bones of the Archery tree, is only cast on players and other bots. Around a monster it blocks the view of the party (untested in game).
- **Builds** (`RoleBuilds`): the three skill trees of a bot fit together and make a tank, a healer or a damage dealer. About one new bot in five is a tank and one in five a healer. Bots from before get matching second and third trees at login, their first tree stays. A tank carries a sword and a shield (untested in game).
- Classes and rotations follow the AA Classic wiki (wiki.aa-classic.com), 21 classes in all. `SkillChains` lets bots follow a skill with one that profits from its effect, `GroundSkills` has them aim area skills at a place, `Leaps` allows skills that move the bot. All three are on by default (tested offline).
- New bots only start near quest givers that have monsters of a fitting level around them. Trade packs whose craft asks for a higher level are bought instead of made.
- Skill points go into the skills of the role first, then the basics of the other trees and passives. Skills a bot never casts are not learned. Points spent on something else are taken back (untested in game).
- Bots with ranged skills fight from a distance (`StandBack`) and come closer when they cannot cast from there. Long buffs are only cast when they are missing (untested in game).
- Learn new skills as they level (verified).
- Songs and other toggle skills: on during a fight, off afterwards or when mana runs low (untested).
- Channeled skills from the rotation table (untested).
- Health and mana potions in a fight that goes badly, food and drink between fights (untested). The game data tells what an item does, so no item list is kept.
- Buy potions, food and drink from a merchant nearby when the stock runs out, for a share of their money (untested).
- **Food of 3.5**: bots know bread, sandwiches and soups and take the best one for their level. Only cooks make most of these, so a bot without any pays for `MealsPerPurchase` (5) of them on the spot (`GiveMeals`). In the test bench bots from level 5 to 55 were back to at least 85% health within 8 seconds.
- **Music for the party** (`PartyMusic`, tried with a player and four bots in the test bench, not yet in game). `play` in party chat or by whisper has the bots play for everybody of the party within 15 meters. A lute restores health and a flute mana. `play health` and `play mana` pick one, plain `play` takes what the party is shortest of and several bots share out both. `Alia play mana` asks one bot, `play stop` ends it. A bot without the right instrument buys a plain one and puts its own back on afterwards. It stops when all are full, after `PartyMusicSeconds` (120), in a fight, on orders such as `follow` or `stay`, or when the player walks off.
- Stun, trip or silence a second enemy so there is one fight at a time (untested).
- Break free of a root, stun, sleep or silence with Bondbreaker, Shrug It Off or Liberation (untested).
- Area attacks first when several enemies are in reach, and none at all while a mob that is not in the fight stands close (untested).
- Careful pulls (untested). A mob standing alone is taken before a nearer one in a group, a crowded one is left alone, and a bot with a ranged skill opens from a distance and lets the mob come.

## Progression and gear

- Loot what they kill (verified).
- Put on better armor and weapons from their bag (untested).
- Buy better armor and weapons from merchants nearby and from buyouts at the auction house, of the armor type and kind of weapon they already use (untested).
- Keep savings of 20 silver per level that are not spent on auction house whims, and pay at most half their money for one piece of gear (untested).
- Travel to the nearest place with quests for their level once they are four levels above the mobs they fight (untested).
- Sell junk to a merchant in sight when the bag fills up (untested).
- Throw out junk when the bag is full and no merchant is near (untested).
- Never spawn without clothes (untested).
- **Armor by class** (`ArmorByClass`). Battlerage and defense wear plate, archery and shadowplay leather, the others cloth. A bot in another type gets a set for its level at its next login (untested).
- Never fight without a weapon. A bot without one is handed one that fits its trees when it logs in (untested).
- **Titles**: `TitleShowPercent` of bots that earned a title show one of them, always the same one. `TitleGivePercent` of bots without any title are handed a random one (`Titles`) (untested).
- **Skill tree swaps**: now and then a bot standing near a skill manager NPC swaps its second or third tree for another and learns the new tree's skills. Players pay for this, bots do not. About `TreeSwapPercentPerDay` of bots do so on a day (`TreeSwaps`, `TreeSwapMinLevel`, `TreeSwapNpcRadius`) (untested).
- **Regrading**: every `GearUpgradeMinutes` a bot buys a regrade scroll and uses it on a piece it wears, below grade `RegradeMaxGrade` and only where the item cannot break unless `RegradeRiskBreaking` is on (`Regrade`, `RegradeScrollPrice`) (untested).
- **Lunagems**: in place of a regrade a bot may buy a lunagem costing at most `LunagemMaxPrice` and put it in a worn piece, up to `LunagemsPerItem` per piece (`Lunagems`) (untested).
- **Battle pets**: `PetPercent` of bots from level `PetMinLevel` keep a battle pet. It is called with its item, walks along, attacks what the bot fights every `PetAttackSeconds`, and is sent away while the bot rides. A bot without a pet item is handed one (`Pets`, `GivePets`, `PetItemId`, `PetNameWords`, `PetDeadMinutes`) (untested).

- **Pet care**: a bot makes a pet that died well again with a potion, and feeds it every `PetFeedMinutes` as long as the pet is below the bot's own level. It pays `PetPotionPrice` and `PetFoodPrice` for them (`PetCare`, `GivePetCare`) (untested in game).
- **Saving for something**: a bot saves for a farm wagon or a ship if it is one of those that use them, then for a better glider, then for a special mount such as a Bjorne, an Ursun or a Lilyut Horse. It puts `SavingsPercent` of its spare money aside, buys the thing when it can pay for it, also at the auction house, and tells others about it (`Savings`, `SavingsMountPercent`, `SavingsMountMinLevel`, `SavingsMountMinPrice`, `SavingsMountWords`, `SavingsChatPercent`). `/bot info savings` shows it (untested in game).

## Questing and gathering

- Take quests from NPCs, kill, talk, use objects, hand in and pick a reward (verified).
- Walk to the places of the objects a quest needs, up to `QuestTravelRadius` away, and on to the next place when somebody was there first (untested in game). Before, they only used objects they happened to see.
- Take a quest for the monsters of a rift or a similar event only while that event goes on (untested in game).
- Give up a quest that stalls and try another (verified).
- Gather wild nodes between fights (verified working, but the gathered counter showed 0; cause still open).
- Move on to a new area when they run out of quests nearby (untested).

## Social

- Accept party invites, follow and assist the party leader (verified).
- Take orders by whisper or party chat: follow, stay, attack, grind, leave, help (verified for the party leader). Every player in the party can give them, no matter who leads it and without game master rights. A bot told to `follow` goes with the player who said it and helps in that player's fights, until somebody else says `follow`. The latest order counts. When the party leader goes offline or a bot leads, the bots go with a player who is still there. Players outside of the party cannot give orders.
- Accept or decline duels, and fight them (untested).
- Accept a trade from a player standing next to them and take what they are given; say no out loud when busy (untested).
- **Party chat orders for some of the bots** (tried on a party of five in the test bench, not yet in game). A line in party or raid chat can start with whom it is for. `Alia stay` picks one bot, `alia and bren attack` two, and the first three letters of a name are enough when they fit only one member. `healers follow`, `tanks attack` and `dps stay` pick by role, `all but Alia stay` leaves somebody out. Orders that are not about an enemy also take the names behind, like `stay Alia`. Without a name the order goes to every bot that hears it, which is the speaker's own party in party chat and everybody in raid chat. Every order works this way, also `tank`, `bags`, `sell`, `equip`, `use` and `give`, but these need a name, a role or `all` first. One bot answers for all, and each one answers when it was asked something of its own.
- More orders (untested, `Orders`). `bags` lists what the bot carries and its money, `sell` sells its junk to a merchant nearby, `equip <item>` puts on an item from its bag, `use <skill>` casts a skill on the target of the player who asks or on itself.
- `give <item>` has the bot open a trade with the player who asks and put the item up (untested, `OrderGive`). `give money 2g 50s` does the same with money, only with `OrderGiveMoney` on (off by default).
- Behaviours the players switch by whisper or party chat (untested, `Strategies`). `passive` stops all fighting, `defensive` only fights what attacks the bot, `aggressive` is the usual helping. `loot` and `noloot` decide about corpses, `tight` keeps fights within 20 m of the player the bot follows and `loose` lifts that. `strategy` reports what is set. All of it ends when the bot leaves the party.

## Group play (untested)

- **Roles** from the skill trees (`PartyRoles`). Vitalism makes a healer, defense a tank, anything else a damage dealer. A player in the party whispers `tank`, `heal` or `dps`, or says `Alia tank` in party chat, to change one bot, and `role` to ask.
- **Healing others** (`PartyHeal`). A bot with a heal that can be cast on others uses it on whoever needs it most, tanks a little earlier. Area heals wait until two are hurt and the emergency heal until somebody is about to die. Healers start at `PartyHealBelowPercent`, other roles 20 lower. A healer stands back, walks to hurt members out of its reach, gives its long buffs to the party and attacks only above `PartyHealerManaReserve` percent mana.
- **Reviving** (`PartyRevive`, `ReviveStrangers`). Once the fight is over, a bot with the Revive skill walks up to 40 m to a dead party member and casts it. It does the same for dead players and bots of its own side it comes across, but in a party it does not walk off for strangers. A player who does not answer is asked again after a minute at the earliest.
- **Being revived** (`PartyReviveWaitSeconds`). A dead bot stays down while somebody casts a revive on it, and waits up to 45 seconds when a healer of its party or a friendly player who knows Revive is within 40 m. It always accepts a player's revive.
- **Tanking** (`PartyTaunt`, `PartyWaitForTank`). A tank goes for a mob that is on somebody else in the party and taunts it. Two tanks do not taunt a mob off each other. With a tank bot in the party the others leave an untouched mob alone, and damage dealers wait a moment when a strong mob is about to turn to them (`PartyWatchAggro`).
- **Formations** (`PartyFormation`, `PartyFormationSpacing`). Close, line, wedge, circle or spread around the leader, tanks first and healers last. A player says the word in party chat to change it.
- **Loot manners** (`PartyLootDelaySeconds`, `PartyRollGreed`). In a player's party a bot waits before it loots, so the players pick first. It answers every loot roll, rolling against a player only for gear better than what it wears. With a master looter set, only the master opens corpses.
- **Level check on invites** (`PartyLevelGap`, 10 by default, 0 for any level). A bot declines a player's party or raid invite when it is more levels than that away from any player in the group, and whispers the reason to the player who invited. When an invite goes to everyone around, at most three bots whisper. Bots in the group do not count, and parties the bots make themselves are not affected (untested in game).
- **Group finder** (`GroupFinder`). Bots answer a player who calls for a group in `/lfg`, shout, trade or faction chat, such as "lfm pvp in cinderstone", "forming pvp raid in cinderstone", "lf2m hadir farm" or "need healer for rift" (played through on the test bench, not yet in game).
  - They whisper their role and level and wait `GroupCallWaitSeconds` (180) for the invite. As many whisper as the group has room for, `GroupCallAnswers` (8) at most. A tank and a healer come first, and only the roles that were asked for when the call names some.
  - A party counts as full with five. The word "raid" in the call, or a group that is a raid already, makes room for more.
  - Bots of the player's side from the whole world answer, those close in level and place first. The nearest one also walks over when it is within `GroupFinderRadius`.
  - After the invite they travel to the zone that was named and wait there for the player. They go with the player at once when no zone was named, when the zone is a dungeon, or when the player is close or already there. After `GroupCallTripMinutes` (15) they stop waiting and come to the player.
  - An order such as `follow` brings a bot over at once.
  - In a group called for PvP the bots help each other and the player against everybody who attacks one of them, also against bots. They only start fights themselves with `Pvp` on.
- **Fight tactics** (`InterruptCasts`, `DodgeCasts`). A bot uses a stun, trip or silence on an enemy in a long cast. In a party everyone but the tank steps away from an enemy casting a skill that hits around itself. `BossRules` names, per NPC, the skills to run from and the skills to interrupt.
- **Safe zones** (`DodgeCasts`). When an enemy casts something that kills everybody around it, bots break off their own cast and run into the area a friendly NPC protects, such as the ward against the howl of Prince Hieronimus (played through on the test bench, not yet in game).
- **Parties of bots** (`BotGroups`). Bots that hunt near each other, of one faction and close in level, form a party for 20 to 45 minutes. One leads and keeps hunting, the others follow and fight what it fights. Players can join when they answer the call or whisper the leader.

## Outings (untested)

A group of bots that fit together, a tank and healers first, meets, travels to the place, does the job and splits up. They call for members in faction chat, wait for the healer's mana between fights and give up after too many deaths. `/bot info dungeons` counts them.

- **Food, potions and scrolls** (`BattleFood`, `GiveBattleFood`, `BattleFoodMaxPrice`). Before the fighting starts every member eats, drinks and reads what helps its role and fits its level. What it does not carry it buys (untested in game).
- **Dungeons** (`Dungeons`, `DungeonRuns`, `DungeonRunMinutes`, `DungeonMaxMinutes`, `DungeonMaxDeaths`, `DungeonRadius`). Five bots enter a dungeon through its portal like players and clear it up to its boss. They know Palace Cellar and Sharpwind Mines (level 20 to 30), Hadir Farm (45 to 50) and Howling Abyss (46 to 50).
- **World bosses** (`BossHunts`, `BossHuntMinutes`, `BossMaxMinutes`, `BossMaxDeaths`, `BossRadius`). A raid goes after a boss of the open world. A boss they kill stays away for hours, for players too. `BossHunts` 0 turns the hunts off.
- **Rifts** (`RiftGroups`, `RiftMaxDeaths`, `RiftRadius`). Raids go to a rift that is about to open and fight its waves. They win some and lose the harder ones. Two groups go at a time, since the Crimson Rift opens in two zones at once. With a higher `RiftGroups` the other side sends a raid as well, and 0 keeps bots away.
- **Battles** (`WarRaids`, `WarRaidMinutes`, `WarRaidSize`, `WarRaidMinSize`, `WarRaidMaxMinutes`). A raid of each side meets on a road in a contested zone and fights until one of them is down to a third. Bots from the other continent come by portal and go home afterwards. A bot that falls and is not revived is out of it. Zones in open war come first, then the one with the most kills, and nobody fights in a zone at peace. A battle ends when the peace begins. It takes `WarRaidMinSize` free bots on each side at the level of the zone, which is 30 or more. `WarRaids` 0 turns battles off.
- Raids leave other players alone unless those join the enemy raid, attack first, or `Pvp` is on. An area spell can still hit somebody who stands in the middle.
- **Players can come along** to rifts, world bosses and battles. Whisper "inv" or "can i join" to a bot that calls for one. It says where the group meets and sends an invite when it sets off, or at once when it is under way.
- `/bot battle` makes the next battle happen in the zone you are in, and `/bot info warzones` shows where one is going on. `/zonestate 6` puts your zone at war.
- Rifts are new on the server itself and open for players as well, at their time of the game day (`World.TowerDefEvents`, `World.TowerDefMonstersPerPlace`). `/towerdef list`, `/towerdef open <id>` and `/towerdef close <id>` control them. The goals shown by the original client are off, since nobody tried those packets yet (`World.TowerDefPackets`).

## Chat (untested)

- Greet nearby players and remark on what they are doing.
- Hold short conversations with each other in faction chat, zone shout, guild chat and out loud near a player. One to four others answer, somebody else may butt in, and the one who started it may have the last word.
- Talk about the game or about something else (`ChatOffTopicPercent`, 50 by default, 0 keeps them on the game). The other subjects are memes, tech, other games, food, daily life, silly debates, odd thoughts, shows and music, old internet jokes, and the holidays around their dates.
- Pass on world events while they happen (`ChatWorldEvents`). A rift that opens soon, opens, gets to a new wave, is won or runs out of time. A zone that heats up, goes to war or gets peace. A world boss that dies or is back. Fights between players, who is on a roll, and who just killed the bot. They tell their own faction, and a bot in the zone shouts about it as well. Everything is taken from the server, so it is really going on.
- Talk about such things in general at any time (`ChatEventTalkPercent`, 30 by default, of the talk about the game). Rifts, open world fights, honor, pirates, the Kraken, the Red Dragon, castles.
- Mutter about the war or the rift around them when a player is near.
- Lines vary. Many have parts or words that change each time, and half of a list has to be used before a line comes back. That goes for answers to players too.
- **Personalities** (`ChatPersonalities`). Each bot is a grumpy veteran, a newbie, a trader, a roleplayer, a joker, a fighter, a helper or a quiet one, which its name decides for good. It has subjects, greetings, answers and reactions of its own, and some kinds talk more than others.
- **Conversations that go back and forth**. Some are written out from start to end (`ChatDialoguePercent`, 40 by default). In the others two or three bots agree, ask on or argue. Some openers get no answer (`ChatBanterPercent`) and some get one a minute late.
- **Stories** (`ChatStoryPercent`, 30 by default). A bot tells what it went through in the last 40 minutes, such as a death, a fight with a player, a boss, a dungeon, a sold pack, a house, new gear or a duel. Bots that were there join in. A kind of story comes up again after 12 minutes at the earliest.
- **Each channel has its own talk**. Offers and haggling in trade chat (`ChatTradeIntervalSeconds`), calls in the channel for groups (`ChatGroupFindIntervalSeconds`), 0 turns either off. These offers are only talk and are settled within the conversation.
- **Real offers in trade chat**. A bot advertises what it just put on the auction house and mentions what it bought there (`AuctionAdvertPercent`, 70). It asks for materials its recipe lacks and for what it saves for (`ChatWantedIntervalSeconds`, 150, per zone), at a price it really pays at the auction house. It answers a player who sells what it looks for, or who looks for something that is on the auction house.
- **Real calls in the channel for groups**. Bots that are about to form a party find each other there first. A bot without company looks for a group (`ChatLookForGroupIntervalSeconds`, 240, per zone). Bosses, rifts and war raids are called out there as well as in faction chat. A player who answers with a short line such as "inv" or "me" gets a whisper and an invite, and is told when the group falls through.
- All of this is only written where a player can read it. `ChatBusinessGapSeconds` (25) is the least time between two such bots in the same zone and channel.
- **Gossip in faction chat** (`ChatGossipPercent`, 35 of the conversations there). Bots praise or run down other bots and guilds, in general or for something they really did lately. The one it is about, or a member of the guild, often answers. Opinions never change, and all members of a guild think the same of another guild. `ChatGossipNegativePercent` (45) is the share of bad opinions. Nothing bad is ever said about players or guilds with a player in them.
- **Party and raid chat** in groups with a player (`ChatPartyPercent`, `ChatPartyIntervalSeconds`). Remarks about pulls, low mana, low health, a fallen member, a won fight and rolls. Lines that are no orders get an answer now and then.
- **Only the task in a group with a player** (`ChatPartyFocus`, on by default). A bot in a party or raid with a player leaves all small talk, gossip and trade talk in every channel to other bots. It speaks about the pull, the target, dodging and interrupting, supplies, a missing tank or healer, the boss, the monsters around and what the player's quest wants from them. It still answers orders, questions about the game, trades and duels. With the switch off groups get small talk between fights again (tried in the test bench, not yet in game).
- **Players are remembered** (`ChatRememberPlayers`) until the server stops. A bot greets a player by what they did together last, a group, a trade or a duel. Bots notice when a player is back after more than ten minutes or gains a level.
- **Legends** (`ChatLegendGuilds`, "Coalition" by default, and `ChatLegendGameMasters`). Bots are in awe of members of these guilds and of players with the [GM] tag in chat. They speak to them, whisper about them, tell the faction now and then and cheer when they are back. `ChatLegendIntervalSeconds` (180) is about the time between two reactions to the same player, 0 turns it off. Bots of the same guild stay calm, and nobody who is invisible or in stealth is pointed out.
- **Rhythm of the day** (`ChatDailyRhythm`) by the clock of the server. Busy in the evening, quiet at night and in the morning, and livelier for a few minutes after a big event.
- Answer players' greetings, questions, group requests and whispers. They also react now and then to a sentence about nothing in particular. A call for a group works in the channel for groups as well.
- Each bot has its own typing style: lowercase, capitalized, proper, or loud. Some shorten words, trail off, send a sentence in two messages or make typing mistakes and correct them (`ChatTypingHabits`). Answers from the game data are always typed correctly.
- Trash talk, meme lines and kill taunts.
- Event lines for duels (accepted, declined, won, lost, draw), party join and leave, close calls, level-ups, finished quests and deaths.
- Answer "where is X", "what drops X" and "who gives X" from the server's own game data, with direction and distance.

## Economy (untested)

- List items from their bag on the auction house, the kind it is shortest of first, and gather or make goods that are missing there (`AuctionStockGoods`, untested in game). That covers armor, weapons, jewelry, instruments, food, drinks, potions, furniture, tools, seed bundles, gems and materials.
- Open coinpurses and unidentified items that hold money or something to sell (`OpenBoxes`, untested in game).
- Buy and bid on lots, players' lots first.
- Empty their mailbox of auction items and money.
- Advertise most lots in trade chat, see Chat.
- Walk to a merchant, auctioneer or mailbox in town when it is time, and idle there with emotes (`Errands`, `TownIdle`).
- Buy the materials they lack for a recipe from buyouts on the auction house, within `CraftMaterialMaxMarkupPercent` of the usual value (`CraftBuyMaterials`).
- Put what they crafted for sale on the auction house before anything else, priced at the lowest buyout already there or the usual value, whichever is higher.

## World activities (untested)

- **Trade pack runs**: get a pack, carry it to a trader in another zone, sell it and collect the payment mail (`PackRuns`).
- **Making packs**: a bot buys the materials and makes the pack at a specialty workbench within `PackBenchMaxDistance` (`PackCraft`). Where that does not work out it is handed the pack (`PackHandOut`).
- **Farm wagons**: `PackCartPercent` of bots from level `PackCartMinLevel` call a wagon, load the pack and drive it to the trader (`PackCarts`, `GiveCarts`, `PackCartPrice`, `PackCartSpeed`).
- **Full loads**: a bot with a wagon takes up to `PackCartLoad` packs at once, one on its back and four on the wagon, as many as it has the money and labor for. It gets off at the trader and sells one after the other. A loaded wagon drives through water up to `PackCartFordDepth` deep (untested in game).
- **Sea trade**: `SeaRunPercent` of bots from level `SeaRunMinLevel` take their pack over the sea when both traders are near a harbor. They call a clipper, steer it around land and other obstacles and swim ashore (`SeaRuns`, `SeaRunMaxActive`, `SeaRunMinDistance`, `SeaRunMaxDistance`, `GiveShips`, `ShipPrice`). `/bot info sea` counts the voyages.
- **Carriages and airships**: bots wait at a stop or climb the tower, ride along and get off where they want to go (`TravelRides`, `TravelRidePercent`, `TravelRideMaxWaitSeconds`).
- **Honor and badge shops**: bots spend honor on gear and potions and vocation badges on scrolls (`HonorShop`, `BadgeShop`, `HonorSaveForGear`, `HonorPotionsPerTrip`, `BadgeScrollStock`, `PointShopCheckMinutes`).
- **Music and chairs**: a bot with an instrument plays a tune players nearby can hear, and bots in town sit down on free chairs and benches (`TownMusic`, `TownMusicSound`, `TownSongs`, `TownSit`, `TownSitPercent`).
- **Farming**: plant seeds on public farms, come back and harvest when they are grown; labor is kept above `LaborReserve` (`Farm`).
- **Crafting**: every `CraftCheckMinutes` a bot looks through its bag for a recipe it has the materials and the vocation skill for, travels to the nearest workbench of the right kind within `CraftMaxDistance` and makes up to `CraftMaxBatch` batches (`Crafting`). The same recipes turn ore into ingots, logs into lumber and hides into leather.
- **What gets crafted**: gear the bot would wear and potions or food it is short of come first, then recipes of its favourite vocation (fixed by its name), then whatever sells for `CraftMinProfitPercent` more than its materials at auction house prices (`CraftForSale`). Materials of the chosen recipe are kept out of junk selling and auction listings.
- **Own land**: from level `LandMinLevel` a bot with enough money walks to a housing area within `LandSearchRadius`, finds a free place and puts down the cheapest design that needs no building materials (`Land`, `LandDesignId` to choose one). All bots together hold at most `LandMaxPlots` plots.
- **Tax**: bots pay the tax bills for their land from their own money (`LandPayTax`). A bot that cannot pay loses the plot like a player would.
- **Gardens, trees and livestock**: a bot with a farm plot plants there instead of on a public farm, up to `LandMaxPlants`, with saplings (`LandTrees`) and animals (`LandLivestock`) next to crops (`LandGarden`).
- **Tending animals**: bots feed, shear, milk and butcher their animals with the husbandry skills the game offers on them, and are given the feed a skill uses up for the price of the item (`FarmGiveFeed`).
- **Houses**: `LandHousePercent` of bots (fixed by name) put down a house design in place of a farm and raise it with building packs, `LandBuildPacksPerVisit` at a time, coming back every `LandCheckMinutes` until it stands (`LandHouses`, `LandHouseDesignId` to choose the design). The packs are handed to the bot for the price of the item or `LandPackPrice`.
- **Decorating**: once the building stands a bot sets up to `LandMaxDecor` garden decorations on its land, one every `LandDecorMinutes` or so, each costing at most `LandDecorMaxPrice` (`LandDecorate`).
- **Gliders**: every bot gets a glider and glides down from heights on long trips, and sometimes for fun near players (`Gliders`).
- **Travel**: a map of towns and places built from the game data; long trips go from place to place instead of in a straight line (`Travel`).
- **Level spread**: new bots can start at a range of levels, with skill trees, gear and a place that fits their level (`SpreadLevels`, `SeedMinLevel`, `SeedMaxLevel`; default is level 1).

## Water and teleporting (untested)

- Bots swim at the top of deep water instead of walking over the sea bed (`Swim`, `SwimSpeed`, `SwimMinDepth`), and leave their mount at the shore.
- **Rowboats** (`Rowboats`): a bot takes the free passenger seat in the boat of whoever it follows and gets out when its leader does. Without a free seat, or on a trip of its own over more than `RowMinDistance` of open water, it calls its own rowboat, rows across and sends the boat away at the shore (`GiveRowboats`, `RowMaxActive`). `/bot info sea` counts the trips.
- A bot dives only for the last stretch to a target or a goal under water, and goes back up for air when its breath runs low (`SwimSurfaceBreathPercent`).
- Some bots go fishing at a shore near them: they take out a rod, cast the game's fishing skill into the water for a few minutes and put their weapon back (`Fishing`, `FishingPercent`, `FishingSessionMinutesMin/Max`, `FishingBreakMinutesMin/Max`, `FishingGiveGear`).
- **Sport fishing** (`SportFishing`, `SportFishingPercent`, `SportFishingMinLevel`, `SportFishingRadius`, `SportFishingMaxFish`): a bot goes to a lake with a school, wakes it with bait, casts a lure, answers what the big fish does with the right skill, and carries the catch to a fish stand.
- Recall is cast for real, with the cast bar players see (`TravelRecall`, `TravelRecallCast`).
- On long trips a bot opens a portal to a return point of its faction with Hereafter Stones and steps through, and the portal stays open for players near it (`TravelPortals`, `TravelPortalMinSavedSeconds`, `TravelPortalCooldownMinutes`, `TravelPortalGiveStones`).
- A bot the game teleported and then holds still, waiting for a client to confirm, is released after a few seconds.
- `/bot info` shows a `Water:` line and counts recalls, portals and refused teleports on the `Travel:` line.

## PvP and survival (untested)

- Run from a fight they are losing: low health, too many attackers or a much higher enemy (`Flee`). The way never leads close to other mobs that would attack.
- In a party nobody runs away. A hurt damage dealer goes behind its healer when there is one in reach and the way is free, everyone else stays and fights (untested in game).
- Come back from a death with full health (`ReviveFullHealth`). A bot that dies `DeathLoopCount` times in `DeathLoopMinutes` stops running back: it hunts around its revive point for `DeathLoopRestMinutes` and drops its quest, or goes to its race's starting place when it died next to the revive point itself.
- Take a revive on the spot only when somebody cast it, and not again and again at one place. The free revive the game offers below level 10 leaves one percent of health, so bots go to the revive point instead.
- Get off a mount or wagon the world has lost and walk on. `/bot info travel` counts these as "lost by the world".
- Give a quest up when using its objects does not help, after 3 refused or 15 useless uses.
- Give up on an enemy whose health has not reached a new low for `GiveUpFightSeconds`, or that would take longer than ten minutes to kill at the current pace, and leave it alone for ten minutes. Bots do not fight training dummies, monsters far above or below them, or monsters that have despawned. A player who leads a bot can still have it hit a dummy.
- A bot that achieves nothing and does not leave its surroundings for `StandstillMinutes` drops what it is doing and travels to a place of its level. If it gets nowhere again, it is put at another one. The log names what it was doing, `/bot info travel` counts both cases.
- A mob fighting next to a dead bot more than `StrayMobDistance` meters from where it belongs is sent home (`SendStrayMobsHome`).
- Ranged bots can step back from a melee enemy (`Kite`, off by default).
- Defend themselves against players (`PvpDefend`). Attack enemy-faction players in conflict zones only with `Pvp` on (off by default). While a zone is in conflict or at war they also stop for enemies on the way to something else.
- Help someone of their own side nearby who is attacked by a hostile player (`PvpAssist`). Every bot that helps goes for the same attacker, the weakest one. Not against attackers more than `PvpAssistMaxLevelsAbove` levels above the bot, and not against other bots unless `PvpBotsFightBots` is on.
- Arena (`Arena`). When a player waits in an arena queue, bots of a fitting level join it until the match is full, accept the invitation, fight whoever they may attack inside and come back when it ends. With `ArenaBotsAlone` they also fill matches among themselves. In the Sparring and Skirmish Arena they get the role that fits their trees and weapons when the gates open.

## Crime, trials and war zones (untested)

- **Arrest**: a wanted bot that a player or another bot kills is arrested by the game like anyone else. It waits in the cell, then asks for a trial (`TrialPercent`) or pleads guilty, stands in the dock, defends itself in trial chat, sits out its jail time and goes back to where it was (`Justice`).
- **Jury duty**: `JurorPercent` of bots from level `JurorMinLevel` take a free jury seat at a trial of their faction, at most `JuryMaxBots` per jury. They confirm the record and vote, harder the more crimes are on record and "not guilty" `JuryMercyPercent` of the time.
- **Reporting**: a bot notices footprints and bloodstains within `ReportCrimeRadius` meters, walks up to `ReportCrimePercent` of them and reports them (`ReportCrimes`). The game only takes a report from somebody next to the evidence.
- **Questioning in court** (`/trial` chat, untested): the bot in the dock says whether it is innocent or guilty of what is on its record (`CourtAdmitPercent` admit it). Then each bot on the jury asks `CourtQuestions` questions about the crimes, with the stolen thing, the victim and the zone by name, and gets an answer that fits. The defendant also answers players who ask in trial chat and has the last word before the vote. A player in the dock is questioned the same way, a juror waits up to 40 seconds for each answer. The jury confirms the record when all questions are asked, after three minutes at most. Nothing is said while no player is online (`CourtChat`). Each courtroom has its own trial chat now.
- **Trials in faction chat**: faction chat goes off at every stage of a trial. `TrialChatPercent` of the faction's bots, at most `TrialChatMaxLines` per stage, shout things like "GUILTY", "free <name>" and remarks about the jail time, spread over most of a minute. The bot on trial complains about its arrest, its sentence, its time in jail (every `JailChatMinutes`) and its release, and jurors remark on their vote (`TrialChat`, `TrialChatOwnPercent`).
- **Theft**: `ThiefPercent` of bots look for ripe crops of others on open ground within `ThiefSearchRadius` meters and take them, which leaves footprints. They only rob other bots unless `ThievesRobPlayers` is on. So that there is something to steal, a bot without a public farm near plants on open ground `FarmOpenGroundPercent` of the time.
- **Assault and murder**: `OutlawPercent` of bots from level `OutlawMinLevel` attack a bot of their own side about every `OutlawPauseMinutes` minutes, in zones that do not protect the victim and are not at peace. They leave players alone unless `OutlawsAttackPlayers` is on, and do not start or go on with a player within 25 m who could be hit.
- **Hunting the wanted**: `HunterPercent` of the other bots attack wanted bots of their own side (`HuntWanted`), which is how those get arrested. Wanted players are left alone unless `HuntWantedPlayers` is on. A wanted bot fights back.
- **Jail time**: a bot sits at most `MaxJailMinutes`, anybody at most `Justice.MaxJailMinutes`.
- **Rules for everybody**: hitting or killing somebody who is wanted or flagged is no crime, killing in self-defence is none either. No zone protects a wanted character from its own side. After the arrest the law protects it again.
- **War zones**: when the zone a bot is in goes to war, `WarZoneLeavePercent` of the bots that do not fight players walk to the nearest place of their level outside the war. Bots that fight players, and bots above level `WarZoneStayAboveLevel`, stay (`WarZones`). Honor for kills and the honor lost on a death in a war zone are the game's own rules and apply to bots as they are.
- **Kills lead to war**. Kills between players count in contested zones now and push them from tension towards a conflict, a war and then peace. `World.ConflictKillRate` says how much one kill counts for. The game asks for 250 kills in one zone, with 5 it takes about 50. Contested zones start at tension after a server start, before they all went to war at once.

## Expeditions and families (untested)

- Bots found expeditions through the real party-and-fee path, fill them, and promote officers (`Expeditions`, 3 per faction by default).
- Accept expedition and family invites from players; greet, congratulate and chat in expedition and family chat when a player is a member.
- Small bot families (`Families`).

## Population

- Periodic refresh (untested). Every 6 to 24 hours a bot logs out and comes back at a higher level, with the skill trees, gear and place of that level. Nothing happens while `SeedMaxLevel` is 1, unless `RefreshGear` is on.
- `/bot add`, `/bot populate` and `/bot remove` (verified).
- `/bot seed`: bots of every playable race at their starting places, each with its own face (untested).
- Target population that the server fills by itself after a start (untested). New bots go to the race with the fewest bots, so raising `TargetPopulation` also evens out a population that leans to one side. Those above `OnlineTarget` wait offline for their turn.
- Online limit with rotating sessions, so different bots are on over a day (untested).
- Load control: when the bot loops get busy, bots that no player can see move and think less often, down to `MinActivityPercent` (untested).
- Watchdog: a bot loop or the loop of the monsters that does not come back for 5 seconds is logged with where it stopped, and shows as `STUCK` in `/bot info`. After 30 seconds the stacks of the server are saved when `dotnet-stack` is installed.

## Admin tools

- `/bot list`: every bot and what it is doing.
- `/bot info`: counters (in several messages) for routes, quests, gathering, gear, skills, chat, auctions, mounts, gliders, flee, PvP, battles, pack runs, deaths, parties, tactics, travel, errands, farming, levels, expeditions, population and tick cost.
- `/bot info <name>`: everything about one bot.
- `/bot info server`: how long the server loops take, their worst pass of the last minute, and what they waited for (untested).
- `/bot login`, `logout`, `here`, `follow`, `goto`, `stop`, `attack`, `grind`.
- About 200 settings in the `Bots` config section to turn each feature on or off and tune it.

## Not built yet

- Sport fishing on the sea. Bots only fish in lakes.
- Several packs on one ship. The clippers of the bots have no room for packs.
- Furniture inside a house (bots only decorate the garden).
- Bounties, castles and sieges. Bots take no part in them.
- A player's own other characters as bots.
- Showing up in the who list (the emulator has no who list yet).
- Other dungeons than the four above, and boss rules for them (`BossRules` is empty until someone fills in the NPC and skill ids).
- Standing behind a boss or at a set place in the room.
