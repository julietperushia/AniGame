using System.Collections.Generic;
using UnityEngine;

/// <summary>Alchemy (Dec 2026): the three ingredients. Values are saved in battle snapshots: append only.</summary>
public enum Ingredient { Metalloids = 0, Minerals = 1, Pigments = 2 }

/// <summary>
/// Alchemy series (Dec 2026). Each side with an Alchemy talent carries a pouch of up to 3 ingredients (YOUR TEAM's, shared
/// in 3v3). When it holds 3 they are brewed at once, for free:
/// 3 of the same = that ingredient's potion at its 3-ingredient strength; 2 + 1 = the main one's potion at its 2-ingredient
/// strength AND the odd one's at its 1-ingredient strength; 3 different = an Elixir (heal + remove every debuff).
/// The potions' numbers are on the ingredient talents (Metalloids, Minerals, Pigments); a side brewing a potion whose talent it
/// doesn't have (Philosopher's Stone made the ingredient) uses that talent's numbers from the game database.
/// </summary>
public static class Alchemy
{
    public const int PouchSize = 3;

    public static string Name(Ingredient i) => i == Ingredient.Metalloids ? "Metalloids" : i == Ingredient.Minerals ? "Minerals" : "Pigments";
    public static string Color(Ingredient i) => i == Ingredient.Metalloids ? "B0BEC5" : i == Ingredient.Minerals ? "FF8A50" : "CE93D8";
    static string Tag(Ingredient i) => $"<color=#{Color(i)}>{Name(i)}</color>";

    /// <summary>The side has an Alchemy talent (its pouch exists).</summary>
    public static bool On(CardRuntime side) => side != null && side.pouch != null;

    /// <summary>Battle start of an Alchemy talent: the side gets its (empty) pouch.</summary>
    public static void Open(CardRuntime side)
    {
        if (side != null && side.pouch == null) side.pouch = new List<int>();
    }

    /// <summary>The Elixir's heal (shared by every Alchemy talent, [SeriesShared]).</summary>
    public static float ElixirHeal(CardRuntime side)
    {
        if (side != null)
            foreach (var t in side.talents)
            {
                if (t is Metalloids a) return a.elixirHeal;
                if (t is Minerals b) return b.elixirHeal;
                if (t is Pigments c) return c.elixirHeal;
                if (t is PhilosophersStone d) return d.elixirHeal;
            }
        var p = ChessBoard.Piece<Metalloids>();
        return p != null ? p.elixirHeal : 0.15f;
    }

    /// <summary>Adds ingredients to the side's pouch; 3 in the pouch are brewed at once.</summary>
    public static void Gain(CardRuntime side, Ingredient ing, string why, int n = 1)
    {
        if (side == null || side.pouch == null || !side.IsAlive || n <= 0) return;
        for (int k = 0; k < n && side.IsAlive; k++)
        {
            side.pouch.Add((int)ing);
            BattleLog.Status(side, $"<color=#4DD0A8>[Alchemy] {why}: +1 {Tag(ing)} ({side.pouch.Count}/{PouchSize})</color>");
            if (side.pouch.Count >= PouchSize) Brew(side);
        }
        // a Pigments Potion's attacks are made right after the current attack or skill (BattleEngine calls RunPending)
    }

    // ---------------------------------------------------------------- where ingredients come from

    /// <summary>Metalloids: ALLIES were hit by a skill (once per skill cast) or by a critical hit.</summary>
    public static void OnHitTaken(CardRuntime victim, CardRuntime src, DamageKind kind)
    {
        var e = BattleLog.Current;
        if (e == null || victim == null || src == null || !victim.IsAlive) return;
        bool crit = kind == DamageKind.Critical;
        bool skill = kind == DamageKind.Skill || e.ActiveCaster == src;
        if (!crit && !skill) return;
        if (skill && !crit)
        {
            if (victim.metalloidCast == e.CastId) return; // one per skill, however many hits
            victim.metalloidCast = e.CastId;
        }
        foreach (var t in victim.talents.ToArray())
            if (t is Metalloids) Gain(victim, Ingredient.Metalloids, crit ? "a critical hit" : "hit by a skill");
    }

    /// <summary>Minerals: each normal attack that hits ALLIES may give Minerals.</summary>
    public static void OnNormalHitTaken(CardRuntime victim)
    {
        if (victim == null || !victim.IsAlive) return;
        foreach (var t in victim.talents.ToArray())
            if (t is Minerals m && BattleRandom.Value < Mathf.Clamp01(m.gainChance * victim.PowerOf(m)))
                Gain(victim, Ingredient.Minerals, "hit by a normal attack");
    }

    /// <summary>Pigments: each normal attack of ALLIES may give Pigments (twice the chance for the Pigments card's own attacks;
    /// a Pigments Potion attack only its lower chance).</summary>
    public static void OnAttack(BattleEngine e, CardRuntime attacker, bool potionAttack)
    {
        if (attacker == null || attacker.pouch == null || !attacker.IsAlive) return;
        foreach (var t in attacker.talents.ToArray())
        {
            if (!(t is Pigments p)) continue;
            float chance;
            if (potionAttack) chance = p.potionAttackChance;
            else
            {
                bool own = !attacker.IsTeam || attacker.OwnerOf(p) == null || attacker.currentMember == attacker.OwnerOf(p);
                chance = p.gainChance * (own ? Mathf.Max(1f, p.ownAttackMultiplier) : 1f);
            }
            if (BattleRandom.Value < Mathf.Clamp01(chance * attacker.PowerOf(p)))
                Gain(attacker, Ingredient.Pigments, potionAttack ? "a potion attack" : "an attack");
        }
    }

    // ---------------------------------------------------------------- brewing

    static void Brew(CardRuntime side)
    {
        var e = BattleLog.Current;
        var used = side.pouch.GetRange(0, PouchSize);
        side.pouch.RemoveRange(0, PouchSize);
        var count = new int[3];
        foreach (int i in used) if (i >= 0 && i < 3) count[i]++;
        int main = -1, odd = -1;
        for (int i = 0; i < 3; i++) { if (count[i] >= 2) main = i; else if (count[i] == 1) odd = i; }

        var ev = e != null ? e.Emit(BattleEventType.Info, side, side.opponent) : null;
        if (ev != null) ev.tag = "brew";
        if (count[0] == 1 && count[1] == 1 && count[2] == 1)
        {
            if (ev != null) { ev.text = $"<color=#4DD0A8>[Alchemy] {side.DisplayName} brews an <b>ELIXIR</b>!</color>"; ev.amount = 9; }
            Elixir(side);
            return;
        }
        if (main < 0) return; // can't happen with 3 ingredients
        int strength = count[main];
        if (ev != null)
        {
            ev.amount = main * 3 + (strength - 1);
            ev.text = strength == 3
                ? $"<color=#4DD0A8>[Alchemy] {side.DisplayName} brews a strong <b>{Name((Ingredient)main).ToUpperInvariant()} POTION</b> (3 {Tag((Ingredient)main)})!</color>"
                : $"<color=#4DD0A8>[Alchemy] {side.DisplayName} brews a <b>{Name((Ingredient)main).ToUpperInvariant()} POTION</b> (2 {Tag((Ingredient)main)}) and a weak {Name((Ingredient)odd)} Potion</color>";
        }
        Potion(side, (Ingredient)main, strength);
        if (strength == 2 && odd >= 0 && side.IsAlive) Potion(side, (Ingredient)odd, 1);
    }

    /// <summary>The rarity strength of a potion: its ingredient talent's owner, else the Philosopher's Stone's, else the side's.</summary>
    static float PotionPower(CardRuntime side, Ingredient ing, out Talent numbers)
    {
        numbers = null;
        foreach (var t in side.talents)
            if ((ing == Ingredient.Metalloids && t is Metalloids) || (ing == Ingredient.Minerals && t is Minerals) || (ing == Ingredient.Pigments && t is Pigments))
            { numbers = t; return side.PowerOf(t); }
        foreach (var t in side.talents)
            if (t is PhilosophersStone) { numbers = DbIngredient(ing); return side.PowerOf(t); }
        numbers = DbIngredient(ing);
        return GameRules.TalentPower(side.Tier) * Mathf.Max(0.05f, side.powerMultiplier);
    }

    static Talent DbIngredient(Ingredient ing) =>
        ing == Ingredient.Metalloids ? (Talent)ChessBoard.Piece<Metalloids>() : ing == Ingredient.Minerals ? ChessBoard.Piece<Minerals>() : ChessBoard.Piece<Pigments>();

    static void Potion(CardRuntime side, Ingredient ing, int strength)
    {
        strength = Mathf.Clamp(strength, 1, 3);
        float power = PotionPower(side, ing, out var numbers);
        switch (ing)
        {
            case Ingredient.Metalloids:
            {
                var m = numbers as Metalloids;
                float pct = m != null ? m.ShieldFor(strength) : (strength == 3 ? 0.12f : strength == 2 ? 0.06f : 0.03f);
                int b = Mathf.Max(1, Mathf.RoundToInt(side.maxHealth * pct * power));
                side.shield += b;
                BattleLog.Status(side, $"<color=#B0BEC5>[Metalloids Potion] {side.DisplayName} gets a {b} barrier ({side.shield} in all)</color>");
                break;
            }
            case Ingredient.Minerals:
            {
                var m = numbers as Minerals;
                float boost = (m != null ? m.BoostFor(strength) : (strength == 3 ? 0.4f : strength == 2 ? 0.2f : 0.1f)) * power;
                int burn = m != null ? m.BurnFor(strength) : (strength == 3 ? 2 : strength == 2 ? 1 : 0);
                side.mineralsBoost += boost;
                side.mineralsBurn += burn;
                side.mineralsBurnPower = Mathf.Max(side.mineralsBurnPower, power);
                BattleLog.Status(side, $"<color=#FF8A50>[Minerals Potion] {side.DisplayName}'s next attack: +{side.mineralsBoost * 100f:0.#}% damage" +
                                       (side.mineralsBurn > 0 ? $" and {side.mineralsBurn} Burn" : "") + "</color>");
                break;
            }
            case Ingredient.Pigments:
            {
                var m = numbers as Pigments;
                int n = m != null ? m.AttacksFor(strength) : (strength == 3 ? 4 : strength == 2 ? 2 : 1);
                side.pigmentAttacks += Mathf.Max(0, n);
                BattleLog.Status(side, $"<color=#CE93D8>[Pigments Potion] {side.DisplayName} attacks {N(n, "time")} at once!</color>");
                break;
            }
        }
    }

    static string N(int n, string word) => n == 1 ? $"1 {word}" : $"{n} {word}s";

    static void Elixir(CardRuntime side)
    {
        int removed = StatusEffects.Cleanse(side);
        int heal = Mathf.Max(1, Mathf.RoundToInt(side.maxHealth * ElixirHeal(side)));
        BattleLog.Status(side, $"<color=#4DD0A8>[Elixir] {side.DisplayName} removes {removed} debuff{(removed == 1 ? "" : "s")} and heals</color>");
        bool wasFull = side.fullScale;
        side.fullScale = true; // a free brew, not the team's own cast: no 3v3 skill cut
        try { side.Heal(heal); }
        finally { side.fullScale = wasFull; }
    }

    /// <summary>Pigments Potion: the waiting attacks are made now, one after another (right after the attack or skill that brewed
    /// the potion; a potion brewed by one of them adds to the queue).</summary>
    public static void RunPending(CardRuntime side)
    {
        var e = BattleLog.Current;
        if (e == null || side == null || side.pigmentBusy || side.pigmentAttacks <= 0) return;
        side.pigmentBusy = true;
        try
        {
            int guard = 0;
            while (side.pigmentAttacks > 0 && side.IsAlive && side.opponent != null && side.opponent.IsAlive && guard++ < 24)
            {
                side.pigmentAttacks--;
                var p = PigmentsOf(side);
                float mul = (p != null ? p.attackDamage : 0.3f) * (p != null ? side.PowerOf(p) : PotionPower(side, Ingredient.Pigments, out _));
                var by = p != null ? side.OwnerOf(p) : null;
                e.PotionAttack(side, side.opponent, by, mul);
            }
            if (!side.IsAlive || side.opponent == null || !side.opponent.IsAlive) side.pigmentAttacks = 0;
        }
        finally { side.pigmentBusy = false; }
    }

    static Pigments PigmentsOf(CardRuntime side)
    {
        foreach (var t in side.talents) if (t is Pigments p) return p;
        return null;
    }

    // ---------------------------------------------------------------- Minerals Potion at the hit

    /// <summary>The waiting Minerals boost for this normal attack (cleared: it is used now). The attack has landed.</summary>
    public static float TakeMineralsBoost(CardRuntime attacker, out int burn, out float power)
    {
        burn = 0;
        power = 1f;
        if (attacker == null || attacker.mineralsBoost <= 0f && attacker.mineralsBurn <= 0) return 0f;
        float boost = attacker.mineralsBoost;
        burn = attacker.mineralsBurn;
        power = attacker.mineralsBurnPower;
        attacker.mineralsBoost = 0f;
        attacker.mineralsBurn = 0;
        attacker.mineralsBurnPower = 1f;
        BattleLog.Status(attacker, $"<color=#FF8A50>[Minerals Potion] {attacker.ActorName}'s attack: +{boost * 100f:0.#}% damage</color>");
        return boost;
    }

    /// <summary>The Minerals Potion's Burn: Blaze's Burn (its damage, max stacks, healing cut and miss chances).</summary>
    public static void MineralsBurn(CardRuntime attacker, CardRuntime defender, int stacks, float power)
    {
        if (stacks <= 0 || defender == null || !defender.IsAlive) return;
        var blaze = ChessBoard.Piece<Blaze>();
        float pct = (blaze != null ? blaze.burnPercent : StatusEffects.BurnPercentPerStack) * Mathf.Max(0.1f, power);
        int max = blaze != null ? blaze.maxStacks : StatusEffects.MaxBurnStacks;
        float cut = blaze != null ? blaze.healingCut : 0.75f;
        int missBase = blaze != null ? blaze.missBase : 15, missPer = blaze != null ? blaze.missPerStack : 5;
        BattleLog.Status(defender, $"<color=#FF8A50>[Minerals Potion] {defender.DisplayName} catches fire ({stacks} Burn)</color>");
        StatusEffects.ApplyBurn(defender, stacks, pct, max, cut, missBase, missPer);
    }

    // ---------------------------------------------------------------- snapshots (battle HUD)

    /// <summary>The pouch packed in an int: bits 0-1 = count, then 2 bits per ingredient (-1 = no Alchemy).</summary>
    public static int Pack(CardRuntime side)
    {
        if (side == null || side.pouch == null) return -1;
        int n = Mathf.Min(PouchSize, side.pouch.Count), v = n;
        for (int i = 0; i < n; i++) v |= (side.pouch[i] & 3) << (2 + i * 2);
        return v;
    }

    public static int PackedCount(int packed) => packed < 0 ? 0 : packed & 3;
    public static Ingredient PackedAt(int packed, int i) => (Ingredient)((packed >> (2 + i * 2)) & 3);
}

/// <summary>Poker Hand hands, weakest first. Values are saved in battle logs: append only.</summary>
public enum PokerRank { HighCard, OnePair, TwoPair, ThreeOfAKind, Straight, Flush, FullHouse, FourOfAKind, StraightFlush, RoyalFlush, FiveOfAKind }

/// <summary>
/// Poker Hand series (Dec 2026). Each side with a Poker Hand talent has a hand of playing cards (YOUR TEAM's, shared in 3v3).
/// Every normal attack of ALLIES that lands deals a card (a normal 52-card deck: no card twice in a hand). At 5 cards the hand
/// is played and scored; the next normal attack of a Poker Hand card that lands deals (1 + 50% x Score) times its damage.
/// Joker keeps a wild card in the hand (4 cards to draw); a played hand while a bonus waits keeps the bigger bonus.
/// </summary>
public static class PokerHand
{
    public const int HandSize = 5;
    static readonly string[] RankNames = { "2", "3", "4", "5", "6", "7", "8", "9", "10", "J", "Q", "K", "A" };

    public static int Rank(int card) => card % 13;   // 0 = 2 ... 12 = A
    public static int Suit(int card) => card / 13;   // 0 spades, 1 hearts, 2 diamonds, 3 clubs
    public static string RankName(int card) => RankNames[Mathf.Clamp(Rank(card), 0, 12)];
    static readonly string[] SuitNames = { "spades", "hearts", "diamonds", "clubs" };

    public static string HandName(PokerRank r)
    {
        switch (r)
        {
            case PokerRank.HighCard: return "HIGH CARD";
            case PokerRank.OnePair: return "ONE PAIR";
            case PokerRank.TwoPair: return "TWO PAIR";
            case PokerRank.ThreeOfAKind: return "THREE OF A KIND";
            case PokerRank.Straight: return "STRAIGHT";
            case PokerRank.Flush: return "FLUSH";
            case PokerRank.FullHouse: return "FULL HOUSE";
            case PokerRank.FourOfAKind: return "FOUR OF A KIND";
            case PokerRank.StraightFlush: return "STRAIGHT FLUSH";
            case PokerRank.RoyalFlush: return "ROYAL FLUSH";
            default: return "FIVE OF A KIND";
        }
    }

    /// <summary>The score of each hand (the user's table): High card 1.5 ... Royal Flush 10, Five of a kind 15.</summary>
    public static float Score(PokerRank r)
    {
        switch (r)
        {
            case PokerRank.HighCard: return 1.5f;
            case PokerRank.OnePair: return 2f;
            case PokerRank.TwoPair: return 3f;
            case PokerRank.ThreeOfAKind: return 4f;
            case PokerRank.Straight: return 5f;
            case PokerRank.Flush: return 6f;
            case PokerRank.FullHouse: return 7f;
            case PokerRank.FourOfAKind: return 8f;
            case PokerRank.StraightFlush: return 9f;
            case PokerRank.RoyalFlush: return 10f;
            default: return 15f;
        }
    }

    public static bool On(CardRuntime side) => side != null && side.pokerHand != null;

    /// <summary>Battle start of a Poker Hand talent: the side gets its (empty) hand.</summary>
    public static void Open(CardRuntime side)
    {
        if (side != null && side.pokerHand == null) side.pokerHand = new List<int>();
    }

    /// <summary>Cards in the hand, the Joker included.</summary>
    public static int Count(CardRuntime side) => side == null || side.pokerHand == null ? 0 : side.pokerHand.Count + (side.pokerJoker ? 1 : 0);

    /// <summary>Damage bonus per point of Score ([SeriesShared], 50%).</summary>
    public static float BonusPerScore(CardRuntime side)
    {
        if (side != null)
            foreach (var t in side.talents)
            {
                if (t is Dealer a) return a.bonusPerScore;
                if (t is Joker b) return b.bonusPerScore;
                if (t is AllIn c) return c.bonusPerScore;
                if (t is CardShark d) return d.bonusPerScore;
            }
        var p = ChessBoard.Piece<Dealer>();
        return p != null ? p.bonusPerScore : 0.5f;
    }

    static int DrawCard(CardRuntime side)
    {
        for (int tries = 0; tries < 200; tries++)
        {
            int c = BattleRandom.Range(0, 52);
            if (!side.pokerHand.Contains(c)) return c;
        }
        for (int c = 0; c < 52; c++) if (!side.pokerHand.Contains(c)) return c;
        return 0;
    }

    static string CardText(int c) => $"{RankName(c)} of {SuitNames[Mathf.Clamp(Suit(c), 0, 3)]}";

    /// <summary>Deals n cards (Dealer: keepBest = over 5 cards the best 5 stay). A full hand is played at once.</summary>
    public static void Deal(CardRuntime side, int n, string why, bool keepBest = false)
    {
        if (side == null || side.pokerHand == null || !side.IsAlive || n <= 0) return;
        var drawn = new List<string>();
        for (int k = 0; k < n; k++)
        {
            int c = DrawCard(side);
            side.pokerHand.Add(c);
            drawn.Add(CardText(c));
            if (!keepBest && Count(side) >= HandSize)
            {
                BattleLog.Status(side, $"<color=#EF5350>[Poker Hand] {why}: {string.Join(", ", drawn)}</color>");
                drawn.Clear();
                Play(side, false);
            }
        }
        if (drawn.Count > 0) BattleLog.Status(side, $"<color=#EF5350>[Poker Hand] {why}: {string.Join(", ", drawn)} ({Count(side)}/{HandSize})</color>");
        if (keepBest && Count(side) > HandSize) KeepBest(side);
        if (keepBest && Count(side) >= HandSize) Play(side, false);
    }

    /// <summary>Plays the hand now. allIn: even with fewer than 5 cards, and at least One Pair.</summary>
    public static void Play(CardRuntime side, bool allIn)
    {
        var e = BattleLog.Current;
        if (side == null || side.pokerHand == null) return;
        var rank = Evaluate(side.pokerHand, side.pokerJoker);
        if (allIn && rank < PokerRank.OnePair) rank = PokerRank.OnePair;
        float score = Score(rank);
        float bonus = score * BonusPerScore(side);
        string cards = HandText(side);
        bool kept = side.pokerBonus > bonus;
        if (!kept) { side.pokerBonus = bonus; side.pokerBonusHand = HandName(rank); }
        if (e != null) // the event shows the played cards (and the new bonus); the hand empties right after
        {
            var ev = e.Emit(BattleEventType.Info, side, side.opponent);
            ev.tag = "poker";
            ev.amount = (int)rank;
            ev.text = $"<color=#EF5350>[Poker Hand] {side.DisplayName}{(allIn ? " goes ALL IN" : "")}: <b>{HandName(rank)}</b> (x{score:0.#}) [{cards}] - " +
                      (kept ? $"keeps its bigger waiting bonus (+{side.pokerBonus * 100f:0}%)" : $"the next hit of a Poker Hand card +{bonus * 100f:0}%") + "</color>";
        }
        side.pokerHand.Clear();
        // Card Shark: Three of a Kind or better drains the ENEMIES' Mana
        if (rank >= PokerRank.ThreeOfAKind && side.opponent != null && side.opponent.IsAlive)
            foreach (var t in side.talents.ToArray())
                if (t is CardShark cs)
                {
                    int drain = Mathf.Min(side.opponent.mana, Mathf.Max(0, Mathf.RoundToInt(cs.manaDrain * side.PowerOf(cs))));
                    if (drain <= 0) continue;
                    side.opponent.mana -= drain;
                    BattleLog.Status(side.opponent, $"<color=#EF5350>[Card Shark] {side.opponent.DisplayName} loses {drain} Mana</color>");
                }
    }

    static string HandText(CardRuntime side)
    {
        var parts = new List<string>();
        foreach (int c in side.pokerHand) parts.Add(RankName(c) + "shdc"[Mathf.Clamp(Suit(c), 0, 3)]);
        if (side.pokerJoker) parts.Add("Joker");
        return string.Join(" ", parts);
    }

    /// <summary>Dealer: more than 5 cards in the hand -> keeps the 5 (the Joker counts as one) that score the most.</summary>
    static void KeepBest(CardRuntime side)
    {
        var hand = side.pokerHand;
        int keep = HandSize - (side.pokerJoker ? 1 : 0);
        if (hand.Count <= keep) return;
        var best = BestOf(hand, side.pokerJoker, keep);
        var thrown = new List<string>();
        foreach (int c in hand) if (!best.Contains(c)) thrown.Add(CardText(c));
        hand.Clear();
        hand.AddRange(best);
        BattleLog.Status(side, $"<color=#EF5350>[Dealer] {side.DisplayName} keeps the best hand and throws away {string.Join(", ", thrown)}</color>");
    }

    /// <summary>The <paramref name="keep"/> cards of the list that make the best hand (ties: the higher cards).</summary>
    public static List<int> BestOf(List<int> cards, bool joker, int keep)
    {
        if (cards.Count <= keep) return new List<int>(cards);
        List<int> best = null;
        PokerRank bestRank = PokerRank.HighCard;
        int bestHigh = -1;
        foreach (var combo in Combinations(cards, keep))
        {
            var r = Evaluate(combo, joker);
            int high = 0;
            foreach (int c in combo) high += Rank(c);
            if (best == null || r > bestRank || (r == bestRank && high > bestHigh)) { best = combo; bestRank = r; bestHigh = high; }
        }
        return best;
    }

    static IEnumerable<List<int>> Combinations(List<int> cards, int k)
    {
        int n = cards.Count;
        var idx = new int[k];
        for (int i = 0; i < k; i++) idx[i] = i;
        while (true)
        {
            var pick = new List<int>(k);
            for (int i = 0; i < k; i++) pick.Add(cards[idx[i]]);
            yield return pick;
            int j = k - 1;
            while (j >= 0 && idx[j] == n - k + j) j--;
            if (j < 0) yield break;
            idx[j]++;
            for (int i = j + 1; i < k; i++) idx[i] = idx[i - 1] + 1;
        }
    }

    /// <summary>The best hand of up to 5 cards (a Joker = any card, so Five of a kind is possible with it). Fewer than 5 cards
    /// make only pairs, three or four of a kind (straights and flushes need 5).</summary>
    public static PokerRank Evaluate(List<int> cards, bool joker)
    {
        if (!joker) return EvaluatePlain(cards);
        var best = PokerRank.HighCard;
        var withJoker = new List<int>(cards) { 0 };
        int last = withJoker.Count - 1;
        for (int c = 0; c < 52; c++)
        {
            withJoker[last] = c;
            var r = EvaluatePlain(withJoker, true);
            if (r > best) best = r;
            if (best == PokerRank.FiveOfAKind) break;
        }
        return best;
    }

    static PokerRank EvaluatePlain(List<int> cards, bool allowFive = false)
    {
        int n = cards.Count;
        if (n == 0) return PokerRank.HighCard;
        var counts = new int[13];
        var suits = new int[4];
        foreach (int c in cards) { counts[Rank(c)]++; suits[Suit(c)]++; }
        int four = 0, three = 0, pairs = 0, five = 0;
        foreach (int k in counts) { if (k >= 5) five++; else if (k == 4) four++; else if (k == 3) three++; else if (k == 2) pairs++; }
        if (five > 0 && allowFive) return PokerRank.FiveOfAKind;
        bool flush = false, straight = false, royal = false;
        if (n >= 5)
        {
            foreach (int s in suits) if (s >= 5) flush = true;
            // 5 different ranks in a row (A can be low: A-2-3-4-5)
            for (int lo = -1; lo <= 8; lo++)
            {
                bool ok = true;
                for (int r = lo; r < lo + 5 && ok; r++) ok = counts[(r + 13) % 13] >= 1;
                if (ok) { straight = true; if (lo == 8) royal = true; }
            }
            if (four + three + pairs + five > 0) straight = false; // 5 cards with a pair can't be a straight
        }
        if (straight && flush) return royal ? PokerRank.RoyalFlush : PokerRank.StraightFlush;
        if (four > 0) return PokerRank.FourOfAKind;
        if (three > 0 && pairs > 0) return PokerRank.FullHouse;
        if (flush) return PokerRank.Flush;
        if (straight) return PokerRank.Straight;
        if (three > 0) return PokerRank.ThreeOfAKind;
        if (pairs >= 2) return PokerRank.TwoPair;
        if (pairs == 1) return PokerRank.OnePair;
        return PokerRank.HighCard;
    }

    // ---------------------------------------------------------------- in the battle

    /// <summary>Card Shark: when ALLIES attack or are attacked, each Card Shark may deal a card.</summary>
    public static void OnAnyAttack(CardRuntime attacker, CardRuntime defender)
    {
        foreach (var side in new[] { attacker, defender })
        {
            if (side == null || side.pokerHand == null || !side.IsAlive) continue;
            foreach (var t in side.talents.ToArray())
                if (t is CardShark cs && BattleRandom.Value < Mathf.Clamp01(cs.drawChance * side.PowerOf(cs)))
                    Deal(side, 1, side == attacker ? "Card Shark (ALLIES attack)" : "Card Shark (ALLIES are attacked)");
        }
    }

    /// <summary>The waiting bonus for this normal attack (used now) if a Poker Hand card makes it. The attack has landed.</summary>
    public static float TakeBonus(CardRuntime attacker)
    {
        if (attacker == null || attacker.pokerBonus <= 0f || !PokerCardActing(attacker)) return 0f;
        float b = attacker.pokerBonus;
        attacker.pokerBonus = 0f;
        BattleLog.Status(attacker, $"<color=#EF5350>[Poker Hand] {attacker.ActorName} plays the {attacker.pokerBonusHand ?? "hand"}: +{b * 100f:0}% damage!</color>");
        attacker.pokerBonusHand = null;
        return b;
    }

    /// <summary>The card attacking now has a Poker Hand talent (1v1: always).</summary>
    static bool PokerCardActing(CardRuntime side)
    {
        if (!side.IsTeam || side.currentMember == null) return true;
        foreach (var t in side.talents)
            if (t != null && t.Series == TalentSeries.PokerHand && (side.OwnerOf(t) == null || side.OwnerOf(t) == side.currentMember)) return true;
        return false;
    }

    // ---------------------------------------------------------------- snapshots (battle HUD)

    /// <summary>The hand packed in a long: bits 0-2 = drawn cards, bit 3 = Joker, then 6 bits per card (-1 = no Poker Hand).</summary>
    public static long Pack(CardRuntime side)
    {
        if (side == null || side.pokerHand == null) return -1;
        int n = Mathf.Min(7, side.pokerHand.Count);
        long v = n | (side.pokerJoker ? 8L : 0L);
        for (int i = 0; i < Mathf.Min(n, 5); i++) v |= (long)(side.pokerHand[i] & 63) << (4 + i * 6);
        return v;
    }

    public static int PackedCount(long packed) => packed < 0 ? 0 : (int)(packed & 7);
    public static bool PackedJoker(long packed) => packed >= 0 && (packed & 8) != 0;
    public static int PackedCard(long packed, int i) => (int)((packed >> (4 + i * 6)) & 63);
}
