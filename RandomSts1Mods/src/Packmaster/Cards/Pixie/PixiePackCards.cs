using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.ValueProps;
using Packmaster.Core;
using Packmaster.Powers;

namespace Packmaster.Cards.Pixie;

// 1. Booster Pack — 1 (-1) E Common Skill: Add 3 random different-color Ethereal cards into hand.
public sealed class BoosterPack : PackmasterCard
{
    public BoosterPack() : base(1, CardType.Skill, CardRarity.Common, TargetType.Self) { }

    protected override IEnumerable<DynamicVar> CanonicalVars => [new CardsVar(3)];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (CombatState is null)
            return;

        int count = DynamicVars.Cards.IntValue;
        for (int i = 0; i < count; i++)
        {
            var card = PixieHelper.CreateRandomForeignCard(CombatState, Owner);
            if (card is not null)
            {
                card.AddKeyword(CardKeyword.Ethereal);
                await CardPileCmd.AddGeneratedCardToCombat(card, PileType.Hand, Owner);
            }
        }
    }

    protected override void OnUpgrade() => EnergyCost.UpgradeBy(-1);
}

// 2. Cosmic Converter — 2 (-1) E Rare Power: Ethereal. Start of turn, add different-color card matching last card's type & cost.
public sealed class CosmicConverter : PackmasterCard
{
    public CosmicConverter() : base(2, CardType.Power, CardRarity.Rare, TargetType.Self) { }

    public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Ethereal];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        await PowerCmd.Apply<CosmicConverterPower>(choiceContext, Owner.Creature, 1m, Owner.Creature, this);
    }

    protected override void OnUpgrade() => EnergyCost.UpgradeBy(-1);
}

// 3. Dimension Breach — 2E Rare Attack: Play 3 (+2) random different-color Attacks on the target. Exhaust.
public sealed class DimensionBreach : PackmasterCard
{
    public DimensionBreach() : base(2, CardType.Attack, CardRarity.Rare, TargetType.AnyEnemy) { }

    public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Exhaust];
    protected override IEnumerable<DynamicVar> CanonicalVars => [new DynamicVar("AttackCount", 3m)];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        ArgumentNullException.ThrowIfNull(cardPlay.Target);
        if (CombatState is null)
            return;

        int count = (int)DynamicVars["AttackCount"].BaseValue;
        for (int i = 0; i < count; i++)
        {
            if (CombatManager.Instance.IsOverOrEnding || !Owner.Creature.IsAlive)
                break;

            var target = cardPlay.Target.IsAlive ? cardPlay.Target : CombatState.HittableEnemies.FirstOrDefault();
            if (target is null)
                break;

            var atk = PixieHelper.CreateRandomForeignCard(CombatState, Owner, CardType.Attack);
            if (atk is null)
                continue;

            atk.EnergyCost.SetThisTurnOrUntilPlayed(0);
            var playTarget = atk.TargetType == TargetType.AnyEnemy ? target : null;
            await CardCmd.AutoPlay(choiceContext, atk, playTarget, AutoPlayType.Default, skipXCapture: false, skipCardPileVisuals: true);
        }
    }

    protected override void OnUpgrade() => DynamicVars["AttackCount"].UpgradeValueBy(2m);
}

// 4. Enchanted Rift — 2E Uncommon Skill: Gain 12 (+3) Block. Add an Ethereal copy of the last different-color card played to hand.
public sealed class EnchantedRift : PackmasterCard
{
    public EnchantedRift() : base(2, CardType.Skill, CardRarity.Uncommon, TargetType.Self) { }

    public override bool GainsBlock => true;
    protected override IEnumerable<DynamicVar> CanonicalVars => [new BlockVar(12m, ValueProp.Move)];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        await CreatureCmd.GainBlock(Owner.Creature, DynamicVars.Block, cardPlay);
        if (CombatState is null)
            return;

        var lastForeign = PackmasterCombatTrackers.GetLastForeignCardPlayed(Owner);
        if (lastForeign is not null)
        {
            var copy = CombatState.CloneCard(lastForeign);
            copy.AddKeyword(CardKeyword.Ethereal);
            await CardPileCmd.AddGeneratedCardToCombat(copy, PileType.Hand, Owner);
        }
    }

    protected override void OnUpgrade() => DynamicVars.Block.UpgradeValueBy(3m);
}

// 5. Fast Hands — 0E Rare Skill: Retain. Put a random different-color card from Draw pile into hand. Exhaust (removed on upgrade).
public sealed class FastHands : PackmasterCard
{
    public FastHands() : base(0, CardType.Skill, CardRarity.Rare, TargetType.Self) { }

    public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Retain, CardKeyword.Exhaust];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (Owner.PlayerCombatState is not { } pcs)
            return;

        var foreign = pcs.DrawPile.Cards.Where(c => PixieHelper.IsForeign(c, Owner)).ToList();
        if (foreign.Count > 0)
        {
            var pick = foreign[Owner.RunState.Rng.CombatCardSelection.NextInt(foreign.Count)];
            await CardPileCmd.Add(pick, PileType.Hand);
        }
    }

    protected override void OnUpgrade() => RemoveKeyword(CardKeyword.Exhaust);
}

// 6. Fetch! — 1E Uncommon Skill: Ethereal, Exhaust (both removed on upgrade). Draw 2 cards; next different-color Skill repeats this.
public sealed class Fetch : PackmasterCard
{
    public Fetch() : base(1, CardType.Skill, CardRarity.Uncommon, TargetType.Self) { }

    public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Ethereal, CardKeyword.Exhaust];
    protected override IEnumerable<DynamicVar> CanonicalVars => [new CardsVar(2)];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        await CardPileCmd.Draw(choiceContext, DynamicVars.Cards.BaseValue, Owner);
        await PowerCmd.Apply<FetchPower>(choiceContext, Owner.Creature, DynamicVars.Cards.BaseValue, Owner.Creature, this);
    }

    protected override void OnUpgrade()
    {
        RemoveKeyword(CardKeyword.Ethereal);
        RemoveKeyword(CardKeyword.Exhaust);
    }
}

// 7. Neutron Star — 0E Uncommon Skill: Exhaust (removed on upgrade). Gain 3 Temp Str; next different-color Attack repeats this.
public sealed class NeutronStar : PackmasterCard
{
    public NeutronStar() : base(0, CardType.Skill, CardRarity.Uncommon, TargetType.Self) { }

    public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Exhaust];
    protected override IEnumerable<DynamicVar> CanonicalVars => [new DynamicVar("TempStr", 3m)];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        decimal amt = DynamicVars["TempStr"].BaseValue;
        await PowerCmd.Apply<FlexPotionPower>(choiceContext, Owner.Creature, amt, Owner.Creature, this);
        await PowerCmd.Apply<NeutronStarPower>(choiceContext, Owner.Creature, amt, Owner.Creature, this);
    }

    protected override void OnUpgrade() => RemoveKeyword(CardKeyword.Exhaust);
}

// 8. Paintcan — 1E Uncommon Attack: Deal 9 (+3) dmg to a random enemy. Cards in hand become a different color.
public sealed class Paintcan : PackmasterCard
{
    public Paintcan() : base(1, CardType.Attack, CardRarity.Uncommon, TargetType.RandomEnemy) { }

    protected override IEnumerable<DynamicVar> CanonicalVars => [new DamageVar(9m, ValueProp.Move)];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (CombatState is not null)
        {
            var enemies = CombatState.HittableEnemies.ToList();
            if (enemies.Count > 0)
            {
                var target = enemies[Owner.RunState.Rng.CombatTargets.NextInt(enemies.Count)];
                await DamageCmd.Attack(DynamicVars.Damage.BaseValue)
                    .FromCard(this, cardPlay)
                    .Targeting(target)
                    .WithHitFx("vfx/vfx_attack_blunt")
                    .Execute(choiceContext);
            }
        }

        if (Owner.PlayerCombatState is { } pcs)
        {
            foreach (var c in pcs.Hand.Cards)
            {
                if (c != this)
                {
                    PackmasterCardModifiers.MarkPaintedForeign(c);
                }
            }
        }
    }

    protected override void OnUpgrade() => DynamicVars.Damage.UpgradeValueBy(3m);
}

// 9. Portal Punch — 1E Common Attack: Deal 9 (+1) dmg. Add 1 (+1) random different-color Ethereal card to hand.
public sealed class PortalPunch : PackmasterCard
{
    public PortalPunch() : base(1, CardType.Attack, CardRarity.Common, TargetType.AnyEnemy) { }

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new DamageVar(9m, ValueProp.Move),
        new CardsVar(1),
    ];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        ArgumentNullException.ThrowIfNull(cardPlay.Target);
        await DamageCmd.Attack(DynamicVars.Damage.BaseValue)
            .FromCard(this, cardPlay)
            .Targeting(cardPlay.Target)
            .WithHitFx("vfx/vfx_attack_blunt")
            .Execute(choiceContext);

        if (CombatState is null)
            return;

        int count = DynamicVars.Cards.IntValue;
        for (int i = 0; i < count; i++)
        {
            var card = PixieHelper.CreateRandomForeignCard(CombatState, Owner);
            if (card is not null)
            {
                card.AddKeyword(CardKeyword.Ethereal);
                await CardPileCmd.AddGeneratedCardToCombat(card, PileType.Hand, Owner);
            }
        }
    }

    protected override void OnUpgrade()
    {
        DynamicVars.Damage.UpgradeValueBy(1m);
        DynamicVars.Cards.UpgradeValueBy(1m);
    }
}

// 10. Star Shower — 0E Common Attack: Deal 5 (+2) dmg to a random enemy. Next different-color Attack repeats this.
public sealed class StarShower : PackmasterCard
{
    public StarShower() : base(0, CardType.Attack, CardRarity.Common, TargetType.RandomEnemy) { }

    protected override IEnumerable<DynamicVar> CanonicalVars => [new DamageVar(5m, ValueProp.Move)];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (CombatState is not null)
        {
            var enemies = CombatState.HittableEnemies.ToList();
            if (enemies.Count > 0)
            {
                var target = enemies[Owner.RunState.Rng.CombatTargets.NextInt(enemies.Count)];
                await DamageCmd.Attack(DynamicVars.Damage.BaseValue)
                    .FromCard(this, cardPlay)
                    .Targeting(target)
                    .WithHitFx("vfx/vfx_attack_slash")
                    .Execute(choiceContext);
            }
        }

        await PowerCmd.Apply<StarShowerPower>(choiceContext, Owner.Creature, DynamicVars.Damage.BaseValue, Owner.Creature, this);
    }

    protected override void OnUpgrade() => DynamicVars.Damage.UpgradeValueBy(2m);
}
