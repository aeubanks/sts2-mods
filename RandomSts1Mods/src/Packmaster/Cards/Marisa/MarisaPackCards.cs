using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.ValueProps;
using Packmaster.Core;
using Packmaster.Powers;

namespace Packmaster.Cards.Marisa;

// 1. Master Spark — 1E Common Attack (All): Deal 8 (+2) dmg to ALL. Amplify [1E]: Deal 17 (+5 -> 22) dmg instead.
public sealed class MasterSpark : PackmasterCard
{
    public MasterSpark() : base(1, CardType.Attack, CardRarity.Common, TargetType.AllEnemies) { }

    protected override bool ShouldGlowGoldInternal =>
        AmplifyHelper.CanAmplify(Owner, EnergyCost.GetResolved(), 1);

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new DamageVar(8m, ValueProp.Move),
        new DynamicVar("AmpDamage", 17m),
        new EnergyVar(1),
    ];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (CombatState is null)
            return;
        bool amplified = await AmplifyHelper.TryPayAmplifyAsync(Owner, 1);
        decimal dmg = amplified ? DynamicVars["AmpDamage"].BaseValue : DynamicVars.Damage.BaseValue;
        await DamageCmd.Attack(dmg)
            .FromCard(this, cardPlay)
            .TargetingAllOpponents(CombatState)
            .WithHitFx("vfx/vfx_attack_blunt")
            .Execute(choiceContext);
    }

    protected override void OnUpgrade()
    {
        DynamicVars.Damage.UpgradeValueBy(2m);
        DynamicVars["AmpDamage"].UpgradeValueBy(5m);
    }
}

// 2. Rising Strike — 0E Common Attack: Deal 5 (+3) dmg. Flurry: Gain 1 Charge Up whenever you play a card this turn.
public sealed class RisingStrike : PackmasterCard
{
    public RisingStrike() : base(0, CardType.Attack, CardRarity.Common, TargetType.AnyEnemy) { }

    protected override HashSet<CardTag> CanonicalTags => [CardTag.Strike];

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new DamageVar(5m, ValueProp.Move),
        new DynamicVar("ChargeAmt", 1m),
    ];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        ArgumentNullException.ThrowIfNull(cardPlay.Target);
        await DamageCmd.Attack(DynamicVars.Damage.BaseValue)
            .FromCard(this, cardPlay)
            .Targeting(cardPlay.Target)
            .WithHitFx("vfx/vfx_attack_blunt")
            .Execute(choiceContext);
        await PowerCmd.Apply<BuildingChargePower>(choiceContext, Owner.Creature, DynamicVars["ChargeAmt"].BaseValue, Owner.Creature, this);
    }

    protected override void OnUpgrade() => DynamicVars.Damage.UpgradeValueBy(3m);
}

// 3. Galactic Halo — 0E Common Skill: Gain 3 Charge Up. Amplify [2E]: Gain 12 (+3) Block.
public sealed class GalacticHalo : PackmasterCard
{
    public GalacticHalo() : base(0, CardType.Skill, CardRarity.Common, TargetType.Self) { }

    public override bool GainsBlock => true;

    protected override bool ShouldGlowGoldInternal =>
        AmplifyHelper.CanAmplify(Owner, EnergyCost.GetResolved(), 2);

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new BlockVar(12m, ValueProp.Move),
        new DynamicVar("ChargeAmt", 3m),
        new EnergyVar(2),
    ];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        await PowerCmd.Apply<ChargeUpPower>(choiceContext, Owner.Creature, DynamicVars["ChargeAmt"].BaseValue, Owner.Creature, this);
        if (await AmplifyHelper.TryPayAmplifyAsync(Owner, 2))
        {
            await CreatureCmd.GainBlock(Owner.Creature, DynamicVars.Block, cardPlay);
        }
    }

    protected override void OnUpgrade() => DynamicVars.Block.UpgradeValueBy(3m);
}

// 4. Luminous Strike — 1E Uncommon Attack: Deal 9 (+3) dmg. Amplify [1E]: Apply Ignite equal to half the damage dealt.
public sealed class LuminousStrike : PackmasterCard
{
    public LuminousStrike() : base(1, CardType.Attack, CardRarity.Uncommon, TargetType.AnyEnemy) { }

    protected override HashSet<CardTag> CanonicalTags => [CardTag.Strike];

    protected override bool ShouldGlowGoldInternal =>
        AmplifyHelper.CanAmplify(Owner, EnergyCost.GetResolved(), 1);

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new DamageVar(9m, ValueProp.Move),
        new EnergyVar(1),
    ];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        ArgumentNullException.ThrowIfNull(cardPlay.Target);
        var attack = await DamageCmd.Attack(DynamicVars.Damage.BaseValue)
            .FromCard(this, cardPlay)
            .Targeting(cardPlay.Target)
            .WithHitFx("vfx/vfx_attack_blunt")
            .Execute(choiceContext);

        if (await AmplifyHelper.TryPayAmplifyAsync(Owner, 1) && cardPlay.Target.IsAlive)
        {
            int totalDealt = attack.Results.SelectMany(r => r).Sum(r => r.TotalDamage);
            int ignite = totalDealt / 2;
            if (ignite > 0)
            {
                await PowerCmd.Apply<IgnitePower>(choiceContext, cardPlay.Target, ignite, Owner.Creature, this);
            }
        }
    }

    protected override void OnUpgrade() => DynamicVars.Damage.UpgradeValueBy(3m);
}

// 5. Ultimate Shortwave — 0E Rare Skill: Gain 1E and 1 (+2) Charge Up. Amplify [1E]: Increase both values by 1 this combat.
public sealed class UltimateShortwave : PackmasterCard
{
    public UltimateShortwave() : base(0, CardType.Skill, CardRarity.Rare, TargetType.Self) { }

    protected override bool ShouldGlowGoldInternal =>
        AmplifyHelper.CanAmplify(Owner, EnergyCost.GetResolved(), 1);

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new DynamicVar("EnergyGain", 1m),
        new DynamicVar("ChargeGain", 1m),
        new EnergyVar(1),
    ];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        int eGain = DynamicVars["EnergyGain"].IntValue;
        decimal cGain = DynamicVars["ChargeGain"].BaseValue;
        await PlayerCmd.GainEnergy(eGain, Owner);
        await PowerCmd.Apply<ChargeUpPower>(choiceContext, Owner.Creature, cGain, Owner.Creature, this);

        if (await AmplifyHelper.TryPayAmplifyAsync(Owner, 1))
        {
            DynamicVars["EnergyGain"].BaseValue += 1m;
            DynamicVars["ChargeGain"].BaseValue += 1m;
        }
    }

    protected override void OnUpgrade() => DynamicVars["ChargeGain"].UpgradeValueBy(2m);
}

// 6. Grand Cross — 2E Uncommon Attack: Deal 15 (+5) dmg. Costs 0 if you Amplified this turn, otherwise draw 2 cards.
public sealed class GrandCross : PackmasterCard
{
    public GrandCross() : base(2, CardType.Attack, CardRarity.Uncommon, TargetType.AnyEnemy) { }

    protected override bool ShouldGlowGoldInternal => PackmasterCombatTrackers.HasAmplifiedThisTurn(Owner);

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new DamageVar(15m, ValueProp.Move),
        new CardsVar(2),
    ];

    public override bool TryModifyEnergyCostInCombat(CardModel card, decimal originalCost, out decimal modifiedCost)
    {
        if (card == this && PackmasterCombatTrackers.HasAmplifiedThisTurn(Owner))
        {
            modifiedCost = 0m;
            return true;
        }
        modifiedCost = originalCost;
        return false;
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        ArgumentNullException.ThrowIfNull(cardPlay.Target);
        bool amplifiedThisTurn = PackmasterCombatTrackers.HasAmplifiedThisTurn(Owner);
        await DamageCmd.Attack(DynamicVars.Damage.BaseValue)
            .FromCard(this, cardPlay)
            .Targeting(cardPlay.Target)
            .WithHitFx("vfx/vfx_attack_slash")
            .Execute(choiceContext);

        if (!amplifiedThisTurn)
        {
            await CardPileCmd.Draw(choiceContext, DynamicVars.Cards.BaseValue, Owner);
        }
    }

    protected override void OnUpgrade() => DynamicVars.Damage.UpgradeValueBy(5m);
}

// 7. Casket of Stars — 1E Uncommon Power: Whenever you gain Block, gain 1 Charge Up. Amplify [1E]: Gain 3 (+2) Plating.
public sealed class CasketOfStars : PackmasterCard
{
    public CasketOfStars() : base(1, CardType.Power, CardRarity.Uncommon, TargetType.Self) { }

    protected override bool ShouldGlowGoldInternal =>
        AmplifyHelper.CanAmplify(Owner, EnergyCost.GetResolved(), 1);

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new DynamicVar("ChargeGain", 1m),
        new DynamicVar("PlatingGain", 3m),
        new EnergyVar(1),
    ];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        await PowerCmd.Apply<StarCasketPower>(choiceContext, Owner.Creature, DynamicVars["ChargeGain"].BaseValue, Owner.Creature, this);
        if (await AmplifyHelper.TryPayAmplifyAsync(Owner, 1))
        {
            await PowerCmd.Apply<PlatingPower>(choiceContext, Owner.Creature, DynamicVars["PlatingGain"].BaseValue, Owner.Creature, this);
        }
    }

    protected override void OnUpgrade() => DynamicVars["PlatingGain"].UpgradeValueBy(2m);
}

// 8. Blazing Star — 0E Uncommon Skill: Gain 2 (+2) Temporary Strength. The next Amplify effect is free.
public sealed class BlazingStar : PackmasterCard
{
    public BlazingStar() : base(0, CardType.Skill, CardRarity.Uncommon, TargetType.Self) { }

    protected override IEnumerable<DynamicVar> CanonicalVars => [new DynamicVar("TempStr", 2m)];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        await PowerCmd.Apply<FlexPotionPower>(choiceContext, Owner.Creature, DynamicVars["TempStr"].BaseValue, Owner.Creature, this);
        await PowerCmd.Apply<FreeAmplifyPower>(choiceContext, Owner.Creature, 1m, Owner.Creature, this);
    }

    protected override void OnUpgrade() => DynamicVars["TempStr"].UpgradeValueBy(2m);
}

// 9. Escape Velocity — 0E Rare Skill: Gain 8 (+2) Block. Whenever you consume Charge Up, return this to hand.
public sealed class EscapeVelocity : PackmasterCard, IOnChargeUpConsumedCard
{
    public EscapeVelocity() : base(0, CardType.Skill, CardRarity.Rare, TargetType.Self) { }

    public override bool GainsBlock => true;
    protected override IEnumerable<DynamicVar> CanonicalVars => [new BlockVar(8m, ValueProp.Move)];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        await CreatureCmd.GainBlock(Owner.Creature, DynamicVars.Block, cardPlay);
    }

    public async Task OnChargeUpConsumedAsync(PlayerChoiceContext choiceContext, Player player)
    {
        if (Owner == player && Pile is { Type: PileType.Draw or PileType.Discard })
        {
            await CardPileCmd.Add(this, PileType.Hand);
        }
    }

    protected override void OnUpgrade() => DynamicVars.Block.UpgradeValueBy(2m);
}

// 10. Event Horizon — 2E Rare Power: At the start of your turn, gain 8 (+2) Vigor.
public sealed class EventHorizon : PackmasterCard
{
    public EventHorizon() : base(2, CardType.Power, CardRarity.Rare, TargetType.Self) { }

    protected override IEnumerable<DynamicVar> CanonicalVars => [new DynamicVar("VigorGain", 8m)];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        await PowerCmd.Apply<EventHorizonPower>(choiceContext, Owner.Creature, DynamicVars["VigorGain"].BaseValue, Owner.Creature, this);
    }

    protected override void OnUpgrade() => DynamicVars["VigorGain"].UpgradeValueBy(2m);
}
