using MegaCrit.Sts2.Core.CardSelection;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Cards;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.ValueProps;
using Packmaster.Core;
using Packmaster.Powers;

namespace Packmaster.Cards.Colorless;

public sealed class Manifest()
    : PackmasterCard(3, CardType.Attack, CardRarity.Common, TargetType.AnyEnemy)
{
    protected override string PortraitKey => "manifest";

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new DamageVar(20m, ValueProp.Move)
    ];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        ArgumentNullException.ThrowIfNull(cardPlay.Target);
        await DamageCmd.Attack(DynamicVars.Damage.BaseValue)
            .FromCard(this, cardPlay)
            .Targeting(cardPlay.Target)
            .WithHitFx("vfx/vfx_attack_blunt")
            .Execute(choiceContext);

        if (CombatState is null || Owner.PlayerCombatState is not { } pcs)
            return;

        var eligible = pcs.DiscardPile.Cards
            .Where(c => !c.EnergyCost.CostsX && c.EnergyCost.GetWithModifiers(CostModifiers.All) is >= 0 and <= 1)
            .ToList();

        if (eligible.Count == 0)
            return;

        var prefs = new CardSelectorPrefs(SelectionScreenPrompt, 1);
        var selected = (await CardSelectCmd.FromSimpleGrid(choiceContext, eligible, Owner, prefs)).ToList();
        if (selected.Count == 0)
            return;

        var chosen = selected[0];
        var target = chosen.TargetType == TargetType.AnyEnemy
            ? Owner.RunState.Rng.CombatTargets.NextItem(CombatState.HittableEnemies)
            : null;
        await CardCmd.AutoPlay(choiceContext, chosen, target);
    }

    protected override void OnUpgrade()
    {
        DynamicVars.Damage.UpgradeValueBy(6m);
    }
}

public sealed class Bunker()
    : PackmasterCard(2, CardType.Skill, CardRarity.Common, TargetType.Self)
{
    protected override string PortraitKey => "bunker";

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new BlockVar(14m, ValueProp.Move)
    ];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromCard<GolfBall>()
    ];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        await CreatureCmd.GainBlock(Owner.Creature, DynamicVars.Block, cardPlay);
        await PowerCmd.Apply<BunkerPower>(choiceContext, Owner.Creature, 1m, Owner.Creature, this);
    }

    protected override void OnUpgrade()
    {
        DynamicVars.Block.UpgradeValueBy(4m);
    }
}

public sealed class GolfBall()
    : PackmasterCard(1, CardType.Attack, CardRarity.Token, TargetType.AnyEnemy, showInCardLibrary: false), IColorlessCard
{
    protected override string PortraitKey => "golf_ball";

    public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Ethereal, CardKeyword.Exhaust];

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new CalculationBaseVar(0m),
        new ExtraDamageVar(1m),
        new CalculatedDamageVar(ValueProp.Move).WithMultiplier((card, _) =>
            PackmasterCardModifiers.GetUnusedBlockLastTurn(card.Owner))
    ];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        ArgumentNullException.ThrowIfNull(cardPlay.Target);
        await DamageCmd.Attack(DynamicVars.CalculatedDamage)
            .FromCard(this, cardPlay)
            .Targeting(cardPlay.Target)
            .WithHitFx("vfx/vfx_attack_blunt")
            .Execute(choiceContext);
    }

    protected override void OnUpgrade()
    {
        EnergyCost.UpgradeBy(-1);
    }
}

public sealed class Slapstick()
    : PackmasterCard(1, CardType.Attack, CardRarity.Common, TargetType.AnyEnemy)
{
    protected override string PortraitKey => "slapstick";

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new DamageVar(9m, ValueProp.Move)
    ];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromCard<DramaticEntrance>(),
        HoverTipFactory.FromCard<PmTrip>(),
        HoverTipFactory.FromCard<PmBlind>()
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

        int pick = Owner.RunState.Rng.CombatCardGeneration.NextInt(3);
        CardModel created = pick switch
        {
            0 => CombatState.CreateCard<DramaticEntrance>(Owner),
            1 => CombatState.CreateCard<PmTrip>(Owner),
            _ => CombatState.CreateCard<PmBlind>(Owner),
        };
        await CardPileCmd.AddGeneratedCardToCombat(created, PileType.Draw, Owner, CardPilePosition.Random);
    }

    protected override void OnUpgrade()
    {
        DynamicVars.Damage.UpgradeValueBy(3m);
    }
}

public sealed class AdventurersSword()
    : PackmasterCard(1, CardType.Attack, CardRarity.Uncommon, TargetType.AnyEnemy)
{
    protected override string PortraitKey => "adventurers_sword";

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new DamageVar(11m, ValueProp.Move),
        new IntVar("HpLoss", 3m)
    ];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromCard<Triforce>()
    ];

    protected override bool ShouldGlowGoldInternal =>
        Owner is not null && Owner.Creature.CurrentHp >= Owner.Creature.MaxHp;

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        ArgumentNullException.ThrowIfNull(cardPlay.Target);
        await DamageCmd.Attack(DynamicVars.Damage.BaseValue)
            .FromCard(this, cardPlay)
            .Targeting(cardPlay.Target)
            .WithHitFx("vfx/vfx_attack_slash")
            .Execute(choiceContext);

        if (CombatState is not null)
        {
            var tri = CombatState.CreateCard<Triforce>(Owner);
            await CardPileCmd.AddGeneratedCardToCombat(tri, PileType.Draw, Owner, CardPilePosition.Random);
        }

        if (Owner.Creature.CurrentHp >= Owner.Creature.MaxHp && cardPlay.Target.IsAlive)
        {
            await CreatureCmd.Damage(
                choiceContext,
                cardPlay.Target,
                DynamicVars["HpLoss"].BaseValue,
                ValueProp.Unblockable | ValueProp.Unpowered,
                dealer: Owner.Creature,
                cardSource: this,
                cardPlay: cardPlay);
        }
    }

    protected override void OnUpgrade()
    {
        DynamicVars.Damage.UpgradeValueBy(4m);
        DynamicVars["HpLoss"].UpgradeValueBy(1m);
    }
}

public sealed class Triforce()
    : PackmasterCard(1, CardType.Skill, CardRarity.Token, TargetType.Self, showInCardLibrary: false), IColorlessCard
{
    protected override string PortraitKey => "triforce";

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromPower<StrengthPower>()
    ];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        await PowerCmd.Apply<StrengthPower>(choiceContext, Owner.Creature, 1m, Owner.Creature, this);
        await CardPileCmd.Draw(choiceContext, 1m, Owner);
    }

    protected override void OnUpgrade()
    {
        EnergyCost.UpgradeBy(-1);
    }
}

public sealed class Ghost()
    : PackmasterCard(1, CardType.Skill, CardRarity.Uncommon, TargetType.AnyEnemy)
{
    protected override string PortraitKey => "ghost";

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new PowerVar<GhostPower>(13m)
    ];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        ArgumentNullException.ThrowIfNull(cardPlay.Target);
        await PowerCmd.Apply<GhostPower>(
            choiceContext,
            cardPlay.Target,
            DynamicVars["GhostPower"].BaseValue,
            Owner.Creature,
            this);
    }

    protected override void OnUpgrade()
    {
        DynamicVars["GhostPower"].UpgradeValueBy(4m);
    }
}

public sealed class LunchBox()
    : PackmasterCard(1, CardType.Skill, CardRarity.Uncommon, TargetType.Self)
{
    private bool _pickupTriggered;

    protected override string PortraitKey => "lunch_box";

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new BlockVar(6m, ValueProp.Move)
    ];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        await CreatureCmd.GainBlock(Owner.Creature, DynamicVars.Block, cardPlay);
        await PowerCmd.Apply<LunchBoxPower>(choiceContext, Owner.Creature, 1m, Owner.Creature, this);
    }

    public override async Task AfterCardChangedPiles(CardModel card, PileType oldPileType, AbstractModel? clonedBy)
    {
        if (card == this && !_pickupTriggered && Pile?.Type == PileType.Deck && oldPileType == PileType.None && clonedBy is null)
        {
            _pickupTriggered = true;
            await CreatureCmd.Heal(Owner.Creature, 3m);
        }
    }

    protected override void OnUpgrade()
    {
        DynamicVars.Block.UpgradeValueBy(3m);
    }
}

public sealed class ColorlessMastery()
    : PackmasterCard(1, CardType.Power, CardRarity.Uncommon, TargetType.Self)
{
    protected override string PortraitKey => "colorless_mastery";

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromPower<StrengthPower>()
    ];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        await PowerCmd.Apply<ColorlessMasteryPower>(choiceContext, Owner.Creature, 1m, Owner.Creature, this);
    }

    protected override void OnUpgrade()
    {
        AddKeyword(CardKeyword.Innate);
    }
}

public sealed class VisitAMonastery()
    : PackmasterCard(0, CardType.Power, CardRarity.Rare, TargetType.Self)
{
    protected override string PortraitKey => "visit_a_monastery";

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromCard<PmMadness>(),
        HoverTipFactory.FromCard<Purity>(),
        HoverTipFactory.FromCard<Apotheosis>()
    ];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        await PowerCmd.Apply<MonasteryPower>(choiceContext, Owner.Creature, 3m, Owner.Creature, this);
    }

    protected override void OnUpgrade()
    {
        AddKeyword(CardKeyword.Innate);
    }
}

public sealed class ThePrism()
    : PackmasterCard(3, CardType.Attack, CardRarity.Rare, TargetType.RandomEnemy)
{
    private bool _splitDone;

    protected override string PortraitKey => "the_prism";

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new DamageVar(8m, ValueProp.Move),
        new RepeatVar(8)
    ];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromCard<PrismShard>(IsUpgraded)
    ];

    protected override void DeepCloneFields()
    {
        base.DeepCloneFields();
        _splitDone = false;
    }

    public override async Task BeforeHandDraw(Player player, PlayerChoiceContext choiceContext, ICombatState combatState)
    {
        if (_splitDone || player != Owner || combatState.RoundNumber != 1 || Pile?.Type != PileType.Draw)
            return;

        _splitDone = true;
        await CardPileCmd.RemoveFromCombat(this);

        PrismShard MakeShard()
        {
            var s = combatState.CreateCard<PrismShard>(Owner);
            if (IsUpgraded) CardCmd.Upgrade(s);
            return s;
        }

        await CardPileCmd.AddGeneratedCardToCombat(MakeShard(), PileType.Hand, Owner);
        await CardPileCmd.AddGeneratedCardToCombat(MakeShard(), PileType.Draw, Owner, CardPilePosition.Random);
        await CardPileCmd.AddGeneratedCardToCombat(MakeShard(), PileType.Discard, Owner);
        await CardPileCmd.AddGeneratedCardToCombat(MakeShard(), PileType.Exhaust, Owner);
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (CombatState is null)
            return;

        await DamageCmd.Attack(DynamicVars.Damage.BaseValue)
            .WithHitCount(DynamicVars.Repeat.IntValue)
            .FromCard(this, cardPlay)
            .TargetingRandomOpponents(CombatState)
            .WithHitFx("vfx/vfx_attack_slash")
            .Execute(choiceContext);
    }

    protected override void OnUpgrade()
    {
        DynamicVars.Damage.UpgradeValueBy(1m);
        DynamicVars.Repeat.UpgradeValueBy(1m);
    }
}

public sealed class PrismShard()
    : PackmasterCard(1, CardType.Attack, CardRarity.Token, TargetType.AnyEnemy, showInCardLibrary: false), IColorlessCard
{
    protected override string PortraitKey => "prism_shard";

    public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Exhaust];

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new DamageVar(8m, ValueProp.Move)
    ];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromCard<ThePrism>(IsUpgraded)
    ];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        ArgumentNullException.ThrowIfNull(cardPlay.Target);
        await DamageCmd.Attack(DynamicVars.Damage.BaseValue)
            .FromCard(this, cardPlay)
            .Targeting(cardPlay.Target)
            .WithHitFx("vfx/vfx_attack_slash")
            .Execute(choiceContext);

        var power = await PowerCmd.Apply<PrismShardPower>(choiceContext, Owner.Creature, 1m, Owner.Creature, this);
        if (power is not null)
        {
            if (IsUpgraded)
            {
                power.MarkUpgraded();
            }
            await power.CheckAssembleAsync(choiceContext, Owner);
        }
    }

    protected override void OnUpgrade()
    {
        DynamicVars.Damage.UpgradeValueBy(1m);
    }
}

public sealed class RealityMaster()
    : PackmasterCard(1, CardType.Power, CardRarity.Rare, TargetType.Self)
{
    protected override string PortraitKey => "reality_master";

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        await PowerCmd.Apply<RealityMasterPower>(choiceContext, Owner.Creature, 1m, Owner.Creature, this);
    }

    protected override void OnUpgrade()
    {
        AddKeyword(CardKeyword.Innate);
    }
}

public sealed class PmMadness()
    : PackmasterCard(1, CardType.Skill, CardRarity.Token, TargetType.Self, showInCardLibrary: false), IColorlessCard
{
    protected override string PortraitKey => "visit_a_monastery";

    public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Exhaust];

    protected override Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (Owner.PlayerCombatState is not { } pcs)
            return Task.CompletedTask;

        var candidates = pcs.Hand.Cards
            .Where(c => c != this && !c.EnergyCost.CostsX && c.EnergyCost.GetWithModifiers(CostModifiers.All) > 0)
            .ToList();
        if (candidates.Count > 0)
        {
            var picked = Owner.RunState.Rng.CombatCardSelection.NextItem(candidates)!;
            picked.EnergyCost.SetThisCombat(0, reduceOnly: true);
        }
        return Task.CompletedTask;
    }

    protected override void OnUpgrade()
    {
        EnergyCost.UpgradeBy(-1);
    }
}

public sealed class PmTrip()
    : PackmasterCard(0, CardType.Skill, CardRarity.Token, TargetType.AnyEnemy, showInCardLibrary: false), IColorlessCard
{
    protected override string PortraitKey => "slapstick";

    public override TargetType TargetType => IsUpgraded ? TargetType.AllEnemies : TargetType.AnyEnemy;

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new PowerVar<VulnerablePower>(2m)
    ];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromPower<VulnerablePower>()
    ];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (CombatState is null)
            return;

        if (IsUpgraded)
        {
            await PowerCmd.Apply<VulnerablePower>(choiceContext, CombatState.HittableEnemies.ToList(), DynamicVars.Vulnerable.BaseValue, Owner.Creature, this);
        }
        else if (cardPlay.Target is { IsAlive: true })
        {
            await PowerCmd.Apply<VulnerablePower>(choiceContext, cardPlay.Target, DynamicVars.Vulnerable.BaseValue, Owner.Creature, this);
        }
    }

    protected override void OnUpgrade()
    {
        // TargetType becomes TargetType.AllEnemies.
    }
}

public sealed class PmBlind()
    : PackmasterCard(0, CardType.Skill, CardRarity.Token, TargetType.AnyEnemy, showInCardLibrary: false), IColorlessCard
{
    protected override string PortraitKey => "slapstick";

    public override TargetType TargetType => IsUpgraded ? TargetType.AllEnemies : TargetType.AnyEnemy;

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new PowerVar<WeakPower>(2m)
    ];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromPower<WeakPower>()
    ];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (CombatState is null)
            return;

        if (IsUpgraded)
        {
            await PowerCmd.Apply<WeakPower>(choiceContext, CombatState.HittableEnemies.ToList(), DynamicVars.Weak.BaseValue, Owner.Creature, this);
        }
        else if (cardPlay.Target is { IsAlive: true })
        {
            await PowerCmd.Apply<WeakPower>(choiceContext, cardPlay.Target, DynamicVars.Weak.BaseValue, Owner.Creature, this);
        }
    }

    protected override void OnUpgrade()
    {
        // TargetType becomes TargetType.AllEnemies.
    }
}
