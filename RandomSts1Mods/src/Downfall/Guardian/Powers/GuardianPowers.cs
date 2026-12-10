namespace Downfall.Guardian.Powers;

public sealed class AutomayhemPower : GuardianPower
{
    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Counter;

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        GuardianCard.AccelerateHoverTip,
        GuardianCard.StasisHoverTip
    ];

    public override async Task AfterAutoPrePlayPhaseEntered(PlayerChoiceContext choiceContext, Player player)
    {
        if (Amount <= 0
            || player.Creature != Owner
            || !Owner.IsAlive
            || CombatManager.Instance.IsOverOrEnding
            || GuardianMechanics.GetStasisOrbs(player).Count == 0)
        {
            return;
        }

        Flash();
        await GuardianMechanics.AccelerateAsync(choiceContext, player, Amount);
    }
}

public sealed class BlockOnCardUsePower : GuardianPower
{
    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Counter;

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.Static(StaticHoverTip.Block)
    ];

    public override async Task AfterCardPlayed(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (Amount <= 0
            || cardPlay.Card.Owner?.Creature != Owner
            || !Owner.IsAlive
            || CombatManager.Instance.IsOverOrEnding)
        {
            return;
        }

        Flash();
        await CreatureCmd.GainBlock(Owner, Amount, ValueProp.Unpowered, cardPlay);
    }

    public override async Task AfterSideTurnEnd(
        PlayerChoiceContext choiceContext,
        CombatSide side,
        IEnumerable<Creature> participants)
    {
        if (!participants.Contains(Owner))
            return;
        if (side == Owner.Side && Amount > 0 && Owner.IsAlive && !CombatManager.Instance.IsOverOrEnding)
        {
            await PowerCmd.Remove(this);
        }
    }
}

public sealed class BracePerTurnPower : GuardianPower
{
    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Counter;

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        GuardianCard.BraceHoverTip
    ];

    public override async Task AfterAutoPrePlayPhaseEntered(PlayerChoiceContext choiceContext, Player player)
    {
        if (Amount <= 0
            || player.Creature != Owner
            || !Owner.IsAlive
            || CombatManager.Instance.IsOverOrEnding)
        {
            return;
        }

        Flash();
        await GuardianMechanics.BraceAsync(choiceContext, player, Amount);
    }
}

public sealed class ClonePower : GuardianPower
{
    private CardModel? _skipCardSource;

    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Counter;

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        GuardianCard.StasisHoverTip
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

    public override async Task AfterCardChangedPiles(CardModel card, PileType oldPileType, AbstractModel? clonedBy)
    {
        if (oldPileType != PileType.Play)
            return;

        if (ReferenceEquals(card, _skipCardSource))
        {
            _skipCardSource = null;
            return;
        }

        if (Amount <= 0
            || card.Owner?.Creature != Owner
            || card.Type is not (CardType.Attack or CardType.Skill)
            || card is GuardianCard { IsSelfStasis: true }
            || card.Pile?.Type != PileType.Discard
            || !Owner.IsAlive
            || CombatManager.Instance.IsOverOrEnding
            || Owner.Player is not { } player
            || !GuardianMechanics.CanPlaceInStasis(player))
        {
            return;
        }

        Flash();
        await PowerCmd.Decrement(this);
        if (Owner.IsAlive && !CombatManager.Instance.IsOverOrEnding)
        {
            await GuardianMechanics.PlaceInStasisAsync(new ThrowingPlayerChoiceContext(), player, card, isSelfStasis: true);
        }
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
            _skipCardSource = null;
            if (Amount > 0 && Owner.IsAlive && !CombatManager.Instance.IsOverOrEnding)
            {
                await PowerCmd.Remove(this);
            }
        }
    }
}

public sealed class ConstructModePower : GuardianPower
{
    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Counter;

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromPower<BufferPower>(),
        HoverTipFactory.FromPower<StrengthPower>()
    ];

    public override async Task BeforeSideTurnStart(
        PlayerChoiceContext choiceContext,
        CombatSide side,
        IReadOnlyList<Creature> participants,
        ICombatState combatState)
    {
        if (side != Owner.Side
            || !participants.Contains(Owner)
            || Amount <= 0
            || !Owner.IsAlive
            || CombatManager.Instance.IsOverOrEnding
            || Owner.GetPowerAmount<BufferPower>() < Amount)
        {
            return;
        }

        Flash();
        await PowerCmd.Apply<StrengthPower>(choiceContext, Owner, Amount, Owner, null);
    }
}

public sealed class ConstructPower : GuardianPower
{
    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Counter;

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromPower<ArtifactPower>()
    ];

    public override async Task BeforeSideTurnStart(
        PlayerChoiceContext choiceContext,
        CombatSide side,
        IReadOnlyList<Creature> participants,
        ICombatState combatState)
    {
        if (side != Owner.Side
            || !participants.Contains(Owner)
            || Amount <= 0
            || !Owner.IsAlive
            || CombatManager.Instance.IsOverOrEnding
            || Owner.HasPower<ArtifactPower>())
        {
            return;
        }

        Flash();
        await PowerCmd.Apply<ArtifactPower>(choiceContext, Owner, Amount, Owner, null);
    }
}

public sealed class DefensiveModePower : GuardianPower
{
    public const int ThornsGrant = 3;

    private int _appliedPlayerRound = -1;

    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Counter;

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromPower<ThornsPower>(),
        HoverTipFactory.Static(StaticHoverTip.Block)
    ];

    protected override void DeepCloneFields()
    {
        base.DeepCloneFields();
        _appliedPlayerRound = -1;
    }

    public override bool ShouldClearBlock(Creature creature) => creature != Owner;

    public override Task AfterPreventingBlockClear(AbstractModel preventer, Creature creature)
    {
        if (ReferenceEquals(this, preventer))
            Flash();
        return Task.CompletedTask;
    }

    public override async Task AfterApplied(Creature? applier, CardModel? cardSource)
    {
        if (Owner.CombatState?.CurrentSide == CombatSide.Player)
            _appliedPlayerRound = Owner.CombatState.RoundNumber;
        else
            _appliedPlayerRound = -1;

        GuardianMechanics.SwapGuardianSprite(Owner, defensive: true);

        if (Owner.IsAlive && !CombatManager.Instance.IsOverOrEnding)
        {
            await PowerCmd.Apply<ThornsPower>(new ThrowingPlayerChoiceContext(), Owner, ThornsGrant, Owner, null, silent: true);
        }
    }

    public override async Task AfterSideTurnStart(
        CombatSide side,
        IReadOnlyList<Creature> participants,
        ICombatState combatState)
    {
        if (!participants.Contains(Owner) || side != Owner.Side || Amount <= 0)
            return;

        if (_appliedPlayerRound == combatState.RoundNumber)
            return;

        await PowerCmd.Decrement(this);
    }

    public override async Task AfterRemoved(Creature oldOwner)
    {
        GuardianMechanics.SwapGuardianSprite(oldOwner, defensive: false);

        if (oldOwner.IsAlive && !CombatManager.Instance.IsOverOrEnding)
        {
            var thorns = oldOwner.GetPower<ThornsPower>();
            if (thorns is not null)
            {
                int remove = Math.Min(thorns.Amount, ThornsGrant);
                if (remove > 0)
                {
                    await PowerCmd.ModifyAmount(new ThrowingPlayerChoiceContext(), thorns, -remove, oldOwner, null);
                }
            }
        }
    }
}

public sealed class EvasiveProtocolPower : GuardianPower, IModeShiftTriggerListener
{
    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Counter;

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        GuardianCard.DefensiveModeHoverTip
    ];

    public async Task OnModeShiftTriggeredAsync(PlayerChoiceContext choiceContext, Player player)
    {
        if (Amount <= 0
            || player.Creature != Owner
            || !Owner.IsAlive
            || CombatManager.Instance.IsOverOrEnding)
        {
            return;
        }

        Flash();
        await GuardianMechanics.ReduceDebuffsAsync(choiceContext, Owner, Amount, null);
    }
}

public sealed class ExhaustStatusesPower : GuardianPower
{
    private int _usedThisTurn;

    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Counter;

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromKeyword(CardKeyword.Exhaust)
    ];

    protected override void DeepCloneFields()
    {
        base.DeepCloneFields();
        _usedThisTurn = 0;
    }

    public override Task BeforeSideTurnStart(
        PlayerChoiceContext choiceContext,
        CombatSide side,
        IReadOnlyList<Creature> participants,
        ICombatState combatState)
    {
        if (side == Owner.Side && participants.Contains(Owner))
            _usedThisTurn = 0;
        return Task.CompletedTask;
    }

    public override async Task AfterCardDrawn(PlayerChoiceContext choiceContext, CardModel card, bool fromHandDraw)
    {
        if (Amount <= 0
            || _usedThisTurn >= Amount
            || card.Owner?.Creature != Owner
            || card.Type is not (CardType.Status or CardType.Curse)
            || card.Pile?.Type != PileType.Hand
            || !Owner.IsAlive
            || CombatManager.Instance.IsOverOrEnding
            || Owner.Player is not { } player)
        {
            return;
        }

        _usedThisTurn++;
        Flash();
        await CardCmd.Exhaust(choiceContext, card);
        if (Owner.IsAlive && !CombatManager.Instance.IsOverOrEnding)
        {
            await CardPileCmd.Draw(choiceContext, 1, player);
        }
    }
}

public sealed class FloatingOrbsPower : GuardianPower
{
    private Dictionary<CardPlay, int> _capturedAmount = [];

    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Counter;

    protected override void DeepCloneFields()
    {
        base.DeepCloneFields();
        _capturedAmount = [];
    }

    public override Task BeforeCardPlayed(CardPlay cardPlay)
    {
        if (Amount > 0 && cardPlay.Card.Owner?.Creature == Owner)
        {
            _capturedAmount[cardPlay] = Amount;
        }
        return Task.CompletedTask;
    }

    public override async Task AfterCardPlayed(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (!_capturedAmount.Remove(cardPlay, out int damage)
            || damage <= 0
            || cardPlay.Card.Owner?.Creature != Owner
            || cardPlay.Card.EnergyCost.CostsX
            || cardPlay.Resources.EnergyValue != 0
            || !Owner.IsAlive
            || CombatManager.Instance.IsOverOrEnding
            || CombatState is null)
        {
            return;
        }

        var enemies = CombatState.HittableEnemies;
        if (enemies.Count == 0)
            return;

        var target = Owner.Player?.RunState.Rng.CombatTargets.NextItem(enemies) ?? enemies[0];
        Flash();
        await CreatureCmd.Damage(
            choiceContext,
            target,
            damage,
            ValueProp.Unpowered,
            dealer: Owner,
            cardSource: null,
            cardPlay: null);
    }
}

public sealed class FuturePlansPower : GuardianPower
{
    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Counter;

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        GuardianCard.StasisHoverTip
    ];

    public override async Task BeforeFlush(PlayerChoiceContext choiceContext, Player player)
    {
        if (Amount <= 0
            || player.Creature != Owner
            || !Owner.IsAlive
            || CombatManager.Instance.IsOverOrEnding
            || !GuardianMechanics.CanPlaceInStasis(player))
        {
            return;
        }

        var hand = PileType.Hand.GetPile(player);
        if (hand.Cards.Count == 0 || player.PlayerCombatState is not { } pcs)
            return;

        int openSlots = Math.Max(0, pcs.OrbQueue.Capacity - GuardianMechanics.GetStasisOrbs(player).Count);
        int maxSelectable = Math.Min(Math.Min(Amount, hand.Cards.Count), openSlots);
        if (maxSelectable <= 0)
            return;
        var prompt = new LocString("cards", "DOWNFALL-FUTURE_PLANS.selectionScreenPrompt");
        var prefs = new CardSelectorPrefs(prompt, 0, maxSelectable);
        var selected = (await CardSelectCmd.FromHand(choiceContext, player, prefs, null, this)).ToList();
        if (selected.Count == 0)
            return;

        Flash();
        foreach (var card in selected)
        {
            if (!Owner.IsAlive || CombatManager.Instance.IsOverOrEnding || !GuardianMechanics.CanPlaceInStasis(player))
                break;

            await GuardianMechanics.PlaceInStasisAsync(choiceContext, player, card);
        }
    }
}

public sealed class GemFinderPower : GuardianPower
{
    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Counter;

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        GuardianCard.GemHoverTip
    ];

    public override Task AfterCombatVictory(CombatRoom room)
    {
        if (Amount <= 0 || Owner.Player is not { } player)
            return Task.CompletedTask;

        Flash();
        for (int i = 0; i < Amount; i++)
        {
            room.AddExtraReward(player, GuardianGems.CreateGemCardReward(player, choiceCount: 1));
        }

        return Task.CompletedTask;
    }
}

public sealed class GuardianStunnedPower : GuardianPower
{
    public override PowerType Type => PowerType.Debuff;
    public override PowerStackType StackType => PowerStackType.Counter;

    public override bool ShouldDraw(Player player, bool fromHandDraw) =>
        !(fromHandDraw && Amount > 0 && player.Creature == Owner);

    public override async Task AfterAutoPrePlayPhaseEntered(PlayerChoiceContext choiceContext, Player player)
    {
        if (Amount <= 0
            || player.Creature != Owner
            || !Owner.IsAlive
            || !Owner.Powers.Contains(this)
            || CombatManager.Instance.IsOverOrEnding)
        {
            return;
        }

        Flash();
        await PowerCmd.Decrement(this);
        if (Owner.IsAlive && !CombatManager.Instance.IsOverOrEnding)
        {
            PlayerCmd.EndTurn(player, canBackOut: false);
        }
    }
}

public sealed class ModeShiftPower : GuardianPower
{
    public const int StartingThreshold = 20;
    public const int ThresholdIncreasePerActivation = 10;
    public const int MaxThreshold = 50;
    public const int BlockOnTrigger = 16;

    private int _activations;
    private int _pendingReduction;
    private bool _isReducing;

    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Counter;

    public int Activations => _activations;

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        GuardianCard.DefensiveModeHoverTip,
        HoverTipFactory.Static(StaticHoverTip.Block)
    ];

    protected override void DeepCloneFields()
    {
        base.DeepCloneFields();
        _activations = 0;
        _pendingReduction = 0;
        _isReducing = false;
    }

    public override async Task AfterDamageReceived(
        PlayerChoiceContext choiceContext,
        Creature target,
        DamageResult result,
        ValueProp props,
        Creature? dealer,
        CardModel? cardSource)
    {
        if (target != Owner
            || result.UnblockedDamage <= 0
            || !Owner.IsAlive
            || CombatManager.Instance.IsOverOrEnding)
        {
            return;
        }

        await ReduceAsync(choiceContext, result.UnblockedDamage);
    }

    internal async Task ReduceAsync(PlayerChoiceContext choiceContext, int reduction)
    {
        if (reduction <= 0
            || !Owner.IsAlive
            || CombatManager.Instance.IsOverOrEnding
            || Owner.Player is not { } player)
        {
            return;
        }

        _pendingReduction += reduction;
        if (_isReducing)
            return;

        _isReducing = true;
        try
        {
            int safety = 0;
            while (_pendingReduction > 0 && safety++ < 10 && Owner.IsAlive && !CombatManager.Instance.IsOverOrEnding)
            {
                int apply = _pendingReduction;
                _pendingReduction = 0;

                Flash();

                int triggers = 0;
                int nextAmount = Amount - apply;
                while (nextAmount <= 0 && triggers < 10)
                {
                    triggers++;
                    _activations++;
                    int nextThreshold = Math.Min(StartingThreshold + (_activations * ThresholdIncreasePerActivation), MaxThreshold);
                    nextAmount += nextThreshold;
                }

                nextAmount = Math.Max(1, nextAmount);
                int delta = nextAmount - Amount;
                if (delta != 0)
                {
                    await PowerCmd.ModifyAmount(choiceContext, this, delta, Owner, null);
                }

                for (int i = 0; i < triggers; i++)
                {
                    if (!Owner.IsAlive || CombatManager.Instance.IsOverOrEnding)
                        break;

                    int turns = Owner.CombatState?.CurrentSide == CombatSide.Player ? 1 : 2;
                    await GuardianMechanics.EnterDefensiveModeAsync(
                        choiceContext,
                        player,
                        turns,
                        baseBlock: BlockOnTrigger,
                        triggerModeShiftListeners: true);
                }
            }
        }
        finally
        {
            _isReducing = false;
            _pendingReduction = 0;
        }
    }
}

public sealed class NextTurnTempStrengthPower : GuardianPower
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
            || !participants.Contains(Owner)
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
            await PowerCmd.Apply<FlexPotionPower>(choiceContext, Owner, gain, Owner, null);
        }
    }
}

public sealed class RevengePower : GuardianPower, IModeShiftTriggerListener
{
    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Counter;

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        GuardianCard.DefensiveModeHoverTip,
        HoverTipFactory.FromPower<StrengthPower>()
    ];

    public async Task OnModeShiftTriggeredAsync(PlayerChoiceContext choiceContext, Player player)
    {
        if (Amount <= 0
            || player.Creature != Owner
            || !Owner.IsAlive
            || CombatManager.Instance.IsOverOrEnding)
        {
            return;
        }

        Flash();
        await PowerCmd.Apply<StrengthPower>(choiceContext, Owner, Amount, Owner, null);
    }
}

public sealed class SpikerProtocolPower : GuardianPower, IModeShiftTriggerListener
{
    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Counter;

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        GuardianCard.DefensiveModeHoverTip,
        HoverTipFactory.FromPower<ThornsPower>()
    ];

    public async Task OnModeShiftTriggeredAsync(PlayerChoiceContext choiceContext, Player player)
    {
        if (Amount <= 0
            || player.Creature != Owner
            || !Owner.IsAlive
            || CombatManager.Instance.IsOverOrEnding)
        {
            return;
        }

        Flash();
        await PowerCmd.Apply<ThornsPower>(choiceContext, Owner, Amount, Owner, null);
    }
}

public sealed class StasisEnginePower : GuardianPower
{
    private int _zeroCostPlayedThisTurn;
    private bool _triggeredThisTurn;
    private Dictionary<CardPlay, int> _capturedAmount = [];

    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Counter;

    protected override void DeepCloneFields()
    {
        base.DeepCloneFields();
        _zeroCostPlayedThisTurn = 0;
        _triggeredThisTurn = false;
        _capturedAmount = [];
    }

    public override Task BeforeSideTurnStart(
        PlayerChoiceContext choiceContext,
        CombatSide side,
        IReadOnlyList<Creature> participants,
        ICombatState combatState)
    {
        if (side == Owner.Side && participants.Contains(Owner))
        {
            _zeroCostPlayedThisTurn = 0;
            _triggeredThisTurn = false;
            _capturedAmount.Clear();
        }
        return Task.CompletedTask;
    }

    public override Task BeforeCardPlayed(CardPlay cardPlay)
    {
        if (Amount > 0 && cardPlay.Card.Owner?.Creature == Owner)
        {
            _capturedAmount[cardPlay] = Amount;
        }
        return Task.CompletedTask;
    }

    public override async Task AfterCardPlayed(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (!_capturedAmount.Remove(cardPlay, out int bonus)
            || bonus <= 0
            || _triggeredThisTurn
            || cardPlay.Card.Owner?.Creature != Owner
            || cardPlay.Card.EnergyCost.CostsX
            || cardPlay.Resources.EnergyValue != 0
            || !Owner.IsAlive
            || CombatManager.Instance.IsOverOrEnding
            || Owner.Player is not { } player)
        {
            return;
        }

        _zeroCostPlayedThisTurn++;
        if (_zeroCostPlayedThisTurn >= 3)
        {
            _triggeredThisTurn = true;
            _zeroCostPlayedThisTurn = 0;
            Flash();
            await PlayerCmd.GainEnergy(bonus, player);
            if (Owner.IsAlive && !CombatManager.Instance.IsOverOrEnding)
            {
                await CardPileCmd.Draw(choiceContext, bonus, player);
            }
        }
    }
}
