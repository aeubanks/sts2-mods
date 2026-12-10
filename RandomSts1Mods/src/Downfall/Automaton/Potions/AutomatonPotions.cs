using Downfall.Automaton.Powers;
using MegaCrit.Sts2.Core.Models.Cards;

namespace Downfall.Automaton.Potions;

/// <summary>
/// Kio's Clever Concoction (BuildAFunctionPotion, Rare):
/// Choose 1 of 3 random cards to Encode; repeat until you create a Function.
/// If potency > 1, gain additional copies of the compiled Function.
/// </summary>
public sealed class BuildAFunctionPotion : BronzePotion
{
    public override PotionRarity Rarity => PotionRarity.Rare;
    public override PotionUsage Usage => PotionUsage.CombatOnly;
    public override TargetType TargetType => TargetType.Self;

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new IntVar("Copies", 1m)
    ];

    public override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        BronzeCard.EncodeHoverTip,
        BronzeCard.FunctionHoverTip
    ];

    protected override async Task OnUse(PlayerChoiceContext choiceContext, Creature? target)
    {
        if (Owner.Creature.CombatState is not { } combatState
            || !Owner.Creature.IsAlive
            || CombatManager.Instance.IsOverOrEnding)
        {
            return;
        }

        var state = AutomatonCombatState.Get(combatState);
        int extraCopies = Math.Max(0, DynamicVars["Copies"].IntValue - 1);
        state.ExtraFunctionCopiesQueued += extraCopies;

        bool compiled = false;
        try
        {
            compiled = await AutomatonMechanics.BuildFunctionFromChoicesAsync(choiceContext, Owner);
        }
        finally
        {
            if (!compiled && extraCopies > 0)
            {
                state.ExtraFunctionCopiesQueued = Math.Max(0, state.ExtraFunctionCopiesQueued - extraCopies);
            }
        }
    }
}

/// <summary>
/// Vexing Draught (BurnAndBuffPotion, Uncommon):
/// Gain 2 Strength and 2 Dexterity. Add 2 Burns into your Discard Pile.
/// Note: StS 2 Burn has MaxUpgradeLevel == 0 (non-upgradable), so 2 standard Burns are added,
/// and BurnCount is hardcoded (not a DynamicVar) so potion-potency doublers only double Strength/Dexterity.
/// </summary>
public sealed class BurnAndBuffPotion : BronzePotion
{
    private const int BurnCount = 2;

    public override PotionRarity Rarity => PotionRarity.Uncommon;
    public override PotionUsage Usage => PotionUsage.CombatOnly;
    public override TargetType TargetType => TargetType.Self;

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new PowerVar<StrengthPower>(2m),
        new PowerVar<DexterityPower>(2m)
    ];

    public override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromPower<StrengthPower>(),
        HoverTipFactory.FromPower<DexterityPower>(),
        HoverTipFactory.FromCard<Burn>()
    ];

    protected override async Task OnUse(PlayerChoiceContext choiceContext, Creature? target)
    {
        if (Owner.Creature.CombatState is not { } combatState
            || !Owner.Creature.IsAlive
            || CombatManager.Instance.IsOverOrEnding)
        {
            return;
        }

        await PowerCmd.Apply<StrengthPower>(
            choiceContext,
            Owner.Creature,
            DynamicVars.Strength.BaseValue,
            Owner.Creature,
            null);

        if (!Owner.Creature.IsAlive || CombatManager.Instance.IsOverOrEnding)
            return;

        await PowerCmd.Apply<DexterityPower>(
            choiceContext,
            Owner.Creature,
            DynamicVars.Dexterity.BaseValue,
            Owner.Creature,
            null);

        for (int i = 0; i < BurnCount; i++)
        {
            if (!Owner.Creature.IsAlive || CombatManager.Instance.IsOverOrEnding)
                break;

            var burn = combatState.CreateCard<Burn>(Owner);
            await CardPileCmd.AddGeneratedCardToCombat(burn, PileType.Discard, Owner);
        }
    }
}

/// <summary>
/// Alchyrical Elixir (CleanCodePotion, Uncommon):
/// Remove all Compile Error effects from the next Function you create, and it costs 0 until played.
/// </summary>
public sealed class CleanCodePotion : BronzePotion
{
    public override PotionRarity Rarity => PotionRarity.Uncommon;
    public override PotionUsage Usage => PotionUsage.CombatOnly;
    public override TargetType TargetType => TargetType.Self;

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new IntVar("Functions", 1m)
    ];

    public override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        BronzeCard.CompileHoverTip,
        BronzeCard.FunctionHoverTip,
        HoverTipFactory.FromPower<CleanCodePower>(),
        HoverTipFactory.FromPower<FreeFunctionPower>()
    ];

    protected override async Task OnUse(PlayerChoiceContext choiceContext, Creature? target)
    {
        if (!Owner.Creature.IsAlive || CombatManager.Instance.IsOverOrEnding)
            return;

        decimal count = DynamicVars["Functions"].BaseValue;
        await PowerCmd.Apply<CleanCodePower>(choiceContext, Owner.Creature, count, Owner.Creature, null);

        if (Owner.Creature.IsAlive && !CombatManager.Instance.IsOverOrEnding)
            await PowerCmd.Apply<FreeFunctionPower>(choiceContext, Owner.Creature, count, Owner.Creature, null);
    }
}

/// <summary>
/// Machine Oil (FreeFunctionsPotion, Common):
/// Increase all numbers on Encoded cards by 1 except cost.
/// </summary>
public sealed class FreeFunctionsPotion : BronzePotion
{
    public override PotionRarity Rarity => PotionRarity.Common;
    public override PotionUsage Usage => PotionUsage.CombatOnly;
    public override TargetType TargetType => TargetType.Self;

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new IntVar("Amount", 1m)
    ];

    public override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        BronzeCard.EncodeHoverTip
    ];

    protected override Task OnUse(PlayerChoiceContext choiceContext, Creature? target)
    {
        if (!Owner.Creature.IsAlive || CombatManager.Instance.IsOverOrEnding)
            return Task.CompletedTask;

        int amount = DynamicVars["Amount"].IntValue;
        if (amount <= 0)
            return Task.CompletedTask;

        foreach (var card in AutomatonMechanics.GetEncodedCards(Owner))
        {
            card.ApplyFineTune(amount);
        }
        AutomatonMechanics.RefreshOrbVisuals(Owner);
        return Task.CompletedTask;
    }
}
