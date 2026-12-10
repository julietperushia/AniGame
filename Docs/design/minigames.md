# Minigames

**Source of truth:** `Assets/Scripts/UI/MinigamesScreen.cs`, `Assets/Scripts/UI/Minigames/*.cs`,
`Assets/Scripts/Data/MinigameConfig.cs`, `Assets/Resources/Config/minigames.json`, `Assets/Scripts/Data/Prize.cs`,
`Assets/Scripts/Data/PlayerProfile.Minigames.cs`

Quick games with prizes, at the **Toy Maker's** in town (scene `Minigames`, built at runtime).

## How it works

- **You don't pick the game.** PLAY A RANDOM GAME draws one of the games that are switched on (equal chance), with
  a short roulette over the game cards, then opens it (December 2026; before, each game had its own PLAY button).
- **One shared cooldown**: `cooldownMinutes` = **5**. It starts when you press PLAY, so closing a game early doesn't
  give a new draw (`SaveData.minigameReadyAt`).
- Your score pays the **best prize line reached**. A pack prize is opened at once (at most 10 packs per prize,
  `Prize.MaxPacks`) and the result screen lists what was inside.
- The cards on the screen show each game's rules and prize lines, and IN THE DRAW or OFF.

## The games

| Game | Id | Play | Score |
|---|---|---|---|
| Flappy Hero | `flappy` | Fly your character through pipes (Space / click / tap) | Pipes passed |
| Anime Quiz | `quiz` | 5 questions about anime characters and AniGame | Right answers (of 5) |
| Lucky 777 | `slots` | One spin of 3 reels | 1 = pair, 2 = three of a kind, 3 = 777 |
| Roulette | `roulette` | One spin of the prize wheel | Each segment is a prize (weighted) |
| Higher or Lower | `higherlower` | Is the next character's POWER higher or lower? | Right guesses in a row (max 10) |
| Memory Match | `memory` | Find the 6 pairs in 45 seconds | Pairs found (of 6) |

## Prizes

Every game has a list of prize lines (`PrizeTier`: minimum score, weight, label, prize). Prize types (`PrizeType`,
append-only): Gold, Diamonds, Fusion / Element / Talent / God Orbs, Stamina, card Material (with a rarity), card
**Pack** (with a pack id). Edit them in Test Mode › **MINIGAME PRIZES** (`UI/MinigameConfigPanel.cs`), which writes
`minigames.json`; a game can also be switched off there.

Current `minigames.json` (summary):

| Game | Prize lines |
|---|---|
| Flappy Hero | 3 pipes: Common pack · 8: Rare · 15: Super Rare · 25: Ultra Rare |
| Anime Quiz | 2 right: Common pack · 3: Rare · 4: Super Rare · 5: Ultra Rare |
| Lucky 777 | Pair: Rare pack · Three of a kind: Super Rare · 777: 3 Ultra Rare packs |
| Roulette | 8 weighted segments: card packs, 1,000 gold, 10 diamonds, 30 stamina, 2 Fusion Orbs, a Talent Orb, a GOD ORB (weight 1) |
| Higher or Lower | 3 in a row: Common pack · 5: Rare · 7: Super Rare · 10: Ultra Rare |
| Memory Match | 2 pairs: Common packs · 4: Rare packs · 6: Super Rare packs (the file says 300 / 1,000 / 15; capped at 10 packs) |

Some roulette labels ("200 Gold", "500 Gold") no longer match their prizes (card packs). Fix the labels in
MINIGAME PRIZES if that wasn't intended.
