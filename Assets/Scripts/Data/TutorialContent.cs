using System.Collections.Generic;
using System.Linq;
using UnityEngine;

/// <summary>One step of a guided tour: what to highlight (a UI object found by name) and what to say.</summary>
public class TutorialStep
{
    /// <summary>Object to highlight, by name, with optional parents before it ("Showcase/Name" = a "Name" inside "Showcase"). Null = a centred message.</summary>
    public string target;
    public string title;
    public string text;
    /// <summary>The player has to click the highlighted object to go on (only for harmless clicks: opening a panel).</summary>
    public bool click;
    public TutorialStep(string target, string title, string text, bool click = false) { this.target = target; this.title = title; this.text = text; this.click = click; }
}

/// <summary>A heading and a paragraph of the tutorial book.</summary>
public class TutorialSection
{
    public string heading, body;
    public TutorialSection(string heading, string body) { this.heading = heading; this.body = body; }
}

/// <summary>One tutorial: a guided tour on one screen and its pages in the tutorial book.</summary>
public class TutorialDef
{
    public string id, title, scene, summary;
    public Color color = new Color(0.55f, 0.35f, 0.95f);
    /// <summary>False: the tour can't be opened from the menu (a battle costs stamina); it starts in the next battle instead.</summary>
    public bool startFromMenu = true;
    public List<TutorialStep> steps = new List<TutorialStep>();
    public List<TutorialSection> book = new List<TutorialSection>();
}

/// <summary>
/// Every tutorial of the game. Numbers come from the live rules (GameRules, buffs, configs), like the Library,
/// so the text stays right when the balance changes. Targets are object names from the screens' BuildLayout code.
/// </summary>
public static class TutorialContent
{
    static string Pct(float f) => (f * 100f).ToString("0.#") + "%";

    public static List<TutorialDef> All
    {
        get
        {
            var list = new List<TutorialDef> { Menu(), Town(), Tower(), Character(), Map(), Battle(), Collection(), Gacha(), Shop(), Buffs(), Library(), Farm(), Hidden(), Boss(), Minigames(), Settings() };
            return list;
        }
    }

    public static TutorialDef Find(string id) => All.FirstOrDefault(t => t.id == id);

    /// <summary>The tour offered on the first visit of a scene (null if none).</summary>
    public static TutorialDef ForScene(string scene) => All.FirstOrDefault(t => t.scene == scene && t.id != "settings");

    static TutorialStep S(string target, string title, string text, bool click = false) => new TutorialStep(target, title, text, click);
    static TutorialSection B(string heading, string body) => new TutorialSection(heading, body);

    // ------------------------------------------------------------------ main menu

    static TutorialDef Menu() => new TutorialDef
    {
        id = "menu", title = "Getting started", scene = SceneNames.MainMenu, color = new Color(1f, 0.35f, 0.62f),
        summary = "What AniGame is about, the main menu and where every module is.",
        steps =
        {
            S(null, "Welcome to AniGame!", "In AniGame you collect ONE character: your own hero. Every card you get is that hero at a different rarity, with its own stats, element and talent.\n\nYou climb 100 locations (LOCs) of anime enemies, make your cards stronger and build the best fighter you can."),
            S("CurrencyBar", "Your resources", "Gold, Diamonds, Fusion / Element / Talent / God Orbs and Stamina. They are at the top of every screen. Hover one to see what it is for."),
            S("CurrencyBar/Stamina", "Stamina", $"Every fight costs {GameRules.StaminaCost} stamina (max {PlayerProfile.MaxStamina}). It comes back by itself: +{PlayerProfile.StaminaPerTick} every 5 minutes, even while the game is closed, +{GameRules.StaminaNewFloor} for each new floor you beat and a full refill when a new LOC opens."),
            S("PlayButton", "PLAY", "Teleports you to the Spire in town: pick a LOC, then a floor, choose which build fights and FIGHT. Every win gives gold, sometimes a card or a Fusion Orb.\n\nThis is the button screen in YOUR HOUSE: every module button teleports you to its building in town (SETTINGS opens here). BACK or Escape returns to town."),
            S("CardsButton", "COLLECTION", "All your cards. This is where you make them stronger: reroll stats, element and talent, fuse 3 cards into a higher rarity, put your best cards into slots and clone builds you want to keep."),
            S("FarmButton", "FARM", "Makes fragments, gold, card materials, orbs and diamonds every hour, even while the game is closed. Collect before the storage is full, and upgrade it with fragments."),
            S("GachaButton", "GACHA", "Card packs. Gold packs are the only source of Diamonds; Diamond packs give high rarity cards and sometimes a God Orb."),
            S("ShopButton", "SHOP", "Buy Fusion, Element and Talent Orbs with gold."),
            S("BuffsButton", "BUFFS", "Permanent upgrades bought once with gold or diamonds: better fusion, more loot, more gold, more stamina, combat bonuses."),
            S("LibraryButton", "LIBRARY", "The full guide with every number of the game: talents, elements, odds, costs, rules. Search it any time."),
            S("CharacterButton", "CHARACTER", "Change your hero's name and picture. Every card follows, except cards you gave their own name or picture."),
            S("SaveDataButton", "SETTINGS", "Sound, graphics, and EXPORT / IMPORT SAVE to move your progress to another PC."),
            S("HiddenButton", "HIDDEN LOCATION", $"A 3v3 mode: your 3 build slots against teams of 3 legendary anime characters. Opens when you own {GameRules.HiddenUnlockCards} Mythic or God cards."),
            S("BossButton", "BOSS", $"Your 3 build slots against one huge boss. Bosses give God Orbs and materials. Opens with {PlayerProfile.BossUnlockGodCards} God card."),
            S("MinigamesButton", "MINIGAMES", "Quick games (Flappy Hero, Quiz, Lucky 777, Roulette...) with prizes. Play one, then wait for the cooldown."),
            S("SlotShowcase", "Your builds", "Your 3 build slots. Each slot holds one card (a card can be in one slot only). You choose which slot fights before every battle."),
            S("TutorialButton", "Tutorials", "Every module has its own tour like this one, plus the TUTORIAL book to read everything again. Each tour gives a small reward the first time.\n\nGood next step: open COLLECTION, then PLAY your first floor."),
        },
        book =
        {
            B("The idea", "AniGame is an anime card battler. You create one character (your hero) and every card you ever get is that hero at some rarity: Common, Uncommon, Rare, Super Rare, Ultra Rare, Epic, Legendary, Mythic and God. Cards only differ by rarity and by their build: the Roll on each stat, the element and the talent."),
            B("The loop", "1. Fight floors on the map with your best build to earn gold, cards and orbs.\n2. Use gold on packs, orbs and rerolls; fuse cards to raise their rarity.\n3. Put your best cards into your 3 slots (clone a build to keep it while you reroll) and push further LOCs.\n4. Late game: Hidden Location (3v3), Boss gates, God Orbs on your God card."),
            B("Currencies", $"Gold: from every win, packs and dismantling. Diamonds: only from gold packs (and some buffs/prizes); spent on diamond packs, buffs and build slots. Fusion Orb ({GameRules.FusionOrbPrice:N0} gold): fusion. Element Orb ({GameRules.ElementOrbPrice:N0}): reroll the element. Talent Orb ({GameRules.TalentOrbPrice:N0}): reroll the talent. Clone Orb ({GameRules.CloneOrbPrice:N0}): copy a card into a frozen clone. God Orb: never sold; +1% to every stat of a God card ({Pct(GameRules.GodOrbSuccess)} chance per orb, max +{GameRules.GodOrbMaxStacks}%)."),
            B("Stamina", $"A fight costs {GameRules.StaminaCost} stamina, max {PlayerProfile.MaxStamina}. +{PlayerProfile.StaminaPerTick} every 5 minutes (also while the game is closed), +{GameRules.StaminaNewFloor} for a new floor, full refill when you open a new LOC. Buffs can raise the max and the regeneration."),
            B("Where to start", "1. Take the COLLECTION tour and look at your first card.\n2. PLAY: fight LOC 1 floor 1 and keep going.\n3. Spend your first gold on a Common or Rare pack and some Fusion Orbs.\n4. Fuse duplicates into higher rarities and put your best card in slot 1."),
        }
    };

    // ------------------------------------------------------------------ town

    static TutorialDef Town() => new TutorialDef
    {
        id = "town", title = "The town", scene = SceneNames.Town, color = new Color(0.35f, 0.75f, 0.4f),
        summary = "A walk past every building: what each one is for and how to get in.",
        steps =
        {
            S(null, "Welcome to town!", "This is your hub and you are the knight. Walk with WASD or the arrow keys (hold Shift to run), or click the ground and your hero walks there.\n\nEvery building is one part of the game. Let's visit them!"),
            S("world:tower", "The Spire", "The tall clock tower holds the 100 LOCs, one per floor (LOC 1 at the bottom). Go in, pick a LOC, read its enemies and FIGHT with one of your builds.\n\nBeat the last stage of a LOC to open the next floor (and refill your stamina)."),
            S("world:house", "Your house", "The button screen: every building of the town as a button. Click one and you teleport straight to that building, which opens by itself. It also has SETTINGS, RESET SAVE and QUIT.\n\nMENU (top left) or Escape opens it from anywhere in town."),
            S("world:chest", "The card chest", "Your card collection. Every card is your hero at some rarity: reroll its stats, element and talent, fuse 3 cards into a higher rarity, clone builds you like and put your best cards into your 3 slots. The chest opens by itself when you walk up to it."),
            S("world:storage", "The Storage", "The settings: music and sound volume, graphics, full screen, and EXPORT / IMPORT SAVE to move your progress to another PC."),
            S("world:guild", "Adventurers' Guild", "Your hero's name and picture. Every card you own follows them, except cards you gave their own name or picture."),
            S("world:stall", "The Merchant", $"Buys you orbs with gold: Fusion Orbs ({GameRules.FusionOrbPrice:N0}) for fusion, Element Orbs ({GameRules.ElementOrbPrice:N0}) and Talent Orbs ({GameRules.TalentOrbPrice:N0}) to reroll a card's element or talent."),
            S("world:shrine", "Fortune Teller's Tent", "The card packs. Gold packs are the only way to get Diamonds; Diamond packs give high rarity cards and sometimes a God Orb."),
            S("world:enchant", "Wizard's Hut", "Permanent buffs, bought once with gold or diamonds: better fusion, more loot and gold, more stamina, combat bonuses."),
            S("world:library", "Library", "The full guide with every number of the game: talents, elements, odds, costs and rules. Search it any time."),
            S("world:barn", "Farm", "Makes fragments, gold, card materials, orbs and diamonds every hour, even while the game is closed. Collect before its storage is full, and upgrade it with fragments."),
            S("world:tent", "Toy Maker", "The minigames: Flappy Hero, Anime Quiz, Lucky 777, Roulette, Higher or Lower and Memory Match, with prizes. Play one, then wait for the cooldown."),
            S("world:board", "School", "Every building's guided tour and the tutorial book. The guide standing next to it gives tips: walk up to them and press E."),
            S(null, "The open world", "Past the town the world never ends: forests, hills and animals, built around you as you walk (every save has its own map).\n\nTravellers wait out there. Walk up and press E to hear their story and see their cards. The farther from town, the stronger they are and the better they pay. Fights are free: beat one and they leave the world for good."),
            S(null, "The Old Mine", $"Far to the east (follow the road out of town for about 70 tiles): boss fights, your 3 build slots against one huge boss. Bosses give God Orbs and materials. Sealed until you own {PlayerProfile.BossUnlockGodCards} God card. The map shows the way."),
            S(null, "Hidden Portal", $"Far to the north (take the north road for about 70 tiles): the floating crystal leads to the Hidden Location, 3v3 battles against legendary anime teams. It wakes up when you own {GameRules.HiddenUnlockCards} cards of Mythic rarity or higher. Some travellers fight 3v3 too, with the same rule."),
            S(null, "Getting in", "Walk up to a building, from any side, and press E (or Space). Or click it: your hero walks over and goes in. BACK or Escape brings you back to where you were.\n\nLittle signs over buildings show what needs you: the farm's fill (FULL! = collect it), READY over the Toy Maker, NEW tours over the School."),
            S("MiniMap", "The map", "The red dot is you and the white box is what you see. (x, y) is your tile: x grows to the east, y to the north, (0, 0) is the south-west corner."),
            S("CurrencyBar", "Your resources", "Gold, Diamonds, orbs and Stamina, always at the top. Hover one to see what it is for."),
            S("TopBar/BackButton", "Menu", "Opens the button screen (the same as walking into your house). Escape opens it too.\n\nGood first step: walk north into the Spire and fight LOC 1!"),
        },
        book =
        {
            B("Controls", "WASD / arrow keys: walk. Shift: run. E, Space or Enter: go into the building (or talk to the person) in front of you. Click the ground: walk there. Click a building: walk to its door and go in."),
            B("Buildings", "The Spire (the tall clock tower): the 100 LOCs, one per floor. Your House: the button screen (teleports you to any building). Card Chest: your collection. Storage: settings. Adventurers' Guild: your character. Merchant: shop. Fortune Teller's Tent: card packs. Wizard's Hut: buffs. Library: the guide. Farm: the resource farm. Toy Maker: minigames. The Old Mine: boss fights (sealed until you own a God card). Hidden Portal (the floating crystal): the 3v3 Hidden Location (asleep until you own " + GameRules.HiddenUnlockCards + " Mythic+ cards). School: tutorials."),
            B("The button screen", "YOUR HOUSE, MENU (top left) or Escape opens the button screen: every building as a button. Clicking one teleports you to that building in town and it opens by itself. SETTINGS, RESET SAVE and QUIT stay there. BACK or Escape returns to town."),
        }
    };

    static TutorialDef Tower() => new TutorialDef
    {
        id = "tower", title = "The Spire", scene = SceneNames.Tower, color = new Color(0.45f, 0.6f, 0.95f),
        summary = "The 100 LOCs as the floors of one tower.",
        steps =
        {
            S(null, "The Spire", "Every floor of this tower is one LOC, LOC 1 at the bottom and LOC 100 at the top. Scroll up and down with the mouse wheel or by dragging."),
            S("CurrentFloor", "You are here", "Your hero stands on the highest LOC you have opened. Green floors are cleared, dark floors are still locked."),
            S("CurrentButton", "Jump back", "Scrolls back to your current LOC."),
            S("TowerScroll", "Pick a floor", "Click an open floor to see its stages, read the enemies and FIGHT. Beat the last stage of a LOC to open the next floor."),
        },
        book =
        {
            B("Floors and LOCs", "The Spire has one floor per LOC. A LOC opens when you beat the last stage of the LOC below it, and that also refills your stamina."),
            B("Getting there", "Town > the tall tower north of the plaza. BACK on the location map brings you to the Spire, BACK in the Spire to the town."),
        }
    };

    // ------------------------------------------------------------------ character

    static TutorialDef Character() => new TutorialDef
    {
        id = "character", title = "Your character", scene = SceneNames.Character, color = new Color(1f, 0.55f, 0.8f),
        summary = "Name your hero and choose its picture. Every card you collect is this character.",
        steps =
        {
            S("Preview", "Your hero", "This is how your cards look. Every card you collect is this character at some rarity, so pick a name and a picture you like."),
            S("NameInput", "Name", "Type your hero's name (up to 20 letters). Cards you renamed yourself in the collection keep their own name."),
            S("Import", "Picture from your PC", "Choose a PNG or JPG on your computer. It is cropped to the card shape automatically."),
            S("Gallery", "Anime gallery", "Or pick a portrait from the built-in gallery of anime characters. You can search by name or anime."),
            S("PathInput", "Path or link", "You can also paste a file path or an image URL, then press LOAD."),
            S("Save", "Save", "Saves the name and picture. Every card updates at once, except cards you gave their own name or picture (click a card's name in the collection)."),
        },
        book =
        {
            B("One character", "AniGame has one collectible character: yours. Cards from floors, packs and prizes are all your hero, at the rarity they dropped, with random stats, element and talent."),
            B("Changing it later", "Main menu > CHARACTER changes the name and picture any time. It is only cosmetic: stats never change."),
            B("Single cards", "In the COLLECTION, click a card's name to give that one copy its own name and picture. The Character screen then no longer changes that copy (only what it didn't get itself)."),
        }
    };

    // ------------------------------------------------------------------ map

    static TutorialDef Map() => new TutorialDef
    {
        id = "map", title = "World map and floors", scene = SceneNames.LocationMap, color = new Color(0.25f, 0.65f, 1f),
        summary = "How LOCs and floors work, reading the enemy, choosing a build and starting a fight.",
        steps =
        {
            S("LocationsPanel", "Locations (LOCs)", "100 LOCs, each with its own anime. A LOC opens when you beat the LAST floor of the one before, and that also refills your stamina."),
            S("FloorsPanel", "Floors", "Each LOC has several floors that you beat in order. Cleared floors stay open: you can replay them any time for gold and drops."),
            S("EnemyPanel", "The enemy", "The floor's enemy card: its rarity, element, stats and talents. Read it before you fight!"),
            S("EnemyInfo", "Stats and rewards", $"Enemy HP / ATK / DEF / SPD and what a win pays: gold (20 x LOC + 5 x floor), a {Pct(GameRules.FusionOrbDropChance)} Fusion Orb chance and a chance to get a card of your hero at the enemy's rarity."),
            S("SlotLabel", "Choose your fighter", "Pick which build slot fights. Use the slot whose element beats this enemy (see the Library > Elements) or whose talent counters it."),
            S("FightButton", "FIGHT", $"Starts the battle for {GameRules.StaminaCost} stamina. Battles are automatic: your card's stats, element and talent decide the result."),
            S("CardsButton", "Need more power?", "Jumps to your collection to reroll or fuse before you try again."),
        },
        book =
        {
            B("Progress", "Floors are fought in order. Beating a floor for the first time gives +" + GameRules.StaminaNewFloor + " stamina; beating the last floor of a LOC opens the next LOC and refills your stamina."),
            B("Rewards", $"Every win (not only the first) pays gold: 20 x LOC + 5 x floor. There is a {Pct(GameRules.FusionOrbDropChance)} chance for a Fusion Orb and a chance to get a card of your hero at the enemy's rarity (Common {Pct(GameRules.CardDropChance(CardRarity.Common))}, -2% per rarity, at least 1%; God enemies drop no card but have a {Pct(GameRules.GodOrbEnemyDrop)} God Orb chance). A defeat gives nothing."),
            B("Winning tips", "• Element: the right element hits for +25% and takes less damage.\n• Talent: some talents counter others (Purify removes poison and burn, Dispel removes shields...).\n• SPD decides who acts first each round.\n• Losing a lot? Farm earlier floors for gold, fuse, reroll stats, or try another slot."),
        }
    };

    // ------------------------------------------------------------------ battle

    static TutorialDef Battle() => new TutorialDef
    {
        id = "battle", title = "Battles", scene = SceneNames.Battle, color = new Color(1f, 0.45f, 0.25f), startFromMenu = false,
        summary = "How an automatic battle works: HP, mana, talents, elements, speed and the battle log.",
        steps =
        {
            S("PlayerCard", "Your card", "Your fighter, from the build slot you chose. Battles are automatic: you watch, the build decides."),
            S("PlayerCard/HPBar", "HP", "When it reaches 0 the card loses. A light-blue part is a barrier that takes damage first."),
            S("PlayerCard/ManaBar", "Mana and talents", "Mana fills every turn (faster in early rounds). When the bar is full, the card's ACTIVE talent fires. PASSIVE talents work all the time."),
            S("EnemyCard", "The enemy", "Same rules for the enemy. Hover a talent icon to read what it does."),
            S("Matchup", "Element matchup", "Shows who has the element advantage. Advantage = +25% damage; the battle log says SUPER EFFECTIVE, slightly effective, not very effective or barely effective."),
            S("BattleLog", "Battle log", "Every attack, talent, heal and effect, round by round. Read it to understand why you won or lost."),
            S("SpeedButton", "Speed", "Plays the battle at x1 or x1.5."),
            S("PauseButton", "Pause", "Stops the fight so you can read the whole battle log, then RESUME, RETRY or EXIT. Retrying or leaving a paid fight loses its stamina (a retry pays again)."),
            S(null, "Rounds and the end", $"Each round the faster card (higher SPD) acts first. From round {GameRules.EnrageStartRound} both cards enrage (+{GameRules.EnragePercent}% ATK per round)" + (GameRules.HealingFatigueOn ? $", and after round {GameRules.HealingFatigueAfterRound} healing gets weaker every round" : "") + $". After {GameRules.MaxRounds} rounds it's a draw (counts as a loss).\n\nAfter the battle: NEXT floor, RETRY ({GameRules.StaminaCost} stamina) or back to the map."),
        },
        book =
        {
            B("A turn", "Each round both cards act, the one with higher SPD first (ties go to you). A turn: status effects tick (burn, poison, regeneration...), then the card casts its active talent if the mana bar is full, otherwise it attacks."),
            B("Damage", "Damage = (100 x ATK x current ATK + 638,000) / (87 x DEF), times the element bonus. Crits (base 5%) deal x1.35. Evasion (rating 5 = about 5%) dodges normal attacks only; talent damage can't be evaded (except with Counter Stance)."),
            B("Elements", "9 elements. Cycle: Fire > Tree > Rock > Lightning > Water > Fire (+25% on the next one, -25% on the one before). Dark and Light beat each other. Non-Neutral: +12.5% against everything except Neutral; Neutral: +25% only against Non-Neutral. Same element: -12.5%. Full chart: Library > Elements."),
            B("Talents", "Every card has a talent (God cards have an active AND a passive). Actives fire when mana is full; passives always work. Talents get stronger with rarity: +2.5% per rarity, up to +20% at God. Every talent is listed in the Library."),
            B("Long battles", $"From round {GameRules.EnrageStartRound}: enrage (+{GameRules.EnragePercent}% ATK per round for both)." + (GameRules.HealingFatigueOn ? $" After round {GameRules.HealingFatigueAfterRound}: healing fatigue, all healing -{GameRules.HealingFatiguePerRound}% more each round." : "") + $" Round {GameRules.MaxRounds}: draw."),
            B("The tour", "This tour can't be started from the menu, because a battle costs stamina. Press START TOUR here and it will play in your next battle."),
        }
    };

    // ------------------------------------------------------------------ collection

    static TutorialDef Collection() => new TutorialDef
    {
        id = "collection", title = "Collection and upgrades", scene = SceneNames.Collection, color = UIFactory.Accent,
        summary = "Your cards, stats and Rolls, rerolls, build slots, clones, fusion, auto merge, God Orbs, materials and editing a card.",
        steps =
        {
            S("Showcase", "The selected card", "The card you picked in the grid (or a build slot). Rarity, element, POWER, stats and talent. The Roll line shows how lucky its stats are: each stat has a Roll of + or -."),
            S("ShowcaseCard/Name", "Name and picture", "Click the card's name to give this card its own name and picture (from the anime gallery or your PC). Clones are frozen and keep theirs."),
            S("RerollStats", "Reroll stats", "Rerolls all 4 Rolls (HP, ATK, DEF, SPD) for gold. The new roll shows as a preview: keep rolling until you like it."),
            S("RerollElement", "Reroll element", $"Rolls a new element. Uses an Element Orb if you have one, otherwise {GameRules.ElementOrbPrice:N0} gold."),
            S("RerollTalent", "Reroll talent", $"Rolls a new talent. Uses a Talent Orb if you have one, otherwise {GameRules.TalentOrbPrice:N0} gold. On a God card it rerolls both talents. " +
              "In the reroll window, TALENT REROLL offers more for 2 orbs: a God card can keep one talent and reroll the other, and a talent of a series (Solar System, Alchemy...) " +
              "or a species (Overload ATK / Overload DEF) can become a random other talent of it."),
            S("SaveSlot1", "Put in a slot", "One card = one build, in one slot. PUT IN S1/S2/S3 moves the card there. A reroll is only a preview until you KEEP it (the card's slot follows) or DISCARD it; KEEP > S# keeps it and puts the card in that slot."),
            S("Showcase/Lock", "Lock", "Locked cards can't be used as fodder or dismantled. Cards in a build slot are locked automatically."),
            S("Fusion", "Fusion", "Main card + 2 cards of the same rarity + Fusion Orbs = one rarity higher. The main card keeps its Rolls, element and talent. A failed fusion loses the 2 fodder cards and the orbs, never the main card."),
            S("AutoMerge", "Auto merge", "Fuses everything for you, lowest rarity first, up to the rarity and orb budget you choose. Your slotted and locked cards are upgraded first and never used as fodder. Clones are never touched."),
            S("Clone", "Clone", $"Uses 1 Clone Orb ({GameRules.CloneOrbPrice:N0} gold in the shop) to copy this card into a CLONE with the exact same build. Clones can battle from a slot and be sold for {GameRules.CloneSellValue:N0} gold, nothing else: no rerolls, God Orbs, fusion, renaming or materials. Clone a build you like, then keep rerolling the original."),
            S("GodOrb", "God Orb", $"God cards only: {Pct(GameRules.GodOrbSuccess)} chance to add +1% to every stat, up to +{GameRules.GodOrbMaxStacks}%."),
            S("Dismantle", "Dismantle / sell", $"Turns a card into gold (unlocked with the Salvage Expert buff). On a clone this is SELL CLONE: {GameRules.CloneSellValue:N0} gold."),
            S("RarityFilter", "Filters and sort", "Show only one rarity or element, and sort by power, rarity, newest or best Roll."),
            S("GridScroll", "Your cards", "Click any card to see it above. With many cards, use the < > page buttons next to the card count."),
            S("Materials", "Materials", "Turn cards you don't need into materials: 1 card = 1 material of its rarity. Materials count as fodder for fusion and take no space. AUTO EXCHANGE can do it for every new card up to a rarity."),
            S("SlotBar", "Build slots", $"Your 3 slots (slot 2: {GameRules.SlotUnlockCost(1)} diamonds, slot 3: {GameRules.SlotUnlockCost(2)}). Click one to view and upgrade the card in it. You choose the fighting slot on the map."),
        },
        book =
        {
            B("Card stats", $"Each stat = (100 + Roll) x rarity multiplier (+5% per rarity, up to x1.40 at God). HP = HP stat x {GameRules.HpMultiplier}. Rolls go from -{GameRules.MaxDeviation(0)}/+{GameRules.MaxDeviation(0)} at Common to -{GameRules.MaxDeviation(GameRules.MaxTier)}/+{GameRules.MaxDeviation(GameRules.MaxTier)} at God, on a bell curve: most rolls land near 0, the edges are rare. POWER = HP stat + ATK + DEF + SPD."),
            B("Rarities", "Common > Uncommon > Rare > Super Rare > Ultra Rare > Epic > Legendary > Mythic > God. God is locked until you buy the New Generation buff. Talents get +2.5% stronger per rarity."),
            B("Fusion costs", string.Join("\n", Enumerable.Range(0, GameRules.MaxTier).Select(t => $"{CardStats.RarityName((CardRarity)t)} > {CardStats.RarityName((CardRarity)(t + 1))}: {Pct(GameRules.FusionBaseRate(t))} success, {GameRules.FusionOrbCost(t)} Fusion Orb{(GameRules.FusionOrbCost(t) == 1 ? "" : "s")}"))),
            B("Rerolls", "Rerolls never change a card directly. They make a preview you can keep rerolling; it becomes real when you KEEP it (or KEEP > S#). Every reroll is paid when you press it. Stat rerolls cost gold by rarity (Library > Rerolls)."),
            B("Build slots", "One card = one build, in one slot at most: putting it in another slot moves it. Upgrading the card (reroll, fusion, God Orb) upgrades its slot too. Mark one slot as MAIN: it shows first on the main menu."),
            B("Clones", $"A Clone Orb ({GameRules.CloneOrbPrice:N0} gold) copies a card into a CLONE with the same rarity, stats, element and talent. Clones are frozen: they can only battle (from a slot) and be sold for {GameRules.CloneSellValue:N0} gold. No rerolls, God Orbs, fusion, renaming, fodder or materials. Use one to keep a build you like while you reroll the original."),
            B("Materials and exchange", "MATERIALS / EXCHANGE turns cards into materials (1 card = 1 material of its rarity). Fusion and auto merge use materials before cards. Exchange one card, every unlocked card up to a rarity, or switch on AUTO EXCHANGE so new cards become materials right away."),
            B("Editing a card", "Click the name on the big card: give this card its own name and picture. DEFAULT NAME and CHARACTER PICTURE put back your hero's. Clones can't be edited."),
        }
    };

    // ------------------------------------------------------------------ gacha

    static TutorialDef Gacha() => new TutorialDef
    {
        id = "gacha", title = "Card packs", scene = SceneNames.Gacha, color = new Color(1f, 0.62f, 0.15f),
        summary = "Gold and diamond packs, what is inside, odds and auto exchange.",
        steps =
        {
            S("Pack common", "A pack", "Every pack gives 5 items: item 1 is always a card of the pack's rarity, items 2-5 are rolled from the pack's table (cards, gold, orbs, diamonds)."),
            S("Pack common/Guaranteed", "Guaranteed card", "The rarity of the first card. Every card is your hero with random Rolls, element and talent."),
            S("Pack common/Price", "Price", "Common, Rare and Super Rare packs cost gold. They are the ONLY source of Diamonds."),
            S("Pack common/Odds", "Odds", "Shows the exact chance of every item. There is no pity: no guaranteed prize after bad luck."),
            S("Pack ultrarare", "Diamond packs", "Ultra Rare, Epic and Legendary packs cost diamonds, give better cards and can add a bonus God Orb."),
            S("Pack common/Open", "Open", "Buys and opens the pack with a reveal animation."),
            S("AutoExchangeQuick", "Auto exchange", "Turns new low-rarity cards into materials automatically, so your collection doesn't fill up with Commons."),
            S("MyCards", "Your cards", "Go to the collection to fuse and build with what you got."),
        },
        book =
        {
            B("How packs work", "5 items per pack. Item 1: a card of the pack's rarity. Items 2-5: each rolls the pack's table. Diamond packs can add a bonus God Orb. No pity system."),
            B("Packs", string.Join("\n", Packs.All.Select(p => $"{p.name}: {(p.currency == PackCurrency.Gold ? $"{p.price:N0} gold" : $"{p.price:N0} diamonds")}, guaranteed {CardStats.RarityName(p.guaranteed)} card" + (GameRules.GodOrbPackChance(p.id) > 0f ? $", {Pct(GameRules.GodOrbPackChance(p.id))} bonus God Orb" : "")))),
            B("Diamonds", "Diamonds only come from gold packs (and some buffs and prizes). Higher gold packs give more diamonds per gold."),
            B("Tip", "Turn on auto exchange up to Uncommon or Rare early on: those cards become fusion materials instead of filling your collection."),
        }
    };

    // ------------------------------------------------------------------ shop

    static TutorialDef Shop() => new TutorialDef
    {
        id = "shop", title = "Orb shop", scene = SceneNames.Shop, color = new Color(0.2f, 0.65f, 0.55f),
        summary = "Buying Fusion, Element, Talent and Clone Orbs with gold.",
        steps =
        {
            S("Item Fusion", "Fusion Orbs", $"Needed for every fusion: 1 at Common up to 20 at Mythic. {PlayerProfile.OrbPrice(OrbType.Fusion):N0} gold each."),
            S("Item Element", "Element Orbs", $"Reroll a card's element without paying gold. {PlayerProfile.OrbPrice(OrbType.Element):N0} gold each."),
            S("Item Talent", "Talent Orbs", $"Reroll a card's talent without paying gold. {PlayerProfile.OrbPrice(OrbType.Talent):N0} gold each."),
            S("Item Clone", "Clone Orbs", $"Copy a card into a frozen CLONE (Collection > CLONE). Clones battle and sell for {GameRules.CloneSellValue:N0} gold, nothing else. {PlayerProfile.OrbPrice(OrbType.Clone):N0} gold each."),
            S("Item Fusion/Buy x1", "Buy", "Buy 1, 5 or 10 at once. The price is the same per orb (Merchant's Favor buff: -5%)."),
        },
        book =
        {
            B("Prices", $"Fusion Orb {GameRules.FusionOrbPrice:N0} gold, Element Orb {GameRules.ElementOrbPrice:N0}, Talent Orb {GameRules.TalentOrbPrice:N0}, Clone Orb {GameRules.CloneOrbPrice:N0}. God Orbs are never sold."),
            B("Do I need orbs for rerolls?", "No: an element or talent reroll without an orb costs the orb's price in gold. Buying orbs is useful to plan ahead, or with Merchant's Favor (cheaper orbs)."),
        }
    };

    // ------------------------------------------------------------------ buffs

    static TutorialDef Buffs() => new TutorialDef
    {
        id = "buffs", title = "Buffs", scene = SceneNames.Buffs, color = new Color(0.55f, 0.35f, 0.95f),
        summary = "Permanent upgrades: fusion, collection, economy and combat.",
        steps =
        {
            S("Group Fusion", "Fusion buffs", "Better fusion: higher success, losing fewer fodder cards, a chance to skip a rarity, orbs back."),
            S("Group Collection", "Collection buffs", "More and better loot: card chance, rarer cards, treasure, and New Generation, which unlocks GOD rarity."),
            S("Group Economy", "Economy buffs", "More gold, cheaper shop and rerolls, more stamina and faster regeneration, dismantling."),
            S("Group Combat", "Combat buffs", "Small battle bonuses: evasion, crit, and rare lucky effects."),
            S("Summary", "Buy once, keep forever", "Each buff is bought once with gold or diamonds and works forever."),
        },
        book =
        {
            B("Groups", string.Join("\n", global::Buffs.All.GroupBy(b => b.group).Select(g => (global::Buffs.GroupName(g.Key)) + ": " + string.Join(", ", g.Select(b => b.name))))),
            B("Must-haves", "New Generation (unlocks GOD), the stamina buffs (Potion of Stamina, Stamina Master) and Golden Touch are strong early picks. Every buff and its price is in the Library > Buffs."),
        }
    };

    // ------------------------------------------------------------------ library

    static TutorialDef Library() => new TutorialDef
    {
        id = "library", title = "Library", scene = SceneNames.Library, color = new Color(0.22f, 0.5f, 0.85f),
        summary = "The in-game guide with every rule and number.",
        steps =
        {
            S("Categories", "Topics", "Elements, items, stats and rarity, fusion, rerolls, every talent, buffs, stamina, packs, battle rules and save data."),
            S("Search", "Search", "Type a word (a talent, \"crit\", \"stamina\"...) to find it at once."),
            S("Entries", "Always up to date", "Everything here is built from the game's live rules, so the numbers are always right."),
        },
        book =
        {
            B("What's in it", "Every talent with its exact numbers, the element chart, item uses and prices, the rarity table, fusion and reroll costs, every buff, stamina rules, pack odds and the battle formulas."),
        }
    };

    // ------------------------------------------------------------------ farm

    static TutorialDef Farm()
    {
        var f = FarmConfig.Current;
        return new TutorialDef
        {
            id = "farm", title = "Resource farm", scene = SceneNames.Farm, color = new Color(0.3f, 0.75f, 0.4f),
            summary = "Resources every hour, the storage, collecting and upgrading with fragments.",
            steps =
            {
                S("Storage", "Your farm", "The farm makes resources every hour, even while the game is closed. Its level decides how much and how good."),
                S("StorageBar", "Storage", $"Production goes into the storage. When it is full ({f.storageHoursBase:0.#}h at level 1, +{f.storageHoursPerLevel * 60f:0} min per level) the farm stops until you collect."),
                S("Pending", "Ready to collect", "What is waiting in the storage right now."),
                S("Collect", "Collect", "Takes everything: fragments, gold, card materials, orbs and diamonds. Card materials count as fusion fodder of their rarity (Collection > MATERIALS / EXCHANGE)."),
                S("Production", "Production", "What one hour makes at this level, and at the next one."),
                S("Upgrade", "Upgrade", $"Costs fragments: {f.upgradeCostBase} for level 2, then x{f.upgradeCostMultiplier:0.##} every level. Upgrading collects the storage first. Fragments come from the farm and from every floor win."),
                S("Chances", "Rarer materials", $"At level 1 the farm makes Common Materials. A new rarity opens every {f.rarityUnlockEvery} levels, up to Legendary. Orbs are Fusion, Element or Talent: the cheaper an orb, the more often."),
            },
            book =
            {
                B("Per hour", $"Fragments: {f.fragmentsBase} at level 1, +{f.fragmentsPerLevel} per level. Gold: {f.goldBase} at level 1, +{f.goldPerLevel} per level. Card materials: {f.materialsBase} at level 1, +1 every {f.materialsEveryLevels} levels (each one counts as a fusion fodder card of its rarity). Orbs: {f.orbsBase} at level 1, +1 every {f.orbsEveryLevels} levels. Diamonds: {f.diamondsBase} at level 1, +1 every {f.diamondsEveryLevels} levels."),
                B("Storage", $"{f.storageHoursBase:0.#} hours at level 1, +{f.storageHoursPerLevel * 60f:0} minutes per level. Collect before it is full: a full storage makes nothing more."),
                B("Material rarity", $"Uncommon Materials open at level {f.RarityUnlockLevel(1)}, Rare at {f.RarityUnlockLevel(2)}, Super Rare at {f.RarityUnlockLevel(3)}, Ultra Rare at {f.RarityUnlockLevel(4)}, Epic at {f.RarityUnlockLevel(5)}, Legendary at {f.RarityUnlockLevel(6)}. Each one grows to its full chance over {f.rarityRampLevels} levels: Uncommon {f.rarityMaxChance[0]}%, Rare {f.rarityMaxChance[1]}%, Super Rare {f.rarityMaxChance[2]}%, Ultra Rare {f.rarityMaxChance[3]}%, Epic {f.rarityMaxChance[4]}%, Legendary {f.rarityMaxChance[5]}%."),
                B("Fragments", $"Upgrades cost fragments: {f.upgradeCostBase} for level 2, x{f.upgradeCostMultiplier:0.##} each level (max level {f.maxLevel}). Every floor win gives {f.fragmentsPerWinBase} + 1 per {Mathf.RoundToInt(1f / Mathf.Max(0.001f, f.fragmentsPerWinPerLoc))} LOCs fragments ({f.FragmentsForWin(100)} at LOC 100)."),
            }
        };
    }

    // ------------------------------------------------------------------ hidden location

    static TutorialDef Hidden() => new TutorialDef
    {
        id = "hidden", title = "Hidden Location", scene = SceneNames.HiddenLocation, color = new Color(0.55f, 0.22f, 0.75f),
        summary = "The 3v3 mode: your 3 build slots against teams of legendary anime characters.",
        steps =
        {
            S(null, "3 against 3", $"The Hidden Location has {GameRules.HiddenLocationCount} LOCs with {GameRules.HiddenFloorsPerLocation} floors each. Your 3 build slots fight together against a team of 3. It opens when you own {GameRules.HiddenUnlockCards} cards of Mythic rarity or higher."),
            S("LocList", "Locations", "Each LOC is one anime. Beat its floors in order to open the next one."),
            S("TeamBox", "Your team", "Your 3 build slots are the team. Every slot needs a card."),
            S("EditTeam", "Edit the team", "Jumps to the collection to change what is in your slots."),
            S("Fight", "Fight", "Starts the 3v3 battle. The team's HP, ATK and DEF are added up; every card still uses its own talents and element."),
        },
        book =
        {
            B("How 3v3 works", "Both teams add up their members' HP, ATK and DEF into one fighter; SPD is the average. Each member's talents still work, and hits are scaled so a team doesn't hit 3 times harder."),
            B("Unlock", $"Own {GameRules.HiddenUnlockCards} cards of Mythic or God rarity. The main menu button shows your progress."),
            B("Team building", "Mix elements and talents: one healer or shield, one damage dealer, one card that slows or weakens the enemy."),
        }
    };

    // ------------------------------------------------------------------ boss

    static TutorialDef Boss() => new TutorialDef
    {
        id = "boss", title = "Boss gates", scene = SceneNames.Boss, color = new Color(0.8f, 0.15f, 0.22f),
        summary = "One location, many gates: your 3 build slots against one huge boss.",
        steps =
        {
            S("GateList", "Gates", "Bosses are fought in order: beat a gate to break the seal of the next one. Beaten gates can be replayed."),
            S("Info", "The boss", "A boss fights your whole team alone: it has a team's worth of HP, ATK and DEF and acts several times per round."),
            S("TeamBox", "Your team", "Your 3 build slots fight together, like in the Hidden Location."),
            S("Fight", "Fight", $"Costs {BossConfig.Current.staminaCost} stamina. The first win gives the gate's full reward (God Orbs, materials, gold); replays give {BossConfig.Current.replayRewardPercent}% of it."),
        },
        book =
        {
            B("Unlock", $"Own {PlayerProfile.BossUnlockGodCards} God card. The bosses are the main source of God Orbs besides God floor enemies."),
            B("Rewards", $"First clear: the full reward shown on the gate. Replays: {BossConfig.Current.replayRewardPercent}% of it (a leftover fraction is a chance for one more)."),
            B("Tips", "Bosses act several times per round, so defense, healing and shields matter. Talents that slow or stun the boss are very strong here."),
        }
    };

    // ------------------------------------------------------------------ minigames

    static TutorialDef Minigames() => new TutorialDef
    {
        id = "minigames", title = "Minigames", scene = SceneNames.Minigames, color = new Color(0.15f, 0.55f, 0.75f),
        summary = "Quick games with prizes and a shared cooldown.",
        steps =
        {
            S("Banner", "Cooldown", $"Play one game, then wait for the cooldown ({MinigameConfig.Current.cooldownMinutes} min) before the next one."),
            S("Game_flappy", "The games", "Each card is one game in the draw: Flappy Hero, Anime Quiz, Lucky 777, Roulette, Higher or Lower, Memory Match. You don't pick: the game is drawn at random."),
            S("Game_flappy/Prizes", "Prizes", "What you can win: the better your score, the better the prize (gold, diamonds, orbs, materials or card packs)."),
            S("PlayRandom", "Play", "Draws one of the games at random (same chance for each) and starts it. Your best prize line reached is paid at the end."),
        },
        book =
        {
            B("Games", "Flappy Hero (fly through pipes), Anime Quiz (guess characters), Lucky 777 (slots), Roulette (spin for a prize), Higher or Lower (guess power), Memory Match (find pairs). PLAY A RANDOM GAME draws one of them for you."),
            B("Prizes", "Each game lists its prize lines. Card pack prizes are opened for you at once and the result screen shows what was inside."),
        }
    };

    // ------------------------------------------------------------------ settings

    static TutorialDef Settings() => new TutorialDef
    {
        id = "settings", title = "Settings and saves", scene = SceneNames.MainMenu, color = new Color(0.2f, 0.45f, 0.4f),
        summary = "Sound, graphics and moving your save to another PC.",
        steps =
        {
            S("SaveDataButton", "Open the settings", "Click SETTINGS.", true),
            S("MusicValue", "Sound", "Music and sound effect volume."),
            S("FULL SCREEN", "Graphics", "Quality (higher keeps every picture sharp) and full screen."),
            S("EXPORT / IMPORT SAVE", "Your save", "Export your whole save into one file and import it on another PC. Saves are protected: an edited save file is refused."),
            S("CloseX", "Close", "That's it! Close the settings when you're done."),
        },
        book =
        {
            B("Saving", "The game saves by itself after every action. A backup copy is kept next to the save; if the save file is damaged, the backup is loaded."),
            B("Moving to another PC", $"SETTINGS > EXPORT / IMPORT SAVE > EXPORT SAVE FILE writes one .{SaveTransfer.Extension} file with everything. On the other PC: IMPORT SAVE FILE. The save there is backed up first."),
            B("Reset", "RESET SAVE on the main menu starts over (it asks twice and keeps a backup)."),
        }
    };
}
