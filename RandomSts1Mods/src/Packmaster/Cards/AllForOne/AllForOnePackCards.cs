using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.ValueProps;
using VanillaCards = MegaCrit.Sts2.Core.Models.Cards;

namespace Packmaster.Cards.AllForOne;

// 1. Streamline — 2E Common Attack: Deal 15 (+5) dmg. Reduce this card's cost by 1 this combat.
public sealed class PmStreamline : PackmasterCard
{
    public PmStreamline() : base(2, CardType.Attack, CardRarity.Common, TargetType.AnyEnemy) { }
    protected override IEnumerable<DynamicVar> CanonicalVars => [new DamageVar(15m, ValueProp.Move)];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        ArgumentNullException.ThrowIfNull(cardPlay.Target);
        await DamageCmd.Attack(DynamicVars.Damage.BaseValue)
            .FromCard(this, cardPlay)
            .Targeting(cardPlay.Target)
            .WithHitFx("vfx/vfx_attack_blunt")
            .Execute(choiceContext);

        int next = Math.Max(0, EnergyCost.GetResolved() - 1);
        EnergyCost.SetThisCombat(next);
    }

    protected override void OnUpgrade() => DynamicVars.Damage.UpgradeValueBy(5m);
}

// 2. Flex — 0E Common Skill: Gain 2 (+2) Strength. At end of turn, lose 2 (+2) Strength.
public sealed class PmFlex : PackmasterCard
{
    public PmFlex() : base(0, CardType.Skill, CardRarity.Common, TargetType.Self) { }
    protected override IEnumerable<DynamicVar> CanonicalVars => [new DynamicVar("TempStr", 2m)];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        await PowerCmd.Apply<FlexPotionPower>(choiceContext, Owner.Creature, DynamicVars["TempStr"].BaseValue, Owner.Creature, this);
    }

    protected override void OnUpgrade() => DynamicVars["TempStr"].UpgradeValueBy(2m);
}

// 3. Go for the Eyes — 0E Common Attack: Deal 3 (+1) dmg. If enemy intends to attack, apply 1 (+1) Weak.
public sealed class PmGoForTheEyes : PackmasterCard
{
    public PmGoForTheEyes() : base(0, CardType.Attack, CardRarity.Common, TargetType.AnyEnemy) { }
    protected override string? VanillaPortraitOverride => ModelDb.Card<VanillaCards.GoForTheEyes>().PortraitPath;
    protected override IEnumerable<DynamicVar> CanonicalVars => [new DamageVar(3m, ValueProp.Move), new PowerVar<WeakPower>(1m)];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        ArgumentNullException.ThrowIfNull(cardPlay.Target);
        bool intendsAttack = cardPlay.Target.Monster?.NextMove?.Intents
            .Any(i => i is MegaCrit.Sts2.Core.MonsterMoves.Intents.AttackIntent) == true;

        await DamageCmd.Attack(DynamicVars.Damage.BaseValue)
            .FromCard(this, cardPlay)
            .Targeting(cardPlay.Target)
            .WithHitFx("vfx/vfx_attack_slash")
            .Execute(choiceContext);

        if (intendsAttack && cardPlay.Target.IsAlive)
        {
            await PowerCmd.Apply<WeakPower>(choiceContext, cardPlay.Target, DynamicVars.Weak.BaseValue, Owner.Creature, this);
        }
    }

    protected override void OnUpgrade()
    {
        DynamicVars.Damage.UpgradeValueBy(1m);
        DynamicVars.Weak.UpgradeValueBy(1m);
    }
}

// 4. Beam Cell — 0E Common Attack: Deal 3 (+1) dmg. Apply 1 (+1) Vulnerable.
public sealed class PmBeamCell : PackmasterCard
{
    public PmBeamCell() : base(0, CardType.Attack, CardRarity.Common, TargetType.AnyEnemy) { }
    protected override string? VanillaPortraitOverride => ModelDb.Card<VanillaCards.BeamCell>().PortraitPath;
    protected override IEnumerable<DynamicVar> CanonicalVars => [new DamageVar(3m, ValueProp.Move), new PowerVar<VulnerablePower>(1m)];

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
            await PowerCmd.Apply<VulnerablePower>(choiceContext, cardPlay.Target, DynamicVars.Vulnerable.BaseValue, Owner.Creature, this);
        }
    }

    protected override void OnUpgrade()
    {
        DynamicVars.Damage.UpgradeValueBy(1m);
        DynamicVars.Vulnerable.UpgradeValueBy(1m);
    }
}

// 5. FTL — 0E Uncommon Attack: Deal 5 (+1) dmg. If you have played less than 3 (+1) cards this turn, draw 1 card.
public sealed class PmFtl : PackmasterCard
{
    public PmFtl() : base(0, CardType.Attack, CardRarity.Uncommon, TargetType.AnyEnemy) { }
    protected override string? VanillaPortraitOverride => ModelDb.Card<VanillaCards.Ftl>().PortraitPath;
    protected override IEnumerable<DynamicVar> CanonicalVars => [new DamageVar(5m, ValueProp.Move), new DynamicVar("CardLimit", 3m)];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        ArgumentNullException.ThrowIfNull(cardPlay.Target);
        int playedBefore = CombatState is null
            ? 0
            : CombatManager.Instance.History.CardPlaysFinished
                .Count(e => e.CardPlay.Card.Owner == Owner && e.HappenedThisTurn(CombatState));

        await DamageCmd.Attack(DynamicVars.Damage.BaseValue)
            .FromCard(this, cardPlay)
            .Targeting(cardPlay.Target)
            .WithHitFx("vfx/vfx_attack_slash")
            .Execute(choiceContext);

        if (playedBefore < (int)DynamicVars["CardLimit"].BaseValue)
        {
            await CardPileCmd.Draw(choiceContext, 1m, Owner);
        }
    }

    protected override void OnUpgrade()
    {
        DynamicVars.Damage.UpgradeValueBy(1m);
        DynamicVars["CardLimit"].UpgradeValueBy(1m);
    }
}

// 6. Escape Plan — 0E Uncommon Skill: Draw 1 card. If it is a Skill, gain 3 (+2) Block.
public sealed class PmEscapePlan : PackmasterCard
{
    public PmEscapePlan() : base(0, CardType.Skill, CardRarity.Uncommon, TargetType.Self) { }
    protected override string? VanillaPortraitOverride => ModelDb.Card<VanillaCards.EscapePlan>().PortraitPath;
    public override bool GainsBlock => true;
    protected override IEnumerable<DynamicVar> CanonicalVars => [new BlockVar(3m, ValueProp.Move)];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        var drawn = (await CardPileCmd.Draw(choiceContext, 1m, Owner)).FirstOrDefault();
        if (drawn?.Type == CardType.Skill)
        {
            await CreatureCmd.GainBlock(Owner.Creature, DynamicVars.Block, cardPlay);
        }
    }

    protected override void OnUpgrade() => DynamicVars.Block.UpgradeValueBy(2m);
}

// 7. Scrape — 1E Uncommon Attack: Deal 7 (+3) dmg. Draw 4 (+1) cards. Discard all cards drawn this way that do not cost 0.
public sealed class PmScrape : PackmasterCard
{
    public PmScrape() : base(1, CardType.Attack, CardRarity.Uncommon, TargetType.AnyEnemy) { }
    protected override string? VanillaPortraitOverride => ModelDb.Card<VanillaCards.Scrape>().PortraitPath;
    protected override IEnumerable<DynamicVar> CanonicalVars => [new DamageVar(7m, ValueProp.Move), new CardsVar(4)];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        ArgumentNullException.ThrowIfNull(cardPlay.Target);
        await DamageCmd.Attack(DynamicVars.Damage.BaseValue)
            .FromCard(this, cardPlay)
            .Targeting(cardPlay.Target)
            .WithHitFx("vfx/vfx_attack_slash")
            .Execute(choiceContext);

        var drawn = (await CardPileCmd.Draw(choiceContext, DynamicVars.Cards.BaseValue, Owner)).ToList();
        var toDiscard = drawn.Where(c => c.EnergyCost.GetResolved() != 0 || c.EnergyCost.CostsX).ToList();
        if (toDiscard.Count > 0)
        {
            await CardCmd.Discard(choiceContext, toDiscard);
        }
    }

    protected override void OnUpgrade()
    {
        DynamicVars.Damage.UpgradeValueBy(3m);
        DynamicVars.Cards.UpgradeValueBy(1m);
    }
}

// 8. Finisher — 1E Uncommon Attack: Deal 6 (+2) dmg for each Attack played this turn.
public sealed class PmFinisher : PackmasterCard
{
    public PmFinisher() : base(1, CardType.Attack, CardRarity.Uncommon, TargetType.AnyEnemy) { }
    protected override string? VanillaPortraitOverride => ModelDb.Card<VanillaCards.Finisher>().PortraitPath;
    protected override IEnumerable<DynamicVar> CanonicalVars => [new DamageVar(6m, ValueProp.Move)];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        ArgumentNullException.ThrowIfNull(cardPlay.Target);
        int attacks = CombatState is null
            ? 0
            : CombatManager.Instance.History.CardPlaysFinished
                .Count(e => e.CardPlay.Card.Owner == Owner
                    && e.CardPlay.Card.Type == CardType.Attack
                    && e.HappenedThisTurn(CombatState));

        if (attacks > 0)
        {
            await DamageCmd.Attack(DynamicVars.Damage.BaseValue)
                .WithHitCount(attacks)
                .FromCard(this, cardPlay)
                .Targeting(cardPlay.Target)
                .WithHitFx("vfx/vfx_attack_slash")
                .Execute(choiceContext);
        }
    }

    protected override void OnUpgrade() => DynamicVars.Damage.UpgradeValueBy(2m);
}

// 9. Machine Learning — 1E Rare Power: (Innate.) At start of turn, draw 1 additional card.
public sealed class PmMachineLearning : PackmasterCard
{
    public PmMachineLearning() : base(1, CardType.Power, CardRarity.Rare, TargetType.Self) { }
    protected override string? VanillaPortraitOverride => ModelDb.Card<VanillaCards.MachineLearning>().PortraitPath;

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        await PowerCmd.Apply<MachineLearningPower>(choiceContext, Owner.Creature, 1m, Owner.Creature, this);
    }

    protected override void OnUpgrade() => AddKeyword(CardKeyword.Innate);
}

// 10. All for One — 2E Rare Attack: Deal 10 (+4) dmg. Put all 0-cost cards from Discard pile into hand.
public sealed class PmAllForOne : PackmasterCard
{
    public PmAllForOne() : base(2, CardType.Attack, CardRarity.Rare, TargetType.AnyEnemy) { }
    protected override string? VanillaPortraitOverride => ModelDb.Card<VanillaCards.AllForOne>().PortraitPath;
    protected override IEnumerable<DynamicVar> CanonicalVars => [new DamageVar(10m, ValueProp.Move)];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        ArgumentNullException.ThrowIfNull(cardPlay.Target);
        await DamageCmd.Attack(DynamicVars.Damage.BaseValue)
            .FromCard(this, cardPlay)
            .Targeting(cardPlay.Target)
            .WithHitFx("vfx/vfx_attack_blunt")
            .Execute(choiceContext);

        if (Owner.PlayerCombatState is not { } pcs)
            return;

        var zeroCost = pcs.DiscardPile.Cards
            .Where(c => !c.EnergyCost.CostsX && c.EnergyCost.GetResolved() == 0)
            .ToList();
        foreach (var c in zeroCost)
        {
            await CardPileCmd.Add(c, PileType.Hand);
        }
    }

    protected override void OnUpgrade() => DynamicVars.Damage.UpgradeValueBy(4m);
}
