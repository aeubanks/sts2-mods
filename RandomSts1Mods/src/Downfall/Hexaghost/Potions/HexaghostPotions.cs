using Downfall.Core;
using Downfall.Hexaghost.Powers;

namespace Downfall.Hexaghost.Potions;

/// <summary>
/// Combustive Fluid (DoubleChargePotion): Ignite the current Ghostflame 3 times.
/// </summary>
public sealed class DoubleChargePotion : HexaPotion
{
    public override PotionRarity Rarity => PotionRarity.Uncommon;
    public override PotionUsage Usage => PotionUsage.CombatOnly;
    public override TargetType TargetType => TargetType.Self;

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new IntVar("IgniteCount", 3m)
    ];

    public override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HexaCard.IgniteHoverTip,
        HexaCard.GhostflameHoverTip
    ];

    protected override async Task OnUse(PlayerChoiceContext choiceContext, Creature? target)
    {
        int count = DynamicVars["IgniteCount"].IntValue;
        for (int i = 0; i < count; i++)
        {
            if (!Owner.Creature.IsAlive || CombatManager.Instance.IsOverOrEnding)
                break;

            await HexaMechanics.IgniteActiveAsync(choiceContext, Owner, extinguishFirstIfIgnited: true);
        }
    }
}

/// <summary>
/// Ecto-Cooler (EctoCoolerPotion): Choose 1 of 3 random Ethereal cards and add it
/// (or {Cards} copies) to your Hand. It costs 0 this turn.
/// </summary>
public sealed class EctoCoolerPotion : HexaPotion
{
    public override PotionRarity Rarity => PotionRarity.Common;
    public override PotionUsage Usage => PotionUsage.CombatOnly;
    public override TargetType TargetType => TargetType.Self;

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new CardsVar(1)
    ];

    public override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromKeyword(CardKeyword.Ethereal)
    ];

    protected override async Task OnUse(PlayerChoiceContext choiceContext, Creature? target)
    {
        if (Owner.Creature.CombatState is not { } combatState
            || !Owner.Creature.IsAlive
            || CombatManager.Instance.IsOverOrEnding)
        {
            return;
        }

        var pool = Owner.Character.CardPool
            .GetUnlockedCards(Owner.UnlockState, Owner.RunState.CardMultiplayerConstraint)
            .Where(c => c.CanBeGeneratedInCombat
                && c.Rarity is CardRarity.Common or CardRarity.Uncommon or CardRarity.Rare
                && c.Type is not CardType.Status and not CardType.Curse
                && c.CanonicalKeywords.Contains(CardKeyword.Ethereal))
            .Distinct()
            .ToList();

        if (pool.Count == 0)
        {
            pool = ModelDb.CardPool<HexaCardPool>().AllCards
                .Where(c => c.CanBeGeneratedInCombat
                    && c.Rarity is CardRarity.Common or CardRarity.Uncommon or CardRarity.Rare
                    && c.CanonicalKeywords.Contains(CardKeyword.Ethereal))
                .Distinct()
                .ToList();
        }

        if (pool.Count == 0)
            return;

        var rng = Owner.RunState.Rng.CombatCardGeneration;
        int pickCount = Math.Min(3, pool.Count);
        var choices = new List<CardModel>(pickCount);
        for (int i = 0; i < pickCount; i++)
        {
            int idx = rng.NextInt(pool.Count);
            var canonical = pool[idx];
            pool.RemoveAt(idx);

            var preview = combatState.CreateCard(canonical, Owner);
            if (!preview.EnergyCost.CostsX)
                preview.SetToFreeThisTurn();
            choices.Add(preview);
        }

        var chosen = await CardSelectCmd.FromChooseACardScreen(choiceContext, choices, Owner, canSkip: true);
        if (chosen is null || !Owner.Creature.IsAlive || CombatManager.Instance.IsOverOrEnding)
            return;

        int copies = DynamicVars.Cards.IntValue;
        for (int i = 0; i < copies; i++)
        {
            if (!Owner.Creature.IsAlive || CombatManager.Instance.IsOverOrEnding)
                break;

            var copy = i == 0 ? chosen : combatState.CreateCard(chosen.CanonicalInstance, Owner);
            if (!copy.EnergyCost.CostsX)
                copy.SetToFreeThisTurn();
            await CardPileCmd.AddGeneratedCardToCombat(copy, PileType.Hand, Owner);
        }
    }
}

/// <summary>
/// Inferno Potion (InfernoChargePotion): Your Ghostflame effects affect ALL enemies this combat
/// (stacking repeat count with Sacred Bark / multiple uses).
/// </summary>
public sealed class InfernoChargePotion : HexaPotion
{
    public override PotionRarity Rarity => PotionRarity.Rare;
    public override PotionUsage Usage => PotionUsage.CombatOnly;
    public override TargetType TargetType => TargetType.Self;

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new PowerVar<FlameAffectAllEnemiesPower>(1m)
    ];

    public override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HexaCard.IgniteHoverTip,
        HexaCard.GhostflameHoverTip
    ];

    protected override async Task OnUse(PlayerChoiceContext choiceContext, Creature? target)
    {
        if (!Owner.Creature.IsAlive || CombatManager.Instance.IsOverOrEnding)
            return;

        await PowerCmd.Apply<FlameAffectAllEnemiesPower>(
            choiceContext,
            Owner.Creature,
            DynamicVars[nameof(FlameAffectAllEnemiesPower)].BaseValue,
            Owner.Creature,
            null);
    }
}

/// <summary>
/// Molotov (SoulburnPotion): Apply 40 Soulburn to target enemy.
/// </summary>
public sealed class SoulburnPotion : HexaPotion
{
    public override PotionRarity Rarity => PotionRarity.Uncommon;
    public override PotionUsage Usage => PotionUsage.CombatOnly;
    public override TargetType TargetType => TargetType.AnyEnemy;

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new PowerVar<SoulburnPower>(40m)
    ];

    public override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HexaCard.SoulburnHoverTip
    ];

    protected override async Task OnUse(PlayerChoiceContext choiceContext, Creature? target)
    {
        if (target is null || !target.IsAlive || CombatManager.Instance.IsOverOrEnding)
            return;

        await HexaMechanics.ApplySoulburnAsync(
            choiceContext,
            target,
            DynamicVars[nameof(SoulburnPower)].IntValue,
            Owner.Creature);
    }
}
