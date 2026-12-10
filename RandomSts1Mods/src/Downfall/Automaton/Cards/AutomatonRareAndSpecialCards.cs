using Downfall.Automaton.Powers;
using Downfall.Core;
using MegaCrit.Sts2.Core.Models.Cards;
using MegaCrit.Sts2.Core.Saves.Runs;

namespace Downfall.Automaton.Cards;

/// <summary>
/// Assembly (Rare, 1 cost, Exhaust):
/// Scry 5 (8). Encode all Encodable cards discarded (in selected order).
/// </summary>
public sealed class Assembly() : BronzeCard(1, CardType.Skill, CardRarity.Rare, TargetType.Self)
{
    public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Exhaust];

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new IntVar("Scry", 5m)
    ];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        EncodeHoverTip,
        FunctionHoverTip
    ];

    public override async Task ExecuteEffectAsync(
        PlayerChoiceContext choiceContext,
        Player owner,
        Creature? target,
        CardPlay? cardPlay,
        CardModel? sourceCard,
        bool isFromPower)
    {
        if (!owner.Creature.IsAlive || CombatManager.Instance.IsOverOrEnding)
            return;

        var chosen = await AutomatonMechanics.ScryAsync(
            choiceContext,
            owner,
            DynamicVars["Scry"].IntValue,
            SelectionScreenPrompt,
            discardSelected: false);

        foreach (var card in chosen)
        {
            if (!owner.Creature.IsAlive || CombatManager.Instance.IsOverOrEnding)
                break;

            if (card is BronzeCard { Encodes: true } encodable)
            {
                await AutomatonMechanics.EncodeCardAsync(choiceContext, owner, encodable);
            }
            else
            {
                await CardPileCmd.Add(card, PileType.Discard);
            }
        }
    }

    protected override void OnUpgrade()
    {
        DynamicVars["Scry"].UpgradeValueBy(3m);
    }
}

/// <summary>
/// Batch (Token from Dev Tools, 0 cost, Exhaust; upgraded gains Retain):
/// Create a Function immediately out of the cards currently Encoded.
/// </summary>
public sealed class Batch() : BronzeTokenCard(0, CardType.Skill, CardRarity.Token, TargetType.Self)
{
    public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Exhaust];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        EncodeHoverTip,
        FunctionHoverTip
    ];

    protected override bool IsPlayable =>
        !IsMutable || Owner is null || !AutomatonMechanics.IsSequenceEmpty(Owner);

    public override async Task ExecuteEffectAsync(
        PlayerChoiceContext choiceContext,
        Player owner,
        Creature? target,
        CardPlay? cardPlay,
        CardModel? sourceCard,
        bool isFromPower)
    {
        if (!owner.Creature.IsAlive || CombatManager.Instance.IsOverOrEnding)
            return;

        await AutomatonMechanics.CompileFunctionAsync(choiceContext, owner);
    }

    protected override void OnUpgrade()
    {
        AddKeyword(CardKeyword.Retain);
    }
}

/// <summary>
/// Break (Rare, 1 cost, Encodes, Compile Error):
/// Deal 15 (20) damage. Compile Error - Add a Dazed, Slimed, Wound, Burn, and Void to your Hand.
/// </summary>
public sealed class Break() : BronzeCard(1, CardType.Attack, CardRarity.Rare, TargetType.AnyEnemy)
{
    public override bool Encodes => true;
    public override bool IsCompileError => true;
    public override string FunctionAdjective => "broken";
    public override string FunctionNoun => "Smash";

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new DamageVar(15m, ValueProp.Move)
    ];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        EncodeHoverTip,
        CompileHoverTip,
        FunctionHoverTip,
        HoverTipFactory.FromCard<Dazed>(),
        HoverTipFactory.FromCard<Slimed>(),
        HoverTipFactory.FromCard<Wound>(),
        HoverTipFactory.FromCard<Burn>(),
        HoverTipFactory.FromCard<MegaCrit.Sts2.Core.Models.Cards.Void>()
    ];

    public override string GetFunctionEffectSummary(Player? owner, Creature? target) =>
        $"Deal [blue]{DynamicVars.Damage.IntValue}[/blue] damage.";

    public override async Task ExecuteEffectAsync(
        PlayerChoiceContext choiceContext,
        Player owner,
        Creature? target,
        CardPlay? cardPlay,
        CardModel? sourceCard,
        bool isFromPower)
    {
        await DealDamageAsync(choiceContext, owner, target, cardPlay, sourceCard, isFromPower, DynamicVars.Damage.BaseValue);
    }

    public override async Task OnCompileAsync(PlayerChoiceContext choiceContext, Player player, FunctionCard function)
    {
        if (player.Creature.CombatState is not { } combatState
            || !player.Creature.IsAlive
            || CombatManager.Instance.IsOverOrEnding)
        {
            return;
        }

        CardModel[] statuses =
        [
            combatState.CreateCard<Dazed>(player),
            combatState.CreateCard<Slimed>(player),
            combatState.CreateCard<Wound>(player),
            combatState.CreateCard<Burn>(player),
            combatState.CreateCard<MegaCrit.Sts2.Core.Models.Cards.Void>(player)
        ];

        foreach (var status in statuses)
        {
            if (!player.Creature.IsAlive || CombatManager.Instance.IsOverOrEnding)
                break;
            await AutomatonMechanics.AddGeneratedCardToHandOrDiscardAsync(status, player);
        }
    }

    protected override void OnUpgrade()
    {
        DynamicVars.Damage.UpgradeValueBy(5m);
    }
}

/// <summary>
/// Daze (Bronze Idol Good Status for Dazed, 1 cost, Ethereal, Exhaust):
/// Apply 1 (2) Weak.
/// </summary>
public sealed class BronzeDaze() : BronzeGoodStatusCard(1, TargetType.AnyEnemy)
{
    public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Ethereal, CardKeyword.Exhaust];

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new PowerVar<WeakPower>(1m)
    ];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromPower<WeakPower>()
    ];

    public override async Task ExecuteEffectAsync(
        PlayerChoiceContext choiceContext,
        Player owner,
        Creature? target,
        CardPlay? cardPlay,
        CardModel? sourceCard,
        bool isFromPower)
    {
        if (!owner.Creature.IsAlive || CombatManager.Instance.IsOverOrEnding)
            return;

        var resolved = ResolveTarget(owner, target);
        if (resolved is null)
            return;

        await PowerCmd.Apply<WeakPower>(
            choiceContext,
            resolved,
            DynamicVars.Weak.BaseValue,
            owner.Creature,
            isFromPower ? null : sourceCard);
    }

    protected override void OnUpgrade()
    {
        DynamicVars.Weak.UpgradeValueBy(1m);
    }
}

/// <summary>
/// Base class for Bronze Idol's playable "Good Status" replacements.
/// Retains CardType.Status so all Automaton Status synergies (FeaturePower, Repulsor, BurnOut, ShipIt, etc.)
/// continue to recognize them while BronzeIdol skips already-converted Good Status cards.
/// </summary>
public abstract class BronzeGoodStatusCard(int cost, TargetType target)
    : BronzeTokenCard(cost, CardType.Status, CardRarity.Token, target, showInCardLibrary: false)
{
    public override bool CanBeGeneratedInCombat => false;
}

/// <summary>
/// Grievous Wound (Bronze Idol Good Status for Wound, 1 cost):
/// Apply 1 (2) Vulnerable.
/// </summary>
public sealed class BronzeGrievousWound() : BronzeGoodStatusCard(1, TargetType.AnyEnemy)
{
    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new PowerVar<VulnerablePower>(1m)
    ];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromPower<VulnerablePower>()
    ];

    public override async Task ExecuteEffectAsync(
        PlayerChoiceContext choiceContext,
        Player owner,
        Creature? target,
        CardPlay? cardPlay,
        CardModel? sourceCard,
        bool isFromPower)
    {
        if (!owner.Creature.IsAlive || CombatManager.Instance.IsOverOrEnding)
            return;

        var resolved = ResolveTarget(owner, target);
        if (resolved is null)
            return;

        await PowerCmd.Apply<VulnerablePower>(
            choiceContext,
            resolved,
            DynamicVars.Vulnerable.BaseValue,
            owner.Creature,
            isFromPower ? null : sourceCard);
    }

    protected override void OnUpgrade()
    {
        DynamicVars.Vulnerable.UpgradeValueBy(1m);
    }
}

/// <summary>
/// Ignite (Bronze Idol Good Status for Burn, 1 cost):
/// Apply 10 (15) Soulburn. At the end of your turn in Hand, take 2 (4) damage.
/// </summary>
public sealed class BronzeIgnite() : BronzeGoodStatusCard(1, TargetType.AnyEnemy)
{
    public override bool HasTurnEndInHandEffect => true;

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new PowerVar<SoulburnPower>(10m),
        new DamageVar("SelfDamage", 2m, ValueProp.Unpowered | ValueProp.Move)
    ];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromPower<SoulburnPower>()
    ];

    public override async Task ExecuteEffectAsync(
        PlayerChoiceContext choiceContext,
        Player owner,
        Creature? target,
        CardPlay? cardPlay,
        CardModel? sourceCard,
        bool isFromPower)
    {
        if (!owner.Creature.IsAlive || CombatManager.Instance.IsOverOrEnding)
            return;

        var resolved = ResolveTarget(owner, target);
        if (resolved is null)
            return;

        await PowerCmd.Apply<SoulburnPower>(
            choiceContext,
            resolved,
            DynamicVars[nameof(SoulburnPower)].BaseValue,
            owner.Creature,
            isFromPower ? null : sourceCard);
    }

    protected override async Task OnTurnEndInHand(PlayerChoiceContext choiceContext)
    {
        if (Owner is null || !Owner.Creature.IsAlive || CombatManager.Instance.IsOverOrEnding)
            return;

        await CreatureCmd.Damage(
            choiceContext,
            Owner.Creature,
            (DamageVar)DynamicVars["SelfDamage"],
            this,
            null);
    }

    protected override void OnUpgrade()
    {
        DynamicVars[nameof(SoulburnPower)].UpgradeValueBy(5m);
        DynamicVars["SelfDamage"].UpgradeValueBy(2m);
    }
}

/// <summary>
/// Into the Void (Bronze Idol Good Status for Void, 1 cost, Ethereal, Exhaust):
/// Enemy loses 5 (8) Strength this turn. When drawn, lose 1 Energy.
/// </summary>
public sealed class BronzeIntoTheVoid() : BronzeGoodStatusCard(1, TargetType.AnyEnemy)
{
    public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Ethereal, CardKeyword.Exhaust];

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new IntVar("StrengthLoss", 5m),
        new EnergyVar(1)
    ];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromPower<StrengthPower>()
    ];

    public override async Task AfterCardDrawn(PlayerChoiceContext choiceContext, CardModel card, bool fromHandDraw)
    {
        if (card != this || Owner is null || !Owner.Creature.IsAlive || CombatManager.Instance.IsOverOrEnding)
            return;

        await PlayerCmd.LoseEnergy(DynamicVars.Energy.IntValue, Owner);
    }

    public override async Task ExecuteEffectAsync(
        PlayerChoiceContext choiceContext,
        Player owner,
        Creature? target,
        CardPlay? cardPlay,
        CardModel? sourceCard,
        bool isFromPower)
    {
        if (!owner.Creature.IsAlive || CombatManager.Instance.IsOverOrEnding)
            return;

        var resolved = ResolveTarget(owner, target);
        if (resolved is null)
            return;

        await PowerCmd.Apply<DarkShacklesPower>(
            choiceContext,
            resolved,
            DynamicVars["StrengthLoss"].BaseValue,
            owner.Creature,
            isFromPower ? null : sourceCard);
    }

    protected override void OnUpgrade()
    {
        DynamicVars["StrengthLoss"].UpgradeValueBy(3m);
    }
}

/// <summary>
/// Perplex (BronzeUnknownStatus — Bronze Idol Good Status fallback for any non-standard Status, 1 cost):
/// Gain 8 (11) Block.
/// </summary>
public sealed class BronzeUnknownStatus() : BronzeGoodStatusCard(1, TargetType.Self)
{
    public override bool GainsBlock => true;

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new BlockVar(8m, ValueProp.Move)
    ];

    public override async Task ExecuteEffectAsync(
        PlayerChoiceContext choiceContext,
        Player owner,
        Creature? target,
        CardPlay? cardPlay,
        CardModel? sourceCard,
        bool isFromPower)
    {
        await GainBlockAsync(owner, cardPlay, isFromPower, DynamicVars.Block.BaseValue);
    }

    protected override void OnUpgrade()
    {
        DynamicVars.Block.UpgradeValueBy(3m);
    }
}

/// <summary>
/// Lubricant (BronzeUsefulSlime — Bronze Idol Good Status for Slimed, 1 cost, Exhaust):
/// Draw 2 (3) cards.
/// </summary>
public sealed class BronzeUsefulSlime() : BronzeGoodStatusCard(1, TargetType.Self)
{
    public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Exhaust];

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new CardsVar(2)
    ];

    public override async Task ExecuteEffectAsync(
        PlayerChoiceContext choiceContext,
        Player owner,
        Creature? target,
        CardPlay? cardPlay,
        CardModel? sourceCard,
        bool isFromPower)
    {
        if (!owner.Creature.IsAlive || CombatManager.Instance.IsOverOrEnding)
            return;

        await CardPileCmd.Draw(choiceContext, DynamicVars.Cards.BaseValue, owner);
    }

    protected override void OnUpgrade()
    {
        DynamicVars.Cards.UpgradeValueBy(1m);
    }
}

/// <summary>
/// Burn Out (Rare, 1 cost, Exhaust):
/// Deal 6 (9) damage to a random enemy for ALL of your Status cards (Draw, Discard, Hand), then Exhaust them.
/// </summary>
public sealed class BurnOut() : BronzeCard(1, CardType.Attack, CardRarity.Rare, TargetType.AllEnemies)
{
    public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Exhaust];

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new DamageVar(6m, ValueProp.Move)
    ];

    protected override void AddExtraArgsToDescription(LocString description)
    {
        base.AddExtraArgsToDescription(description);
        bool inCombat = IsMutable && CombatState is not null && Owner?.PlayerCombatState is not null;
        int statusCount = inCombat ? CountCombatStatuses(Owner!) : 0;
        description.Add("InCombat", inCombat);
        description.Add("StatusCount", statusCount);
    }

    public override async Task ExecuteEffectAsync(
        PlayerChoiceContext choiceContext,
        Player owner,
        Creature? target,
        CardPlay? cardPlay,
        CardModel? sourceCard,
        bool isFromPower)
    {
        if (owner.PlayerCombatState is not { } pcs
            || !owner.Creature.IsAlive
            || CombatManager.Instance.IsOverOrEnding)
        {
            return;
        }

        var statuses = new List<CardModel>();
        statuses.AddRange(pcs.DrawPile.Cards.Where(c => c.Type == CardType.Status));
        statuses.AddRange(pcs.DiscardPile.Cards.Where(c => c.Type == CardType.Status));
        statuses.AddRange(pcs.Hand.Cards.Where(c => c.Type == CardType.Status));

        int statusCount = statuses.Count;
        foreach (var status in statuses)
        {
            if (!owner.Creature.IsAlive || CombatManager.Instance.IsOverOrEnding)
                return;
            if (status.Pile?.Type != PileType.Exhaust)
                await CardCmd.Exhaust(choiceContext, status);
        }

        for (int i = 0; i < statusCount; i++)
        {
            if (!owner.Creature.IsAlive || CombatManager.Instance.IsOverOrEnding)
                break;

            await DealDamageAsync(
                choiceContext,
                owner,
                target: null,
                cardPlay,
                sourceCard,
                isFromPower,
                DynamicVars.Damage.BaseValue,
                hitCount: 1);
        }
    }

    protected override void OnUpgrade()
    {
        DynamicVars.Damage.UpgradeValueBy(3m);
    }

    private static int CountCombatStatuses(Player player)
    {
        if (player.PlayerCombatState is not { } pcs)
            return 0;

        return pcs.DrawPile.Cards.Count(c => c.Type == CardType.Status)
            + pcs.DiscardPile.Cards.Count(c => c.Type == CardType.Status)
            + pcs.Hand.Cards.Count(c => c.Type == CardType.Status);
    }
}

/// <summary>
/// Byte Shift (Token from Dev Tools, 0 cost, Exhaust; upgraded gains Retain):
/// Return all Encoded cards to your Hand. They gain Retain.
/// </summary>
public sealed class ByteShift() : BronzeTokenCard(0, CardType.Skill, CardRarity.Token, TargetType.Self)
{
    public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Exhaust];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        EncodeHoverTip,
        HoverTipFactory.FromKeyword(CardKeyword.Retain)
    ];

    public override async Task ExecuteEffectAsync(
        PlayerChoiceContext choiceContext,
        Player owner,
        Creature? target,
        CardPlay? cardPlay,
        CardModel? sourceCard,
        bool isFromPower)
    {
        if (!owner.Creature.IsAlive || CombatManager.Instance.IsOverOrEnding)
            return;

        var orbs = AutomatonMechanics.GetEncodedOrbs(owner).ToList();
        foreach (var orb in orbs)
        {
            if (!owner.Creature.IsAlive || CombatManager.Instance.IsOverOrEnding)
                break;

            var card = orb.EncodedCard;
            AutomatonMechanics.RemoveEncodedOrb(owner, orb);
            if (card is null)
                continue;

            card.SequenceSlotIndex = -1;
            card.AddKeyword(CardKeyword.Retain);
            var dest = PileType.Hand.GetPile(owner).Cards.Count < CardPile.MaxCardsInHand
                ? PileType.Hand
                : PileType.Discard;
            await CardPileCmd.Add(card, dest);
        }
    }

    protected override void OnUpgrade()
    {
        AddKeyword(CardKeyword.Retain);
    }
}

/// <summary>
/// Cultist Strike (ChosenStrike, Rare, 2 -> 1 cost, Strike, Encodes):
/// Deal 6 damage. Compile - Increase this card's damage by 1 permanently.
/// </summary>
public sealed class ChosenStrike() : BronzeCard(2, CardType.Attack, CardRarity.Rare, TargetType.AnyEnemy)
{
    private int _bonusDamage;

    public override bool Encodes => true;
    public override string FunctionAdjective => "cultist";
    public override string FunctionNoun => "Caw";

    protected override HashSet<CardTag> CanonicalTags => [CardTag.Strike];

    [SavedProperty]
    public int BonusDamage
    {
        get => _bonusDamage;
        set
        {
            AssertMutable();
            int delta = value - _bonusDamage;
            _bonusDamage = value;
            DynamicVars.Damage.BaseValue += delta;
        }
    }

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new DamageVar(6m, ValueProp.Move),
        new IntVar("Bonus", 1m)
    ];

    protected override IEnumerable<string> ExtraFineTunableVarNames => ["Bonus"];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        EncodeHoverTip,
        CompileHoverTip,
        FunctionHoverTip
    ];

    public override string GetFunctionEffectSummary(Player? owner, Creature? target) =>
        $"Deal [blue]{DynamicVars.Damage.IntValue}[/blue] damage.";

    public override async Task ExecuteEffectAsync(
        PlayerChoiceContext choiceContext,
        Player owner,
        Creature? target,
        CardPlay? cardPlay,
        CardModel? sourceCard,
        bool isFromPower)
    {
        await DealDamageAsync(choiceContext, owner, target, cardPlay, sourceCard, isFromPower, DynamicVars.Damage.BaseValue);
    }

    public override void OnCompilePreEmbed(Player player, IReadOnlyList<BronzeCard> encodedCards)
    {
        int inc = DynamicVars["Bonus"].IntValue;
        if (inc <= 0)
            return;

        var updated = new HashSet<ChosenStrike>(ReferenceEqualityComparer.Instance);
        void Buff(ChosenStrike card)
        {
            if (updated.Add(card))
                card.BonusDamage += inc;
        }

        Buff(this);

        if (DeckVersion is ChosenStrike deckCopy)
        {
            Buff(deckCopy);

            if (player.PlayerCombatState is { } pcs)
            {
                foreach (var c in pcs.AllCards.OfType<ChosenStrike>())
                {
                    if (ReferenceEquals(c.DeckVersion, deckCopy))
                        Buff(c);
                }
            }

            foreach (var encodedCard in encodedCards.OfType<ChosenStrike>())
            {
                if (ReferenceEquals(encodedCard.DeckVersion, deckCopy))
                    Buff(encodedCard);
            }
        }
    }

    protected override void OnUpgrade()
    {
        EnergyCost.UpgradeBy(-1);
    }
}

/// <summary>
/// Debug (Token from Dev Tools, 0 cost, Exhaust):
/// Remove all Compile Error effects from Encoded cards.
/// </summary>
public sealed class Debug() : BronzeTokenCard(0, CardType.Skill, CardRarity.Token, TargetType.Self)
{
    public override int MaxUpgradeLevel => 0;
    public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Exhaust];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        EncodeHoverTip,
        CompileHoverTip
    ];

    public override Task ExecuteEffectAsync(
        PlayerChoiceContext choiceContext,
        Player owner,
        Creature? target,
        CardPlay? cardPlay,
        CardModel? sourceCard,
        bool isFromPower)
    {
        if (!owner.Creature.IsAlive || CombatManager.Instance.IsOverOrEnding)
            return Task.CompletedTask;

        foreach (var card in AutomatonMechanics.GetEncodedCards(owner))
        {
            if (card.IsCompileError)
                card.CompileEnabled = false;
        }
        AutomatonMechanics.RefreshOrbVisuals(owner);
        return Task.CompletedTask;
    }
}

/// <summary>
/// Decompile (Token from Dev Tools, 0 cost, Exhaust; upgraded gains Retain):
/// Exhaust all Encoded cards. Gain 1 Energy and draw 1 card for each card Exhausted.
/// </summary>
public sealed class Decompile() : BronzeTokenCard(0, CardType.Skill, CardRarity.Token, TargetType.Self)
{
    public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Exhaust];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        EncodeHoverTip
    ];

    public override async Task ExecuteEffectAsync(
        PlayerChoiceContext choiceContext,
        Player owner,
        Creature? target,
        CardPlay? cardPlay,
        CardModel? sourceCard,
        bool isFromPower)
    {
        if (!owner.Creature.IsAlive || CombatManager.Instance.IsOverOrEnding)
            return;

        var orbs = AutomatonMechanics.GetEncodedOrbs(owner).ToList();
        foreach (var orb in orbs)
        {
            if (!owner.Creature.IsAlive || CombatManager.Instance.IsOverOrEnding)
                break;

            var card = orb.EncodedCard;
            AutomatonMechanics.RemoveEncodedOrb(owner, orb);
            if (card is null)
                continue;

            card.SequenceSlotIndex = -1;
            await CardCmd.Exhaust(choiceContext, card);

            if (!owner.Creature.IsAlive || CombatManager.Instance.IsOverOrEnding)
                break;
            await PlayerCmd.GainEnergy(1m, owner);

            if (!owner.Creature.IsAlive || CombatManager.Instance.IsOverOrEnding)
                break;
            await CardPileCmd.Draw(choiceContext, 1m, owner);
        }
    }

    protected override void OnUpgrade()
    {
        AddKeyword(CardKeyword.Retain);
    }
}

/// <summary>
/// Find and Replace (Rare, 0 cost, Exhaust):
/// Fetch a card from your Draw or Discard Pile. Add a Dazed where it was (removed on Upgrade).
/// </summary>
public sealed class FindAndReplace() : BronzeCard(0, CardType.Skill, CardRarity.Rare, TargetType.Self)
{
    public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Exhaust];

    protected override IEnumerable<IHoverTip> ExtraHoverTips => IsUpgraded
        ? []
        : [HoverTipFactory.FromCard<Dazed>()];

    public override async Task ExecuteEffectAsync(
        PlayerChoiceContext choiceContext,
        Player owner,
        Creature? target,
        CardPlay? cardPlay,
        CardModel? sourceCard,
        bool isFromPower)
    {
        if (owner.PlayerCombatState is not { } pcs
            || owner.Creature.CombatState is not { } combatState
            || !owner.Creature.IsAlive
            || CombatManager.Instance.IsOverOrEnding)
        {
            return;
        }

        var drawPile = pcs.DrawPile;
        var discardPile = pcs.DiscardPile;

        var candidates = new List<CardModel>(drawPile.Cards.Count + discardPile.Cards.Count);
        candidates.AddRange(drawPile.Cards);
        candidates.AddRange(discardPile.Cards);
        candidates.Sort((a, b) => string.Compare(a.Title, b.Title, StringComparison.OrdinalIgnoreCase));

        if (candidates.Count == 0)
            return;

        var prefs = new CardSelectorPrefs(SelectionScreenPrompt, 1);
        var chosen = (await CardSelectCmd.FromSimpleGrid(choiceContext, candidates, owner, prefs)).FirstOrDefault();
        if (chosen is null || !owner.Creature.IsAlive || CombatManager.Instance.IsOverOrEnding)
            return;

        bool fromDraw = drawPile.Cards.Contains(chosen);
        bool fromDiscard = !fromDraw && discardPile.Cards.Contains(chosen);
        if (!fromDraw && !fromDiscard)
            return;

        var dest = pcs.Hand.Cards.Count < CardPile.MaxCardsInHand ? PileType.Hand : PileType.Discard;
        await CardPileCmd.Add(chosen, dest);

        if (!IsUpgraded && owner.Creature.IsAlive && !CombatManager.Instance.IsOverOrEnding)
        {
            if (fromDraw)
            {
                await AutomatonMechanics.InsertCardIntoDrawPileAsync<Dazed>(owner, 1);
            }
            else
            {
                var dazed = combatState.CreateCard<Dazed>(owner);
                await CardPileCmd.AddGeneratedCardToCombat(dazed, PileType.Discard, owner);
            }
        }
    }
}

/// <summary>
/// Format (Rare, X cost, Exhaust):
/// Encode X (+1 when upgraded) copies of Fragment. Gain 1 Energy.
/// </summary>
public sealed class Format() : BronzeCard(0, CardType.Skill, CardRarity.Rare, TargetType.Self)
{
    protected override bool HasEnergyCostX => true;
    public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Exhaust];

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new IntVar("Bonus", 0m),
        new EnergyVar(1)
    ];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        EncodeHoverTip,
        FunctionHoverTip,
        HoverTipFactory.FromCard<FormatEncoded>()
    ];

    public override async Task ExecuteEffectAsync(
        PlayerChoiceContext choiceContext,
        Player owner,
        Creature? target,
        CardPlay? cardPlay,
        CardModel? sourceCard,
        bool isFromPower)
    {
        if (owner.Creature.CombatState is not { } combatState
            || !owner.Creature.IsAlive
            || CombatManager.Instance.IsOverOrEnding)
        {
            return;
        }

        int count = ResolveEnergyXValue() + DynamicVars["Bonus"].IntValue;
        for (int i = 0; i < count; i++)
        {
            if (!owner.Creature.IsAlive || CombatManager.Instance.IsOverOrEnding)
                return;

            var fragment = (BronzeCard)combatState.CreateCard<FormatEncoded>(owner);
            await AutomatonMechanics.EncodeCardAsync(choiceContext, owner, fragment);
        }

        if (owner.Creature.IsAlive && !CombatManager.Instance.IsOverOrEnding)
            await PlayerCmd.GainEnergy(DynamicVars.Energy.BaseValue, owner);
    }

    protected override void OnUpgrade()
    {
        DynamicVars["Bonus"].UpgradeValueBy(1m);
    }
}

/// <summary>
/// Full Release (Rare, 1 -> 0 cost, Encodes):
/// Compile - Function becomes a Power with "At the start of your turn..."
/// Cannot be played while another Full Release is already Encoded.
/// </summary>
public sealed class FullRelease() : BronzeCard(1, CardType.Skill, CardRarity.Rare, TargetType.Self)
{
    public override bool Encodes => true;
    public override string FunctionAdjective => "full";
    public override string FunctionNoun => "Release";
    public override string FunctionBonusChar => "1.0";

    protected override bool IsPlayable =>
        !IsMutable || Owner is null || !AutomatonMechanics.GetEncodedCards(Owner).Any(c => c is FullRelease);

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        EncodeHoverTip,
        CompileHoverTip,
        FunctionHoverTip
    ];

    public override string GetFunctionEffectSummary(Player? owner, Creature? target) => string.Empty;

    public override Task ExecuteEffectAsync(
        PlayerChoiceContext choiceContext,
        Player owner,
        Creature? target,
        CardPlay? cardPlay,
        CardModel? sourceCard,
        bool isFromPower) => Task.CompletedTask;

    public override Task OnCompileAsync(PlayerChoiceContext choiceContext, Player player, FunctionCard function)
    {
        function.SetFullRelease();
        return Task.CompletedTask;
    }

    protected override void OnUpgrade()
    {
        EnergyCost.UpgradeBy(-1);
    }
}

/// <summary>
/// Compiled Function card produced from 1..3 Encoded cards.
/// Dynamically computes Title, Type (Power if FullRelease, Attack if any Attack, else Skill),
/// TargetType (Self if FullRelease, AnyEnemy if any single-target, AllEnemies if any AoE, else Self),
/// GainsBlock, and live Body description in AddExtraArgsToDescription.
/// </summary>
public sealed class FunctionCard() : BronzeTokenCard(1, CardType.Skill, CardRarity.Token, TargetType.Self)
{
    private List<BronzeCard> _encodedCards = [];
    private string _compiledTitle = string.Empty;
    private bool _isFullRelease;
    private bool _playTwice;

    public IReadOnlyList<BronzeCard> EncodedCards => _encodedCards;
    public bool IsFullRelease => _isFullRelease;
    public bool PlayTwice => _playTwice;

    public override int MaxUpgradeLevel => 0;

    public override string Title => string.IsNullOrEmpty(_compiledTitle) ? base.Title : _compiledTitle;

    public override CardType Type
    {
        get
        {
            if (_isFullRelease)
                return CardType.Power;
            return _encodedCards.Any(c => c.Type == CardType.Attack)
                ? CardType.Attack
                : CardType.Skill;
        }
    }

    public override TargetType TargetType
    {
        get
        {
            if (_isFullRelease)
                return TargetType.Self;
            if (_encodedCards.Any(c => c.TargetType == TargetType.AnyEnemy))
                return TargetType.AnyEnemy;
            if (_encodedCards.Any(c => c.TargetType == TargetType.AllEnemies))
                return TargetType.AllEnemies;
            return TargetType.Self;
        }
    }

    public override bool GainsBlock => !_isFullRelease && _encodedCards.Any(c => c.GainsBlock);

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new StringVar("Body", "Compiled from Encoded cards.")
    ];

    internal void InitializeFromEncodedCards(IReadOnlyList<BronzeCard> encodedCards)
    {
        AssertMutable();
        _encodedCards = encodedCards.Select(c => (BronzeCard)c.CreateClone()).ToList();
        _isFullRelease = false;
        _playTwice = false;
        _compiledTitle = BuildCompiledTitle(encodedCards);
    }

    internal void SetFullRelease()
    {
        AssertMutable();
        _isFullRelease = true;
    }

    internal void SetPlayTwice()
    {
        AssertMutable();
        _playTwice = true;
    }

    public override void ApplyFineTune(int amount)
    {
        if (amount <= 0)
            return;

        AssertMutable();
        foreach (var sub in _encodedCards)
        {
            sub.ApplyFineTune(amount);
        }
    }

    public override int ModifyCardPlayCount(CardModel card, Creature? target, int playCount)
    {
        if (card == this && _playTwice && !_isFullRelease)
            return playCount + 1;
        return playCount;
    }

    protected override void AddExtraArgsToDescription(LocString description)
    {
        base.AddExtraArgsToDescription(description);
        description.Add("Body", BuildBodyText());
    }

    public string BuildBodyText()
    {
        if (_encodedCards.Count == 0)
            return "Compiled from Encoded cards.";

        var owner = IsMutable ? Owner : null;
        var lines = new List<string>(_encodedCards.Count + 2);
        if (_isFullRelease)
            lines.Add("At the start of your turn:");

        foreach (var sub in _encodedCards)
        {
            string line = sub.GetFunctionEffectSummary(owner, CurrentTarget);
            if (!string.IsNullOrWhiteSpace(line))
                lines.Add(line);
        }

        if (_playTwice && !_isFullRelease)
            lines.Add("Play this again.");

        return lines.Count > 0 ? string.Join("\n", lines) : "Do nothing.";
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (Owner.Creature.CombatState is not { } combatState
            || !Owner.Creature.IsAlive
            || CombatManager.Instance.IsOverOrEnding)
        {
            return;
        }

        if (_isFullRelease)
        {
            var power = await PowerCmd.Apply<FullReleasePower>(
                choiceContext,
                Owner.Creature,
                1m,
                Owner.Creature,
                this);
            power?.RegisterFunction(this);
            return;
        }

        await ExecuteSubCardsAsync(choiceContext, Owner, cardPlay.Target, cardPlay, sourceCard: this, isFromPower: false);
    }

    internal async Task ExecuteSubCardsAsync(
        PlayerChoiceContext choiceContext,
        MegaCrit.Sts2.Core.Entities.Players.Player owner,
        Creature? target,
        CardPlay? cardPlay,
        CardModel? sourceCard,
        bool isFromPower)
    {
        if (owner.Creature.CombatState is not { } combatState)
            return;

        foreach (var sub in _encodedCards)
        {
            if (!owner.Creature.IsAlive || CombatManager.Instance.IsOverOrEnding)
                break;

            Creature? resolvedTarget = null;
            if (sub.TargetType == TargetType.AnyEnemy)
            {
                resolvedTarget = target is { IsAlive: true }
                    ? target
                    : owner.RunState.Rng.CombatTargets.NextItem(combatState.HittableEnemies.Where(e => e.IsAlive).ToList());
                if (resolvedTarget is null)
                    continue;
            }

            await sub.ExecuteEffectAsync(choiceContext, owner, resolvedTarget, cardPlay, sourceCard, isFromPower);
        }
    }

    protected override void DeepCloneFields()
    {
        base.DeepCloneFields();
        _encodedCards = _encodedCards.Select(c => (BronzeCard)c.CreateClone()).ToList();
    }

    private static string BuildCompiledTitle(IReadOnlyList<BronzeCard> cards)
    {
        if (cards.Count == 0)
            return "function()";

        // Exact DownfallSTS Perfection() easter egg: Constructor + Separator + Terminator
        if (cards.Count == 3
            && cards[0].GetType().Name == "Constructor"
            && cards[1].GetType().Name == "Separator"
            && cards[2].GetType().Name == "Terminator")
        {
            return "Perfection()";
        }

        // Triplicate check strictly guarded to 3 cards so 1-card Batch is never named a triplicate.
        if (cards.Count == AutomatonMechanics.FunctionCapacity
            && cards.All(c => c.GetType() == cards[0].GetType())
            && !string.IsNullOrEmpty(cards[0].FunctionTriplicateName))
        {
            return cards[0].FunctionTriplicateName!;
        }

        var named = cards.Where(c => c.ContributesFunctionName).ToList();
        if (named.Count == 0)
            return "function()";

        if (named.Count == 1)
            return $"{named[0].FunctionNoun}()";

        string prefix = named[0].FunctionAdjective + named[1].FunctionNoun;
        for (int i = 2; i < named.Count; i++)
            prefix += named[i].FunctionBonusChar;

        return $"{prefix}()";
    }
}

/// <summary>
/// Summon Orb (HardenedForm, Rare, 2 cost, Power):
/// Whenever you create or play a Function, gain 3 (4) Block and deal 3 (4) damage to a random enemy.
/// </summary>
public sealed class HardenedForm() : BronzeCard(2, CardType.Power, CardRarity.Rare, TargetType.Self)
{
    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new PowerVar<HardenedFormPower>(3m)
    ];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        FunctionHoverTip,
        HoverTipFactory.FromPower<HardenedFormPower>(),
        HoverTipFactory.Static(StaticHoverTip.Block)
    ];

    public override async Task ExecuteEffectAsync(
        PlayerChoiceContext choiceContext,
        Player owner,
        Creature? target,
        CardPlay? cardPlay,
        CardModel? sourceCard,
        bool isFromPower)
    {
        if (!owner.Creature.IsAlive || CombatManager.Instance.IsOverOrEnding)
            return;

        await PowerCmd.Apply<HardenedFormPower>(
            choiceContext,
            owner.Creature,
            DynamicVars[nameof(HardenedFormPower)].BaseValue,
            owner.Creature,
            isFromPower ? null : sourceCard);
    }

    protected override void OnUpgrade()
    {
        DynamicVars[nameof(HardenedFormPower)].UpgradeValueBy(1m);
    }
}

/// <summary>
/// HYPER BEAM (HyperBeam, Rare, 1 cost, Retain):
/// Deal 25 (35) damage to ALL enemies. Put 5 Voids on top of your Draw Pile.
/// </summary>
public sealed class HyperBeam() : BronzeCard(1, CardType.Attack, CardRarity.Rare, TargetType.AllEnemies)
{
    public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Retain];

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new DamageVar(25m, ValueProp.Move),
        new CardsVar("Voids", 5)
    ];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromCard<MegaCrit.Sts2.Core.Models.Cards.Void>()
    ];

    public override async Task ExecuteEffectAsync(
        PlayerChoiceContext choiceContext,
        Player owner,
        Creature? target,
        CardPlay? cardPlay,
        CardModel? sourceCard,
        bool isFromPower)
    {
        if (owner.Creature.CombatState is not { } combatState
            || !owner.Creature.IsAlive
            || CombatManager.Instance.IsOverOrEnding)
        {
            return;
        }

        int voidCount = DynamicVars["Voids"].IntValue;
        for (int i = 0; i < voidCount; i++)
        {
            if (!owner.Creature.IsAlive || CombatManager.Instance.IsOverOrEnding)
                return;

            var voidCard = combatState.CreateCard<MegaCrit.Sts2.Core.Models.Cards.Void>(owner);
            await CardPileCmd.AddGeneratedCardToCombat(voidCard, PileType.Draw, owner, CardPilePosition.Top);
        }

        await DealAllEnemiesDamageAsync(choiceContext, owner, cardPlay, sourceCard, isFromPower, DynamicVars.Damage.BaseValue);
    }

    protected override void OnUpgrade()
    {
        DynamicVars.Damage.UpgradeValueBy(10m);
    }
}

/// <summary>
/// Library (Rare, 3 -> 2 cost, Power):
/// At the start of your turn, add a random card with Encode to your Hand. It costs 0 until played.
/// </summary>
public sealed class Library() : BronzeCard(3, CardType.Power, CardRarity.Rare, TargetType.Self)
{
    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        EncodeHoverTip,
        HoverTipFactory.FromPower<LibraryPower>()
    ];

    public override async Task ExecuteEffectAsync(
        PlayerChoiceContext choiceContext,
        Player owner,
        Creature? target,
        CardPlay? cardPlay,
        CardModel? sourceCard,
        bool isFromPower)
    {
        if (!owner.Creature.IsAlive || CombatManager.Instance.IsOverOrEnding)
            return;

        await PowerCmd.Apply<LibraryPower>(
            choiceContext,
            owner.Creature,
            1m,
            owner.Creature,
            isFromPower ? null : sourceCard);
    }

    protected override void OnUpgrade()
    {
        EnergyCost.UpgradeBy(-1);
    }
}

/// <summary>
/// Minor Beam (Token, 0 cost, Encodes): Deal 4 (6) damage.
/// </summary>
public sealed class MinorBeam() : BronzeTokenCard(0, CardType.Attack, CardRarity.Token, TargetType.AnyEnemy)
{
    public override bool Encodes => true;
    public override string FunctionAdjective => "minor";
    public override string FunctionNoun => "Scratch";

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new DamageVar(4m, ValueProp.Move)
    ];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        EncodeHoverTip,
        FunctionHoverTip
    ];

    public override string GetFunctionEffectSummary(Player? owner, Creature? target) =>
        $"Deal [blue]{DynamicVars.Damage.IntValue}[/blue] damage.";

    public override async Task ExecuteEffectAsync(
        PlayerChoiceContext choiceContext,
        Player owner,
        Creature? target,
        CardPlay? cardPlay,
        CardModel? sourceCard,
        bool isFromPower)
    {
        await DealDamageAsync(choiceContext, owner, target, cardPlay, sourceCard, isFromPower, DynamicVars.Damage.BaseValue);
    }

    protected override void OnUpgrade()
    {
        DynamicVars.Damage.UpgradeValueBy(2m);
    }
}

/// <summary>
/// Mutator (Rare, 1 cost, Power; upgraded gains Retain):
/// Gain 2 Strength. Transform a Status in your Hand into a copy of this (Exhausts the Status).
/// </summary>
public sealed class Mutator() : BronzeCard(1, CardType.Power, CardRarity.Rare, TargetType.Self)
{
    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new PowerVar<StrengthPower>(2m)
    ];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromPower<StrengthPower>()
    ];

    public override async Task ExecuteEffectAsync(
        PlayerChoiceContext choiceContext,
        Player owner,
        Creature? target,
        CardPlay? cardPlay,
        CardModel? sourceCard,
        bool isFromPower)
    {
        if (owner.PlayerCombatState is not { } pcs
            || !owner.Creature.IsAlive
            || CombatManager.Instance.IsOverOrEnding)
        {
            return;
        }

        await PowerCmd.Apply<StrengthPower>(
            choiceContext,
            owner.Creature,
            DynamicVars.Strength.BaseValue,
            owner.Creature,
            isFromPower ? null : sourceCard);

        if (!owner.Creature.IsAlive || CombatManager.Instance.IsOverOrEnding)
            return;

        var statusesInHand = pcs.Hand.Cards
            .Where(c => c.Type == CardType.Status && !ReferenceEquals(c, this))
            .ToList();
        if (statusesInHand.Count == 0)
            return;

        CardModel? chosen;
        if (statusesInHand.Count == 1)
        {
            chosen = statusesInHand[0];
        }
        else
        {
            var prefs = new CardSelectorPrefs(SelectionScreenPrompt, 1);
            chosen = (await CardSelectCmd.FromSimpleGrid(choiceContext, statusesInHand, owner, prefs)).FirstOrDefault();
        }

        if (chosen is null || !owner.Creature.IsAlive || CombatManager.Instance.IsOverOrEnding)
            return;

        await CardCmd.Exhaust(choiceContext, chosen);

        if (owner.Creature.IsAlive && !CombatManager.Instance.IsOverOrEnding)
        {
            var copy = CreateClone();
            await AutomatonMechanics.AddGeneratedCardToHandOrDiscardAsync(copy, owner);
        }
    }

    protected override void OnUpgrade()
    {
        AddKeyword(CardKeyword.Retain);
    }
}

/// <summary>
/// Ship It (Rare, 1 cost):
/// Deal 5 (7) damage. Repeat for every Status card in your Exhaust Pile.
/// </summary>
public sealed class ShipIt() : BronzeCard(1, CardType.Attack, CardRarity.Rare, TargetType.AnyEnemy)
{
    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new DamageVar(5m, ValueProp.Move)
    ];

    protected override void AddExtraArgsToDescription(LocString description)
    {
        base.AddExtraArgsToDescription(description);
        bool inCombat = IsMutable && CombatState is not null && Owner?.PlayerCombatState is not null;
        int statusCount = inCombat
            ? Owner!.PlayerCombatState!.ExhaustPile.Cards.Count(c => c.Type == CardType.Status)
            : 0;
        description.Add("InCombat", inCombat);
        description.Add("StatusCount", statusCount);
    }

    public override async Task ExecuteEffectAsync(
        PlayerChoiceContext choiceContext,
        Player owner,
        Creature? target,
        CardPlay? cardPlay,
        CardModel? sourceCard,
        bool isFromPower)
    {
        if (owner.PlayerCombatState is not { } pcs
            || !owner.Creature.IsAlive
            || CombatManager.Instance.IsOverOrEnding)
        {
            return;
        }

        int totalHits = 1 + pcs.ExhaustPile.Cards.Count(c => c.Type == CardType.Status);
        await DealDamageAsync(
            choiceContext,
            owner,
            target,
            cardPlay,
            sourceCard,
            isFromPower,
            DynamicVars.Damage.BaseValue,
            hitCount: totalHits);
    }

    protected override void OnUpgrade()
    {
        DynamicVars.Damage.UpgradeValueBy(2m);
    }
}

/// <summary>
/// Spaghetti Code (Rare, 2 -> 1 cost, Exhaust):
/// Choose 1 of 3 random cards to Encode. Repeat until you create a Function.
/// </summary>
public sealed class SpaghettiCode() : BronzeCard(2, CardType.Skill, CardRarity.Rare, TargetType.Self)
{
    public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Exhaust];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        EncodeHoverTip,
        FunctionHoverTip
    ];

    public override async Task ExecuteEffectAsync(
        PlayerChoiceContext choiceContext,
        Player owner,
        Creature? target,
        CardPlay? cardPlay,
        CardModel? sourceCard,
        bool isFromPower)
    {
        await AutomatonMechanics.BuildFunctionFromChoicesAsync(choiceContext, owner);
    }

    protected override void OnUpgrade()
    {
        EnergyCost.UpgradeBy(-1);
    }
}

/// <summary>
/// Thunder Wave (Rare, 2 cost, Exhaust):
/// Deal 12 (16) damage to ALL enemies. Gain 1 Buffer.
/// </summary>
public sealed class ThunderWave() : BronzeCard(2, CardType.Attack, CardRarity.Rare, TargetType.AllEnemies)
{
    public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Exhaust];

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new DamageVar(12m, ValueProp.Move),
        new PowerVar<BufferPower>(1m)
    ];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromPower<BufferPower>()
    ];

    public override async Task ExecuteEffectAsync(
        PlayerChoiceContext choiceContext,
        Player owner,
        Creature? target,
        CardPlay? cardPlay,
        CardModel? sourceCard,
        bool isFromPower)
    {
        if (!owner.Creature.IsAlive || CombatManager.Instance.IsOverOrEnding)
            return;

        await DealAllEnemiesDamageAsync(choiceContext, owner, cardPlay, sourceCard, isFromPower, DynamicVars.Damage.BaseValue);

        if (owner.Creature.IsAlive && !CombatManager.Instance.IsOverOrEnding)
        {
            await PowerCmd.Apply<BufferPower>(
                choiceContext,
                owner.Creature,
                DynamicVars[nameof(BufferPower)].BaseValue,
                owner.Creature,
                isFromPower ? null : sourceCard);
        }
    }

    protected override void OnUpgrade()
    {
        DynamicVars.Damage.UpgradeValueBy(4m);
    }
}

/// <summary>
/// Dev Tools (TinkerersToolbox, Rare, 1 -> 0 cost, Retain, Exhaust):
/// Choose Debug, Batch, Decompile, or Byte Shift to add to your Hand.
/// </summary>
public sealed class TinkerersToolbox() : BronzeCard(1, CardType.Skill, CardRarity.Rare, TargetType.Self)
{
    public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Retain, CardKeyword.Exhaust];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromCard<Debug>(),
        HoverTipFactory.FromCard<Batch>(),
        HoverTipFactory.FromCard<Decompile>(),
        HoverTipFactory.FromCard<ByteShift>()
    ];

    public override async Task ExecuteEffectAsync(
        PlayerChoiceContext choiceContext,
        Player owner,
        Creature? target,
        CardPlay? cardPlay,
        CardModel? sourceCard,
        bool isFromPower)
    {
        if (owner.Creature.CombatState is not { } combatState
            || !owner.Creature.IsAlive
            || CombatManager.Instance.IsOverOrEnding)
        {
            return;
        }

        List<CardModel> choices =
        [
            combatState.CreateCard<Debug>(owner),
            combatState.CreateCard<Batch>(owner),
            combatState.CreateCard<Decompile>(owner),
            combatState.CreateCard<ByteShift>(owner)
        ];

        var prefs = new CardSelectorPrefs(SelectionScreenPrompt, 1);
        var chosen = (await CardSelectCmd.FromSimpleGrid(choiceContext, choices, owner, prefs)).FirstOrDefault();
        if (chosen is null || !owner.Creature.IsAlive || CombatManager.Instance.IsOverOrEnding)
            return;

        await AutomatonMechanics.AddGeneratedCardToHandOrDiscardAsync(chosen, owner);
    }

    protected override void OnUpgrade()
    {
        EnergyCost.UpgradeBy(-1);
    }
}

/// <summary>
/// Sentient Form (Verify, Rare, 3 cost, Power, Ethereal; Upgrade removes Ethereal):
/// Whenever you draw a Function, increase all numbers on it by 1 except cost.
/// </summary>
public sealed class Verify() : BronzeCard(3, CardType.Power, CardRarity.Rare, TargetType.Self)
{
    public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Ethereal];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        FunctionHoverTip,
        HoverTipFactory.FromPower<VerifyPower>()
    ];

    public override async Task ExecuteEffectAsync(
        PlayerChoiceContext choiceContext,
        Player owner,
        Creature? target,
        CardPlay? cardPlay,
        CardModel? sourceCard,
        bool isFromPower)
    {
        if (!owner.Creature.IsAlive || CombatManager.Instance.IsOverOrEnding)
            return;

        await PowerCmd.Apply<VerifyPower>(
            choiceContext,
            owner.Creature,
            1m,
            owner.Creature,
            isFromPower ? null : sourceCard);
    }

    protected override void OnUpgrade()
    {
        RemoveKeyword(CardKeyword.Ethereal);
    }
}

/// <summary>
/// Virus (Rare, 1 cost, Exhaust):
/// Deal 4 (6) damage. Discard your Hand and add a Minor Beam (Minor Beam+) to your Hand for each card discarded.
/// </summary>
public sealed class Virus() : BronzeCard(1, CardType.Attack, CardRarity.Rare, TargetType.AnyEnemy)
{
    public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Exhaust];

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new DamageVar(4m, ValueProp.Move)
    ];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromCard<MinorBeam>(upgrade: IsUpgraded)
    ];

    public override async Task ExecuteEffectAsync(
        PlayerChoiceContext choiceContext,
        Player owner,
        Creature? target,
        CardPlay? cardPlay,
        CardModel? sourceCard,
        bool isFromPower)
    {
        if (owner.PlayerCombatState is not { } pcs
            || owner.Creature.CombatState is not { } combatState
            || !owner.Creature.IsAlive
            || CombatManager.Instance.IsOverOrEnding)
        {
            return;
        }

        await DealDamageAsync(choiceContext, owner, target, cardPlay, sourceCard, isFromPower, DynamicVars.Damage.BaseValue);

        if (!owner.Creature.IsAlive || CombatManager.Instance.IsOverOrEnding)
            return;

        var toDiscard = pcs.Hand.Cards.Where(c => !ReferenceEquals(c, this)).ToList();
        int discardCount = toDiscard.Count;
        if (discardCount == 0)
            return;

        await CardCmd.Discard(choiceContext, toDiscard);

        for (int i = 0; i < discardCount; i++)
        {
            if (!owner.Creature.IsAlive || CombatManager.Instance.IsOverOrEnding)
                break;

            var beam = combatState.CreateCard<MinorBeam>(owner);
            if (IsUpgraded)
                CardCmd.Upgrade(beam);
            await AutomatonMechanics.AddGeneratedCardToHandOrDiscardAsync(beam, owner);
        }
    }

    protected override void OnUpgrade()
    {
        DynamicVars.Damage.UpgradeValueBy(2m);
    }
}
