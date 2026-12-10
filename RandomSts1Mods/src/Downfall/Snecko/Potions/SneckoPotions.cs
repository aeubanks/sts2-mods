using Downfall.Snecko.Powers;
using MegaCrit.Sts2.Core.Nodes.Cards;
using MegaCrit.Sts2.Core.Rewards;

namespace Downfall.Snecko.Potions;

public sealed class CheatPotion : SneckoPotion
{
    public override PotionRarity Rarity => PotionRarity.Common;
    public override PotionUsage Usage => PotionUsage.CombatOnly;
    public override TargetType TargetType => TargetType.Self;

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new PowerVar<CheatPower>(3m)
    ];

    public override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        SneckoCard.OverflowHoverTip
    ];

    protected override async Task OnUse(PlayerChoiceContext choiceContext, Creature? target)
    {
        await PowerCmd.Apply<CheatPower>(
            choiceContext,
            Owner.Creature,
            DynamicVars[nameof(CheatPower)].BaseValue,
            Owner.Creature,
            null);
    }
}

public sealed class DiceRollPotion : SneckoPotion
{
    public const int ChoiceCount = 3;

    public override PotionRarity Rarity => PotionRarity.Rare;
    public override PotionUsage Usage => PotionUsage.CombatOnly;
    public override TargetType TargetType => TargetType.Self;

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new IntVar("RewardCount", 1m)
    ];

    public override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        SneckoCard.OffclassHoverTip
    ];

    protected override Task OnUse(PlayerChoiceContext choiceContext, Creature? target)
    {
        if (Owner.RunState.CurrentRoom is not CombatRoom combatRoom)
            return Task.CompletedTask;

        int rewardCount = DynamicVars["RewardCount"].IntValue;
        var offclassPools = ModelDb.AllCharacters
            .Where(c => c.CardPool != Owner.Character.CardPool)
            .Select(c => c.CardPool)
            .ToArray();
        var rerollOptions = new CardCreationOptions(
            offclassPools,
            CardCreationSource.Encounter,
            CardRarityOddsType.RegularEncounter);

        for (int i = 0; i < rewardCount; i++)
        {
            var cards = SneckoOffclass.GenerateDistinctOffclassDeckCards(
                Owner,
                ChoiceCount,
                c => c.Rarity == CardRarity.Uncommon,
                upgradeAll: true,
                rng: Owner.RunState.Rng.CombatCardGeneration);

            if (cards.Count > 0)
            {
                combatRoom.AddExtraReward(
                    Owner,
                    new CardReward(cards, CardCreationSource.Encounter, Owner, rerollOptions));
            }
        }

        return Task.CompletedTask;
    }
}

public sealed class MuddlingPotion : SneckoPotion
{
    public override PotionRarity Rarity => PotionRarity.Common;
    public override PotionUsage Usage => PotionUsage.CombatOnly;
    public override TargetType TargetType => TargetType.Self;

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new CardsVar(2)
    ];

    public override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        SneckoCard.MuddleHoverTip
    ];

    protected override async Task OnUse(PlayerChoiceContext choiceContext, Creature? target)
    {
        await SneckoMechanics.MuddleHighestCostInHandAsync(
            choiceContext,
            Owner,
            DynamicVars.Cards.IntValue,
            noThree: true);
    }
}

public sealed class OffclassReductionPotion : SneckoPotion
{
    public override PotionRarity Rarity => PotionRarity.Uncommon;
    public override PotionUsage Usage => PotionUsage.CombatOnly;
    public override TargetType TargetType => TargetType.Self;

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new IntVar("CostReduction", 1m)
    ];

    public override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        SneckoCard.OffclassHoverTip
    ];

    protected override Task OnUse(PlayerChoiceContext choiceContext, Creature? target)
    {
        int reduction = DynamicVars["CostReduction"].IntValue;
        foreach (var card in PileType.Hand.GetPile(Owner).Cards.ToList())
        {
            if (SneckoOffclass.IsOffclass(card, Owner) && !card.EnergyCost.CostsX && card.EnergyCost.Canonical >= 0)
            {
                card.EnergyCost.AddThisCombat(-reduction, reduceOnly: true);
                NCard.FindOnTable(card)?.PlayRandomizeCostAnim();
            }
        }
        return Task.CompletedTask;
    }
}
