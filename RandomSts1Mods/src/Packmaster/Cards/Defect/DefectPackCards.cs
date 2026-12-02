using MegaCrit.Sts2.Core.CardSelection;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Orbs;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.ValueProps;
using VanillaCards = MegaCrit.Sts2.Core.Models.Cards;

namespace Packmaster.Cards.Defect;

// 1. Ball Lightning — 1E Common Attack: Deal 7 (+3) dmg. Channel 1 Lightning.
public sealed class PmBallLightning : PackmasterCard
{
    public PmBallLightning() : base(1, CardType.Attack, CardRarity.Common, TargetType.AnyEnemy) { }
    protected override string? VanillaPortraitOverride => ModelDb.Card<VanillaCards.BallLightning>().PortraitPath;
    protected override IEnumerable<DynamicVar> CanonicalVars => [new DamageVar(7m, ValueProp.Move)];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        ArgumentNullException.ThrowIfNull(cardPlay.Target);
        await DamageCmd.Attack(DynamicVars.Damage.BaseValue)
            .FromCard(this, cardPlay)
            .Targeting(cardPlay.Target)
            .WithHitFx("vfx/vfx_attack_blunt")
            .Execute(choiceContext);
        await OrbCmd.Channel<LightningOrb>(choiceContext, Owner);
    }

    protected override void OnUpgrade() => DynamicVars.Damage.UpgradeValueBy(3m);
}

// 2. Coolheaded — 1E Common Skill: Channel 1 Frost. Draw 1 (+1) card(s).
public sealed class PmCoolheaded : PackmasterCard
{
    public PmCoolheaded() : base(1, CardType.Skill, CardRarity.Common, TargetType.Self) { }
    protected override string? VanillaPortraitOverride => ModelDb.Card<VanillaCards.Coolheaded>().PortraitPath;
    protected override IEnumerable<DynamicVar> CanonicalVars => [new CardsVar(1)];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        await OrbCmd.Channel<FrostOrb>(choiceContext, Owner);
        await CardPileCmd.Draw(choiceContext, DynamicVars.Cards.BaseValue, Owner);
    }

    protected override void OnUpgrade() => DynamicVars.Cards.UpgradeValueBy(1m);
}

// 3. Hologram — 1E Common Skill: Gain 3 (+2) Block. Return a card from Discard to hand. Exhaust (removed on upgrade).
public sealed class PmHologram : PackmasterCard
{
    public PmHologram() : base(1, CardType.Skill, CardRarity.Common, TargetType.Self) { }
    protected override string? VanillaPortraitOverride => ModelDb.Card<VanillaCards.Hologram>().PortraitPath;
    public override bool GainsBlock => true;
    public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Exhaust];
    protected override IEnumerable<DynamicVar> CanonicalVars => [new BlockVar(3m, ValueProp.Move)];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        await CreatureCmd.GainBlock(Owner.Creature, DynamicVars.Block, cardPlay);
        if (Owner.PlayerCombatState is { } pcs && pcs.DiscardPile.Cards.Count > 0)
        {
            var prefs = new CardSelectorPrefs(new LocString("cards", $"{Id.Entry}.title"), 1);
            var chosen = (await CardSelectCmd.FromSimpleGrid(choiceContext, pcs.DiscardPile.Cards.ToList(), Owner, prefs)).FirstOrDefault();
            if (chosen is not null)
            {
                await CardPileCmd.Add(chosen, PileType.Hand);
            }
        }
    }

    protected override void OnUpgrade()
    {
        DynamicVars.Block.UpgradeValueBy(2m);
        RemoveKeyword(CardKeyword.Exhaust);
    }
}

// 4. Defragment — 1E Uncommon Power: Gain 1 (+1) Focus.
public sealed class PmDefragment : PackmasterCard
{
    public PmDefragment() : base(1, CardType.Power, CardRarity.Uncommon, TargetType.Self) { }
    protected override string? VanillaPortraitOverride => ModelDb.Card<VanillaCards.Defragment>().PortraitPath;
    protected override IEnumerable<DynamicVar> CanonicalVars => [new PowerVar<FocusPower>(1m)];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        await PowerCmd.Apply<FocusPower>(choiceContext, Owner.Creature, DynamicVars["FocusPower"].BaseValue, Owner.Creature, this);
    }

    protected override void OnUpgrade() => DynamicVars["FocusPower"].UpgradeValueBy(1m);
}

// 5. Capacitor — 1E Uncommon Power: Gain 2 (+1) Orb slots.
public sealed class PmCapacitor : PackmasterCard
{
    public PmCapacitor() : base(1, CardType.Power, CardRarity.Uncommon, TargetType.Self) { }
    protected override string? VanillaPortraitOverride => ModelDb.Card<VanillaCards.Capacitor>().PortraitPath;
    protected override IEnumerable<DynamicVar> CanonicalVars => [new DynamicVar("OrbSlots", 2m)];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        await OrbCmd.AddSlots(Owner, (int)DynamicVars["OrbSlots"].BaseValue);
    }

    protected override void OnUpgrade() => DynamicVars["OrbSlots"].UpgradeValueBy(1m);
}

// 6. Recursion — 1 (-1) E Common Skill: Evoke your next Orb, then Channel the Orb that was just Evoked.
public sealed class PmRecursion : PackmasterCard
{
    public PmRecursion() : base(1, CardType.Skill, CardRarity.Common, TargetType.Self) { }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (Owner.PlayerCombatState is not { } pcs)
            return;

        var front = pcs.OrbQueue.Orbs.FirstOrDefault();
        if (front is null)
            return;

        var replacement = (OrbModel)ModelDb.GetById<OrbModel>(front.Id).ToMutable();
        await OrbCmd.EvokeNext(choiceContext, Owner, dequeue: true);
        await OrbCmd.Channel(choiceContext, replacement, Owner);
    }

    protected override void OnUpgrade() => EnergyCost.UpgradeBy(-1);
}

// 7. Doom and Gloom — 2E Uncommon Attack All: Deal 10 (+4) dmg to ALL enemies. Channel 1 Dark.
public sealed class PmDoomAndGloom : PackmasterCard
{
    public PmDoomAndGloom() : base(2, CardType.Attack, CardRarity.Uncommon, TargetType.AllEnemies) { }
    protected override IEnumerable<DynamicVar> CanonicalVars => [new DamageVar(10m, ValueProp.Move)];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (CombatState is null)
            return;

        await DamageCmd.Attack(DynamicVars.Damage.BaseValue)
            .FromCard(this, cardPlay)
            .TargetingAllOpponents(CombatState)
            .WithHitFx("vfx/vfx_attack_blunt")
            .Execute(choiceContext);
        await OrbCmd.Channel<DarkOrb>(choiceContext, Owner);
    }

    protected override void OnUpgrade() => DynamicVars.Damage.UpgradeValueBy(4m);
}

// 8. Glacier — 2E Uncommon Skill: Gain 7 (+3) Block. Channel 2 Frost.
public sealed class PmGlacier : PackmasterCard
{
    public PmGlacier() : base(2, CardType.Skill, CardRarity.Uncommon, TargetType.Self) { }
    protected override string? VanillaPortraitOverride => ModelDb.Card<VanillaCards.Glacier>().PortraitPath;
    public override bool GainsBlock => true;
    protected override IEnumerable<DynamicVar> CanonicalVars => [new BlockVar(7m, ValueProp.Move)];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        await CreatureCmd.GainBlock(Owner.Creature, DynamicVars.Block, cardPlay);
        await OrbCmd.Channel<FrostOrb>(choiceContext, Owner);
        await OrbCmd.Channel<FrostOrb>(choiceContext, Owner);
    }

    protected override void OnUpgrade() => DynamicVars.Block.UpgradeValueBy(3m);
}

// 9. Multi-Cast — X-cost Rare Skill: Evoke your next Orb X (+1) times.
public sealed class PmMultiCast : PackmasterCard
{
    public PmMultiCast() : base(0, CardType.Skill, CardRarity.Rare, TargetType.Self) { }
    protected override string? VanillaPortraitOverride => ModelDb.Card<VanillaCards.MultiCast>().PortraitPath;
    protected override bool HasEnergyCostX => true;

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        int evokeCount = ResolveEnergyXValue() + (IsUpgraded ? 1 : 0);
        for (int i = 0; i < evokeCount; i++)
        {
            await OrbCmd.EvokeNext(choiceContext, Owner, dequeue: i == evokeCount - 1);
        }
    }

    protected override void OnUpgrade() { }
}

// 10. Biased Cognition — 1E Rare Power: Gain 4 (+1) Focus. At start of turn, lose 1 Focus.
public sealed class PmBiasedCognition : PackmasterCard
{
    public PmBiasedCognition() : base(1, CardType.Power, CardRarity.Rare, TargetType.Self) { }
    protected override string? VanillaPortraitOverride => ModelDb.Card<VanillaCards.BiasedCognition>().PortraitPath;
    protected override IEnumerable<DynamicVar> CanonicalVars => [new PowerVar<FocusPower>(4m)];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        await PowerCmd.Apply<FocusPower>(choiceContext, Owner.Creature, DynamicVars["FocusPower"].BaseValue, Owner.Creature, this);
        await PowerCmd.Apply<BiasedCognitionPower>(choiceContext, Owner.Creature, 1m, Owner.Creature, this);
    }

    protected override void OnUpgrade() => DynamicVars["FocusPower"].UpgradeValueBy(1m);
}
