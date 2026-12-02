using MegaCrit.Sts2.Core.CardSelection;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Cards;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.ValueProps;
using Packmaster.Powers;

namespace Packmaster.Cards.Prismatic;

// 1. Sword and Dagger — 1E Common Attack: Deal 7 dmg. Add 1 (+1) Shiv to hand.
public sealed class SwordAndDagger : PackmasterCard
{
    public SwordAndDagger() : base(1, CardType.Attack, CardRarity.Common, TargetType.AnyEnemy) { }

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new DamageVar(7m, ValueProp.Move),
        new CardsVar(1),
    ];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        ArgumentNullException.ThrowIfNull(cardPlay.Target);
        await DamageCmd.Attack(DynamicVars.Damage.BaseValue)
            .FromCard(this, cardPlay)
            .Targeting(cardPlay.Target)
            .WithHitFx("vfx/vfx_attack_slash")
            .Execute(choiceContext);

        if (CombatState is not null)
        {
            for (int i = 0; i < DynamicVars.Cards.IntValue; i++)
            {
                var shiv = CombatState.CreateCard<Shiv>(Owner);
                await CardPileCmd.AddGeneratedCardToCombat(shiv, PileType.Hand, Owner);
            }
        }
    }

    protected override void OnUpgrade() => DynamicVars.Cards.UpgradeValueBy(1m);
}

// 2. Prismatic Barrier — 1E Common Skill: Gain 7 (+2) Block. If you played a different-color card this turn, gain 2 (+1) Plating and Exhaust.
public sealed class PrismaticBarrier : PackmasterCard
{
    private bool _exhaustThisPlay;

    public PrismaticBarrier() : base(1, CardType.Skill, CardRarity.Common, TargetType.Self) { }

    public override bool GainsBlock => true;
    protected override bool ShouldGlowGoldInternal => PrismaticHelper.HasPlayedDifferentColorThisTurn(Owner);

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new BlockVar(7m, ValueProp.Move),
        new DynamicVar("PlatingGain", 2m),
    ];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        _exhaustThisPlay = false;
        await CreatureCmd.GainBlock(Owner.Creature, DynamicVars.Block, cardPlay);
        if (PrismaticHelper.HasPlayedDifferentColorThisTurn(Owner))
        {
            await PowerCmd.Apply<PlatingPower>(choiceContext, Owner.Creature, DynamicVars["PlatingGain"].BaseValue, Owner.Creature, this);
            _exhaustThisPlay = true;
        }
    }

    public override async Task AfterCardPlayed(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (cardPlay.Card == this && _exhaustThisPlay)
        {
            _exhaustThisPlay = false;
            await CardCmd.Exhaust(choiceContext, this);
        }
    }

    protected override void OnUpgrade()
    {
        DynamicVars.Block.UpgradeValueBy(2m);
        DynamicVars["PlatingGain"].UpgradeValueBy(1m);
    }
}

// 3. Grab Bag — 1E (0E) Common Skill: Add 4 random different-color cards to hand. Exhaust.
public sealed class GrabBag : PackmasterCard
{
    public GrabBag() : base(1, CardType.Skill, CardRarity.Common, TargetType.Self) { }

    public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Exhaust];
    protected override IEnumerable<DynamicVar> CanonicalVars => [new CardsVar(4)];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (CombatState is null)
            return;

        var cards = PrismaticHelper.GetRandomDifferentColorCards(Owner, CombatState, DynamicVars.Cards.IntValue);
        foreach (var c in cards)
        {
            await CardPileCmd.AddGeneratedCardToCombat(c, PileType.Hand, Owner);
        }
    }

    protected override void OnUpgrade() => EnergyCost.UpgradeBy(-1);
}

// 4. Shimmering Strike — 1E Uncommon Attack: Deal 6 dmg. +1 (+1) dmg per different-color card played this combat.
public sealed class ShimmeringStrike : PackmasterCard
{
    public ShimmeringStrike() : base(1, CardType.Attack, CardRarity.Uncommon, TargetType.AnyEnemy) { }

    protected override HashSet<CardTag> CanonicalTags => [CardTag.Strike];

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new CalculationBaseVar(6m),
        new ExtraDamageVar(1m),
        new CalculatedDamageVar(ValueProp.Move).WithMultiplier((card, _) =>
            PrismaticHelper.CountDifferentColorPlayedThisCombat(card.Owner)),
    ];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        ArgumentNullException.ThrowIfNull(cardPlay.Target);
        await DamageCmd.Attack(DynamicVars.CalculatedDamage)
            .FromCard(this, cardPlay)
            .Targeting(cardPlay.Target)
            .WithHitFx("vfx/vfx_attack_slash")
            .Execute(choiceContext);
    }

    protected override void OnUpgrade() => DynamicVars.ExtraDamage.UpgradeValueBy(1m);
}

// 5. Exotic Knowledge — 1E Uncommon Skill: Draw 2 cards. If you played a different-color card this turn, draw 2 (+1) more.
public sealed class ExoticKnowledge : PackmasterCard
{
    public ExoticKnowledge() : base(1, CardType.Skill, CardRarity.Uncommon, TargetType.Self) { }

    protected override bool ShouldGlowGoldInternal => PrismaticHelper.HasPlayedDifferentColorThisTurn(Owner);

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new CardsVar(2),
        new DynamicVar("ExtraDraw", 2m),
    ];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        int draw = DynamicVars.Cards.IntValue;
        if (PrismaticHelper.HasPlayedDifferentColorThisTurn(Owner))
        {
            draw += DynamicVars["ExtraDraw"].IntValue;
        }
        await CardPileCmd.Draw(choiceContext, draw, Owner);
    }

    protected override void OnUpgrade() => DynamicVars["ExtraDraw"].UpgradeValueBy(1m);
}

// 6. Choice Cut — 2E Uncommon Skill: Choose Uppercut, Sunder, Predator, or Celestial Might (+ when upgraded) to add to hand. Costs 0 this turn. Exhaust.
public sealed class ChoiceCut : PackmasterCard
{
    public ChoiceCut() : base(2, CardType.Skill, CardRarity.Uncommon, TargetType.Self) { }

    public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Exhaust];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (CombatState is null)
            return;

        var options = new CardModel[]
        {
            CombatState.CreateCard<Uppercut>(Owner),
            CombatState.CreateCard<Sunder>(Owner),
            CombatState.CreateCard<Predator>(Owner),
            CombatState.CreateCard<CelestialMight>(Owner),
        };

        if (IsUpgraded)
        {
            foreach (var o in options)
            {
                CardCmd.Upgrade(o);
            }
        }

        var prefs = new CardSelectorPrefs(new LocString("cards", $"{Id.Entry}.title"), 1);
        var chosen = (await CardSelectCmd.FromSimpleGrid(choiceContext, options, Owner, prefs)).FirstOrDefault();
        if (chosen is not null)
        {
            chosen.EnergyCost.SetThisTurnOrUntilPlayed(0);
            await CardPileCmd.AddGeneratedCardToCombat(chosen, PileType.Hand, Owner);
        }
    }

    protected override void OnUpgrade() { }
}

// 7. Quirion Dryad — 2E (1E) Uncommon Power: First time you play each color of card this combat, gain 1 Str and 1 Dex.
public sealed class QuirionDryad : PackmasterCard
{
    public QuirionDryad() : base(2, CardType.Power, CardRarity.Uncommon, TargetType.Self) { }

    protected override IEnumerable<DynamicVar> CanonicalVars => [new DynamicVar("StatsGain", 1m)];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        await PowerCmd.Apply<QuirionDryadPower>(choiceContext, Owner.Creature, DynamicVars["StatsGain"].BaseValue, Owner.Creature, this);
    }

    protected override void OnUpgrade() => EnergyCost.UpgradeBy(-1);
}

// 8. Many as One — 2E Rare Attack: Deal 10 (+4) dmg. Put all different-color cards from Discard into Hand.
public sealed class ManyAsOne : PackmasterCard
{
    public ManyAsOne() : base(2, CardType.Attack, CardRarity.Rare, TargetType.AnyEnemy) { }

    protected override IEnumerable<DynamicVar> CanonicalVars => [new DamageVar(10m, ValueProp.Move)];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        ArgumentNullException.ThrowIfNull(cardPlay.Target);
        await DamageCmd.Attack(DynamicVars.Damage.BaseValue)
            .FromCard(this, cardPlay)
            .Targeting(cardPlay.Target)
            .WithHitFx("vfx/vfx_attack_blunt")
            .Execute(choiceContext);

        if (Owner.PlayerCombatState is { } pcs)
        {
            var offColor = pcs.DiscardPile.Cards.Where(c => PrismaticHelper.IsDifferentColor(c, Owner)).ToList();
            foreach (var c in offColor)
            {
                await CardPileCmd.Add(c, PileType.Hand);
            }
        }
    }

    protected override void OnUpgrade() => DynamicVars.Damage.UpgradeValueBy(4m);
}

// 9. Premium Selection — 1E Rare Skill: Choose 1 of 3 (+1) random different-color Rare cards to add to hand. Costs 0 this turn. Exhaust.
public sealed class PremiumSelection : PackmasterCard
{
    public PremiumSelection() : base(1, CardType.Skill, CardRarity.Rare, TargetType.Self) { }

    public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Exhaust];
    protected override IEnumerable<DynamicVar> CanonicalVars => [new CardsVar(3)];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (CombatState is null)
            return;

        var choices = PrismaticHelper.GetRandomDifferentColorCards(
            Owner, CombatState, DynamicVars.Cards.IntValue, rarityFilter: CardRarity.Rare, distinct: true);
        if (choices.Count == 0)
            return;

        CardModel? chosen = choices.Count <= 3
            ? await CardSelectCmd.FromChooseACardScreen(choiceContext, choices, Owner, canSkip: false)
            : (await CardSelectCmd.FromSimpleGrid(choiceContext, choices, Owner, new CardSelectorPrefs(new LocString("cards", $"{Id.Entry}.title"), 1))).FirstOrDefault();
        if (chosen is not null)
        {
            chosen.EnergyCost.SetThisTurnOrUntilPlayed(0);
            await CardPileCmd.AddGeneratedCardToCombat(chosen, PileType.Hand, Owner);
        }
    }

    protected override void OnUpgrade() => DynamicVars.Cards.UpgradeValueBy(1m);
}

// 10. Flawless Prism — 2E Rare Power: At start of turn, add 1 (+1) random different-color Power card to hand.
public sealed class FlawlessPrism : PackmasterCard
{
    public FlawlessPrism() : base(2, CardType.Power, CardRarity.Rare, TargetType.Self) { }

    protected override IEnumerable<DynamicVar> CanonicalVars => [new CardsVar(1)];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        await PowerCmd.Apply<FlawlessPrismPower>(choiceContext, Owner.Creature, DynamicVars.Cards.BaseValue, Owner.Creature, this);
    }

    protected override void OnUpgrade() => DynamicVars.Cards.UpgradeValueBy(1m);
}
