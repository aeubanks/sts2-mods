using BaseLib.Utils;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.CardPools;
using MegaCrit.Sts2.Core.ValueProps;
using Packmaster.Orbs;
using Packmaster.Powers;

namespace Packmaster.Cards.Weapons;

// 1. Deadly Arsenal — 1E Common Skill: Gain 6 (+3) Block. Draw 1 + 1 per unique equipped Weapon.
public sealed class DeadlyArsenal : PackmasterCard
{
    public DeadlyArsenal() : base(1, CardType.Skill, CardRarity.Common, TargetType.Self) { }

    public override bool GainsBlock => true;
    protected override IEnumerable<DynamicVar> CanonicalVars => [new BlockVar(6m, ValueProp.Move)];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        await CreatureCmd.GainBlock(Owner.Creature, DynamicVars.Block, cardPlay);
        int uniqueWeapons = Owner.PlayerCombatState?.OrbQueue.Orbs
            .OfType<WeaponOrb>()
            .Select(w => w.Id)
            .Distinct()
            .Count() ?? 0;
        await CardPileCmd.Draw(choiceContext, 1 + uniqueWeapons, Owner);
    }

    protected override void OnUpgrade() => DynamicVars.Block.UpgradeValueBy(3m);
}

// 2. Pirate Hook — 1E Common Attack: Deal 7 (+2) dmg. If this deals 10 or more dmg, hits twice.
public sealed class PirateHook : PackmasterCard
{
    public PirateHook() : base(1, CardType.Attack, CardRarity.Common, TargetType.AnyEnemy) { }

    protected override bool ShouldGlowGoldInternal => DynamicVars.Damage.PreviewValue >= 10m;
    protected override IEnumerable<DynamicVar> CanonicalVars => [new DamageVar(7m, ValueProp.Move)];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        ArgumentNullException.ThrowIfNull(cardPlay.Target);
        decimal effective = DynamicVars.Damage.PreviewValue;
        // Also account for active Weapon attack in case PreviewValue wasn't recalculated for specific target.
        if (Owner.PlayerCombatState?.OrbQueue.Orbs.OfType<WeaponOrb>().FirstOrDefault() is { } w
            && effective == DynamicVars.Damage.BaseValue)
        {
            effective += w.Attack;
        }

        int hits = effective >= 10m ? 2 : 1;
        await DamageCmd.Attack(DynamicVars.Damage.BaseValue)
            .WithHitCount(hits)
            .FromCard(this, cardPlay)
            .Targeting(cardPlay.Target)
            .WithHitFx("vfx/vfx_attack_slash")
            .Execute(choiceContext);
    }

    protected override void OnUpgrade() => DynamicVars.Damage.UpgradeValueBy(2m);
}

// 3. Rearming Strike — 1E Common Attack (Strike): Deal 8 (+3) dmg. Equip a 4/2 Cutlass.
public sealed class RearmingStrike : PackmasterCard
{
    public RearmingStrike() : base(1, CardType.Attack, CardRarity.Common, TargetType.AnyEnemy) { }

    protected override HashSet<CardTag> CanonicalTags => [CardTag.Strike];
    protected override IEnumerable<DynamicVar> CanonicalVars => [new DamageVar(8m, ValueProp.Move)];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        ArgumentNullException.ThrowIfNull(cardPlay.Target);
        await DamageCmd.Attack(DynamicVars.Damage.BaseValue)
            .FromCard(this, cardPlay)
            .Targeting(cardPlay.Target)
            .WithHitFx("vfx/vfx_attack_slash")
            .Execute(choiceContext);
        await WeaponHelper.EquipAsync<CutlassOrb>(choiceContext, Owner, 4, 2, justAddedUsingAttackCard: true);
    }

    protected override void OnUpgrade() => DynamicVars.Damage.UpgradeValueBy(3m);
}

// 4. Sword — 1E Common Skill: Choose 1 of 3 Swords (Fire, Wisdom, Chaos) to equip (3 / 3+1 Weapon).
public sealed class Sword : PackmasterCard
{
    public Sword() : base(1, CardType.Skill, CardRarity.Common, TargetType.Self) { }

    protected override IEnumerable<DynamicVar> CanonicalVars => [new DynamicVar("Durability", 3m)];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (CombatState is null)
            return;

        var choices = new CardModel[]
        {
            CombatState.CreateCard<SwordOfFire>(Owner),
            CombatState.CreateCard<SwordOfWisdom>(Owner),
            CombatState.CreateCard<SwordOfChaos>(Owner),
        };
        if (IsUpgraded)
        {
            foreach (var c in choices)
                CardCmd.Upgrade(c);
        }

        var chosen = await CardSelectCmd.FromChooseACardScreen(choiceContext, choices, Owner, canSkip: false);
        int dur = DynamicVars["Durability"].IntValue;
        switch (chosen)
        {
            case SwordOfFire:
                await WeaponHelper.EquipAsync<SwordOfFireOrb>(choiceContext, Owner, 3, dur, false);
                break;
            case SwordOfWisdom:
                await WeaponHelper.EquipAsync<SwordOfWisdomOrb>(choiceContext, Owner, 3, dur, false);
                break;
            case SwordOfChaos:
                await WeaponHelper.EquipAsync<SwordOfChaosOrb>(choiceContext, Owner, 3, dur, false);
                break;
        }
    }

    protected override void OnUpgrade() => DynamicVars["Durability"].UpgradeValueBy(1m);
}

// 5. Armor Up — 1E Uncommon Power: Whenever a single-target Attack deals >= base+3 dmg, gain 2 (+1) Block.
public sealed class ArmorUp : PackmasterCard
{
    public ArmorUp() : base(1, CardType.Power, CardRarity.Uncommon, TargetType.Self) { }

    protected override IEnumerable<DynamicVar> CanonicalVars => [new DynamicVar("BlockGain", 2m)];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        await PowerCmd.Apply<ArmorUpPower>(choiceContext, Owner.Creature, DynamicVars["BlockGain"].BaseValue, Owner.Creature, this);
    }

    protected override void OnUpgrade() => DynamicVars["BlockGain"].UpgradeValueBy(1m);
}

// 6. Cat O' Nine Tails — 1E Uncommon Skill: Equip a 4 (+2) / 3 Cat O' Nine Tails (+2 Attack on use).
public sealed class CatONineTails : PackmasterCard
{
    public CatONineTails() : base(1, CardType.Skill, CardRarity.Uncommon, TargetType.Self) { }

    protected override IEnumerable<DynamicVar> CanonicalVars => [new DynamicVar("WeaponAtk", 4m)];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        await WeaponHelper.EquipAsync<CatONineTailsOrb>(choiceContext, Owner, DynamicVars["WeaponAtk"].IntValue, 3, false);
    }

    protected override void OnUpgrade() => DynamicVars["WeaponAtk"].UpgradeValueBy(2m);
}

// 7. Powder Keg — 1E Uncommon Skill: Equip a 0/1 Powder Keg (deals 15 (+5) AoE dmg on destroy).
public sealed class PowderKeg : PackmasterCard
{
    public PowderKeg() : base(1, CardType.Skill, CardRarity.Uncommon, TargetType.Self) { }

    protected override IEnumerable<DynamicVar> CanonicalVars => [new DynamicVar("DestroyDmg", 15m)];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        int dmg = DynamicVars["DestroyDmg"].IntValue;
        await WeaponHelper.EquipAsync<PowderKegOrb>(choiceContext, Owner, 0, 1, false, orb => orb.DestroyDamage = dmg);
    }

    protected override void OnUpgrade() => DynamicVars["DestroyDmg"].UpgradeValueBy(5m);
}

// 8. Mega Upgrade — 1E Rare Skill: Retain. Give all equipped Weapons +3/+3 (+1/+1).
public sealed class MegaUpgrade : PackmasterCard
{
    public MegaUpgrade() : base(1, CardType.Skill, CardRarity.Rare, TargetType.Self) { }

    public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Retain];
    protected override IEnumerable<DynamicVar> CanonicalVars => [new DynamicVar("Boost", 3m)];

    protected override Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        int boost = DynamicVars["Boost"].IntValue;
        if (Owner.PlayerCombatState?.OrbQueue.Orbs is { } orbs)
        {
            foreach (var w in orbs.OfType<WeaponOrb>())
            {
                w.UpgradeWeapon(boost, boost);
            }
        }
        return Task.CompletedTask;
    }

    protected override void OnUpgrade() => DynamicVars["Boost"].UpgradeValueBy(1m);
}

// 9. Reaper's Scythe — 2E Rare Skill: Equip an 8 (+2) / 3 Reaper's Scythe (applies 1 Reaper's Mark per hit).
public sealed class ReapersScythe : PackmasterCard
{
    public ReapersScythe() : base(2, CardType.Skill, CardRarity.Rare, TargetType.Self) { }

    protected override IEnumerable<DynamicVar> CanonicalVars => [new DynamicVar("WeaponAtk", 8m)];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        await WeaponHelper.EquipAsync<ReapersScytheOrb>(choiceContext, Owner, DynamicVars["WeaponAtk"].IntValue, 3, false);
    }

    protected override void OnUpgrade() => DynamicVars["WeaponAtk"].UpgradeValueBy(2m);
}

// 10. Salvager — 1E Rare Power: Whenever a Weapon is destroyed, gain 1 (+1) Energy.
public sealed class Salvager : PackmasterCard
{
    public Salvager() : base(1, CardType.Power, CardRarity.Rare, TargetType.Self) { }

    protected override IEnumerable<DynamicVar> CanonicalVars => [new EnergyVar(1)];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        await PowerCmd.Apply<SalvagerPower>(choiceContext, Owner.Creature, DynamicVars.Energy.IntValue, Owner.Creature, this);
    }

    protected override void OnUpgrade() => DynamicVars.Energy.UpgradeValueBy(1m);
}

// Choice Tokens for Sword
[Pool(typeof(TokenCardPool))]
public sealed class SwordOfFire : PackmasterCard
{
    public SwordOfFire() : base(0, CardType.Skill, CardRarity.Token, TargetType.Self, showInCardLibrary: false) { }
    protected override IEnumerable<DynamicVar> CanonicalVars => [new DynamicVar("Durability", 3m)];
    protected override Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay) => Task.CompletedTask;
    protected override void OnUpgrade() => DynamicVars["Durability"].UpgradeValueBy(1m);
}

[Pool(typeof(TokenCardPool))]
public sealed class SwordOfWisdom : PackmasterCard
{
    public SwordOfWisdom() : base(0, CardType.Skill, CardRarity.Token, TargetType.Self, showInCardLibrary: false) { }
    protected override IEnumerable<DynamicVar> CanonicalVars => [new DynamicVar("Durability", 3m)];
    protected override Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay) => Task.CompletedTask;
    protected override void OnUpgrade() => DynamicVars["Durability"].UpgradeValueBy(1m);
}

[Pool(typeof(TokenCardPool))]
public sealed class SwordOfChaos : PackmasterCard
{
    public SwordOfChaos() : base(0, CardType.Skill, CardRarity.Token, TargetType.Self, showInCardLibrary: false) { }
    protected override IEnumerable<DynamicVar> CanonicalVars => [new DynamicVar("Durability", 3m)];
    protected override Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay) => Task.CompletedTask;
    protected override void OnUpgrade() => DynamicVars["Durability"].UpgradeValueBy(1m);
}
