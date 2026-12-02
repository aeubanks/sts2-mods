using MegaCrit.Sts2.Core.CardSelection;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.ValueProps;
using Packmaster.Powers;
using VanillaCards = MegaCrit.Sts2.Core.Models.Cards;

namespace Packmaster.Cards.Status;

// 1. Wild Strike — 1E Common Attack: Deal 12 (+5) dmg. Shuffle a Wound into your Draw pile.
public sealed class PmWildStrike : PackmasterCard
{
    public PmWildStrike() : base(1, CardType.Attack, CardRarity.Common, TargetType.AnyEnemy) { }
    protected override HashSet<CardTag> CanonicalTags => [CardTag.Strike];
    protected override IEnumerable<DynamicVar> CanonicalVars => [new DamageVar(12m, ValueProp.Move)];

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
            var wound = CombatState.CreateCard<VanillaCards.Wound>(Owner);
            await CardPileCmd.AddGeneratedCardToCombat(wound, PileType.Draw, Owner, CardPilePosition.Random);
        }
    }

    protected override void OnUpgrade() => DynamicVars.Damage.UpgradeValueBy(5m);
}

// 2. TURBO — 0E Common Skill: Gain 2 (+1) Energy. Add a Void into your Discard pile.
public sealed class PmTurbo : PackmasterCard
{
    public PmTurbo() : base(0, CardType.Skill, CardRarity.Common, TargetType.Self) { }
    protected override string? VanillaPortraitOverride => ModelDb.Card<VanillaCards.Turbo>().PortraitPath;
    protected override IEnumerable<DynamicVar> CanonicalVars => [new EnergyVar(2)];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        await PlayerCmd.GainEnergy(DynamicVars.Energy.IntValue, Owner);
        if (CombatState is not null)
        {
            var v = CombatState.CreateCard<VanillaCards.Void>(Owner);
            await CardPileCmd.AddGeneratedCardToCombat(v, PileType.Discard, Owner);
        }
    }

    protected override void OnUpgrade() => DynamicVars.Energy.UpgradeValueBy(1m);
}

// 3. True Grit — 1E Common Skill: Gain 7 (+2) Block. Exhaust 1 random (chosen) card from hand.
public sealed class PmTrueGrit : PackmasterCard
{
    public PmTrueGrit() : base(1, CardType.Skill, CardRarity.Common, TargetType.Self) { }
    protected override string? VanillaPortraitOverride => ModelDb.Card<VanillaCards.TrueGrit>().PortraitPath;
    public override bool GainsBlock => true;
    protected override IEnumerable<DynamicVar> CanonicalVars => [new BlockVar(7m, ValueProp.Move)];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        await CreatureCmd.GainBlock(Owner.Creature, DynamicVars.Block, cardPlay);
        if (Owner.PlayerCombatState is not { } pcs)
            return;

        var hand = pcs.Hand.Cards.Where(c => c != this).ToList();
        if (hand.Count == 0)
            return;

        CardModel? picked;
        if (IsUpgraded)
        {
            var prefs = new CardSelectorPrefs(new LocString("cards", $"{Id.Entry}.title"), 1);
            picked = (await CardSelectCmd.FromHand(choiceContext, Owner, prefs, null, this)).FirstOrDefault();
        }
        else
        {
            picked = hand[Owner.RunState.Rng.CombatCardSelection.NextInt(hand.Count)];
        }

        if (picked is not null)
        {
            await CardCmd.Exhaust(choiceContext, picked);
        }
    }

    protected override void OnUpgrade() => DynamicVars.Block.UpgradeValueBy(2m);
}

// 4. Reckless Charge — 0E Uncommon Attack: Deal 7 (+3) dmg. Shuffle a Dazed into your Draw pile.
public sealed class PmRecklessCharge : PackmasterCard
{
    public PmRecklessCharge() : base(0, CardType.Attack, CardRarity.Uncommon, TargetType.AnyEnemy) { }
    protected override IEnumerable<DynamicVar> CanonicalVars => [new DamageVar(7m, ValueProp.Move)];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        ArgumentNullException.ThrowIfNull(cardPlay.Target);
        await DamageCmd.Attack(DynamicVars.Damage.BaseValue)
            .FromCard(this, cardPlay)
            .Targeting(cardPlay.Target)
            .WithHitFx("vfx/vfx_attack_blunt")
            .Execute(choiceContext);

        if (CombatState is not null)
        {
            var dazed = CombatState.CreateCard<VanillaCards.Dazed>(Owner);
            await CardPileCmd.AddGeneratedCardToCombat(dazed, PileType.Draw, Owner, CardPilePosition.Random);
        }
    }

    protected override void OnUpgrade() => DynamicVars.Damage.UpgradeValueBy(3m);
}

// 5. Power Through — 1E Uncommon Skill: Add 2 Wounds into your hand. Gain 15 (+5) Block.
public sealed class PmPowerThrough : PackmasterCard
{
    public PmPowerThrough() : base(1, CardType.Skill, CardRarity.Uncommon, TargetType.Self) { }
    public override bool GainsBlock => true;
    protected override IEnumerable<DynamicVar> CanonicalVars => [new BlockVar(15m, ValueProp.Move)];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (CombatState is not null)
        {
            for (int i = 0; i < 2; i++)
            {
                var wound = CombatState.CreateCard<VanillaCards.Wound>(Owner);
                await CardPileCmd.AddGeneratedCardToCombat(wound, PileType.Hand, Owner);
            }
        }
        await CreatureCmd.GainBlock(Owner.Creature, DynamicVars.Block, cardPlay);
    }

    protected override void OnUpgrade() => DynamicVars.Block.UpgradeValueBy(5m);
}

// 6. Overclock — 0E Uncommon Skill: Draw 2 (+1) cards. Add a Burn into your Discard pile.
public sealed class PmOverclock : PackmasterCard
{
    public PmOverclock() : base(0, CardType.Skill, CardRarity.Uncommon, TargetType.Self) { }
    protected override string? VanillaPortraitOverride => ModelDb.Card<VanillaCards.Overclock>().PortraitPath;
    protected override IEnumerable<DynamicVar> CanonicalVars => [new CardsVar(2)];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        await CardPileCmd.Draw(choiceContext, DynamicVars.Cards.BaseValue, Owner);
        if (CombatState is not null)
        {
            var burn = CombatState.CreateCard<VanillaCards.Burn>(Owner);
            await CardPileCmd.AddGeneratedCardToCombat(burn, PileType.Discard, Owner);
        }
    }

    protected override void OnUpgrade() => DynamicVars.Cards.UpgradeValueBy(1m);
}

// 7. Evolve — 1E Uncommon Power: Whenever you draw a Status card, draw 1 (+1) card(s).
public sealed class PmEvolve : PackmasterCard
{
    public PmEvolve() : base(1, CardType.Power, CardRarity.Uncommon, TargetType.Self) { }
    protected override IEnumerable<DynamicVar> CanonicalVars => [new CardsVar(1)];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        await PowerCmd.Apply<PmEvolvePower>(choiceContext, Owner.Creature, DynamicVars.Cards.BaseValue, Owner.Creature, this);
    }

    protected override void OnUpgrade() => DynamicVars.Cards.UpgradeValueBy(1m);
}

// 8. Fire Breathing — 1E Uncommon Power: Whenever you draw a Status or Curse card, deal 6 (+4) dmg to ALL enemies.
public sealed class PmFireBreathing : PackmasterCard
{
    public PmFireBreathing() : base(1, CardType.Power, CardRarity.Uncommon, TargetType.Self) { }
    protected override IEnumerable<DynamicVar> CanonicalVars => [new DynamicVar("FireDmg", 6m)];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        await PowerCmd.Apply<PmFireBreathingPower>(choiceContext, Owner.Creature, DynamicVars["FireDmg"].BaseValue, Owner.Creature, this);
    }

    protected override void OnUpgrade() => DynamicVars["FireDmg"].UpgradeValueBy(4m);
}

// 9. Immolate — 2E Rare Attack All: Deal 21 (+7) dmg to ALL enemies. Add a Burn into your Discard pile.
public sealed class PmImmolate : PackmasterCard
{
    public PmImmolate() : base(2, CardType.Attack, CardRarity.Rare, TargetType.AllEnemies) { }
    protected override IEnumerable<DynamicVar> CanonicalVars => [new DamageVar(21m, ValueProp.Move)];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (CombatState is null)
            return;

        await DamageCmd.Attack(DynamicVars.Damage.BaseValue)
            .FromCard(this, cardPlay)
            .TargetingAllOpponents(CombatState)
            .WithHitFx("vfx/vfx_attack_blunt")
            .Execute(choiceContext);

        var burn = CombatState.CreateCard<VanillaCards.Burn>(Owner);
        await CardPileCmd.AddGeneratedCardToCombat(burn, PileType.Discard, Owner);
    }

    protected override void OnUpgrade() => DynamicVars.Damage.UpgradeValueBy(7m);
}

// 10. Darker Embrace — 1E Rare Power: Whenever a card is Exhausted, draw 1 (+1) card(s).
public sealed class DarkerEmbrace : PackmasterCard
{
    public DarkerEmbrace() : base(1, CardType.Power, CardRarity.Rare, TargetType.Self) { }
    protected override IEnumerable<DynamicVar> CanonicalVars => [new CardsVar(1)];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        await PowerCmd.Apply<DarkEmbracePower>(choiceContext, Owner.Creature, DynamicVars.Cards.BaseValue, Owner.Creature, this);
    }

    protected override void OnUpgrade() => DynamicVars.Cards.UpgradeValueBy(1m);
}
