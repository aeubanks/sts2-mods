using Downfall.Champ.Cards;
using Downfall.Core;

namespace Downfall.Champ.Powers;

public sealed class BerserkerStancePower : ChampStancePower
{
    public override ChampStanceKind StanceKind => ChampStanceKind.Berserker;

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromPower<VigorPower>(),
        HoverTipFactory.FromPower<StrengthPower>()
    ];
}

public sealed class ChampEntanglePower : ChampPower
{
    public override PowerType Type => PowerType.Debuff;
    public override PowerStackType StackType => PowerStackType.Counter;

    public override bool ShouldPlay(CardModel card, AutoPlayType autoPlayType)
    {
        if (card.Owner.Creature == Owner && card.Type == CardType.Attack)
            return false;

        return true;
    }

    public override async Task AfterSideTurnEnd(
        PlayerChoiceContext choiceContext,
        CombatSide side,
        IEnumerable<Creature> participants)
    {
        if (!participants.Contains(Owner))
            return;
        if (side == Owner.Side && Owner.IsAlive && !CombatManager.Instance.IsOverOrEnding)
        {
            await PowerCmd.Decrement(this);
        }
    }
}

public abstract class ChampStancePower : ChampPower
{
    public const int InitialCharges = 3;
    protected const string ChargesKey = "Charges";

    public abstract ChampStanceKind StanceKind { get; }

    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Counter;
    public override int DisplayAmount => DynamicVars[ChargesKey].IntValue;

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new DynamicVar(ChargesKey, InitialCharges)
    ];

    public override Task BeforeSideTurnStart(
        PlayerChoiceContext choiceContext,
        CombatSide side,
        IReadOnlyList<Creature> participants,
        ICombatState combatState)
    {
        if (side == Owner.Side && participants.Contains(Owner) && Owner.Player is { } player)
        {
            ChampStances.UpdateCombatSprite(player, StanceKind);
        }
        return Task.CompletedTask;
    }

    public override Task AfterRemoved(Creature oldOwner)
    {
        if (oldOwner.Player is { } player)
        {
            ChampStances.UpdateCombatSprite(player, ChampStances.GetCurrentStance(oldOwner));
        }
        return Task.CompletedTask;
    }

    public override async Task BeforeCardPlayed(CardPlay cardPlay)
    {
        if (cardPlay.Card.Owner != Owner.Player
            || cardPlay.Card.Type != CardType.Skill
            || DynamicVars[ChargesKey].IntValue <= 0
            || Owner.Player is not { } player
            || !Owner.IsAlive
            || CombatManager.Instance.IsOverOrEnding)
        {
            return;
        }

        DynamicVars[ChargesKey].BaseValue--;
        InvokeDisplayAmountChanged();
        ChampStances.UpdateStanceIndicator(player);
        Flash();

        await ChampStances.TriggerSkillBonusAsync(
            player,
            new ThrowingPlayerChoiceContext(),
            StanceKind);
    }
}

public sealed class CounterPower : ChampPower
{
    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Counter;

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromCard<Riposte>()
    ];

    public override async Task AfterDamageReceived(
        PlayerChoiceContext choiceContext,
        Creature target,
        DamageResult result,
        ValueProp props,
        Creature? dealer,
        CardModel? cardSource)
    {
        if (target != Owner
            || dealer is null
            || dealer == Owner
            || !props.IsPoweredAttack()
            || Amount <= 0
            || Owner.Player is not { } player
            || Owner.CombatState is not { } combatState
            || !Owner.IsAlive
            || CombatManager.Instance.IsOverOrEnding)
        {
            return;
        }

        int counterAmount = Amount;
        int riposteCount = 1;
        Flash();
        await PowerCmd.Remove(this);

        if (Owner.GetPower<ParryPower>() is { } parry)
        {
            riposteCount += parry.Amount;
            await parry.ConsumeAsync();
        }

        if (Owner.GetPower<GladiatorFormPower>() is { } gladForm)
        {
            await gladForm.OnCounterSpentAsync(choiceContext, counterAmount);
        }

        for (int i = 0; i < riposteCount; i++)
        {
            if (!Owner.IsAlive || CombatManager.Instance.IsOverOrEnding)
                break;

            var riposte = combatState.CreateCard<Riposte>(player);
            riposte.DynamicVars.Damage.BaseValue = counterAmount;
            await CardPileCmd.AddGeneratedCardToCombat(riposte, PileType.Hand, player);
        }
    }
}

public sealed class DancingMasterPower : ChampPower
{
    private bool _usedThisTurn;

    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Counter;

    public override Task BeforeSideTurnStart(
        PlayerChoiceContext choiceContext,
        CombatSide side,
        IReadOnlyList<Creature> participants,
        ICombatState combatState)
    {
        if (side == Owner.Side)
        {
            _usedThisTurn = false;
        }
        return Task.CompletedTask;
    }

    public override async Task AfterCardPlayed(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (_usedThisTurn
            || cardPlay.Card.Owner.Creature != Owner
            || cardPlay.Card is not ChampCard { IsFinisher: true }
            || Owner.Player is not { } player
            || !Owner.IsAlive
            || CombatManager.Instance.IsOverOrEnding)
        {
            return;
        }

        _usedThisTurn = true;
        Flash();
        await PlayerCmd.GainEnergy(Amount, player);
        if (Owner.IsAlive && !CombatManager.Instance.IsOverOrEnding)
        {
            await CardPileCmd.Draw(choiceContext, Amount, player);
        }
    }
}

public sealed class DefensiveStancePower : ChampStancePower
{
    public override ChampStanceKind StanceKind => ChampStanceKind.Defensive;

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromPower<CounterPower>(),
        HoverTipFactory.Static(StaticHoverTip.Block)
    ];
}

public sealed class DoubleStylePower : ChampPower
{
    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Counter;
}

public sealed class DoubleStyleThisTurnPower : ChampPower
{
    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Counter;

    public override async Task AfterSideTurnEnd(
        PlayerChoiceContext choiceContext,
        CombatSide side,
        IEnumerable<Creature> participants)
    {
        if (!participants.Contains(Owner))
            return;
        if (side == Owner.Side && Owner.IsAlive && !CombatManager.Instance.IsOverOrEnding)
        {
            await PowerCmd.Remove(this);
        }
    }
}

public sealed class DualPlayStrikePower : ChampPower
{
    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Counter;

    public override int ModifyCardPlayCount(CardModel card, Creature? target, int playCount)
    {
        if (card.Owner.Creature != Owner || !card.Tags.Contains(CardTag.Strike))
            return playCount;

        return playCount + 1;
    }

    public override async Task AfterModifyingCardPlayCount(CardModel card)
    {
        Flash();
        await PowerCmd.Decrement(this);
    }

    public override async Task AfterSideTurnEnd(
        PlayerChoiceContext choiceContext,
        CombatSide side,
        IEnumerable<Creature> participants)
    {
        if (!participants.Contains(Owner))
            return;
        if (side == Owner.Side && Owner.IsAlive && !CombatManager.Instance.IsOverOrEnding)
        {
            await PowerCmd.Remove(this);
        }
    }
}

public sealed class EnGardePower : ChampPower
{
    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Counter;

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.Static(StaticHoverTip.Block)
    ];

    public override async Task AfterBlockBroken(PlayerChoiceContext choiceContext, Creature target, Creature? breaker)
    {
        if (target != Owner || !Owner.IsAlive || CombatManager.Instance.IsOverOrEnding)
            return;

        Flash();
        await PowerCmd.Apply<BlockNextTurnPower>(choiceContext, Owner, Amount, Owner, null);
        await PowerCmd.Remove(this);
    }

    public override async Task AfterSideTurnEnd(
        PlayerChoiceContext choiceContext,
        CombatSide side,
        IEnumerable<Creature> participants)
    {
        if (side == CombatSide.Enemy && Owner.IsAlive && !CombatManager.Instance.IsOverOrEnding)
        {
            await PowerCmd.Remove(this);
        }
    }
}

public sealed class EntangleNextTurnPower : ChampPower
{
    public override PowerType Type => PowerType.Debuff;
    public override PowerStackType StackType => PowerStackType.Counter;

    public override async Task AfterSideTurnStart(
        CombatSide side,
        IReadOnlyList<Creature> participants,
        ICombatState combatState)
    {
        if (!participants.Contains(Owner))
            return;
        if (side != Owner.Side || !Owner.IsAlive || CombatManager.Instance.IsOverOrEnding)
            return;

        int turns = Amount;
        Flash();
        await PowerCmd.Remove(this);
        if (turns > 0 && Owner.IsAlive && !CombatManager.Instance.IsOverOrEnding)
        {
            await PowerCmd.Apply<ChampEntanglePower>(new ThrowingPlayerChoiceContext(), Owner, turns, Owner, null);
        }
    }
}

public sealed class FocusedBerPower : ChampPower
{
    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Counter;

    public override async Task AfterCardPlayed(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (cardPlay.Card.Owner.Creature != Owner
            || cardPlay.Card is not ChampCard { IsFinisher: true }
            || !Owner.IsAlive
            || CombatManager.Instance.IsOverOrEnding)
        {
            return;
        }

        Flash();
        int dmg = Amount;
        await PowerCmd.Remove(this);

        foreach (var target in CombatState.HittableEnemies.ToList())
        {
            if (!target.IsAlive || !Owner.IsAlive || CombatManager.Instance.IsOverOrEnding)
                continue;

            await CreatureCmd.Damage(choiceContext, target, dmg, ValueProp.Unpowered, Owner, null, null);
        }
    }

    public override async Task AfterSideTurnEnd(
        PlayerChoiceContext choiceContext,
        CombatSide side,
        IEnumerable<Creature> participants)
    {
        if (!participants.Contains(Owner))
            return;
        if (side == Owner.Side && Owner.IsAlive && !CombatManager.Instance.IsOverOrEnding)
        {
            await PowerCmd.Remove(this);
        }
    }
}

public sealed class GladiatorFormPower : ChampPower
{
    private int _vigorRemainder;
    private int _counterRemainder;

    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Counter;

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromPower<VigorPower>(),
        HoverTipFactory.FromPower<CounterPower>()
    ];

    public override Task AfterSideTurnStart(
        CombatSide side,
        IReadOnlyList<Creature> participants,
        ICombatState combatState)
    {
        if (!participants.Contains(Owner))
            return Task.CompletedTask;
        if (side == Owner.Side)
        {
            _vigorRemainder = 0;
            _counterRemainder = 0;
        }
        return Task.CompletedTask;
    }

    public override async Task BeforeCardPlayed(CardPlay cardPlay)
    {
        if (cardPlay.Card.Owner.Creature != Owner
            || cardPlay.Card.Type != CardType.Attack
            || cardPlay.Card is CrookedStrike
            || !Owner.IsAlive
            || CombatManager.Instance.IsOverOrEnding)
        {
            return;
        }

        int vigor = Owner.GetPowerAmount<VigorPower>();
        if (vigor <= 0)
            return;

        int total = vigor + _vigorRemainder;
        int triggers = total / 3;
        _vigorRemainder = total % 3;

        if (triggers > 0)
        {
            Flash();
            await PowerCmd.Apply<NextTurnVigorPower>(
                new ThrowingPlayerChoiceContext(),
                Owner,
                triggers * Amount,
                Owner,
                null);
        }
    }

    internal async Task OnCounterSpentAsync(PlayerChoiceContext choiceContext, int counterSpent)
    {
        if (counterSpent <= 0 || !Owner.IsAlive || CombatManager.Instance.IsOverOrEnding)
            return;

        int total = counterSpent + _counterRemainder;
        int triggers = total / 3;
        _counterRemainder = total % 3;

        if (triggers > 0)
        {
            Flash();
            await PowerCmd.Apply<NextTurnCounterPower>(
                choiceContext,
                Owner,
                triggers * Amount,
                Owner,
                null);
        }
    }
}

public sealed class HonePower : ChampPower
{
    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Counter;

    public override decimal ModifyDamageAdditive(
        Creature? target,
        decimal amount,
        ValueProp props,
        Creature? dealer,
        CardModel? cardSource,
        CardPlay? cardPlay)
    {
        if (dealer != Owner
            || !props.IsPoweredAttack()
            || cardSource is null
            || !cardSource.Tags.Contains(CardTag.Strike))
        {
            return 0m;
        }

        return Amount;
    }
}

public sealed class ImprovisingPower : ChampPower, IChampStanceChangedListener
{
    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Counter;

    public async Task OnStanceChangedAsync(
        PlayerChoiceContext choiceContext,
        ChampStanceKind previous,
        ChampStanceKind current)
    {
        if (current != ChampStanceKind.None
            && previous != current
            && Owner.Player is { } player
            && Owner.IsAlive
            && !CombatManager.Instance.IsOverOrEnding)
        {
            Flash();
            await ChampStances.TriggerSkillBonusAsync(player, choiceContext, current, Amount);
        }
    }
}

public sealed class IronFortressPower : ChampPower, IChampStanceChangedListener
{
    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Counter;

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.Static(StaticHoverTip.Block)
    ];

    public async Task OnStanceChangedAsync(
        PlayerChoiceContext choiceContext,
        ChampStanceKind previous,
        ChampStanceKind current)
    {
        if (current != ChampStanceKind.None
            && previous != current
            && Owner.IsAlive
            && !CombatManager.Instance.IsOverOrEnding)
        {
            Flash();
            await CreatureCmd.GainBlock(Owner, Amount, ValueProp.Unpowered, null);
        }
    }
}

public sealed class LastStandPower : ChampPower
{
    private bool _triggered;

    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Counter;

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromPower<StrengthPower>()
    ];

    public static bool IsBelowHalfHp(Creature creature) =>
        creature.CurrentHp * 2 < creature.MaxHp;

    public static async Task TriggerCleanseAndStrengthAsync(
        PlayerChoiceContext choiceContext,
        Creature target,
        decimal strengthAmount,
        CardModel? cardSource)
    {
        var debuffs = target.Powers
            .Where(p => p.Type == PowerType.Debuff || (p.Type == PowerType.Buff && p.AllowNegative && p.Amount < 0))
            .ToList();

        foreach (var debuff in debuffs)
        {
            if (!target.IsAlive || CombatManager.Instance.IsOverOrEnding)
                return;

            await PowerCmd.Remove(debuff);
        }

        if (target.IsAlive && !CombatManager.Instance.IsOverOrEnding)
        {
            await PowerCmd.Apply<StrengthPower>(choiceContext, target, strengthAmount, target, cardSource);
        }
    }

    public override async Task AfterCurrentHpChanged(Creature creature, decimal delta)
    {
        if (creature != Owner
            || _triggered
            || !Owner.IsAlive
            || CombatManager.Instance.IsOverOrEnding
            || !IsBelowHalfHp(Owner))
        {
            return;
        }

        _triggered = true;
        int amount = Amount;
        Flash();
        await PowerCmd.Remove(this);
        await TriggerCleanseAndStrengthAsync(new ThrowingPlayerChoiceContext(), Owner, amount, null);
    }
}

public sealed class NextTurnCounterPower : ChampPower
{
    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Counter;

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromPower<CounterPower>()
    ];

    public override async Task AfterSideTurnStart(
        CombatSide side,
        IReadOnlyList<Creature> participants,
        ICombatState combatState)
    {
        if (!participants.Contains(Owner))
            return;
        if (side != Owner.Side || !Owner.IsAlive || CombatManager.Instance.IsOverOrEnding)
            return;

        int amount = Amount;
        Flash();
        await PowerCmd.Remove(this);
        if (amount > 0 && Owner.IsAlive && !CombatManager.Instance.IsOverOrEnding)
        {
            await PowerCmd.Apply<CounterPower>(new ThrowingPlayerChoiceContext(), Owner, amount, Owner, null);
        }
    }
}

public sealed class NextTurnVigorPower : ChampPower
{
    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Counter;

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromPower<VigorPower>()
    ];

    public override async Task AfterSideTurnStart(
        CombatSide side,
        IReadOnlyList<Creature> participants,
        ICombatState combatState)
    {
        if (!participants.Contains(Owner))
            return;
        if (side != Owner.Side || !Owner.IsAlive || CombatManager.Instance.IsOverOrEnding)
            return;

        int amount = Amount;
        Flash();
        await PowerCmd.Remove(this);
        if (amount > 0 && Owner.IsAlive && !CombatManager.Instance.IsOverOrEnding)
        {
            await PowerCmd.Apply<VigorPower>(new ThrowingPlayerChoiceContext(), Owner, amount, Owner, null);
        }
    }
}

public sealed class NoBlockNextTurnPower : ChampPower
{
    public override PowerType Type => PowerType.Debuff;
    public override PowerStackType StackType => PowerStackType.Counter;

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromPower<NoBlockPower>()
    ];

    public override async Task AfterSideTurnStart(
        CombatSide side,
        IReadOnlyList<Creature> participants,
        ICombatState combatState)
    {
        if (!participants.Contains(Owner))
            return;
        if (side != Owner.Side || !Owner.IsAlive || CombatManager.Instance.IsOverOrEnding)
            return;

        int turns = Amount;
        Flash();
        await PowerCmd.Remove(this);
        if (turns > 0 && Owner.IsAlive && !CombatManager.Instance.IsOverOrEnding)
        {
            await PowerCmd.Apply<NoBlockPower>(new ThrowingPlayerChoiceContext(), Owner, turns, Owner, null);
        }
    }
}

public sealed class ParryPower : ChampPower
{
    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Counter;

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromCard<Riposte>()
    ];

    internal Task ConsumeAsync()
    {
        Flash();
        return PowerCmd.Remove(this);
    }

    public override async Task AfterSideTurnEnd(
        PlayerChoiceContext choiceContext,
        CombatSide side,
        IEnumerable<Creature> participants)
    {
        if (side == CombatSide.Enemy && Owner.IsAlive && !CombatManager.Instance.IsOverOrEnding)
        {
            await PowerCmd.Remove(this);
        }
    }
}

public sealed class PushThroughPower : ChampPower
{
    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Counter;

    public override decimal ModifyHpLostAfterOstyLate(
        Creature target,
        decimal amount,
        ValueProp props,
        Creature? dealer,
        CardModel? cardSource,
        DamagePreviewTiming timing)
    {
        if (target == Owner && amount > 0m && Owner.IsAlive && CombatManager.Instance.IsInProgress)
        {
            return 0m;
        }

        return amount;
    }

    public override async Task AfterSideTurnEnd(
        PlayerChoiceContext choiceContext,
        CombatSide side,
        IEnumerable<Creature> participants)
    {
        if (side == CombatSide.Enemy && Owner.IsAlive && !CombatManager.Instance.IsOverOrEnding)
        {
            await PowerCmd.Decrement(this);
        }
    }
}

public sealed class ShieldWallBlockPower : ChampPower
{
    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Counter;

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.Static(StaticHoverTip.Block)
    ];

    public override async Task BeforeSideTurnEndEarly(
        PlayerChoiceContext choiceContext,
        CombatSide side,
        IEnumerable<Creature> participants)
    {
        if (!participants.Contains(Owner))
            return;
        if (side == Owner.Side && Owner.IsAlive && !CombatManager.Instance.IsOverOrEnding)
        {
            Flash();
            await CreatureCmd.GainBlock(Owner, Amount, ValueProp.Unpowered, null);
        }
    }
}

public sealed class StrikeOfGeniusPower : ChampPower
{
    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Counter;

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        DownfallEcho.EchoHoverTip
    ];

    public override async Task AfterSideTurnStart(
        CombatSide side,
        IReadOnlyList<Creature> participants,
        ICombatState combatState)
    {
        if (!participants.Contains(Owner))
            return;
        if (side == Owner.Side && Owner.IsAlive && !CombatManager.Instance.IsOverOrEnding)
        {
            Flash();
        }
        await SpawnStrikeEchoesAsync(this, side, combatState, upgrade: false);
    }

    internal static async Task SpawnStrikeEchoesAsync(
        ChampPower power,
        CombatSide side,
        ICombatState combatState,
        bool upgrade)
    {
        if (side != power.Owner.Side
            || power.Owner.Player is not { } player
            || !power.Owner.IsAlive
            || CombatManager.Instance.IsOverOrEnding)
        {
            return;
        }

        var pool = player.Character.CardPool.AllCards
            .Where(c => c.Type == CardType.Attack
                && c.Tags.Contains(CardTag.Strike)
                && c.CanBeGeneratedInCombat
                && c.Rarity is CardRarity.Common or CardRarity.Uncommon or CardRarity.Rare)
            .ToList();

        if (pool.Count == 0)
        {
            pool = player.Character.CardPool.AllCards
                .Where(c => c.Type == CardType.Attack && c.Tags.Contains(CardTag.Strike))
                .ToList();
        }

        if (pool.Count == 0)
            return;

        for (int i = 0; i < power.Amount; i++)
        {
            if (!power.Owner.IsAlive || CombatManager.Instance.IsOverOrEnding)
                break;

            var template = pool[player.RunState.Rng.CombatCardGeneration.NextInt(pool.Count)];
            var created = combatState.CreateCard(template, player);
            if (upgrade && created.IsUpgradable)
            {
                CardCmd.Upgrade(created);
            }
            created.EnergyCost.SetThisTurnOrUntilPlayed(0, reduceOnly: true);
            if (DownfallEcho.MakeEcho(created) is { } echo)
            {
                await CardPileCmd.AddGeneratedCardToCombat(echo, PileType.Hand, player);
            }
        }
    }
}

public sealed class StrikeOfGeniusUpgradedPower : ChampPower
{
    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Counter;

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        DownfallEcho.EchoHoverTip
    ];

    public override async Task AfterSideTurnStart(
        CombatSide side,
        IReadOnlyList<Creature> participants,
        ICombatState combatState)
    {
        if (!participants.Contains(Owner))
            return;
        if (side == Owner.Side && Owner.IsAlive && !CombatManager.Instance.IsOverOrEnding)
        {
            Flash();
        }
        await StrikeOfGeniusPower.SpawnStrikeEchoesAsync(this, side, combatState, upgrade: true);
    }
}

public sealed class UltimateFormNextTurnPower : ChampPower
{
    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Counter;

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        ChampCard.UltimateHoverTip
    ];

    public override async Task AfterPlayerTurnStart(PlayerChoiceContext choiceContext, Player player)
    {
        if (player != Owner.Player
            || Amount <= 0
            || Owner.CombatState is not { } combatState
            || !Owner.IsAlive
            || CombatManager.Instance.IsOverOrEnding)
        {
            return;
        }

        int duration = Amount;
        Flash();
        await PowerCmd.Remove(this);

        if (!Owner.IsAlive || CombatManager.Instance.IsOverOrEnding)
            return;

        await ChampStances.EnterStanceAsync(player, ChampStanceKind.Ultimate, choiceContext);
        if (Owner.IsAlive && !CombatManager.Instance.IsOverOrEnding)
        {
            await PowerCmd.Apply<UltimateFormPower>(choiceContext, Owner, duration, Owner, null);
        }
    }
}

public sealed class UltimateFormPower : ChampPower
{
    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Counter;

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        ChampCard.UltimateHoverTip
    ];

    public override async Task AfterSideTurnEnd(
        PlayerChoiceContext choiceContext,
        CombatSide side,
        IEnumerable<Creature> participants)
    {
        if (side != CombatSide.Enemy || !Owner.IsAlive || CombatManager.Instance.IsOverOrEnding)
            return;

        if (Amount <= 1)
        {
            Flash();
            await PowerCmd.Remove(this);
            if (Owner.Player is { } player && Owner.IsAlive && !CombatManager.Instance.IsOverOrEnding)
            {
                await ChampStances.ExitStanceAsync(player, choiceContext);
            }
        }
        else
        {
            await PowerCmd.Decrement(this);
        }
    }
}

public sealed class UltimateStancePower : ChampStancePower
{
    public override ChampStanceKind StanceKind => ChampStanceKind.Ultimate;

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromPower<VigorPower>(),
        HoverTipFactory.FromPower<CounterPower>(),
        HoverTipFactory.FromPower<StrengthPower>(),
        HoverTipFactory.Static(StaticHoverTip.Block)
    ];
}
