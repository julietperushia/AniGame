# Save format

**Source of truth:** `Assets/Scripts/Data/PlayerProfile.cs` (`SaveData`, load/save, integrity),
`Assets/Scripts/Data/SaveTransfer.cs` (export/import), `Assets/Scripts/Data/CardInstance.cs`

## Files

All files live in `Application.persistentDataPath`. To find the folder, use **Tools › AniGame › Save Data ›
Show Save File**, or **Main Menu › SAVE DATA › OPEN SAVE FOLDER**.

| File | What |
|---|---|
| `anigame_save.json` | The save: `SaveData` written with `JsonUtility`, pretty printed, signed |
| `anigame_save.json.bak` | A copy written on every save; used if the main file fails its integrity check |
| `anigame_save_backup_<tag>_<timestamp>.json` | Created before a reset, a tamper recovery, or an import |
| `character_portrait.png` | The imported player picture |
| `pictures/*.png` | Pictures imported for single cards (EDIT CARD); a build points at one with `picture = "pic:ID"` |
| `Exports/*.anisave` | Save exports for moving to another PC |
| `image_cache/` | Portraits downloaded at runtime |

A `PlayerPrefs` key (`AniGame.SignedSave`) records that a signed save exists.

## `SaveData` fields

From `PlayerProfile.cs` (`SaveData`):

| Group | Fields |
|---|---|
| Version | `version` (save schema, currently **2**), `dataVersion` (campaign sheet hash), `lastGameVersion` (game version that last opened it) |
| Character | `hasCharacter`, `characterName`, `characterSource` (`""`, `"file"`, or `"gallery:<card key>"`) |
| Currencies | `gold`, `diamonds`, `fusionOrbs`, `elementOrbs`, `talentOrbs`, `godOrbs`, `cloneOrbs` (Dec 2026) |
| Stamina | `stamina`, `staminaTimestamp` (Unix seconds of the last regen tick) |
| Cards | `nextUid`, `cards` (list of `CardInstance`; `clone` = frozen copy made with a Clone Orb), `slots` (3 × `BuildSlot`; a card is in one slot at most and `slot.build` is saved but re-linked to `card.build` on load), `activeSlot`, `uniqueCardsMigrated` (old slot builds turned into clones once) |
| Account | `buffs` (list of buff ids), `clearedFloors` (one count per LOC: how many floors are cleared) |
| Materials | `materials` (9 counts, one per rarity), `autoExchange`, `autoExchangeMaxTier` |
| 3v3 | `hiddenCleared` (Hidden Location floors cleared, 1–60), `hiddenWins`, `bossCleared` (gates cleared), `bossWins` |
| Side modes | `minigameReadyAt` (Unix time of the next game), `minigamesPlayed`, `fragments`, `farmLevel`, `farmLastCollect`, `farmCarry` (5 unpaid fractions), `farmCollects`, `tutorialsDone`, `tutorialsOffered` |
| Stats | `battlesWon`, `battlesLost`, `packsOpened`, `fusionsSucceeded`, `fusionsFailed`, `goldSpent`, `cashbackEarned` |
| Settings | `battleSpeed` (1 = x1, 2 or more = x1.5), `sfxVolume`, `musicVolume` |
| Open world | `worldSeed` (the whole map comes from it; 0 = not made yet, made on the first town visit), `npcDefeated` (ids `"chunkX,chunkY,index"` of beaten travellers: the only change a player makes to the world), `hasTownPos` / `townX` / `townY` (where the hero last stood, in tiles; the game reopens there) |
| Protection | `integrity` (HMAC of everything else) |

`CardInstance`: `uid`, `key` (always `"player"`), `rarity` (int), `build` {`hp`, `atk`, `def`, `spd`, `element`
(int), `talent` (name), `talent2`, `name` (own name, empty = the character's), `picture` (own picture: `gallery:KEY` or
`pic:ID`, empty = the character's)}, `locked`, `godBonus`, `clone` (frozen copy made with a Clone Orb). Save exports also carry the `pic:` files (`cardPictures`).

## Integrity (anti-cheat)

- On save, the JSON is signed with **HMAC-SHA256**: `integrity` is cleared, the JSON is hashed, and the hash is
  stored (`PlayerProfile.Sign`).
- On load, if the hash doesn't match:
  1. the bad file is backed up as `tampered`,
  2. the `.bak` is tried,
  3. if that also fails, a **new game starts**, and the main menu shows a warning once.
- An unsigned save (from before protection existed) is accepted **once**, then signed. After that, an unsigned
  file counts as edited.
- **Limitation:** the HMAC key is a constant in the source (`PlayerProfile.cs:193`). This stops casual editing of
  the JSON, not a determined player. Don't copy the key into docs or tickets.

## Versioning and resets

From `PlayerProfile.Load`. Since the Setup.exe updates (Dec 2026) a save is **never replaced because of a version
change**. When `version` ≠ `PlayerProfile.SaveVersion` (2) or `dataVersion` ≠ the current campaign sheet hash
(`CardDatabase.dataVersion`, the MD5 of `campaign.csv`), the save is backed up (`anigame_save_backup_v<n>_...` /
`..._campaign_<hash>_...`), then kept: `version` and `dataVersion` are updated and `Validate()` repairs what changed
(missing lists, cards and slots). A save from a **newer** game version (the player installed an older Setup.exe) is
also kept, with a one-time warning. `lastGameVersion` records the game version that last opened the save.

So editing the campaign sheet no longer wipes progress; cleared floors simply carry over by LOC and floor number.

### Rules for changing the save

- Adding a field is safe: `JsonUtility` gives missing fields their default, and `Validate()` repairs null lists.
- Renaming or removing a field loses that data. If a change needs converting old saves, increase `SaveVersion` and
  convert in `Load` (the save is kept, never reset).
- Enum values (`rarity`, `element`) are stored as integers. **Only add new values at the end.**
- Buff ids are stored as strings. **Never rename them.**

## Export and import (`.anisave`)

`SaveTransfer`, available from the main menu's SAVE DATA panel and from **Tools › AniGame › Save Data**.

| Field | Meaning |
|---|---|
| `format`, `formatVersion` | File type check |
| `saveVersion`, `gameVersion`, `dataVersion`, `exportedAt` | Provenance |
| `characterName`, `cardCount`, `highestLocation` | Shown in the confirmation step before import |
| `save` | The full `SaveData` |
| `portraitPng` | Base64 of the imported portrait (empty for a gallery portrait) |
| `hash` | HMAC of everything above; edited files are refused |

On import, the current save is backed up first (`before_import`). If the file was made with a different
campaign sheet, it is **still accepted**: cards and buffs are kept, its `dataVersion` is updated to the current
one, and a warning says floor progress may not match. This is the one way to carry a save across a sheet change
today.

## Cloud save

Optional, since 21 Dec 2026 (`Data/CloudAccount.cs`, `UI/CloudSavePanel.cs`; Settings > Save data > **CLOUD SAVE /
LOG IN**). Nothing changes for players who never log in. The local save stays the real save: the cloud copy is only
made or loaded **by hand** (SAVE TO CLOUD / LOAD FROM CLOUD, each asks to confirm; loading backs up the current
save first, like an import). Don't add automatic uploads or downloads.

- **Storage:** Unity Cloud Save, per player. Player file `anigame_save` = the signed `.anisave` text (same as
  EXPORT, `SaveTransfer.BuildExportText`); player data item `save_info` = a small JSON summary shown before loading.
  Only the signed-in player can read or write them.
- **Accounts:** Unity Authentication. Username + password directly in the game; Google and Discord through the
  Battle Log Analyzer server (`/auth`, `Services/LoginBroker.cs`), which keeps the OAuth secrets and a Unity service
  account, and hands the game Unity tokens for the Custom ID `google-<id>` / `discord-<id>` (browser -> server ->
  `http://127.0.0.1:<port>/anigame-login` with a one-time code, checked with a PKCE verifier). The last login is
  remembered (`PlayerPrefs` `AniGame.Cloud*` + Unity's session token) until LOG OUT.
- **One account, several logins:** a login that isn't linked to anything yet makes a new account. While logged in,
  LINK GOOGLE / LINK DISCORD add that login to the current account (the game sends its Unity access token with the
  one-time code; the server passes it to Unity's Custom ID sign-in, which links instead of creating) and ADD USERNAME
  adds a username + password (`AddUsernamePasswordAsync`). Any linked login then opens the same cloud save. A Google /
  Discord account that already has its own AniGame account can't be linked (the panel says so).
- **Sleeping server:** Render's free plan sleeps after 15 minutes without visitors and answers "Bad Gateway" while it
  wakes up (up to about a minute). The game pings `/healthz` first (`BattleAnalyzerLink.WakeAsync`) before opening the
  browser for Google / Discord or uploading a battle log, so players see "Waking up the server..." instead.
  `GET /auth/check` tests the Unity side of the login server and says what to fix.
- **One-time setup** (owner):
  1. Unity Cloud dashboard, project AniGame: Authentication > Identity providers > add **Username & Password** and
     **Custom ID**; open Cloud Save once.
  2. Unity Cloud > Administration > Service accounts: new account with the project role **Player Authentication Token
     Issuer**, make a key.
  3. Google Cloud console: OAuth client (Web application), redirect URI
     `https://anigame-battle-log-analyzer.onrender.com/auth/google/callback`. Discord developer portal: application,
     OAuth2 redirect `https://anigame-battle-log-analyzer.onrender.com/auth/discord/callback`.
  4. Render > the analyzer > Environment: `Auth__Google__ClientId/ClientSecret`, `Auth__Discord__ClientId/ClientSecret`,
     `Unity__ServiceAccountKeyId/ServiceAccountSecret`, optionally `Unity__EnvironmentId` (production's id). Never
     put these in the repo. `/auth/providers` shows which logins are on.

## Validation on load

`PlayerProfile.Validate` repairs common problems: null lists, cards without a build (re-rolled), `nextUid`
behind the highest uid, slots pointing at missing cards, no card in any slot (it slots the first card), no cards
at all (it gives a new starter), an invalid active slot, and stamina above max. It also runs one-time migrations:
the **unique-cards migration** (`uniqueCardsMigrated`: the first slot holding a card gives that card its build, every
later slot holding the same card gets a free clone with its own build, and the main menu says so once) and, on every
load, re-links each slot's build to its card's build (`SyncSlots`).
