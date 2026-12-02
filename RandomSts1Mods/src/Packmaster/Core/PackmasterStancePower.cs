using System.Runtime.CompilerServices;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.ValueProps;
using Packmaster.Powers;

namespace Packmaster.Core;

public interface IPackmasterStanceListener
{
    Task OnStanceChangedAsync(PlayerChoiceContext choiceContext, PackmasterStancePower? oldStance, PackmasterStancePower? newStance);
}

public abstract class PackmasterStancePower : PackmasterPower
{
    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Single;

    public virtual Task OnEnterStanceAsync(PlayerChoiceContext choiceContext) => Task.CompletedTask;
    public virtual Task OnExitStanceAsync(PlayerChoiceContext choiceContext) => Task.CompletedTask;
}

public sealed class AggressionStancePower : PackmasterStancePower
{
    public const int BonusDamagePercent = 25;
    public const int StrengthOnExit = 2;

    protected override string IconKey => "aggression_stance";

    public override decimal ModifyDamageMultiplicative(
        Creature? target,
        decimal amount,
        ValueProp props,
        Creature? dealer,
        CardModel? cardSource,
        CardPlay? cardPlay)
    {
        if (dealer == Owner && props.IsPoweredAttack())
        {
            return 1m + BonusDamagePercent / 100m;
        }
        return 1m;
    }

    public override async Task OnExitStanceAsync(PlayerChoiceContext choiceContext)
    {
        await PowerCmd.Apply<StrengthPower>(choiceContext, Owner, StrengthOnExit, Owner, null);
    }
}

public static class StanceHelper
{
    private static readonly ConditionalWeakTable<Creature, StrongBox<(ICombatState State, int Round)>> LastChangeByCreature = new();

    public static bool HasChangedStanceThisTurn(Creature? creature)
    {
        if (creature?.CombatState is not { } cs)
            return false;
        return LastChangeByCreature.TryGetValue(creature, out var box)
            && ReferenceEquals(box.Value.State, cs)
            && box.Value.Round == cs.RoundNumber;
    }

    private static void MarkStanceChanged(Creature creature)
    {
        if (creature.CombatState is { } cs)
        {
            LastChangeByCreature.GetOrCreateValue(creature).Value = (cs, cs.RoundNumber);
        }
    }

    public static PackmasterStancePower? GetCurrentStance(Creature creature) =>
        creature.Powers.OfType<PackmasterStancePower>().FirstOrDefault();

    public static bool IsInStance<T>(Creature creature) where T : PackmasterStancePower =>
        creature.HasPower<T>();

    public static async Task EnterStanceAsync<T>(
        PlayerChoiceContext choiceContext,
        Creature creature,
        CardModel? cardSource = null)
        where T : PackmasterStancePower
    {
        var current = GetCurrentStance(creature);
        if (current is T)
            return;

        MarkStanceChanged(creature);

        if (current is not null)
        {
            await current.OnExitStanceAsync(choiceContext);
            await PowerCmd.Remove(current);
        }

        var next = await PowerCmd.Apply<T>(choiceContext, creature, 1m, creature, cardSource);
        if (next is not null)
        {
            await next.OnEnterStanceAsync(choiceContext);
        }

        foreach (var listener in creature.Powers.OfType<IPackmasterStanceListener>().ToList())
        {
            await listener.OnStanceChangedAsync(choiceContext, current, next);
        }
    }

    public static async Task ExitStanceAsync(PlayerChoiceContext choiceContext, Creature creature)
    {
        var current = GetCurrentStance(creature);
        if (current is null)
            return;

        MarkStanceChanged(creature);

        await current.OnExitStanceAsync(choiceContext);
        await PowerCmd.Remove(current);

        foreach (var listener in creature.Powers.OfType<IPackmasterStanceListener>().ToList())
        {
            await listener.OnStanceChangedAsync(choiceContext, current, null);
        }
    }
}
