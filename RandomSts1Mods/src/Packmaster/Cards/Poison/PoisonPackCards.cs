using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.ValueProps;
using Packmaster.Powers;
using VanillaCards = MegaCrit.Sts2.Core.Models.Cards;

namespace Packmaster.Cards.Poison;

// 1. Poisoned Stab — 1E Common Attack: Deal 6 (+2) dmg. Apply 3 (+1) Poison.
public sealed class PmPoisonedStab : PackmasterCard
{
    public PmPoisonedStab() : base(1, CardType.Attack, CardRarity.Common, TargetType.AnyEnemy) { }
    protected override string? VanillaPortraitOverride => ModelDb.Card<VanillaCards.PoisonedStab>().PortraitPath;
    protected override IEnumerable<DynamicVar> CanonicalVars => [new DamageVar(6m, ValueProp.Move), new PowerVar<PoisonPower>(3m)];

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
            await PowerCmd.Apply<PoisonPower>(choiceContext, cardPlay.Target, DynamicVars.Poison.BaseValue, Owner.Creature, this);
        }
    }

    protected override void OnUpgrade()
    {
        DynamicVars.Damage.UpgradeValueBy(2m);
        DynamicVars.Poison.UpgradeValueBy(1m);
    }
}

// 2. Deadly Poison — 1E Common Skill: Apply 5 (+2) Poison.
public sealed class PmDeadlyPoison : PackmasterCard
{
    public PmDeadlyPoison() : base(1, CardType.Skill, CardRarity.Common, TargetType.AnyEnemy) { }
    protected override string? VanillaPortraitOverride => ModelDb.Card<VanillaCards.DeadlyPoison>().PortraitPath;
    protected override IEnumerable<DynamicVar> CanonicalVars => [new PowerVar<PoisonPower>(5m)];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        ArgumentNullException.ThrowIfNull(cardPlay.Target);
        await PowerCmd.Apply<PoisonPower>(choiceContext, cardPlay.Target, DynamicVars.Poison.BaseValue, Owner.Creature, this);
    }

    protected override void OnUpgrade() => DynamicVars.Poison.UpgradeValueBy(2m);
}

// 3. Catalyst — 1E Uncommon Skill: Double (Triple+) an enemy's Poison. Exhaust.
public sealed class PmCatalyst : PackmasterCard
{
    public PmCatalyst() : base(1, CardType.Skill, CardRarity.Uncommon, TargetType.AnyEnemy) { }
    public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Exhaust];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        ArgumentNullException.ThrowIfNull(cardPlay.Target);
        int current = cardPlay.Target.GetPowerAmount<PoisonPower>();
        if (current > 0)
        {
            int add = IsUpgraded ? current * 2 : current;
            await PowerCmd.Apply<PoisonPower>(choiceContext, cardPlay.Target, add, Owner.Creature, this);
        }
    }

    protected override void OnUpgrade() { }
}

// 4. Venom Dip — 0E Uncommon Skill: This turn, whenever an Attack deals unblocked damage, apply 2 (+1) Poison.
public sealed class VenomDip : PackmasterCard
{
    public VenomDip() : base(0, CardType.Skill, CardRarity.Uncommon, TargetType.Self) { }
    protected override IEnumerable<DynamicVar> CanonicalVars => [new PowerVar<PoisonPower>(2m)];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        await PowerCmd.Apply<ToxicDipPower>(choiceContext, Owner.Creature, DynamicVars.Poison.BaseValue, Owner.Creature, this);
    }

    protected override void OnUpgrade() => DynamicVars.Poison.UpgradeValueBy(1m);
}

// 5. Noxious Fumes — 1E Uncommon Power: At start of turn, apply 2 (+1) Poison to ALL enemies.
public sealed class PmNoxiousFumes : PackmasterCard
{
    public PmNoxiousFumes() : base(1, CardType.Power, CardRarity.Uncommon, TargetType.Self) { }
    protected override string? VanillaPortraitOverride => ModelDb.Card<VanillaCards.NoxiousFumes>().PortraitPath;
    protected override IEnumerable<DynamicVar> CanonicalVars => [new PowerVar<PoisonPower>(2m)];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        await PowerCmd.Apply<NoxiousFumesPower>(choiceContext, Owner.Creature, DynamicVars.Poison.BaseValue, Owner.Creature, this);
    }

    protected override void OnUpgrade() => DynamicVars.Poison.UpgradeValueBy(1m);
}

// 6. Bouncing Flask — 2E Uncommon Skill: Apply 3 Poison to a random enemy 3 (+1) times.
public sealed class PmBouncingFlask : PackmasterCard
{
    public PmBouncingFlask() : base(2, CardType.Skill, CardRarity.Uncommon, TargetType.RandomEnemy) { }
    protected override string? VanillaPortraitOverride => ModelDb.Card<VanillaCards.BouncingFlask>().PortraitPath;
    protected override IEnumerable<DynamicVar> CanonicalVars => [new PowerVar<PoisonPower>(3m), new DynamicVar("Bounces", 3m)];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (CombatState is null)
            return;

        int bounces = (int)DynamicVars["Bounces"].BaseValue;
        for (int i = 0; i < bounces; i++)
        {
            var enemies = CombatState.HittableEnemies.ToList();
            if (enemies.Count == 0)
                break;
            var target = enemies[Owner.RunState.Rng.CombatTargets.NextInt(enemies.Count)];
            await PowerCmd.Apply<PoisonPower>(choiceContext, target, DynamicVars.Poison.BaseValue, Owner.Creature, this);
        }
    }

    protected override void OnUpgrade() => DynamicVars["Bounces"].UpgradeValueBy(1m);
}

// 7. Crippling Cloud — 2E Uncommon Skill: Apply 4 (+3) Poison and 2 Weak to ALL enemies. Exhaust.
public sealed class PmCripplingCloud : PackmasterCard
{
    public PmCripplingCloud() : base(2, CardType.Skill, CardRarity.Uncommon, TargetType.AllEnemies) { }
    public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Exhaust];
    protected override IEnumerable<DynamicVar> CanonicalVars => [new PowerVar<PoisonPower>(4m), new PowerVar<WeakPower>(2m)];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (CombatState is null)
            return;

        foreach (var e in CombatState.HittableEnemies.ToList())
        {
            await PowerCmd.Apply<PoisonPower>(choiceContext, e, DynamicVars.Poison.BaseValue, Owner.Creature, this);
            await PowerCmd.Apply<WeakPower>(choiceContext, e, DynamicVars.Weak.BaseValue, Owner.Creature, this);
        }
    }

    protected override void OnUpgrade() => DynamicVars.Poison.UpgradeValueBy(3m);
}

// 8. Malaise — X-cost Rare Skill: Enemy loses X (+1) Strength and gains X (+1) Weak. Exhaust.
public sealed class PmMalaise : PackmasterCard
{
    public PmMalaise() : base(0, CardType.Skill, CardRarity.Rare, TargetType.AnyEnemy) { }
    protected override string? VanillaPortraitOverride => ModelDb.Card<VanillaCards.Malaise>().PortraitPath;
    protected override bool HasEnergyCostX => true;
    public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Exhaust];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        ArgumentNullException.ThrowIfNull(cardPlay.Target);
        int amt = ResolveEnergyXValue() + (IsUpgraded ? 1 : 0);
        if (amt > 0)
        {
            await PowerCmd.Apply<StrengthPower>(choiceContext, cardPlay.Target, -amt, Owner.Creature, this);
            await PowerCmd.Apply<WeakPower>(choiceContext, cardPlay.Target, amt, Owner.Creature, this);
        }
    }

    protected override void OnUpgrade() { }
}

// 9. Burst — 1E Rare Skill: This turn, your next 1 (+1) Skill(s) are played twice.
public sealed class PmBurst : PackmasterCard
{
    public PmBurst() : base(1, CardType.Skill, CardRarity.Rare, TargetType.Self) { }
    protected override string? VanillaPortraitOverride => ModelDb.Card<VanillaCards.Burst>().PortraitPath;
    protected override IEnumerable<DynamicVar> CanonicalVars => [new DynamicVar("BurstAmt", 1m)];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        await PowerCmd.Apply<BurstPower>(choiceContext, Owner.Creature, DynamicVars["BurstAmt"].BaseValue, Owner.Creature, this);
    }

    protected override void OnUpgrade() => DynamicVars["BurstAmt"].UpgradeValueBy(1m);
}

// 10. Corpse Explosion — 2E Rare Skill: Apply 6 (+3) Poison. When enemy dies, deal damage equal to its Max HP to ALL enemies.
public sealed class PmCorpseExplosion : PackmasterCard
{
    public PmCorpseExplosion() : base(2, CardType.Skill, CardRarity.Rare, TargetType.AnyEnemy) { }
    protected override IEnumerable<DynamicVar> CanonicalVars => [new PowerVar<PoisonPower>(6m)];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        ArgumentNullException.ThrowIfNull(cardPlay.Target);
        await PowerCmd.Apply<PoisonPower>(choiceContext, cardPlay.Target, DynamicVars.Poison.BaseValue, Owner.Creature, this);
        await PowerCmd.Apply<PmCorpseExplosionPower>(choiceContext, cardPlay.Target, 1m, Owner.Creature, this);
    }

    protected override void OnUpgrade() => DynamicVars.Poison.UpgradeValueBy(3m);
}
