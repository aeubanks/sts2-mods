using Downfall.Hermit.Powers;

namespace Downfall.Hermit.Potions;

public sealed class BlackBile : HermitPotion
{
    public override PotionRarity Rarity => PotionRarity.Uncommon;
    public override PotionUsage Usage => PotionUsage.CombatOnly;
    public override TargetType TargetType => TargetType.AnyEnemy;

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new PowerVar<BruisePower>(6m)
    ];

    public override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromPower<BruisePower>()
    ];

    protected override async Task OnUse(PlayerChoiceContext choiceContext, Creature? target)
    {
        PotionModel.AssertValidForTargetedPotion(target);
        await PowerCmd.Apply<BruisePower>(
            choiceContext,
            target!,
            DynamicVars[nameof(BruisePower)].BaseValue,
            Owner.Creature,
            null);
    }
}

public sealed class Eclipse : HermitPotion
{
    public override PotionRarity Rarity => PotionRarity.Rare;
    public override PotionUsage Usage => PotionUsage.CombatOnly;
    public override TargetType TargetType => TargetType.Self;

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new CardsVar(1)
    ];

    public override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromKeyword(CardKeyword.Exhaust)
    ];

    protected override async Task OnUse(PlayerChoiceContext choiceContext, Creature? target)
    {
        var hand = PileType.Hand.GetPile(Owner);
        var exhaustCards = PileType.Exhaust.GetPile(Owner).Cards.ToList();
        if (exhaustCards.Count == 0 || hand.Cards.Count >= CardPile.MaxCardsInHand)
            return;

        int maxPick = Math.Min(DynamicVars.Cards.IntValue, exhaustCards.Count);
        var prompt = new LocString("potions", "DOWNFALL-ECLIPSE.selectionScreenPrompt");
        var prefs = new CardSelectorPrefs(prompt, maxPick);
        var chosen = (await CardSelectCmd.FromSimpleGrid(choiceContext, exhaustCards, Owner, prefs)).ToList();

        foreach (var card in chosen)
        {
            if (hand.Cards.Count >= CardPile.MaxCardsInHand)
                break;

            await CardPileCmd.Add(card, PileType.Hand);
            if (!card.EnergyCost.CostsX && card.EnergyCost.GetWithModifiers(CostModifiers.All) > 0)
            {
                card.EnergyCost.SetThisTurn(0, reduceOnly: true);
            }
        }
    }
}

public sealed class Tonic : HermitPotion
{
    public override PotionRarity Rarity => PotionRarity.Common;
    public override PotionUsage Usage => PotionUsage.CombatOnly;
    public override TargetType TargetType => TargetType.Self;

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new PowerVar<RuggedPower>(1m)
    ];

    public override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromPower<RuggedPower>()
    ];

    protected override async Task OnUse(PlayerChoiceContext choiceContext, Creature? target)
    {
        await PowerCmd.Apply<RuggedPower>(
            choiceContext,
            Owner.Creature,
            DynamicVars[nameof(RuggedPower)].BaseValue,
            Owner.Creature,
            null);
    }
}
