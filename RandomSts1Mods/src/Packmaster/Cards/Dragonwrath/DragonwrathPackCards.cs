using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Orbs;
using MegaCrit.Sts2.Core.ValueProps;
using Packmaster.Orbs;
using Packmaster.Powers;

namespace Packmaster.Cards.Dragonwrath;

// 1. Condemn — 1E Common Skill: Apply 5 (+2) Penance.
public sealed class Condemn : PackmasterCard
{
    public Condemn() : base(1, CardType.Skill, CardRarity.Common, TargetType.AnyEnemy) { }

    protected override IEnumerable<DynamicVar> CanonicalVars => [new DynamicVar("PenanceAmt", 5m)];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        ArgumentNullException.ThrowIfNull(cardPlay.Target);
        await PowerCmd.Apply<PenancePower>(choiceContext, cardPlay.Target, DynamicVars["PenanceAmt"].BaseValue, Owner.Creature, this);
    }

    protected override void OnUpgrade() => DynamicVars["PenanceAmt"].UpgradeValueBy(2m);
}

// 2. Penance Shock — 1E Common Attack: Deal 5 (+2) dmg and apply 2 (+2) Penance. Channel 1 Lightning.
public sealed class PenanceShock : PackmasterCard
{
    public PenanceShock() : base(1, CardType.Attack, CardRarity.Common, TargetType.AnyEnemy) { }

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new DamageVar(5m, ValueProp.Move),
        new DynamicVar("PenanceAmt", 2m),
    ];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        ArgumentNullException.ThrowIfNull(cardPlay.Target);
        await DamageCmd.Attack(DynamicVars.Damage.BaseValue)
            .FromCard(this, cardPlay)
            .Targeting(cardPlay.Target)
            .WithHitFx("vfx/vfx_attack_blunt")
            .Execute(choiceContext);

        if (cardPlay.Target.IsAlive)
        {
            await PowerCmd.Apply<PenancePower>(choiceContext, cardPlay.Target, DynamicVars["PenanceAmt"].BaseValue, Owner.Creature, this);
        }

        await OrbCmd.Channel<LightningOrb>(choiceContext, Owner);
    }

    protected override void OnUpgrade()
    {
        DynamicVars.Damage.UpgradeValueBy(2m);
        DynamicVars["PenanceAmt"].UpgradeValueBy(2m);
    }
}

// 3. Razor Wind — 1E Common Skill: Gain 4 (+2) Confession. Take 2 dmg.
public sealed class RazorWind : PackmasterCard
{
    public RazorWind() : base(1, CardType.Skill, CardRarity.Common, TargetType.Self) { }

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new DynamicVar("ConfessionAmt", 4m),
        new DynamicVar("SelfDamage", 2m),
    ];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        await PowerCmd.Apply<ConfessionPower>(choiceContext, Owner.Creature, DynamicVars["ConfessionAmt"].BaseValue, Owner.Creature, this);
        await CreatureCmd.Damage(
            choiceContext,
            [Owner.Creature],
            DynamicVars["SelfDamage"].BaseValue,
            ValueProp.Unpowered,
            dealer: Owner.Creature,
            cardSource: this,
            cardPlay: cardPlay);
    }

    protected override void OnUpgrade() => DynamicVars["ConfessionAmt"].UpgradeValueBy(2m);
}

// 4. Chains of Truth — 2E Uncommon Attack (All): Deal 13 (+2) dmg and apply 3 (+1) Penance to ALL enemies.
public sealed class ChainsOfTruth : PackmasterCard
{
    public ChainsOfTruth() : base(2, CardType.Attack, CardRarity.Uncommon, TargetType.AllEnemies) { }

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new DamageVar(13m, ValueProp.Move),
        new DynamicVar("PenanceAmt", 3m),
    ];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (CombatState is null)
            return;
        await DamageCmd.Attack(DynamicVars.Damage.BaseValue)
            .FromCard(this, cardPlay)
            .TargetingAllOpponents(CombatState)
            .WithHitFx("vfx/vfx_attack_blunt")
            .Execute(choiceContext);

        foreach (var enemy in CombatState.HittableEnemies.ToList())
        {
            await PowerCmd.Apply<PenancePower>(choiceContext, enemy, DynamicVars["PenanceAmt"].BaseValue, Owner.Creature, this);
        }
    }

    protected override void OnUpgrade()
    {
        DynamicVars.Damage.UpgradeValueBy(2m);
        DynamicVars["PenanceAmt"].UpgradeValueBy(1m);
    }
}

// 5. Sacred Trial — 1E Uncommon Skill: Take 5 (-3 -> 2) dmg. Channel 2 Lightning.
public sealed class SacredTrial : PackmasterCard
{
    public SacredTrial() : base(1, CardType.Skill, CardRarity.Uncommon, TargetType.Self) { }

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new DynamicVar("SelfDamage", 5m),
        new DynamicVar("Orbs", 2m),
    ];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        await CreatureCmd.Damage(
            choiceContext,
            [Owner.Creature],
            DynamicVars["SelfDamage"].BaseValue,
            ValueProp.Unpowered,
            dealer: Owner.Creature,
            cardSource: this,
            cardPlay: cardPlay);

        int count = DynamicVars["Orbs"].IntValue;
        for (int i = 0; i < count; i++)
        {
            await OrbCmd.Channel<LightningOrb>(choiceContext, Owner);
        }
    }

    protected override void OnUpgrade() => DynamicVars["SelfDamage"].UpgradeValueBy(-3m);
}

// 6. Searing Light — 1E Uncommon Skill: Gain 8 (+3) Block. Channel 1 Light.
public sealed class SearingLight : PackmasterCard
{
    public SearingLight() : base(1, CardType.Skill, CardRarity.Uncommon, TargetType.Self) { }

    public override bool GainsBlock => true;
    protected override IEnumerable<DynamicVar> CanonicalVars => [new BlockVar(8m, ValueProp.Move)];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        await CreatureCmd.GainBlock(Owner.Creature, DynamicVars.Block, cardPlay);
        await OrbCmd.Channel<LightOrb>(choiceContext, Owner);
    }

    protected override void OnUpgrade() => DynamicVars.Block.UpgradeValueBy(3m);
}

// 7. Weight of Contrition — 1E Uncommon Skill: Apply 2 (+2) Penance. Increase Penance HP loss by 4 this combat.
public sealed class WeightOfContrition : PackmasterCard
{
    public WeightOfContrition() : base(1, CardType.Skill, CardRarity.Uncommon, TargetType.AnyEnemy) { }

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new DynamicVar("PenanceAmt", 2m),
        new DynamicVar("BonusLoss", 4m),
    ];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        ArgumentNullException.ThrowIfNull(cardPlay.Target);
        PenanceTracker.IncreaseDamage(CombatState, DynamicVars["BonusLoss"].IntValue);
        await PowerCmd.Apply<PenancePower>(choiceContext, cardPlay.Target, DynamicVars["PenanceAmt"].BaseValue, Owner.Creature, this);
    }

    protected override void OnUpgrade() => DynamicVars["PenanceAmt"].UpgradeValueBy(2m);
}

// 8. Absolution — 2E Rare Skill: Apply 5 (+3) Penance. Whenever a creature loses HP from Penance this turn, apply 2 Weak.
public sealed class Absolution : PackmasterCard
{
    public Absolution() : base(2, CardType.Skill, CardRarity.Rare, TargetType.AnyEnemy) { }

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new DynamicVar("PenanceAmt", 5m),
        new DynamicVar("WeakAmt", 2m),
    ];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        ArgumentNullException.ThrowIfNull(cardPlay.Target);
        // Apply AbsolutionPower FIRST so if this card triggers Penance explosion, it also applies Weak!
        await PowerCmd.Apply<AbsolutionPower>(choiceContext, Owner.Creature, DynamicVars["WeakAmt"].BaseValue, Owner.Creature, this);
        await PowerCmd.Apply<PenancePower>(choiceContext, cardPlay.Target, DynamicVars["PenanceAmt"].BaseValue, Owner.Creature, this);
    }

    protected override void OnUpgrade() => DynamicVars["PenanceAmt"].UpgradeValueBy(3m);
}

// 9. Holy Wrath — 1E (0E) Rare Skill: Take 1 dmg. Return from Discard to Hand whenever you gain Confession.
public sealed class HolyWrath : PackmasterCard
{
    public HolyWrath() : base(1, CardType.Skill, CardRarity.Rare, TargetType.Self) { }

    protected override IEnumerable<DynamicVar> CanonicalVars => [new DynamicVar("SelfDamage", 1m)];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        await CreatureCmd.Damage(
            choiceContext,
            [Owner.Creature],
            DynamicVars["SelfDamage"].BaseValue,
            ValueProp.Unpowered,
            dealer: Owner.Creature,
            cardSource: this,
            cardPlay: cardPlay);
    }

    protected override void OnUpgrade() => EnergyCost.UpgradeBy(-1);
}

// 10. Judgement Day — 2E Rare Power: Manifest 2 (+1) Lightning (gain Orb slot + Channel Lightning). Whenever Lightning passive triggers, gain 2 Confession.
public sealed class JudgementDay : PackmasterCard
{
    public JudgementDay() : base(2, CardType.Power, CardRarity.Rare, TargetType.Self) { }

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new DynamicVar("Orbs", 2m),
        new DynamicVar("ConfessionAmt", 2m),
    ];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        int count = DynamicVars["Orbs"].IntValue;
        for (int i = 0; i < count; i++)
        {
            await OrbCmd.AddSlots(Owner, 1);
            await OrbCmd.Channel<LightningOrb>(choiceContext, Owner);
        }
        await PowerCmd.Apply<JudgementDayPower>(choiceContext, Owner.Creature, DynamicVars["ConfessionAmt"].BaseValue, Owner.Creature, this);
    }

    protected override void OnUpgrade() => DynamicVars["Orbs"].UpgradeValueBy(1m);
}
