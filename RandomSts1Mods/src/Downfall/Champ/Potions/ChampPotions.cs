using Downfall.Champ.Cards;
using Downfall.Champ.Powers;

namespace Downfall.Champ.Potions;

public sealed class CounterstrikePotion : ChampPotion
{
    public override PotionRarity Rarity => PotionRarity.Common;
    public override PotionUsage Usage => PotionUsage.CombatOnly;
    public override TargetType TargetType => TargetType.Self;

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new PowerVar<CounterPower>(25m)
    ];

    public override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromPower<CounterPower>()
    ];

    protected override async Task OnUse(PlayerChoiceContext choiceContext, Creature? target)
    {
        await PowerCmd.Apply<CounterPower>(
            choiceContext,
            Owner.Creature,
            DynamicVars[nameof(CounterPower)].BaseValue,
            Owner.Creature,
            null);
    }
}

public sealed class OpenerPotion : ChampPotion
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
        ChampCard.BerserkerHoverTip,
        ChampCard.DefensiveHoverTip
    ];

    protected override async Task OnUse(PlayerChoiceContext choiceContext, Creature? target)
    {
        if (Owner.Creature.CombatState is not { } combatState || CombatManager.Instance.IsOverOrEnding)
            return;

        CardModel[] berserkerOpeners =
        [
            ModelDb.Card<BerserkersShout>(),
            ModelDb.Card<FocusedDefense>(),
            ModelDb.Card<RecklessLeap>()
        ];

        CardModel[] defensiveOpeners =
        [
            ModelDb.Card<DefensiveShout>(),
            ModelDb.Card<Endure>(),
            ModelDb.Card<RageSigil>()
        ];

        var rng = Owner.RunState.Rng.CombatCardGeneration;
        var berserkerChoice = combatState.CreateCard(berserkerOpeners[rng.NextInt(berserkerOpeners.Length)], Owner);
        var defensiveChoice = combatState.CreateCard(defensiveOpeners[rng.NextInt(defensiveOpeners.Length)], Owner);
        berserkerChoice.EnergyCost.SetThisTurnOrUntilPlayed(0, reduceOnly: true);
        defensiveChoice.EnergyCost.SetThisTurnOrUntilPlayed(0, reduceOnly: true);

        var choices = new List<CardModel>(2) { berserkerChoice, defensiveChoice };

        var picked = await CardSelectCmd.FromChooseACardScreen(choiceContext, choices, Owner);
        if (picked is null || !Owner.Creature.IsAlive || CombatManager.Instance.IsOverOrEnding)
            return;

        int copies = Math.Max(1, DynamicVars.Cards.IntValue);
        for (int i = 0; i < copies; i++)
        {
            var copy = i == 0 ? picked : picked.CreateClone();
            copy.EnergyCost.SetThisTurnOrUntilPlayed(0, reduceOnly: true);
            await CardPileCmd.AddGeneratedCardToCombat(copy, PileType.Hand, Owner);
        }
    }
}

public sealed class TechPotion : ChampPotion
{
    public override PotionRarity Rarity => PotionRarity.Uncommon;
    public override PotionUsage Usage => PotionUsage.CombatOnly;
    public override TargetType TargetType => TargetType.Self;

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new RepeatVar(5)
    ];

    protected override async Task OnUse(PlayerChoiceContext choiceContext, Creature? target)
    {
        await ChampStances.TriggerSkillBonusAsync(Owner, choiceContext, times: DynamicVars.Repeat.IntValue);
    }
}

public sealed class UltimateStancePotion : ChampPotion
{
    public override PotionRarity Rarity => PotionRarity.Rare;
    public override PotionUsage Usage => PotionUsage.CombatOnly;
    public override TargetType TargetType => TargetType.Self;

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new PowerVar<UltimateFormPower>(1m)
    ];

    public override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        ChampCard.UltimateHoverTip
    ];

    protected override async Task OnUse(PlayerChoiceContext choiceContext, Creature? target)
    {
        await ChampStances.EnterStanceAsync(Owner, ChampStanceKind.Ultimate, choiceContext);

        if (Owner.Creature.IsAlive && !CombatManager.Instance.IsOverOrEnding)
        {
            await PowerCmd.Apply<UltimateFormPower>(
                choiceContext,
                Owner.Creature,
                DynamicVars[nameof(UltimateFormPower)].BaseValue,
                Owner.Creature,
                null);
        }
    }
}
