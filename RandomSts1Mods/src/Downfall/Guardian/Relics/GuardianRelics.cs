using Downfall.Guardian.Cards;
using Downfall.Guardian.Powers;
using Downfall.Guardian.RestSite;
using MegaCrit.Sts2.Core.Entities.RestSite;
using MegaCrit.Sts2.Core.Saves.Runs;

namespace Downfall.Guardian.Relics;

public sealed class BottledAnomaly : BottledGuardianRelic
{
    private CardModel? _stashedCard;
    private int _turnCounter;

    public override RelicRarity Rarity => RelicRarity.Shop;
    protected override string SelectionPromptKey => "DOWNFALL-BOTTLED_ANOMALY.selectionScreenPrompt";

    public override bool ShowCounter => _stashedCard is not null && _turnCounter > 0;
    public override int DisplayAmount => _turnCounter;

    protected override IEnumerable<IHoverTip> ExtraHoverTips => GetBottledCardHoverTips();

    protected override void DeepCloneFields()
    {
        base.DeepCloneFields();
        _stashedCard = null;
        _turnCounter = 0;
    }

    public override Task BeforeCombatStart()
    {
        _stashedCard = null;
        _turnCounter = 0;
        return base.BeforeCombatStart();
    }

    public override Task AfterCombatEnd(CombatRoom room)
    {
        _stashedCard = null;
        _turnCounter = 0;
        SyncStatus();
        return Task.CompletedTask;
    }

    public override Task BeforeHandDraw(Player player, PlayerChoiceContext choiceContext, ICombatState combatState)
    {
        if (player != Owner
            || combatState.RoundNumber != 1
            || !Owner.Creature.IsAlive
            || CombatManager.Instance.IsOverOrEnding)
        {
            return Task.CompletedTask;
        }

        var drawCard = PileType.Draw.GetPile(Owner).Cards.FirstOrDefault(IsBottledCombatCard);
        if (drawCard is null)
            return Task.CompletedTask;

        Flash();
        drawCard.RemoveFromCurrentPile();
        _stashedCard = drawCard;
        _turnCounter = 0;
        InvokeDisplayAmountChanged();
        return Task.CompletedTask;
    }

    public override async Task AfterPlayerTurnStart(PlayerChoiceContext choiceContext, Player player)
    {
        if (player != Owner
            || _stashedCard is null
            || !Owner.Creature.IsAlive
            || CombatManager.Instance.IsOverOrEnding
            || Owner.PlayerCombatState is not { } pcs)
        {
            return;
        }

        _turnCounter++;
        InvokeDisplayAmountChanged();

        if (_turnCounter < 3)
            return;

        var card = _stashedCard;
        _stashedCard = null;
        _turnCounter = 0;
        Status = RelicStatus.Disabled;
        InvokeDisplayAmountChanged();

        Flash();
        if (!card.EnergyCost.CostsX && card.EnergyCost.GetWithModifiers(CostModifiers.All) > 0)
        {
            card.EnergyCost.SetThisTurn(0, reduceOnly: true);
        }

        var dest = pcs.Hand.Cards.Count >= 10 ? PileType.Discard : PileType.Hand;
        await CardPileCmd.Add(card, dest);
    }
}

public abstract class BottledGuardianRelic : GuardianRelic
{
    private int _bottledDeckIndex = -1;
    private CardModel? _bottledDeckCard;

    public override bool HasUponPickupEffect => true;

    protected abstract string SelectionPromptKey { get; }

    [SavedProperty]
    public int BottledDeckIndex
    {
        get => _bottledDeckIndex;
        set
        {
            AssertMutable();
            _bottledDeckIndex = value;
            _bottledDeckCard = null;
        }
    }

    protected static int IndexOfCard(IReadOnlyList<CardModel> cards, CardModel target)
    {
        for (int i = 0; i < cards.Count; i++)
        {
            if (ReferenceEquals(cards[i], target))
                return i;
        }
        return -1;
    }

    protected bool IsAlreadyBottledElsewhere(CardModel card) =>
        Owner is not null && Owner.Relics
            .OfType<BottledGuardianRelic>()
            .Any(r => !ReferenceEquals(r, this) && ReferenceEquals(r.ResolveBottledDeckCard(), card));

    protected override bool IsAllowedInternal(IRunState runState) =>
        runState.Players.Any(p => p.Deck.Cards.Count > 0);

    protected override void DeepCloneFields()
    {
        base.DeepCloneFields();
        _bottledDeckCard = null;
    }

    protected CardModel? ResolveBottledDeckCard()
    {
        if (Owner is null)
            return null;

        if (_bottledDeckCard is not null && IndexOfCard(Owner.Deck.Cards, _bottledDeckCard) >= 0)
            return _bottledDeckCard;

        if (_bottledDeckIndex >= 0 && _bottledDeckIndex < Owner.Deck.Cards.Count)
        {
            _bottledDeckCard = Owner.Deck.Cards[_bottledDeckIndex];
            return _bottledDeckCard;
        }

        _bottledDeckCard = null;
        return null;
    }

    protected void SyncStatus()
    {
        Status = ResolveBottledDeckCard() is null ? RelicStatus.Disabled : RelicStatus.Normal;
    }

    protected bool IsBottledCombatCard(CardModel card)
    {
        var deckCard = ResolveBottledDeckCard();
        if (deckCard is null)
            return false;

        return ReferenceEquals(card, deckCard) || ReferenceEquals(card.DeckVersion, deckCard);
    }

    protected IEnumerable<IHoverTip> GetBottledCardHoverTips()
    {
        if (IsMutable && Owner is not null && ResolveBottledDeckCard() is { } card)
            yield return HoverTipFactory.FromCard(card);
    }

    public override async Task AfterObtained()
    {
        var candidates = Owner.Deck.Cards.Where(c => !IsAlreadyBottledElsewhere(c)).ToList();
        if (candidates.Count == 0)
            candidates = Owner.Deck.Cards.ToList();

        if (candidates.Count == 0)
        {
            _bottledDeckCard = null;
            _bottledDeckIndex = -1;
            Status = RelicStatus.Disabled;
            return;
        }

        var prompt = new LocString("relics", SelectionPromptKey);
        var chosen = (await CardSelectCmd.FromSimpleGrid(
            new BlockingPlayerChoiceContext(),
            candidates,
            Owner,
            new CardSelectorPrefs(prompt, 1))).FirstOrDefault();

        if (chosen is null)
        {
            _bottledDeckCard = null;
            _bottledDeckIndex = -1;
            Status = RelicStatus.Disabled;
            return;
        }

        _bottledDeckCard = chosen;
        _bottledDeckIndex = IndexOfCard(Owner.Deck.Cards, chosen);
        Status = _bottledDeckIndex >= 0 ? RelicStatus.Normal : RelicStatus.Disabled;
    }

    public override Task AfterRoomEntered(AbstractRoom room)
    {
        SyncStatus();
        return Task.CompletedTask;
    }

    public override Task BeforeCombatStart()
    {
        SyncStatus();
        return Task.CompletedTask;
    }

    public override Task BeforeCardRemoved(CardModel card)
    {
        if (card.Owner != Owner || card.Pile?.Type != PileType.Deck)
            return Task.CompletedTask;

        var bottled = ResolveBottledDeckCard();
        if (bottled is null)
        {
            Status = RelicStatus.Disabled;
            return Task.CompletedTask;
        }

        if (ReferenceEquals(card, bottled))
        {
            _bottledDeckCard = null;
            _bottledDeckIndex = -1;
            Status = RelicStatus.Disabled;
            return Task.CompletedTask;
        }

        int removedIndex = IndexOfCard(Owner.Deck.Cards, card);
        if (removedIndex >= 0 && removedIndex < _bottledDeckIndex)
        {
            _bottledDeckIndex--;
        }
        return Task.CompletedTask;
    }

    public override Task AfterCardChangedPiles(CardModel card, PileType oldPileType, AbstractModel? source)
    {
        if (oldPileType == PileType.Deck && card.Owner == Owner && _bottledDeckIndex >= 0)
        {
            if (_bottledDeckCard is null)
                return Task.CompletedTask;

            int idx = IndexOfCard(Owner.Deck.Cards, _bottledDeckCard);
            if (idx < 0)
            {
                _bottledDeckCard = null;
                _bottledDeckIndex = -1;
                Status = RelicStatus.Disabled;
            }
            else
            {
                _bottledDeckIndex = idx;
            }
        }
        return Task.CompletedTask;
    }
}

public sealed class BottledStasis : BottledGuardianRelic
{
    public override RelicRarity Rarity => RelicRarity.Uncommon;
    protected override string SelectionPromptKey => "DOWNFALL-BOTTLED_STASIS.selectionScreenPrompt";

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
        [GuardianCard.StasisHoverTip, .. GetBottledCardHoverTips()];

    public override async Task BeforeHandDraw(Player player, PlayerChoiceContext choiceContext, ICombatState combatState)
    {
        if (player != Owner
            || combatState.RoundNumber != 1
            || !Owner.Creature.IsAlive
            || CombatManager.Instance.IsOverOrEnding
            || !GuardianMechanics.CanPlaceInStasis(Owner))
        {
            return;
        }

        var drawCard = PileType.Draw.GetPile(Owner).Cards.FirstOrDefault(IsBottledCombatCard);
        if (drawCard is null)
            return;

        Flash();
        await GuardianMechanics.PlaceInStasisAsync(
            choiceContext,
            Owner,
            drawCard,
            isSelfStasis: false,
            placedBeforeTurnOne: true);
    }
}

public sealed class DefensiveModeMoreBlock : GuardianRelic, IBraceBonusProvider
{
    public override RelicRarity Rarity => RelicRarity.Common;
    public int ExtraBraceAmount => 1;

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        GuardianCard.BraceHoverTip
    ];

    public void OnBraceBonusApplied() => Flash();
}

public sealed class GemstoneGun : GuardianRelic
{
    private string _loadedGemsCsv = string.Empty;

    public override RelicRarity Rarity => RelicRarity.Rare;
    public override bool HasUponPickupEffect => true;

    [SavedProperty]
    public string LoadedGemsCsv
    {
        get => _loadedGemsCsv;
        set
        {
            AssertMutable();
            _loadedGemsCsv = value ?? string.Empty;
        }
    }

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        GuardianCard.GemHoverTip,
        HoverTipFactory.FromCard<GemstoneGunCard>()
    ];

    public override async Task AfterObtained()
    {
        var picked = new List<GemType>(3);
        var ctx = new BlockingPlayerChoiceContext();

        for (int i = 0; i < 3; i++)
        {
            var choices = GuardianGems.CreateDistinctGemChoicesForDeck(Owner, 3, onlyCommon: false, Owner.RunState.Rng.UpFront);
            var chosen = await CardSelectCmd.FromChooseACardScreen(ctx, choices, Owner, canSkip: false);
            if (chosen is GuardianCard { ThisGemType: { } gem })
            {
                picked.Add(gem);
            }
        }

        LoadedGemsCsv = GuardianGems.ToCsv(picked);
    }

    public override async Task AfterPlayerTurnStart(PlayerChoiceContext choiceContext, Player player)
    {
        if (player != Owner
            || Owner.Creature.CombatState is not { } combatState
            || combatState.RoundNumber != 1
            || !Owner.Creature.IsAlive
            || CombatManager.Instance.IsOverOrEnding)
        {
            return;
        }

        var gunCard = (GemstoneGunCard)combatState.CreateCard<GemstoneGunCard>(Owner);
        foreach (var gem in GuardianGems.ParseCsv(_loadedGemsCsv))
        {
            gunCard.TrySocketGem(gem);
        }

        Flash();
        await CardPileCmd.AddGeneratedCardToCombat(gunCard, PileType.Hand, Owner);
    }
}

public abstract class ModeShifterBase : GuardianRelic
{
    public override RelicRarity Rarity => RelicRarity.Starter;

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromCard<GearUp>(),
        GuardianCard.ModeShiftHoverTip
    ];

    public override bool TryModifyRestSiteOptions(Player player, ICollection<RestSiteOption> options)
    {
        if (player != Owner)
            return false;

        if (options.OfType<SocketGemRestSiteOption>().Any())
            return false;

        options.Add(new SocketGemRestSiteOption(player));
        return true;
    }

    public override async Task BeforeSideTurnStart(
        PlayerChoiceContext choiceContext,
        CombatSide side,
        IReadOnlyList<Creature> participants,
        ICombatState combatState)
    {
        if (side != Owner.Creature.Side
            || combatState.RoundNumber != 1
            || !participants.Contains(Owner.Creature)
            || !Owner.Creature.IsAlive
            || CombatManager.Instance.IsOverOrEnding)
        {
            return;
        }

        if (!Owner.Creature.HasPower<ModeShiftPower>())
        {
            await PowerCmd.Apply<ModeShiftPower>(choiceContext, Owner.Creature, ModeShiftPower.StartingThreshold, Owner.Creature, null);
        }
    }

    public override async Task AfterPlayerTurnStart(PlayerChoiceContext choiceContext, Player player)
    {
        if (player != Owner
            || Owner.Creature.CombatState is not { RoundNumber: 1 } combatState
            || !Owner.Creature.IsAlive
            || CombatManager.Instance.IsOverOrEnding)
        {
            return;
        }

        Flash();
        var gearUp = combatState.CreateCard<GearUp>(Owner);
        await CardPileCmd.AddGeneratedCardToCombat(gearUp, PileType.Hand, Owner);
    }
}

public sealed class ModeShifter : ModeShifterBase
{
    private bool _starterGemGranted;

    [SavedProperty]
    public bool StarterGemGranted
    {
        get => _starterGemGranted;
        set
        {
            AssertMutable();
            _starterGemGranted = value;
        }
    }

    public override RelicModel? GetUpgradeReplacement() => ModelDb.Relic<ModeShifterPlus>();

    public override async Task AfterRoomEntered(AbstractRoom room)
    {
        if (!_starterGemGranted && Owner is not null && Owner.RunState.TotalFloor <= 1)
        {
            StarterGemGranted = true;
            var gem = GuardianGems.CreateRandomGemCardForDeck(Owner, onlyCommon: true, Owner.RunState.Rng.UpFront);
            await CardPileCmd.Add(gem, PileType.Deck);
        }
    }
}

public sealed class ModeShifterPlus : ModeShifterBase, IModeShiftTriggerListener
{
    public async Task OnModeShiftTriggeredAsync(PlayerChoiceContext choiceContext, Player player)
    {
        if (player != Owner || !Owner.Creature.IsAlive || CombatManager.Instance.IsOverOrEnding)
            return;

        Flash();
        if (Owner.Creature.CombatState?.CurrentSide == CombatSide.Player)
        {
            await PlayerCmd.GainEnergy(1m, Owner);
        }
        else
        {
            await PowerCmd.Apply<EnergyNextTurnPower>(choiceContext, Owner.Creature, 1m, Owner.Creature, null);
        }

        if (Owner.Creature.IsAlive && !CombatManager.Instance.IsOverOrEnding)
        {
            await CardPileCmd.Draw(choiceContext, 2m, Owner);
        }
    }
}

public sealed class PickAxe : GuardianRelic
{
    public override RelicRarity Rarity => RelicRarity.Common;

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        GuardianCard.GemHoverTip
    ];

    public override Task AfterCombatVictory(CombatRoom room)
    {
        if (room.RoomType == RoomType.Elite)
        {
            Flash();
            room.AddExtraReward(Owner, GuardianGems.CreateGemCardReward(Owner, choiceCount: 1));
        }

        return Task.CompletedTask;
    }
}

public sealed class PocketSentry : GuardianRelic
{
    private int _turnCount;

    public override RelicRarity Rarity => RelicRarity.Uncommon;
    public override bool ShowCounter => true;
    public override int DisplayAmount => _turnCount;

    [SavedProperty]
    public int TurnCount
    {
        get => _turnCount;
        set
        {
            AssertMutable();
            _turnCount = Math.Clamp(value, 0, 2);
            InvokeDisplayAmountChanged();
        }
    }

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromPower<WeakPower>()
    ];

    public override async Task AfterPlayerTurnStart(PlayerChoiceContext choiceContext, Player player)
    {
        if (player != Owner
            || !Owner.Creature.IsAlive
            || CombatManager.Instance.IsOverOrEnding
            || Owner.Creature.CombatState is not { } combatState)
        {
            return;
        }

        _turnCount++;
        if (_turnCount < 3)
        {
            InvokeDisplayAmountChanged();
            return;
        }

        _turnCount = 0;
        InvokeDisplayAmountChanged();
        Flash();

        foreach (var enemy in combatState.HittableEnemies.ToList())
        {
            if (!Owner.Creature.IsAlive || CombatManager.Instance.IsOverOrEnding)
                return;
            if (enemy.IsAlive)
            {
                await PowerCmd.Apply<WeakPower>(choiceContext, enemy, 1m, Owner.Creature, null);
            }
        }
    }
}

public sealed class SackOfGems : GuardianRelic
{
    public override RelicRarity Rarity => RelicRarity.Shop;
    public override bool HasUponPickupEffect => true;

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        GuardianCard.GemHoverTip
    ];

    public override async Task AfterObtained()
    {
        var choices = GuardianGems.CreateDistinctGemChoicesForDeck(Owner, 5, onlyCommon: false, Owner.RunState.Rng.UpFront);
        if (choices.Count == 0)
            return;

        var prompt = new LocString("relics", "DOWNFALL-SACK_OF_GEMS.selectionScreenPrompt");
        var prefs = new CardSelectorPrefs(prompt, 0, choices.Count);
        var selected = (await CardSelectCmd.FromSimpleGrid(
            new BlockingPlayerChoiceContext(),
            choices,
            Owner,
            prefs)).ToList();

        foreach (var gem in selected)
        {
            await CardPileCmd.Add(gem, PileType.Deck);
        }
    }
}

public sealed class StasisCodex : GuardianRelic
{
    private const int MaxTurns = 3;
    private int _turnsUsed;

    public override RelicRarity Rarity => RelicRarity.Shop;
    public override bool ShowCounter => CombatManager.Instance.IsInProgress && _turnsUsed < MaxTurns;
    public override int DisplayAmount => Math.Max(0, MaxTurns - _turnsUsed);

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        GuardianCard.StasisHoverTip
    ];

    protected override void DeepCloneFields()
    {
        base.DeepCloneFields();
        _turnsUsed = 0;
    }

    public override Task BeforeCombatStart()
    {
        _turnsUsed = 0;
        Status = RelicStatus.Normal;
        InvokeDisplayAmountChanged();
        return Task.CompletedTask;
    }

    public override Task AfterCombatEnd(CombatRoom room)
    {
        _turnsUsed = 0;
        Status = RelicStatus.Normal;
        InvokeDisplayAmountChanged();
        return Task.CompletedTask;
    }

    public override async Task BeforeFlush(PlayerChoiceContext choiceContext, Player player)
    {
        if (player != Owner
            || _turnsUsed >= MaxTurns
            || !Owner.Creature.IsAlive
            || CombatManager.Instance.IsOverOrEnding)
        {
            return;
        }

        _turnsUsed++;
        if (_turnsUsed >= MaxTurns)
            Status = RelicStatus.Disabled;
        InvokeDisplayAmountChanged();

        if (!GuardianMechanics.CanPlaceInStasis(Owner))
            return;

        Flash();
        await GuardianMechanics.ChooseAndPlaceRandomCardInStasisAsync(choiceContext, Owner, choiceCount: 3, canSkip: true);
    }
}

public sealed class StasisUpgradeRelic : GuardianRelic, IStasisUpgradeProvider
{
    public override RelicRarity Rarity => RelicRarity.Rare;
    public bool ShouldUpgradeOnStasis => true;

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        GuardianCard.StasisHoverTip
    ];

    public override async Task BeforeSideTurnStart(
        PlayerChoiceContext choiceContext,
        CombatSide side,
        IReadOnlyList<Creature> participants,
        ICombatState combatState)
    {
        if (side != Owner.Creature.Side
            || combatState.RoundNumber != 1
            || !participants.Contains(Owner.Creature)
            || !Owner.Creature.IsAlive
            || CombatManager.Instance.IsOverOrEnding)
        {
            return;
        }

        Flash();
        await OrbCmd.AddSlots(Owner, 1);
    }
}
