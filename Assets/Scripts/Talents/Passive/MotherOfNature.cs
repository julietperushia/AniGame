using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Mother of Nature (Dec 2026): THIS CARD starts with a tree. Its normal attack plants a seed instead (a tree in 2 of its
/// turns, at once on a critical hit), up to 5. At the start of each of THIS CARD's turns every tree either attacks for a
/// small part of a normal attack or gives ALLIES a small barrier. With 5 planted, the normal attack makes a barrier instead.
/// The attack is replaced through skipAttackThisTurn (like Charge Strike).
/// </summary>
[CreateAssetMenu(menuName = "Talents/Passive/MotherOfNature")]
public class MotherOfNature : PassiveTalent
{
    [Tooltip("Trees at the start of the battle.")]
    [BalancerFixed] public int startTrees = 1;
    [Tooltip("Most trees (seeds included).")]
    [BalancerFixed] public int maxTrees = 5;
    [Tooltip("THIS CARD's turns a seed needs to grow.")]
    [BalancerFixed] [LowerIsBetter] public int growTurns = 2;
    [Tooltip("A tree's attack, as a part of a normal attack (0.15 = 15%, -85%).")]
    public float treeAttack = 0.15f;
    [Tooltip("A tree's barrier, in % of max HP (0.02 = 2%).")]
    public float treeBarrier = 0.02f;
    [Tooltip("With every tree planted: the normal attack makes a barrier of this part of its damage (0.5 = 50%).")]
    public float leafBarrier = 0.5f;

    string TreesKey => "MotherTrees" + GetInstanceID();
    string SeedsKey => "MotherSeeds" + GetInstanceID();

    public override string DefaultName => "Mother of Nature";
    public override string DefaultDescription =>
        $"THIS CARD starts with {(startTrees == 1 ? "a tree" : $"{startTrees} trees")}. Its normal attack plants a seed instead, which grows into a tree in {N(growTurns, "turn")} " +
        $"(at once on a critical hit), up to {maxTrees}. At the start of each of THIS CARD's turns every tree attacks the enemy for {PctF(treeAttack)} of a normal attack " +
        $"or gives ALLIES a barrier of {PctF(treeBarrier)} of max HP. With {maxTrees} planted, the normal attack makes a barrier of {PctF(leafBarrier)} of its damage instead.";

    public override void OnBattleStart(CardRuntime self, CardRuntime enemy)
    {
        self.SetTalentState(TreesKey, Mathf.Max(0, startTrees));
        self.SetTalentState(SeedsKey, new List<int>());
    }

    public override void OnTurnStart(CardRuntime self, CardRuntime enemy)
    {
        var engine = BattleLog.Current;
        if (engine == null || enemy == null || !self.IsAlive || !enemy.IsAlive) return;
        int trees = self.GetTalentState(TreesKey, Mathf.Max(0, startTrees));
        var seeds = self.GetTalentState<List<int>>(SeedsKey, null) ?? new List<int>();

        // seeds grow
        int grown = 0;
        for (int i = seeds.Count - 1; i >= 0; i--)
            if (--seeds[i] <= 0) { seeds.RemoveAt(i); trees++; grown++; }
        if (grown > 0) BattleLog.Passive(self, $"<color=#81C784>[Mother of Nature] {grown} seed{(grown == 1 ? "" : "s")} grow into trees ({trees} trees)</color>");

        // every tree acts
        for (int k = 0; k < trees && self.IsAlive && enemy.IsAlive; k++)
        {
            if (BattleRandom.Value < 0.5f)
            {
                BattleLog.Passive(self, "<color=#81C784>[Mother of Nature] A tree lashes out with its branches</color>");
                engine.PerformAttack(self, enemy, new BattleEngine.AttackOptions { bonus = true, multiplier = Scaled(treeAttack, self) });
            }
            else
            {
                int b = Mathf.Max(1, Mathf.RoundToInt(self.maxHealth * Scaled(treeBarrier, self)));
                self.shield += b;
                BattleLog.Passive(self, $"<color=#81C784>[Mother of Nature] A tree shelters ALLIES with its leaves: +{b} barrier</color>");
            }
        }

        // the normal attack plants a seed (or, with every tree planted, makes a barrier)
        if (!self.IsAlive || !enemy.IsAlive) { Save(self, trees, seeds); return; }
        self.skipAttackThisTurn = true;
        if (trees + seeds.Count < Mathf.Max(1, maxTrees))
        {
            if (BattleRandom.Chance(self.ActingCritRate)) { trees++; self.skipAttackText = $"plants a seed - CRITICAL: it grows at once! ({trees} trees)"; }
            else { seeds.Add(Mathf.Max(1, growTurns)); self.skipAttackText = $"plants a seed instead of attacking ({trees} trees, {seeds.Count} seeds)"; }
        }
        else
        {
            int b = Mathf.Max(1, Mathf.RoundToInt(DamageCalculator.NormalAttack(self, enemy, false) * Scaled(leafBarrier, self)));
            self.shield += b;
            self.skipAttackText = $"weaves a leaf barrier instead of attacking (+{b})";
        }
        Save(self, trees, seeds);
    }

    void Save(CardRuntime self, int trees, List<int> seeds)
    {
        self.SetTalentState(TreesKey, trees);
        self.SetTalentState(SeedsKey, seeds);
    }
}
