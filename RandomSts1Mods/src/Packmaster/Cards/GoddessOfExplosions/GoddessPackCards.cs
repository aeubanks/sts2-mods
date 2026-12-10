using MegaCrit.Sts2.Core.CardSelection;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Cards;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.ValueProps;
using Packmaster.Character;
using Packmaster.Core;
using Packmaster.Powers;

namespace Packmaster.Cards.GoddessOfExplosions;

public sealed class ChainReaction()
    : PackmasterCard(1, CardType.Attack, CardRarity.Common, TargetType.AnyEnemy)
{
    protected override string PortraitKey => "chain_reaction";

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new DamageVar(6m, ValueProp.Move),
        new PowerVar<FalloutPower>(6m)
    ];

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
            await PowerCmd.Apply<FalloutPower>(
                choiceContext,
                cardPlay.Target,
                DynamicVars["FalloutPower"].BaseValue,
                Owner.Creature,
                this);
        }
    }

    protected override void OnUpgrade()
    {
        DynamicVars.Damage.UpgradeValueBy(2m);
        DynamicVars["FalloutPower"].UpgradeValueBy(2m);
    }
}

public sealed class WaveMotionCannon()
    : PackmasterCard(1, CardType.Skill, CardRarity.Common, TargetType.Self)
{
    protected override string PortraitKey => "wave_motion_cannon";

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new BlockVar(7m, ValueProp.Move),
        new PowerVar<WaveMotionCannonPower>(7m)
    ];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        await CreatureCmd.GainBlock(Owner.Creature, DynamicVars.Block, cardPlay);
        await PowerCmd.Apply<WaveMotionCannonPower>(
            choiceContext,
            Owner.Creature,
            DynamicVars["WaveMotionCannonPower"].BaseValue,
            Owner.Creature,
            this);
    }

    protected override void OnUpgrade()
    {
        DynamicVars.Block.UpgradeValueBy(2m);
        DynamicVars["WaveMotionCannonPower"].UpgradeValueBy(2m);
    }
}

public sealed class Redshift()
    : PackmasterCard(2, CardType.Skill, CardRarity.Common, TargetType.Self)
{
    protected override string PortraitKey => "redshift";

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new BlockVar(12m, ValueProp.Move),
        new IntVar("Turns", 2m)
    ];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        await CreatureCmd.GainBlock(Owner.Creature, DynamicVars.Block, cardPlay);
        await PowerCmd.Apply<RedshiftPower>(
            choiceContext,
            Owner.Creature,
            DynamicVars["Turns"].BaseValue,
            Owner.Creature,
            this);
    }

    protected override void OnUpgrade()
    {
        DynamicVars.Block.UpgradeValueBy(4m);
        DynamicVars["Turns"].UpgradeValueBy(1m);
    }
}

public sealed class Countdown()
    : PackmasterCard(2, CardType.Skill, CardRarity.Uncommon, TargetType.Self)
{
    protected override string PortraitKey => "countdown";

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new CardsVar(5),
        new EnergyVar(2)
    ];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.ForEnergy(this),
        HoverTipFactory.FromCard<AtomicPiledriver>(IsUpgraded)
    ];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        var power = await PowerCmd.Apply<Packmaster.Powers.CountdownPower>(
            choiceContext,
            Owner.Creature,
            DynamicVars.Cards.BaseValue,
            Owner.Creature,
            this);
        power?.SetUpgradedReward(IsUpgraded);
    }

    protected override void OnUpgrade()
    {
        DynamicVars.Cards.UpgradeValueBy(-1m);
    }
}

public sealed class AtomicPiledriver()
    : PackmasterCard(2, CardType.Attack, CardRarity.Token, TargetType.AnyEnemy, showInCardLibrary: false), IColorlessCard
{
    protected override string PortraitKey => "atomic_piledriver";

    public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Ethereal, CardKeyword.Exhaust];

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new DamageVar(22m, ValueProp.Move),
        new PowerVar<FalloutPower>(8m)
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
            await PowerCmd.Apply<FalloutPower>(
                choiceContext,
                cardPlay.Target,
                DynamicVars["FalloutPower"].BaseValue,
                Owner.Creature,
                this);
        }
    }

    protected override void OnUpgrade()
    {
        DynamicVars.Damage.UpgradeValueBy(6m);
        DynamicVars["FalloutPower"].UpgradeValueBy(4m);
    }
}

public sealed class NuclearFusion()
    : PackmasterCard(0, CardType.Skill, CardRarity.Uncommon, TargetType.Self)
{
    protected override string PortraitKey => "nuclear_fusion";

    protected override bool HasEnergyCostX => true;

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromCard<Burn>()
    ];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (CombatState is null || Owner.PlayerCombatState is not { } pcs)
            return;

        int x = ResolveEnergyXValue();
        int maxCost = x + (IsUpgraded ? 1 : 0);

        var eligible = pcs.Hand.Cards
            .Where(c => c != this
                && !c.Keywords.Contains(CardKeyword.Unplayable)
                && !c.EnergyCost.CostsX
                && c.EnergyCost.GetWithModifiers(CostModifiers.All) <= maxCost)
            .ToList();

        if (eligible.Count > 0)
        {
            var prefs = new CardSelectorPrefs(SelectionScreenPrompt, 1);
            var selected = (await CardSelectCmd.FromHand(
                choiceContext,
                Owner,
                prefs,
                c => eligible.Contains(c),
                this)).ToList();

            if (selected.Count > 0)
            {
                var chosen = selected[0];
                var target = chosen.TargetType == TargetType.AnyEnemy
                    ? Owner.RunState.Rng.CombatTargets.NextItem(CombatState.HittableEnemies)
                    : null;
                var clone = CombatState.CloneCard(chosen);
                PackmasterCardModifiers.CopyModifiers(chosen, clone);
                await CardCmd.AutoPlay(choiceContext, chosen, target);
                if (Owner.Creature.IsAlive && !MegaCrit.Sts2.Core.Combat.CombatManager.Instance.IsOverOrEnding)
                {
                    var target2 = chosen.TargetType == TargetType.AnyEnemy
                        ? (target is { IsAlive: true } ? target : Owner.RunState.Rng.CombatTargets.NextItem(CombatState.HittableEnemies))
                        : null;
                    await CardCmd.AutoPlay(choiceContext, clone, target2);
                }
            }
        }

        for (int i = 0; i < x; i++)
        {
            if (MegaCrit.Sts2.Core.Combat.CombatManager.Instance.IsOverOrEnding)
                break;
            var burn = CombatState.CreateCard<Burn>(Owner);
            await CardPileCmd.AddGeneratedCardToCombat(burn, PileType.Hand, Owner);
        }
    }

    protected override void OnUpgrade()
    {
        // Allows selecting cards costing up to X+1.
    }
}

public sealed class MoreExplosions()
    : PackmasterCard(0, CardType.Skill, CardRarity.Uncommon, TargetType.Self)
{
    protected override string PortraitKey => "more_explosions";

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new CardsVar(1)
    ];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (CombatState is null)
            return;

        int count = DynamicVars.Cards.IntValue;
        await CardPileCmd.Draw(choiceContext, count, Owner);

        var powerPool = ModelDb.CardPool<PackmasterCardPool>().AllCards
            .Where(c => c.CanBeGeneratedInCombat
                && c.Rarity is CardRarity.Common or CardRarity.Uncommon or CardRarity.Rare
                && c.Type == CardType.Power)
            .ToList();
        if (powerPool.Count == 0)
            return;

        var rng = Owner.RunState.Rng.CombatCardGeneration;
        var toAdd = new List<CardModel>(count);
        for (int i = 0; i < count; i++)
        {
            var pick = powerPool[rng.NextInt(powerPool.Count)];
            toAdd.Add(CombatState.CreateCard(pick, Owner));
        }

        await CardPileCmd.AddGeneratedCardsToCombat(toAdd, PileType.Draw, Owner, CardPilePosition.Random);
    }

    protected override void OnUpgrade()
    {
        DynamicVars.Cards.UpgradeValueBy(1m);
    }
}

public sealed class Meltdown()
    : PackmasterCard(1, CardType.Power, CardRarity.Uncommon, TargetType.Self)
{
    protected override string PortraitKey => "meltdown";

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new EnergyVar(1)
    ];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.ForEnergy(this)
    ];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        await PowerCmd.Apply<MeltdownPower>(choiceContext, Owner.Creature, 1m, Owner.Creature, this);
    }

    protected override void OnUpgrade()
    {
        AddKeyword(CardKeyword.Innate);
    }
}

public sealed class ExplosiveForm()
    : PackmasterCard(3, CardType.Power, CardRarity.Rare, TargetType.Self)
{
    protected override string PortraitKey => "explosive_form";

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromCard<TheBomb>()
    ];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (IsUpgraded)
        {
            var bomb = await PowerCmd.Apply<TheBombPower>(choiceContext, Owner.Creature, 3m, Owner.Creature, this);
            bomb?.SetDamage(40m);
        }

        await PowerCmd.Apply<ExplosiveFormPower>(choiceContext, Owner.Creature, 1m, Owner.Creature, this);
    }

    protected override void OnUpgrade()
    {
        // Upgraded version immediately sets up The Bomb too.
    }
}

public sealed class KillerQueen()
    : PackmasterCard(1, CardType.Skill, CardRarity.Rare, TargetType.Self)
{
    protected override string PortraitKey => "killer_queen";

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new IntVar("BlastDamage", 8m)
    ];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (Owner.PlayerCombatState is not { } pcs || pcs.Hand.IsEmpty)
            return;

        var prefs = new CardSelectorPrefs(SelectionScreenPrompt, 1);
        var selected = await CardSelectCmd.FromHand(choiceContext, Owner, prefs, null, this);
        int dmg = DynamicVars["BlastDamage"].IntValue;
        foreach (var card in selected)
        {
            PackmasterCardModifiers.AddKillerQueenDamage(card, dmg);
        }
    }

    protected override void OnUpgrade()
    {
        DynamicVars["BlastDamage"].UpgradeValueBy(4m);
    }
}

public sealed class EveOfDestruction()
    : PackmasterCard(2, CardType.Power, CardRarity.Rare, TargetType.Self)
{
    protected override string PortraitKey => "eve_of_destruction";

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        await PowerCmd.Apply<EveOfDestructionPower>(choiceContext, Owner.Creature, 1m, Owner.Creature, this);
    }

    protected override void OnUpgrade()
    {
        AddKeyword(CardKeyword.Innate);
    }
}
