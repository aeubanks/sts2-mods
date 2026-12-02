using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.ValueProps;
using Packmaster.Powers;

namespace Packmaster.Cards.GoWithTheFlow;

// 1. Aqueducts — 2E Uncommon Power: Whenever you draw an extra card, deal 3 (+1) dmg to ALL enemies.
public sealed class Aqueducts : PackmasterCard
{
    public Aqueducts() : base(2, CardType.Power, CardRarity.Uncommon, TargetType.Self) { }

    protected override IEnumerable<DynamicVar> CanonicalVars => [new DynamicVar("DamageAmt", 3m)];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        await PowerCmd.Apply<AqueductsPower>(choiceContext, Owner.Creature, DynamicVars["DamageAmt"].BaseValue, Owner.Creature, this);
    }

    protected override void OnUpgrade() => DynamicVars["DamageAmt"].UpgradeValueBy(1m);
}

// 2. Cascade — 1E Common Skill: Flow. Gain 3 (+1) Block for each card discarded this way.
public sealed class Cascade : PackmasterCard
{
    public Cascade() : base(1, CardType.Skill, CardRarity.Common, TargetType.Self) { }

    public override bool GainsBlock => true;
    protected override IEnumerable<DynamicVar> CanonicalVars => [new BlockVar(3m, ValueProp.Move)];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        await FlowHelper.FlowAsync(choiceContext, Owner, this, async discarded =>
        {
            for (int i = 0; i < discarded.Count; i++)
            {
                await CreatureCmd.GainBlock(Owner.Creature, DynamicVars.Block, cardPlay);
            }
        });
    }

    protected override void OnUpgrade() => DynamicVars.Block.UpgradeValueBy(1m);
}

// 3. Hail — 1E Uncommon Attack: Deal 9 (+3) dmg. Hits an additional time for each time this was discarded this combat.
public sealed class Hail : PackmasterCard
{
    public Hail() : base(1, CardType.Attack, CardRarity.Uncommon, TargetType.AnyEnemy) { }

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new DamageVar(9m, ValueProp.Move),
        new RepeatVar(1),
    ];

    public override Task AfterCardDiscarded(PlayerChoiceContext choiceContext, CardModel card)
    {
        if (card == this)
        {
            DynamicVars.Repeat.BaseValue += 1m;
        }
        return Task.CompletedTask;
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        ArgumentNullException.ThrowIfNull(cardPlay.Target);
        int hits = Math.Max(1, DynamicVars.Repeat.IntValue);
        await DamageCmd.Attack(DynamicVars.Damage.BaseValue)
            .WithHitCount(hits)
            .FromCard(this, cardPlay)
            .Targeting(cardPlay.Target)
            .WithHitFx("vfx/vfx_attack_blunt")
            .Execute(choiceContext);
    }

    protected override void OnUpgrade() => DynamicVars.Damage.UpgradeValueBy(3m);
}

// 4. High Tide — 0E Common Attack: Deal 4 (+2) dmg. Whenever you Flow, return this from Discard to Hand.
public sealed class HighTide : PackmasterCard, IOnFlowCard
{
    public HighTide() : base(0, CardType.Attack, CardRarity.Common, TargetType.AnyEnemy) { }

    protected override IEnumerable<DynamicVar> CanonicalVars => [new DamageVar(4m, ValueProp.Move)];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        ArgumentNullException.ThrowIfNull(cardPlay.Target);
        await DamageCmd.Attack(DynamicVars.Damage.BaseValue)
            .FromCard(this, cardPlay)
            .Targeting(cardPlay.Target)
            .WithHitFx("vfx/vfx_attack_blunt")
            .Execute(choiceContext);
    }

    public async Task OnFlowAsync(PlayerChoiceContext choiceContext, MegaCrit.Sts2.Core.Entities.Players.Player player)
    {
        if (Owner == player && Pile?.Type == PileType.Discard)
        {
            await CardPileCmd.Add(this, PileType.Hand);
        }
    }

    protected override void OnUpgrade() => DynamicVars.Damage.UpgradeValueBy(2m);
}

// 5. Hydraulics — 1E Common Attack: Deal 11 (+3) dmg. Flow.
public sealed class Hydraulics : PackmasterCard
{
    public Hydraulics() : base(1, CardType.Attack, CardRarity.Common, TargetType.AnyEnemy) { }

    protected override IEnumerable<DynamicVar> CanonicalVars => [new DamageVar(11m, ValueProp.Move)];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        ArgumentNullException.ThrowIfNull(cardPlay.Target);
        await DamageCmd.Attack(DynamicVars.Damage.BaseValue)
            .FromCard(this, cardPlay)
            .Targeting(cardPlay.Target)
            .WithHitFx("vfx/vfx_attack_blunt")
            .Execute(choiceContext);
        await FlowHelper.FlowAsync(choiceContext, Owner, this);
    }

    protected override void OnUpgrade() => DynamicVars.Damage.UpgradeValueBy(3m);
}

// 6. Icy Floe — 1E Uncommon Skill: Flow. Next turn, gain 2 (+1) Energy.
public sealed class IcyFloe : PackmasterCard
{
    public IcyFloe() : base(1, CardType.Skill, CardRarity.Uncommon, TargetType.Self) { }

    protected override IEnumerable<DynamicVar> CanonicalVars => [new EnergyVar(2)];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        await FlowHelper.FlowAsync(choiceContext, Owner, this);
        await PowerCmd.Apply<EnergyNextTurnPower>(choiceContext, Owner.Creature, DynamicVars.Energy.IntValue, Owner.Creature, this);
    }

    protected override void OnUpgrade() => DynamicVars.Energy.UpgradeValueBy(1m);
}

// 7. Pneumatics — 0E Uncommon Skill: Flow. At start of next turn, Flow. Exhaust (removed on upgrade).
public sealed class Pneumatics : PackmasterCard
{
    public Pneumatics() : base(0, CardType.Skill, CardRarity.Uncommon, TargetType.Self) { }

    public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Exhaust];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        await FlowHelper.FlowAsync(choiceContext, Owner, this);
        await PowerCmd.Apply<PneumaticsPower>(choiceContext, Owner.Creature, 1m, Owner.Creature, this);
    }

    protected override void OnUpgrade() => RemoveKeyword(CardKeyword.Exhaust);
}

// 8. Release Valve — 1E Rare Skill: Whenever you Flow, enemy takes 4 (+2) dmg for each card discarded. Exhaust.
public sealed class ReleaseValve : PackmasterCard
{
    public ReleaseValve() : base(1, CardType.Skill, CardRarity.Rare, TargetType.AnyEnemy) { }

    public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Exhaust];
    protected override IEnumerable<DynamicVar> CanonicalVars => [new DynamicVar("DamageAmt", 4m)];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        ArgumentNullException.ThrowIfNull(cardPlay.Target);
        await PowerCmd.Apply<ReleaseValvePower>(choiceContext, cardPlay.Target, DynamicVars["DamageAmt"].BaseValue, Owner.Creature, this);
    }

    protected override void OnUpgrade() => DynamicVars["DamageAmt"].UpgradeValueBy(2m);
}

// 9. Reservoir — 1E (0E) Rare Skill: Flow. Draw cards equal to the number of cards discarded this way. Exhaust.
public sealed class Reservoir : PackmasterCard
{
    public Reservoir() : base(1, CardType.Skill, CardRarity.Rare, TargetType.Self) { }

    public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Exhaust];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        await FlowHelper.FlowAsync(choiceContext, Owner, this, async discarded =>
        {
            if (discarded.Count > 0)
            {
                await CardPileCmd.Draw(choiceContext, discarded.Count, Owner);
            }
        });
    }

    protected override void OnUpgrade() => EnergyCost.UpgradeBy(-1);
}

// 10. Storm Front — 3E Rare Attack: Retain. Deal 30 dmg. When discarded, return to hand with +10 (+5) damage.
public sealed class StormFront : PackmasterCard
{
    public StormFront() : base(3, CardType.Attack, CardRarity.Rare, TargetType.AnyEnemy) { }

    public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Retain];

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new DamageVar(30m, ValueProp.Move),
        new DynamicVar("DamageBoost", 10m),
    ];

    public override async Task AfterCardDiscarded(PlayerChoiceContext choiceContext, CardModel card)
    {
        if (card != this)
            return;

        DynamicVars.Damage.BaseValue += DynamicVars["DamageBoost"].BaseValue;
        if (Pile is { Type: PileType.Discard or PileType.Draw })
        {
            await CardPileCmd.Add(this, PileType.Hand);
        }
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        ArgumentNullException.ThrowIfNull(cardPlay.Target);
        await DamageCmd.Attack(DynamicVars.Damage.BaseValue)
            .FromCard(this, cardPlay)
            .Targeting(cardPlay.Target)
            .WithHitFx("vfx/vfx_attack_blunt")
            .Execute(choiceContext);
    }

    protected override void OnUpgrade() => DynamicVars["DamageBoost"].UpgradeValueBy(5m);
}
