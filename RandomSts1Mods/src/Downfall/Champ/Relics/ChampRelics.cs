using Downfall.Champ.Cards;
using Downfall.Champ.Powers;
using Downfall.Core;
using MegaCrit.Sts2.Core.Saves.Runs;

namespace Downfall.Champ.Relics;

public sealed class Barbells : ChampRelic
{
    public const int RequiredUpgradableCount = 10;

    public override RelicRarity Rarity => RelicRarity.Shop;
    public override bool ShowCounter => true;

    public override int DisplayAmount =>
        IsMutable && Owner is not null
            ? Owner.Deck.Cards.Count(c => c.IsUpgradable)
            : 0;

    public override Task AfterObtained()
    {
        InvokeDisplayAmountChanged();
        return Task.CompletedTask;
    }

    public override Task AfterCardChangedPiles(CardModel card, PileType oldPileType, AbstractModel? source)
    {
        if (card.Owner == Owner && (oldPileType == PileType.Deck || card.Pile?.Type == PileType.Deck))
        {
            InvokeDisplayAmountChanged();
        }
        return Task.CompletedTask;
    }

    public override Task AfterRoomEntered(AbstractRoom room)
    {
        InvokeDisplayAmountChanged();
        if (room is not RestSiteRoom)
            return Task.CompletedTask;

        var upgradables = Owner.Deck.Cards.Where(c => c.IsUpgradable).ToList();
        if (upgradables.Count >= RequiredUpgradableCount)
        {
            var picked = Owner.RunState.Rng.Niche.NextItem(upgradables);
            if (picked is not null)
            {
                Flash();
                CardCmd.Upgrade(picked);
            }
        }

        InvokeDisplayAmountChanged();
        return Task.CompletedTask;
    }
}

public sealed class BerserkersGuideToSlaughter : ChampRelic
{
    public override RelicRarity Rarity => RelicRarity.Common;

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new PowerVar<VigorPower>(3m)
    ];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromPower<VigorPower>()
    ];

    public override async Task AfterSideTurnStart(
        CombatSide side,
        IReadOnlyList<Creature> participants,
        ICombatState combatState)
    {
        if (Owner is null || !participants.Contains(Owner.Creature))
            return;
        if (side != Owner.Creature.Side || !Owner.Creature.IsAlive || CombatManager.Instance.IsOverOrEnding)
            return;

        Flash();
        await PowerCmd.Apply<VigorPower>(
            new ThrowingPlayerChoiceContext(),
            Owner.Creature,
            DynamicVars[nameof(VigorPower)].BaseValue,
            Owner.Creature,
            null);
    }
}

public sealed class BlackKnightsHelmet : ChampRelic, IChampStanceChangedListener
{
    private bool _didDefensive;
    private bool _didBerserker;

    public override RelicRarity Rarity => RelicRarity.Event;

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        ChampCard.DefensiveHoverTip,
        ChampCard.BerserkerHoverTip,
        HoverTipFactory.FromPower<StrengthPower>(),
        HoverTipFactory.FromPower<DexterityPower>()
    ];

    protected override void DeepCloneFields()
    {
        base.DeepCloneFields();
        _didDefensive = false;
        _didBerserker = false;
    }

    public override Task BeforeCombatStart()
    {
        _didDefensive = false;
        _didBerserker = false;
        return Task.CompletedTask;
    }

    public override Task AfterCombatEnd(CombatRoom room)
    {
        _didDefensive = false;
        _didBerserker = false;
        return Task.CompletedTask;
    }

    public async Task OnStanceChangedAsync(
        PlayerChoiceContext choiceContext,
        ChampStanceKind previous,
        ChampStanceKind current)
    {
        if (!Owner.Creature.IsAlive || CombatManager.Instance.IsOverOrEnding)
            return;

        if (current == ChampStanceKind.Defensive && !_didDefensive)
        {
            _didDefensive = true;
            Flash();
            await PowerCmd.Apply<DexterityPower>(choiceContext, Owner.Creature, 2m, Owner.Creature, null);
            if (Owner.Creature.IsAlive && !CombatManager.Instance.IsOverOrEnding)
            {
                await PowerCmd.Apply<StrengthPower>(choiceContext, Owner.Creature, -1m, Owner.Creature, null);
            }
        }
        else if (current == ChampStanceKind.Berserker && !_didBerserker)
        {
            _didBerserker = true;
            Flash();
            await PowerCmd.Apply<StrengthPower>(choiceContext, Owner.Creature, 2m, Owner.Creature, null);
            if (Owner.Creature.IsAlive && !CombatManager.Instance.IsOverOrEnding)
            {
                await PowerCmd.Apply<DexterityPower>(choiceContext, Owner.Creature, -1m, Owner.Creature, null);
            }
        }
    }
}

public sealed class ChampStancesModRelic : ChampRelic
{
    public override RelicRarity Rarity => RelicRarity.Event;

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        ChampCard.BerserkerHoverTip,
        ChampCard.DefensiveHoverTip
    ];

    public override async Task BeforeSideTurnStart(
        PlayerChoiceContext choiceContext,
        CombatSide side,
        IReadOnlyList<Creature> participants,
        ICombatState combatState)
    {
        if (side != Owner.Creature.Side
            || combatState.RoundNumber != 1
            || !Owner.Creature.IsAlive
            || CombatManager.Instance.IsOverOrEnding
            || ChampStances.IsInStance(Owner.Creature))
        {
            return;
        }

        Flash();
        await ChampStances.EnterStanceNotInAsync(Owner, choiceContext);
    }
}

public sealed class ChampionCrown : ChampRelic
{
    private bool _triggeredThisCombat;

    public override RelicRarity Rarity => RelicRarity.Starter;

    public override RelicModel? GetUpgradeReplacement() => ModelDb.Relic<ChampionCrownUpgraded>();

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromCard<StanceDanceCrown>(),
        ChampCard.BerserkerHoverTip,
        ChampCard.DefensiveHoverTip
    ];

    protected override void DeepCloneFields()
    {
        base.DeepCloneFields();
        _triggeredThisCombat = false;
    }

    public override Task BeforeCombatStart()
    {
        _triggeredThisCombat = false;
        Status = RelicStatus.Normal;
        return Task.CompletedTask;
    }

    public override Task AfterCombatEnd(CombatRoom room)
    {
        _triggeredThisCombat = false;
        Status = RelicStatus.Normal;
        return Task.CompletedTask;
    }

    public override async Task AfterPlayerTurnStart(PlayerChoiceContext choiceContext, Player player)
    {
        if (_triggeredThisCombat
            || player != Owner
            || Owner.Creature.CombatState is not { RoundNumber: 1 } combatState
            || !Owner.Creature.IsAlive
            || CombatManager.Instance.IsOverOrEnding)
        {
            return;
        }

        _triggeredThisCombat = true;
        Status = RelicStatus.Disabled;
        Flash();

        var crown = combatState.CreateCard<StanceDanceCrown>(Owner);
        await CardPileCmd.AddGeneratedCardToCombat(crown, PileType.Hand, Owner);
    }
}

public sealed class ChampionCrownUpgraded : ChampRelic
{
    private bool _triggeredThisTurn;

    public override RelicRarity Rarity => RelicRarity.Starter;

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new CardsVar(2)
    ];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        ChampCard.FinisherHoverTip,
        ChampCard.BerserkerHoverTip,
        ChampCard.DefensiveHoverTip
    ];

    protected override void DeepCloneFields()
    {
        base.DeepCloneFields();
        _triggeredThisTurn = false;
    }

    public override async Task AfterObtained()
    {
        if (Owner.Relics.OfType<ChampionCrown>().FirstOrDefault() is { } oldCrown)
        {
            await RelicCmd.Remove(oldCrown);
        }

        _triggeredThisTurn = false;
        Status = RelicStatus.Normal;
    }

    public override Task BeforeCombatStart()
    {
        _triggeredThisTurn = false;
        Status = RelicStatus.Normal;
        return Task.CompletedTask;
    }

    public override Task BeforeSideTurnStart(
        PlayerChoiceContext choiceContext,
        CombatSide side,
        IReadOnlyList<Creature> participants,
        ICombatState combatState)
    {
        if (side == Owner.Creature.Side)
        {
            _triggeredThisTurn = false;
            Status = RelicStatus.Normal;
        }
        return Task.CompletedTask;
    }

    public override Task AfterCombatEnd(CombatRoom room)
    {
        _triggeredThisTurn = false;
        Status = RelicStatus.Normal;
        return Task.CompletedTask;
    }

    public override async Task AfterCardPlayed(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (_triggeredThisTurn
            || cardPlay.Card.Owner != Owner
            || cardPlay.Card is not ChampCard { IsFinisher: true }
            || !Owner.Creature.IsAlive
            || CombatManager.Instance.IsOverOrEnding)
        {
            return;
        }

        _triggeredThisTurn = true;
        Status = RelicStatus.Disabled;
        Flash();

        await CardPileCmd.Draw(choiceContext, DynamicVars.Cards.BaseValue, Owner);

        if (Owner.Creature.IsAlive && !CombatManager.Instance.IsOverOrEnding)
        {
            ChampStanceKind target = Owner.RunState.Rng.CombatCardGeneration.NextInt(2) == 0
                ? ChampStanceKind.Berserker
                : ChampStanceKind.Defensive;
            await ChampStances.EnterStanceAsync(Owner, target, choiceContext);
        }
    }
}

public sealed class DefensiveTrainingManual : ChampRelic
{
    public const decimal BonusBlock = 3m;

    public override RelicRarity Rarity => RelicRarity.Uncommon;

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new BlockVar(BonusBlock, ValueProp.Unpowered)
    ];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        ChampCard.DefensiveHoverTip,
        ChampCard.FinisherHoverTip,
        HoverTipFactory.Static(StaticHoverTip.Block)
    ];

    internal void FlashRelic() => Flash();
}

public sealed class DeflectingBracers : ChampRelic
{
    private int _blockBeforeClear;

    public override RelicRarity Rarity => RelicRarity.Rare;

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromPower<CounterPower>(),
        HoverTipFactory.Static(StaticHoverTip.Block)
    ];

    protected override void DeepCloneFields()
    {
        base.DeepCloneFields();
        _blockBeforeClear = 0;
    }

    public override Task BeforeCombatStart()
    {
        _blockBeforeClear = 0;
        return Task.CompletedTask;
    }

    public override Task AfterCombatEnd(CombatRoom room)
    {
        _blockBeforeClear = 0;
        return Task.CompletedTask;
    }

    public override Task BeforeSideTurnStart(
        PlayerChoiceContext choiceContext,
        CombatSide side,
        IReadOnlyList<Creature> participants,
        ICombatState combatState)
    {
        if (side == Owner.Creature.Side)
        {
            _blockBeforeClear = Owner.Creature.Block;
        }
        return Task.CompletedTask;
    }

    public override Task AfterSideTurnStart(
        CombatSide side,
        IReadOnlyList<Creature> participants,
        ICombatState combatState)
    {
        if (Owner is null || !participants.Contains(Owner.Creature))
            return Task.CompletedTask;
        if (side == Owner.Creature.Side)
        {
            _blockBeforeClear = 0;
        }
        return Task.CompletedTask;
    }

    public override async Task AfterBlockCleared(Creature creature)
    {
        if (creature != Owner.Creature
            || _blockBeforeClear <= 0
            || !Owner.Creature.IsAlive
            || CombatManager.Instance.IsOverOrEnding)
        {
            return;
        }

        int expired = Math.Max(0, _blockBeforeClear - creature.Block);
        _blockBeforeClear = 0;

        int counterGain = expired / 2;
        if (counterGain > 0)
        {
            Flash();
            await PowerCmd.Apply<CounterPower>(
                new ThrowingPlayerChoiceContext(),
                Owner.Creature,
                counterGain,
                Owner.Creature,
                null);
        }
    }
}

public sealed class DuelingGlove : ChampRelic
{
    public override RelicRarity Rarity => RelicRarity.Rare;

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromPower<VulnerablePower>()
    ];

    public override async Task AfterCardPlayed(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (cardPlay.Card.Owner != Owner
            || cardPlay.Card.Type != CardType.Attack
            || cardPlay.Card.TargetType != TargetType.AnyEnemy
            || cardPlay.Target is not { IsAlive: true } target
            || target.HasPower<VulnerablePower>()
            || !Owner.Creature.IsAlive
            || CombatManager.Instance.IsOverOrEnding)
        {
            return;
        }

        Flash();
        await PowerCmd.Apply<VulnerablePower>(choiceContext, target, 1m, Owner.Creature, null);
    }
}

public sealed class FightingForDummies : ChampRelic
{
    public override RelicRarity Rarity => RelicRarity.Shop;

    public override async Task AfterSideTurnEnd(
        PlayerChoiceContext choiceContext,
        CombatSide side,
        IEnumerable<Creature> participants)
    {
        if (Owner is null || !participants.Contains(Owner.Creature))
            return;
        if (side != Owner.Creature.Side
            || ChampStances.IsInStance(Owner.Creature)
            || !Owner.Creature.IsAlive
            || CombatManager.Instance.IsOverOrEnding)
        {
            return;
        }

        Flash();
        await PowerCmd.Apply<DrawCardsNextTurnPower>(choiceContext, Owner.Creature, 1m, Owner.Creature, null);
    }
}

public sealed class GladiatorsBookOfMartialProwess : ChampRelic, IChampStanceChangedListener
{
    private bool _enteredStance;
    private bool _playedCombo;
    private bool _playedFinisher;

    public override RelicRarity Rarity => RelicRarity.Rare;

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        ChampCard.ComboHoverTip,
        ChampCard.FinisherHoverTip,
        HoverTipFactory.FromPower<StrengthPower>(),
        HoverTipFactory.FromPower<DexterityPower>()
    ];

    protected override void DeepCloneFields()
    {
        base.DeepCloneFields();
        ResetFlags();
    }

    private void ResetFlags()
    {
        _enteredStance = false;
        _playedCombo = false;
        _playedFinisher = false;
    }

    public override Task BeforeCombatStart()
    {
        ResetFlags();
        return Task.CompletedTask;
    }

    public override Task AfterCombatEnd(CombatRoom room)
    {
        ResetFlags();
        return Task.CompletedTask;
    }

    public override Task AfterSideTurnEnd(
        PlayerChoiceContext choiceContext,
        CombatSide side,
        IEnumerable<Creature> participants)
    {
        if (Owner is null || !participants.Contains(Owner.Creature))
            return Task.CompletedTask;
        if (side == Owner.Creature.Side)
        {
            ResetFlags();
        }
        return Task.CompletedTask;
    }

    public async Task OnStanceChangedAsync(
        PlayerChoiceContext choiceContext,
        ChampStanceKind previous,
        ChampStanceKind current)
    {
        if (current != ChampStanceKind.None && previous != current)
        {
            _enteredStance = true;
            await TryTriggerAsync(choiceContext);
        }
    }

    public override async Task AfterCardPlayed(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (cardPlay.Card.Owner != Owner || cardPlay.Card is not ChampCard champCard)
            return;

        if (champCard.IsCombo)
            _playedCombo = true;
        if (champCard.IsFinisher)
            _playedFinisher = true;

        await TryTriggerAsync(choiceContext);
    }

    private async Task TryTriggerAsync(PlayerChoiceContext choiceContext)
    {
        if (!_enteredStance
            || !_playedCombo
            || !_playedFinisher
            || !Owner.Creature.IsAlive
            || CombatManager.Instance.IsOverOrEnding)
        {
            return;
        }

        ResetFlags();
        Flash();
        await PowerCmd.Apply<StrengthPower>(choiceContext, Owner.Creature, 1m, Owner.Creature, null);
        if (Owner.Creature.IsAlive && !CombatManager.Instance.IsOverOrEnding)
        {
            await PowerCmd.Apply<DexterityPower>(choiceContext, Owner.Creature, 1m, Owner.Creature, null);
        }
    }
}

public sealed class LiftRelic : ChampRelic
{
    public override RelicRarity Rarity => RelicRarity.Event;

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new PowerVar<StrengthPower>(1m)
    ];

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
        if (side != Owner.Creature.Side
            || combatState.RoundNumber != 1
            || !Owner.Creature.IsAlive
            || CombatManager.Instance.IsOverOrEnding)
        {
            return;
        }

        Flash();
        await PowerCmd.Apply<StrengthPower>(
            choiceContext,
            Owner.Creature,
            DynamicVars[nameof(StrengthPower)].BaseValue,
            Owner.Creature,
            null);
    }
}

public sealed class SignatureFinisher : ChampRelic
{
    private int _signatureDeckIndex = -1;
    private CardModel? _signatureDeckCard;

    public override RelicRarity Rarity => RelicRarity.Rare;
    public override bool HasUponPickupEffect => true;

    [SavedProperty]
    public int SignatureDeckIndex
    {
        get => _signatureDeckIndex;
        set
        {
            AssertMutable();
            _signatureDeckIndex = value;
            _signatureDeckCard = null;
        }
    }

    protected override IEnumerable<IHoverTip> ExtraHoverTips
    {
        get
        {
            yield return ChampCard.FinisherHoverTip;
            if (IsMutable && Owner is not null && ResolveSignatureDeckCard() is { } card)
            {
                yield return HoverTipFactory.FromCard(card);
            }
        }
    }

    private static bool IsEligibleCard(CardModel card) =>
        card is ChampCard { IsFinisher: true };

    private static int IndexOfCard(IReadOnlyList<CardModel> cards, CardModel target)
    {
        for (int i = 0; i < cards.Count; i++)
        {
            if (ReferenceEquals(cards[i], target))
                return i;
        }
        return -1;
    }

    protected override bool IsAllowedInternal(IRunState runState) =>
        runState.Players.Any(p => p.Deck.Cards.Any(IsEligibleCard));

    protected override void DeepCloneFields()
    {
        base.DeepCloneFields();
        _signatureDeckCard = null;
    }

    private CardModel? ResolveSignatureDeckCard()
    {
        if (_signatureDeckCard is not null && IndexOfCard(Owner.Deck.Cards, _signatureDeckCard) >= 0)
            return _signatureDeckCard;

        if (_signatureDeckIndex >= 0 && _signatureDeckIndex < Owner.Deck.Cards.Count)
        {
            _signatureDeckCard = Owner.Deck.Cards[_signatureDeckIndex];
            return _signatureDeckCard;
        }

        _signatureDeckCard = null;
        return null;
    }

    private void SyncSignatureAndStatus()
    {
        Status = ResolveSignatureDeckCard() is null ? RelicStatus.Disabled : RelicStatus.Normal;
    }

    internal bool IsSignatureCard(CardModel card)
    {
        var deckCard = ResolveSignatureDeckCard();
        if (deckCard is null)
            return false;

        return ReferenceEquals(card, deckCard) || ReferenceEquals(card.DeckVersion, deckCard);
    }

    internal void FlashRelic() => Flash();

    public override bool TryModifyEnergyCostInCombat(CardModel card, decimal originalCost, out decimal modifiedCost)
    {
        if (card.Owner == Owner && IsSignatureCard(card) && !card.EnergyCost.CostsX)
        {
            modifiedCost = 0m;
            return true;
        }

        modifiedCost = originalCost;
        return false;
    }

    public override async Task AfterObtained()
    {
        var candidates = Owner.Deck.Cards.Where(IsEligibleCard).ToList();
        if (candidates.Count == 0)
        {
            _signatureDeckCard = null;
            _signatureDeckIndex = -1;
            Status = RelicStatus.Disabled;
            return;
        }

        var prompt = new LocString("relics", "DOWNFALL-SIGNATURE_FINISHER.selectionScreenPrompt");
        var chosen = (await CardSelectCmd.FromSimpleGrid(
            new BlockingPlayerChoiceContext(),
            candidates,
            Owner,
            new CardSelectorPrefs(prompt, 1))).FirstOrDefault();

        if (chosen is null)
        {
            _signatureDeckCard = null;
            _signatureDeckIndex = -1;
            Status = RelicStatus.Disabled;
            return;
        }

        _signatureDeckCard = chosen;
        _signatureDeckIndex = IndexOfCard(Owner.Deck.Cards, chosen);
        Status = _signatureDeckIndex >= 0 ? RelicStatus.Normal : RelicStatus.Disabled;
    }

    public override Task AfterRoomEntered(AbstractRoom room)
    {
        SyncSignatureAndStatus();
        return Task.CompletedTask;
    }

    public override Task BeforeCombatStart()
    {
        SyncSignatureAndStatus();
        return Task.CompletedTask;
    }

    public override Task BeforeCardRemoved(CardModel card)
    {
        if (card.Owner != Owner || card.Pile?.Type != PileType.Deck)
            return Task.CompletedTask;

        var sig = ResolveSignatureDeckCard();
        if (sig is null)
        {
            Status = RelicStatus.Disabled;
            return Task.CompletedTask;
        }

        if (ReferenceEquals(card, sig))
        {
            _signatureDeckCard = null;
            _signatureDeckIndex = -1;
            Status = RelicStatus.Disabled;
            return Task.CompletedTask;
        }

        int removedIndex = IndexOfCard(Owner.Deck.Cards, card);
        if (removedIndex >= 0 && removedIndex < _signatureDeckIndex)
        {
            _signatureDeckIndex--;
        }
        return Task.CompletedTask;
    }

    public override Task AfterCardChangedPiles(CardModel card, PileType oldPileType, AbstractModel? source)
    {
        if (oldPileType == PileType.Deck && card.Owner == Owner && _signatureDeckIndex >= 0)
        {
            int idx = _signatureDeckCard is not null ? IndexOfCard(Owner.Deck.Cards, _signatureDeckCard) : -1;
            if (idx < 0)
            {
                _signatureDeckCard = null;
                _signatureDeckIndex = -1;
                Status = RelicStatus.Disabled;
            }
            else
            {
                _signatureDeckIndex = idx;
            }
        }
        return Task.CompletedTask;
    }
}

public sealed class SpectersHand : ChampRelic, IChampStanceChangedListener
{
    public override RelicRarity Rarity => RelicRarity.Rare;

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        DownfallEcho.EchoHoverTip,
        HoverTipFactory.FromCard<ChampStrike>(),
        HoverTipFactory.FromCard<ChampDefend>()
    ];

    public async Task OnStanceChangedAsync(
        PlayerChoiceContext choiceContext,
        ChampStanceKind previous,
        ChampStanceKind current)
    {
        if (current == ChampStanceKind.None
            || previous == current
            || Owner.Creature.CombatState is not { } combatState
            || !Owner.Creature.IsAlive
            || CombatManager.Instance.IsOverOrEnding)
        {
            return;
        }

        Flash();
        CardModel created = Owner.RunState.Rng.CombatCardGeneration.NextInt(2) == 0
            ? combatState.CreateCard<ChampStrike>(Owner)
            : combatState.CreateCard<ChampDefend>(Owner);

        created.EnergyCost.SetThisCombat(0, reduceOnly: true);
        if (DownfallEcho.MakeEcho(created) is { } echo)
        {
            await CardPileCmd.AddGeneratedCardToCombat(echo, PileType.Hand, Owner);
        }
    }
}
