using MegaCrit.Sts2.Core.Models.Cards;
using Packmaster.Core;
using Packmaster.Powers;

namespace Packmaster.Cards.Basics;

public sealed class BackToBasic()
    : PackmasterCard(0, CardType.Skill, CardRarity.Rare, TargetType.Self)
{
    private bool _exhaustThisPlay;

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromKeyword(CardKeyword.Exhaust)
    ];

    protected override void DeepCloneFields()
    {
        base.DeepCloneFields();
        _exhaustThisPlay = false;
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        _exhaustThisPlay = false;
        if (Owner.PlayerCombatState is not { } pcs || pcs.DiscardPile.IsEmpty)
            return;

        var prefs = new CardSelectorPrefs(SelectionScreenPrompt, 1);
        var selected = (await CardSelectCmd.FromSimpleGrid(choiceContext, pcs.DiscardPile.Cards.ToList(), Owner, prefs)).ToList();
        if (selected.Count == 0)
            return;

        var picked = selected[0];
        await CardPileCmd.Add(picked, PileType.Hand);
        if (!PackmasterCardModifiers.IsBasicCard(picked))
        {
            _exhaustThisPlay = true;
        }
    }

    public override async Task AfterCardPlayed(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (cardPlay.Card == this && _exhaustThisPlay)
        {
            _exhaustThisPlay = false;
            if (Pile?.Type != PileType.Exhaust)
            {
                await CardCmd.Exhaust(choiceContext, this);
            }
        }
    }

    protected override void OnUpgrade()
    {
        AddKeyword(CardKeyword.Retain);
    }
}

public sealed class BasicHit()
    : PackmasterCard(1, CardType.Skill, CardRarity.Uncommon, TargetType.Self)
{
    public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Exhaust];

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new IntVar("Upgrades", 5m)
    ];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromCard<PackmasterStrike>()
    ];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (CombatState is null)
            return;

        var strike = CombatState.CreateCard<PackmasterStrike>(Owner);
        PackmasterCardModifiers.ForceUpgrade(strike, DynamicVars["Upgrades"].IntValue);
        await CardPileCmd.AddGeneratedCardToCombat(strike, PileType.Hand, Owner);
    }

    protected override void OnUpgrade()
    {
        DynamicVars["Upgrades"].UpgradeValueBy(2m);
    }
}

public sealed class BasicWave()
    : PackmasterCard(1, CardType.Skill, CardRarity.Common, TargetType.AnyEnemy), IBasicCard
{
    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromCard<PackmasterDefend>(IsUpgraded),
        HoverTipFactory.FromCard<PackmasterStrike>(IsUpgraded)
    ];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (CombatState is null)
            return;

        var defend = CombatState.CreateCard<PackmasterDefend>(Owner);
        var strike = CombatState.CreateCard<PackmasterStrike>(Owner);
        int effectiveUpgrades = PackmasterCardModifiers.GetEffectiveUpgradeLevel(this);
        if (effectiveUpgrades > 0)
        {
            PackmasterCardModifiers.ForceUpgrade(defend, effectiveUpgrades);
            PackmasterCardModifiers.ForceUpgrade(strike, effectiveUpgrades);
        }

        await CardCmd.AutoPlay(choiceContext, defend, null);
        if (cardPlay.Target is { IsAlive: true })
        {
            await CardCmd.AutoPlay(choiceContext, strike, cardPlay.Target);
        }
    }

    protected override void OnUpgrade()
    {
        // Upgrade level scales the generated Defend and Strike played by BasicWave.
    }
}

public sealed class ConjureDefends()
    : PackmasterCard(0, CardType.Skill, CardRarity.Uncommon, TargetType.Self)
{
    protected override bool HasEnergyCostX => true;

    public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Ethereal, CardKeyword.Exhaust];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromCard<PackmasterDefend>()
    ];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (CombatState is null)
            return;

        int x = ResolveEnergyXValue();
        var defend = CombatState.CreateCard<PackmasterDefend>(Owner);
        if (x > 1)
        {
            PackmasterCardModifiers.SetExtraPlayCount(defend, x - 1);
        }
        await CardPileCmd.AddGeneratedCardToCombat(defend, PileType.Hand, Owner);

        int refund = Math.Min(1, cardPlay.Resources.EnergySpent);
        if (refund > 0)
        {
            await PlayerCmd.GainEnergy(refund, Owner);
        }
    }

    protected override void OnUpgrade()
    {
        RemoveKeyword(CardKeyword.Ethereal);
    }
}

public sealed class FamiliarKit()
    : PackmasterCard(1, CardType.Power, CardRarity.Rare, TargetType.Self)
{
    private bool _pickupTriggered;

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new PowerVar<StrengthPower>(2m),
        new PowerVar<DexterityPower>(2m),
        new PowerVar<FocusPower>(1m)
    ];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromPower<StrengthPower>(),
        HoverTipFactory.FromPower<DexterityPower>(),
        HoverTipFactory.FromPower<FocusPower>(),
        HoverTipFactory.FromCard<Bash>(),
        HoverTipFactory.FromCard<Survivor>(),
        HoverTipFactory.FromCard<Zap>()
    ];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        await PowerCmd.Apply<StrengthPower>(choiceContext, Owner.Creature, DynamicVars.Strength.BaseValue, Owner.Creature, this);
        await PowerCmd.Apply<DexterityPower>(choiceContext, Owner.Creature, DynamicVars.Dexterity.BaseValue, Owner.Creature, this);
        await PowerCmd.Apply<FocusPower>(choiceContext, Owner.Creature, DynamicVars["FocusPower"].BaseValue, Owner.Creature, this);
    }

    public override async Task AfterCardChangedPiles(CardModel card, PileType oldPileType, AbstractModel? clonedBy)
    {
        if (card == this && !_pickupTriggered && Pile?.Type == PileType.Deck && oldPileType == PileType.None && clonedBy is null)
        {
            _pickupTriggered = true;
            var bash = Owner.RunState.CreateCard<Bash>(Owner);
            var survivor = Owner.RunState.CreateCard<Survivor>(Owner);
            var zap = Owner.RunState.CreateCard<Zap>(Owner);
            await CardPileCmd.Add([bash, survivor, zap], PileType.Deck);
        }
    }

    protected override void OnUpgrade()
    {
        AddKeyword(CardKeyword.Innate);
    }
}

public sealed class LoseIt()
    : PackmasterCard(0, CardType.Skill, CardRarity.Common, TargetType.Self)
{
    public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Exhaust];

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new IntVar("ExtraDraw", 1m)
    ];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromCard<Rummage>(IsUpgraded)
    ];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (CombatState is null || Owner.PlayerCombatState is not { } pcs)
            return;

        int bonus = DynamicVars["ExtraDraw"].IntValue;
        foreach (var existing in pcs.Hand.Cards.Concat(pcs.DrawPile.Cards).Concat(pcs.DiscardPile.Cards).OfType<Rummage>())
        {
            existing.DynamicVars.Cards.BaseValue += bonus;
        }

        var rummage = CombatState.CreateCard<Rummage>(Owner);
        if (IsUpgraded)
        {
            CardCmd.Upgrade(rummage);
        }
        rummage.DynamicVars.Cards.BaseValue += bonus;
        await CardPileCmd.AddGeneratedCardToCombat(rummage, PileType.Hand, Owner);
    }

    protected override void OnUpgrade()
    {
        // Upgraded version generates an upgraded Rummage+.
    }
}

public sealed class OckhamsRazor()
    : PackmasterCard(1, CardType.Power, CardRarity.Uncommon, TargetType.Self)
{
    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new PowerVar<OckhamsPower>(2m)
    ];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        await PowerCmd.Apply<OckhamsPower>(
            choiceContext,
            Owner.Creature,
            DynamicVars["OckhamsPower"].BaseValue,
            Owner.Creature,
            this);
    }

    protected override void OnUpgrade()
    {
        DynamicVars["OckhamsPower"].UpgradeValueBy(1m);
    }
}

public sealed class SimpleTrick()
    : PackmasterCard(0, CardType.Skill, CardRarity.Uncommon, TargetType.Self)
{
    public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Exhaust];

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new PowerVar<SimpleTrickPower>(2m),
        new EnergyVar(1)
    ];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromCard<Cardistry>(IsUpgraded),
        HoverTipFactory.ForEnergy(this)
    ];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (CombatState is null)
            return;

        var cardistry = CombatState.CreateCard<Cardistry>(Owner);
        if (IsUpgraded)
        {
            CardCmd.Upgrade(cardistry);
        }
        await CardPileCmd.AddGeneratedCardToCombat(cardistry, PileType.Hand, Owner);

        await PowerCmd.Apply<SimpleTrickPower>(
            choiceContext,
            Owner.Creature,
            DynamicVars["SimpleTrickPower"].BaseValue,
            Owner.Creature,
            this);
    }

    protected override void OnUpgrade()
    {
        DynamicVars["SimpleTrickPower"].UpgradeValueBy(1m);
    }
}

public sealed class SimplifiedStrike()
    : PackmasterCard(2, CardType.Attack, CardRarity.Rare, TargetType.AnyEnemy)
{
    protected override HashSet<CardTag> CanonicalTags => [CardTag.Strike];

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new CalculationBaseVar(0m),
        new ExtraDamageVar(3m),
        new CalculatedDamageVar(ValueProp.Move).WithMultiplier((card, _) => GetBasicCardsPlayedThisCombat(card.Owner))
    ];

    private static int GetBasicCardsPlayedThisCombat(Player? owner)
    {
        if (owner is null || !CombatManager.Instance.IsInProgress)
            return 0;

        return CombatManager.Instance.History.CardPlaysFinished
            .Count(e => e.CardPlay.Card.Owner == owner && PackmasterCardModifiers.IsBasicCard(e.CardPlay.Card));
    }

    public override async Task BeforeHandDraw(Player player, PlayerChoiceContext choiceContext, ICombatState combatState)
    {
        if (IsUpgraded
            && player == Owner
            && combatState.RoundNumber == 1
            && Pile?.Type == PileType.Draw)
        {
            // Unnate: place at bottom of Draw Pile before Turn 1 hand draw.
            await CardPileCmd.Add(this, PileType.Draw, CardPilePosition.Bottom, skipVisuals: true);
        }
    }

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
        // Upgraded version is Unnate (starts at the bottom of your Draw Pile).
    }
}

public sealed class Simplify()
    : PackmasterCard(0, CardType.Skill, CardRarity.Common, TargetType.Self)
{
    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new IntVar("Upgrades", 1m)
    ];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (Owner.PlayerCombatState is not { } pcs)
            return;

        CardModel? found = pcs.DrawPile.Cards.FirstOrDefault(PackmasterCardModifiers.IsBasicCard)
            ?? pcs.DiscardPile.Cards.FirstOrDefault(PackmasterCardModifiers.IsBasicCard);

        if (found is null)
            return;

        await CardPileCmd.Add(found, PileType.Draw, CardPilePosition.Top);
        await CardPileCmd.Draw(choiceContext, 1m, Owner);

        int times = DynamicVars["Upgrades"].IntValue;
        PackmasterCardModifiers.ForceUpgrade(found, times);
    }

    protected override void OnUpgrade()
    {
        DynamicVars["Upgrades"].UpgradeValueBy(1m);
    }
}
