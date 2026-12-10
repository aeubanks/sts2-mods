using Downfall.Core;
using Downfall.Hexaghost.Cards;
using Downfall.Hexaghost.Orbs;
using Downfall.Hexaghost.Powers;
using MegaCrit.Sts2.Core.Saves.Runs;

namespace Downfall.Hexaghost.Relics;

/// <summary>
/// Tricky's Bolster-Rod (BolsterEngine): The first time you play a Power each combat,
/// gain 4 Block and 1 Strength.
/// </summary>
public sealed class BolsterEngine : HexaRelic
{
    private bool _triggeredThisCombat;

    public override RelicRarity Rarity => RelicRarity.Common;

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new BlockVar(4m, ValueProp.Unpowered),
        new PowerVar<StrengthPower>(1m)
    ];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.Static(StaticHoverTip.Block),
        HoverTipFactory.FromPower<StrengthPower>()
    ];

    public override Task BeforeCombatStart()
    {
        _triggeredThisCombat = false;
        return Task.CompletedTask;
    }

    public override Task AfterCombatEnd(CombatRoom room)
    {
        _triggeredThisCombat = false;
        return Task.CompletedTask;
    }

    public override async Task AfterCardPlayed(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (_triggeredThisCombat
            || cardPlay.Card.Owner != Owner
            || cardPlay.Card.Type != CardType.Power
            || !Owner.Creature.IsAlive
            || CombatManager.Instance.IsOverOrEnding)
        {
            return;
        }

        _triggeredThisCombat = true;
        Flash();
        await CreatureCmd.GainBlock(Owner.Creature, DynamicVars.Block.BaseValue, ValueProp.Unpowered, null);
        if (Owner.Creature.IsAlive && !CombatManager.Instance.IsOverOrEnding)
        {
            await PowerCmd.Apply<StrengthPower>(
                choiceContext,
                Owner.Creature,
                DynamicVars[nameof(StrengthPower)].BaseValue,
                Owner.Creature,
                null);
        }
    }
}

/// <summary>
/// Red Candle (CandleOfCauterizing): Whenever you apply Soulburn, apply 2 additional Soulburn.
/// </summary>
public sealed class CandleOfCauterizing : HexaRelic, ISoulburnBonusProvider
{
    public const int BonusAmount = 2;

    public override RelicRarity Rarity => RelicRarity.Rare;

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new PowerVar<SoulburnPower>(BonusAmount)
    ];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HexaCard.SoulburnHoverTip
    ];

    public int GetSoulburnBonus(Player player) => player == Owner ? BonusAmount : 0;

    public void NotifySoulburnBonusTriggered(Player player)
    {
        if (player == Owner)
            Flash();
    }
}

/// <summary>
/// Jar of TOBSCo (InflammatoryLetter): Start each combat with 1 Intensity.
/// </summary>
public sealed class InflammatoryLetter : HexaRelic
{
    public override RelicRarity Rarity => RelicRarity.Common;

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new PowerVar<EnhancePower>(1m)
    ];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HexaCard.IntensityHoverTip
    ];

    public override async Task BeforeSideTurnStart(
        PlayerChoiceContext choiceContext,
        CombatSide side,
        IReadOnlyList<Creature> participants,
        ICombatState combatState)
    {
        if (side != Owner.Creature.Side
            || !participants.Contains(Owner.Creature)
            || combatState.RoundNumber != 1
            || !Owner.Creature.IsAlive
            || CombatManager.Instance.IsOverOrEnding)
        {
            return;
        }

        Flash();
        await PowerCmd.Apply<EnhancePower>(
            choiceContext,
            Owner.Creature,
            DynamicVars[nameof(EnhancePower)].BaseValue,
            Owner.Creature,
            null);
    }
}

/// <summary>
/// Olexa's Shield (JarOfFuel): Powers are counted towards the progression
/// of Searing and Crushing Ghostflames.
/// </summary>
public sealed class JarOfFuel : HexaRelic, IGhostflamePowerTriggerProvider
{
    public override RelicRarity Rarity => RelicRarity.Uncommon;

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HexaCard.GhostflameHoverTip
    ];

    public bool AllowsPowerTrigger(Player player) => player == Owner;

    public void NotifyPowerTrigger(Player player)
    {
        if (player == Owner)
            Flash();
    }
}

/// <summary>
/// Sneaky Teakwood Match (MatchstickCase): The first time you Ignite each turn,
/// you can choose whether to Advance or Retract.
/// </summary>
public sealed class MatchstickCase : HexaRelic, IGhostflameIgniteListener
{
    private bool _triggeredThisTurn;
    private int _cardPlayDepth;
    private bool _pendingChoice;

    public override RelicRarity Rarity => RelicRarity.Rare;

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HexaCard.IgniteHoverTip,
        HexaCard.AdvanceHoverTip,
        HexaCard.RetractHoverTip
    ];

    public override Task BeforeCombatStart()
    {
        _triggeredThisTurn = false;
        _cardPlayDepth = 0;
        _pendingChoice = false;
        return Task.CompletedTask;
    }

    public override Task BeforeSideTurnStart(
        PlayerChoiceContext choiceContext,
        CombatSide side,
        IReadOnlyList<Creature> participants,
        ICombatState combatState)
    {
        if (side == Owner.Creature.Side && participants.Contains(Owner.Creature))
        {
            _triggeredThisTurn = false;
            _pendingChoice = false;
        }
        return Task.CompletedTask;
    }

    public override Task AfterCombatEnd(CombatRoom room)
    {
        _triggeredThisTurn = false;
        _cardPlayDepth = 0;
        _pendingChoice = false;
        return Task.CompletedTask;
    }

    public override Task BeforeCardPlayed(CardPlay cardPlay)
    {
        if (cardPlay.Card.Owner == Owner)
            _cardPlayDepth++;
        return Task.CompletedTask;
    }

    public override async Task AfterCardPlayed(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (cardPlay.Card.Owner != Owner)
            return;

        _cardPlayDepth = Math.Max(0, _cardPlayDepth - 1);
        if (_cardPlayDepth == 0 && _pendingChoice)
        {
            _pendingChoice = false;
            if (Owner.Creature.IsAlive && !CombatManager.Instance.IsOverOrEnding)
                await HexaMechanics.ChooseMoveGhostflameAsync(choiceContext, Owner);
        }
    }

    public async Task OnGhostflameIgnitedAsync(
        PlayerChoiceContext choiceContext,
        Player player,
        GhostflameOrb ghostflame,
        int ignitedCount)
    {
        if (player != Owner
            || _triggeredThisTurn
            || !Owner.Creature.IsAlive
            || CombatManager.Instance.IsOverOrEnding)
        {
            return;
        }

        _triggeredThisTurn = true;
        Flash();

        // Defer until the current card play resolves (matches DownfallSTS addToBot ordering so the played card finishes first).
        if (_cardPlayDepth > 0)
        {
            _pendingChoice = true;
            return;
        }

        await HexaMechanics.ChooseMoveGhostflameAsync(choiceContext, Owner);
    }
}

/// <summary>
/// Recycler (RecyclingMachine): The first time a non-Status, non-Curse Ethereal card is Exhausted
/// each combat, add a copy to your Hand that costs 0 until played.
/// </summary>
public sealed class RecyclingMachine : HexaRelic
{
    private bool _triggeredThisCombat;
    private CardModel? _pendingEndTurnCopy;

    public override RelicRarity Rarity => RelicRarity.Uncommon;

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromKeyword(CardKeyword.Ethereal),
        HoverTipFactory.FromKeyword(CardKeyword.Exhaust)
    ];

    public override Task BeforeCombatStart()
    {
        _triggeredThisCombat = false;
        _pendingEndTurnCopy = null;
        return Task.CompletedTask;
    }

    public override Task AfterCombatEnd(CombatRoom room)
    {
        _triggeredThisCombat = false;
        _pendingEndTurnCopy = null;
        return Task.CompletedTask;
    }

    public override async Task AfterCardExhausted(
        PlayerChoiceContext choiceContext,
        CardModel card,
        bool causedByEthereal)
    {
        if (_triggeredThisCombat
            || card.Owner != Owner
            || !card.Keywords.Contains(CardKeyword.Ethereal)
            || card.Type is CardType.Status or CardType.Curse
            || !Owner.Creature.IsAlive
            || CombatManager.Instance.IsOverOrEnding)
        {
            return;
        }

        _triggeredThisCombat = true;
        Flash();

        var copy = card.CreateClone();
        if (!copy.EnergyCost.CostsX)
            copy.EnergyCost.SetUntilPlayed(0);

        // During DoTurnEnd Ethereal exhausts, defer until AfterSideTurnEnd so Hand Flush doesn't immediately discard the recycled card.
        if (causedByEthereal)
        {
            _pendingEndTurnCopy = copy;
            return;
        }

        await CardPileCmd.AddGeneratedCardToCombat(copy, PileType.Hand, Owner);
    }

    public override async Task AfterSideTurnEnd(
        PlayerChoiceContext choiceContext,
        CombatSide side,
        IEnumerable<Creature> participants)
    {
        if (side != CombatSide.Player
            || !participants.Contains(Owner.Creature)
            || _pendingEndTurnCopy is null)
        {
            return;
        }

        var copy = _pendingEndTurnCopy;
        _pendingEndTurnCopy = null;
        if (Owner.Creature.IsAlive && !CombatManager.Instance.IsOverOrEnding)
            await CardPileCmd.AddGeneratedCardToCombat(copy, PileType.Hand, Owner);
    }
}

/// <summary>
/// Six-Point Brand (Sixitude): Whenever you play 6 non-0-cost cards,
/// gain an Echo of a basic Strike. It costs 0.
/// </summary>
public sealed class Sixitude : HexaRelic
{
    public const int CardThreshold = 6;

    private int _counter;

    public override RelicRarity Rarity => RelicRarity.Rare;
    public override bool ShowCounter => true;
    public override int DisplayAmount => _counter;

    [SavedProperty]
    public int CardCounter
    {
        get => _counter;
        set
        {
            AssertMutable();
            _counter = Math.Max(0, value);
            InvokeDisplayAmountChanged();
        }
    }

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new IntVar("Count", CardThreshold)
    ];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        DownfallEcho.EchoHoverTip,
        HoverTipFactory.FromCard<HexaStrike>()
    ];

    public override async Task AfterCardPlayed(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (cardPlay.Card.Owner != Owner
            || Owner.Creature.CombatState is not { } combatState
            || !Owner.Creature.IsAlive
            || CombatManager.Instance.IsOverOrEnding)
        {
            return;
        }

        if (cardPlay.IsAutoPlay || cardPlay.Resources.EnergySpent <= 0)
            return;

        CardCounter++;
        if (CardCounter < CardThreshold)
            return;

        CardCounter = 0;
        Flash();

        CardModel basicStrikeCanonical = Owner.Character.CardPool.AllCards
            .FirstOrDefault(c => c.Rarity == CardRarity.Basic && c.Tags.Contains(CardTag.Strike))
            ?? ModelDb.Card<HexaStrike>();

        var baseStrike = combatState.CreateCard(basicStrikeCanonical, Owner);
        var echo = DownfallEcho.MakeEcho(baseStrike);
        if (echo is not null)
        {
            echo.EnergyCost.SetThisCombat(0);
            await CardPileCmd.AddGeneratedCardToCombat(echo, PileType.Hand, Owner);
        }
    }
}

/// <summary>
/// Soul Stone (SoulConsumer): Whenever you Exhaust 4 cards, Ignite the current Ghostflame.
/// </summary>
public sealed class SoulConsumer : HexaRelic
{
    public const int ExhaustThreshold = 4;

    private bool _inCombat;
    private int _exhaustCounter;

    public override RelicRarity Rarity => RelicRarity.Rare;
    public override bool ShowCounter => _inCombat;
    public override int DisplayAmount => _exhaustCounter;

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new IntVar("Count", ExhaustThreshold)
    ];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromKeyword(CardKeyword.Exhaust),
        HexaCard.IgniteHoverTip,
        HexaCard.GhostflameHoverTip
    ];

    public override Task BeforeCombatStart()
    {
        _inCombat = true;
        _exhaustCounter = 0;
        InvokeDisplayAmountChanged();
        return Task.CompletedTask;
    }

    public override Task AfterCombatEnd(CombatRoom room)
    {
        _inCombat = false;
        _exhaustCounter = 0;
        InvokeDisplayAmountChanged();
        return Task.CompletedTask;
    }

    public override async Task AfterCardExhausted(
        PlayerChoiceContext choiceContext,
        CardModel card,
        bool causedByEthereal)
    {
        if (card.Owner != Owner
            || !Owner.Creature.IsAlive
            || CombatManager.Instance.IsOverOrEnding)
        {
            return;
        }

        _inCombat = true;
        _exhaustCounter++;
        if (_exhaustCounter < ExhaustThreshold)
        {
            InvokeDisplayAmountChanged();
            return;
        }

        _exhaustCounter = 0;
        InvokeDisplayAmountChanged();
        Flash();
        await HexaMechanics.IgniteActiveAsync(choiceContext, Owner, extinguishFirstIfIgnited: true);
    }
}

/// <summary>
/// Soul of Chaos (SoulOfChaos): At the start of your turn, move to a random Ghostflame
/// and randomize it. At the end of your turn, play the top card of your draw pile.
/// </summary>
public sealed class SoulOfChaos : HexaRelic
{
    public override RelicRarity Rarity => RelicRarity.Shop;

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HexaCard.GhostflameHoverTip
    ];

    public override async Task AfterPlayerTurnStart(PlayerChoiceContext choiceContext, Player player)
    {
        if (player != Owner
            || !Owner.Creature.IsAlive
            || CombatManager.Instance.IsOverOrEnding)
        {
            return;
        }

        await HexaMechanics.EnsureWheelInitializedAsync(choiceContext, Owner);
        if (HexaMechanics.GetGhostflames(Owner).Count == 0
            || !Owner.Creature.IsAlive
            || CombatManager.Instance.IsOverOrEnding)
        {
            return;
        }

        Flash();
        await HexaMechanics.SwitchToRandomOtherGhostflameAsync(choiceContext, Owner);
        if (Owner.Creature.IsAlive && !CombatManager.Instance.IsOverOrEnding)
            HexaMechanics.RandomizeActiveGhostflame(Owner);
    }

    public override async Task BeforeSideTurnEnd(
        PlayerChoiceContext choiceContext,
        CombatSide side,
        IEnumerable<Creature> participants)
    {
        if (side != CombatSide.Player
            || !participants.Contains(Owner.Creature)
            || !Owner.Creature.IsAlive
            || CombatManager.Instance.IsOverOrEnding)
        {
            return;
        }

        Flash();
        await CardPileCmd.AutoPlayFromDrawPile(choiceContext, Owner, 1, CardPilePosition.Top, forceExhaust: false);
    }
}

public abstract class SpiritBrandBase : HexaRelic, IGhostflameIgniteListener
{
    public const int BlockAmount = 4;

    public override RelicRarity Rarity => RelicRarity.Starter;

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HexaCard.IgniteHoverTip,
        HoverTipFactory.Static(StaticHoverTip.Block)
    ];

    public override async Task BeforeSideTurnStart(
        PlayerChoiceContext choiceContext,
        CombatSide side,
        IReadOnlyList<Creature> participants,
        ICombatState combatState)
    {
        if (side != Owner.Creature.Side
            || !participants.Contains(Owner.Creature)
            || !Owner.Creature.IsAlive
            || CombatManager.Instance.IsOverOrEnding)
        {
            return;
        }

        if (combatState.RoundNumber == 1)
            await HexaMechanics.EnsureWheelInitializedAsync(choiceContext, Owner);

        OnPlayerTurnStartReset();
    }

    protected virtual void OnPlayerTurnStartReset() { }

    public abstract Task OnGhostflameIgnitedAsync(
        PlayerChoiceContext choiceContext,
        Player player,
        GhostflameOrb ghostflame,
        int ignitedCount);
}

/// <summary>
/// Starter relic: The first time you Ignite a Ghostflame each turn, gain 4 Block.
/// Upgrades via Touch of Orobas into Mark of the Ether (UnbrokenSoul).
/// </summary>
public sealed class SpiritBrand : SpiritBrandBase
{
    private bool _triggeredThisTurn;

    public override RelicModel? GetUpgradeReplacement() => ModelDb.Relic<UnbrokenSoul>();

    protected override void OnPlayerTurnStartReset()
    {
        _triggeredThisTurn = false;
    }

    public override Task AfterCombatEnd(MegaCrit.Sts2.Core.Rooms.CombatRoom room)
    {
        _triggeredThisTurn = false;
        return Task.CompletedTask;
    }

    public override async Task OnGhostflameIgnitedAsync(
        PlayerChoiceContext choiceContext,
        Player player,
        GhostflameOrb ghostflame,
        int ignitedCount)
    {
        if (player != Owner || _triggeredThisTurn || !Owner.Creature.IsAlive || CombatManager.Instance.IsOverOrEnding)
            return;

        _triggeredThisTurn = true;
        Flash();
        await CreatureCmd.GainBlock(Owner.Creature, BlockAmount, ValueProp.Unpowered, null);
    }
}

/// <summary>
/// Orobas upgrade of Spirit Brand ("Mark of the Ether"):
/// Whenever you Ignite a Ghostflame, gain 4 Block.
/// </summary>
public sealed class UnbrokenSoul : SpiritBrandBase
{
    public override async Task OnGhostflameIgnitedAsync(
        PlayerChoiceContext choiceContext,
        Player player,
        GhostflameOrb ghostflame,
        int ignitedCount)
    {
        if (player != Owner || !Owner.Creature.IsAlive || CombatManager.Instance.IsOverOrEnding)
            return;

        Flash();
        await CreatureCmd.GainBlock(Owner.Creature, BlockAmount, ValueProp.Unpowered, null);
    }
}
