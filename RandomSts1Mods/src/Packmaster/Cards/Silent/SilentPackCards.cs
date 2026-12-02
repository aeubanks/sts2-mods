using MegaCrit.Sts2.Core.CardSelection;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.ValueProps;
using Packmaster.Core;
using Packmaster.Powers;
using VanillaCards = MegaCrit.Sts2.Core.Models.Cards;

namespace Packmaster.Cards.Silent;

// 1. Blade Dance — 1E Common Skill: Add 3 (+1) Shivs into your hand.
public sealed class PmBladeDance : PackmasterCard
{
    public PmBladeDance() : base(1, CardType.Skill, CardRarity.Common, TargetType.Self) { }
    protected override string? VanillaPortraitOverride => ModelDb.Card<VanillaCards.BladeDance>().PortraitPath;
    protected override IEnumerable<DynamicVar> CanonicalVars => [new CardsVar(3)];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (CombatState is null)
            return;

        int count = DynamicVars.Cards.IntValue;
        for (int i = 0; i < count; i++)
        {
            var shiv = CombatState.CreateCard<VanillaCards.Shiv>(Owner);
            await CardPileCmd.AddGeneratedCardToCombat(shiv, PileType.Hand, Owner);
        }
    }

    protected override void OnUpgrade() => DynamicVars.Cards.UpgradeValueBy(1m);
}

// 2. Prepared — 0E Common Skill: Draw 1 (+1) card(s). Discard 1 (+1) card(s).
public sealed class PmPrepared : PackmasterCard
{
    public PmPrepared() : base(0, CardType.Skill, CardRarity.Common, TargetType.Self) { }
    protected override string? VanillaPortraitOverride => ModelDb.Card<VanillaCards.Prepared>().PortraitPath;
    protected override IEnumerable<DynamicVar> CanonicalVars => [new CardsVar(1)];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        await CardPileCmd.Draw(choiceContext, DynamicVars.Cards.BaseValue, Owner);
        if (Owner.PlayerCombatState is not { } pcs || pcs.Hand.Cards.Count == 0)
            return;

        int count = Math.Min(DynamicVars.Cards.IntValue, pcs.Hand.Cards.Count);
        var prefs = new CardSelectorPrefs(new LocString("cards", $"{Id.Entry}.title"), count);
        var chosen = (await CardSelectCmd.FromHand(choiceContext, Owner, prefs, null, this)).ToList();
        if (chosen.Count > 0)
        {
            await CardCmd.Discard(choiceContext, chosen);
        }
    }

    protected override void OnUpgrade() => DynamicVars.Cards.UpgradeValueBy(1m);
}

// 3. Sneaky Strike — 2E Common Attack: Deal 12 (+4) dmg. If you discarded a card this turn, gain 2 Energy.
public sealed class PmSneakyStrike : PackmasterCard
{
    public PmSneakyStrike() : base(2, CardType.Attack, CardRarity.Common, TargetType.AnyEnemy) { }
    protected override HashSet<CardTag> CanonicalTags => [CardTag.Strike];
    protected override IEnumerable<DynamicVar> CanonicalVars => [new DamageVar(12m, ValueProp.Move), new EnergyVar(2)];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        ArgumentNullException.ThrowIfNull(cardPlay.Target);
        await DamageCmd.Attack(DynamicVars.Damage.BaseValue)
            .FromCard(this, cardPlay)
            .Targeting(cardPlay.Target)
            .WithHitFx("vfx/vfx_attack_slash")
            .Execute(choiceContext);

        if (PackmasterCombatTrackers.HasDiscardedThisTurn(Owner))
        {
            await PlayerCmd.GainEnergy(DynamicVars.Energy.IntValue, Owner);
        }
    }

    protected override void OnUpgrade() => DynamicVars.Damage.UpgradeValueBy(4m);
}

// 4. Cloak and Dagger — 1E Common Skill: Gain 6 Block. Add 1 (+1) Shiv(s) into hand.
public sealed class PmCloakAndDagger : PackmasterCard
{
    public PmCloakAndDagger() : base(1, CardType.Skill, CardRarity.Common, TargetType.Self) { }
    protected override string? VanillaPortraitOverride => ModelDb.Card<VanillaCards.CloakAndDagger>().PortraitPath;
    public override bool GainsBlock => true;
    protected override IEnumerable<DynamicVar> CanonicalVars => [new BlockVar(6m, ValueProp.Move), new CardsVar(1)];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        await CreatureCmd.GainBlock(Owner.Creature, DynamicVars.Block, cardPlay);
        if (CombatState is null)
            return;

        int count = DynamicVars.Cards.IntValue;
        for (int i = 0; i < count; i++)
        {
            var shiv = CombatState.CreateCard<VanillaCards.Shiv>(Owner);
            await CardPileCmd.AddGeneratedCardToCombat(shiv, PileType.Hand, Owner);
        }
    }

    protected override void OnUpgrade() => DynamicVars.Cards.UpgradeValueBy(1m);
}

// 5. Calculated Gamble — 0E Uncommon Skill: Discard your hand, then draw that many cards. Exhaust (removed on upgrade).
public sealed class PmCalculatedGamble : PackmasterCard
{
    public PmCalculatedGamble() : base(0, CardType.Skill, CardRarity.Uncommon, TargetType.Self) { }
    protected override string? VanillaPortraitOverride => ModelDb.Card<VanillaCards.CalculatedGamble>().PortraitPath;
    public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Exhaust];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (Owner.PlayerCombatState is not { } pcs)
            return;

        var toDiscard = pcs.Hand.Cards.Where(c => c != this).ToList();
        if (toDiscard.Count > 0)
        {
            await CardCmd.Discard(choiceContext, toDiscard);
            await CardPileCmd.Draw(choiceContext, toDiscard.Count, Owner);
        }
    }

    protected override void OnUpgrade() => RemoveKeyword(CardKeyword.Exhaust);
}

// 6. Leg Sweep — 2E Uncommon Skill: Apply 2 (+1) Weak. Gain 11 (+3) Block.
public sealed class PmLegSweep : PackmasterCard
{
    public PmLegSweep() : base(2, CardType.Skill, CardRarity.Uncommon, TargetType.AnyEnemy) { }
    protected override string? VanillaPortraitOverride => ModelDb.Card<VanillaCards.LegSweep>().PortraitPath;
    public override bool GainsBlock => true;
    protected override IEnumerable<DynamicVar> CanonicalVars => [new PowerVar<WeakPower>(2m), new BlockVar(11m, ValueProp.Move)];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        ArgumentNullException.ThrowIfNull(cardPlay.Target);
        await PowerCmd.Apply<WeakPower>(choiceContext, cardPlay.Target, DynamicVars.Weak.BaseValue, Owner.Creature, this);
        await CreatureCmd.GainBlock(Owner.Creature, DynamicVars.Block, cardPlay);
    }

    protected override void OnUpgrade()
    {
        DynamicVars.Weak.UpgradeValueBy(1m);
        DynamicVars.Block.UpgradeValueBy(3m);
    }
}

// 7. Choke — 2E Uncommon Attack: Deal 12 dmg. Whenever you play a card this turn, target loses 3 (+2) HP.
public sealed class PmChoke : PackmasterCard
{
    public PmChoke() : base(2, CardType.Attack, CardRarity.Uncommon, TargetType.AnyEnemy) { }
    protected override IEnumerable<DynamicVar> CanonicalVars => [new DamageVar(12m, ValueProp.Move), new DynamicVar("ChokeAmt", 3m)];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        ArgumentNullException.ThrowIfNull(cardPlay.Target);
        await DamageCmd.Attack(DynamicVars.Damage.BaseValue)
            .FromCard(this, cardPlay)
            .Targeting(cardPlay.Target)
            .WithHitFx("vfx/vfx_attack_slash")
            .Execute(choiceContext);

        if (cardPlay.Target.IsAlive)
        {
            await PowerCmd.Apply<PmChokePower>(choiceContext, cardPlay.Target, DynamicVars["ChokeAmt"].BaseValue, Owner.Creature, this);
        }
    }

    protected override void OnUpgrade() => DynamicVars["ChokeAmt"].UpgradeValueBy(2m);
}

// 8. Footwork — 1E Uncommon Power: Gain 2 (+1) Dexterity.
public sealed class PmFootwork : PackmasterCard
{
    public PmFootwork() : base(1, CardType.Power, CardRarity.Uncommon, TargetType.Self) { }
    protected override string? VanillaPortraitOverride => ModelDb.Card<VanillaCards.Footwork>().PortraitPath;
    protected override IEnumerable<DynamicVar> CanonicalVars => [new PowerVar<DexterityPower>(2m)];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        await PowerCmd.Apply<DexterityPower>(choiceContext, Owner.Creature, DynamicVars.Dexterity.BaseValue, Owner.Creature, this);
    }

    protected override void OnUpgrade() => DynamicVars.Dexterity.UpgradeValueBy(1m);
}

// 9. Bullet Time — 3 (-1) E Rare Skill: You cannot draw cards this turn. Reduce cost of all cards in hand to 0 this turn.
public sealed class PmBulletTime : PackmasterCard
{
    public PmBulletTime() : base(3, CardType.Skill, CardRarity.Rare, TargetType.Self) { }
    protected override string? VanillaPortraitOverride => ModelDb.Card<VanillaCards.BulletTime>().PortraitPath;

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        await PowerCmd.Apply<NoDrawPower>(choiceContext, Owner.Creature, 1m, Owner.Creature, this);
        if (Owner.PlayerCombatState is { } pcs)
        {
            foreach (var c in pcs.Hand.Cards)
            {
                if (c != this)
                {
                    c.EnergyCost.SetThisTurn(0);
                }
            }
        }
    }

    protected override void OnUpgrade() => EnergyCost.UpgradeBy(-1);
}

// 10. Storm of Steel — 1E Rare Skill: Discard your hand. Add 1 Shiv(+) into your hand for each card discarded.
public sealed class PmStormOfSteel : PackmasterCard
{
    public PmStormOfSteel() : base(1, CardType.Skill, CardRarity.Rare, TargetType.Self) { }
    protected override string? VanillaPortraitOverride => ModelDb.Card<VanillaCards.StormOfSteel>().PortraitPath;

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (Owner.PlayerCombatState is not { } pcs || CombatState is null)
            return;

        var toDiscard = pcs.Hand.Cards.Where(c => c != this).ToList();
        if (toDiscard.Count == 0)
            return;

        await CardCmd.Discard(choiceContext, toDiscard);
        for (int i = 0; i < toDiscard.Count; i++)
        {
            var shiv = CombatState.CreateCard<VanillaCards.Shiv>(Owner);
            if (IsUpgraded) CardCmd.Upgrade(shiv);
            await CardPileCmd.AddGeneratedCardToCombat(shiv, PileType.Hand, Owner);
        }
    }

    protected override void OnUpgrade() { }
}
