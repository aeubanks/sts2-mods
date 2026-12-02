using MegaCrit.Sts2.Core.CardSelection;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Cards;
using MegaCrit.Sts2.Core.Models.Orbs;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.ValueProps;
using Packmaster.Core;
using Packmaster.Powers;

namespace Packmaster.Cards.Utility;

public sealed class Excitement()
    : PackmasterCard(0, CardType.Skill, CardRarity.Common, TargetType.Self)
{
    protected override string PortraitKey => "excitement";

    public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Exhaust];

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new EnergyVar(2),
        new IntVar("UsesLeft", 1m)
    ];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.ForEnergy(this),
        HoverTipFactory.FromKeyword(CardKeyword.Exhaust)
    ];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        await PlayerCmd.GainEnergy(DynamicVars.Energy.BaseValue, Owner);
        if (IsUpgraded && DynamicVars["UsesLeft"].IntValue > 1)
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
        if (card == this && IsUpgraded && DynamicVars["UsesLeft"].IntValue <= 1)
        {
            location.pileType = PileType.Exhaust;
        }
        return location;
    }

    protected override void OnUpgrade()
    {
        RemoveKeyword(CardKeyword.Exhaust);
        DynamicVars["UsesLeft"].UpgradeValueBy(1m); // 1 -> 2 uses
    }
}

public sealed class LayeredDefenses()
    : PackmasterCard(1, CardType.Skill, CardRarity.Common, TargetType.Self)
{
    protected override string PortraitKey => "layered_defenses";

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new BlockVar(4m, ValueProp.Move)
    ];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (Owner.PlayerCombatState is not { } pcs)
            return;

        int distinctTypes = pcs.Hand.Cards
            .Where(c => c != this)
            .Select(c => c.Type)
            .Distinct()
            .Count();

        for (int i = 0; i < distinctTypes; i++)
        {
            await CreatureCmd.GainBlock(Owner.Creature, DynamicVars.Block, cardPlay);
        }
    }

    protected override void OnUpgrade()
    {
        DynamicVars.Block.UpgradeValueBy(1m);
    }
}

public sealed class PreemptiveStrike()
    : PackmasterCard(1, CardType.Attack, CardRarity.Common, TargetType.AnyEnemy)
{
    protected override string PortraitKey => "preemptive_strike";

    protected override HashSet<CardTag> CanonicalTags => [CardTag.Strike];

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new DamageVar(6m, ValueProp.Move)
    ];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        ArgumentNullException.ThrowIfNull(cardPlay.Target);
        int hits = cardPlay.Target.Monster is { IntendsToAttack: true } ? 2 : 1;
        await DamageCmd.Attack(DynamicVars.Damage.BaseValue)
            .WithHitCount(hits)
            .FromCard(this, cardPlay)
            .Targeting(cardPlay.Target)
            .WithHitFx("vfx/vfx_attack_slash")
            .Execute(choiceContext);
    }

    protected override void OnUpgrade()
    {
        DynamicVars.Damage.UpgradeValueBy(2m);
    }
}

public sealed class Enrage()
    : PackmasterCard(1, CardType.Skill, CardRarity.Uncommon, TargetType.Self)
{
    protected override string PortraitKey => "enrage";

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new IntVar("Discard", 2m),
        new CardsVar(2)
    ];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromPower<AggressionStancePower>()
    ];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (Owner.PlayerCombatState is { } pcs && !pcs.Hand.IsEmpty)
        {
            int toDiscard = Math.Min(DynamicVars["Discard"].IntValue, pcs.Hand.Cards.Count);
            if (toDiscard > 0)
            {
                var prefs = new CardSelectorPrefs(CardSelectorPrefs.DiscardSelectionPrompt, toDiscard);
                var selected = await CardSelectCmd.FromHand(choiceContext, Owner, prefs, null, this);
                await CardCmd.Discard(choiceContext, selected);
            }
        }

        await CardPileCmd.Draw(choiceContext, DynamicVars.Cards.BaseValue, Owner);
        await StanceHelper.EnterStanceAsync<AggressionStancePower>(choiceContext, Owner.Creature, this);
    }

    protected override void OnUpgrade()
    {
        DynamicVars.Cards.UpgradeValueBy(1m);
    }
}

public sealed class LesserHex()
    : PackmasterCard(0, CardType.Skill, CardRarity.Uncommon, TargetType.AnyEnemy)
{
    protected override string PortraitKey => "lesser_hex";

    public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Exhaust];

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new IntVar("Amount", 1m)
    ];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromPower<WeakPower>(),
        HoverTipFactory.FromPower<VulnerablePower>(),
        HoverTipFactory.FromPower<StrengthPower>(),
        HoverTipFactory.FromCard<GreaterHex>(IsUpgraded)
    ];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        ArgumentNullException.ThrowIfNull(cardPlay.Target);
        decimal amt = DynamicVars["Amount"].BaseValue;
        await PowerCmd.Apply<WeakPower>(choiceContext, cardPlay.Target, amt, Owner.Creature, this);
        await PowerCmd.Apply<VulnerablePower>(choiceContext, cardPlay.Target, amt, Owner.Creature, this);
        await PowerCmd.Apply<StrengthPower>(choiceContext, cardPlay.Target, -amt, Owner.Creature, this);

        if (CombatState is not null)
        {
            var greater = CombatState.CreateCard<GreaterHex>(Owner);
            if (IsUpgraded)
            {
                CardCmd.Upgrade(greater);
            }
            await CardPileCmd.AddGeneratedCardToCombat(greater, PileType.Discard, Owner);
        }
    }

    protected override void OnUpgrade()
    {
        // Upgraded version generates GreaterHex+.
    }
}

public sealed class GreaterHex()
    : PackmasterCard(2, CardType.Skill, CardRarity.Token, TargetType.AnyEnemy, showInCardLibrary: false), IColorlessCard
{
    protected override string PortraitKey => "greater_hex";

    public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Exhaust];

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new IntVar("Amount", 2m)
    ];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromPower<WeakPower>(),
        HoverTipFactory.FromPower<VulnerablePower>(),
        HoverTipFactory.FromPower<StrengthPower>()
    ];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        ArgumentNullException.ThrowIfNull(cardPlay.Target);
        decimal amt = DynamicVars["Amount"].BaseValue;
        await PowerCmd.Apply<WeakPower>(choiceContext, cardPlay.Target, amt, Owner.Creature, this);
        await PowerCmd.Apply<VulnerablePower>(choiceContext, cardPlay.Target, amt, Owner.Creature, this);
        await PowerCmd.Apply<StrengthPower>(choiceContext, cardPlay.Target, -amt, Owner.Creature, this);
    }

    protected override void OnUpgrade()
    {
        EnergyCost.UpgradeBy(-1);
    }
}

public sealed class PlasmaShield()
    : PackmasterCard(2, CardType.Power, CardRarity.Uncommon, TargetType.Self)
{
    protected override string PortraitKey => "plasma_shield";

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new PowerVar<PlasmaShieldPower>(2m),
        new IntVar("Orbs", 1m)
    ];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromOrb<PlasmaOrb>()
    ];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        await PowerCmd.Apply<PlasmaShieldPower>(
            choiceContext,
            Owner.Creature,
            DynamicVars["PlasmaShieldPower"].BaseValue,
            Owner.Creature,
            this);

        int count = DynamicVars["Orbs"].IntValue;
        for (int i = 0; i < count; i++)
        {
            await OrbCmd.Channel<PlasmaOrb>(choiceContext, Owner);
        }
    }

    protected override void OnUpgrade()
    {
        DynamicVars["PlasmaShieldPower"].UpgradeValueBy(2m);
    }
}

public sealed class Replenish()
    : PackmasterCard(1, CardType.Skill, CardRarity.Uncommon, TargetType.Self)
{
    protected override string PortraitKey => "replenish";

    public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Exhaust];

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new CardsVar(2)
    ];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (Owner.PlayerCombatState is not { } pcs || pcs.DiscardPile.IsEmpty)
            return;

        int count = Math.Min(DynamicVars.Cards.IntValue, pcs.DiscardPile.Cards.Count);
        var prefs = new CardSelectorPrefs(SelectionScreenPrompt, count);
        var selected = await CardSelectCmd.FromSimpleGrid(choiceContext, pcs.DiscardPile.Cards.ToList(), Owner, prefs);
        foreach (var card in selected)
        {
            if (pcs.Hand.Cards.Count >= 10)
                break;
            await CardPileCmd.Add(card, PileType.Hand);
        }
    }

    protected override void OnUpgrade()
    {
        RemoveKeyword(CardKeyword.Exhaust);
    }
}

public sealed class Whispers()
    : PackmasterCard(1, CardType.Skill, CardRarity.Uncommon, TargetType.Self)
{
    protected override string PortraitKey => "whispers";

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new CardsVar(3)
    ];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromCard<Dazed>()
    ];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        await CardPileCmd.Draw(choiceContext, DynamicVars.Cards.BaseValue, Owner);
        if (CombatState is not null)
        {
            var dazed = CombatState.CreateCard<Dazed>(Owner);
            await CardPileCmd.AddGeneratedCardToCombat(dazed, PileType.Hand, Owner);
        }
    }

    protected override void OnUpgrade()
    {
        DynamicVars.Cards.UpgradeValueBy(1m);
    }
}

public sealed class Conjuration()
    : PackmasterCard(2, CardType.Skill, CardRarity.Rare, TargetType.Self)
{
    protected override string PortraitKey => "conjuration";

    protected override bool IsPlayable =>
        base.IsPlayable && Owner?.PlayerCombatState?.DrawPile.IsEmpty == false;

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromKeyword(CardKeyword.Exhaust)
    ];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (CombatState is null || Owner.PlayerCombatState is not { } pcs || pcs.DrawPile.IsEmpty)
            return;

        var prefs = new CardSelectorPrefs(SelectionScreenPrompt, 1);
        var selected = (await CardSelectCmd.FromSimpleGrid(choiceContext, pcs.DrawPile.Cards.ToList(), Owner, prefs)).ToList();
        if (selected.Count == 0)
            return;

        var chosen = selected[0];
        if (!IsUpgraded)
        {
            chosen.ExhaustOnNextPlay = true;
        }
        var target = chosen.TargetType == TargetType.AnyEnemy
            ? Owner.RunState.Rng.CombatTargets.NextItem(CombatState.HittableEnemies)
            : null;
        await CardCmd.AutoPlay(choiceContext, chosen, target);
    }

    protected override void OnUpgrade()
    {
        // Upgraded Conjuration does not Exhaust the played card.
    }
}

public sealed class RareStrike()
    : PackmasterCard(1, CardType.Attack, CardRarity.Rare, TargetType.AnyEnemy)
{
    protected override string PortraitKey => "rare_strike";

    protected override HashSet<CardTag> CanonicalTags => [CardTag.Strike];

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new CalculationBaseVar(6m),
        new ExtraDamageVar(2m),
        new CalculatedDamageVar(ValueProp.Move).WithMultiplier((card, _) =>
            card.Owner?.PlayerCombatState is { } pcs
                ? pcs.Hand.Cards.Concat(pcs.DrawPile.Cards).Concat(pcs.DiscardPile.Cards).Count(c => c.Rarity == CardRarity.Rare)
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
        DynamicVars.ExtraDamage.UpgradeValueBy(2m);
    }
}
