using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.ValueProps;

namespace Packmaster.Powers;

public static class ThieveryHelper
{
    public static int GetStealMultiplier(Creature thief)
    {
        var mastery = thief.GetPower<ThieveryMasteryPower>();
        if (mastery is not null)
        {
            mastery.TriggerFlash();
            return 2;
        }
        return 1;
    }

    public static async Task<bool> StealPowerAsync(
        PlayerChoiceContext choiceContext,
        Creature thief,
        Creature victim,
        PowerModel power,
        int maxAmount = 0)
    {
        if (power.Amount <= 0)
            return false;

        int stealAmount = maxAmount <= 0 ? power.Amount : Math.Min(power.Amount, maxAmount);
        if (stealAmount <= 0)
            return false;

        int gainAmount = stealAmount * GetStealMultiplier(thief);

        // Apply equivalent power to thief
        if (power is StrengthPower)
            await PowerCmd.Apply<StrengthPower>(choiceContext, thief, gainAmount, thief, null);
        else if (power is ArtifactPower)
            await PowerCmd.Apply<ArtifactPower>(choiceContext, thief, gainAmount, thief, null);
        else if (power is PlatingPower)
            await PowerCmd.Apply<PlatingPower>(choiceContext, thief, gainAmount, thief, null);
        else if (power is ThornsPower)
            await PowerCmd.Apply<ThornsPower>(choiceContext, thief, gainAmount, thief, null);
        else if (power is IntangiblePower)
            await PowerCmd.Apply<IntangiblePower>(choiceContext, thief, gainAmount, thief, null);
        else if (power is RitualPower)
            await PowerCmd.Apply<RitualPower>(choiceContext, thief, gainAmount, thief, null);
        else if (power is DexterityPower)
            await PowerCmd.Apply<DexterityPower>(choiceContext, thief, gainAmount, thief, null);
        else
            return false;

        // Remove stolen amount from victim
        if (stealAmount >= power.Amount)
        {
            await PowerCmd.Remove(power);
        }
        else
        {
            await PowerCmd.ModifyAmount(choiceContext, power, -stealAmount, thief, null);
        }

        return true;
    }
}

public sealed class ThieveryMasteryPower : PackmasterPower
{
    protected override string IconKey => "thievery_mastery";

    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Single;

    internal void TriggerFlash() => Flash();
}

public sealed class DeceivedPower : PackmasterPower
{
    private bool _paidOut;

    protected override string IconKey => "deceived";

    public override PowerType Type => PowerType.Debuff;
    public override PowerStackType StackType => PowerStackType.Counter;

    protected override void DeepCloneFields()
    {
        base.DeepCloneFields();
        _paidOut = false;
    }

    public override async Task AfterDeath(
        PlayerChoiceContext choiceContext,
        Creature creature,
        CardModel? source,
        bool wasRemovalPrevented,
        float deathAnimLength)
    {
        if (creature != Owner || _paidOut || wasRemovalPrevented || Amount <= 0)
            return;

        if (!Owner.HasPower<PoisonPower>())
            return;

        var player = CombatState.Players.FirstOrDefault(p => p.Creature.IsAlive);
        if (player is null)
            return;

        _paidOut = true;
        int gold = Amount * ThieveryHelper.GetStealMultiplier(player.Creature);
        Flash();
        await PlayerCmd.GainGold(gold, player);
    }
}

public sealed class HammeredPower : PackmasterPower
{
    private bool _isStealing;

    protected override string IconKey => "hammered";

    public override PowerType Type => PowerType.Debuff;
    public override PowerStackType StackType => PowerStackType.Single;

    protected override void DeepCloneFields()
    {
        base.DeepCloneFields();
        _isStealing = false;
    }

    public override async Task AfterPowerAmountChanged(
        PlayerChoiceContext choiceContext,
        PowerModel power,
        decimal amount,
        Creature? applier,
        CardModel? cardSource)
    {
        if (_isStealing || power.Owner != Owner || power == this || amount <= 0m || power.Type != PowerType.Buff)
            return;

        var thief = CombatState.Players.FirstOrDefault(p => p.Creature.IsAlive)?.Creature;
        if (thief is null)
            return;

        _isStealing = true;
        try
        {
            Flash();
            await ThieveryHelper.StealPowerAsync(choiceContext, thief, Owner, power, (int)amount);
        }
        finally
        {
            _isStealing = false;
        }
    }

    public override async Task AfterSideTurnEnd(PlayerChoiceContext choiceContext, CombatSide side, IEnumerable<Creature> participants)
    {
        if (side == CombatSide.Enemy && Owner.IsAlive)
        {
            await PowerCmd.Remove(this);
        }
    }
}

public sealed class MindControlledPower : PackmasterPower
{
    protected override string IconKey => "mind_controlled";

    public override PowerType Type => PowerType.Debuff;
    public override PowerStackType StackType => PowerStackType.Single;

    public override decimal ModifyDamageMultiplicative(
        Creature? target,
        decimal amount,
        ValueProp props,
        Creature? dealer,
        CardModel? cardSource,
        CardPlay? cardPlay)
    {
        // Mind-controlled enemies do not harm players.
        if (dealer == Owner && target is { IsPlayer: true })
        {
            return 0m;
        }
        return 1m;
    }

    public override async Task AfterSideTurnEnd(PlayerChoiceContext choiceContext, CombatSide side, IEnumerable<Creature> participants)
    {
        if (side != CombatSide.Enemy || !Owner.IsAlive || CombatManager.Instance.IsOverOrEnding)
            return;

        var otherEnemies = CombatState.HittableEnemies
            .Where(e => e != Owner && !e.HasPower<MindControlledPower>())
            .ToList();

        if (otherEnemies.Count == 0)
        {
            await CheckKillAllMindControlledAsync(choiceContext, CombatState);
            return;
        }

        // Strike a random non-mind-controlled enemy for this creature's attack damage (fallback 10).
        int atkDmg = 10;
        if (Owner.Monster?.NextMove?.Intents is { } intents)
        {
            int sum = 0;
            foreach (var intent in intents)
            {
                if (intent is MegaCrit.Sts2.Core.MonsterMoves.Intents.AttackIntent ai)
                {
                    sum += ai.GetTotalDamage(CombatState.Players.Select(p => p.Creature), Owner);
                }
            }
            if (sum > 0)
                atkDmg = sum;
        }

        var player = CombatState.Players.FirstOrDefault();
        var target = player is not null
            ? player.RunState.Rng.CombatTargets.NextItem(otherEnemies)
            : otherEnemies[0];

        if (target is not null)
        {
            Flash();
            await CreatureCmd.Damage(
                choiceContext,
                target,
                atkDmg,
                ValueProp.Unpowered,
                dealer: Owner,
                cardSource: null,
                cardPlay: null);
        }

        await CheckKillAllMindControlledAsync(choiceContext, CombatState);
    }

    public static async Task CheckKillAllMindControlledAsync(PlayerChoiceContext choiceContext, ICombatState combatState)
    {
        if (CombatManager.Instance.IsOverOrEnding)
            return;

        var living = combatState.HittableEnemies.ToList();
        if (living.Count == 0)
            return;

        if (living.All(e => e.HasPower<MindControlledPower>()))
        {
            foreach (var enemy in living)
            {
                if (enemy.IsAlive)
                {
                    await CreatureCmd.Kill(enemy);
                }
            }
        }
    }
}
