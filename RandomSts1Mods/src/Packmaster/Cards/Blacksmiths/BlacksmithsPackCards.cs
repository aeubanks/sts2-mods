using MegaCrit.Sts2.Core.CardSelection;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.ValueProps;
using Packmaster.Core;
using Packmaster.Powers;

namespace Packmaster.Cards.Blacksmiths;

public sealed class QuickFix()
    : PackmasterCard(0, CardType.Skill, CardRarity.Common, TargetType.Self)
{
    protected override string PortraitKey => "quick_fix";

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new BlockVar(3m, ValueProp.Move)
    ];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        await CreatureCmd.GainBlock(Owner.Creature, DynamicVars.Block, cardPlay);

        if (Owner.PlayerCombatState is not { } pcs)
            return;

        var upgradable = pcs.Hand.Cards
            .Where(c => c != this && c.CurrentUpgradeLevel < c.MaxUpgradeLevel)
            .ToList();
        if (upgradable.Count > 0)
        {
            var picked = Owner.RunState.Rng.CombatCardSelection.NextItem(upgradable)!;
            CardCmd.Upgrade(picked);
        }
    }

    protected override void OnUpgrade()
    {
        DynamicVars.Block.UpgradeValueBy(3m);
    }
}

public sealed class RedHotHammer()
    : PackmasterCard(1, CardType.Attack, CardRarity.Common, TargetType.AnyEnemy)
{
    protected override string PortraitKey => "red_hot_hammer";

    public override int MaxUpgradeLevel => 99;

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new DamageVar(10m, ValueProp.Move)
    ];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        ArgumentNullException.ThrowIfNull(cardPlay.Target);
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

public sealed class SharpeningSheath()
    : PackmasterCard(1, CardType.Skill, CardRarity.Common, TargetType.Self)
{
    protected override string PortraitKey => "sharpening_sheath";

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new CardsVar(2)
    ];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        var drawn = await CardPileCmd.Draw(choiceContext, DynamicVars.Cards.BaseValue, Owner);
        foreach (var card in drawn)
        {
            if (card.CurrentUpgradeLevel < card.MaxUpgradeLevel)
            {
                CardCmd.Upgrade(card);
            }
        }
    }

    protected override void OnUpgrade()
    {
        DynamicVars.Cards.UpgradeValueBy(1m);
    }
}

public sealed class CarelessSwing()
    : PackmasterCard(1, CardType.Attack, CardRarity.Uncommon, TargetType.AnyEnemy)
{
    protected override string PortraitKey => "careless_swing";

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new DamageVar(10m, ValueProp.Move)
    ];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromKeyword(CardKeyword.Exhaust)
    ];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        ArgumentNullException.ThrowIfNull(cardPlay.Target);
        await DamageCmd.Attack(DynamicVars.Damage.BaseValue)
            .FromCard(this, cardPlay)
            .Targeting(cardPlay.Target)
            .WithHitFx("vfx/vfx_attack_slash")
            .Execute(choiceContext);

        if (Owner.PlayerCombatState is not { } pcs)
            return;

        var unupgraded = pcs.Hand.Cards
            .Where(c => c != this && !c.IsUpgraded)
            .ToList();
        if (unupgraded.Count > 0)
        {
            var picked = Owner.RunState.Rng.CombatCardSelection.NextItem(unupgraded)!;
            await CardCmd.Exhaust(choiceContext, picked);
        }
    }

    protected override void OnUpgrade()
    {
        DynamicVars.Damage.UpgradeValueBy(3m);
    }
}

public sealed class HeartOfTheForge()
    : PackmasterCard(1, CardType.Skill, CardRarity.Uncommon, TargetType.Self)
{
    protected override string PortraitKey => "heart_of_the_forge";

    public override int MaxUpgradeLevel => 99;

    public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Retain, CardKeyword.Exhaust];

    public override bool HasTurnEndInHandEffect => true;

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
        await PlayerCmd.GainEnergy(DynamicVars.Energy.BaseValue, Owner);
    }

    protected override Task OnTurnEndInHand(PlayerChoiceContext choiceContext)
    {
        if (CurrentUpgradeLevel < MaxUpgradeLevel)
        {
            CardCmd.Upgrade(this);
        }
        return Task.CompletedTask;
    }

    protected override void OnUpgrade()
    {
        DynamicVars.Energy.UpgradeValueBy(1m);
    }
}

public sealed class SetUpShop()
    : PackmasterCard(1, CardType.Skill, CardRarity.Uncommon, TargetType.Self)
{
    protected override string PortraitKey => "set_up_shop";

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new CardsVar(2)
    ];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (Owner.PlayerCombatState is not { } pcs)
            return;

        var pool = pcs.DrawPile.Cards.Concat(pcs.DiscardPile.Cards).ToList();
        if (pool.Count == 0)
            return;

        int count = Math.Min(DynamicVars.Cards.IntValue, pool.Count);
        var prefs = new CardSelectorPrefs(SelectionScreenPrompt, count);
        var selected = await CardSelectCmd.FromSimpleGrid(choiceContext, pool, Owner, prefs);
        foreach (var card in selected)
        {
            if (card.CurrentUpgradeLevel < card.MaxUpgradeLevel)
            {
                CardCmd.Upgrade(card);
            }
            await CardPileCmd.Add(card, PileType.Draw, CardPilePosition.Top);
        }
    }

    protected override void OnUpgrade()
    {
        DynamicVars.Cards.UpgradeValueBy(1m);
    }
}

public sealed class BlacksmithsShield()
    : PackmasterCard(1, CardType.Power, CardRarity.Uncommon, TargetType.Self)
{
    protected override string PortraitKey => "blacksmiths_shield";

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        await PowerCmd.Apply<BlacksmithsShieldPower>(choiceContext, Owner.Creature, 1m, Owner.Creature, this);
    }

    protected override void OnUpgrade()
    {
        EnergyCost.UpgradeBy(-1);
    }
}

public sealed class MastersStrike()
    : PackmasterCard(2, CardType.Attack, CardRarity.Rare, TargetType.AnyEnemy)
{
    protected override string PortraitKey => "masters_strike";

    protected override HashSet<CardTag> CanonicalTags => [CardTag.Strike];

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new CalculationBaseVar(10m),
        new ExtraDamageVar(1m),
        new CalculatedDamageVar(ValueProp.Move).WithMultiplier((card, _) =>
            card.Owner?.PlayerCombatState is { } pcs
                ? pcs.Hand.Cards.Concat(pcs.DrawPile.Cards).Concat(pcs.DiscardPile.Cards)
                    .Sum(c => Math.Abs(c.CurrentUpgradeLevel))
                : 0)
    ];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        ArgumentNullException.ThrowIfNull(cardPlay.Target);
        await DamageCmd.Attack(DynamicVars.CalculatedDamage)
            .FromCard(this, cardPlay)
            .Targeting(cardPlay.Target)
            .WithHitFx("vfx/vfx_attack_slash")
            .Execute(choiceContext);
    }

    protected override void OnUpgrade()
    {
        DynamicVars.CalculationBase.UpgradeValueBy(5m);
    }
}

public sealed class ScrapMetal()
    : PackmasterCard(0, CardType.Skill, CardRarity.Rare, TargetType.Self)
{
    protected override string PortraitKey => "scrap_metal";

    public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Exhaust];

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new IntVar("BlockPerUpgrade", 3m)
    ];

    protected override Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (Owner.PlayerCombatState is not { } pcs)
            return Task.CompletedTask;

        int perUpgrade = Math.Max(1, DynamicVars["BlockPerUpgrade"].IntValue);
        int upgrades = Owner.Creature.Block / perUpgrade;
        var rng = Owner.RunState.Rng.CombatCardSelection;

        for (int i = 0; i < upgrades; i++)
        {
            var upgradable = pcs.Hand.Cards
                .Concat(pcs.DrawPile.Cards)
                .Concat(pcs.DiscardPile.Cards)
                .Where(c => c != this && c.CurrentUpgradeLevel < c.MaxUpgradeLevel)
                .ToList();
            if (upgradable.Count == 0)
                break;

            var picked = rng.NextItem(upgradable)!;
            CardCmd.Upgrade(picked);
        }

        return Task.CompletedTask;
    }

    protected override void OnUpgrade()
    {
        DynamicVars["BlockPerUpgrade"].UpgradeValueBy(-1m);
    }
}

public sealed class Masterwork()
    : PackmasterCard(1, CardType.Skill, CardRarity.Rare, TargetType.Self)
{
    protected override string PortraitKey => "masterwork";

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new IntVar("Upgrades", 2m),
        new IntVar("UsesLeft", 3m)
    ];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromKeyword(CardKeyword.Exhaust)
    ];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (Owner.PlayerCombatState is { } pcs && !pcs.Hand.IsEmpty)
        {
            var prefs = new CardSelectorPrefs(SelectionScreenPrompt, 1);
            var selected = await CardSelectCmd.FromHand(choiceContext, Owner, prefs, null, this);
            int times = DynamicVars["Upgrades"].IntValue;
            foreach (var card in selected)
            {
                PackmasterCardModifiers.ForceUpgrade(card, times);
            }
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
        DynamicVars["Upgrades"].UpgradeValueBy(1m);
    }
}
