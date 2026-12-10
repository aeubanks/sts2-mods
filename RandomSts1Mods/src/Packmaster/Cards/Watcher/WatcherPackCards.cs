using BaseLib.Cards.Variables;
using BaseLib.Commands;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.ValueProps;
using Packmaster.Cards.Creativity;
using Packmaster.Packs;
using Packmaster.Powers;

namespace Packmaster.Cards.Watcher;

// 1. Sands of Time — 4E Uncommon Attack: Retain. Deal 20 (+6) dmg. When Retained, reduce cost by 1 this combat.
public sealed class PmSandsOfTime : PackmasterCard
{
    public PmSandsOfTime() : base(4, CardType.Attack, CardRarity.Uncommon, TargetType.AnyEnemy) { }
    public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Retain];
    protected override IEnumerable<DynamicVar> CanonicalVars => [new DamageVar(20m, ValueProp.Move)];

    public override Task AfterSideTurnEnd(PlayerChoiceContext choiceContext, CombatSide side, IEnumerable<Creature> participants)
    {
        if (side == CombatSide.Player && Pile?.Type == PileType.Hand)
        {
            int next = Math.Max(0, EnergyCost.GetResolved() - 1);
            EnergyCost.SetThisCombat(next);
        }
        return Task.CompletedTask;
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

    protected override void OnUpgrade() => DynamicVars.Damage.UpgradeValueBy(6m);
}

// 2. Follow-Up — 1E Common Attack: Deal 7 (+4) dmg. If the last card played this turn was an Attack, gain 1 Energy.
public sealed class PmFollowUp : PackmasterCard
{
    public PmFollowUp() : base(1, CardType.Attack, CardRarity.Common, TargetType.AnyEnemy) { }
    protected override IEnumerable<DynamicVar> CanonicalVars => [new DamageVar(7m, ValueProp.Move), new EnergyVar(1)];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        ArgumentNullException.ThrowIfNull(cardPlay.Target);
        var last = CombatState is null
            ? null
            : CombatManager.Instance.History.CardPlaysFinished
                .LastOrDefault(e => e.CardPlay.Card.Owner == Owner && e.HappenedThisTurn(CombatState));

        await DamageCmd.Attack(DynamicVars.Damage.BaseValue)
            .FromCard(this, cardPlay)
            .Targeting(cardPlay.Target)
            .WithHitFx("vfx/vfx_attack_slash")
            .Execute(choiceContext);

        if (last?.CardPlay.Card.Type == CardType.Attack)
        {
            await PlayerCmd.GainEnergy(DynamicVars.Energy.IntValue, Owner);
        }
    }

    protected override void OnUpgrade() => DynamicVars.Damage.UpgradeValueBy(4m);
}

// 3. Pressure Points — 1E Common Skill: Apply 8 (+3) Mark. ALL enemies lose HP equal to their Mark.
public sealed class PmPressurePoints : PackmasterCard
{
    public PmPressurePoints() : base(1, CardType.Skill, CardRarity.Common, TargetType.AnyEnemy) { }
    protected override IEnumerable<DynamicVar> CanonicalVars => [new DynamicVar("MarkAmt", 8m)];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        ArgumentNullException.ThrowIfNull(cardPlay.Target);
        await PowerCmd.Apply<PmMarkPower>(choiceContext, cardPlay.Target, DynamicVars["MarkAmt"].BaseValue, Owner.Creature, this);

        if (CombatState is null)
            return;

        foreach (var e in CombatState.HittableEnemies.ToList())
        {
            int mark = e.GetPowerAmount<PmMarkPower>();
            if (mark > 0)
            {
                await CreatureCmd.Damage(
                    choiceContext,
                    [e],
                    mark,
                    ValueProp.Unblockable | ValueProp.Unpowered,
                    dealer: Owner.Creature,
                    cardSource: this,
                    cardPlay: cardPlay);
            }
        }
    }

    protected override void OnUpgrade() => DynamicVars["MarkAmt"].UpgradeValueBy(3m);
}

// 4. Crush Joints — 1E Common Attack: Deal 8 (+2) dmg. If the last card played this turn was a Skill, apply 1 (+1) Vulnerable.
public sealed class PmCrushJoints : PackmasterCard
{
    public PmCrushJoints() : base(1, CardType.Attack, CardRarity.Common, TargetType.AnyEnemy) { }
    protected override IEnumerable<DynamicVar> CanonicalVars => [new DamageVar(8m, ValueProp.Move), new PowerVar<VulnerablePower>(1m)];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        ArgumentNullException.ThrowIfNull(cardPlay.Target);
        var last = CombatState is null
            ? null
            : CombatManager.Instance.History.CardPlaysFinished
                .LastOrDefault(e => e.CardPlay.Card.Owner == Owner && e.HappenedThisTurn(CombatState));

        await DamageCmd.Attack(DynamicVars.Damage.BaseValue)
            .FromCard(this, cardPlay)
            .Targeting(cardPlay.Target)
            .WithHitFx("vfx/vfx_attack_blunt")
            .Execute(choiceContext);

        if (last?.CardPlay.Card.Type == CardType.Skill && cardPlay.Target.IsAlive)
        {
            await PowerCmd.Apply<VulnerablePower>(choiceContext, cardPlay.Target, DynamicVars.Vulnerable.BaseValue, Owner.Creature, this);
        }
    }

    protected override void OnUpgrade()
    {
        DynamicVars.Damage.UpgradeValueBy(2m);
        DynamicVars.Vulnerable.UpgradeValueBy(1m);
    }
}

// 5. Third Eye — 1E Common Skill: Gain 7 (+2) Block. Scry 3 (+2).
public sealed class PmThirdEye : PackmasterCard
{
    public PmThirdEye() : base(1, CardType.Skill, CardRarity.Common, TargetType.Self) { }
    public override bool GainsBlock => true;
    protected override IEnumerable<DynamicVar> CanonicalVars => [new BlockVar(7m, ValueProp.Move), new ScryVar(3m)];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        await CreatureCmd.GainBlock(Owner.Creature, DynamicVars.Block, cardPlay);
        await ScryCmd.Execute(choiceContext, this);
    }

    protected override void OnUpgrade()
    {
        DynamicVars.Block.UpgradeValueBy(2m);
        DynamicVars["Scry"].UpgradeValueBy(2m);
    }
}

// 6. Fasting — 2E Uncommon Power: Gain 3 (+1) Strength and 3 (+1) Dexterity. Gain 1 less Energy at start of each turn.
public sealed class PmFasting : PackmasterCard
{
    public PmFasting() : base(2, CardType.Power, CardRarity.Uncommon, TargetType.Self) { }
    protected override IEnumerable<DynamicVar> CanonicalVars => [new DynamicVar("StatGain", 3m)];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        decimal amt = DynamicVars["StatGain"].BaseValue;
        await PowerCmd.Apply<StrengthPower>(choiceContext, Owner.Creature, amt, Owner.Creature, this);
        await PowerCmd.Apply<DexterityPower>(choiceContext, Owner.Creature, amt, Owner.Creature, this);
        await PowerCmd.Apply<PmFastingPower>(choiceContext, Owner.Creature, 1m, Owner.Creature, this);
    }

    protected override void OnUpgrade() => DynamicVars["StatGain"].UpgradeValueBy(1m);
}

// 7. Wallop — 2E Uncommon Attack: Deal 9 (+3) dmg. Gain Block equal to unblocked damage dealt.
public sealed class PmWallop : PackmasterCard
{
    public PmWallop() : base(2, CardType.Attack, CardRarity.Uncommon, TargetType.AnyEnemy) { }
    public override bool GainsBlock => true;
    protected override IEnumerable<DynamicVar> CanonicalVars => [new DamageVar(9m, ValueProp.Move)];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        ArgumentNullException.ThrowIfNull(cardPlay.Target);
        int hpBefore = cardPlay.Target.CurrentHp;
        await DamageCmd.Attack(DynamicVars.Damage.BaseValue)
            .FromCard(this, cardPlay)
            .Targeting(cardPlay.Target)
            .WithHitFx("vfx/vfx_attack_blunt")
            .Execute(choiceContext);

        int unblocked = Math.Max(0, hpBefore - cardPlay.Target.CurrentHp);
        if (unblocked > 0)
        {
            await CreatureCmd.GainBlock(Owner.Creature, unblocked, ValueProp.Unpowered, cardPlay);
        }
    }

    protected override void OnUpgrade() => DynamicVars.Damage.UpgradeValueBy(3m);
}

// 8. Deceive Reality — 1E Uncommon Skill: Gain 4 (+3) Block. Add a Safety into your hand.
public sealed class PmDeceiveReality : PackmasterCard
{
    public PmDeceiveReality() : base(1, CardType.Skill, CardRarity.Uncommon, TargetType.Self) { }
    public override bool GainsBlock => true;
    protected override IEnumerable<DynamicVar> CanonicalVars => [new BlockVar(4m, ValueProp.Move)];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        await CreatureCmd.GainBlock(Owner.Creature, DynamicVars.Block, cardPlay);
        if (CombatState is not null)
        {
            var safety = CombatState.CreateCard<PmSafety>(Owner);
            await CardPileCmd.AddGeneratedCardToCombat(safety, PileType.Hand, Owner);
        }
    }

    protected override void OnUpgrade() => DynamicVars.Block.UpgradeValueBy(3m);
}

// 9. Lesson Learned — 2E Rare Attack: Deal 10 (+3) dmg. If Fatal, Upgrade a random card in your Deck. Exhaust.
public sealed class PmLessonLearned : PackmasterCard
{
    public PmLessonLearned() : base(2, CardType.Attack, CardRarity.Rare, TargetType.AnyEnemy) { }
    public override bool CanBeGeneratedInCombat => false;
    public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Exhaust];
    protected override IEnumerable<DynamicVar> CanonicalVars => [new DamageVar(10m, ValueProp.Move)];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        ArgumentNullException.ThrowIfNull(cardPlay.Target);
        bool shouldTriggerFatal = cardPlay.Target.Powers.All(p => p.ShouldOwnerDeathTriggerFatal());
        var attack = await DamageCmd.Attack(DynamicVars.Damage.BaseValue)
            .FromCard(this, cardPlay)
            .Targeting(cardPlay.Target)
            .WithHitFx("vfx/vfx_attack_blunt")
            .Execute(choiceContext);

        if (shouldTriggerFatal && attack.Results.SelectMany(r => r).Any(r => r.WasTargetKilled))
        {
            var upgradable = Owner.Deck.Cards.Where(c => c.IsUpgradable).ToList();
            if (upgradable.Count > 0)
            {
                var pick = upgradable[Owner.RunState.Rng.CombatCardSelection.NextInt(upgradable.Count)];
                PackHelper.UpgradeDeckCardOnFatal(pick);
            }
        }
    }

    protected override void OnUpgrade() => DynamicVars.Damage.UpgradeValueBy(3m);
}

// 10. Vault — 3 (-1) E Rare Skill: Take a fresh extra turn immediately (discard hand, refill Energy, draw 5 cards). Exhaust.
public sealed class PmVault : PackmasterCard
{
    public PmVault() : base(3, CardType.Skill, CardRarity.Rare, TargetType.Self) { }
    public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Exhaust];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (Owner.PlayerCombatState is not { } pcs)
            return;

        var toDiscard = pcs.Hand.Cards.Where(c => c != this && !c.Keywords.Contains(CardKeyword.Retain)).ToList();
        if (toDiscard.Count > 0)
        {
            await CardCmd.Discard(choiceContext, toDiscard);
        }

        await PlayerCmd.SetEnergy(pcs.MaxEnergy, Owner);
        await CardPileCmd.Draw(choiceContext, 5m, Owner);
    }

    protected override void OnUpgrade() => EnergyCost.UpgradeBy(-1);
}
