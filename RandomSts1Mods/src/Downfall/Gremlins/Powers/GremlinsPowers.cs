using Downfall.Core;
using Downfall.Gremlins.Cards;
using MegaCrit.Sts2.Core.Models.Cards;

namespace Downfall.Gremlins.Powers;

public sealed class AgonyPower : GremlinPower
{
    public override PowerType Type => PowerType.Debuff;
    public override PowerStackType StackType => PowerStackType.Counter;

    public override decimal ModifyDamageMultiplicative(
        Creature? target,
        decimal amount,
        ValueProp props,
        Creature? dealer,
        CardModel? cardSource,
        CardPlay? cardPlay)
    {
        if (dealer != Owner || !props.IsPoweredAttack())
            return 1m;

        return 0.2m;
    }

    public override async Task AfterSideTurnEnd(
        PlayerChoiceContext choiceContext,
        CombatSide side,
        IEnumerable<Creature> participants)
    {
        if (!participants.Contains(Owner))
            return;
        if (side == Owner.Side)
        {
            await PowerCmd.TickDownDuration(this);
        }
    }
}

public sealed class BashedPower : GremlinPower
{
    public override PowerType Type => PowerType.Debuff;
    public override PowerStackType StackType => PowerStackType.Counter;

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.Static(StaticHoverTip.Block)
    ];

    public override async Task AfterBlockGained(
        Creature creature,
        decimal amount,
        ValueProp props,
        CardModel? cardSource)
    {
        if ((Applier is not null ? creature != Applier : !creature.IsPlayer)
            || creature.HasPower<FuriousPower>()
            || amount <= 0m
            || Amount <= 0
            || !Owner.IsAlive
            || CombatManager.Instance.IsOverOrEnding)
        {
            return;
        }

        Flash();
        await CreatureCmd.Damage(
            new ThrowingPlayerChoiceContext(),
            Owner,
            Amount,
            ValueProp.Unblockable | ValueProp.Unpowered,
            dealer: creature,
            cardSource: null,
            cardPlay: null);
    }

    public override async Task AfterSideTurnEnd(
        PlayerChoiceContext choiceContext,
        CombatSide side,
        IEnumerable<Creature> participants)
    {
        if (side == CombatSide.Player)
        {
            await PowerCmd.Remove(this);
        }
    }
}

public sealed class BubbleBarrierPower : GremlinPower
{
    private HashSet<CardPlay>? _armedPlays;

    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Counter;

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.Static(StaticHoverTip.Block)
    ];

    protected override void DeepCloneFields()
    {
        base.DeepCloneFields();
        _armedPlays = null;
    }

    public override Task BeforeCardPlayed(CardPlay cardPlay)
    {
        if (cardPlay.Card.Owner == Owner.Player)
        {
            (_armedPlays ??= []).Add(cardPlay);
        }
        return Task.CompletedTask;
    }

    public override async Task AfterCardPlayed(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (_armedPlays is null
            || !_armedPlays.Remove(cardPlay)
            || Amount <= 0
            || !Owner.IsAlive
            || CombatManager.Instance.IsOverOrEnding)
        {
            return;
        }

        Flash();
        await CreatureCmd.GainBlock(Owner, Amount, ValueProp.Unpowered, null);
    }

    public override async Task AfterSideTurnEnd(
        PlayerChoiceContext choiceContext,
        CombatSide side,
        IEnumerable<Creature> participants)
    {
        if (side == Owner.Side && participants.Contains(Owner))
        {
            await PowerCmd.Remove(this);
        }
    }
}

public sealed class CongaLinePower : GremlinPower
{
    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Counter;

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        GremlinCard.SwapHoverTip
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

        Flash();
        await PlayerCmd.GainEnergy(Amount, player);
        if (Owner.IsAlive && !CombatManager.Instance.IsOverOrEnding)
        {
            await GremlinMob.SwapNextAsync(player, combatState, choiceContext);
        }
    }
}

public sealed class CrippledPower : GremlinPower
{
    public override PowerType Type => PowerType.Debuff;
    public override PowerStackType StackType => PowerStackType.Counter;

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromPower<WeakPower>()
    ];

    public override async Task AfterPowerAmountChanged(
        PlayerChoiceContext choiceContext,
        PowerModel power,
        decimal amount,
        Creature? applier,
        CardModel? cardSource)
    {
        if (power is not WeakPower
            || power.Owner != Owner
            || amount <= 0m
            || Amount <= 0
            || !Owner.IsAlive
            || CombatManager.Instance.IsOverOrEnding)
        {
            return;
        }

        Flash();
        await CreatureCmd.Damage(
            choiceContext,
            Owner,
            Amount,
            ValueProp.Unblockable | ValueProp.Unpowered,
            dealer: applier,
            cardSource: null,
            cardPlay: null);
    }
}

public sealed class EncorePower : GremlinPower, IGremlinWizBonusProvider
{
    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Counter;

    public decimal BonusWizDamage => Amount;

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromPower<WizPower>()
    ];
}

public sealed class EnthusiasmPower : GremlinPower, IGremlinSwapListener
{
    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Counter;

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        GremlinCard.SwapHoverTip
    ];

    public async Task OnGremlinSwappedAsync(PlayerChoiceContext choiceContext, GremlinKind previous, GremlinKind current)
    {
        if (Amount <= 0
            || Owner.Player is not { } player
            || !Owner.IsAlive
            || CombatManager.Instance.IsOverOrEnding)
        {
            return;
        }

        Flash();
        await CardPileCmd.Draw(choiceContext, Amount, player);
    }
}

public sealed class FatGremlinPower : GremlinActivePower
{
    private HashSet<Creature>? _weakenedThisPlay;

    public override GremlinKind Kind => GremlinKind.Fat;

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromPower<WeakPower>()
    ];

    protected override void DeepCloneFields()
    {
        base.DeepCloneFields();
        _weakenedThisPlay = null;
    }

    public override Task BeforeCardPlayed(CardPlay cardPlay)
    {
        if (cardPlay.Card.Owner == Owner.Player)
        {
            _weakenedThisPlay?.Clear();
        }
        return Task.CompletedTask;
    }

    public override Task AfterCardPlayed(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (cardPlay.Card.Owner == Owner.Player)
        {
            _weakenedThisPlay?.Clear();
        }
        return Task.CompletedTask;
    }

    public override async Task AfterDamageGiven(
        PlayerChoiceContext choiceContext,
        Creature? dealer,
        DamageResult result,
        ValueProp props,
        Creature target,
        CardModel? cardSource)
    {
        if (dealer != Owner
            || target == Owner
            || !props.IsPoweredAttack()
            || cardSource is not { Type: CardType.Attack }
            || Amount <= 0
            || !target.IsAlive
            || !Owner.IsAlive
            || CombatManager.Instance.IsOverOrEnding)
        {
            return;
        }

        _weakenedThisPlay ??= [];
        if (!_weakenedThisPlay.Add(target))
            return;

        Flash();
        await PowerCmd.Apply<WeakPower>(choiceContext, target, Amount, Owner, null);
    }
}

public sealed class FuriousPower : GremlinPower
{
    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Single;

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.Static(StaticHoverTip.Block)
    ];

    public override async Task AfterBlockGained(
        Creature creature,
        decimal amount,
        ValueProp props,
        CardModel? cardSource)
    {
        if (creature != Owner
            || amount <= 0m
            || Owner.CombatState is not { } combatState
            || !Owner.IsAlive
            || CombatManager.Instance.IsOverOrEnding)
        {
            return;
        }

        Flash();
        var ctx = new ThrowingPlayerChoiceContext();
        await CreatureCmd.LoseBlock(ctx, Owner, amount, Owner);

        if (!Owner.IsAlive || CombatManager.Instance.IsOverOrEnding)
            return;

        var enemies = combatState.HittableEnemies.Where(e => e.IsAlive).ToList();
        if (enemies.Count > 0)
        {
            await CreatureCmd.Damage(
                ctx,
                enemies,
                amount,
                ValueProp.Unpowered,
                dealer: Owner,
                cardSource: null,
                cardPlay: null);
        }
    }

    public override async Task AfterSideTurnEnd(
        PlayerChoiceContext choiceContext,
        CombatSide side,
        IEnumerable<Creature> participants)
    {
        if (!participants.Contains(Owner))
            return;
        if (side == CombatSide.Player)
        {
            await PowerCmd.Remove(this);
        }
    }
}

public abstract class GremlinActivePower : GremlinPower
{
    public abstract GremlinKind Kind { get; }

    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Counter;

    public override bool ShouldDie(Creature creature)
    {
        if (creature != Owner || Owner.Player is not { } player)
            return true;

        return !GremlinMob.ShouldPreventDeath(player);
    }

    public override async Task AfterPreventingDeath(Creature creature)
    {
        if (creature != Owner || Owner.Player is not { } player)
            return;

        await GremlinMob.HandleActiveGremlinDeathAsync(player);
    }

    public override Task BeforeSideTurnStart(
        PlayerChoiceContext choiceContext,
        CombatSide side,
        IReadOnlyList<Creature> participants,
        ICombatState combatState)
    {
        if (side == Owner.Side && participants.Contains(Owner) && Owner.Player is { } player)
        {
            GremlinMob.UpdateCombatVisuals(player);
        }
        return Task.CompletedTask;
    }
}

public sealed class GremlinNobPower : GremlinPower, ITempHpDepletedListener
{
    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Single;

    public bool PreventsOverflowDamageOnTempHpDepleted => true;

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        GremlinCard.TempHpHoverTip,
        HoverTipFactory.FromCard<Bellow>(),
        HoverTipFactory.FromCard<SkullBash>(),
        HoverTipFactory.FromCard<Rush>()
    ];

    public override bool ShouldDie(Creature creature)
    {
        if (creature != Owner || Owner.Player is not { } player)
            return true;

        return !GremlinMob.ShouldPreventDeath(player);
    }

    public override async Task AfterPreventingDeath(Creature creature)
    {
        if (creature != Owner || Owner.Player is not { } player)
            return;

        await GremlinMob.HandleActiveGremlinDeathAsync(player);
    }

    public override async Task AfterApplied(Creature? applier, CardModel? cardSource)
    {
        if (Owner.Player is { } player && Owner.CombatState is { } combatState)
        {
            await GremlinMob.EnterNobAsync(player, combatState, new ThrowingPlayerChoiceContext());
        }
    }

    public override async Task AfterPlayerTurnStart(PlayerChoiceContext choiceContext, Player player)
    {
        if (player != Owner.Player
            || Owner.CombatState is not { } combatState
            || !Owner.IsAlive
            || CombatManager.Instance.IsOverOrEnding)
        {
            return;
        }

        Flash();
        await CardPileCmd.AddGeneratedCardToCombat(combatState.CreateCard<Bellow>(player), PileType.Hand, player);
        await CardPileCmd.AddGeneratedCardToCombat(combatState.CreateCard<SkullBash>(player), PileType.Hand, player);
        await CardPileCmd.AddGeneratedCardToCombat(combatState.CreateCard<Rush>(player), PileType.Hand, player);
    }

    public async Task OnTempHpDepletedAsync()
    {
        Flash();
        await PowerCmd.Remove(this);
    }

    public override async Task AfterRemoved(Creature oldOwner)
    {
        if (oldOwner.Player is { } player && oldOwner.CombatState is { } combatState)
        {
            await GremlinMob.RevertNobAsync(player, combatState, new ThrowingPlayerChoiceContext());
        }
    }
}

public sealed class GremlinWizardPower : GremlinActivePower
{
    public override GremlinKind Kind => GremlinKind.Wizard;

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromPower<WizPower>()
    ];

    public override async Task BeforeCardPlayed(CardPlay cardPlay)
    {
        await base.BeforeCardPlayed(cardPlay);
        if (cardPlay.Card.Owner != Owner.Player
            || cardPlay.Card.Type != CardType.Skill
            || Amount <= 0
            || !Owner.IsAlive
            || CombatManager.Instance.IsOverOrEnding)
        {
            return;
        }

        Flash();
        await PowerCmd.Apply<WizPower>(new ThrowingPlayerChoiceContext(), Owner, Amount, Owner, null);
    }
}

public sealed class HecklePower : GremlinPower
{
    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Counter;

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        GremlinCard.TempHpHoverTip
    ];

    public override async Task AfterPowerAmountChanged(
        PlayerChoiceContext choiceContext,
        PowerModel power,
        decimal amount,
        Creature? applier,
        CardModel? cardSource)
    {
        if (applier != Owner
            || power.Owner == Owner
            || power.Owner.Side == Owner.Side
            || power is TemporaryStrengthPower
            || Amount <= 0
            || !Owner.IsAlive
            || CombatManager.Instance.IsOverOrEnding)
        {
            return;
        }

        bool isDebuffApplied = (power.Type == PowerType.Debuff && amount > 0m)
            || (power.Type == PowerType.Buff && power.AllowNegative && amount < 0m);
        if (!isDebuffApplied)
            return;

        Flash();
        await PowerCmd.Apply<DownfallTempHpPower>(choiceContext, Owner, Amount, Owner, null);
    }
}

public sealed class InfiniteBlocksPower : GremlinPower
{
    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Counter;

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromCard<Ward>()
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

        Flash();
        for (int i = 0; i < Amount; i++)
        {
            var ward = combatState.CreateCard<Ward>(player);
            await CardPileCmd.AddGeneratedCardToCombat(ward, PileType.Hand, player);
        }
    }
}

public sealed class MadGremlinPower : GremlinActivePower
{
    public override GremlinKind Kind => GremlinKind.Mad;

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromPower<StrengthPower>()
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
            || !Owner.IsAlive
            || CombatManager.Instance.IsOverOrEnding)
        {
            return;
        }

        Flash();
        await PowerCmd.Apply<FlexPotionPower>(choiceContext, Owner, Amount, Owner, null);
    }
}

public sealed class MakeshiftArmorPower : GremlinPower
{
    private const int AttacksRequired = 7;
    private const string AttacksLeftKey = "AttacksLeft";

    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Counter;
    public override int DisplayAmount => DynamicVars[AttacksLeftKey].IntValue;

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new DynamicVar(AttacksLeftKey, AttacksRequired)
    ];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromPower<ArtifactPower>()
    ];

    public override async Task AfterCardPlayed(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (cardPlay.Card.Owner != Owner.Player
            || cardPlay.Card.Type != CardType.Attack
            || Amount <= 0
            || !Owner.IsAlive
            || CombatManager.Instance.IsOverOrEnding)
        {
            return;
        }

        DynamicVars[AttacksLeftKey].BaseValue--;

        if (DynamicVars[AttacksLeftKey].IntValue <= 0)
        {
            DynamicVars[AttacksLeftKey].BaseValue = AttacksRequired;
            InvokeDisplayAmountChanged();
            Flash();
            await PowerCmd.Apply<ArtifactPower>(choiceContext, Owner, Amount, Owner, null);
        }
        else
        {
            InvokeDisplayAmountChanged();
        }
    }
}

public sealed class MakingMagicPower : GremlinPower
{
    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Counter;

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromCard<Bang>()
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

        int count = Amount;
        Flash();
        await PowerCmd.Remove(this);
        for (int i = 0; i < count; i++)
        {
            var bang = combatState.CreateCard<Bang>(player);
            await CardPileCmd.AddGeneratedCardToCombat(bang, PileType.Hand, player);
        }
    }
}

public sealed class MakingMoreMagicPower : GremlinPower
{
    protected override string IconKey => "making_magic_power";

    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Counter;

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromCard<Bang>(upgrade: true)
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

        int count = Amount;
        Flash();
        await PowerCmd.Remove(this);
        for (int i = 0; i < count; i++)
        {
            var bang = combatState.CreateCard<Bang>(player);
            CardCmd.Upgrade(bang);
            await CardPileCmd.AddGeneratedCardToCombat(bang, PileType.Hand, player);
        }
    }
}

public sealed class PolishPower : GremlinPower
{
    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Counter;

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromCard<Ward>(),
        HoverTipFactory.Static(StaticHoverTip.Block)
    ];

    public override decimal ModifyBlockAdditive(
        Creature target,
        decimal block,
        ValueProp props,
        CardModel? cardSource,
        CardPlay? cardPlay)
    {
        if (target != Owner
            || !props.HasFlag(ValueProp.Move)
            || props.HasFlag(ValueProp.Unpowered)
            || cardSource is not Ward
            || Amount <= 0)
        {
            return 0m;
        }

        return Amount;
    }
}

public sealed class ScatterPower : GremlinPower
{
    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Counter;

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        GremlinCard.SwapHoverTip
    ];

    public override decimal ModifyHpLostAfterOsty(
        Creature target,
        decimal amount,
        ValueProp props,
        Creature? dealer,
        CardModel? cardSource,
        DamagePreviewTiming timing)
    {
        if (target != Owner || amount <= 0m || Amount <= 0 || !CombatManager.Instance.IsInProgress)
            return amount;

        return 0m;
    }

    public override async Task AfterModifyingHpLostAfterOsty()
    {
        if (Amount <= 0 || !Owner.IsAlive || CombatManager.Instance.IsOverOrEnding)
            return;

        Flash();
        await PowerCmd.Decrement(this);
        if (Owner.Player is { } player && Owner.CombatState is { } combatState && Owner.IsAlive && !CombatManager.Instance.IsOverOrEnding)
        {
            await GremlinMob.SwapRandomAsync(player, combatState, new ThrowingPlayerChoiceContext());
        }
    }
}

public sealed class ShadowShivPower : GremlinPower
{
    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Counter;

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromCard<Shiv>()
    ];

    public override async Task AfterCardPlayed(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (cardPlay.Card.Owner != Owner.Player
            || cardPlay.Card.Type != CardType.Attack
            || cardPlay.ResultPile == PileType.Exhaust
            || cardPlay.Card.Keywords.Contains(CardKeyword.Exhaust)
            || Amount <= 0
            || Owner.Player is not { } player
            || Owner.CombatState is not { } combatState
            || !Owner.IsAlive
            || CombatManager.Instance.IsOverOrEnding)
        {
            return;
        }

        Flash();
        for (int i = 0; i < Amount; i++)
        {
            var shiv = combatState.CreateCard<Shiv>(player);
            await CardPileCmd.AddGeneratedCardToCombat(shiv, PileType.Hand, player);
        }
    }
}

public sealed class ShieldGremlinPower : GremlinActivePower
{
    public override GremlinKind Kind => GremlinKind.Shield;

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.Static(StaticHoverTip.Block)
    ];

    public override async Task BeforeCardPlayed(CardPlay cardPlay)
    {
        await base.BeforeCardPlayed(cardPlay);
        if (cardPlay.Card.Owner != Owner.Player
            || cardPlay.Card.Type != CardType.Skill
            || Amount <= 0
            || !Owner.IsAlive
            || CombatManager.Instance.IsOverOrEnding)
        {
            return;
        }

        Flash();
        await CreatureCmd.GainBlock(Owner, Amount, ValueProp.Unpowered, null);
    }
}

public sealed class SneakyGremlinPower : GremlinActivePower
{
    private HashSet<CardPlay>? _armedAttacks;

    public override GremlinKind Kind => GremlinKind.Sneaky;

    protected override void DeepCloneFields()
    {
        base.DeepCloneFields();
        _armedAttacks = null;
    }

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
            || cardSource is not { Type: CardType.Attack }
            || cardSource.EnergyCost.CostsX
            || cardSource.EnergyCost.GetWithModifiers(CostModifiers.All) != 0
            || Amount <= 0)
        {
            return 0m;
        }

        return Amount;
    }

    public override Task BeforeCardPlayed(CardPlay cardPlay)
    {
        if (cardPlay.Card.Owner == Owner.Player && cardPlay.Card.Type == CardType.Attack)
        {
            (_armedAttacks ??= []).Add(cardPlay);
        }
        return Task.CompletedTask;
    }

    public override async Task AfterCardPlayed(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (_armedAttacks is null
            || !_armedAttacks.Remove(cardPlay)
            || Amount <= 0
            || Owner.Player is not { } player
            || Owner.CombatState is not { } combatState
            || !Owner.IsAlive
            || CombatManager.Instance.IsOverOrEnding)
        {
            return;
        }

        Flash();
        await GremlinMob.DealRandomUnpoweredDamageAsync(choiceContext, player, combatState, Amount);
    }
}

public sealed class TargetWeaknessPower : GremlinPower
{
    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Counter;

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromPower<WeakPower>()
    ];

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
            || target is null
            || !target.HasPower<WeakPower>()
            || Amount <= 0)
        {
            return 0m;
        }

        return Amount;
    }
}

public sealed class UnforgivingPower : GremlinPower
{
    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Single;

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromPower<StrengthPower>()
    ];

    public override bool TryModifyPowerAmountReceived(
        PowerModel canonicalPower,
        Creature target,
        decimal amount,
        Creature? applier,
        out decimal modifiedAmount)
    {
        if (target == Owner && canonicalPower is StrengthPower && amount < 0m)
        {
            modifiedAmount = 0m;
            return true;
        }

        modifiedAmount = amount;
        return false;
    }
}

public sealed class WizPower : GremlinPower
{
    public const int Threshold = 3;
    public const decimal BaseBonusDamage = 7m;

    private Dictionary<CardPlay, int>? _armedPlays;

    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Counter;

    protected override void DeepCloneFields()
    {
        base.DeepCloneFields();
        _armedPlays = null;
    }

    public static decimal GetBonusDamage(Creature owner)
    {
        if (owner.GetPowerAmount<WizPower>() < Threshold)
            return 0m;

        decimal bonus = BaseBonusDamage;
        foreach (var p in owner.Powers.OfType<IGremlinWizBonusProvider>())
        {
            bonus += p.BonusWizDamage;
        }
        if (owner.Player is { } player)
        {
            foreach (var r in player.Relics.OfType<IGremlinWizBonusProvider>())
            {
                bonus += r.BonusWizDamage;
            }
        }
        return bonus;
    }

    public override decimal ModifyDamageAdditive(
        Creature? target,
        decimal amount,
        ValueProp props,
        Creature? dealer,
        CardModel? cardSource,
        CardPlay? cardPlay)
    {
        if (dealer != Owner || !props.IsPoweredAttack() || Amount < Threshold)
            return 0m;

        return GetBonusDamage(Owner);
    }

    public override decimal ModifyBlockAdditive(
        Creature target,
        decimal block,
        ValueProp props,
        CardModel? cardSource,
        CardPlay? cardPlay)
    {
        if (target != Owner
            || !props.HasFlag(ValueProp.Move)
            || props.HasFlag(ValueProp.Unpowered)
            || cardSource is not GremlinCard { ScalesBlockWithWiz: true }
            || Amount < Threshold)
        {
            return 0m;
        }

        return GetBonusDamage(Owner);
    }

    public override Task BeforeCardPlayed(CardPlay cardPlay)
    {
        if (cardPlay.Card.Owner == Owner.Player
            && Amount >= Threshold
            && cardPlay.Card.Type == CardType.Attack
            && cardPlay.Card is not GremlinCard { ConsumesWiz: false })
        {
            (_armedPlays ??= [])[cardPlay] = Amount;
        }
        return Task.CompletedTask;
    }

    public override async Task AfterCardPlayed(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (_armedPlays is null || !_armedPlays.Remove(cardPlay, out int toConsume))
            return;

        await ConsumeAsync(choiceContext, toConsume);
    }

    public async Task ConsumeAsync(PlayerChoiceContext choiceContext, int? amountToConsume = null)
    {
        if (Amount <= 0)
            return;

        int consume = amountToConsume is { } specified ? Math.Min(Amount, specified) : Amount;
        if (consume <= 0)
            return;

        Flash();
        if (consume >= Amount)
        {
            await PowerCmd.Remove(this);
        }
        else
        {
            await PowerCmd.ModifyAmount(choiceContext, this, -consume, null, null);
        }

        if (Owner.Player is { } player && Owner.IsAlive && !CombatManager.Instance.IsOverOrEnding)
        {
            foreach (var listener in player.Relics.OfType<IGremlinWizConsumedListener>().ToList())
            {
                if (!Owner.IsAlive || CombatManager.Instance.IsOverOrEnding)
                    break;
                await listener.OnWizConsumedAsync(choiceContext);
            }
        }
    }
}

public sealed class WizardryPower : GremlinPower
{
    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Counter;

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromPower<WizPower>()
    ];

    public override async Task AfterPlayerTurnStart(PlayerChoiceContext choiceContext, Player player)
    {
        if (player != Owner.Player
            || Amount <= 0
            || !Owner.IsAlive
            || CombatManager.Instance.IsOverOrEnding)
        {
            return;
        }

        Flash();
        await PowerCmd.Apply<WizPower>(choiceContext, Owner, Amount, Owner, null);
    }
}
