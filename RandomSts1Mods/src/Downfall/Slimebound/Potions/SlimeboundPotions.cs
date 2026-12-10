using Downfall.Slimebound.Powers;

namespace Downfall.Slimebound.Potions;

public sealed class SlimedPotion : SlimePotion
{
    public override PotionRarity Rarity => PotionRarity.Common;
    public override PotionUsage Usage => PotionUsage.CombatOnly;
    public override TargetType TargetType => TargetType.AnyEnemy;

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new PowerVar<SlimedPower>(15m)
    ];

    public override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        SlimeCard.GoopHoverTip
    ];

    protected override async Task OnUse(PlayerChoiceContext choiceContext, Creature? target)
    {
        AssertValidForTargetedPotion(target);
        await SlimeMechanics.ApplyGoopAsync(choiceContext, target!, Owner, DynamicVars["SlimedPower"].IntValue, null);
    }
}

public sealed class SlimyTonguePotion : SlimePotion
{
    public override PotionRarity Rarity => PotionRarity.Uncommon;
    public override PotionUsage Usage => PotionUsage.CombatOnly;
    public override TargetType TargetType => TargetType.Self;

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new PowerVar<AcidTonguePower>(2m)
    ];

    public override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        SlimeCard.GoopHoverTip
    ];

    protected override async Task OnUse(PlayerChoiceContext choiceContext, Creature? target)
    {
        await PowerCmd.Apply<AcidTonguePower>(
            choiceContext,
            Owner.Creature,
            DynamicVars["AcidTonguePower"].BaseValue,
            Owner.Creature,
            null);
    }
}

public sealed class SpawnSlimePotion : SlimePotion
{
    public override PotionRarity Rarity => PotionRarity.Rare;
    public override PotionUsage Usage => PotionUsage.CombatOnly;
    public override TargetType TargetType => TargetType.Self;

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new IntVar("Slimes", 3m)
    ];

    public override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        SlimeCard.SplitHoverTip
    ];

    protected override async Task OnUse(PlayerChoiceContext choiceContext, Creature? target)
    {
        int count = DynamicVars["Slimes"].IntValue;
        var rng = Owner.RunState.Rng.CombatCardGeneration;
        for (int i = 0; i < count; i++)
        {
            if (!Owner.Creature.IsAlive || CombatManager.Instance.IsOverOrEnding)
                break;

            if (rng.NextInt(2) == 0)
                await SlimeMechanics.SpawnSpecialistSlimeAsync(choiceContext, Owner);
            else
                await SlimeMechanics.SpawnNormalSlimeAsync(choiceContext, Owner);
        }
    }
}

public sealed class ThreeZeroPotion : SlimePotion
{
    public override PotionRarity Rarity => PotionRarity.Rare;
    public override PotionUsage Usage => PotionUsage.CombatOnly;
    public override TargetType TargetType => TargetType.Self;

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new CardsVar(4)
    ];

    protected override async Task OnUse(PlayerChoiceContext choiceContext, Creature? target)
    {
        if (Owner.Creature.CombatState is not { } combatState)
            return;

        var zeroCostPool = Owner.Character.CardPool
            .GetUnlockedCards(Owner.UnlockState, Owner.RunState.CardMultiplayerConstraint)
            .Where(c => c.CanBeGeneratedInCombat
                && c.Rarity is CardRarity.Common or CardRarity.Uncommon or CardRarity.Rare
                && c.EnergyCost.Canonical == 0
                && !c.EnergyCost.CostsX)
            .ToList();

        if (zeroCostPool.Count == 0)
            return;

        int count = DynamicVars.Cards.IntValue;
        var rng = Owner.RunState.Rng.CombatCardGeneration;
        for (int i = 0; i < count; i++)
        {
            if (!Owner.Creature.IsAlive || CombatManager.Instance.IsOverOrEnding)
                break;

            var template = zeroCostPool[rng.NextInt(zeroCostPool.Count)];
            var card = combatState.CreateCard(template, Owner);
            await CardPileCmd.AddGeneratedCardToCombat(card, PileType.Hand, Owner);
        }
    }
}
