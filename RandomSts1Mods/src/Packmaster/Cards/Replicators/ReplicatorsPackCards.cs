using Downfall.Core;
using MegaCrit.Sts2.Core.CardSelection;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.ValueProps;
using Packmaster.Core;
using Packmaster.Powers;

namespace Packmaster.Cards.Replicators;

// 1. Frontloaded Bash — 1E Common Attack: (Innate.) Deal 6 dmg. Deals 1 more dmg for every 3 cards in Draw pile.
public sealed class FrontloadedBash : PackmasterCard
{
    public FrontloadedBash() : base(1, CardType.Attack, CardRarity.Common, TargetType.AnyEnemy) { }

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new CalculationBaseVar(6m),
        new ExtraDamageVar(1m),
        new DynamicVar("Divisor", 3m),
        new CalculatedDamageVar(ValueProp.Move).WithMultiplier((card, _) =>
        {
            int drawCount = card.Owner?.PlayerCombatState?.DrawPile.Cards.Count ?? 0;
            return drawCount / 3;
        }),
    ];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        ArgumentNullException.ThrowIfNull(cardPlay.Target);
        await DamageCmd.Attack(DynamicVars.CalculatedDamage)
            .FromCard(this, cardPlay)
            .Targeting(cardPlay.Target)
            .WithHitFx("vfx/vfx_attack_blunt")
            .Execute(choiceContext);
    }

    protected override void OnUpgrade() => AddKeyword(CardKeyword.Innate);
}

// 2. Preparation — 1E Common Skill: Choose an Attack or Skill in hand. Add a copy to hand. Exhaust (removed on upgrade).
public sealed class Preparation : PackmasterCard
{
    public Preparation() : base(1, CardType.Skill, CardRarity.Common, TargetType.Self) { }

    public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Exhaust];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (CombatState is null || Owner.PlayerCombatState is not { } pcs)
            return;

        if (!pcs.Hand.Cards.Any(c => c.Type is CardType.Attack or CardType.Skill))
            return;

        var prefs = new CardSelectorPrefs(new MegaCrit.Sts2.Core.Localization.LocString("cards", $"{Id.Entry}.title"), 1);
        var selected = (await CardSelectCmd.FromHand(
            choiceContext, Owner, prefs,
            c => c.Type is CardType.Attack or CardType.Skill, this)).FirstOrDefault();

        if (selected is not null)
        {
            var copy = CombatState.CloneCard(selected);
            PackmasterCardModifiers.CopyModifiers(selected, copy);
            await CardPileCmd.AddGeneratedCardToCombat(copy, PileType.Hand, Owner);
        }
    }

    protected override void OnUpgrade() => RemoveKeyword(CardKeyword.Exhaust);
}

// 3. Small Adaptation — 1E Uncommon Skill: Gain 6 (+2) Block. Choose a non-Power card costing 0 or 1 in hand. Add a copy to hand.
public sealed class SmallAdaptation : PackmasterCard
{
    public SmallAdaptation() : base(1, CardType.Skill, CardRarity.Uncommon, TargetType.Self) { }

    public override bool GainsBlock => true;
    protected override IEnumerable<DynamicVar> CanonicalVars => [new BlockVar(6m, ValueProp.Move)];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        await CreatureCmd.GainBlock(Owner.Creature, DynamicVars.Block, cardPlay);

        if (CombatState is null || Owner.PlayerCombatState is not { } pcs)
            return;

        static bool IsEligible(CardModel c)
        {
            if (c.Type == CardType.Power)
                return false;
            int cost = c.EnergyCost.GetResolved();
            return cost is 0 or 1;
        }

        if (!pcs.Hand.Cards.Any(IsEligible))
            return;

        var prefs = new CardSelectorPrefs(new MegaCrit.Sts2.Core.Localization.LocString("cards", $"{Id.Entry}.title"), 1);
        var selected = (await CardSelectCmd.FromHand(choiceContext, Owner, prefs, IsEligible, this)).FirstOrDefault();
        if (selected is not null)
        {
            var copy = CombatState.CloneCard(selected);
            PackmasterCardModifiers.CopyModifiers(selected, copy);
            await CardPileCmd.AddGeneratedCardToCombat(copy, PileType.Hand, Owner);
        }
    }

    protected override void OnUpgrade() => DynamicVars.Block.UpgradeValueBy(2m);
}

// 4. Experimental Merge — 1E Uncommon Skill: Gain 9 (+3) Block. Shuffle Discard into Draw. Draw 1 card.
public sealed class ExperimentalMerge : PackmasterCard
{
    public ExperimentalMerge() : base(1, CardType.Skill, CardRarity.Uncommon, TargetType.Self) { }

    public override bool GainsBlock => true;

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new BlockVar(9m, ValueProp.Move),
        new CardsVar(1),
    ];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        await CreatureCmd.GainBlock(Owner.Creature, DynamicVars.Block, cardPlay);

        if (Owner.PlayerCombatState is { } pcs && pcs.DiscardPile.Cards.Count > 0)
        {
            int count = pcs.DiscardPile.Cards.Count;
            var toMove = pcs.DiscardPile.Cards.ToList();
            await CardPileCmd.Add(toMove, PileType.Draw, CardPilePosition.Random);
            await CardPileCmd.Shuffle(choiceContext, Owner);
            // Note: Shuffle calls ModifyShuffleOrder -> AfterShuffle with full DrawPile count,
            // which already feeds EnergyDrinkPower!
            _ = count;
        }

        await CardPileCmd.Draw(choiceContext, DynamicVars.Cards.BaseValue, Owner);
    }

    protected override void OnUpgrade() => DynamicVars.Block.UpgradeValueBy(3m);
}

// 5. Exhaustive Work — 0E Uncommon Skill: Draw 1 (+1) card. Choose a card in hand; Exhaust it and shuffle a copy into Draw.
public sealed class ExhaustiveWork : PackmasterCard
{
    public ExhaustiveWork() : base(0, CardType.Skill, CardRarity.Uncommon, TargetType.Self) { }

    protected override IEnumerable<DynamicVar> CanonicalVars => [new CardsVar(1)];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        await CardPileCmd.Draw(choiceContext, DynamicVars.Cards.BaseValue, Owner);

        if (CombatState is null || Owner.PlayerCombatState is not { } pcs || pcs.Hand.Cards.Count == 0)
            return;

        var prefs = new CardSelectorPrefs(CardSelectorPrefs.ExhaustSelectionPrompt, 1);
        var selected = (await CardSelectCmd.FromHand(choiceContext, Owner, prefs, null, this)).FirstOrDefault();
        if (selected is not null)
        {
            var copy = CombatState.CloneCard(selected);
            PackmasterCardModifiers.CopyModifiers(selected, copy);
            await CardPileCmd.AddGeneratedCardToCombat(copy, PileType.Draw, Owner, CardPilePosition.Random);
            await CardCmd.Exhaust(choiceContext, selected);
        }
    }

    protected override void OnUpgrade() => DynamicVars.Cards.UpgradeValueBy(1m);
}

// 6. Iterative Design — 1E Uncommon Power: Whenever you play a created card or Duplicate a card, gain 3 (+1) Block.
public sealed class IterativeDesign : PackmasterCard
{
    public IterativeDesign() : base(1, CardType.Power, CardRarity.Uncommon, TargetType.Self) { }

    protected override IEnumerable<DynamicVar> CanonicalVars => [new DynamicVar("BlockGain", 3m)];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        await PowerCmd.Apply<IterativeDesignPower>(choiceContext, Owner.Creature, DynamicVars["BlockGain"].BaseValue, Owner.Creature, this);
    }

    protected override void OnUpgrade() => DynamicVars["BlockGain"].UpgradeValueBy(1m);
}

// 7. Xpansion — X-cost Rare Skill: Gain X Duplication. Exhaust (removed on upgrade).
public sealed class Xpansion : PackmasterCard
{
    public Xpansion() : base(0, CardType.Skill, CardRarity.Rare, TargetType.Self) { }

    protected override bool HasEnergyCostX => true;
    public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Exhaust];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        int x = ResolveEnergyXValue();
        if (x > 0)
        {
            await PowerCmd.Apply<DuplicationPackmasterPower>(choiceContext, Owner.Creature, x, Owner.Creature, this);
        }
    }

    protected override void OnUpgrade() => RemoveKeyword(CardKeyword.Exhaust);
}

// 8. Reduce Overhead — 3E (2E) Rare Attack: Exhaust ALL cards that have duplicates. Deal 7 dmg for each Exhausted. Exhaust.
public sealed class ReduceOverhead : PackmasterCard
{
    public ReduceOverhead() : base(3, CardType.Attack, CardRarity.Rare, TargetType.AnyEnemy) { }

    public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Exhaust];
    protected override IEnumerable<DynamicVar> CanonicalVars => [new DamageVar(7m, ValueProp.Move)];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        ArgumentNullException.ThrowIfNull(cardPlay.Target);
        if (Owner.PlayerCombatState is not { } pcs)
            return;

        var allCards = pcs.DrawPile.Cards
            .Concat(pcs.Hand.Cards)
            .Concat(pcs.DiscardPile.Cards)
            .Where(c => c != this)
            .ToList();

        var duplicateIds = allCards
            .GroupBy(c => c.Id)
            .Where(g => g.Count() > 1)
            .Select(g => g.Key)
            .ToHashSet();

        var toExhaust = allCards.Where(c => duplicateIds.Contains(c.Id)).ToList();
        foreach (var card in toExhaust)
        {
            await CardCmd.Exhaust(choiceContext, card);
            if (cardPlay.Target.IsAlive)
            {
                await DamageCmd.Attack(DynamicVars.Damage.BaseValue)
                    .FromCard(this, cardPlay)
                    .Targeting(cardPlay.Target)
                    .WithHitFx("vfx/vfx_attack_blunt")
                    .Execute(choiceContext);
            }
        }
    }

    protected override void OnUpgrade() => EnergyCost.UpgradeBy(-1);
}

// 9. Magic Hand — 1E Rare Skill: Choose 1 of 3 unique cards from your master deck to add to hand. (It Exhausts unless upgraded.) Exhaust.
public sealed class MagicHand : PackmasterCard
{
    public MagicHand() : base(1, CardType.Skill, CardRarity.Rare, TargetType.Self) { }

    public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Exhaust];
    protected override IEnumerable<DynamicVar> CanonicalVars => [new CardsVar(3)];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (CombatState is null)
            return;

        var uniqueDeck = Owner.Deck.Cards
            .GroupBy(c => c.Id)
            .Select(g => g.First())
            .ToList();

        if (uniqueDeck.Count == 0)
            return;

        var rng = Owner.RunState.Rng.CombatCardGeneration;
        var pool = new List<CardModel>(uniqueDeck);
        var choices = new List<CardModel>();
        int count = Math.Min(DynamicVars.Cards.IntValue, pool.Count);
        for (int i = 0; i < count; i++)
        {
            int idx = rng.NextInt(pool.Count);
            var clone = CombatState.CloneCard(pool[idx]);
            PackmasterCardModifiers.CopyModifiers(pool[idx], clone);
            pool.RemoveAt(idx);
            if (!IsUpgraded)
            {
                clone.AddKeyword(CardKeyword.Exhaust);
            }
            choices.Add(clone);
        }

        var chosen = await CardSelectCmd.FromChooseACardScreen(choiceContext, choices, Owner, canSkip: false);
        if (chosen is not null)
        {
            await CardPileCmd.AddGeneratedCardToCombat(chosen, PileType.Hand, Owner);
        }
    }

    protected override void OnUpgrade() { }
}

// 10. Energy Drink — 2E (1E) Rare Power: Gain 8 Temp HP. Gain 1 Duplication for every 10 cards shuffled into Draw pile.
public sealed class EnergyDrink : PackmasterCard
{
    public EnergyDrink() : base(2, CardType.Power, CardRarity.Rare, TargetType.Self) { }

    protected override IEnumerable<DynamicVar> CanonicalVars => [new DynamicVar("TempHp", 8m)];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        await PowerCmd.Apply<DownfallTempHpPower>(choiceContext, Owner.Creature, DynamicVars["TempHp"].BaseValue, Owner.Creature, this);
        await PowerCmd.Apply<EnergyDrinkPower>(choiceContext, Owner.Creature, 1m, Owner.Creature, this);
    }

    protected override void OnUpgrade() => EnergyCost.UpgradeBy(-1);
}
