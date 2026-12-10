using Packmaster.Core;
using Packmaster.Potions;
using Packmaster.Powers;

namespace Packmaster.Cards.Claw;

public sealed class Alclawmize()
    : PackmasterCard(1, CardType.Skill, CardRarity.Rare, TargetType.Self), IClawCard
{
    public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Exhaust];

    public override bool CanBeGeneratedInCombat => false;

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        PotionModel[] candidates =
        [
            ModelDb.Potion<AttackPotionButClaw>(),
            ModelDb.Potion<ClawPowerPotion>(),
            ModelDb.Potion<DrawClawsPotion>(),
            ModelDb.Potion<GenerateClawsPotion>()
        ];

        var chosen = Owner.RunState.Rng.CombatPotionGeneration.NextItem(candidates)!;
        await PotionCmd.TryToProcure(chosen.ToMutable(), Owner);
    }

    protected override void OnUpgrade()
    {
        EnergyCost.UpgradeBy(-1);
    }
}

public sealed class ClawForOne()
    : PackmasterCard(2, CardType.Attack, CardRarity.Rare, TargetType.AnyEnemy), IClawCard
{
    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new DamageVar(8m, ValueProp.Move)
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

        var clawsInDiscard = pcs.DiscardPile.Cards
            .Where(c => c != this && PackmasterCardModifiers.IsClawCard(c))
            .ToList();

        foreach (var claw in clawsInDiscard)
        {
            if (pcs.Hand.Cards.Count >= 10)
                break;
            await CardPileCmd.Add(claw, PileType.Hand);
        }
    }

    protected override void OnUpgrade()
    {
        DynamicVars.Damage.UpgradeValueBy(4m);
    }
}

public sealed class CloakAndClaw()
    : PackmasterCard(1, CardType.Skill, CardRarity.Common, TargetType.Self), IClawCard
{
    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new BlockVar(6m, ValueProp.Move),
        new CardsVar(1)
    ];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromCard<GhostClaw>()
    ];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        await CreatureCmd.GainBlock(Owner.Creature, DynamicVars.Block, cardPlay);

        if (CombatState is null)
            return;

        int count = DynamicVars.Cards.IntValue;
        for (int i = 0; i < count; i++)
        {
            var ghost = CombatState.CreateCard<GhostClaw>(Owner);
            await CardPileCmd.AddGeneratedCardToCombat(ghost, PileType.Hand, Owner);
        }
    }

    protected override void OnUpgrade()
    {
        DynamicVars.Cards.UpgradeValueBy(1m);
    }
}

public sealed class Conclawd()
    : PackmasterCard(1, CardType.Attack, CardRarity.Uncommon, TargetType.AllEnemies), IClawCard
{
    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new DamageVar(10m, ValueProp.Move),
        new IntVar("Sharpen", 2m)
    ];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (CombatState is null)
            return;

        await DamageCmd.Attack(DynamicVars.Damage.BaseValue)
            .FromCard(this, cardPlay)
            .TargetingAllOpponents(CombatState)
            .WithHitFx("vfx/vfx_attack_slash")
            .Execute(choiceContext);

        PackmasterCardModifiers.SharpenClaws(Owner, DynamicVars["Sharpen"].IntValue);
        PlayerCmd.EndTurn(Owner, canBackOut: false);
    }

    protected override void OnUpgrade()
    {
        DynamicVars.Damage.UpgradeValueBy(4m);
    }
}

public sealed class GhostClaw()
    : PackmasterCard(0, CardType.Attack, CardRarity.Token, TargetType.AnyEnemy, showInCardLibrary: false), IClawCard
{
    public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Exhaust];

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new DamageVar(3m, ValueProp.Move),
        new IntVar("Sharpen", 2m)
    ];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        ArgumentNullException.ThrowIfNull(cardPlay.Target);
        await DamageCmd.Attack(DynamicVars.Damage.BaseValue)
            .FromCard(this, cardPlay)
            .Targeting(cardPlay.Target)
            .WithHitFx("vfx/vfx_attack_slash")
            .Execute(choiceContext);

        PackmasterCardModifiers.SharpenClaws(Owner, DynamicVars["Sharpen"].IntValue);
    }

    protected override void OnUpgrade()
    {
        DynamicVars.Damage.UpgradeValueBy(2m);
    }
}

public sealed class InfiniteClaws()
    : PackmasterCard(1, CardType.Power, CardRarity.Uncommon, TargetType.Self), IClawCard
{
    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromCard<GhostClaw>()
    ];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        await PowerCmd.Apply<InfiniteClawsPower>(choiceContext, Owner.Creature, 1m, Owner.Creature, this);
    }

    protected override void OnUpgrade()
    {
        AddKeyword(CardKeyword.Innate);
    }
}

public sealed class MutateClaw()
    : PackmasterCard(0, CardType.Skill, CardRarity.Rare, TargetType.Self), IClawCard
{
    public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Exhaust];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromCard<GhostClaw>()
    ];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (Owner.PlayerCombatState is not { } pcs)
            return;

        var attacksInHand = pcs.Hand.Cards.Where(c => c.Type == CardType.Attack).ToList();
        if (attacksInHand.Count == 0)
            return;

        var prefs = new CardSelectorPrefs(SelectionScreenPrompt, 1);
        var selected = (await CardSelectCmd.FromHand(choiceContext, Owner, prefs, c => c.Type == CardType.Attack, this)).ToList();
        foreach (var card in selected)
        {
            PackmasterCardModifiers.AddClawTag(card);
            PackmasterCardModifiers.AddMakeGhostClawModifier(card, 1);
        }
    }

    protected override void OnUpgrade()
    {
        RemoveKeyword(CardKeyword.Exhaust);
    }
}

public sealed class PMClaw()
    : PackmasterCard(0, CardType.Attack, CardRarity.Common, TargetType.AnyEnemy), IClawCard
{
    protected override string PortraitKey => "pm_claw";

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new DamageVar(3m, ValueProp.Move),
        new IntVar("Sharpen", 2m)
    ];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        ArgumentNullException.ThrowIfNull(cardPlay.Target);
        await DamageCmd.Attack(DynamicVars.Damage.BaseValue)
            .FromCard(this, cardPlay)
            .Targeting(cardPlay.Target)
            .WithHitFx("vfx/vfx_attack_slash")
            .Execute(choiceContext);

        PackmasterCardModifiers.SharpenClaws(Owner, DynamicVars["Sharpen"].IntValue);
    }

    protected override void OnUpgrade()
    {
        DynamicVars.Damage.UpgradeValueBy(2m);
    }
}

public sealed class SearingClaw()
    : PackmasterCard(2, CardType.Attack, CardRarity.Uncommon, TargetType.AnyEnemy), IClawCard
{
    public override int MaxUpgradeLevel => 99;

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new DamageVar(8m, ValueProp.Move),
        new IntVar("Sharpen", 2m)
    ];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        ArgumentNullException.ThrowIfNull(cardPlay.Target);
        await DamageCmd.Attack(DynamicVars.Damage.BaseValue)
            .FromCard(this, cardPlay)
            .Targeting(cardPlay.Target)
            .WithHitFx("vfx/vfx_attack_slash")
            .Execute(choiceContext);

        PackmasterCardModifiers.SharpenClaws(Owner, DynamicVars["Sharpen"].IntValue);
    }

    protected override void OnUpgrade()
    {
        // CurrentUpgradeLevel has already been incremented to 1, 2, 3... when OnUpgrade runs.
        int prevUpgrades = Math.Max(0, CurrentUpgradeLevel - 1);
        DynamicVars.Damage.UpgradeValueBy(2 + prevUpgrades);
        DynamicVars["Sharpen"].UpgradeValueBy(1 + prevUpgrades / 2);
    }
}

public sealed class TalkToTheClaw()
    : PackmasterCard(1, CardType.Attack, CardRarity.Uncommon, TargetType.AnyEnemy), IClawCard
{
    public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Exhaust];

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new DamageVar(5m, ValueProp.Move),
        new PowerVar<ReturnBlockOnClawPower>(2m)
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
            await PowerCmd.Apply<ReturnBlockOnClawPower>(
                choiceContext,
                cardPlay.Target,
                DynamicVars["ReturnBlockOnClawPower"].BaseValue,
                Owner.Creature,
                this);
        }
    }

    protected override void OnUpgrade()
    {
        DynamicVars.Damage.UpgradeValueBy(2m);
        DynamicVars["ReturnBlockOnClawPower"].UpgradeValueBy(1m);
    }
}

public sealed class TwinClaw()
    : PackmasterCard(1, CardType.Attack, CardRarity.Uncommon, TargetType.AnyEnemy), IClawCard
{
    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new DamageVar(3m, ValueProp.Move),
        new IntVar("Sharpen", 2m)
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

        PackmasterCardModifiers.SharpenClaws(Owner, DynamicVars["Sharpen"].IntValue);
    }

    protected override void OnUpgrade()
    {
        DynamicVars["Sharpen"].UpgradeValueBy(2m);
    }
}
