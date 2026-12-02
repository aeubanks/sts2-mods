using System.Runtime.CompilerServices;
using HarmonyLib;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Orbs;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.ValueProps;
using Packmaster.Cards.Dragonwrath;
using Packmaster.Core;

namespace Packmaster.Powers;

// ============================================================================
// MadScience Pack Powers (2)
// ============================================================================

public sealed class PiratifyPower : PackmasterPower
{
    protected override string IconKey => "piratify";
    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Counter;

    public override Task AfterPlayerTurnStart(PlayerChoiceContext choiceContext, Player player)
    {
        if (player != Owner.Player || player.PlayerCombatState is not { } pcs)
            return Task.CompletedTask;

        var candidates = pcs.Hand.Cards
            .Where(c => !PackmasterCardModifiers.IsModified(c) && !c.Keywords.Contains(CardKeyword.Unplayable))
            .ToList();

        if (candidates.Count == 0)
            return Task.CompletedTask;

        Flash();
        var rng = player.RunState.Rng.CombatCardSelection;
        int count = Math.Min(Amount, candidates.Count);
        for (int i = 0; i < count; i++)
        {
            int idx = rng.NextInt(candidates.Count);
            var card = candidates[idx];
            candidates.RemoveAt(idx);
            var st = PackmasterCardModifiers.GetOrCreate(card);
            st.IsModified = true;
            st.GainCannonballOnPlay += 1;
        }
        return Task.CompletedTask;
    }
}

public sealed class PiratifyPowerUpp : PackmasterPower
{
    protected override string IconKey => "piratify_upp";
    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Counter;

    public override Task AfterPlayerTurnStart(PlayerChoiceContext choiceContext, Player player)
    {
        if (player != Owner.Player || player.PlayerCombatState is not { } pcs)
            return Task.CompletedTask;

        var candidates = pcs.Hand.Cards
            .Where(c => !PackmasterCardModifiers.IsModified(c) && !c.Keywords.Contains(CardKeyword.Unplayable))
            .ToList();

        if (candidates.Count == 0)
            return Task.CompletedTask;

        Flash();
        var rng = player.RunState.Rng.CombatCardSelection;
        int count = Math.Min(Amount, candidates.Count);
        for (int i = 0; i < count; i++)
        {
            int idx = rng.NextInt(candidates.Count);
            var card = candidates[idx];
            candidates.RemoveAt(idx);
            var st = PackmasterCardModifiers.GetOrCreate(card);
            st.IsModified = true;
            st.GainCannonballOnPlay += 1;
            st.CannonballUpgraded = true;
        }
        return Task.CompletedTask;
    }
}

// ============================================================================
// Orb Pack Power (1)
// ============================================================================

public sealed class ThunderstruckPower : PackmasterPower
{
    protected override string IconKey => "thunderstruck";
    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Counter;

    public override async Task AfterCardPlayed(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (Owner.Player is not { } player || cardPlay.Card.Owner != player)
            return;

        if (!PackmasterCardModifiers.IsStrikeCard(cardPlay.Card))
            return;

        Flash();
        for (int i = 0; i < Amount; i++)
        {
            await OrbCmd.Channel<LightningOrb>(choiceContext, player);
        }
    }
}

// ============================================================================
// Summons Pack Powers (2)
// ============================================================================

public sealed class AmbushPower : PackmasterPower
{
    protected override string IconKey => "ambush";
    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Counter;

    public override async Task AfterOrbChanneled(PlayerChoiceContext choiceContext, Player player, OrbModel orb)
    {
        if (player != Owner.Player)
            return;

        Flash();
        for (int i = 0; i < Amount; i++)
        {
            if (CombatManager.Instance.IsOverOrEnding)
                break;
            await orb.Evoke(choiceContext);
        }
    }
}

public sealed class JinxPower : PackmasterPower
{
    protected override string IconKey => "jinx";
    public override PowerType Type => PowerType.Debuff;
    public override PowerStackType StackType => PowerStackType.Counter;

    public override async Task AfterPowerAmountChanged(PlayerChoiceContext choiceContext, PowerModel power, decimal amount, Creature? applier, CardModel? cardSource)
    {
        if (power.Owner != Owner || power == this || power.Type != PowerType.Debuff)
            return;
        if (amount <= 0m || applier == Owner || !Owner.IsAlive)
            return;

        Flash();
        await CreatureCmd.Damage(
            choiceContext,
            [Owner],
            Amount,
            ValueProp.Unblockable | ValueProp.Unpowered,
            dealer: applier,
            cardSource: null,
            cardPlay: null);
    }
}

// ============================================================================
// Dragonwrath Pack Powers (4) + Penance Helper + Lightning Passive Hook
// ============================================================================

public static class PenanceTracker
{
    private static readonly ConditionalWeakTable<ICombatState, StrongBox<int>> BonusPowerByCombat = new();

    public static int GetDamage(ICombatState? combatState)
    {
        if (combatState is null)
            return 20;
        return 20 + BonusPowerByCombat.GetOrCreateValue(combatState).Value;
    }

    public static void IncreaseDamage(ICombatState? combatState, int amount)
    {
        if (combatState is null || amount <= 0)
            return;
        BonusPowerByCombat.GetOrCreateValue(combatState).Value += amount;
    }
}

public sealed class AbsolutionPower : PackmasterPower
{
    protected override string IconKey => "absolution";
    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Counter;

    public override async Task AfterSideTurnEnd(PlayerChoiceContext choiceContext, CombatSide side, IEnumerable<Creature> participants)
    {
        if (participants.Contains(Owner))
        {
            await PowerCmd.Remove(this);
        }
    }
}

public sealed class ConfessionPower : PackmasterPower
{
    protected override string IconKey => "confession";
    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Counter;

    public override async Task AfterPowerAmountChanged(PlayerChoiceContext choiceContext, PowerModel power, decimal amount, Creature? applier, CardModel? cardSource)
    {
        if (power != this || amount <= 0m || Owner.Player?.PlayerCombatState is not { } pcs)
            return;

        // HolyWrath returns from Discard to Hand whenever you gain Confession!
        var holyWraths = pcs.DiscardPile.Cards.OfType<HolyWrath>().ToList();
        foreach (var card in holyWraths)
        {
            if (pcs.Hand.Cards.Count < 10)
            {
                await CardPileCmd.Add(card, PileType.Hand);
            }
        }
    }

    public override async Task AfterDamageReceived(
        PlayerChoiceContext choiceContext,
        Creature target,
        DamageResult result,
        ValueProp props,
        Creature? dealer,
        CardModel? cardSource)
    {
        if (target != Owner || CombatState is null || CombatManager.Instance.IsOverOrEnding)
            return;
        if (result.TotalDamage <= 0)
            return;

        int dmg = Amount;
        if (dmg <= 0)
            return;

        Flash();
        var enemies = CombatState.HittableEnemies.ToList();
        if (enemies.Count > 0)
        {
            await CreatureCmd.Damage(choiceContext, enemies, dmg, ValueProp.Unpowered, dealer: Owner, cardSource: null, cardPlay: null);
        }

        // If outside player's turn, reduce Confession by half.
        if (CombatState.CurrentSide != CombatSide.Player && Amount > 0)
        {
            int reduce = Amount / 2;
            if (reduce > 0)
            {
                await PowerCmd.ModifyAmount(choiceContext, this, -reduce, Owner, null);
            }
        }
    }
}

public sealed class JudgementDayPower : PackmasterPower
{
    protected override string IconKey => "judgement_day";
    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Counter;

    internal async Task OnLightningPassiveAsync(PlayerChoiceContext choiceContext)
    {
        if (!Owner.IsAlive || CombatManager.Instance.IsOverOrEnding)
            return;
        Flash();
        await PowerCmd.Apply<ConfessionPower>(choiceContext, Owner, Amount, Owner, null);
    }
}

public sealed class PenancePower : PackmasterPower
{
    public const int ExplodeThreshold = 8;

    protected override string IconKey => "penance";
    public override PowerType Type => PowerType.Debuff;
    public override PowerStackType StackType => PowerStackType.Counter;

    public override async Task AfterPowerAmountChanged(PlayerChoiceContext choiceContext, PowerModel power, decimal amount, Creature? applier, CardModel? cardSource)
    {
        if (power != this || amount <= 0m || !Owner.IsAlive || CombatState is null)
            return;

        while (Amount >= ExplodeThreshold && Owner.IsAlive)
        {
            Flash();
            int hpLoss = PenanceTracker.GetDamage(CombatState);
            PenanceTracker.IncreaseDamage(CombatState, 10);
            await PowerCmd.ModifyAmount(choiceContext, this, -ExplodeThreshold, Owner, null);
            await CreatureCmd.Damage(
                choiceContext,
                [Owner],
                hpLoss,
                ValueProp.Unblockable | ValueProp.Unpowered,
                dealer: applier,
                cardSource: null,
                cardPlay: null);

            // AbsolutionPower: whenever a creature loses HP from Penance this turn, apply Weak!
            if (Owner.IsAlive)
            {
                var playerCreature = CombatState.Allies.FirstOrDefault(a => a.Player is not null);
                if (playerCreature?.GetPower<AbsolutionPower>() is { Amount: > 0 } abs)
                {
                    await PowerCmd.Apply<WeakPower>(choiceContext, Owner, abs.Amount, playerCreature, null);
                }
            }
        }
    }
}

[HarmonyPatch]
internal static class JudgementDayOrbPatches
{
    [HarmonyPatch(typeof(LightningOrb), nameof(LightningOrb.Passive))]
    [HarmonyPostfix]
    private static void LightningPassivePostfix(
        LightningOrb __instance,
        PlayerChoiceContext choiceContext,
        ref Task __result)
    {
        var jd = __instance.Owner?.Creature.GetPower<JudgementDayPower>();
        if (jd is not null)
        {
            __result = RunJudgementDayAsync(__result, jd, choiceContext);
        }
    }

    private static async Task RunJudgementDayAsync(Task original, JudgementDayPower jd, PlayerChoiceContext choiceContext)
    {
        await original;
        await jd.OnLightningPassiveAsync(choiceContext);
    }
}
