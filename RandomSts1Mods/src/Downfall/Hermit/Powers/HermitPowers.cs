using Downfall.Awakened;
using StsCards = MegaCrit.Sts2.Core.Models.Cards;

namespace Downfall.Hermit.Powers;

public sealed class AdaptPower : HermitPower
{
    private const decimal BlockPerExhaust = 8m;

    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Counter;

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromKeyword(CardKeyword.Exhaust),
        HoverTipFactory.Static(StaticHoverTip.Block)
    ];

    public override async Task AfterPlayerTurnStart(PlayerChoiceContext choiceContext, Player player)
    {
        if (player != Owner.Player
            || !Owner.IsAlive
            || Amount <= 0
            || CombatManager.Instance.IsOverOrEnding)
        {
            return;
        }

        var hand = PileType.Hand.GetPile(player);
        if (hand.Cards.Count == 0)
            return;

        var prompt = new LocString("gameplay_ui", "DOWNFALL-ADAPT.selectionScreenPrompt");
        var prefs = new CardSelectorPrefs(prompt, 0, Math.Min(Amount, hand.Cards.Count));
        var chosen = (await CardSelectCmd.FromHand(choiceContext, player, prefs, null, this)).ToList();
        if (chosen.Count == 0)
            return;

        Flash();
        foreach (var card in chosen)
        {
            await CardCmd.Exhaust(choiceContext, card);
            await CreatureCmd.GainBlock(Owner, BlockPerExhaust, ValueProp.Unpowered, null);
        }
    }
}

public sealed class BigShotPower : HermitPower
{
    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Counter;

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HermitCard.DeadOnHoverTip,
        HoverTipFactory.FromPower<VigorPower>()
    ];

    public override async Task AfterCardPlayed(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (cardPlay.Card.Owner != Owner.Player
            || !Owner.IsAlive
            || Amount <= 0
            || CombatManager.Instance.IsOverOrEnding)
        {
            return;
        }

        int triggers = HermitCard.GetDeadOnTriggerCount(CombatState, cardPlay);
        if (triggers <= 0)
            return;

        Flash();
        await PowerCmd.Apply<VigorPower>(choiceContext, Owner, Amount * triggers, Owner, null);
    }
}

public sealed class BrawlPower : HermitPower
{
    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Counter;

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromPower<BruisePower>()
    ];

    public override async Task AfterSideTurnStart(
        CombatSide side,
        IReadOnlyList<Creature> participants,
        ICombatState combatState)
    {
        if (!participants.Contains(Owner) || !Owner.IsAlive || Amount <= 0 || CombatManager.Instance.IsOverOrEnding)
            return;

        Flash();
        await PowerCmd.Apply<BruisePower>(
            new ThrowingPlayerChoiceContext(),
            combatState.HittableEnemies,
            Amount,
            Owner,
            null);
    }
}

public sealed class BruisePower : HermitPower
{
    public override PowerType Type => PowerType.Debuff;
    public override PowerStackType StackType => PowerStackType.Counter;

    public override decimal ModifyDamageAdditive(
        Creature? target,
        decimal amount,
        ValueProp props,
        Creature? dealer,
        CardModel? cardSource,
        CardPlay? cardPlay)
    {
        if (target != Owner || !props.IsPoweredAttack() || Amount <= 0)
            return 0m;

        return Amount;
    }

    public override async Task AfterSideTurnEnd(PlayerChoiceContext choiceContext, CombatSide side, IEnumerable<Creature> participants)
    {
        if (side != Owner.Side
            && Owner.IsAlive
            && !Owner.HasPower<HorrorPower>()
            && !CombatManager.Instance.IsOverOrEnding)
        {
            await PowerCmd.Remove(this);
        }
    }
}

public sealed class CoalescencePower : HermitPower
{
    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Counter;

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromKeyword(CardKeyword.Retain)
    ];

    public override async Task BeforeFlush(PlayerChoiceContext choiceContext, Player player)
    {
        if (player != Owner.Player || Amount <= 0 || CombatManager.Instance.IsOverOrEnding)
            return;

        if (MegaCrit.Sts2.Core.Hooks.Hook.ShouldFlush(CombatState, player))
        {
            var retainable = PileType.Hand.GetPile(player).Cards.Where(c => !c.ShouldRetainThisTurn).ToList();
            if (retainable.Count > 0)
            {
                Flash();
                var prompt = new LocString("gameplay_ui", "DOWNFALL-COALESCENCE.selectionScreenPrompt");
                var prefs = new CardSelectorPrefs(prompt, 0, Math.Min(Amount, retainable.Count));
                var selected = await CardSelectCmd.FromHand(choiceContext, player, prefs, c => !c.ShouldRetainThisTurn, this);
                foreach (var card in selected)
                {
                    card.GiveSingleTurnRetain();
                }
            }
        }

        await PowerCmd.Remove(this);
    }

    public override async Task AfterSideTurnEnd(PlayerChoiceContext choiceContext, CombatSide side, IEnumerable<Creature> participants)
    {
        if (!participants.Contains(Owner))
            return;
        if (side == CombatSide.Player && Owner.IsAlive && !CombatManager.Instance.IsOverOrEnding)
        {
            await PowerCmd.Remove(this);
        }
    }
}

public sealed class ComboPower : HermitPower
{
    private int _returnsUsedThisTurn;

    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Counter;

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HermitCard.DeadOnHoverTip
    ];

    public override Task BeforeSideTurnStart(
        PlayerChoiceContext choiceContext,
        CombatSide side,
        IReadOnlyList<Creature> participants,
        ICombatState combatState)
    {
        if (side == Owner.Side)
        {
            _returnsUsedThisTurn = 0;
        }
        return Task.CompletedTask;
    }

    public override CardLocation ModifyCardPlayResultLocation(
        CardModel card,
        bool isAutoPlay,
        ResourceInfo resources,
        CardLocation location)
    {
        if (card is HermitCard { UsesDeadOn: true, IsDeadOnNow: true }
            && card.Owner == Owner.Player
            && location.pileType == PileType.Discard
            && _returnsUsedThisTurn < Amount
            && PileType.Hand.GetPile(card.Owner).Cards.Count < CardPile.MaxCardsInHand)
        {
            location.pileType = PileType.Hand;
            location.position = CardPilePosition.Top;
        }

        return location;
    }

    public override Task AfterModifyingCardPlayResultLocation(CardModel card, CardLocation location)
    {
        if (card.Owner == Owner.Player && location.pileType == PileType.Hand)
        {
            _returnsUsedThisTurn++;
            Flash();
        }
        return Task.CompletedTask;
    }
}

public sealed class ConcentratedPower : HermitPower
{
    private HashSet<CardPlay>? _consumingPlays;
    private HashSet<CardPlay> ConsumingPlays => _consumingPlays ??= [];

    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Single;

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HermitCard.DeadOnHoverTip
    ];

    protected override void DeepCloneFields()
    {
        base.DeepCloneFields();
        _consumingPlays = null;
    }

    public override Task BeforeCardPlayed(CardPlay cardPlay)
    {
        if (cardPlay.Card is HermitCard { UsesDeadOn: true }
            && cardPlay.Card.Owner == Owner.Player)
        {
            ConsumingPlays.Add(cardPlay);
        }
        return Task.CompletedTask;
    }

    public override async Task AfterCardPlayed(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (_consumingPlays is not null
            && _consumingPlays.Remove(cardPlay)
            && cardPlay.PlayIndex >= cardPlay.PlayCount - 1
            && !CombatManager.Instance.IsOverOrEnding)
        {
            Flash();
            await PowerCmd.Remove(this);
        }
    }

    public override async Task AfterSideTurnEnd(PlayerChoiceContext choiceContext, CombatSide side, IEnumerable<Creature> participants)
    {
        if (!participants.Contains(Owner))
            return;
        if (side == CombatSide.Player && Owner.IsAlive && !CombatManager.Instance.IsOverOrEnding)
        {
            await PowerCmd.Remove(this);
        }
    }
}

public sealed class DeterminationPower : HermitPower
{
    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Counter;

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromPower<StrengthPower>()
    ];

    public override async Task AfterPowerAmountChanged(
        PlayerChoiceContext choiceContext,
        PowerModel power,
        decimal amount,
        Creature? applier,
        CardModel? cardSource)
    {
        if (power.Owner != Owner
            || ReferenceEquals(power, this)
            || !Owner.IsAlive
            || Amount <= 0
            || amount == 0m
            || CombatManager.Instance.IsOverOrEnding)
        {
            return;
        }

        bool isDebuffApplied =
            (power.Type == PowerType.Debuff && amount > 0m)
            || (power.Type == PowerType.Buff && power.AllowNegative && amount < 0m);
        if (isDebuffApplied)
        {
            Flash();
            await PowerCmd.Apply<StrengthPower>(choiceContext, Owner, Amount, Owner, null);
        }
    }
}

public sealed class EternalPower : HermitPower
{
    private const int CardsPerTurn = 4;
    private int _discountedThisTurn;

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
            _discountedThisTurn = 0;
        }
        return Task.CompletedTask;
    }

    public override Task AfterCardDrawn(
        PlayerChoiceContext choiceContext,
        CardModel card,
        bool fromHandDraw)
    {
        if (!fromHandDraw
            || card.Owner != Owner.Player
            || Amount <= 0
            || _discountedThisTurn >= CardsPerTurn
            || card.Keywords.Contains(CardKeyword.Unplayable))
        {
            return Task.CompletedTask;
        }

        _discountedThisTurn++;
        if (!card.EnergyCost.CostsX && card.EnergyCost.GetWithModifiers(CostModifiers.All) > 0)
        {
            Flash();
            card.EnergyCost.AddThisTurn(-Amount, reduceOnly: true);
        }

        return Task.CompletedTask;
    }
}

public sealed class FatalDesirePower : HermitPower
{
    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Counter;

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromCard<StsCards.Injury>()
    ];

    public override decimal ModifyHandDraw(Player player, decimal count)
    {
        if (player != Owner.Player || Amount <= 0)
            return count;

        return count + 2m * Amount;
    }

    public override async Task AfterPlayerTurnStart(PlayerChoiceContext choiceContext, Player player)
    {
        if (player != Owner.Player
            || !Owner.IsAlive
            || Amount <= 0
            || CombatState is null
            || CombatManager.Instance.IsOverOrEnding)
        {
            return;
        }

        Flash();
        for (int i = 0; i < Amount; i++)
        {
            var injury = CombatState.CreateCard<StsCards.Injury>(player);
            await CardPileCmd.AddGeneratedCardToCombat(injury, PileType.Hand, player);
        }
    }
}

public sealed class HermitDrainedPower : HermitPower
{
    public override PowerType Type => PowerType.Debuff;
    public override PowerStackType StackType => PowerStackType.Counter;

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.ForEnergy(this)
    ];

    public override async Task AfterEnergyReset(Player player)
    {
        if (player == Owner.Player && Amount > 0 && Owner.IsAlive && !CombatManager.Instance.IsOverOrEnding)
        {
            int lost = Amount;
            var combatState = CombatState;
            Flash();
            await PlayerCmd.LoseEnergy(lost, player);
            await PowerCmd.Remove(this);
            await AwakenedSpellbook.NotifyEnergyDrainedAsync(player, combatState, new ThrowingPlayerChoiceContext(), lost);
        }
    }
}

public sealed class HermitDrawLessNextTurnPower : HermitPower
{
    protected override string IconKey => "draw_less_next_turn_power";

    public override PowerType Type => PowerType.Debuff;
    public override PowerStackType StackType => PowerStackType.Counter;

    public override decimal ModifyHandDraw(Player player, decimal count)
    {
        if (player != Owner.Player)
            return count;

        return count - Amount;
    }

    public override async Task AfterModifyingHandDraw()
    {
        Flash();
        await PowerCmd.Remove(this);
    }
}

public sealed class HighNoonPower : HermitPower
{
    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Counter;

    public override async Task AfterCardPlayed(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (cardPlay.Card.Owner != Owner.Player
            || !Owner.IsAlive
            || Amount <= 0
            || CombatManager.Instance.IsOverOrEnding)
        {
            return;
        }

        if (cardPlay.Card.Tags.Contains(CardTag.Strike) || cardPlay.Card.Tags.Contains(CardTag.Defend))
        {
            Flash();
            await CardPileCmd.Draw(choiceContext, Amount, Owner.Player);
        }
    }
}

public sealed class HorrorPower : HermitPower
{
    public override PowerType Type => PowerType.Debuff;
    public override PowerStackType StackType => PowerStackType.Counter;

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromPower<BruisePower>()
    ];

    public override async Task AfterSideTurnStart(
        CombatSide side,
        IReadOnlyList<Creature> participants,
        ICombatState combatState)
    {
        if (participants.Contains(Owner) && Owner.IsAlive && !CombatManager.Instance.IsOverOrEnding)
        {
            Flash();
            await PowerCmd.Decrement(this);
        }
    }
}

public sealed class MaintenanceStrikePower : HermitPower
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

public sealed class OverwhelmingPowerPower : HermitPower
{
    public override PowerType Type => PowerType.Debuff;
    public override PowerStackType StackType => PowerStackType.Counter;

    public override async Task BeforeSideTurnEnd(
        PlayerChoiceContext choiceContext,
        CombatSide side,
        IEnumerable<Creature> participants)
    {
        if (!participants.Contains(Owner)
            || !Owner.IsAlive
            || Amount <= 0
            || CombatManager.Instance.IsOverOrEnding)
        {
            return;
        }

        if (Owner.Player?.PlayerCombatState?.Energy == 0)
        {
            Flash();
            await CreatureCmd.Damage(
                choiceContext,
                Owner,
                Amount,
                ValueProp.Unblockable | ValueProp.Unpowered,
                dealer: null,
                cardSource: null,
                cardPlay: null);
        }
    }
}

public sealed class RuggedPower : HermitPower
{
    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Counter;

    public override decimal ModifyHpLostAfterOsty(
        Creature target,
        decimal amount,
        ValueProp props,
        Creature? dealer,
        CardModel? cardSource,
        DamagePreviewTiming timing)
    {
        if (!CombatManager.Instance.IsInProgress
            || target != Owner
            || dealer is null
            || !props.IsPoweredAttack()
            || amount <= 2m)
        {
            return amount;
        }

        return 2m;
    }

    public override async Task AfterModifyingHpLostAfterOsty()
    {
        Flash();
        await PowerCmd.Decrement(this);
    }
}

public sealed class ShadowCloakPower : HermitPower
{
    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Counter;

    public override async Task AfterCardDrawn(
        PlayerChoiceContext choiceContext,
        CardModel card,
        bool fromHandDraw)
    {
        await TryGainCurseBlockAsync(choiceContext, card);
    }

    public override async Task AfterCardExhausted(
        PlayerChoiceContext choiceContext,
        CardModel card,
        bool causedByEthereal)
    {
        await TryGainCurseBlockAsync(choiceContext, card);
    }

    private async Task TryGainCurseBlockAsync(PlayerChoiceContext choiceContext, CardModel card)
    {
        if (card.Owner != Owner.Player
            || card.Type != CardType.Curse
            || !Owner.IsAlive
            || Amount <= 0
            || CombatManager.Instance.IsOverOrEnding)
        {
            return;
        }

        Flash();
        await CreatureCmd.GainBlock(Owner, Amount, ValueProp.Unpowered, null);
    }
}

public sealed class SnipePower : HermitPower
{
    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Counter;

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HermitCard.DeadOnHoverTip
    ];

    internal void TriggerFlash() => Flash();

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

public sealed class TakeAimPower : HermitPower
{
    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Single;

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromPower<ConcentratedPower>()
    ];

    public override async Task AfterSideTurnStart(
        CombatSide side,
        IReadOnlyList<Creature> participants,
        ICombatState combatState)
    {
        if (participants.Contains(Owner)
            && Owner.IsAlive
            && !CombatManager.Instance.IsOverOrEnding
            && !Owner.HasPower<ConcentratedPower>())
        {
            Flash();
            await PowerCmd.Apply<ConcentratedPower>(
                new ThrowingPlayerChoiceContext(),
                Owner,
                1m,
                Owner,
                null);
        }
    }
}
