# Art and audio guide

**Source of truth:** `Assets/Art/UserArt/README.txt` (exact file names and sizes), `Assets/Scripts/UI/UITheme.cs`,
`Assets/Editor/AnimeArtGenerator.cs`, `Assets/Scripts/UI/CardFrame.cs`, `Assets/Scripts/UI/AnimeBackground.cs`,
`Assets/Scripts/UI/Fx/`, `Assets/Scripts/Audio/`

## Visual direction

*Inferred from the current build. Confirm or replace it.*

- **Anime / gacha UI:** dark backgrounds with saturated accent colours, pink-purple highlights, drifting sakura
  petals, halftone dots, light rays and manga speed lines.
- **Rarity is the loudest visual signal.** Every rarity has its own colour and frame, and the effects grow with
  rarity ([below](#rarity-frames)). God frames get an animated rainbow tint.
- **Element colours** are fixed and appear everywhere (badges, damage numbers, the chart). See
  [elements.md](../design/elements.md#the-9-elements).
- **Everything moves:** scene wipes, panels sliding in, buttons that bob and breathe, screen shake and slow
  motion on big hits.

## Pixel art (town and Spire)

The town, the open world and the Spire use **third-party pixel-art packs** from `Assets/Art/Assests` (credits
below), cut by the cloud art scripts into `Assets/Resources/Pixel/` at **32 px per tile** (16 px environment art
scaled ×2; the knight at 1×): PNG per sprite, sprite sheets, `town_layout.json` (map, objects, colliders, doors,
walk grid) and `world_sprites.json` (open-world props and animals). Import settings come from
`Editor/PixelArtImporter.cs`: Point filter, 32 PPU, no mipmaps, uncompressed; pivots `ground` = bottom-left,
`tower_*` / `ui_*` = centre, everything else = bottom-centre. Names: `bld_*` buildings, `obj_*` props and trees,
`knight_idle|walk|talk_*` hero frames (faces right, flipped for left), `npc_guide_*`, `sheet_tiles` (world ground),
`sheet_npc_0-3` (travellers), `sheet_animal_*`, `bld_portal_0-8`, `tower_*` Spire pieces (64 px wide).
Replacing a PNG with one of the same size and name keeps everything working; moving a building means editing
`town_layout.json` (its collider, door and the walk grid).

### Music and sounds (Assets/Art/SoundSFX)

`SoundBankBuilder` matches files by name: "Twilight Battle" = battle music, "Mosslight Market" = town,
"Willow" = menu, "Tea Beneath" = calm, "Burrow Beneath" = night; "Menu Select" = click, "pack_open" = pack,
"atk_sword" = sword_swing, "human_charge" = charge_up, "human_damage" = hurt, "sword_hit" = sword_hit / sword_crit,
"sword_miss" = sword_miss. Variants (_1, _2, _3) are picked at random. Music is streamed (Vorbis), sounds are
decompressed on load. Music credit: **Forest Folk loop pack by Prompt.fm** (credit required).

`Margaritana/mg_*` (Alchemy & Card Game SFX pack): `mg_buffup` = buff_gain, `mg_debuff` = debuff, `mg_block` = block,
`mg_shatter` = shield_break, `mg_potion` = heal, `mg_skill` = skill, `mg_awaken` = awaken, `mg_chains` = chains,
`mg_cardplay` = card_play. Its licence lets the sounds ship inside the game but forbids sharing the files, so this
folder is git-ignored; without it these ids fall back to synthesised sounds. Credit (appreciated):
"Sound effects: Margaritana (Tabletop & Card Game SFX)".

### Third-party art in the town (credits)

- Knight player 1.4 by **@Jump_Button** (credit required for commercial use; no AI/NFT use).
- Tiny Top-Down Village by **Pixel-Deck** (pixel-deck.com; credit appreciated).
- Mystic Woods (free) sprites by **Game Endeavor** (only the free parts are used; the greyed "Premium" tiles are not).
- pixel_16_woods v2 (free) tileset; portal shard animation (portal-shard-game-asset.gif).
- Super Retro World Character Pack by **Gif (@gif_not_jif), Noiracide (@Noiracide) and Romi (@DessRomaric)**:
  the travellers of the open world (credit required; no NFT / metaverse / AI use; don't redistribute the raw pack).
- Minifolks Forest Animals (bear, boar, bunny, deer, fox, wolf, bird) and the FreeEnvironment pack (pines, bare
  tree, big rock, grass): the open world.

Open-world sheets are sliced at runtime (`PixelArt.Sheet`): `sheet_tiles` (34 px cells = a 32 px tile with a 1 px
extruded edge, so the camera never samples the next tile: no seams), `sheet_npc_0..3` (12 x 8 frames of 32 x 40),
`sheet_animal_*` (row 0 idle, row 1 walk), `sheet_campfire`. `world_sprites.json` holds the collision cells of each
world object and the minimap colours of the town.

The town sprites in `Assets/Resources/Pixel` are cut from these files by a script (not hand-edited): environment
art is scaled 2x so 16 px tiles become 32 px, the knight stays 1x.

### Game icon

The .exe / taskbar / Setup.exe icon is the Spire at night (original pixel art, drawn by script). Masters:
`Docs/art/icon/spire_64.png` (used for 64 px and up, scaled x2/x4/x8/x16) and `spire_32.png` (simplified for
32 px and down; 16/20/24 are smooth downscales). To change it, edit `Docs/art/icon/spire_icon.py` (or the two PNGs),
export the sizes into `Assets/Art/Icon` and run **Tools > AniGame > Apply Game Icon**. Keep the icon readable at
16 px: one strong silhouette (the tower), few details, high contrast.

## How art gets into the game

```mermaid
flowchart LR
    U["Assets/Art/UserArt/<br/>(your files)"] -->|found| T[UITheme.asset]
    G["AnimeArtGenerator<br/>(procedural placeholders)"] -->|missing file| P[Assets/Art/UI/Generated] --> T
    T --> UI[Every screen]
```

1. Put a file with the **exact name** listed in `Assets/Art/UserArt/README.txt` into the right subfolder.
2. Run **Tools › AniGame › Steps › 4. Generate UI Art** (or Build Everything).
3. Any slot you didn't fill keeps a generated placeholder. All art references live in one asset,
   `Assets/Resources/UITheme.asset` (44 slots).

**Use PNG for every icon.** Unity's legacy `Text` can't show colour emoji.

### Replaceable art

Full list and file names: `Assets/Art/UserArt/README.txt`. This is a summary, not a copy.

**Card frames and talent icons (Dec 2026)** are now real art in `UserArt/Frames` and `UserArt/Talents`, made by the
scripts in `Tools/ArtGen` (see their headers to re-run them):
- `frames.py`: 9 rarity frames, 512x716, ornaments inside the 128 px 9-slice corners (Common rivets -> Rare gems ->
  Epic / Legendary filigree and star crests -> Mythic crystal wings -> God white wings and sunburst, light so the
  rainbow tint shows). The band is the same along each edge, so it stretches to any card size.
- `icons.py` + `mapping.py`: one 256x256 badge per talent with its own game-icons.net symbol (CC BY 3.0, credited in
  `Resources/Legal/credits.txt`). Circle = active, hexagon = passive; gold rim = active, silver = passive; colour = the
  talent's type (Attack red, Defense blue, Stat boost amber, Debuff purple, Healing green, Control teal, Special pink),
  the series colour for series talents, or a theme colour (Blaze fire, Poison green...); series emblem top right,
  ATK / DEF marker bottom right. **A new talent needs a line in `mapping.py`** (otherwise it gets a star), then
  `icons.py` and Step 4 (or the bridge's `talenticons`).

| Folder | Count | Size | Notes |
|---|---|---|---|
| `Backgrounds/` | 6 (menu, map, battle, cards, gacha, shop) | 1920×1080, opaque | |
| `Frames/` | 9, one per rarity | 512×716, transparent centre | 9-slice border of 128 px. God frames should be light or white, because the game tints them |
| `Elements/` | 9 | 256×256 round badges | |
| `Icons/` | 8 (gold, diamond, 4 orbs, stamina, lock) | 256×256 | |
| `Talents/` | 38 | 256×256 | Shown on cards instead of the talent name |
| `Buffs/` | 22 | 256×256 | |
| `Packs/` | 6 | 512×720 | Gacha pack covers |
| `Effects/` | 6, optional | various | Sakura petal, sparkle, halftone, light rays, speed lines, frame shine |
| `logo.png` | 1 | 1200×400, transparent | Main menu |

### Rarity frames

From `Assets/Scripts/UI/CardFrame.cs`. Effects add up as rarity rises:

| Rarity | Extra effect |
|---|---|
| Common – Rare | Coloured frame only |
| Super Rare + | A glow pulsing behind the card |
| Legendary + | A band of light sweeping across the art |
| Mythic + | Twinkling sparkles. The Mythic glow shifts between cyan and magenta |
| God | Animated rainbow tint on the frame |

### Character portraits

- **Campaign portraits** are downloaded from the sheet's `IMAGE` URLs into `Assets/Campaign/Images/` and
  imported as single compressed sprites, at most 512 px (`CampaignImagePostprocessor`). Portraits that are
  still missing are downloaded at runtime and cached in `persistentDataPath/image_cache` (`RemoteImageCache`).
- **The player's portrait** is either imported (centre-cropped to the card art shape and saved as
  `character_portrait.png` in `persistentDataPath`) or one of the campaign portraits (`gallery:KEY`).
- These portraits belong to third parties. See [GDD §11](../GDD.md#11-content-and-ip-notes).

## Motion and effects

| Module | What it does |
|---|---|
| `Fx/ScreenFader` | Scene transition: a slanted pink and purple panel wipes across, the scene loads, the panel wipes away |
| `Fx/ScreenIntroRunner` | The new screen's panels slide and fade in |
| `Fx/UIFx` | Effects created at runtime: sparks, confetti, rings, slashes, light bursts, glows, wind streaks, text slams, screen flashes, afterimages, shakes, zoom punches, pop-ins, slow motion |
| `Fx/FxBob`, `FxBreathe`, `FxSpin`, `FxShaker`, `FxTween`, `FxParticles` | Small reusable motion components |
| `AnimeBackground` | Animated background (runs on unscaled time, so slow motion doesn't affect it) |
| `DamagePopup` | Damage numbers in battle, coloured by damage type |
| `UI/CardStatusFx` | Buffs and debuffs drawn on battle cards (shield, bubble, flames, ice, chains, Z's, rings, guardian auras...) from the sprites in `Resources/StatusFx` (imported by `Editor/StatusFxImporter`); Attacking Shield's sideways card is `CardView.SetDefenseMode` |

Effects are created at runtime, so screens don't need a scene rebuild to get new effects.

## Audio

### Music

`Assets/Scripts/Audio/MusicPlayer.cs` plays tracks from `Resources/SoundBank.asset` (built from
`Assets/Art/SoundSFX`, [above](#music-and-sounds-assetsartsoundsfx)); the `UITheme` music slots are only a fallback.
It is created automatically, survives scene loads and cross-fades. Track per scene (`MusicPlayer.MusicId`):

| Track | Scenes |
|---|---|
| menu (Willow's Waltz) | MainMenu, Character |
| town (Mosslight Market) | Town, Tower, LocationMap |
| night (Burrow Beneath the Stars) | HiddenLocation, Boss, Minigames |
| battle (Twilight Battle) | Battle, TeamBattle |
| calm (Tea Beneath the Trees) | Everything else |

### Sound effects

`SfxSynth.Play(id)` plays a recorded clip from the sound bank when there is one (`click`, `pack`, `sword_swing`,
`sword_hit`, `sword_crit`, `sword_miss`, `charge_up`, `hurt`; variants picked at random), otherwise one of **21
effects synthesised in code** (generated the first time they play):

| Group | Ids |
|---|---|
| UI | `click`, `whoosh`, `swoosh`, `coin`, `sparkle` |
| Combat | `swing`, `hit`, `crit`, `miss`, `impact`, `slash`, `charge`, `skill` |
| Status | `heal`, `buff`, `burn`, `poison`, `stun` |
| Results | `win`, `lose`, `fail` |

Music and SFX volumes are saved in the save file (`musicVolume`, `sfxVolume`, default 0.7) and set in SETTINGS.

## Open art and audio questions

- Logo: **TBD** (the game icon is the pixel-art Spire). Card frames and talent icons are real art (above); the other UI art is procedural placeholders unless a
  `UserArt` file exists.
- Music: 5 Prompt.fm tracks (credit required); a dedicated gacha / boss theme is **TBD**.
- Original or licensed character art before any public release: **TBD**.
