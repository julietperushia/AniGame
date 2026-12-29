# Changelog

Newest first. From now on, add an entry under **Unreleased** with every meaningful change. The format is loosely
[Keep a Changelog](https://keepachangelog.com/): *Added / Changed / Fixed / Removed*.

Entries dated before the initial commit are **reconstructed** from the names of the `_Backup_before_*` folders
and from dated comments in the code. They are not a full record.

## Unreleased (working tree, 2026-11-29)

### Changed (art: card frames and talent icons, 29 Dec 2026)
- **Card frames**: 9 new ornate rarity frames in `Assets/Art/UserArt/Frames` (gems, filigree, star crests, wings; God
  stays light for its rainbow tint), replacing the generated placeholders.
- **Talent icons**: all 150 talents get their own symbol (was ~25 symbols shared) on a new badge: metal rim (gold
  active, silver passive), glow, type / series colour, series emblem and ATK / DEF marker. `Assets/Art/UserArt/Talents`.
- Both made by `Tools/ArtGen` (`frames.py`, `icons.py`, `mapping.py`); symbols from game-icons.net (CC BY 3.0, credit in
  `Resources/Legal/credits.txt`). Applied with Step 4 (Generate UI Art); the old theme is kept in
  `Logs/UITheme_before_userart.asset`. A new talent needs a line in `Tools/ArtGen/mapping.py`.

### Added (Battle Simulator on the analyzer website: 25 Dec 2026)
- **Battle Simulator** (Battle Log Analyzer, new **Simulator** tab; **Simulate this battle** on an analysis and
  **Simulate** in History): re-runs a saved battle many times with the game's own battle engine, 1v1 and 3v3, with
  today's talent numbers and rules, the numbers saved in the log, or both side by side. Shows win / loss / draw rates,
  rounds, HP left, damage per battle by source, which talent numbers changed since, and one simulated battle as a full
  log to open in Analyze. `POST /api/simulate` (6 runs a minute per visitor; 1v1 up to 500 battles, 3v3 up to 200;
  same seed, same results).
- `Tools/BattleSim`: the game's battle code (`Scripts/Card`, `Talents`, the battle engine, the rules) built as a .NET
  library with a UnityEngine stand-in (`UnityShim.cs`). The Dockerfile, `.dockerignore`, `render.yaml` and the workflow
  include it. New rule in `CLAUDE.md`: battle files may use only the Unity APIs the shim has.
- Battle log format **v3**: the battle's random `seed` and `campaignFloor`; each side saves its `startTalents` (before
  Gamble / Mimic add more), `startElement`, start evasion, lifesteal and crit (`critNow`, with Head Hunter), its battle
  buffs (Second Wind, Strongest Hero), and 3v3 cards their actions per round and start element
  (`CardRuntime.start*`, `BattleEngine.RememberStart`, `BattleEngine.Seed`).
- **Exact replay**: a v3 log fought again with its own seed and the battle's numbers ends exactly the same (same winner,
  rounds and HP); the Simulator shows it as "Your battle, replayed" and can open the replay in Analyze. Checked on four
  real battles from the bridge `battlelog` (1v1 Gamble / Mimic, 1v1 Prism Shift / Venus, two 3v3 incl. Alchemy, Poker
  Hand, King, Gamble, Ricochet). The simulator's talent pool keeps the game's CardDatabase order (by name) so Gamble draws
  the same talents. Two of them are new samples (`sample_v3_1v1_gamble.txt`, `sample_v3_3v3_new_series.txt`).
- `/api/status` reports `simulatorTalents` (talents the simulator can build; should equal `talents`).
- Fixed: `Tools/BattleLogAnalyzer.Tests/BattleLogAnalyzer.Tests.csproj` was never on GitHub (Unity's root `.gitignore`
  ignores `*.csproj`); its folder now has a `.gitignore` that keeps it, like `Tools/BattleSim`.
- Analyzer checks: 166 passed (simulator: every talent class builds, totals, same seed same results, 3v3, v3 round trip,
  exact replays of the two real v3 samples, text-only logs refused). Game self-test 19,120 passed.

### Changed (user changes, 25 Dec 2026, afternoon)
- **Flurry**: a landed hit now has a 40% chance (`effectChance`, scaled by rarity: 48% at God) to also do Break / Armor Rend /
  Healing Sprout (was every landed hit). 1v1 matrix 87.4 -> 84.3%, balancer 1v1 88.0 -> 86.4%, 3v3 48.8 -> 51.7% (noise);
  still the best floor climber (LOC 37 F29). Most of its strength is the 3 hits and their Mana, not the effects.
- Docs: `Docs/talents.csv` and the talent tables in `Docs/design/talents.md` regenerated from the assets (they were behind
  the Inspector edits: Adaptation, Attacking Shield, Werewolf, Jupiter, Earth, Comet, Saturn, Azure Dragon, Black Tortoise...).
- Analyzer data refreshed with all 150 talents: campaign floor test (`floorsim:6|1-100`, 2.1M battles, 725 s; was 138
  talents from 22 Dec), 1v1 matrix (`talentmatrix:50|God`) and 3v3 (balancer, all locked, rounds=1). Only Flurry moved;
  every other talent measured the same as this morning's data. Analyzer checks 166 passed; game self-test 19,122 passed.

### Changed (user changes, 25 Dec 2026)
- **Prism Shift**: one card changes per cast: THIS CARD first, then each ALLY, then each enemy card (into the element
  THIS CARD beats). The element is chosen on the first cast and kept. 1v1 / 3v3: 88 / 64 -> 68 / 57.
- **Elemental Fury**: in 3v3, ALLIES' hits with element advantage add their own element's effect at 50% (`allyStrength`).
  When the same lasting effect is already on (Burn %, healing cut, Blind miss chance), the stronger one counts and the
  weaker keeps working until a stronger one comes (Blind now keeps the stronger miss chance for every source). 3v3 43 -> 49.
- **Venus**: the broken cloud burns the ENEMIES only 40% of the time (`burnChance`, was always). 78 / 76 -> 60 / 62.
- **Talent Orb rerolls**: the reroll window has a TALENT REROLL dropdown. Random talent (1 orb; a God card rerolls both)
  or, for 2 orbs: a God card keeps one talent and rerolls the other; a series talent becomes a random OTHER talent of its
  series (a God card keeps active / passive); a species talent becomes the other one of its species (ATK / DEF pairs:
  Overload, Amplifier, Breaker, Trick Room, Vengeance). A missing orb costs its gold price. When a card has more than the
  random reroll, the window opens without rolling so you can choose first (`PlayerProfile.TalentRerollOptions`,
  `RerollTalent(card, build, mode, ...)`). Bridge `rerollpreview`.
- Self-test: Prism Shift's order (1v1 and 3v3), Venus's 40%, Elemental Fury's 50% / stronger-counts, the reroll options and
  pools. 19,120 checks passed. Analyzer matrix and 3v3 data refreshed.

### Added (Alchemy and Poker Hand series, 4 single talents: 24 Dec 2026, evening)
- **Alchemy** series (`Talents/Series/AlchemyRules.cs`): YOUR TEAM's pouch of up to 3 ingredients brews at once, for free
  (3 same = strong potion; 2 + 1 = the main potion at its 2-ingredient value and the odd one at its 1-ingredient value;
  3 different = Elixir: heal 15% and remove every debuff). **Metalloids** (P: skill / crit hits -> barrier 3/6/12%),
  **Minerals** (P: 30% per normal attack taken -> next normal attack +10/20/40% and 0/1/2 Blaze Burn), **Pigments** (P: 30%
  per attack, x2 own -> 1/2/4 attacks at once at 30%), **Philosopher's Stone** (A: adds the ingredients that complete a brew).
- **Poker Hand** series: YOUR TEAM's hand (52-card deck); every normal attack that lands deals a card; 5 cards are played
  and scored (High card 1.5 ... Royal Flush 10, Five of a kind 15 with the Joker); the next normal attack of a Poker Hand
  card deals x(1 + 50% x Score). **Dealer** (A: draw 2, the best 5 stay), **Joker** (P: a wild card that stays),
  **All In** (A: play now, at least One Pair), **Card Shark** (P: 30% card when ALLIES attack or are attacked; Three of a
  Kind or better: the ENEMIES lose 30 Mana).
- **Overflow** (P: healing above max HP -> 80% as a barrier up to 20% max HP, +10% lifesteal), **Underdog** (P: 30% of the
  ENEMIES' bigger ATK / DEF lead, crossed, every round), **Adaptation** (P: -8% damage per stack of an attacking element,
  max 5 each; 30% random stack per attack), **Ricochet** (P: ANY miss, either side -> a 30% follow-up, no chains).
- Battle HUD: the pouch (3 flasks) and the hand (5 mini cards, waiting bonus, the hand's name when played) under each card
  (1v1) / each team's cards (3v3) (`UI/SeriesTray.cs`, sprites in `Resources/StatusFx`, event snapshots
  `BattleEvent.playerPouch/playerHand/...`); chips for a waiting Minerals boost / Poker bonus, Adaptation and Underdog.
  Icons (new "cards" glyph), Library groups, campaign pack list (LOC 41+ pool), descriptions, analyzer series names.
- Self-test: exact rule checks (every poker hand with and without the Joker, short hands, the score table, Dealer's
  best 5, All In's One Pair, the bigger waiting bonus, every brew, Philosopher's Stone's 3 cases, Underdog's example,
  Overflow's cap, Adaptation's max, Ricochet without chains). 19,103 checks passed. Bridge `traypreview[:1v1|3v3]`.
- Measured, not tuned (see `Docs/design/talents.md`, balance notes): 1v1 / 3v3 Adaptation 74 / 68, All In 70 / 48,
  Metalloids 16 / 48, Underdog 17 / 50, Ricochet 20 / 39. The analyzer's matrix and 3v3 data now have 150 talents.

### Added / Fixed (battle effects on the cards, release self-test: 24 Dec 2026)
- **Buffs and debuffs drawn on the cards** (`UI/CardStatusFx`, sprites in `Resources/StatusFx`, drawn for AniGame):
  Endurance = a see-through shield with a rim light over the card; barriers = a blue bubble (Venus clouds on top);
  Blaze = a fire emblem with the stack count above the card plus embers at the bottom edge; Poison = a green emblem,
  bubbles and drips; Bleed = a red emblem and drops; Frozen = ice over the picture; Stun = stars circling above;
  Sleep = rising Z's; Silence = chains across the picture; Blind = dark smoke; Regen = rising + marks; Hypno = a
  turning spiral; Hex = a purple plate; Marked = a red target; Mirror Coat = a light sweep; Charged = a gold glow
  frame; debuff immunity = a white rim; Saturn = rings around the card (owner only in 3v3); the Four Symbols
  guardians (dragon, tiger, bird, tortoise) = their aura while awake. Effects fade in and out and play a sound when
  they appear (first card of each side only, so 3v3 doesn't triple them).
- **Attacking Shield: defense mode.** While ATK is turned into DEF the card makes a quarter turn and lies sideways
  (picture on the left, name, bars, stats and statuses on the right, text upright), and stands up when it ends.
  In 3v3 only the card that has the talent lies down (its row keeps its width).
- **New battle sounds** from the Alchemy & Card Game SFX pack (Margaritana): `buff_gain`, `debuff`, `block`,
  `shield_break`, `heal`, `skill`, `awaken`, `chains`, `card_play` (`SoundBankBuilder` rules `mg_*`; files in
  `Assets/Art/SoundSFX/Margaritana`). Its licence forbids sharing the files, so the folder is **git-ignored**: a fresh
  clone falls back to the synthesised sounds. Credit added to `Resources/Legal/credits.txt`.
- Battle text pop-ups for sleep / blind / hex replaced by short coloured flashes (the card now shows them); barriers
  that break play a shatter sound with shards; the stun sparks only show when the card really skips its turn.
- **Release self-test** (`Editor/SelfTest.cs`, bridge `selftest[:quick]`, menu Tools › AniGame › Run Self-Test):
  game data, descriptions at every rarity, every talent's battles (1v1, every pair on one God card, 3v3 one / all
  three cards, boss teams, extreme stats, 16 talents on one card) checked after every turn (HP, barrier, mana,
  stacks, stats >= 1, orbits, no NaN, no errors, battle always ends), every on-card effect on and off, Attacking
  Shield's sideways card, and the save text round trip. Headless: nothing is saved. Report:
  `Logs/AniGameBridge/selftest.txt`.
- Bridge `fxpreview[:a|b|c[|time]]` draws cards with every effect in a preview scene (c = worst cases).
- Fixed: Unity logged "Script error: Awake() can not take parameters" for White Tiger, Vermilion Bird and Black
  Tortoise on every script reload (a talent method was named `Awake`, which Unity reserves): renamed `IsAwake`.
- Fixed: a defeated card dropped no effects (flames etc. stayed on it); the effects now fade when HP reaches 0.
- Self-test result (24 Dec): 16,697 checks passed, 0 failed (11,000+ battles checked turn by turn).

### Changed (the new talents tuned: 22 Dec 2026)
- Attacking Shield `damageCut` 15% -> 80% (user), then the Talent Balancer tuned only the 13 new talents (applied):
  Venus cloud 8% -> 3.2%, Saturn rings 60% -> 28.5%, Vermilion Bird heal 30% -> 12.7%, Jupiter heal 20% -> 9.7% of
  missing HP, Earth heal 6% -> 5.1% and DEF 4% -> 1.6%, Black Tortoise DEF 14% -> 33.7%, Comet 10% -> 8.3% of ATK,
  Azure Dragon SPD 15% -> 24.1%, Attacking Shield 80% -> 79.4%, Mars ATK 30% -> 39% and crit 30% -> 26%. Analyzer
  data (1v1 matrix, floor test, 3v3) refreshed. See `Docs/design/talents.md` (balance notes).

### Added (Four Symbols, Solar System, Attacking Shield: 21 Dec 2026, evening)
- **Attacking Shield** (passive, Defense): ALLIES' ATK is converted into DEF (the card shows ATK 0, every ATK gain becomes
  DEF); their attacks and ATK-based talents use DEF instead, x(1 - `damageCut`, 15%) (`CardRuntime.atkToDef`,
  `TotalAttack / TotalDefense / ShownAttack`, `DamageCalculator.NormalAttack`).
- **Four Symbols series** (`TalentSeries.FourSymbols`, `FourSymbols` in `Talents/Series/TalentSeriesRules.cs`): four
  guardians that awaken once and keep their buff. **Azure Dragon** (TREE; after ALLIES' 3 normal attacks: +15% SPD, the
  first attack each round can't miss and cuts the ENEMIES' SPD 4% for good), **White Tiger** (LIGHTNING; after 1 crit:
  +15% crit rate, +20% crit damage, +4% ATK per later crit), **Vermilion Bird** (FIRE; the first drop under 30% HP: heal
  30% and +10% ATK, then attacks under 30% give a barrier of 30% of the damage), **Black Tortoise** (WATER; after 3
  normal-attack hits: DEF x1.14 for good and the ENEMIES can't raise DEF). Each card counts as its guardian's element and
  is weakness-proof. Battle chips show the progress (DRG 2/3, TGR, BRD, TRT; LCK on a DEF-locked side).
- **Solar System series** (`TalentSeries.SolarSystem`, `SolarSystem`, `IOrbitTalent`): every planet orbits at its own
  speed (round 1 is the first, so a 2-round orbit completes in rounds 2, 4, 6...). On an orbit an active planet is cast
  for free, no Mana (`BattleEngine.OrbitFire`); a passive one fires. When 2+ planets of a side complete an orbit in the
  same round (**Planetary Alignment**) their effects that round are 50% stronger and the side gets +5% ATK, DEF and SPD
  for that round. **Sun Core** (P: planets 1 round faster, min 1; Alignment +8%), **Mercury** (P, 1 round: +2% SPD per
  orbit up to 10 stacks, then +5% damage), **Venus** (A, 2: Cloud barrier of 8% max HP, the ENEMIES burn when it
  breaks), **Earth** (A, 3: heal 6%, THIS CARD +4% DEF for good), **Mars** (A, 4: +30% ATK and crit rate for 1 round,
  every crit speeds its orbit up), **Jupiter** (A, 5: heal 20% of missing HP, the ENEMIES -5% SPD for good), **Saturn**
  (A, 6: 2 rings, each takes 60% of one normal attack; a fading ring has a 30% chance to speed the orbit up), **Comet**
  (A, no orbit: knocks every enemy planet back 1 round, 10% of ATK +5% per planet hit). The Sun and the Comet don't
  count toward an Alignment.
- **Orbit badge**: every battle card with a planet shows a round badge at its bottom left: the turns until its planets
  align (or until its next orbit when nothing can align with it); hovering it says "N more turns to align" and lists
  every orbit (`CardView.RefreshOrbitBadge`, `SolarSystem.Badge`).
- 13 talent assets and icons, Library SERIES pages, `TalentCatalog`, `CampaignGenerator.Pack3` (kept out of LOC 1-40).
  138 talents (63 active / 75 passive). Bridge `seriespreview[:name]` draws the new badge and chips in a preview scene.
- **Battle Log Analyzer**: both series, counter picks for the new talents (only ones the matrix backs), and the
  **1v1 Matrix is now a table** that scrolls down and sideways inside its own box (names stay in view, readable column
  names, "62%" cells, *Jump to a talent*). New data (21 Dec): 1v1 matrix (138 talents, 50 battles per pair), floor
  test (138 talents, LOC 1-100, 6 battles per floor) and 3v3 balancer measurement (240 battles per talent).

### Added (cloud save, analyzer tabs: 21 Dec 2026)
- **CLOUD SAVE (optional)**: Settings > Save data > **CLOUD SAVE / LOG IN** (`UI/CloudSavePanel.cs`, `Data/CloudAccount.cs`).
  Playing without an account works as before (the save stays on the PC). Logged in (username + password, Google or
  Discord), the player copies the save **by hand**: SAVE TO CLOUD / LOAD FROM CLOUD (asks to confirm, backs up first).
  Unity Gaming Services packages `com.unity.services.authentication` 3.5.2 and `com.unity.services.cloudsave` 3.2.2;
  the cloud copy is the same signed `.anisave` text as EXPORT (`SaveTransfer.BuildExportText / PeekText / ImportText`).
  Google / Discord go through the analyzer server's login broker (`/auth`, secrets in Render's environment, Unity
  Custom ID), so no secret is in the game. Needs one-time setup (see `Docs/tech/save-format.md#cloud-save`).
  One account can have several logins (LINK GOOGLE / LINK DISCORD / ADD USERNAME while logged in). The game wakes the
  sleeping free server before opening the browser or uploading a log, so players don't get "Bad Gateway".
- **Battle Log Analyzer tabs**: **Floor helper** (which talent to use on a campaign floor: every talent clears it =
  any card, 80%+ = any talent but strong stats, otherwise the talents that clear it, counters first, plus element and
  stat tips), **Talent wiki** (replaces "Talents now": numbers, tier, best / worst 1v1 matchups, floor test, counters),
  **Ranking** (tiers S-D from the 1v1 matrix + floor test) and **1v1 Matrix** (heatmap, pairs). Endpoints
  `/api/floors[/{loc}[/{floor}]]`, `/api/wiki/{talent}`, `/api/ranking`, `/api/matrix/table`. Bridge `floorsim` from
  LOC 1 now copies its result to `Tools/BattleLogAnalyzer/data/floor_sim_*` (first copy: the 15 Dec run, 95 talents).
- **Analyzer Ranking = two tier lists** (21 Dec 2026): 1v1 (talent matrix) and 3v3 (Talent Balancer's team simulation),
  tiers by win chance: S 80%+, A 60-80%, B 40-60%, C 20-40%, D under 20%. Hovering a talent shows why it's in its tier,
  its 1v1 / 3v3 / campaign numbers, best and worst matchups and its description. The 1v1 Matrix tab is now a grid
  (every row and column a talent, coloured squares with the win %). The Tools window's matrix export and finished
  balancer runs now copy their results to `Tools/BattleLogAnalyzer/data` (`talent_matrix*`, `balance_result*`).
  The page's files are sent with `Cache-Control: no-cache` (an old cached app.js broke the new tabs).

### Added (Battle Log Analyzer, full battle logs: 17 Dec 2026)
- **Saved battle logs carry all the data** (`Battle/BattleLogFile.cs`): the readable log, then a JSON DATA block
  (`=== ANIGAME BATTLE DATA v1 ... ===`) with the rules, `GameBalance`, both sides' cards (start and end stats, 3v3
  members), every talent with its class, series, group, owner, power, plain description and **every number on its
  asset at battle time**, and every event (actor, target, amount, damage kind, crit, element, skill) with HP / shield /
  mana / moon / Balance / Notes snapshots.
- **SAVE BATTLE LOG in 3v3** (Hidden, Boss, traveller 3v3) on the result panel, like 1v1 (`TeamBattleScreen.SaveBattleLog`).
- **Battle Log Analyzer** (`Tools/BattleLogAnalyzer`, ASP.NET Core 8 + Swagger, `run.bat` → http://localhost:5080):
  upload a saved log to see why you won or lost (weighted reasons, HP race and turning point, damage by kind, crits,
  dodges, healing, turns lost, element, counter suggestions). It reads the Unity project live and flags every talent
  number that changed since the battle (likely nerfed / buffed / renamed / removed). Endpoints in Swagger at `/swagger`.
- Bridge `battlelog:` writes a sample log without playing (1v1 or 3v3).
- **Analyzer online** for everyone: `Tools/BattleLogAnalyzer/Dockerfile`, repo-root `render.yaml` (Render free plan,
  Singapore, redeploys when the tool or talent data changes) and `.dockerignore` (only the tool + talent data go in the
  image). Hosting: `PORT` binding, `/healthz`, CORS for any origin, 30 analyses a minute per visitor, 20 MB request
  cap, sample logs on the page. Link in the main README.
- **Analyzer counter table** (`Tools/BattleLogAnalyzer/Services/CounterBook.cs`): 90 talents with their counters
  (221 answers, from the current descriptions, e.g. Regeneration → Rot / Blaze / Greedy / Dispel, Evasion → True Sight /
  Precision / Charge Strike, weathers → the immune element) and 15 battle situations (higher enemy ATK → Trick Room ATK /
  Breaker ATK / Grievous Limiter / Vengeance ATK / Hex, draws → Final Countdown...). Suggestions are scored, varied and
  skip talents you already have; new "How to counter the enemy's talents" section; Talents tab shows "Good against" and
  "Countered by"; endpoints `/api/counters`, `/api/counters/{talent}`, `/api/counters/situations`.
- **Battle logs v2** (17 Dec 2026, saved logs only, nothing changes in battle): every event names the talent that made it
  (`BattleEvent.source`, `BattleEngine.SourceTalent` set in `Guarded`; DoT / Regeneration ticks via `CardRuntime.burnSource`
  ... and `BattleLog.From`), and every talent lists its fields where smaller is better: new attributes `[LowerIsBetter]`
  (49 fields: mana costs, tick miss chances, Pawn's damage cut and promotion delay, Hypnotize's immunity...) and
  `[TradeOff]` in `Card/Talent.cs`.
- **ANALYZE IN BROWSER** on the 1v1 and 3v3 result screens (`UI/BattleAnalyzerLink.cs`): sends the log to the online
  analyzer (`/api/inbox`, kept 1 hour in memory) and opens it in the browser; saves the file instead when offline.
- **Analyzer:** battle replay, history tab (in the browser), exact damage / healing per talent, 3v3 per-card stats with
  MVP, buff / nerf from the field marks, 1v1 talent-matrix win rates on counters and matchups (`/api/matrix`,
  `/api/counters/check`), checks in `Tools/BattleLogAnalyzer.Tests` + GitHub Actions workflow, Render deploys only when
  they pass. Bridge `talentmatrix` copies its result into `Tools/BattleLogAnalyzer/data`.
- **Analyzer data (18 Dec 2026):** a 40-battles-per-pair God matrix (310,000 battles) ships in
  `Tools/BattleLogAnalyzer/data`; counter picks and the "How to counter" lists are sorted by measured win rate, verdicts
  add "Their X counters your Y" when the matrix backs it, and the samples are now real engine logs (bridge `battlelog`).
  Counter check against the matrix: 142 counters supported, 50 weak, 21 even (mostly situational ones such as Hex or
  Trick Room, which equal cards can't show).

### Fixed (battle log attribution: 18 Dec 2026, logs only)
- Weather hits (`WeatherTalent.TickRound`), Burst Barrier's blast, Shatter Shield's heal and Hypnotize's self-hit now
  name their talent in saved logs (`CardRuntime.shieldBurstSource`, `shatterSource`, `hypnoSource`), so the analyzer no
  longer counts them as the acting card's or the enemy's own damage. Battles play exactly the same.

### Added (Yin & Yang series, Combo, hoverable keywords: 16 Dec 2026)
- **Yin & Yang** series (`TalentSeries.YinYang`): Sun's Grace, Shadow's Grip, Equilibrium (passives) and Taiji
  (active). One Balance meter, −5 YIN .. +5 YANG (`BattleEngine.Balance / ShiftBalance / SetBalance`, `YinYang`):
  Light cards' landed hits push YANG, Dark cards' YIN. The series' cards are LIGHT / DARK / NEUTRAL for good and
  weakness-proof (`SeriesElement.Lock`, now shared with Lunar Phase). Battle: the meter under the log (1v1) or the cards
  (3v3), black YIN left, white YANG right, value above (`BalanceMeter`, `BattleEvent.balanceOn / balance`). YIN and
  YANG are highlighted in every text (`Talent.YinWord / YangWord`, the series tag).
- **Combo** (active, no series): its hidden passive puts 1–3 Combo Marks on the enemy per landed normal attack of
  THIS CARD; the cast deals 5% of ATK +3% per mark and removes them. Combo Marks show as a debuff chip.
- **Hoverable keywords:** `Talent.KeywordTag / KeywordInfo / HasLink`; `SeriesLinkHover` now handles series names and
  keywords, and underlines keywords. 125 talents (57 active, 68 passive).

### Changed (Lunar Phase turns Dark, Note chances, Blood Pact: 15 Dec 2026, night, later)
- **Lunar Phase:** every Lunar Phase talent makes its card Dark for good (a weather card keeps its element) and element
  disadvantage can't hurt it, weather included (`LunarCycle.MakeDark`). Dark and Light cards' attacks move the moon too
  (in a battle that has one).
- **Blood Pact** joins the Lunar Phase series: FULL MOON = no HP paid (still +ATK and Lifesteal); CRESCENT MOON = the
  buff lasts 1 more turn (`crescentExtraTurns`); while the buff is on, ALLIES' Mana Regeneration −80% (`manaRegenCut`)
  and it can't be cast (`CardRuntime.bloodPactTurns`).
- **Note chances:** Perfect Rhythm (1v1) 15% per normal attack (`soloNoteChance`); Requiem 50% per ALLY hit
  (`noteChance`); Death's Elegy 50% per Music hit (`noteChance`). **Harmony** (both modes): any card's stat gain or loss
  adds 1 Note, 2 when ALLIES gain (`notesPerChange`, `notesPerOwnGain`).

### Changed (Song of Swiftness chance, menu buttons, weather flash: 15 Dec 2026, night)
- **Song of Swiftness:** a slower card's normal attack adds its Note with a **30% chance** (`noteChance`), not always.
- **Button screen:** module buttons open their screen (Tutorial: its dialog) right away and the hero keeps their place in
  the world; only PLAY teleports to the Tower (`MainMenuScreen.Teleport`).
- **Weather:** the element a weather beats takes **+50%** instead of double (`WeatherTalent.victimMultiplier` 1.5,
  `[SeriesShared]`); every weather's element flashes in the middle of the battle screen at 50% opacity, then fades
  (`WeatherFlash`, event tag `weather`).

### Added / Changed (battle HUD for the series, Harmony per element: 15 Dec 2026, night)
- **Battle HUD** (`UI/SeriesHud.cs`): the **moon** in the middle of the screen when a Lunar Phase talent is in the
  battle (its shadow slides: NEW dark, CRESCENT a sliver, FULL bright; hover = the series rules); each side's **Song
  Notes**, big, next to its HP (1v1 beside the card's HP bar, 3v3 left / right of the team bars; shared by the team).
  Both follow the event snapshots (`BattleEvent.moonStep / playerNotes / enemyNotes`).
- **Buff / debuff pictures at the sides:** 1v1 in a column beside each card (yours left, the enemy's right) instead of
  on the art; 3v3 once per team in a row under its bars instead of on all three cards (`CardView.SetStatusArea`,
  `statusIconsHidden`, `SideStatusArea`). The 3v3 status text line was replaced by the pictures.
- **Mecha Suit:** the HP bar is cut by lines at each part (faded once that line stopped a hit) (`StatBar.SetMarkers`).
- **Harmony (3v3):** ALLIES gain +4% (Max 4.8%) ATK, DEF and SPD **for each different element** in the team (field
  `perElementBonus`, was `teamBonus` 10% only when all three differed).

### Added / Changed (series names you can hover, Library SERIES page: 15 Dec 2026, evening)
- The series name in a description is **bold, coloured per series and hoverable**: a second tooltip shows the series'
  full rules and its talents (`Talent.SeriesTag`, `SeriesInfo.Rules / Detail`, `UI/SeriesLinkHover.cs`, which finds the
  series name under the pointer in any UI Text). Talent tooltips that name a series stay open while the pointer moves
  into them (`UITooltip.ShowSeries / HideNow`). The rules text moved out of the description into the hover.
- **Library: SERIES category** with every series, its full rules and all of its talents.
- **Chess Piece:** if YOUR TEAM has a King and a Queen, YOUR King gains the 3 Chess Piece talents permanently, in 1v1
  too (a God card with King + Pawn castles when the Pawn promotes); 1v1 keeps the random castling chance.
- Descriptions: Werewolf "a missed attack keeps its stack", Pawn "at the start of its 7th own turn", Elemental
  Reaction "Neutral and Non-Neutral cards leave none".

### Added / Changed (talent series, 10 new talents, 4 renames: 15 Dec 2026, later)
- **Talent series** (`Talent.Series`, `TalentSeries`): Weather Forecast, Lunar Phase, Chess Piece, Song & Chorus.
  Every talent of a series opens its description with the series line. Numbers marked `[SeriesShared]` (the weathers'
  `damage1v1`, `damagePerCard3v3`, `perStack`) follow each other: editing one in the Inspector copies it to the whole
  series (`TalentSeriesSync`, `Editor/TalentEditor.cs`); `talentsync` reports a series that disagrees. Rules in
  `Assets/Scripts/Talents/Series/TalentSeriesRules.cs` (`LunarCycle`, `Song`, `ChessBoard`).
- **New talents:** Elemental Reaction (passive); Lunar Phase: Werewolf (active), Moon Priestess, Moonblade; Chess
  Piece: Pawn, Rook (active), Bishop (active), King (active); Song & Chorus: Requiem (active), Perfect Rhythm.
  120 talents (55 active, 65 passive); icons generated; all of them kept out of campaign LOC 1–40 (`CampaignGenerator.Pack3`).
- **Renamed** (class, asset and name; the asset GUIDs are kept, so cards keep their talents, and old names in saves,
  boss configs and team presets still load through `CardDatabase.FindTalent`): Thief → **Knight** (Chess Piece),
  Sleep → **Lullaby**, Dexterity Drive → **Song of Swiftness**, Soul Link → **Death's Elegy** (Song & Chorus).
  Song of Swiftness lost the "+N per SPD above the enemy" part (it consumes Notes instead); Lullaby's damage cut
  shrinks per Note; Death's Elegy holds through an enemy heal by paying 3 Notes; Harmony adds Notes.
- **1v1 / 3v3 text:** Harmony, Perfect Rhythm, Bishop, King and Knight show "3v3: … 1v1: …" in the Library and only
  the part for the current battle in the battle tooltip (`Talent.ByMode`, `Talent.DescriptionFor(power, team)`).
- **Battle chips:** the Song's Notes, the moon, Werewolf's Blood, Pawn / Queen, the King's piece, element marks and
  Requiem (`CardView.SeriesChips`).
- **Library:** the grey line under every talent ("Any rarity can have it. A number with (Max …) grows…") was removed.
- Engine: `BattleEngine.CurrentAttack`, `Moon` / `AdvanceMoon`, `RunAllTalents`, `Talent.OnMoonPhase`;
  `CardRuntime.attackBoost / attackDrain` (one attack's extra damage / healing); `DamageCalculator.ElementMulFrom`.

### Added / Changed (weather, eight more talents, Prism Shift, 3v3 average ATK / DEF: 15 Dec 2026)
- **3v3 ATK and DEF are averages** (global stats; HP stays one summed pool): `CardRuntime.ForTeam` stores the averages,
  every change moves them, a THIS CARD buff adds its card's part ((100 + 100 + 114) / 3). The hit formula multiplies
  them back by the card count (`StatN`) and talent damage from ATK uses `SumAttack`, so the pace is unchanged
  (all-locked balancer: old talents' 3v3 win rates moved +0.5 on average, within noise). Trick Room and Hex compare
  averages.
- **Weather talents** (passive, `WeatherTalent`): Weatherstorm (Lightning), Sandstorm (Rock), Heatwave (Fire),
  Tsunami (Water), Deforestation (Tree), Solar Eclipse (Light), Lunar Eclipse (Dark). Every round both sides take
  true damage: 3% of max HP (3v3: 1% of each card's) + 2% per Weather Forecast stack (1 per weather card in the battle);
  the weather's element is immune, the element it beats takes double; the weather card becomes that element for good
  and can't be hit super-effectively; several weathers all hit.
- **Elemental Fury, Ironclad, Tax Collector, Time Dilation, Mother of Nature, Thief** (passive) and **Investment, Echo
  of Pain** (active): see [talents.md](../design/talents.md) and [combat.md](../design/combat.md).
- **Prism Shift** is permanent and converts both teams: THIS CARD and ALLIES take the element that counters the enemy
  cards best, every enemy card turns into the element it beats (only Light / Dark enemies: a weather's element or a
  random one; weather cards keep their element).
- 110 talents; icons generated; the new ones are kept out of campaign LOC 1–40 (`CampaignGenerator.Pack3`).

### Added (LOC Talent Randomizer, four more talents: 13 Dec 2026, later)
- **LOC Talent Randomizer** (`Editor/LocTalentRandomizer.cs`, *Tools > AniGame > LOC Talent Randomizer*, bridge
  `loctalents:FROM-TO[|seed=N][|apply][|reset][|noall]`): new random talents for the campaign enemies of a LOC range
  (both ends included) from every enemy talent, new ones included; optional "every talent at least once"; PREVIEW,
  RANDOMIZE, RESET TO DEFAULT. Saved in `Assets/Data/loc_talent_overrides.json` and re-applied by the campaign
  generator and `campaigntalents`, so a rebuild keeps it.
- **Aura Farming** (passive, reroll-only): does nothing in battle; +100% rewards after a win (+50% in 3v3); 1% chance
  to win a campaign LOC battle at once. Only from Talent rerolls (`Talent.RerollOnly`, `CardDatabase.RandomTalent(forReroll)`);
  kept out of packs, the first card, card drops, enemies, Gamble and the simulators' random cards.
- **Final Countdown** (passive): ALLIES take 5% (Max 6%) less damage; no enrage while it is in the battle; a draw
  counts as a win for its side (`BattleEngine.Finish`).
- **Backfire** (passive): the enemy's debuffs on ALLIES (stat drops too) land on the enemy (`StatusEffects.Aim`,
  bounced stat drops in `ApplyStatRules`). Two Backfire sides cancel out. (A first version also stole the enemy's
  buffs; removed the same day at the user's request.)
- **Mecha Suit** (passive): the team's HP is split into 3 parts; the first hit that crosses a line stops on it and the
  line is gone for the battle (`CardRuntime.ApplyHpDamage`).
- 95 talents; icons generated; the four are kept out of campaign LOC 1–40 (`CampaignGenerator.Pack3`).

### Changed / Added (talent scope for 1v1 and 3v3, three new talents: 13 Dec 2026)
- **Scope words:** every talent description is shorter and says in capitals who it affects: THIS CARD / YOU / YOUR
  (its own card), ALLIES / YOUR TEAM (the whole team), TEAMMATES (the other two cards). The mana cost line is gone
  except for Soul Swap, Jackpot and Damaged Shield (`ActiveTalent.ShowManaCost`).
- **3v3 rules** (every 3v3, Boss fights too): actives affect their own card; their stat gains count only that card's
  share of the team's global stats (`CardRuntime.SelfBase*`, `AddTimedBuff(..., holder)`), SPD gains stay on the card
  (`TeamMember.bonusSpeed`), evasion gains count once among the cards. Passives stay team-wide except Haste, Guts,
  Rot, Infernus (teammates half, no heal), Vanguard (its own SPD), Shatter Shield (teammates half), Opportunist,
  Gamble and Sword & Shield. True Sight's mark works only for the marking card (`BattleEngine.MarkedFor`) and hits the
  enemy card with the highest evasion. Trick Room ATK / DEF give ALLIES what they steal.
- **Talents:** Amplifier ATK / DEF +5% for every other Amplifier in the team; Mimic copies Nothingness first (either
  side), then the active of a random enemy card; Opportunist's free strike can't crit; Hypnotize with 0 immunity
  turns can be hypnotized again at once; text-only changes for Blood Pact, Final Gambit, Overcharge, Regeneration,
  Soul Link, Spell Echo, Momentum, Nothingness, Endurance, Evasion, Berserker, Blood Surge, Bloodthirster, Catalyst,
  Chaotic, Gigantify, Greedy and Slayer.
- **New talents (91 now):** Jackpot (active, 50 Mana: Heart / Diamond / Spade / Club / Joker; 3 Jokers win the battle,
  a boss takes 30% of its max HP instead), Damaged Shield (active: HP → barrier, or cash the barrier in for a heal and
  a hit; 1 Mana per point under 100), Sword & Shield (passive: ATTACKING / DEFENDING forms). Icons generated; kept out
  of campaign LOC 1–40 (`CampaignGenerator.Pack3`).
- Measurements: [talents.md](../design/talents.md#talent-scope-and-three-new-talents-2026-12-13). Bridge:
  `legacyscope[:on|off]`.

### Added (Terms of Service, Rules, Privacy, Credits: 11 Dec 2026)
- **TERMS & INFO** (`UI/TermsPanel.cs`, `Rules/Legal.cs`, texts in `Assets/Resources/Legal/`): Terms of Service, Rules,
  Privacy, Credits and Contact (Discord thisisjuli174). AniGame is stated to be a free, unofficial, non-commercial fan
  game made for learning, not affiliated with Anigame or Discord.
- First launch asks to agree (I AGREE / QUIT, per PC, again when `Legal.Version` changes); readable any time from
  SETTINGS and the button screen.
- Releases: the texts are copied next to `AniGame.exe`, and the installer shows Terms + Rules + Privacy as its licence
  page. See [legal/README.md](../legal/README.md).

### Added / Changed (talent pack 3, 3v3 balance, endless floors: 11 Dec 2026)
- **14 new talents:** Hemorrhage, Prism Shift, Mirror Coat, Overcharge, Soul Link, Blood Pact (active); Vanguard,
  Spell Echo, Harmony, Shatter Shield, Catalyst, Opportunist, Mana Conduit, Glass Cannon (passive). 88 talents now.
  New statuses: Mark, Bleed, Mirror Coat, Soul Link, timed lifesteal (`DamageKind.Bleed`, battle icons).
- **15 reworked:** True Sight (mark), Guts (cleanse or barrier, lifesteal), Purify (base heal, blocked debuffs feed
  you), Hypnotize (Mana drain, stacks drop by one, 3v3 self-hit at full strength), Paralysis (a miss still breaks
  DEF and boosts the next try), Blind (miss penalty, skill fumble), Nothingness (your own Mimic makes the enemy pay),
  Restricted Instinct (heal vs passive-only enemies), Celestial Influence (Mana gained → damage), Chaotic (heals the
  reversed amount), Assassinate (missing-HP finisher), Flurry (Break / Armor Rend / Healing Sprout, Mana per hit),
  Lucky / Unlucky Coin (% of base stats, jackpot, refund), Charge Strike (−20% damage taken while charged).
- **3v3 rules:** team-vs-team talent damage and own-active healing ×0.33 (`GameBalance.teamSkillScale`, new field;
  boss fights unchanged); attack-only buffs from actives stay on the casting card (Precision, Blood Pact, Charge
  Strike, True Sight's crit). Before: three combos won 96–97% against random teams in 2–3 rounds.
- **Talent Balancer** run on the new / reworked talents (numbers in `talents.md` › Balance notes); `[BalancerFixed]`
  marks numbers it must never change.
- **Endless floors:** after gate 20 and after Hidden LOC 20 floor 3, generated God enemies (random character,
  element, talents), each +2% power and +2% rewards (`Data/Endless.cs`).
- **Campaign:** LOC 41–100 enemies re-assigned from all 88 talents (every talent appears); LOC 1–40 and the Hidden
  floors keep theirs.
- Fixed: a Chaotic + Rot heal loop could overflow the stack.
- Later the same day: `teamSkillScale` 0.33 → 0.40 with ~17% cuts to Elemental Strike, Berserk Strike, Vengeance
  ATK / DEF and Double Edged Strike; Final Gambit pays its HP past your own barrier and hits ×2.4 in team vs team;
  Spell Echo copies of Overcharge are free (40% of the last bonus, no Mana drained) and Overcharge's max bonus is 45%;
  **Protector** now gives a barrier (20% of max HP, until it breaks) instead of a heal; **Shatter Shield** heals 100%
  of the damage that gets blocked (the enemy's barrier, Endurance, Mirror Coat, and the reflect / Thorns it ignores).
- **Catalyst** reworked: after each hit, four separate 30% (Max 36%) chances: move 1 turn of your debuff to the enemy,
  extend the enemy's debuff, extend your buff, steal 1 turn of the enemy's buff. **Glass Cannon** gives +20% (Max 24%)
  crit chance instead of crit damage.
- **Windowed mode:** FULL SCREEN OFF makes the window half the screen's width and height, and the window is resizable.

### Changed (docs, git, release tools: 10 Dec 2026)
- **Docs brought up to date** with the game: new `design/town-and-open-world.md`, `design/hidden-location-and-boss.md`,
  `design/farm.md`, `design/minigames.md`; rewritten `GDD.md`, `README.md` (root and Docs), `ux/screens-and-flow.md`
  (16 scenes, tutorials, Test Mode), `tech/architecture.md`, `tech/editor-tools.md` (every menu item and bridge
  command), `project/roadmap.md`; updated cards, combat (status table with the current asset numbers), fusion
  (materials, clones), economy (all income sources), buffs, campaign (LOC 80 buff, new power table), data pipeline
  (Hidden Location data, JSON configs), save format (every field, migrations), art guide (packs, sound bank, icon);
  `Docs/talents.csv` regenerated from the 74 talent assets.
- **`.gitignore`**: AI assistant files stay local (`/CLAUDE.md`, `CLAUDE.local.md`, `/Claude outputs/`, `.claude/`),
  plus `/bin/` and the empty `/anigame-simulation/` repo. `CLAUDE.md` and `Claude outputs/` (7 files) were already
  tracked: untrack them once with `git rm --cached CLAUDE.md` and `git rm -r --cached "Claude outputs"`.
- **Release Builder finds Inno Setup anywhere**: registry install location, PATH, common folders on every drive
  (`D:\App\Inno Setup 6` …); the ISCC.exe field accepts the folder too; a found path is remembered. Bridge `findiscc`.

### Added (game icon)
- **Game icon**: pixel-art Spire (the clock tower) rising out of clouds under a night sky, crescent moon and a pink
  crystal on top. Hand-made 64 px (big sizes) and 32 px (taskbar) masters, scaled with nearest neighbour:
  `Assets/Art/Icon/AniGame_Icon.png` (1024, Default Icon), `Assets/Art/Icon/Sizes/` (16-512), `AniGame.ico`
  (16-256, the Setup.exe icon: Release Builder writes `SetupIconFile`). **Tools > AniGame > Apply Game Icon**
  (`Editor/GameIconSetup.cs`, bridge `seticon`) sets the Default Icon + every Standalone size. Source:
  `Docs/art/icon/spire_icon.py` (+ the two masters).

### Changed (stronger stat rolls, Dec 2026)
- **Roll range ±(10 + 5 × tier)**: Common ±10, Uncommon ±15 … God ±50 (was ±(5 + 2 × tier), God ±21), on a
  **bell curve** (`GameRules.BellRoll`: average of 3 uniform rolls): at God 7.7% of rolls are +25 or better, 0.4%
  are +40 or better. `MaxStat` at God is now 252 (was 203), so bosses and the Hidden Location (which scale with it)
  grew about 24%; no extra boss buff on top (user choice).
- **Campaign LOC 80+**: floor enemies +10% HP/ATK/DEF/SPD (`GameRules.EnemyStatScaleFor`, included in POWER).

### Added (unique cards + Clone Orb)
- **One card = one build, in one slot at most** (`slot.build` is the card's build object, `SyncSlots`). PUT IN S#
  moves a card (MAIN follows); rerolls are kept with **KEEP** / **KEEP > S#**.
- **Clone Orb** (shop 50,000 gold, `OrbType.Clone`, `SaveData.cloneOrbs`, new icon `icon_clone_orb`): Collection >
  CLONE makes a frozen copy (`CardInstance.clone`). Clones only battle and **SELL** for 25,000; no rerolls, God
  Orbs, fusion, renaming, fodder, materials or dismantling.
- **Old saves**: extra slots that shared a card became free clones with their slot's build (once,
  `uniqueCardsMigrated`, message on the main menu).
- Shop: 4th item; Library: Clone Orb, Clones, Build slots; tutorials: Collection (CLONE step), Shop (Clone Orb step),
  book pages. Bridge `uniquetest` (28 checks on a fake save) and `articon` (Clone Orb icon only).

### Changed (minigames, battles)
- **Minigames**: no more picking. PLAY A RANDOM GAME draws one of the games that are on (short roulette on the
  cards); the cooldown starts on the press.
- **Battles (1v1 and 3v3)**: SKIP removed (button and Space); speed **x1 / x1.5** (was x1/x2/x4); new **PAUSE**
  (`BattlePauseMenu`, also BACK and Escape during a fight): scrollable log, RESUME / RETRY / EXIT, paid fights ask
  twice and warn that the stamina is lost. 3v3 waits now use `PausableWait` (they stop for tours and PAUSE).

### Changed (talents)
- **Mimic vs Nothingness**: Mimic pays Nothingness's 30% HP on every copy but never learns it, so it can copy it
  again (before, Mimic learned it and every later cast healed instead).
- **Hex**: the ATK/DEF swap is permanent (base stats too); only another Hex swaps back; Purify no longer undoes it.
- **Silence**: while the enemy has no Mana Regeneration from Silence, you take 25% less damage (not true damage).
- **Dominance**: while your HP% is lower than the enemy's, +12% of base DEF.
- **Momentum**: at max stacks, normal attacks heal 20% of the damage dealt.
- New talent numbers scale with rarity like every other talent number (God: 30% / 14% / 24%).

### Added (releases and updates)
- **Tools > AniGame > Release Builder** (`Editor/ReleaseBuilder.cs`, bridge `release` / `makesetup`): version bump
  (patch / minor / major), Windows x64 build to `Builds/Windows/<version>`, Inno Setup script and (with Inno Setup 6
  installed) `Releases/AniGame_Setup_<version>.exe`. A newer Setup.exe updates the installed game in place (fixed
  AppId), asks to close a running game (`Data/GameInstance.cs` mutex), removes the old game data, warns on
  downgrades; Force Single Instance is on. First build: 1.0.0, 2 min, 337 MB.

### Changed (saves survive updates)
- A save from an older game version or campaign sheet is **kept and updated** (backup first) instead of starting a
  new game; a newer-version save is kept with a warning. New field `SaveData.lastGameVersion`.
  `.gitignore`: `/Releases/`.

### Changed (20 boss gates)
- **The Boss location has 20 gates**, one per picture in `Assets/Art/Assests/Boss` (copied as 5:6 PNGs to
  `Assets/Resources/Config/Pictures/boss_<name>.png`, used as `res:boss_<name>`; each new boss is a custom
  character in `bosses.json` with its anime). Gate 1 Gintoki keeps the user's numbers (now with his picture). Gates
  2-20: Mai Sakurajima, Maomao, Violet Evergarden, Megumin, Rem, Kaguya Shinomiya, L, Light Yagami, Asuna Yuuki,
  Edward Elric, Zero Two, Ken Kaneki, Saber, Frieren, Levi, Eren Yeager, Naruto Uzumaki, Monkey D. Luffy, Satoru
  Gojou. Stats = gate 1's x1.03 per gate with a small personal twist each; gates 16-20 are God (same real stats);
  1 talent up to gate 10, 2 from gate 11; rewards: gold 5,000 + 2,500 per gate, God Orbs 1-4, God materials 1-7.
  The old gates 2-6 (Luffy, Lucy, Makima, Goku, Hinata) were replaced (backup:
  `Logs/AniGameBridge/bosses_before_20_gates.json`).
- Dev bridge: `configreload` (re-read the config JSONs after editing them by hand).

### Added (talent balancer)
- **Tools > AniGame > Talent Balancer** (`Editor/TalentBalancer.cs`, `Editor/TalentBalancerWindow.cs`, bridge
  `balance` / `balancestatus` / `balancestop` / `balanceapply` / `balancerevert`): measures every talent in 1v1
  (all vs all, every rarity) and 3v3 (on one card of a random team, random rarities) with fixed seeds, then for each
  talent outside 45-55% in either mode finds the number of its own that best moves both win rates and searches a
  value for it (model-guided steps, best real point kept); stuck talents get another number in the next pass.
  Runs in the background, changes stay in memory until APPLY TICKED (Undo / REVERT). Results in
  `Logs/TalentBalancer`. See [editor-tools.md](../tech/editor-tools.md#talent-balancer).

### Changed (traveller economy, 3v3 log, saved position)
- **Traveller rewards cut** (they never run out and fights are free, so they pay about a replay): 1v1 = the floor's
  gold (was 3x), 1 diamond per 25 LOC (1-4; was 3 + LOC/4), 1 Fusion Orb, 10% Element / 10% Talent Orb; 3v3 =
  Hidden Location replay gold (25% of a first clear; was 2x a first clear), 1 + Hidden LOC / 4 diamonds (1-6; was a
  first clear's), 1 Fusion Orb, 10% / 10% orbs (was 70% / 70%). Card chance: 1v1 = the normal floor chance (was
  2x + 10%), 3v3 = 5% (was 50%). God Orb from a God traveller = the floor chance (was 2x). Numbers at the top of
  `PlayerProfile.World.cs` (`NpcFusionOrbs`, `NpcOrbChance`, `NpcTeamCardChance`, `NpcDiamondLocStep`).
- **3v3 battle log scrolls** (last 250 lines, follows the newest line unless you scrolled up), like the 1v1 log.
- **The hero's place is saved**: `SaveData.hasTownPos / townX / townY` follow the hero every frame, are written when
  leaving town (buildings, MENU, fights), on quit / pause and every minute of walking; a new session starts there.

### Added (farm buffs, gold + fragments)
- **Farmer** (+15% farm fragments), **Lazy** (+10% storage), **Hardwork** (farm time x1.1: production and filling),
  **Reserve** (on collect, 15% of the collected farm time goes back into the storage), **Bargain** (-20% upgrade
  fragments). `BuffDefinition.fragments` (extra price), `BuffGroup.Farm` (shown under the economy column),
  pixel-art icons until UI art is regenerated (`Buffs.PixelIcon`). Farm screen: production / storage / "full in"
  include the buffs, a line lists the owned ones, Reserve shows what stayed in the storage.
- Dev bridge: `buildscene:Name` rebuilds one generated scene (used for Buffs).

### Added (open world)
- **An endless world around the town**, in chunks of 16 x 16 tiles built as you walk (the 5 x 5 chunks around the
  hero, two per frame, nearest first; chunks more than 3 away are freed). Everything comes from a **world seed** in
  the save (`worldSeed`, made on the first visit), so the same save always shows the same world, like a Minecraft
  seed. Grass and winding dirt roads on a Tilemap (dual-grid edges), four biomes (forest, pine woods, rocky, meadow)
  with trees, rocks, stumps and grass, campfires, and wandering animals (bear, boar, bunny, deer, stag, fox, wolf,
  bird). Roads continue the town's four exits.
- **Travellers (NPCs)**: one or two per chunk (none next to town), with a seeded name, rank, story, challenge and
  win / lose lines. E or click opens their dialog: story (NEXT), power, mode, their card(s) shown like a LOC enemy,
  the reward, FIGHT / LEAVE.
  - **Farther = stronger**: power = about 1 + 4.2 per chunk past the first (+-3), the LOC their card comes from.
  - **1v1** (active slot vs that campaign floor's card) or **3v3** (28 % of travellers from 3 chunks out: your 3
    slots vs a Hidden Location team scaled to their power). 3v3 needs the Hidden Location rule (3 Mythic+ cards):
    without it FIGHT is off and they say you are too weak.
  - **Free** (no stamina), retry until you win, never touches LOC / Hidden progress. 1v1 runs in `Battle`, 3v3 in
    `TeamBattle` (`GameSession.StartNpcBattle`); BACK / TOWN return to where you stood.
  - **Pays once**, scaled with power: gold, diamonds, Fusion Orbs, a chance of an Element / Talent Orb and of a
    card (your hero at the rarity of their card; a God enemy can drop a God Orb). Then they **leave for good**: the
    save only keeps the ids of beaten travellers (`npcDefeated`, `"chunkX,chunkY,index"`).
- **The Old Mine and the Hidden Portal left the town**: the mine stands about 4.5 chunks east on the east road, the
  portal about 4.5 chunks north beside the north road. The button screen's BOSS / HIDDEN still teleport there.
- **The minimap follows you**: 64 x 48 tiles around the hero (built from the loaded chunks), travellers in red, the
  mine (gold) and portal (purple) pinned to the edge while far away.
- Library > Town: "The open world" and "Travellers". Town tour: an open-world step; mine and portal steps give the way.
- Dev bridge: `townwarp:x,y` (reload the town with the hero there), `npctalk` (dialog of the nearest traveller),
  `worldshot:name`; `render` now draws the UI layer only.
- Files: `Town/WorldGen.cs` (seeded generation), `Town/WorldStreamer.cs` (chunks, tilemap, minimap colours),
  `Town/WorldNpc.cs`, `Town/WorldAnimal.cs`, `Town/NpcDialog.cs`, `Data/NpcInfo.cs`, `Data/PlayerProfile.World.cs`.
  `TownGrid` keeps one walk grid per loaded chunk (unloaded = blocked); A* searches a window around the hero.

### Changed
- The camera no longer stops at the town's edges. A bakery was added in the south-east corner of town.

### Changed (town is the whole game)
- **The game starts in the town** (Town is the first scene; when Unity opens the button screen by itself it goes
  straight to the town). The old main menu is now the **button screen**: YOUR HOUSE, MENU or Escape in town opens it;
  its "< TOWN" / Escape returns. Its module buttons **teleport** the hero to the building (light burst, the knight
  materialises) and the building opens by itself: PLAY = Spire, COLLECTION / build slots = card chest, FARM, GACHA,
  SHOP, BUFFS, LIBRARY, CHARACTER, HIDDEN (if open), BOSS (if open), MINIGAMES, TUTORIAL = school. SETTINGS, RESET
  and QUIT stay on the button screen.
- **Storage** (the Storage House, where the Tavern was) opens SETTINGS in town; EXPORT / IMPORT SAVE opens the
  button screen's save panel.
- **Minimap** (top left): the town, a red dot for the hero, the visible area, and the hero's tile as (x, y)
  (x east, y north, (0, 0) = south-west corner).
- **Clean hitboxes**: the walk grid comes from the visible pixels of each sprite (8 px cells, a cell blocks when a
  third of it is solid): houses block their lower 78 %, trees only their trunk, bushes / props their lower half.
  No more invisible walls.
- **The Spire is tall, not deep**: only its base blocks, so you can walk behind it (the tower hides the knight).

### Changed (tours, battle pause, BACK)
- **Town tour** visits every building: the camera glides to it and the tour frames it (steps target `world:<id>`;
  `TutorialRunner.WorldRect` / `WorldFocus` are provided by the town). 17 steps: Spire, house, chest, guild,
  merchant, fortune teller, wizard, library, farm, toy maker, school, old mine, portal, getting in, resources, menu.
- **Battle tour pauses the battle**: playback waits between events and inside them (`UI/PausableWait.cs`) while
  `TutorialRunner.HoldBattle` is true: the tour is running, queued for this battle, or its first-battle offer is
  up (the first battle waits for START TOUR / NOT NOW). 1v1 and 3v3.
- **BACK / Escape go to the previous screen** (`GameSession.Back`, a history kept by `GameSession.LoadScene`):
  e.g. Hidden Location > CHANGE TEAM > BACK = Hidden Location. Fights are never returned to; going to a screen
  already in the trail cuts the trail there. With no history, BACK goes to the town (location map: the Spire).

### Added (sound, Escape, portal)
- **Real music and sounds** from `Assets/Art/SoundSFX`, collected into `Assets/Resources/SoundBank.asset` by
  `Editor/SoundBankBuilder.cs` (builds itself when missing; Tools > AniGame > Steps > Build Sound Bank to redo it;
  entries editable in the Inspector). Music per screen (`Audio/MusicPlayer.cs`): menu = Willow's Waltz (main menu,
  character), town = Mosslight Market (town, Spire, map), calm = Tea Beneath the Trees (collection, library, buffs,
  shop, gacha, farm), night = Burrow Beneath the Stars (Hidden Location, boss, minigames), battle = BGM7 Twilight
  Battle (1v1 and 3v3 fights). Sounds (`Audio/SfxSynth.cs` plays bank clips first, synth as fallback): every button
  = Menu Select 1-4, opening a pack = pack_open, attacks = human_atk_sword, hits = sword_hit (crits louder + a
  human_damage cry), misses/evades = sword_miss, charging = human_charge, knock-outs = human_damage. Music .mp3/.ogg
  is used when a .wav copy exists (the .wav copies are not needed).
- **Escape** (`UI/EscapeRouter.cs`): closes the top dialog (CLOSE / X / CANCEL / OK / NOT NOW), otherwise presses
  the screen's BACK (in town: MENU). Dialogs with their own Escape handling and the guided tours keep theirs.
- **Town**: buildings can be used from any side (walk up to any wall and press E; clicking a building walks to the
  door or the nearest free wall). The Hidden Portal always spins; entering it plays a portal animation (the crystal
  speeds up, the knight is pulled in, purple flash) and coming back pops the knight out of it. The Hidden Location
  screen shows the animated crystal (`UI/UIFrameAnim.cs`).

### Changed
- **Town art now comes from the packs in `Assets/Art/Assests`** (replacing the generated art): the player is the
  animated Knight (idle 4 + walk 7 frames, flipped for left), buildings from Tiny Top-Down Village (Spire = the clock
  tower made 7 bands taller; house = Stone Village House; Adventurers' Guild = character; Merchant House = shop;
  Fortune Teller's Tent = gacha; Wizard Hut = buffs; Library; Farmer's House = farm; Toy Maker's = minigames;
  Mine Entrance = bosses; School = tutorials; Tavern and Church as scenery), the portal shard GIF (9 frames) as the
  Hidden Portal, Mystic Woods grass/dirt (dual-grid paths), trees, bushes, chest (opens when you come
  close), signs, crates and slimes, and trees/rocks/flowers from pixel_16_woods. Map 40x30 tiles; 16 px art drawn at
  2x (32 px per tile), the knight at 1x. Spire screen uses the clock tower pieces at 6x.

### Added
- **Pixel-art town** (scene `Town`), the new hub: a 44x32-tile Stardew-style town drawn at 32 px per tile. Walk with
  WASD / arrows (Shift runs) or click to walk (A* on an 8 px walk grid); E / Space / Enter or a click on a building goes
  in, and leaving a module brings you back out of its door. Buildings: The Spire (LOCs), House + Card Chest
  (collection), Hero Statue (character), Orb Merchant (shop), Pack Shrine (gacha), Enchanter (buffs), Library, Farm,
  Arcade Tent (minigames), Boss Gate (chained while locked), Hidden Portal (grey while asleep), notice board + sage
  (tutorials, tips). Signs over buildings show the farm fill, minigame READY, new tours and unlock progress. Pixel
  camera: URP Pixel Perfect Camera, 640x360 reference (3x at 1080p). MENU opens the classic main menu.
- **The Spire** (scene `Tower`): the 100 LOCs as floors of one tall tower, LOC 1 at the bottom; click a floor to open it
  on the location map. The location map's BACK returns to the Spire; every other screen's BACK returns to town.
- Art: original pixel art generated by script (`Assets/Resources/Pixel`, 59 sprites + `town_layout.json` with
  positions, colliders, doors and the walk grid). Import settings by `Editor/PixelArtImporter.cs`
  (Tools > AniGame > Reimport Pixel Art). Scenes: `Editor/TownSceneBuilder.cs` builds Town and Tower by itself once
  (or Tools > AniGame > Steps > Build Town Scenes). Code: `Scripts/Town/*`. Town and Spire tutorials and Library
  entries (Library > Town) added.
- **Resource farm** (main menu > FARM, scene `Farm`): one level, upgraded with fragments (10 for level 2, x2 per level,
  max 30). Per hour: fragments 10 +10/level, gold 100 +150/level, card materials 1 +1 every 2 levels, orbs 1 +1 every 3 levels
  (Fusion / Element / Talent weighted 1 / shop price), diamonds 1 +1 every 2 levels. Storage 4 h +30 min/level; a full
  storage stops production. Card materials (fusion fodder): a new rarity every 4 levels (Uncommon at 5 ... Legendary at 25), each growing to
  its full chance over 4 levels (10 / 8 / 5 / 3 / 1.5 / 0.5%). Floor wins also give fragments (2 + LOC/10). Every
  number is in Test Mode > FARM SETTINGS (`Assets/Resources/Config/farm.json`). Code: `Data/FarmConfig.cs`,
  `Data/PlayerProfile.Farm.cs`, `UI/FarmScreen.cs`, `UI/FarmConfigPanel.cs`. Farm tutorial added.
- **Tutorials** (main menu > TUTORIAL): a guided tour for every module (main menu, character, map, battle,
  collection, packs, shop, buffs, library, Hidden Location, boss, minigames, settings). A tour dims the real screen,
  frames one object at a time and explains it (BACK / NEXT / SKIP TOUR). The first visit of a screen offers its tour;
  finishing a tour the first time gives a small reward (Test Mode > TUTORIAL REWARDS, `tutorials.json`). The
  TUTORIAL menu also holds the tutorial book: every tour's text plus more detail, with numbers from the live rules.
  The battle tour starts in the next battle (fights cost stamina). Code: `Data/TutorialContent.cs`,
  `UI/TutorialRunner.cs`, `UI/TutorialMenu.cs`, `UI/TutorialConfigPanel.cs`, `Data/TutorialConfig.cs`.
- **Boss** (main menu, unlocked with 1 God card): one location with many gates fought in order; your 3 build slots
  against one boss that acts 3 times a round. Bosses give God Orbs, materials and gold (replays 25%). Test Mode >
  BOSS EDITOR adds/orders gates, picks each boss's character (name and picture) and sets its stats, talents and
  rewards (`Assets/Resources/Config/bosses.json`). Bridge `bosssim` tests every gate.
- **Minigames** (main menu): Flappy Hero, Anime Quiz, Lucky 777, Roulette, Higher or Lower and Memory Match, with one
  shared 5-minute cooldown. Test Mode > MINIGAME PRIZES sets the cooldown and every prize line
  (`Assets/Resources/Config/minigames.json`).
- **Hidden Location** (3v3 mode, 20 LOCs × 3 floors, unlocked with 3 Mythic+ cards) with its own screens
  (`HiddenLocationScreen`, `TeamBattleScreen`), AniList-based enemy data and a Hidden Location simulator.
- **1v1 Talent Matrix** (every talent vs every talent) in Test Mode and *Tools > AniGame*; dev bridge commands
  `talentmatrix`, `matrixtry`, `floorcheck`, `hiddensim`, `hiddengen`, `hiddentest`.
- **Healing fatigue:** after round 10 all healing received drops 5% per round (`GameBalance.asset`).
- Barriers are drawn on the HP bars (light-blue part + "+N").
- `Docs/talents.csv`: every talent with its description and numbers.
- **Floor simulator** (`Battle/FloorSim.cs`, bridge `floorsim[:battlesPerFloor][|fromLoc-toLoc][|max]`): every talent alone
  fights every campaign floor of a LOC range on the 1v1 matrix card (or a max God card with `max`), in the background.
  CSVs in `Logs/AniGameBridge/FloorSim` (summary, by LOC, floors, lost floors, worst-floor logs).
- **Card editor:** clicking a card's name in the collection opens EDIT CARD: its own name *and* picture (anime gallery
  or a PNG/JPG from the PC, path or URL). Each saved copy keeps its own; the Character screen only changes what a
  card hasn't been given itself. Imported card pictures are stored in `persistentDataPath/pictures` and travel in
  save exports.
- **Card Pack prizes:** a minigame prize can be a Common, Rare, Super Rare or Ultra Rare Pack, opened for free at once
  (the result shows what came out). The default prize tables now hand out packs.
- **Boss editor pictures:** CHANGE PICTURE gives a boss its own picture (gallery or imported, saved in
  `Assets/Resources/Config/Pictures`), and + ADD CHARACTER in the character picker makes a reusable boss character
  (name, anime, element, picture), stored in `bosses.json`.
- Battle log: normal attacks and element-scaled skills say how well they hit — *SUPER EFFECTIVE!* (+25%),
  *slightly effective* (+12.5%), *not very effective* (−12.5%), *barely effective...* (−25%) — with the multiplier.
  Neutral matchups add nothing.

### Changed
- Talent Orb: 1,000 gold (was 7,000), so a talent reroll without an orb costs 1,000 gold too.
- Stamina: max 150 (Potion of Stamina +50, so 200), regeneration +2 every 5 minutes (Stamina Master doubles it to +4).
- Talents: Blaze / Poison ticks can miss and a miss removes every stack; Leech heals only the damage dealt;
  Burst Barrier halves Mana Regen while up; Overload keeps decaying below base; Death's Dance hits clear 10%;
  Dexterity Drive gains SPD each cast; Sleep isn't broken by attacks (−30% hits, caster Mana Regen −50%);
  Celestial Blessing fires at its own cost; Rot gains ATK from the healing it stops; **Silence is now a passive**
  (stops the enemy's Mana Regen after it casts); Nothingness punishes every copy; Hex gains the ATK/DEF gap;
  Blackhole takes 30% of what it swallows and halves its owner's gains.
- Talents: Regeneration ticks can fail (10% +10% per extra stack) and lose a stack; Slayer uses the enemy's current
  HP; Counter Stance can evade and counter skill damage; Assassinate replaces that turn's normal attack; Frostbite's
  Freeze chance grows as the enemy's SPD drops (up to 60%).
- Player-facing text no longer mentions test or balance settings outside Settings and Test Mode.
- [talents.md](../design/talents.md) and [combat.md](../design/combat.md) rewritten for the current 74 talents.

### Fixed
- The game froze on the Collection with thousands of cards: the grid now shows 60 cards per page (< > buttons), the
  fusion fodder list shows the 60 weakest, and auto merge shows at most 60 result tiles and saves once at the end.
  A pack prize opens at most 10 packs and saves once; switching a prize line to Card Pack resets its amount to 1.
- A card with several actives no longer gets stuck when one of them can't be cast any more (Soul Swap).
- Burst Barrier: damage beyond the barrier goes to the HP before the explosion, and the battle screen says
  "BLOCKED" only when the whole hit is held.

## Earlier unreleased work (2026-11-24)

### Added
- `Assets/Scripts/UI/Fx/` animation module: `UIFx` effects (sparks, confetti, slashes, flashes, shakes, slow
  motion…), `ScreenFader` scene transitions, `ScreenIntroRunner` panel intros, and the `FxBob`, `FxBreathe`,
  `FxSpin`, `FxShaker`, `FxTween`, `FxParticles` components.
- `TooltipTrigger.cs`: the hover-tooltip component, moved out of `UITooltip.cs` into its own file.
- New synthesised sound effects: `whoosh`, `swoosh`, `impact`, `slash`, `charge`, `sparkle`, `fail`, `coin`.
- Project documentation: `README.md`, `CLAUDE.md`, and `Docs/` (GDD, design specs, screens, art, technical
  docs, roadmap, this changelog).

### Changed
- Large battle screen update (~400 lines) and card view update (~220 lines) for the new effects.
- Collection, Gacha, Buffs, Shop, Main Menu, Location Map, Character and Library screens updated for effects
  and tooltips. All scenes rebuilt.
- `GameSession.LoadScene` now goes through `ScreenFader` instead of loading scenes directly.
- Dev Bridge: more commands for testing.

## 2026-11-18: Initial commit (`53e815d`)

The first git commit. It contains the whole game as described in these docs, including the four backup
folders below.

## 2026-11-15: Permanent buffs, stamina rules, single-character rule, UI pass 2

Reconstructed from `_Backup_before_buffs_2026-11-15`, `_Backup_before_ui2_2026-11-15`, and comments dated
15 Nov 2026.

- Added the 22 permanent buffs and their mixed gold/diamond prices (`Buffs.cs:18`).
- Added stamina: max 80, 5 per fight, +1 every 5 minutes, +2 on a first clear, refill when a location
  unlocks (`GameRules.cs:70`).
- Changed: the player's own character became the only character you can collect (`PlayerProfile.cs:17`).
- A second UI pass ("ui2").

## 2026-11-14: Single upgradable card system

Reconstructed from `_Backup_before_single_card_2026-11-14`.

- Moved to the "1 upgradable card" design: one base of 100 for every stat, rarity multipliers, rolls,
  fusion with fodder, rerolls.

## 2026-11-13: Before AI-assisted development

Reconstructed from `_Backup_before_claude_2026-11-13`: the scripts and `SampleScene` as they were before
AI-assisted work began.
