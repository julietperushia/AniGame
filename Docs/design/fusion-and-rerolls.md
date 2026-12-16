# Fusion, rerolls, God Orbs and dismantling

**Source of truth:** `Assets/Scripts/Rules/GameRules.cs`, `Assets/Scripts/Data/PlayerProfile.cs`
(design doc sections 3, 4 and 10). All of this happens on the **Collection** screen (the Card Chest in town).

## Fusion

From `GameRules.cs:36-44` and `PlayerProfile.Fuse`:

**Recipe:** 1 main card + **2 fodder cards of the same rarity** + Fusion Orbs.

| From → To | Success rate | Fusion Orbs | Expected tries |
|---|---|---|---|
| Common → Uncommon | 100% | 1 | 1.0 |
| Uncommon → Rare | 90% | 1 | 1.1 |
| Rare → Super Rare | 75% | 2 | 1.3 |
| Super Rare → Ultra Rare | 60% | 3 | 1.7 |
| Ultra Rare → Epic | 55% | 5 | 1.8 |
| Epic → Legendary | 40% | 8 | 2.5 |
| Legendary → Mythic | 25% | 12 | 4.0 |
| Mythic → God | 15% | 20 | 6.7 |

- **Success:** the main card goes up one rarity and **keeps its rolls, element and talent**. Both fodder cards
  are used up. Stats rise because the rarity multiplier rises.
- **Failure:** the orbs **and both fodder cards** are lost. The main card is never lost.
- Using extra orbs does **not** raise the rate (user change, `GameRules.cs:43`).
- **Mythic → God** needs the **New Generation** buff (3,000 diamonds).
- Taking one main card from Common to God with no failures costs 1+1+2+3+5+8+12+20 = **52 Fusion Orbs**, not
  counting the fodder cards, which have to be found or fused at each rarity too.
- **Card materials** of the main card's rarity fill the fodder slots that picked cards don't ([below](#card-materials)).
- Locked cards, cards in a build slot and clones are never used as fodder, and a clone can't be the main card. The
  fodder list is sorted weakest first (lowest total roll).

### Fusion buffs

| Buff | Effect on fusion |
|---|---|
| Fusion Fortune | +3 points success rate (capped at 100%) |
| Fusion Protection | On a fail, lose 1 fodder instead of 2 (the weaker one goes) |
| Fusion Blessing | 3% chance a success jumps **two** rarities, but only if the result is Legendary or lower |
| Lucky Fusion | After any fusion: 5% + 5% per orb used chance to get 1 orb back |

### Auto merge

`PlayerProfile.AutoMerge`: fuses automatically, lowest rarity first, up to a **target rarity** and within an
**orb budget**. It stops when the budget is spent, orbs run out, or nothing more can be fused.

- The main card for each rarity is chosen in this order: cards in a build slot, then locked cards, then the
  best total roll. So your real card goes up first.
- Locked and slotted cards are only ever the main card, never fodder. Clones are never touched. Materials are used
  before cards.
- Before running it, the screen shows a best-case estimate (assuming every fusion succeeds)
  (`AutoMergeEstimate`).

## Card materials

Collection › **MATERIALS / EXCHANGE** (`PlayerProfile.ExchangeCard`, `SaveData.materials`):

- **1 card = 1 material of its rarity** (Common Material, SR Material…). Materials take no space in the collection
  and count as fodder cards of their rarity; fusion and auto merge use them first.
- Exchange the selected card, every unlocked card up to a rarity, or switch on **AUTO EXCHANGE** so new cards from
  packs, drops and travellers up to a rarity become materials right away (also on the Gacha screen).
- Locked, slotted and cloned cards can't be exchanged.
- Materials also come from the [farm](farm.md) (rarity rolled by farm level) and from [boss gates](hidden-location-and-boss.md#boss)
  (God materials).

## Rerolls

Rerolls never change a card directly. They produce a **preview build** that you can keep rerolling, and it
becomes real only when you press **KEEP** (or **KEEP > S#**, which also puts the card in that slot)
(`CollectionScreen.cs` header). Every reroll is paid when you press it, even if you never keep the result.

### Unique cards and clones (Dec 2026)

- **One card = one build**, and a card sits in **one slot at most**. `BuildSlot.build` is the card's own build
  object (re-linked by `PlayerProfile.SyncSlots` on every load). PUT IN S# moves the card; if it was the MAIN
  card, MAIN moves with it.
- **Clone Orb** (shop, 50,000 gold): `PlayerProfile.CloneCard` copies a card into a new card with `clone = true`
  (same rarity, build and God Orb bonus). Clones are **frozen**: no rerolls, God Orbs, fusion (main or fodder),
  renaming, materials or dismantling. They can battle from a slot and be **sold** for 25,000 gold (half the price,
  no Golden Touch) when not locked and not in a slot (`SellClone`).
- Use: clone a build you like, put the clone in a slot, keep rerolling the original.
- **Old saves** (`uniqueCardsMigrated = false`): for each slot in order, the first slot holding a card gives the card
  that slot's build; every later slot holding the same card gets a **free clone** with its own build, and the
  player is told once on the main menu (`MigrateUniqueCards`).

| Reroll | What changes | Cost |
|---|---|---|
| **Stats** | All 4 rolls, re-rolled inside the card's ± range | Gold, by rarity (table below) |
| **Element** | Element, using the [Element Orb odds](elements.md#element-orb-odds) | 1 Element Orb, or its shop price in gold (3,500) |
| **Talent** | Talent, chosen uniformly from all 125 (a God card rerolls both: one active, one passive). The only way to get **Aura Farming** (reroll-only: never from packs, the first card or enemies) | 1 Talent Orb, or its shop price in gold (1,000) |

An orb you own is always used first. **Efficient Upgrader** takes 10% off every gold reroll cost.

### Stat reroll and dismantle values

From `GameRules.cs:23` and `GameRules.cs:78`:

| Rarity | Stat reroll (gold) | Dismantle (gold) |
|---|---|---|
| Common | 500 | 250 |
| Uncommon | 800 | 400 |
| Rare | 1,200 | 600 |
| Super Rare | 2,000 | 1,000 |
| Ultra Rare | 3,500 | 1,750 |
| Epic | 6,000 | 3,000 |
| Legendary | 10,000 | 5,000 |
| Mythic | 16,000 | 8,000 |
| God | 25,000 | 12,500 |

## God Orb

From `GameRules.cs:80-86` and `PlayerProfile.UseGodOrb`. This was the user's own addition to the design.

- Works **only on God cards**.
- Each use: **50%** chance of +1% to every stat (`godBonus +1`), up to **+20%** total. A failed use still spends
  the orb.
- **Never sold.** Sources: God-rarity floor enemies (10% per win), diamond packs as a bonus item (Ultra Rare 1%,
  Epic 3%, Legendary 6% per pack), boss gates (1–4 per first clear, 25% on replays), God travellers (10%) and the
  minigame roulette.
- Expected orbs to max one card: 20 ÷ 0.5 = **40**.

## Dismantling

- Unlocked by the **Salvage Expert** buff (5,000 gold).
- Destroys a card for **half its rarity's stat reroll cost** in gold (table above). Golden Touch adds its +10%.
- Locked and slotted cards can't be dismantled. Clones can't be dismantled either: they are **sold** for 25,000 gold
  (no buff needed).

## Locking

Any card can be locked from the Collection. Locked cards can't be fodder or dismantled. Cards in a build slot are
protected automatically.
