using Downfall.Awakened.Cards;
using Downfall.Awakened.Powers;
using MegaCrit.Sts2.Core.Saves.Runs;
using StsCards = MegaCrit.Sts2.Core.Models.Cards;

namespace Downfall.Awakened.Relics;

public sealed class CawingCask : AwakenedRelic
{
    public override RelicRarity Rarity => RelicRarity.Rare;

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new PowerVar<RitualPower>(1m)
    ];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromPower<RitualPower>()
    ];

    public override async Task AfterPotionUsed(PotionModel potion, Creature? target)
    {
        if (potion.Owner != Owner
            || !CombatManager.Instance.IsInProgress
            || !Owner.Creature.IsAlive
            || CombatManager.Instance.IsOverOrEnding)
        {
            return;
        }

        Flash();
        await PowerCmd.Apply<RitualPower>(
            new ThrowingPlayerChoiceContext(),
            Owner.Creature,
            DynamicVars[nameof(RitualPower)].BaseValue,
            Owner.Creature,
            null);
    }
}

public sealed class CursedBlessing : AwakenedRelic
{
    private const int RequiredChants = 3;

    private int _chantsThisCombat;
    private bool _inCombat;
    private bool _triggered;

    public override RelicRarity Rarity => RelicRarity.Rare;

    public override bool ShowCounter => _inCombat && !_triggered;
    public override int DisplayAmount => _chantsThisCombat;

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new DynamicVar("Chants", RequiredChants),
        new PowerVar<RitualPower>(1m)
    ];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        AwakenedCard.ChantHoverTip,
        HoverTipFactory.FromPower<RitualPower>()
    ];

    protected override void DeepCloneFields()
    {
        base.DeepCloneFields();
        _chantsThisCombat = 0;
        _inCombat = false;
        _triggered = false;
    }

    private void ResetCombatState(bool inCombat)
    {
        _inCombat = inCombat;
        _chantsThisCombat = 0;
        _triggered = false;
        Status = RelicStatus.Normal;
        InvokeDisplayAmountChanged();
    }

    public override Task AfterObtained()
    {
        if (CombatManager.Instance.IsInProgress)
        {
            ResetCombatState(true);
        }
        return Task.CompletedTask;
    }

    public override Task BeforeCombatStart()
    {
        ResetCombatState(true);
        return Task.CompletedTask;
    }

    public override Task AfterCombatEnd(CombatRoom room)
    {
        ResetCombatState(false);
        return Task.CompletedTask;
    }

    public override async Task AfterCardPlayed(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        await base.AfterCardPlayed(choiceContext, cardPlay);

        if (_triggered
            || cardPlay.Card.Owner != Owner
            || cardPlay.Card is not AwakenedCard awakenedCard
            || !awakenedCard.DidTriggerChantOnPlay(cardPlay)
            || !Owner.Creature.IsAlive
            || CombatManager.Instance.IsOverOrEnding)
        {
            return;
        }

        _chantsThisCombat++;

        if (_chantsThisCombat >= RequiredChants)
        {
            _triggered = true;
            Status = RelicStatus.Disabled;
            InvokeDisplayAmountChanged();
            Flash();
            await PowerCmd.Apply<RitualPower>(
                choiceContext,
                Owner.Creature,
                DynamicVars[nameof(RitualPower)].BaseValue,
                Owner.Creature,
                null);
        }
        else
        {
            InvokeDisplayAmountChanged();
        }
    }
}

public sealed class CurvedSword : AwakenedRelic
{
    private const int SpellsRequired = 4;

    private int _spellsPlayed;
    private bool _inCombat;

    public override RelicRarity Rarity => RelicRarity.Uncommon;

    public override bool ShowCounter => _inCombat;
    public override int DisplayAmount => _spellsPlayed;

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new DynamicVar("Spells", SpellsRequired)
    ];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromCard<Ceremony>()
    ];

    protected override void DeepCloneFields()
    {
        base.DeepCloneFields();
        _spellsPlayed = 0;
        _inCombat = false;
    }

    private void ResetCombatState(bool inCombat)
    {
        _inCombat = inCombat;
        _spellsPlayed = 0;
        InvokeDisplayAmountChanged();
    }

    public override Task AfterObtained()
    {
        if (CombatManager.Instance.IsInProgress)
        {
            ResetCombatState(true);
        }
        return Task.CompletedTask;
    }

    public override Task BeforeCombatStart()
    {
        ResetCombatState(true);
        return Task.CompletedTask;
    }

    public override Task AfterCombatEnd(CombatRoom room)
    {
        ResetCombatState(false);
        return Task.CompletedTask;
    }

    public override async Task AfterCardPlayed(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        await base.AfterCardPlayed(choiceContext, cardPlay);

        if (cardPlay.Card.Owner != Owner
            || cardPlay.Card is not AwakenedSpellCard
            || !Owner.Creature.IsAlive
            || Owner.Creature.CombatState is not { } combatState
            || CombatManager.Instance.IsOverOrEnding)
        {
            return;
        }

        _spellsPlayed++;
        if (_spellsPlayed >= SpellsRequired)
        {
            _spellsPlayed = 0;
            Flash();
            var ceremony = combatState.CreateCard<Ceremony>(Owner);
            await CardPileCmd.AddGeneratedCardToCombat(ceremony, PileType.Hand, Owner);
        }

        InvokeDisplayAmountChanged();
    }
}

public sealed class DeadBird : AwakenedRelic
{
    private const decimal BaseDamage = 4m;

    public override RelicRarity Rarity => RelicRarity.Rare;

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new DamageVar(BaseDamage, ValueProp.Unpowered)
    ];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromPower<StrengthPower>()
    ];

    public override async Task BeforeSideTurnEnd(
        PlayerChoiceContext choiceContext,
        CombatSide side,
        IEnumerable<Creature> participants)
    {
        if (side != Owner.Creature.Side
            || !participants.Contains(Owner.Creature)
            || !Owner.Creature.IsAlive
            || Owner.Creature.CombatState is not { } combatState
            || CombatManager.Instance.IsOverOrEnding)
        {
            return;
        }

        var target = combatState.HittableEnemies
            .Where(e => e.IsAlive)
            .OrderBy(e => e.CurrentHp)
            .FirstOrDefault();

        if (target is null)
            return;

        decimal baseDamage = DynamicVars.Damage.BaseValue;
        decimal damage = Math.Max(baseDamage, baseDamage + Owner.Creature.GetPowerAmount<StrengthPower>());
        Flash();
        await CreatureCmd.Damage(
            choiceContext,
            target,
            damage,
            ValueProp.Unpowered,
            dealer: Owner.Creature,
            cardSource: null,
            cardPlay: null);
    }
}

public sealed class EyeOfTheOccult : AwakenedRelic
{
    public override RelicRarity Rarity => RelicRarity.Rare;

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromCard<Thunderbolt>(),
        HoverTipFactory.FromCard<Darkleech>()
    ];

    internal void TriggerFlash() => Flash();
}

public sealed class HexxBomb : AwakenedRelic
{
    private Dictionary<Creature, int>? _dyingManaburn;
    private Dictionary<Creature, int> DyingManaburn => _dyingManaburn ??= [];

    public override RelicRarity Rarity => RelicRarity.Shop;

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromPower<ManaburnPower>()
    ];

    protected override void DeepCloneFields()
    {
        base.DeepCloneFields();
        _dyingManaburn = null;
    }

    public override Task BeforeCombatStart()
    {
        _dyingManaburn?.Clear();
        return Task.CompletedTask;
    }

    public override Task AfterCombatEnd(CombatRoom room)
    {
        _dyingManaburn?.Clear();
        return Task.CompletedTask;
    }

    public override Task BeforeDeath(Creature creature)
    {
        if (creature.IsEnemy)
        {
            int amount = creature.GetPowerAmount<ManaburnPower>();
            if (amount > 0)
            {
                DyingManaburn[creature] = amount;
            }
        }
        return Task.CompletedTask;
    }

    public override async Task AfterDeath(
        PlayerChoiceContext choiceContext,
        Creature creature,
        CardModel? source,
        bool wasRemovalPrevented,
        float deathAnimLength)
    {
        if (!creature.IsEnemy
            || _dyingManaburn is null
            || !_dyingManaburn.Remove(creature, out int amount)
            || amount <= 0
            || !Owner.Creature.IsAlive
            || Owner.Creature.CombatState is not { } combatState
            || CombatManager.Instance.IsOverOrEnding)
        {
            return;
        }

        var livingEnemies = combatState.HittableEnemies
            .Where(e => e.IsAlive && !ReferenceEquals(e, creature))
            .ToList();
        if (livingEnemies.Count == 0)
            return;

        var target = livingEnemies[Owner.RunState.Rng.CombatTargets.NextInt(livingEnemies.Count)];
        Flash();
        await PowerCmd.Apply<ManaburnPower>(choiceContext, target, amount, Owner.Creature, null);
    }
}

public sealed class MiniBlackHole : AwakenedRelic
{
    private bool _drawNextTurn;

    public override RelicRarity Rarity => RelicRarity.Shop;

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new CardsVar(1)
    ];

    protected override void DeepCloneFields()
    {
        base.DeepCloneFields();
        _drawNextTurn = false;
    }

    private bool PlayedPowerThisTurn(ICombatState combatState) =>
        CombatManager.Instance.History.CardPlaysStarted.Any(e =>
            e.HappenedThisTurn(combatState)
            && e.CardPlay.Card.Owner == Owner
            && e.CardPlay.Card.Type == CardType.Power);

    private void ResetCombatState()
    {
        _drawNextTurn = false;
        Status = RelicStatus.Normal;
    }

    public override Task AfterObtained()
    {
        if (CombatManager.Instance.IsInProgress && Owner.Creature.CombatState is { } combatState)
        {
            _drawNextTurn = false;
            Status = PlayedPowerThisTurn(combatState) ? RelicStatus.Disabled : RelicStatus.Normal;
        }
        return Task.CompletedTask;
    }

    public override Task BeforeCombatStart()
    {
        ResetCombatState();
        return Task.CompletedTask;
    }

    public override Task AfterCombatEnd(CombatRoom room)
    {
        ResetCombatState();
        return Task.CompletedTask;
    }

    public override async Task AfterCardPlayed(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        await base.AfterCardPlayed(choiceContext, cardPlay);

        if (cardPlay.Card.Owner == Owner && cardPlay.Card.Type == CardType.Power)
        {
            Status = RelicStatus.Disabled;
        }
    }

    public override Task BeforeSideTurnEnd(
        PlayerChoiceContext choiceContext,
        CombatSide side,
        IEnumerable<Creature> participants)
    {
        if (side == Owner.Creature.Side
            && participants.Contains(Owner.Creature)
            && Owner.Creature.CombatState is { } combatState)
        {
            _drawNextTurn = !PlayedPowerThisTurn(combatState);
        }
        return Task.CompletedTask;
    }

    public override async Task AfterPlayerTurnStart(PlayerChoiceContext choiceContext, Player player)
    {
        if (player != Owner || !Owner.Creature.IsAlive || CombatManager.Instance.IsOverOrEnding)
            return;

        bool shouldDraw = _drawNextTurn;
        _drawNextTurn = false;
        Status = RelicStatus.Normal;

        if (shouldDraw)
        {
            Flash();
            await CardPileCmd.Draw(choiceContext, DynamicVars.Cards.IntValue, Owner);
        }
    }
}

public sealed class MoonTalisman : AwakenedRelic
{
    private int _blessedDeckIndex = -1;
    private CardModel? _blessedDeckCard;

    public override RelicRarity Rarity => RelicRarity.Rare;
    public override bool HasUponPickupEffect => true;

    [SavedProperty]
    public int BlessedDeckIndex
    {
        get => _blessedDeckIndex;
        set
        {
            AssertMutable();
            _blessedDeckIndex = value;
            _blessedDeckCard = null;
        }
    }

    protected override IEnumerable<IHoverTip> ExtraHoverTips
    {
        get
        {
            yield return AwakenedCard.ConjureHoverTip;
            if (IsMutable && Owner is not null && ResolveBlessedDeckCard() is { } blessed)
            {
                yield return HoverTipFactory.FromCard(blessed);
            }
        }
    }

    private static bool IsEligibleCard(CardModel card) =>
        card is not AwakenedCard { UsesConjure: true }
        && !card.Keywords.Contains(CardKeyword.Unplayable);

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
        _blessedDeckCard = null;
    }

    private CardModel? ResolveBlessedDeckCard()
    {
        if (_blessedDeckCard is not null && IndexOfCard(Owner.Deck.Cards, _blessedDeckCard) >= 0)
            return _blessedDeckCard;

        if (_blessedDeckIndex >= 0 && _blessedDeckIndex < Owner.Deck.Cards.Count)
        {
            _blessedDeckCard = Owner.Deck.Cards[_blessedDeckIndex];
            return _blessedDeckCard;
        }

        _blessedDeckCard = null;
        return null;
    }

    private void SyncBlessedCardAndStatus()
    {
        var blessed = ResolveBlessedDeckCard();
        Status = blessed is null ? RelicStatus.Disabled : RelicStatus.Normal;
    }

    internal bool IsBlessedCard(CardModel card)
    {
        var deckCard = ResolveBlessedDeckCard();
        if (deckCard is null)
            return false;

        return ReferenceEquals(card, deckCard) || ReferenceEquals(card.DeckVersion, deckCard);
    }

    public override async Task AfterObtained()
    {
        var candidates = Owner.Deck.Cards
            .Where(IsEligibleCard)
            .ToList();

        if (candidates.Count == 0)
        {
            _blessedDeckCard = null;
            _blessedDeckIndex = -1;
            Status = RelicStatus.Disabled;
            return;
        }

        var prompt = new LocString("relics", "DOWNFALL-MOON_TALISMAN.selectionScreenPrompt");
        var prefs = new CardSelectorPrefs(prompt, 1);
        var chosen = (await CardSelectCmd.FromSimpleGrid(
            new BlockingPlayerChoiceContext(),
            candidates,
            Owner,
            prefs)).FirstOrDefault();

        if (chosen is null)
        {
            _blessedDeckCard = null;
            _blessedDeckIndex = -1;
            Status = RelicStatus.Disabled;
            return;
        }

        _blessedDeckCard = chosen;
        _blessedDeckIndex = IndexOfCard(Owner.Deck.Cards, chosen);
        Status = _blessedDeckIndex >= 0 ? RelicStatus.Normal : RelicStatus.Disabled;
    }

    public override Task AfterRoomEntered(AbstractRoom room)
    {
        SyncBlessedCardAndStatus();
        return Task.CompletedTask;
    }

    public override Task BeforeCombatStart()
    {
        SyncBlessedCardAndStatus();
        return Task.CompletedTask;
    }

    public override Task BeforeCardRemoved(CardModel card)
    {
        if (card.Owner != Owner || card.Pile?.Type != PileType.Deck)
            return Task.CompletedTask;

        var blessed = ResolveBlessedDeckCard();
        if (blessed is null)
        {
            Status = RelicStatus.Disabled;
            return Task.CompletedTask;
        }

        if (ReferenceEquals(card, blessed))
        {
            _blessedDeckCard = null;
            _blessedDeckIndex = -1;
            Status = RelicStatus.Disabled;
            return Task.CompletedTask;
        }

        int removedIndex = IndexOfCard(Owner.Deck.Cards, card);
        if (removedIndex >= 0 && removedIndex < _blessedDeckIndex)
        {
            _blessedDeckIndex--;
        }
        return Task.CompletedTask;
    }

    public override Task AfterCardChangedPiles(CardModel card, PileType oldPileType, AbstractModel? source)
    {
        if (oldPileType == PileType.Deck && card.Owner == Owner && _blessedDeckIndex >= 0)
        {
            int idx = _blessedDeckCard is not null ? IndexOfCard(Owner.Deck.Cards, _blessedDeckCard) : -1;
            if (idx < 0)
            {
                _blessedDeckCard = null;
                _blessedDeckIndex = -1;
                Status = RelicStatus.Disabled;
            }
            else
            {
                _blessedDeckIndex = idx;
            }
        }
        return Task.CompletedTask;
    }

    public override async Task AfterCardPlayed(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        await base.AfterCardPlayed(choiceContext, cardPlay);

        if (cardPlay.Card.Owner != Owner
            || !IsBlessedCard(cardPlay.Card)
            || !Owner.Creature.IsAlive
            || Owner.Creature.CombatState is not { } combatState
            || CombatManager.Instance.IsOverOrEnding)
        {
            return;
        }

        Flash();
        await AwakenedSpellbook.ConjureAsync(Owner, combatState);
    }
}

public sealed class RippedDoll : AwakenedRelic
{
    private const int TriggerTurns = 2;
    private int _turnsTriggered;
    private bool _inCombat;

    public override RelicRarity Rarity => RelicRarity.Starter;

    public override RelicModel? GetUpgradeReplacement() => ModelDb.Relic<ShreddedDoll>();
    public override bool ShowCounter => _inCombat && _turnsTriggered < TriggerTurns;
    public override int DisplayAmount => TriggerTurns - _turnsTriggered;

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new IntVar("Turns", TriggerTurns)
    ];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        AwakenedCard.ConjureHoverTip
    ];

    public override Task AfterObtained()
    {
        if (Owner.Creature.CombatState is not null)
        {
            _inCombat = true;
            _turnsTriggered = TriggerTurns;
            Status = RelicStatus.Disabled;
            InvokeDisplayAmountChanged();
        }
        return Task.CompletedTask;
    }

    public override Task BeforeCombatStart()
    {
        _inCombat = true;
        _turnsTriggered = 0;
        Status = RelicStatus.Normal;
        InvokeDisplayAmountChanged();
        return Task.CompletedTask;
    }

    public override Task AfterCombatEnd(CombatRoom room)
    {
        _inCombat = false;
        _turnsTriggered = 0;
        Status = RelicStatus.Normal;
        InvokeDisplayAmountChanged();
        return Task.CompletedTask;
    }

    public override async Task AfterPlayerTurnStart(PlayerChoiceContext choiceContext, Player player)
    {
        var combatState = Owner.Creature.CombatState;
        if (player != Owner
            || !_inCombat
            || combatState is null
            || _turnsTriggered >= TriggerTurns
            || !Owner.Creature.IsAlive
            || CombatManager.Instance.IsOverOrEnding)
        {
            return;
        }

        _turnsTriggered++;
        if (_turnsTriggered >= TriggerTurns)
            Status = RelicStatus.Disabled;
        InvokeDisplayAmountChanged();
        Flash();

        await AwakenedSpellbook.ConjureAsync(Owner, combatState);
    }
}

public sealed class ShardOfNowak : AwakenedRelic
{
    private const decimal StrengthBonus = 3m;

    private bool _bonusActive;

    public override RelicRarity Rarity => RelicRarity.Uncommon;

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new PowerVar<StrengthPower>(StrengthBonus)
    ];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromPower<StrengthPower>()
    ];

    protected override void DeepCloneFields()
    {
        base.DeepCloneFields();
        _bonusActive = false;
    }

    public override Task BeforeCombatStart()
    {
        _bonusActive = false;
        Status = RelicStatus.Normal;
        return Task.CompletedTask;
    }

    public override async Task BeforeSideTurnStart(
        PlayerChoiceContext choiceContext,
        CombatSide side,
        IReadOnlyList<Creature> participants,
        ICombatState combatState)
    {
        if (side == Owner.Creature.Side
            && participants.Contains(Owner.Creature)
            && combatState.RoundNumber == 1
            && !_bonusActive
            && Owner.Creature.IsAlive
            && !CombatManager.Instance.IsOverOrEnding)
        {
            _bonusActive = true;
            Status = RelicStatus.Normal;
            Flash();
            await PowerCmd.Apply<StrengthPower>(
                choiceContext,
                Owner.Creature,
                DynamicVars.Strength.BaseValue,
                Owner.Creature,
                null);
        }
    }

    public override async Task AfterDamageReceived(
        PlayerChoiceContext choiceContext,
        Creature target,
        DamageResult result,
        ValueProp props,
        Creature? dealer,
        CardModel? cardSource)
    {
        if (!_bonusActive
            || target != Owner.Creature
            || result.UnblockedDamage <= 0
            || !CombatManager.Instance.IsInProgress
            || !Owner.Creature.IsAlive
            || CombatManager.Instance.IsOverOrEnding)
        {
            return;
        }

        _bonusActive = false;
        Status = RelicStatus.Disabled;
        Flash();
        await PowerCmd.Apply<StrengthPower>(
            choiceContext,
            Owner.Creature,
            -DynamicVars.Strength.BaseValue,
            Owner.Creature,
            null);
    }

    public override Task AfterCombatEnd(CombatRoom room)
    {
        _bonusActive = false;
        Status = RelicStatus.Normal;
        return Task.CompletedTask;
    }
}

public sealed class ShreddedDoll : AwakenedRelic
{
    private bool _ritualGrantedThisCombat;

    public override RelicRarity Rarity => RelicRarity.Starter;

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new PowerVar<RitualPower>(1m)
    ];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        AwakenedCard.ConjureHoverTip,
        HoverTipFactory.FromPower<RitualPower>()
    ];

    protected override void DeepCloneFields()
    {
        base.DeepCloneFields();
        _ritualGrantedThisCombat = false;
    }

    public override async Task AfterObtained()
    {
        if (Owner.Relics.OfType<RippedDoll>().FirstOrDefault() is { } oldDoll)
        {
            await RelicCmd.Remove(oldDoll);
        }

        _ritualGrantedThisCombat = false;
        Status = RelicStatus.Normal;
    }

    public override Task BeforeCombatStart()
    {
        _ritualGrantedThisCombat = false;
        Status = RelicStatus.Normal;
        return Task.CompletedTask;
    }

    public override Task AfterCombatEnd(CombatRoom room)
    {
        _ritualGrantedThisCombat = false;
        Status = RelicStatus.Normal;
        return Task.CompletedTask;
    }

    public override async Task AfterPlayerTurnStart(PlayerChoiceContext choiceContext, Player player)
    {
        if (player != Owner
            || !Owner.Creature.IsAlive
            || Owner.Creature.CombatState is not { } combatState
            || CombatManager.Instance.IsOverOrEnding)
        {
            return;
        }

        Flash();
        await AwakenedSpellbook.ConjureAsync(Owner, combatState);
    }

    internal async Task OnSpellbookRefreshedAsync(PlayerChoiceContext choiceContext)
    {
        if (_ritualGrantedThisCombat
            || !Owner.Creature.IsAlive
            || CombatManager.Instance.IsOverOrEnding)
        {
            return;
        }

        _ritualGrantedThisCombat = true;
        Flash();
        await PowerCmd.Apply<RitualPower>(
            choiceContext,
            Owner.Creature,
            DynamicVars[nameof(RitualPower)].BaseValue,
            Owner.Creature,
            null);
    }
}

public sealed class StrengthBooster : AwakenedRelic
{
    public const int BonusPercent = 25;

    public override RelicRarity Rarity => RelicRarity.Uncommon;

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new DynamicVar("Percent", BonusPercent)
    ];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromPower<ManaburnPower>()
    ];

    internal void TriggerFlash() => Flash();
}

public sealed class TomeOfPortalmancy : AwakenedRelic
{
    public override RelicRarity Rarity => RelicRarity.Common;

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new PowerVar<ManaburnPower>(2m)
    ];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromCard<StsCards.Void>(),
        HoverTipFactory.FromPower<ManaburnPower>()
    ];

    public override async Task AfterCardGeneratedForCombat(CardModel card, Player? creator)
    {
        if (card is not StsCards.Void
            || creator != Owner
            || !Owner.Creature.IsAlive
            || Owner.Creature.CombatState is not { } combatState
            || CombatManager.Instance.IsOverOrEnding)
        {
            return;
        }

        Flash();
        var ctx = new ThrowingPlayerChoiceContext();
        decimal manaburn = DynamicVars[nameof(ManaburnPower)].BaseValue;
        foreach (var enemy in combatState.HittableEnemies.ToList())
        {
            if (CombatManager.Instance.IsOverOrEnding)
                break;
            if (!enemy.IsAlive)
                continue;

            await PowerCmd.Apply<ManaburnPower>(ctx, enemy, manaburn, Owner.Creature, null);
        }
    }
}

public sealed class VioletPlumage : AwakenedRelic
{
    private bool _usedThisCombat;
    private bool _drawNextTurn;

    public override RelicRarity Rarity => RelicRarity.Common;

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new CardsVar(3)
    ];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.ForEnergy(this)
    ];

    protected override void DeepCloneFields()
    {
        base.DeepCloneFields();
        _usedThisCombat = false;
        _drawNextTurn = false;
    }

    private void ResetCombatState()
    {
        _usedThisCombat = false;
        _drawNextTurn = false;
        Status = RelicStatus.Normal;
    }

    public override Task BeforeCombatStart()
    {
        ResetCombatState();
        return Task.CompletedTask;
    }

    public override Task AfterCombatEnd(CombatRoom room)
    {
        ResetCombatState();
        return Task.CompletedTask;
    }

    public override Task BeforeSideTurnEnd(
        PlayerChoiceContext choiceContext,
        CombatSide side,
        IEnumerable<Creature> participants)
    {
        if (!_usedThisCombat
            && side == Owner.Creature.Side
            && participants.Contains(Owner.Creature)
            && Owner.PlayerCombatState is { Energy: > 0 })
        {
            _drawNextTurn = true;
        }
        return Task.CompletedTask;
    }

    public override async Task AfterPlayerTurnStart(PlayerChoiceContext choiceContext, Player player)
    {
        if (player != Owner
            || !_drawNextTurn
            || _usedThisCombat
            || !Owner.Creature.IsAlive
            || CombatManager.Instance.IsOverOrEnding)
        {
            return;
        }

        _drawNextTurn = false;
        _usedThisCombat = true;
        Status = RelicStatus.Disabled;
        Flash();
        await CardPileCmd.Draw(choiceContext, DynamicVars.Cards.IntValue, Owner);
    }
}

public sealed class ZenerDeck : AwakenedRelic
{
    private bool _triggeredThisCombat;

    public override RelicRarity Rarity => RelicRarity.Rare;

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        AwakenedCard.ConjureHoverTip,
        HoverTipFactory.FromCard<EspSpell>()
    ];

    protected override void DeepCloneFields()
    {
        base.DeepCloneFields();
        _triggeredThisCombat = false;
    }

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

    public override async Task AfterPlayerTurnStart(PlayerChoiceContext choiceContext, Player player)
    {
        if (player != Owner
            || _triggeredThisCombat
            || !Owner.Creature.IsAlive
            || Owner.Creature.CombatState is not { } combatState
            || CombatManager.Instance.IsOverOrEnding)
        {
            return;
        }

        _triggeredThisCombat = true;
        Flash();
        await AwakenedSpellbook.ConjureSpecificAndRegisterAsync(
            Owner,
            combatState,
            ModelDb.Card<EspSpell>());
    }
}
