using Downfall.Awakened.Powers;

namespace Downfall.Awakened.Potions;

public sealed class CultistsDelight : AwakenedPotion
{
    public override PotionRarity Rarity => PotionRarity.Rare;
    public override PotionUsage Usage => PotionUsage.CombatOnly;
    public override TargetType TargetType => TargetType.Self;

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new PowerVar<StrengthPower>(1m)
    ];

    public override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromPower<StrengthPower>()
    ];

    protected override async Task OnUse(PlayerChoiceContext choiceContext, Creature? target)
    {
        await PowerCmd.Apply<AwakenedCuriosityPower>(
            choiceContext,
            Owner.Creature,
            DynamicVars.Strength.BaseValue,
            Owner.Creature,
            null);

        await AddRandomPowerToHandAsync();
    }
}

public sealed class PhaseSkip : AwakenedPotion
{
    public override PotionRarity Rarity => PotionRarity.Rare;
    public override PotionUsage Usage => PotionUsage.CombatOnly;
    public override TargetType TargetType => TargetType.Self;

    protected override async Task OnUse(PlayerChoiceContext choiceContext, Creature? target)
    {
        if (Owner.Creature.CombatState is { } combatState)
        {
            await AwakenedSpellbook.TryCheckAwakeningAsync(combatState, Owner, choiceContext, force: true);
        }

        if (Owner.PlayerCombatState is { } pcs)
        {
            foreach (var card in pcs.AllCards.ToList())
            {
                if (card.IsUpgradable)
                {
                    CardCmd.Upgrade(card);
                }
            }
        }
    }
}

public sealed class SacramentalWine : AwakenedPotion
{
    public override PotionRarity Rarity => PotionRarity.Uncommon;
    public override PotionUsage Usage => PotionUsage.CombatOnly;
    public override TargetType TargetType => TargetType.Self;

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new BlockVar(3m, ValueProp.Unpowered)
    ];

    public override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.Static(StaticHoverTip.Block)
    ];

    protected override async Task OnUse(PlayerChoiceContext choiceContext, Creature? target)
    {
        await PowerCmd.Apply<SacramentPower>(
            choiceContext,
            Owner.Creature,
            DynamicVars.Block.BaseValue,
            Owner.Creature,
            null);

        await AddRandomPowerToHandAsync();
    }
}

public sealed class SneckoPowersPotion : AwakenedPotion
{
    public override PotionRarity Rarity => PotionRarity.Common;
    public override PotionUsage Usage => PotionUsage.CombatOnly;
    public override TargetType TargetType => TargetType.Self;

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new CardsVar(1)
    ];

    protected override async Task OnUse(PlayerChoiceContext choiceContext, Creature? target)
    {
        if (Owner.Creature.CombatState is not { } combatState)
            return;

        var pool = ModelDb.AllCharacters
            .Where(c => c.CardPool != Owner.Character.CardPool)
            .SelectMany(c => c.CardPool.AllCards)
            .Where(c => c.Type == CardType.Power
                && c.CanBeGeneratedInCombat
                && c.Rarity is CardRarity.Common or CardRarity.Uncommon or CardRarity.Rare)
            .Distinct()
            .ToList();

        if (pool.Count == 0)
            return;

        var rng = Owner.RunState.Rng.CombatCardGeneration;
        var choices = new List<CardModel>(3);
        int pickCount = Math.Min(3, pool.Count);
        for (int i = 0; i < pickCount; i++)
        {
            int idx = rng.NextInt(pool.Count);
            var canonical = pool[idx];
            pool.RemoveAt(idx);
            var preview = combatState.CreateCard(canonical, Owner);
            if (!preview.EnergyCost.CostsX)
            {
                preview.SetToFreeThisTurn();
            }
            choices.Add(preview);
        }

        var chosen = await CardSelectCmd.FromChooseACardScreen(choiceContext, choices, Owner, canSkip: true);
        if (chosen is null)
            return;

        int copies = DynamicVars.Cards.IntValue;
        for (int i = 0; i < copies; i++)
        {
            var copy = i == 0 ? chosen : combatState.CreateCard(chosen.CanonicalInstance, Owner);
            if (!copy.EnergyCost.CostsX)
            {
                copy.SetToFreeThisTurn();
            }
            await CardPileCmd.AddGeneratedCardToCombat(copy, PileType.Hand, Owner);
        }
    }
}
