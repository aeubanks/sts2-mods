using BaseLib.Extensions;
using Downfall.Slimebound.Cards;

namespace Downfall.Slimebound.Powers;

public sealed class AcidTonguePower : SlimePower, IAcidTongueProvider
{
    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Counter;
    public int ExtraGoopAmount => Amount;

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        SlimeCard.GoopHoverTip
    ];

    public override Task AfterApplied(Creature? applier, CardModel? cardSource)
    {
        SlimeMechanics.RefreshOrbVisuals(Owner.Player);
        return Task.CompletedTask;
    }

    public override Task AfterPowerAmountChanged(
        PlayerChoiceContext choiceContext,
        PowerModel power,
        decimal amount,
        Creature? applier,
        CardModel? cardSource)
    {
        if (ReferenceEquals(power, this))
        {
            SlimeMechanics.RefreshOrbVisuals(Owner.Player);
        }
        return Task.CompletedTask;
    }

    public override Task AfterRemoved(Creature oldOwner)
    {
        SlimeMechanics.RefreshOrbVisuals(oldOwner.Player);
        return Task.CompletedTask;
    }
}

public sealed class BuffSecondarySlimeEffectsPower : SlimePower, IMinionMasterProvider
{
    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Counter;

    public int ExtraCommands => Math.Max(0, Amount);

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        SlimeCard.CommandHoverTip
    ];
}

public sealed class ComboAttackPower : SlimePower, IHasSecondAmount
{
    private int _remainingThisTurn;

    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Counter;

    public int RemainingThisTurn => _remainingThisTurn;

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        SlimeCard.CommandHoverTip
    ];

    public string GetSecondAmount() => _remainingThisTurn.ToString();

    protected override void DeepCloneFields()
    {
        base.DeepCloneFields();
        _remainingThisTurn = 0;
    }

    public override Task AfterPowerAmountChanged(
        PlayerChoiceContext choiceContext,
        PowerModel power,
        decimal amount,
        Creature? applier,
        CardModel? cardSource)
    {
        if (ReferenceEquals(power, this) && amount > 0m)
        {
            _remainingThisTurn += (int)amount;
            this.InvokeSecondAmountChanged();
        }
        return Task.CompletedTask;
    }

    public override Task BeforeSideTurnStart(
        PlayerChoiceContext choiceContext,
        CombatSide side,
        IReadOnlyList<Creature> participants,
        ICombatState combatState)
    {
        if (side == Owner.Side)
        {
            _remainingThisTurn = Amount;
            this.InvokeSecondAmountChanged();
        }
        return Task.CompletedTask;
    }

    public override async Task AfterCardPlayed(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (_remainingThisTurn <= 0
            || cardPlay.Card.Owner?.Creature != Owner
            || !Owner.IsAlive
            || CombatManager.Instance.IsOverOrEnding
            || Owner.Player is not { } player)
        {
            return;
        }

        if (cardPlay.Card.TargetType is not (TargetType.AnyEnemy or TargetType.AllEnemies or TargetType.RandomEnemy))
            return;

        if (SlimeMechanics.GetLeadingSlime(player) is null)
            return;

        _remainingThisTurn--;
        this.InvokeSecondAmountChanged();
        Flash();
        await SlimeMechanics.CommandAsync(choiceContext, player, count: 1, applyMinionMaster: false);
    }
}

public sealed class CommandOnPlayPower : SlimePower
{
    private CardModel? _skipCardSource;

    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Counter;

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        SlimeCard.CommandHoverTip
    ];

    protected override void DeepCloneFields()
    {
        base.DeepCloneFields();
        _skipCardSource = null;
    }

    public override Task AfterApplied(Creature? applier, CardModel? cardSource)
    {
        if (cardSource is not null)
        {
            _skipCardSource = cardSource;
        }
        return Task.CompletedTask;
    }

    public override async Task AfterCardPlayed(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (ReferenceEquals(cardPlay.Card, _skipCardSource))
        {
            _skipCardSource = null;
            return;
        }

        if (Amount <= 0
            || cardPlay.Card.Owner?.Creature != Owner
            || !Owner.IsAlive
            || CombatManager.Instance.IsOverOrEnding
            || Owner.Player is not { } player)
        {
            return;
        }

        Flash();
        await PowerCmd.Decrement(this);
        if (Owner.IsAlive && !CombatManager.Instance.IsOverOrEnding)
        {
            await SlimeMechanics.CommandAsync(choiceContext, player);
        }
    }

    public override async Task AfterSideTurnEnd(
        PlayerChoiceContext choiceContext,
        CombatSide side,
        IEnumerable<Creature> participants)
    {
        if (!participants.Contains(Owner))
            return;
        if (side == Owner.Side && Amount > 0)
        {
            await PowerCmd.Remove(this);
        }
    }
}

public sealed class DuplicatedFormEnergyPower : SlimePower
{
    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Counter;

    public override async Task AfterEnergyReset(Player player)
    {
        if (player != Owner.Player
            || Amount <= 0
            || !Owner.IsAlive
            || CombatManager.Instance.IsOverOrEnding)
        {
            return;
        }

        Flash();
        await PlayerCmd.GainEnergy(Amount, player);
    }
}

public sealed class DuplicatedFormPower : SlimePower, IHasSecondAmount
{
    private int _remainingThisTurn;

    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Counter;

    public int RemainingThisTurn => _remainingThisTurn;

    public string GetSecondAmount() => _remainingThisTurn.ToString();

    protected override void DeepCloneFields()
    {
        base.DeepCloneFields();
        _remainingThisTurn = 0;
    }

    public override Task AfterPowerAmountChanged(
        PlayerChoiceContext choiceContext,
        PowerModel power,
        decimal amount,
        Creature? applier,
        CardModel? cardSource)
    {
        if (ReferenceEquals(power, this))
        {
            if (amount > 0m)
                _remainingThisTurn += (int)amount;
            else if (amount < 0m)
                _remainingThisTurn = Math.Min(_remainingThisTurn, Math.Max(0, Amount));
            this.InvokeSecondAmountChanged();
        }
        return Task.CompletedTask;
    }

    public override Task BeforeSideTurnStart(
        PlayerChoiceContext choiceContext,
        CombatSide side,
        IReadOnlyList<Creature> participants,
        ICombatState combatState)
    {
        if (side == Owner.Side)
        {
            _remainingThisTurn = Amount;
            this.InvokeSecondAmountChanged();
        }
        return Task.CompletedTask;
    }

    public override int ModifyCardPlayCount(CardModel card, Creature? target, int playCount)
    {
        if (_remainingThisTurn <= 0
            || card.Owner?.Creature != Owner
            || card.TargetType is not (TargetType.AnyEnemy or TargetType.AllEnemies or TargetType.RandomEnemy))
        {
            return playCount;
        }

        return playCount + 1;
    }

    public override Task AfterModifyingCardPlayCount(CardModel card)
    {
        if (_remainingThisTurn > 0)
        {
            _remainingThisTurn--;
            this.InvokeSecondAmountChanged();
            Flash();
        }
        return Task.CompletedTask;
    }
}

public sealed class GluttonyPower : SlimePower, IGoopConsumedListener, IHasSecondAmount
{
    private int _remainingThisTurn;

    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Counter;

    public int RemainingThisTurn => _remainingThisTurn;

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        SlimeCard.ConsumeHoverTip,
        HoverTipFactory.FromCard<Lick>()
    ];

    public string GetSecondAmount() => _remainingThisTurn.ToString();

    protected override void DeepCloneFields()
    {
        base.DeepCloneFields();
        _remainingThisTurn = 0;
    }

    public override Task AfterPowerAmountChanged(
        PlayerChoiceContext choiceContext,
        PowerModel power,
        decimal amount,
        Creature? applier,
        CardModel? cardSource)
    {
        if (ReferenceEquals(power, this) && amount > 0m)
        {
            _remainingThisTurn += (int)amount;
            this.InvokeSecondAmountChanged();
        }
        return Task.CompletedTask;
    }

    public override Task BeforeSideTurnStart(
        PlayerChoiceContext choiceContext,
        CombatSide side,
        IReadOnlyList<Creature> participants,
        ICombatState combatState)
    {
        if (side == Owner.Side)
        {
            _remainingThisTurn = Amount;
            this.InvokeSecondAmountChanged();
        }
        return Task.CompletedTask;
    }

    public async Task OnGoopConsumedAsync(PlayerChoiceContext choiceContext, Creature target, int consumedAmount)
    {
        if (_remainingThisTurn <= 0
            || !Owner.IsAlive
            || CombatManager.Instance.IsOverOrEnding
            || Owner.Player is not { } player
            || Owner.CombatState is not { } combatState)
        {
            return;
        }

        _remainingThisTurn--;
        this.InvokeSecondAmountChanged();
        Flash();

        var lick = combatState.CreateCard<Lick>(player);
        await CardPileCmd.AddGeneratedCardToCombat(lick, PileType.Hand, player);
    }
}

public sealed class GoopArmorPower : SlimePower, IGoopConsumedListener
{
    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Counter;

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        SlimeCard.ConsumeHoverTip,
        HoverTipFactory.Static(StaticHoverTip.Block)
    ];

    public async Task OnGoopConsumedAsync(PlayerChoiceContext choiceContext, Creature target, int consumedAmount)
    {
        if (!Owner.IsAlive || CombatManager.Instance.IsOverOrEnding || Amount <= 0)
            return;

        Flash();
        await CreatureCmd.GainBlock(Owner, Amount, ValueProp.Unpowered, null);
    }
}

public sealed class GoopPerTurnPower : SlimePower
{
    public override PowerType Type => PowerType.Debuff;
    public override PowerStackType StackType => PowerStackType.Counter;

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        SlimeCard.GoopHoverTip
    ];

    public override async Task BeforeSideTurnStart(
        PlayerChoiceContext choiceContext,
        CombatSide side,
        IReadOnlyList<Creature> participants,
        ICombatState combatState)
    {
        if (side != Owner.Side
            || Amount <= 0
            || !Owner.IsAlive
            || CombatManager.Instance.IsOverOrEnding)
        {
            return;
        }

        var applier = Applier?.Player ?? combatState.Players.FirstOrDefault(p => p.Creature.IsAlive);
        if (applier is null)
            return;

        Flash();
        await SlimeMechanics.ApplyGoopAsync(choiceContext, Owner, applier, Amount, null);
    }
}

public sealed class LoseSlimesPower : SlimePower
{
    public override PowerType Type => PowerType.Debuff;
    public override PowerStackType StackType => PowerStackType.Counter;

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        SlimeCard.AbsorbHoverTip
    ];

    public override async Task BeforeSideTurnStart(
        PlayerChoiceContext choiceContext,
        CombatSide side,
        IReadOnlyList<Creature> participants,
        ICombatState combatState)
    {
        if (side != Owner.Side
            || Amount <= 0
            || !Owner.IsAlive
            || CombatManager.Instance.IsOverOrEnding
            || Owner.Player is not { } player)
        {
            return;
        }

        Flash();
        if (Amount <= 1)
        {
            await PowerCmd.Remove(this);
            if (Owner.IsAlive && !CombatManager.Instance.IsOverOrEnding)
            {
                await SlimeMechanics.AbsorbAllSlimesAsync(choiceContext, player);
            }
        }
        else
        {
            await PowerCmd.Decrement(this);
        }
    }
}

public sealed class NextTurnGainStrengthPower : SlimePower
{
    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Counter;

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromPower<StrengthPower>()
    ];

    public override async Task BeforeSideTurnStart(
        PlayerChoiceContext choiceContext,
        CombatSide side,
        IReadOnlyList<Creature> participants,
        ICombatState combatState)
    {
        if (side != Owner.Side
            || Amount <= 0
            || !Owner.IsAlive
            || CombatManager.Instance.IsOverOrEnding)
        {
            return;
        }

        int gain = Amount;
        Flash();
        await PowerCmd.Remove(this);
        if (Owner.IsAlive && !CombatManager.Instance.IsOverOrEnding)
        {
            await PowerCmd.Apply<StrengthPower>(choiceContext, Owner, gain, Owner, null);
        }
    }
}

public sealed class PotencyPower : SlimePower
{
    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Counter;
    public override bool AllowNegative => true;

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new IntVar("SecondaryBonus", 1m)
    ];

    public override Task AfterApplied(Creature? applier, CardModel? cardSource)
    {
        SyncSecondaryBonus();
        SlimeMechanics.RefreshOrbVisuals(Owner.Player);
        return Task.CompletedTask;
    }

    public override Task AfterPowerAmountChanged(
        PlayerChoiceContext choiceContext,
        PowerModel power,
        decimal amount,
        Creature? applier,
        CardModel? cardSource)
    {
        if (ReferenceEquals(power, this))
        {
            SyncSecondaryBonus();
            SlimeMechanics.RefreshOrbVisuals(Owner.Player);
        }
        return Task.CompletedTask;
    }

    public override Task AfterRemoved(Creature oldOwner)
    {
        SlimeMechanics.RefreshOrbVisuals(oldOwner.Player);
        return Task.CompletedTask;
    }

    private void SyncSecondaryBonus()
    {
        DynamicVars["SecondaryBonus"].BaseValue = (int)Math.Ceiling(Amount / 2.0);
    }
}

public sealed class PreparingCrushPlusPower : SlimePower
{
    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Counter;

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromCard<SlimeCrush>(upgrade: true)
    ];

    public override async Task AfterSideTurnStart(
        CombatSide side,
        IReadOnlyList<Creature> participants,
        ICombatState combatState)
    {
        if (!participants.Contains(Owner))
            return;
        if (side != Owner.Side
            || Amount <= 0
            || !Owner.IsAlive
            || CombatManager.Instance.IsOverOrEnding
            || Owner.Player is not { } player)
        {
            return;
        }

        int count = Amount;
        Flash();
        await PowerCmd.Remove(this);
        for (int i = 0; i < count; i++)
        {
            if (!Owner.IsAlive || CombatManager.Instance.IsOverOrEnding)
                break;

            var crush = combatState.CreateCard<SlimeCrush>(player);
            CardCmd.Upgrade(crush);
            await CardPileCmd.AddGeneratedCardToCombat(crush, PileType.Hand, player);
        }
    }
}

public sealed class PreparingCrushPower : SlimePower
{
    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Counter;

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromCard<SlimeCrush>()
    ];

    public override async Task AfterSideTurnStart(
        CombatSide side,
        IReadOnlyList<Creature> participants,
        ICombatState combatState)
    {
        if (!participants.Contains(Owner))
            return;
        if (side != Owner.Side
            || Amount <= 0
            || !Owner.IsAlive
            || CombatManager.Instance.IsOverOrEnding
            || Owner.Player is not { } player)
        {
            return;
        }

        int count = Amount;
        Flash();
        await PowerCmd.Remove(this);
        for (int i = 0; i < count; i++)
        {
            if (!Owner.IsAlive || CombatManager.Instance.IsOverOrEnding)
                break;

            var crush = combatState.CreateCard<SlimeCrush>(player);
            await CardPileCmd.AddGeneratedCardToCombat(crush, PileType.Hand, player);
        }
    }
}

public sealed class PreventSlimeDecayPower : SlimePower, IPreventGoopDecay
{
    public override PowerType Type => PowerType.Debuff;
    public override PowerStackType StackType => PowerStackType.Counter;

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        SlimeCard.GoopHoverTip
    ];

    public async Task ConsumePreventionAsync()
    {
        if (Amount <= 0)
            return;

        Flash();
        await PowerCmd.Decrement(this);
    }
}

public sealed class PreventTackleDamagePower : SlimePower, ITackleSelfDamagePrevention
{
    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Counter;

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        SlimeCard.TackleHoverTip
    ];

    public async Task<bool> TryPreventTackleSelfDamageAsync()
    {
        if (Amount <= 0 || !Owner.IsAlive || CombatManager.Instance.IsOverOrEnding)
            return false;

        Flash();
        await PowerCmd.Decrement(this);
        return true;
    }
}

public sealed class RecyclingPower : SlimePower
{
    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Counter;

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromCard<Lick>()
    ];

    public override async Task BeforeSideTurnStart(
        PlayerChoiceContext choiceContext,
        CombatSide side,
        IReadOnlyList<Creature> participants,
        ICombatState combatState)
    {
        if (side != Owner.Side
            || Amount <= 0
            || !Owner.IsAlive
            || CombatManager.Instance.IsOverOrEnding
            || Owner.Player is not { } player)
        {
            return;
        }

        Flash();
        await SlimeMechanics.ExhumeLicksAsync(choiceContext, player, Amount);
    }
}

public sealed class SlimeSacrificePower : SlimePower
{
    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Counter;

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        SlimeCard.AbsorbHoverTip
    ];

    public override decimal ModifyHpLostAfterOstyLate(
        Creature target,
        decimal amount,
        ValueProp props,
        Creature? dealer,
        CardModel? cardSource,
        DamagePreviewTiming timing)
    {
        if (target != Owner
            || Amount <= 0
            || amount <= 0m
            || !CombatManager.Instance.IsInProgress
            || !props.IsPoweredAttack()
            || dealer is null
            || dealer.Side == Owner.Side
            || Owner.Player is not { } player
            || SlimeMechanics.GetLeadingSlime(player) is null)
        {
            return amount;
        }

        return 0m;
    }

    public override async Task AfterModifyingHpLostAfterOsty()
    {
        if (Amount <= 0 || !Owner.IsAlive || CombatManager.Instance.IsOverOrEnding || Owner.Player is not { } player)
            return;

        Flash();
        await PowerCmd.Decrement(this);
        if (Owner.IsAlive && !CombatManager.Instance.IsOverOrEnding)
        {
            await SlimeMechanics.AbsorbLeadingSlimeAsync(new ThrowingPlayerChoiceContext(), player);
        }
    }
}

/// <summary>
/// Temporary Thorns lasting until the end of the opposing side's turn.
/// Used by Slime Spikes and Protector (Spiky) Slime.
/// </summary>
public sealed class SlimeTempThornsPower : SlimePower
{
    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Counter;

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromPower<ThornsPower>()
    ];

    public override async Task AfterPowerAmountChanged(
        PlayerChoiceContext choiceContext,
        PowerModel power,
        decimal amount,
        Creature? applier,
        CardModel? cardSource)
    {
        if (ReferenceEquals(power, this) && amount > 0m)
        {
            await PowerCmd.Apply<ThornsPower>(choiceContext, Owner, amount, applier, cardSource, silent: true);
        }
    }

    public override async Task AfterSideTurnEnd(
        PlayerChoiceContext choiceContext,
        CombatSide side,
        IEnumerable<Creature> participants)
    {
        if (side == Owner.Side || !Owner.IsAlive || CombatManager.Instance.IsOverOrEnding)
            return;

        int toRemove = Amount;
        Flash();
        await PowerCmd.Remove(this);
        var thorns = Owner.GetPower<ThornsPower>();
        if (thorns is not null && toRemove > 0)
        {
            int remove = Math.Min(thorns.Amount, toRemove);
            if (remove > 0)
            {
                await PowerCmd.ModifyAmount(choiceContext, thorns, -remove, Owner, null);
            }
        }
    }
}

/// <summary>
/// Goop debuff: next powered player Attack deals +Amount bonus damage, triggers Consume/Goop listeners,
/// and removes Goop (unless DontRemoveOnce or PreventSlimeDecayPower is active).
/// </summary>
public sealed class SlimedPower : SlimePower
{
    public override PowerType Type => PowerType.Debuff;
    public override PowerStackType StackType => PowerStackType.Counter;

    internal bool DontRemoveOnce { get; set; }

    protected override void DeepCloneFields()
    {
        base.DeepCloneFields();
        DontRemoveOnce = false;
    }

    public override decimal ModifyDamageAdditive(
        Creature? target,
        decimal amount,
        ValueProp props,
        Creature? dealer,
        CardModel? cardSource,
        CardPlay? cardPlay)
    {
        if (target == Owner && props.IsPoweredAttack() && dealer is { IsPlayer: true })
            return Amount;

        return 0m;
    }

    public override async Task AfterDamageGiven(
        PlayerChoiceContext choiceContext,
        Creature? dealer,
        DamageResult result,
        ValueProp props,
        Creature target,
        CardModel? cardSource)
    {
        if (target != Owner
            || !props.IsPoweredAttack()
            || dealer is not { IsPlayer: true }
            || dealer.Player is not { } player
            || Amount <= 0)
        {
            return;
        }

        int consumed = Amount;

        // Resolve Goop removal BEFORE notifying listeners to prevent re-entrant double-consume.
        if (Owner.IsAlive && !CombatManager.Instance.IsOverOrEnding)
        {
            if (DontRemoveOnce)
            {
                DontRemoveOnce = false;
            }
            else if (Owner.Powers.OfType<IPreventGoopDecay>().FirstOrDefault() is { } preventer)
            {
                await preventer.ConsumePreventionAsync();
            }
            else
            {
                await PowerCmd.Remove(this);
            }
        }

        // AfterDamageGiven runs even on lethal hits (unlike AfterDamageReceived which StS 2 skips on kills).
        foreach (var listener in player.Relics.OfType<IGoopConsumedListener>().ToList())
        {
            if (!dealer.IsAlive)
                break;
            await listener.OnGoopConsumedAsync(choiceContext, target, consumed);
        }

        foreach (var listener in player.Creature.Powers.OfType<IGoopConsumedListener>().ToList())
        {
            if (!dealer.IsAlive || CombatManager.Instance.IsOverOrEnding)
                break;
            await listener.OnGoopConsumedAsync(choiceContext, target, consumed);
        }
    }
}

public sealed class SlimedThornsPower : SlimePower
{
    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Counter;

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        SlimeCard.GoopHoverTip
    ];

    public override async Task BeforeDamageReceived(
        PlayerChoiceContext choiceContext,
        Creature target,
        decimal amount,
        ValueProp props,
        Creature? dealer,
        CardModel? cardSource)
    {
        if (target != Owner
            || dealer is null
            || dealer == Owner
            || !dealer.IsAlive
            || !props.IsPoweredAttack()
            || Owner.Player is not { } player
            || CombatManager.Instance.IsOverOrEnding)
        {
            return;
        }

        Flash();
        await SlimeMechanics.ApplyGoopAsync(choiceContext, dealer, player, Amount, null);
    }

    public override async Task BeforeSideTurnStart(
        PlayerChoiceContext choiceContext,
        CombatSide side,
        IReadOnlyList<Creature> participants,
        ICombatState combatState)
    {
        if (side == Owner.Side && Owner.IsAlive && !CombatManager.Instance.IsOverOrEnding)
        {
            await PowerCmd.Remove(this);
        }
    }
}

public sealed class TackleBuffPower : SlimePower
{
    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Counter;

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        SlimeCard.TackleHoverTip
    ];

    public override decimal ModifyDamageAdditive(
        Creature? target,
        decimal amount,
        ValueProp props,
        Creature? dealer,
        CardModel? cardSource,
        CardPlay? cardPlay)
    {
        if (dealer == Owner && props.IsPoweredAttack() && cardSource is SlimeCard { IsTackle: true })
            return Amount;

        return 0m;
    }
}

public sealed class TackleModifyDamagePower : SlimePower, ITackleSelfDamageModifier
{
    public override PowerType Type => PowerType.Debuff;
    public override PowerStackType StackType => PowerStackType.Counter;

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        SlimeCard.TackleHoverTip
    ];

    public int ModifyTackleSelfDamage(int currentDamage) => currentDamage + Amount;
}
