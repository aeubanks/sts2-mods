using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.ValueProps;
using Packmaster.Potions;
using Packmaster.Powers;

namespace Packmaster.Cards.Thievery;

public sealed class DrainShield()
    : PackmasterCard(1, CardType.Attack, CardRarity.Common, TargetType.AnyEnemy)
{
    protected override string PortraitKey => "drain_shield";

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new DamageVar(9m, ValueProp.Move)
    ];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        ArgumentNullException.ThrowIfNull(cardPlay.Target);
        int enemyBlock = cardPlay.Target.Block;
        if (enemyBlock > 0)
        {
            cardPlay.Target.LoseBlockInternal(enemyBlock);
            int gained = enemyBlock * ThieveryHelper.GetStealMultiplier(Owner.Creature);
            await CreatureCmd.GainBlock(Owner.Creature, gained, ValueProp.Unpowered, null);
        }

        await DamageCmd.Attack(DynamicVars.Damage.BaseValue)
            .FromCard(this, cardPlay)
            .Targeting(cardPlay.Target)
            .WithHitFx("vfx/vfx_attack_blunt")
            .Execute(choiceContext);
    }

    protected override void OnUpgrade()
    {
        DynamicVars.Damage.UpgradeValueBy(3m);
    }
}

public sealed class FairTrade()
    : PackmasterCard(1, CardType.Attack, CardRarity.Common, TargetType.AnyEnemy)
{
    protected override string PortraitKey => "fair_trade";

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new DamageVar(6m, ValueProp.Move),
        new PowerVar<StrengthPower>(1m)
    ];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromPower<StrengthPower>()
    ];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        ArgumentNullException.ThrowIfNull(cardPlay.Target);
        await DamageCmd.Attack(DynamicVars.Damage.BaseValue)
            .WithHitCount(2)
            .FromCard(this, cardPlay)
            .Targeting(cardPlay.Target)
            .WithHitFx("vfx/vfx_attack_slash")
            .Execute(choiceContext);

        decimal str = DynamicVars.Strength.BaseValue;
        await PowerCmd.Apply<StrengthPower>(choiceContext, Owner.Creature, str, Owner.Creature, this);
        if (cardPlay.Target.IsAlive)
        {
            await PowerCmd.Apply<StrengthPower>(choiceContext, cardPlay.Target, str, Owner.Creature, this);
        }
    }

    protected override void OnUpgrade()
    {
        DynamicVars.Damage.UpgradeValueBy(2m);
    }
}

public sealed class Smokescreen()
    : PackmasterCard(1, CardType.Skill, CardRarity.Common, TargetType.AllEnemies)
{
    protected override string PortraitKey => "smokescreen";

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new BlockVar(5m, ValueProp.Move),
        new IntVar("HpLoss", 7m)
    ];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        await CreatureCmd.GainBlock(Owner.Creature, DynamicVars.Block, cardPlay);

        if (CombatState is null)
            return;

        var enemies = CombatState.HittableEnemies.ToList();
        foreach (var enemy in enemies)
        {
            await CreatureCmd.GainBlock(enemy, DynamicVars.Block.BaseValue, ValueProp.Unpowered, null);
        }

        if (enemies.Count > 0)
        {
            await CreatureCmd.Damage(
                choiceContext,
                enemies,
                DynamicVars["HpLoss"].BaseValue,
                ValueProp.Unblockable | ValueProp.Unpowered,
                dealer: Owner.Creature,
                cardSource: this,
                cardPlay: cardPlay);
        }
    }

    protected override void OnUpgrade()
    {
        DynamicVars.Block.UpgradeValueBy(2m);
        DynamicVars["HpLoss"].UpgradeValueBy(2m);
    }
}

public sealed class CunningPoison()
    : PackmasterCard(1, CardType.Skill, CardRarity.Uncommon, TargetType.AllEnemies)
{
    protected override string PortraitKey => "cunning_poison";

    public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Exhaust];

    public override bool CanBeGeneratedInCombat => false;

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new PowerVar<PoisonPower>(4m),
        new IntVar("Gold", 12m)
    ];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromPower<PoisonPower>()
    ];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (CombatState is null)
            return;

        var target = CombatState.HittableEnemies
            .OrderByDescending(e => e.CurrentHp)
            .FirstOrDefault();

        if (target is null)
            return;

        await PowerCmd.Apply<PoisonPower>(choiceContext, target, DynamicVars.Poison.BaseValue, Owner.Creature, this);
        await PowerCmd.Apply<DeceivedPower>(choiceContext, target, DynamicVars["Gold"].BaseValue, Owner.Creature, this);
    }

    protected override void OnUpgrade()
    {
        DynamicVars.Poison.UpgradeValueBy(2m);
        DynamicVars["Gold"].UpgradeValueBy(3m);
    }
}

public sealed class Magnet()
    : PackmasterCard(0, CardType.Skill, CardRarity.Uncommon, TargetType.AnyEnemy)
{
    protected override string PortraitKey => "magnet";

    public override TargetType TargetType => IsUpgraded ? TargetType.AllEnemies : TargetType.AnyEnemy;

    public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Exhaust];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromPower<ArtifactPower>(),
        HoverTipFactory.FromPower<PlatingPower>(),
        HoverTipFactory.FromPower<ThornsPower>()
    ];

    private static bool IsStealableByMagnet(PowerModel p) =>
        p is ArtifactPower or PlatingPower or ThornsPower;

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (CombatState is null)
            return;

        IEnumerable<Creature> targets = IsUpgraded
            ? CombatState.HittableEnemies.ToList()
            : cardPlay.Target is not null ? [cardPlay.Target] : [];

        foreach (var enemy in targets)
        {
            var powers = enemy.Powers.Where(IsStealableByMagnet).ToList();
            foreach (var pow in powers)
            {
                await ThieveryHelper.StealPowerAsync(choiceContext, Owner.Creature, enemy, pow);
            }
        }
    }

    protected override void OnUpgrade()
    {
        // TargetType becomes TargetType.AllEnemies via IsUpgraded override.
    }
}

public sealed class NullHammer()
    : PackmasterCard(2, CardType.Attack, CardRarity.Uncommon, TargetType.AnyEnemy)
{
    protected override string PortraitKey => "null_hammer";

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new DamageVar(13m, ValueProp.Move)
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
            await PowerCmd.Apply<HammeredPower>(choiceContext, cardPlay.Target, 1m, Owner.Creature, this);
        }
    }

    protected override void OnUpgrade()
    {
        DynamicVars.Damage.UpgradeValueBy(4m);
    }
}

public sealed class StrengthSap()
    : PackmasterCard(0, CardType.Skill, CardRarity.Uncommon, TargetType.AnyEnemy)
{
    protected override string PortraitKey => "strength_sap";

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new PowerVar<WeakPower>(1m),
        new IntVar("StealStrength", 1m),
        new IntVar("UsesLeft", 2m)
    ];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromPower<WeakPower>(),
        HoverTipFactory.FromPower<StrengthPower>(),
        HoverTipFactory.FromKeyword(CardKeyword.Exhaust)
    ];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        ArgumentNullException.ThrowIfNull(cardPlay.Target);
        await PowerCmd.Apply<WeakPower>(choiceContext, cardPlay.Target, DynamicVars.Weak.BaseValue, Owner.Creature, this);

        var str = cardPlay.Target.GetPower<StrengthPower>();
        if (str is not null && str.Amount > 0)
        {
            await ThieveryHelper.StealPowerAsync(
                choiceContext,
                Owner.Creature,
                cardPlay.Target,
                str,
                DynamicVars["StealStrength"].IntValue);
        }

        if (DynamicVars["UsesLeft"].IntValue > 1)
        {
            DynamicVars["UsesLeft"].BaseValue -= 1m;
        }
    }

    public override CardLocation ModifyCardPlayResultLocation(
        CardModel card,
        bool isAutoPlay,
        ResourceInfo resources,
        CardLocation location)
    {
        if (card == this && DynamicVars["UsesLeft"].IntValue <= 1)
        {
            location.pileType = PileType.Exhaust;
        }
        return location;
    }

    protected override void OnUpgrade()
    {
        DynamicVars.Weak.UpgradeValueBy(1m);
        DynamicVars["UsesLeft"].UpgradeValueBy(1m);
    }
}

public sealed class MindControl()
    : PackmasterCard(0, CardType.Skill, CardRarity.Rare, TargetType.AnyEnemy)
{
    protected override string PortraitKey => "mind_control";

    protected override bool HasEnergyCostX => true;

    public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Exhaust];

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new IntVar("HpPerEnergy", 12m)
    ];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        ArgumentNullException.ThrowIfNull(cardPlay.Target);
        int x = ResolveEnergyXValue();
        int maxHp = DynamicVars["HpPerEnergy"].IntValue * x;
        if (cardPlay.Target.CurrentHp > maxHp)
            return;

        await PowerCmd.Apply<MindControlledPower>(choiceContext, cardPlay.Target, 1m, Owner.Creature, this);
        if (CombatState is not null)
        {
            await MindControlledPower.CheckKillAllMindControlledAsync(choiceContext, CombatState);
        }
    }

    protected override void OnUpgrade()
    {
        DynamicVars["HpPerEnergy"].UpgradeValueBy(3m);
    }
}

public sealed class ThieveryMastery()
    : PackmasterCard(0, CardType.Power, CardRarity.Rare, TargetType.Self)
{
    protected override string PortraitKey => "thievery_mastery";

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        await PowerCmd.Apply<ThieveryMasteryPower>(choiceContext, Owner.Creature, 1m, Owner.Creature, this);
    }

    protected override void OnUpgrade()
    {
        AddKeyword(CardKeyword.Innate);
    }
}

public sealed class Witchcraft()
    : PackmasterCard(1, CardType.Skill, CardRarity.Rare, TargetType.AnyEnemy)
{
    protected override string PortraitKey => "witchcraft";

    public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Exhaust];

    public override bool CanBeGeneratedInCombat => false;

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new IntVar("HpSteal", 7m)
    ];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        ArgumentNullException.ThrowIfNull(cardPlay.Target);
        int hpBefore = cardPlay.Target.CurrentHp;
        bool wasMinion = cardPlay.Target.HasPower<MinionPower>();

        await CreatureCmd.Damage(
            choiceContext,
            cardPlay.Target,
            DynamicVars["HpSteal"].BaseValue,
            ValueProp.Unblockable | ValueProp.Unpowered,
            dealer: Owner.Creature,
            cardSource: this,
            cardPlay: cardPlay);

        int hpLost = Math.Max(0, hpBefore - cardPlay.Target.CurrentHp);
        if (hpLost > 0 && Owner.Creature.IsAlive)
        {
            int healAmt = hpLost * ThieveryHelper.GetStealMultiplier(Owner.Creature);
            await CreatureCmd.Heal(Owner.Creature, healAmt);
        }

        if (!cardPlay.Target.IsAlive && !wasMinion)
        {
            await PotionCmd.TryToProcure<DivinePotion>(Owner);
        }
    }

    protected override void OnUpgrade()
    {
        DynamicVars["HpSteal"].UpgradeValueBy(2m);
    }
}
