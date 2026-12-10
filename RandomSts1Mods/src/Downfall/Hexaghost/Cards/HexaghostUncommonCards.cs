using Downfall.Core;
using Downfall.Hexaghost.Orbs;
using Downfall.Hexaghost.Powers;

namespace Downfall.Hexaghost.Cards;

/// <summary>
/// Ethereal. Afterlife. Gain 3 (4) Strength. Gain 1 Dexterity.
/// Afterlife: Gain 1 Dexterity.
/// </summary>
public sealed class BurningQuestion() : HexaCard(2, CardType.Skill, CardRarity.Uncommon, TargetType.Self)
{
    public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Ethereal];
    public override bool HasAfterlife => true;

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new PowerVar<StrengthPower>(3m),
        new PowerVar<DexterityPower>(1m)
    ];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        AfterlifeHoverTip,
        HoverTipFactory.FromPower<StrengthPower>(),
        HoverTipFactory.FromPower<DexterityPower>()
    ];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        await PowerCmd.Apply<StrengthPower>(choiceContext, Owner.Creature, DynamicVars.Strength.BaseValue, Owner.Creature, this);
        if (Owner.Creature.IsAlive && !CombatManager.Instance.IsOverOrEnding)
            await PowerCmd.Apply<DexterityPower>(choiceContext, Owner.Creature, DynamicVars.Dexterity.BaseValue, Owner.Creature, this);
    }

    protected override async Task OnAfterlifeAsync(PlayerChoiceContext choiceContext, bool causedByEthereal)
    {
        await PowerCmd.Apply<DexterityPower>(choiceContext, Owner.Creature, DynamicVars.Dexterity.BaseValue, Owner.Creature, this);
    }

    protected override void OnUpgrade()
    {
        DynamicVars.Strength.UpgradeValueBy(1m);
    }
}

/// <summary>
/// Ignite the previous Ghostflame 2 times. Exhaust (Upgraded: does not Exhaust).
/// </summary>
public sealed class CatchUp() : HexaCard(1, CardType.Skill, CardRarity.Uncommon, TargetType.Self)
{
    public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Exhaust];

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new IntVar("Repeats", 2m)
    ];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        IgniteHoverTip,
        GhostflameHoverTip
    ];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        int repeats = DynamicVars["Repeats"].IntValue;
        for (int i = 0; i < repeats; i++)
        {
            if (!Owner.Creature.IsAlive || CombatManager.Instance.IsOverOrEnding)
                break;

            var prev = HexaMechanics.GetPreviousGhostflame(Owner);
            if (prev is null)
                break;

            await HexaMechanics.IgniteAsync(choiceContext, Owner, prev, extinguishFirstIfIgnited: true);
        }
    }

    protected override void OnUpgrade()
    {
        RemoveKeyword(CardKeyword.Exhaust);
    }
}

/// <summary>
/// Apply 6 (8) Soulburn. Repeat for each Ignited Ghostflame.
/// </summary>
public sealed class ChargedBarrage() : HexaCard(1, CardType.Skill, CardRarity.Uncommon, TargetType.AnyEnemy)
{
    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new IntVar("Soulburn", 6m)
    ];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        SoulburnHoverTip,
        IgniteHoverTip,
        GhostflameHoverTip
    ];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        ArgumentNullException.ThrowIfNull(cardPlay.Target);
        int amount = DynamicVars["Soulburn"].IntValue;
        int totalHits = 1 + HexaMechanics.GetIgnitedCount(Owner);

        for (int i = 0; i < totalHits; i++)
        {
            if (!cardPlay.Target.IsAlive || CombatManager.Instance.IsOverOrEnding)
                break;
            await ApplySoulburnAsync(choiceContext, cardPlay.Target, amount);
        }
    }

    protected override void OnUpgrade()
    {
        DynamicVars["Soulburn"].UpgradeValueBy(2m);
    }
}

/// <summary>
/// Deal 3 (5) damage. Repeat for each Ignited Ghostflame.
/// </summary>
public sealed class Divider() : HexaCard(1, CardType.Attack, CardRarity.Uncommon, TargetType.AnyEnemy)
{
    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new DamageVar(3m, ValueProp.Move)
    ];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        IgniteHoverTip,
        GhostflameHoverTip
    ];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        ArgumentNullException.ThrowIfNull(cardPlay.Target);
        int hits = 1 + HexaMechanics.GetIgnitedCount(Owner);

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

/// <summary>
/// Gain 1 (2) Intensity.
/// </summary>
public sealed class EmpoweredFlame() : HexaCard(1, CardType.Power, CardRarity.Uncommon, TargetType.Self)
{
    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new PowerVar<EnhancePower>(1m)
    ];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        IntensityHoverTip
    ];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        await PowerCmd.Apply<EnhancePower>(
            choiceContext,
            Owner.Creature,
            DynamicVars[nameof(EnhancePower)].BaseValue,
            Owner.Creature,
            this);
    }

    protected override void OnUpgrade()
    {
        DynamicVars[nameof(EnhancePower)].UpgradeValueBy(1m);
    }
}

/// <summary>
/// Eerie Expedition (EtherealExpedition): Add a random Ethereal card into your Hand.
/// It costs 0 this turn. Exhaust. Cost: 1 (0).
/// </summary>
public sealed class EtherealExpedition() : HexaCard(1, CardType.Skill, CardRarity.Uncommon, TargetType.Self)
{
    public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Exhaust];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromKeyword(CardKeyword.Ethereal)
    ];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (Owner.Creature.CombatState is not { } combatState)
            return;

        var candidates = Owner.Character.CardPool
            .GetUnlockedCards(Owner.UnlockState, Owner.RunState.CardMultiplayerConstraint)
            .Where(c => c.CanBeGeneratedInCombat
                && c.Rarity is CardRarity.Common or CardRarity.Uncommon or CardRarity.Rare
                && c.CanonicalKeywords.Contains(CardKeyword.Ethereal))
            .ToList();

        CardModel chosenCanonical = candidates.Count > 0
            ? Owner.RunState.Rng.CombatCardGeneration.NextItem(candidates)!
            : ModelDb.Card<Sear>();

        var generated = combatState.CreateCard(chosenCanonical, Owner);
        generated.EnergyCost.SetThisTurn(0, reduceOnly: true);
        await CardPileCmd.AddGeneratedCardToCombat(generated, PileType.Hand, Owner);
    }

    protected override void OnUpgrade()
    {
        EnergyCost.UpgradeBy(-1);
    }
}

/// <summary>
/// Whenever Soulburn detonates on an enemy, apply 12 (16) Soulburn to them after detonation.
/// </summary>
public sealed class ExtraCrispy() : HexaCard(1, CardType.Power, CardRarity.Uncommon, TargetType.Self)
{
    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new PowerVar<CrispyPower>(12m)
    ];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        SoulburnHoverTip
    ];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        await PowerCmd.Apply<CrispyPower>(
            choiceContext,
            Owner.Creature,
            DynamicVars[nameof(CrispyPower)].BaseValue,
            Owner.Creature,
            this);
    }

    protected override void OnUpgrade()
    {
        DynamicVars[nameof(CrispyPower)].UpgradeValueBy(4m);
    }
}

/// <summary>
/// Bad Omen (FlameSwitch): Choose a Ghostflame type to replace the active Ghostflame with.
/// Exhaust. Upgraded: adds Retain.
/// </summary>
public sealed class FlameSwitch() : HexaCard(0, CardType.Skill, CardRarity.Uncommon, TargetType.Self)
{
    public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Exhaust];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        GhostflameHoverTip
    ];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (Owner.Creature.CombatState is not { } combatState
            || !Owner.Creature.IsAlive
            || CombatManager.Instance.IsOverOrEnding)
        {
            return;
        }

        var flames = HexaMechanics.GetGhostflames(Owner);
        if (flames.Count == 0)
            return;

        CardModel[] choices =
        [
            combatState.CreateCard<HexaSearingChoice>(Owner),
            combatState.CreateCard<HexaCrushingChoice>(Owner),
            combatState.CreateCard<HexaBolsteringChoice>(Owner)
        ];

        var chosen = await CardSelectCmd.FromChooseACardScreen(choiceContext, choices, Owner, canSkip: true);
        int activeIdx = HexaMechanics.GetActiveSlotIndex(Owner);
        GhostflameOrb? replacement = chosen switch
        {
            HexaSearingChoice => (GhostflameOrb)ModelDb.Orb<SearingGhostflameOrb>().ToMutable(),
            HexaCrushingChoice => (GhostflameOrb)ModelDb.Orb<CrushingGhostflameOrb>().ToMutable(),
            HexaBolsteringChoice => (GhostflameOrb)ModelDb.Orb<BolsteringGhostflameOrb>().ToMutable(),
            _ => null
        };

        if (replacement is not null)
            HexaMechanics.ReplaceGhostflame(Owner, activeIdx, replacement);
    }

    protected override void OnUpgrade()
    {
        AddKeyword(CardKeyword.Retain);
    }
}

[Pool(typeof(TokenCardPool))]
public sealed class HexaSearingChoice()
    : DownfallCard(0, CardType.Skill, CardRarity.Token, TargetType.Self, showInCardLibrary: false)
{
    protected override string CharacterKey => TheHexaghost.CharKey;
    public override bool CanBeGeneratedInCombat => false;
}

[Pool(typeof(TokenCardPool))]
public sealed class HexaCrushingChoice()
    : DownfallCard(0, CardType.Skill, CardRarity.Token, TargetType.Self, showInCardLibrary: false)
{
    protected override string CharacterKey => TheHexaghost.CharKey;
    public override bool CanBeGeneratedInCombat => false;
}

[Pool(typeof(TokenCardPool))]
public sealed class HexaBolsteringChoice()
    : DownfallCard(0, CardType.Skill, CardRarity.Token, TargetType.Self, showInCardLibrary: false)
{
    protected override string CharacterKey => TheHexaghost.CharKey;
    public override bool CanBeGeneratedInCombat => false;
}

/// <summary>
/// Ethereal. Afterlife. Apply 10 (13) Soulburn to ALL enemies twice.
/// Afterlife: Apply 10 (13) Soulburn to ALL enemies once.
/// </summary>
public sealed class FlamesFromBeyond() : HexaCard(2, CardType.Skill, CardRarity.Uncommon, TargetType.AllEnemies)
{
    public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Ethereal];
    public override bool HasAfterlife => true;

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new IntVar("Soulburn", 10m)
    ];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        AfterlifeHoverTip,
        SoulburnHoverTip
    ];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        var combatState = Owner.Creature.CombatState;
        if (combatState is null)
            return;

        int burn = DynamicVars["Soulburn"].IntValue;
        foreach (var enemy in combatState.HittableEnemies.Where(e => e.IsAlive).ToList())
        {
            if (CombatManager.Instance.IsOverOrEnding)
                break;
            await ApplySoulburnAsync(choiceContext, enemy, burn);
            if (enemy.IsAlive && !CombatManager.Instance.IsOverOrEnding)
                await ApplySoulburnAsync(choiceContext, enemy, burn);
        }
    }

    protected override async Task OnAfterlifeAsync(PlayerChoiceContext choiceContext, bool causedByEthereal)
    {
        var combatState = Owner.Creature.CombatState;
        if (combatState is null)
            return;

        int burn = DynamicVars["Soulburn"].IntValue;
        foreach (var enemy in combatState.HittableEnemies.Where(e => e.IsAlive).ToList())
        {
            if (CombatManager.Instance.IsOverOrEnding)
                break;
            await ApplySoulburnAsync(choiceContext, enemy, burn);
        }
    }

    protected override void OnUpgrade()
    {
        DynamicVars["Soulburn"].UpgradeValueBy(3m);
    }
}

/// <summary>
/// Ethereal. Afterlife. Gain 1 Dexterity. Gain 2 (4) Plating.
/// Afterlife: Gain 2 (4) Plating (and if exhausted by Ethereal at end of turn, also gain 2 (4) Block that turn).
/// </summary>
public sealed class Floatwork() : HexaCard(1, CardType.Power, CardRarity.Uncommon, TargetType.Self)
{
    public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Ethereal];
    public override bool HasAfterlife => true;

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new PowerVar<DexterityPower>(1m),
        new PowerVar<PlatingPower>(2m)
    ];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        AfterlifeHoverTip,
        HoverTipFactory.FromPower<DexterityPower>(),
        HoverTipFactory.FromPower<PlatingPower>()
    ];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        await PowerCmd.Apply<DexterityPower>(choiceContext, Owner.Creature, DynamicVars.Dexterity.BaseValue, Owner.Creature, this);
        if (Owner.Creature.IsAlive && !CombatManager.Instance.IsOverOrEnding)
        {
            await PowerCmd.Apply<PlatingPower>(
                choiceContext,
                Owner.Creature,
                DynamicVars[nameof(PlatingPower)].BaseValue,
                Owner.Creature,
                this);
        }
    }

    protected override async Task OnAfterlifeAsync(PlayerChoiceContext choiceContext, bool causedByEthereal)
    {
        decimal plating = DynamicVars[nameof(PlatingPower)].BaseValue;
        await PowerCmd.Apply<PlatingPower>(choiceContext, Owner.Creature, plating, Owner.Creature, this);

        // Exact DownfallSTS polish: Ethereal exhaust happens after turn-end Plating triggers,
        // so also grant the same amount of Block on that turn when exhausted by Ethereal.
        if (causedByEthereal && Owner.Creature.IsAlive && !CombatManager.Instance.IsOverOrEnding)
            await CreatureCmd.GainBlock(Owner.Creature, plating, ValueProp.Unpowered, null);
    }

    protected override void OnUpgrade()
    {
        DynamicVars[nameof(PlatingPower)].UpgradeValueBy(2m);
    }
}

/// <summary>
/// Devil's Dance (GhostOfSpirePast): The first 1 (2) time(s) you Advance or Retract each turn, draw 1 card.
/// </summary>
public sealed class GhostOfSpirePast() : HexaCard(1, CardType.Power, CardRarity.Uncommon, TargetType.Self)
{
    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new PowerVar<PastPower>(1m)
    ];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        AdvanceHoverTip,
        RetractHoverTip
    ];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        await PowerCmd.Apply<PastPower>(
            choiceContext,
            Owner.Creature,
            DynamicVars[nameof(PastPower)].BaseValue,
            Owner.Creature,
            this);
    }

    protected override void OnUpgrade()
    {
        DynamicVars[nameof(PastPower)].UpgradeValueBy(1m);
    }
}

/// <summary>
/// Ethereal. Afterlife. Gain 1 Blur. Gain 6 (9) Block.
/// Afterlife: Gain 6 (9) Block.
/// </summary>
public sealed class GhostShield() : HexaCard(1, CardType.Skill, CardRarity.Uncommon, TargetType.Self)
{
    public override bool GainsBlock => true;
    public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Ethereal];
    public override bool HasAfterlife => true;

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new BlockVar(6m, ValueProp.Move),
        new PowerVar<BlurPower>(1m)
    ];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        AfterlifeHoverTip,
        HoverTipFactory.FromPower<BlurPower>()
    ];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        await CreatureCmd.GainBlock(Owner.Creature, DynamicVars.Block, cardPlay);
        if (Owner.Creature.IsAlive && !CombatManager.Instance.IsOverOrEnding)
        {
            await PowerCmd.Apply<BlurPower>(
                choiceContext,
                Owner.Creature,
                DynamicVars[nameof(BlurPower)].BaseValue,
                Owner.Creature,
                this);
        }
    }

    protected override async Task OnAfterlifeAsync(PlayerChoiceContext choiceContext, bool causedByEthereal)
    {
        await CreatureCmd.GainBlock(Owner.Creature, DynamicVars.Block, null);
    }

    protected override void OnUpgrade()
    {
        DynamicVars.Block.UpgradeValueBy(3m);
    }
}

/// <summary>
/// Whisper from Beyond (GhostflameBarrier): Deal 12 (15) damage.
/// Whenever a card is Exhausted this turn, apply 5 (7) Soulburn to the enemy.
/// </summary>
public sealed class GhostflameBarrier() : HexaCard(2, CardType.Attack, CardRarity.Uncommon, TargetType.AnyEnemy)
{
    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new DamageVar(12m, ValueProp.Move),
        new PowerVar<SoulburnOnExhaustPower>(5m)
    ];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        SoulburnHoverTip,
        HoverTipFactory.FromKeyword(CardKeyword.Exhaust)
    ];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        ArgumentNullException.ThrowIfNull(cardPlay.Target);
        await DamageCmd.Attack(DynamicVars.Damage.BaseValue)
            .FromCard(this, cardPlay)
            .Targeting(cardPlay.Target)
            .WithHitFx("vfx/vfx_attack_slash")
            .Execute(choiceContext);

        if (cardPlay.Target.IsAlive && Owner.Creature.IsAlive && !CombatManager.Instance.IsOverOrEnding)
        {
            await PowerCmd.Apply<SoulburnOnExhaustPower>(
                choiceContext,
                cardPlay.Target,
                DynamicVars[nameof(SoulburnOnExhaustPower)].BaseValue,
                Owner.Creature,
                this);
        }
    }

    protected override void OnUpgrade()
    {
        DynamicVars.Damage.UpgradeValueBy(3m);
        DynamicVars[nameof(SoulburnOnExhaustPower)].UpgradeValueBy(2m);
    }
}

/// <summary>
/// Haunted Hand (Haunt): Ethereal. Afterlife. Draw 1 (2) card(s), then draw cards until you draw a non-Ethereal card.
/// Afterlife: Draw cards until you draw a non-Ethereal card.
/// </summary>
public sealed class Haunt() : HexaCard(1, CardType.Skill, CardRarity.Uncommon, TargetType.Self)
{
    public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Ethereal];
    public override bool HasAfterlife => true;

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new CardsVar(1)
    ];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        AfterlifeHoverTip
    ];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        await CardPileCmd.Draw(choiceContext, DynamicVars.Cards.BaseValue, Owner);
        await DrawUntilNonEtherealAsync(choiceContext);
    }

    protected override async Task OnAfterlifeAsync(PlayerChoiceContext choiceContext, bool causedByEthereal)
    {
        await DrawUntilNonEtherealAsync(choiceContext);
    }

    private async Task DrawUntilNonEtherealAsync(PlayerChoiceContext choiceContext)
    {
        for (int i = 0; i < CardPile.MaxCardsInHand; i++)
        {
            if (!Owner.Creature.IsAlive || CombatManager.Instance.IsOverOrEnding)
                break;

            var drawn = (await CardPileCmd.Draw(choiceContext, 1m, Owner)).FirstOrDefault();
            if (drawn is null || !drawn.Keywords.Contains(CardKeyword.Ethereal))
                break;
        }
    }

    protected override void OnUpgrade()
    {
        DynamicVars.Cards.UpgradeValueBy(1m);
    }
}

/// <summary>
/// Deal 12 (16) damage. Damage is increased by the enemy's Soulburn.
/// </summary>
public sealed class HeatCrush() : HexaCard(2, CardType.Attack, CardRarity.Uncommon, TargetType.AnyEnemy)
{
    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new CalculationBaseVar(12m),
        new ExtraDamageVar(1m),
        new CalculatedDamageVar(ValueProp.Move).WithMultiplier((_, target) =>
            target?.GetPowerAmount<SoulburnPower>() ?? 0)
    ];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        SoulburnHoverTip
    ];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        ArgumentNullException.ThrowIfNull(cardPlay.Target);
        await DamageCmd.Attack(DynamicVars.CalculatedDamage)
            .FromCard(this, cardPlay)
            .Targeting(cardPlay.Target)
            .WithHitFx("vfx/vfx_attack_blunt")
            .Execute(choiceContext);
    }

    protected override void OnUpgrade()
    {
        DynamicVars.CalculationBase.UpgradeValueBy(4m);
    }
}

/// <summary>
/// Gain Block equal to Soulburn on the enemy, then delay its Soulburn by 1 turn.
/// Exhaust (Upgraded: does not Exhaust).
/// </summary>
public sealed class HeatShield() : HexaCard(2, CardType.Skill, CardRarity.Uncommon, TargetType.AnyEnemy)
{
    public override bool GainsBlock => true;
    public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Exhaust];

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new CalculationBaseVar(0m),
        new CalculationExtraVar(1m),
        new CalculatedBlockVar(ValueProp.Move).WithMultiplier((_, target) =>
            target?.GetPowerAmount<SoulburnPower>() ?? 0)
    ];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        SoulburnHoverTip
    ];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        ArgumentNullException.ThrowIfNull(cardPlay.Target);
        await CreatureCmd.GainBlock(
            Owner.Creature,
            DynamicVars.CalculatedBlock.Calculate(cardPlay.Target),
            ValueProp.Move,
            cardPlay);

        if (cardPlay.Target.IsAlive
            && !CombatManager.Instance.IsOverOrEnding
            && cardPlay.Target.GetPower<SoulburnPower>() is { } soulburn)
        {
            soulburn.TurnsRemaining += 1;
        }
    }

    protected override void OnUpgrade()
    {
        RemoveKeyword(CardKeyword.Exhaust);
    }
}

/// <summary>
/// Fast Forward (HexaFastForward): Draw 2 (3) cards. Advance.
/// </summary>
public sealed class HexaFastForward() : HexaCard(1, CardType.Skill, CardRarity.Uncommon, TargetType.Self)
{
    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new CardsVar(2)
    ];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        AdvanceHoverTip
    ];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        await CardPileCmd.Draw(choiceContext, DynamicVars.Cards.BaseValue, Owner);
        await HexaMechanics.AdvanceAsync(choiceContext, Owner, isEndTurn: false);
    }

    protected override void OnUpgrade()
    {
        DynamicVars.Cards.UpgradeValueBy(1m);
    }
}

/// <summary>
/// Ethereal. Afterlife. Draw 2 cards. Gain 6 (9) Block.
/// Afterlife: Gain 6 (9) Block.
/// </summary>
public sealed class Hexaguard() : HexaCard(1, CardType.Skill, CardRarity.Uncommon, TargetType.Self)
{
    public override bool GainsBlock => true;
    public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Ethereal];
    public override bool HasAfterlife => true;

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new BlockVar(6m, ValueProp.Move),
        new CardsVar(2)
    ];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        AfterlifeHoverTip
    ];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        await CreatureCmd.GainBlock(Owner.Creature, DynamicVars.Block, cardPlay);
        if (Owner.Creature.IsAlive && !CombatManager.Instance.IsOverOrEnding)
            await CardPileCmd.Draw(choiceContext, DynamicVars.Cards.BaseValue, Owner);
    }

    protected override async Task OnAfterlifeAsync(PlayerChoiceContext choiceContext, bool causedByEthereal)
    {
        await CreatureCmd.GainBlock(Owner.Creature, DynamicVars.Block, null);
    }

    protected override void OnUpgrade()
    {
        DynamicVars.Block.UpgradeValueBy(3m);
    }
}

/// <summary>
/// Deal 4 damage and apply 4 Soulburn 3 (4) times.
/// </summary>
public sealed class Incineration() : HexaCard(2, CardType.Attack, CardRarity.Uncommon, TargetType.AnyEnemy)
{
    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new DamageVar(4m, ValueProp.Move),
        new IntVar("Soulburn", 4m),
        new IntVar("Hits", 3m)
    ];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        SoulburnHoverTip
    ];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        ArgumentNullException.ThrowIfNull(cardPlay.Target);
        int hits = DynamicVars["Hits"].IntValue;
        int burn = DynamicVars["Soulburn"].IntValue;

        for (int i = 0; i < hits; i++)
        {
            if (!cardPlay.Target.IsAlive || !Owner.Creature.IsAlive || CombatManager.Instance.IsOverOrEnding)
                break;

            await DamageCmd.Attack(DynamicVars.Damage.BaseValue)
                .FromCard(this, cardPlay)
                .Targeting(cardPlay.Target)
                .WithHitFx("vfx/vfx_attack_slash")
                .Execute(choiceContext);

            if (cardPlay.Target.IsAlive && !CombatManager.Instance.IsOverOrEnding)
                await ApplySoulburnAsync(choiceContext, cardPlay.Target, burn);
        }
    }

    protected override void OnUpgrade()
    {
        DynamicVars["Hits"].UpgradeValueBy(1m);
    }
}

/// <summary>
/// Worthy Sacrifice (NecessarySacrifice): Exhaust 2 cards. Transform exhausted Attacks into random Skills
/// and exhausted Skills into random Attacks (Upgraded: Upgrade the new cards). Exhaust.
/// </summary>
public sealed class NecessarySacrifice() : HexaCard(0, CardType.Skill, CardRarity.Uncommon, TargetType.Self)
{
    public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Exhaust];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (Owner.Creature.CombatState is not { } combatState
            || !Owner.Creature.IsAlive
            || CombatManager.Instance.IsOverOrEnding)
        {
            return;
        }

        var eligible = PileType.Hand.GetPile(Owner).Cards
            .Where(c => !ReferenceEquals(c, this))
            .ToList();
        if (eligible.Count == 0)
            return;

        int count = Math.Min(2, eligible.Count);
        List<CardModel> chosen;
        if (eligible.Count <= count)
        {
            chosen = eligible;
        }
        else
        {
            var prefs = new CardSelectorPrefs(SelectionScreenPrompt, count);
            chosen = (await CardSelectCmd.FromHand(choiceContext, Owner, prefs, c => !ReferenceEquals(c, this), this)).ToList();
        }

        var pool = Owner.Character.CardPool
            .GetUnlockedCards(Owner.UnlockState, Owner.RunState.CardMultiplayerConstraint)
            .Where(c => c.CanBeGeneratedInCombat
                && c.Rarity is CardRarity.Common or CardRarity.Uncommon or CardRarity.Rare)
            .ToList();

        var replacements = new List<CardType>();
        foreach (var card in chosen)
        {
            if (!Owner.Creature.IsAlive || CombatManager.Instance.IsOverOrEnding)
                break;

            var origType = card.Type;
            await CardCmd.Exhaust(choiceContext, card, causedByEthereal: false);

            if (origType == CardType.Attack)
                replacements.Add(CardType.Skill);
            else if (origType == CardType.Skill)
                replacements.Add(CardType.Attack);
        }

        foreach (var targetType in replacements)
        {
            if (!Owner.Creature.IsAlive || CombatManager.Instance.IsOverOrEnding)
                break;

            var candidates = pool.Where(c => c.Type == targetType).ToList();
            CardModel canonical = candidates.Count > 0
                ? Owner.RunState.Rng.CombatCardGeneration.NextItem(candidates)!
                : targetType == CardType.Attack ? ModelDb.Card<HexaStrike>() : ModelDb.Card<HexaDefend>();

            var created = combatState.CreateCard(canonical, Owner);
            if (IsUpgraded && created.IsUpgradable)
                CardCmd.Upgrade(created);
            await CardPileCmd.AddGeneratedCardToCombat(created, PileType.Hand, Owner);
        }
    }
}

/// <summary>
/// Retract. Gain 2 (3) Energy. Exhaust.
/// </summary>
public sealed class OpposingAction() : HexaCard(0, CardType.Skill, CardRarity.Uncommon, TargetType.Self)
{
    public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Exhaust];

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new EnergyVar(2)
    ];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        RetractHoverTip,
        EnergyHoverTip
    ];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        await HexaMechanics.RetractAsync(choiceContext, Owner);
        if (Owner.Creature.IsAlive && !CombatManager.Instance.IsOverOrEnding)
            await PlayerCmd.GainEnergy(DynamicVars.Energy.BaseValue, Owner);
    }

    protected override void OnUpgrade()
    {
        DynamicVars.Energy.UpgradeValueBy(1m);
    }
}

/// <summary>
/// Ethereal. Afterlife. Next turn, draw 2 cards and gain 1 (2) Energy.
/// Afterlife: Next turn, draw 2 cards.
/// </summary>
public sealed class PowerFromBeyond() : HexaCard(1, CardType.Skill, CardRarity.Uncommon, TargetType.Self)
{
    public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Ethereal];
    public override bool HasAfterlife => true;

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new CardsVar(2),
        new EnergyVar(1)
    ];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        AfterlifeHoverTip,
        EnergyHoverTip
    ];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        await PowerCmd.Apply<EnergyNextTurnPower>(choiceContext, Owner.Creature, DynamicVars.Energy.BaseValue, Owner.Creature, this);
        if (Owner.Creature.IsAlive && !CombatManager.Instance.IsOverOrEnding)
            await PowerCmd.Apply<DrawCardsNextTurnPower>(choiceContext, Owner.Creature, DynamicVars.Cards.BaseValue, Owner.Creature, this);
    }

    protected override async Task OnAfterlifeAsync(PlayerChoiceContext choiceContext, bool causedByEthereal)
    {
        await PowerCmd.Apply<DrawCardsNextTurnPower>(choiceContext, Owner.Creature, DynamicVars.Cards.BaseValue, Owner.Creature, this);
    }

    protected override void OnUpgrade()
    {
        DynamicVars.Energy.UpgradeValueBy(1m);
    }
}

/// <summary>
/// Choose a card type (Attack, Skill, or Power), then auto-play a random card of that type from your Draw Pile.
/// Exhaust (Upgraded: does not Exhaust).
/// </summary>
public sealed class Premonition() : HexaCard(1, CardType.Skill, CardRarity.Uncommon, TargetType.Self)
{
    public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Exhaust];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (Owner.Creature.CombatState is not { } combatState
            || !Owner.Creature.IsAlive
            || CombatManager.Instance.IsOverOrEnding)
        {
            return;
        }

        CardModel[] choices =
        [
            combatState.CreateCard<HexaPremonitionAttack>(Owner),
            combatState.CreateCard<HexaPremonitionSkill>(Owner),
            combatState.CreateCard<HexaPremonitionPower>(Owner)
        ];

        var chosen = await CardSelectCmd.FromChooseACardScreen(choiceContext, choices, Owner, canSkip: true);
        CardType? predictedType = chosen switch
        {
            HexaPremonitionAttack => CardType.Attack,
            HexaPremonitionSkill => CardType.Skill,
            HexaPremonitionPower => CardType.Power,
            _ => null
        };
        if (predictedType is null || !Owner.Creature.IsAlive || CombatManager.Instance.IsOverOrEnding)
            return;

        var drawPile = PileType.Draw.GetPile(Owner);
        var matching = drawPile.Cards.Where(c => c.Type == predictedType.Value).ToList();
        if (matching.Count == 0)
            return;

        var picked = Owner.RunState.Rng.CombatCardSelection.NextItem(matching);
        if (picked is null)
            return;

        drawPile.MoveToTopInternal(picked);
        await CardPileCmd.AutoPlayFromDrawPile(choiceContext, Owner, 1, CardPilePosition.Top, forceExhaust: false);
    }

    protected override void OnUpgrade()
    {
        RemoveKeyword(CardKeyword.Exhaust);
    }
}

[Pool(typeof(TokenCardPool))]
public sealed class HexaPremonitionAttack()
    : DownfallCard(0, CardType.Attack, CardRarity.Token, TargetType.Self, showInCardLibrary: false)
{
    protected override string CharacterKey => TheHexaghost.CharKey;
    public override bool CanBeGeneratedInCombat => false;
}

[Pool(typeof(TokenCardPool))]
public sealed class HexaPremonitionSkill()
    : DownfallCard(0, CardType.Skill, CardRarity.Token, TargetType.Self, showInCardLibrary: false)
{
    protected override string CharacterKey => TheHexaghost.CharKey;
    public override bool CanBeGeneratedInCombat => false;
}

[Pool(typeof(TokenCardPool))]
public sealed class HexaPremonitionPower()
    : DownfallCard(0, CardType.Power, CardRarity.Token, TargetType.Self, showInCardLibrary: false)
{
    protected override string CharacterKey => TheHexaghost.CharKey;
    public override bool CanBeGeneratedInCombat => false;
}

/// <summary>
/// Radiant Reverb (RadiantFlame): Deal 18 (24) damage.
/// Remove the target's Soulburn to gain 2 (3) Intensity.
/// </summary>
public sealed class RadiantFlame() : HexaCard(2, CardType.Attack, CardRarity.Uncommon, TargetType.AnyEnemy)
{
    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new DamageVar(18m, ValueProp.Move),
        new PowerVar<EnhancePower>(2m)
    ];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        SoulburnHoverTip,
        IntensityHoverTip
    ];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        ArgumentNullException.ThrowIfNull(cardPlay.Target);
        var soulburn = cardPlay.Target.GetPower<SoulburnPower>();

        await DamageCmd.Attack(DynamicVars.Damage.BaseValue)
            .FromCard(this, cardPlay)
            .Targeting(cardPlay.Target)
            .WithHitFx("vfx/vfx_attack_slash")
            .Execute(choiceContext);

        if (soulburn is not null && Owner.Creature.IsAlive && !CombatManager.Instance.IsOverOrEnding)
        {
            if (cardPlay.Target.IsAlive && cardPlay.Target.Powers.Contains(soulburn))
                await PowerCmd.Remove(soulburn);

            if (Owner.Creature.IsAlive && !CombatManager.Instance.IsOverOrEnding)
            {
                await PowerCmd.Apply<EnhancePower>(
                    choiceContext,
                    Owner.Creature,
                    DynamicVars[nameof(EnhancePower)].BaseValue,
                    Owner.Creature,
                    this);
            }
        }
    }

    protected override void OnUpgrade()
    {
        DynamicVars.Damage.UpgradeValueBy(6m);
        DynamicVars[nameof(EnhancePower)].UpgradeValueBy(1m);
    }
}

/// <summary>
/// Deal 6 (9) damage and apply 1 Weak X times.
/// </summary>
public sealed class RainOfEmbers() : HexaCard(0, CardType.Attack, CardRarity.Uncommon, TargetType.AnyEnemy)
{
    protected override bool HasEnergyCostX => true;

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new DamageVar(6m, ValueProp.Move),
        new PowerVar<WeakPower>(1m)
    ];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromPower<WeakPower>()
    ];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        ArgumentNullException.ThrowIfNull(cardPlay.Target);
        int hits = ResolveEnergyXValue();
        for (int i = 0; i < hits; i++)
        {
            if (!cardPlay.Target.IsAlive || !Owner.Creature.IsAlive || CombatManager.Instance.IsOverOrEnding)
                break;

            await DamageCmd.Attack(DynamicVars.Damage.BaseValue)
                .FromCard(this, cardPlay)
                .Targeting(cardPlay.Target)
                .WithHitFx("vfx/vfx_attack_slash")
                .Execute(choiceContext);

            if (cardPlay.Target.IsAlive && !CombatManager.Instance.IsOverOrEnding)
            {
                await PowerCmd.Apply<WeakPower>(
                    choiceContext,
                    cardPlay.Target,
                    DynamicVars.Weak.BaseValue,
                    Owner.Creature,
                    this);
            }
        }
    }

    protected override void OnUpgrade()
    {
        DynamicVars.Damage.UpgradeValueBy(3m);
    }
}

/// <summary>
/// Nightmare Vision (RecurringNightmare): Retract. Return 1 (2) Ethereal card(s) from your Exhaust Pile to your Hand.
/// Exhaust. Cannot be generated in combat.
/// </summary>
public sealed class RecurringNightmare() : HexaCard(1, CardType.Skill, CardRarity.Uncommon, TargetType.Self)
{
    public override bool CanBeGeneratedInCombat => false;
    public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Exhaust];

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new CardsVar(1)
    ];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        RetractHoverTip,
        HoverTipFactory.FromKeyword(CardKeyword.Ethereal)
    ];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        await HexaMechanics.RetractAsync(choiceContext, Owner);

        if (!Owner.Creature.IsAlive || CombatManager.Instance.IsOverOrEnding)
            return;

        var hand = PileType.Hand.GetPile(Owner);
        int room = CardPile.MaxCardsInHand - hand.Cards.Count;
        if (room <= 0)
            return;

        var ethereals = PileType.Exhaust.GetPile(Owner).Cards
            .Where(c => c.Keywords.Contains(CardKeyword.Ethereal))
            .ToList();
        if (ethereals.Count == 0)
            return;

        int count = Math.Min(DynamicVars.Cards.IntValue, Math.Min(room, ethereals.Count));
        List<CardModel> chosen;
        if (ethereals.Count <= count)
        {
            chosen = ethereals;
        }
        else
        {
            var prefs = new CardSelectorPrefs(SelectionScreenPrompt, count);
            chosen = (await CardSelectCmd.FromSimpleGrid(choiceContext, ethereals, Owner, prefs)).ToList();
        }

        foreach (var card in chosen)
        {
            if (!Owner.Creature.IsAlive || CombatManager.Instance.IsOverOrEnding)
                break;
            await CardPileCmd.Add(card, PileType.Hand);
        }
    }

    protected override void OnUpgrade()
    {
        DynamicVars.Cards.UpgradeValueBy(1m);
    }
}

/// <summary>
/// Retract. Return 1 (2) card(s) from your Discard Pile to your Hand. Exhaust.
/// </summary>
public sealed class Rewind() : HexaCard(0, CardType.Skill, CardRarity.Uncommon, TargetType.Self)
{
    public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Exhaust];

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new CardsVar(1)
    ];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        RetractHoverTip
    ];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        await HexaMechanics.RetractAsync(choiceContext, Owner);

        if (!Owner.Creature.IsAlive || CombatManager.Instance.IsOverOrEnding)
            return;

        var hand = PileType.Hand.GetPile(Owner);
        int room = CardPile.MaxCardsInHand - hand.Cards.Count;
        if (room <= 0)
            return;

        var discard = PileType.Discard.GetPile(Owner).Cards.ToList();
        if (discard.Count == 0)
            return;

        int count = Math.Min(DynamicVars.Cards.IntValue, Math.Min(room, discard.Count));
        List<CardModel> chosen;
        if (discard.Count <= count)
        {
            chosen = discard;
        }
        else
        {
            var prefs = new CardSelectorPrefs(SelectionScreenPrompt, count);
            chosen = (await CardSelectCmd.FromSimpleGrid(choiceContext, discard, Owner, prefs)).ToList();
        }

        foreach (var card in chosen)
        {
            if (!Owner.Creature.IsAlive || CombatManager.Instance.IsOverOrEnding)
                break;
            await CardPileCmd.Add(card, PileType.Hand);
        }
    }

    protected override void OnUpgrade()
    {
        DynamicVars.Cards.UpgradeValueBy(1m);
    }
}

/// <summary>
/// Fetch a card from your Draw Pile into your Hand. Switch to a random other Ghostflame.
/// Exhaust. Cost: 1 (0).
/// </summary>
public sealed class SeventhEye() : HexaCard(1, CardType.Skill, CardRarity.Uncommon, TargetType.Self)
{
    public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Exhaust];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        GhostflameHoverTip
    ];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (!Owner.Creature.IsAlive || CombatManager.Instance.IsOverOrEnding)
            return;

        var hand = PileType.Hand.GetPile(Owner);
        var draw = PileType.Draw.GetPile(Owner).Cards.ToList();
        if (draw.Count > 0 && hand.Cards.Count < CardPile.MaxCardsInHand)
        {
            var prefs = new CardSelectorPrefs(SelectionScreenPrompt, 1);
            var chosen = (await CardSelectCmd.FromSimpleGrid(choiceContext, draw, Owner, prefs)).FirstOrDefault();
            if (chosen is not null && Owner.Creature.IsAlive && !CombatManager.Instance.IsOverOrEnding)
                await CardPileCmd.Add(chosen, PileType.Hand);
        }

        if (Owner.Creature.IsAlive && !CombatManager.Instance.IsOverOrEnding)
            await HexaMechanics.SwitchToRandomOtherGhostflameAsync(choiceContext, Owner);
    }

    protected override void OnUpgrade()
    {
        EnergyCost.UpgradeBy(-1);
    }
}

/// <summary>
/// Living Bomb (SoulSteal): Apply 4 (7) Soulburn. When it detonates, it affects ALL enemies.
/// </summary>
public sealed class SoulSteal() : HexaCard(0, CardType.Skill, CardRarity.Uncommon, TargetType.AnyEnemy)
{
    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new IntVar("Soulburn", 4m)
    ];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        SoulburnHoverTip
    ];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        ArgumentNullException.ThrowIfNull(cardPlay.Target);
        await ApplySoulburnAsync(choiceContext, cardPlay.Target, DynamicVars["Soulburn"].IntValue);
        if (cardPlay.Target.IsAlive && !CombatManager.Instance.IsOverOrEnding)
            await PowerCmd.Apply<LivingBombPower>(choiceContext, cardPlay.Target, 1m, Owner.Creature, this);
    }

    protected override void OnUpgrade()
    {
        DynamicVars["Soulburn"].UpgradeValueBy(3m);
    }
}

/// <summary>
/// Bright Ritual (SpectralAdrenaline): Reset the Wheel to Slot 0 and Extinguish all Ignited Ghostflames.
/// Gain 1 Energy and draw 1 card for each Ghostflame Extinguished. Exhaust. Cost: 2 (1).
/// </summary>
public sealed class SpectralAdrenaline() : HexaCard(2, CardType.Skill, CardRarity.Uncommon, TargetType.Self)
{
    public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Exhaust];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        IgniteHoverTip,
        ExtinguishHoverTip,
        GhostflameHoverTip,
        EnergyHoverTip
    ];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (Owner.Creature.CombatState is not { } combatState
            || !Owner.Creature.IsAlive
            || CombatManager.Instance.IsOverOrEnding)
        {
            return;
        }

        var flames = HexaMechanics.GetGhostflames(Owner);
        if (flames.Count == 0)
            return;

        HexaCombatState.Get(combatState).ActiveSlotIndex = 0;

        int extinguished = 0;
        foreach (var gf in flames)
        {
            if (!Owner.Creature.IsAlive || CombatManager.Instance.IsOverOrEnding)
                break;

            if (gf.IsIgnited)
            {
                await HexaMechanics.ExtinguishAsync(choiceContext, Owner, gf);
                extinguished++;
            }
        }

        HexaMechanics.RefreshGhostflameVisuals(Owner);

        if (extinguished > 0 && Owner.Creature.IsAlive && !CombatManager.Instance.IsOverOrEnding)
        {
            await PlayerCmd.GainEnergy(extinguished, Owner);
            if (Owner.Creature.IsAlive && !CombatManager.Instance.IsOverOrEnding)
                await CardPileCmd.Draw(choiceContext, extinguished, Owner);
        }
    }

    protected override void OnUpgrade()
    {
        EnergyCost.UpgradeBy(-1);
    }
}

/// <summary>
/// Discard 2 cards. Deal 13 (17) damage.
/// </summary>
public sealed class SpectralGrace() : HexaCard(1, CardType.Attack, CardRarity.Uncommon, TargetType.AnyEnemy)
{
    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new DamageVar(13m, ValueProp.Move),
        new CardsVar(2)
    ];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        ArgumentNullException.ThrowIfNull(cardPlay.Target);

        var eligible = PileType.Hand.GetPile(Owner).Cards
            .Where(c => !ReferenceEquals(c, this))
            .ToList();
        if (eligible.Count > 0)
        {
            int discardCount = Math.Min(DynamicVars.Cards.IntValue, eligible.Count);
            List<CardModel> toDiscard;
            if (eligible.Count <= discardCount)
            {
                toDiscard = eligible;
            }
            else
            {
                var prefs = new CardSelectorPrefs(SelectionScreenPrompt, discardCount);
                toDiscard = (await CardSelectCmd.FromHandForDiscard(choiceContext, Owner, prefs, c => !ReferenceEquals(c, this), this)).ToList();
            }

            if (toDiscard.Count > 0 && Owner.Creature.IsAlive && !CombatManager.Instance.IsOverOrEnding)
                await CardCmd.Discard(choiceContext, toDiscard);
        }

        if (cardPlay.Target.IsAlive && Owner.Creature.IsAlive && !CombatManager.Instance.IsOverOrEnding)
        {
            await DamageCmd.Attack(DynamicVars.Damage.BaseValue)
                .FromCard(this, cardPlay)
                .Targeting(cardPlay.Target)
                .WithHitFx("vfx/vfx_attack_slash")
                .Execute(choiceContext);
        }
    }

    protected override void OnUpgrade()
    {
        DynamicVars.Damage.UpgradeValueBy(4m);
    }
}

/// <summary>
/// Naughty Spirit (SpectralSpark): Apply 3 (5) Soulburn.
/// If the active Ghostflame is Ignited, return this card to your Hand and Retract.
/// </summary>
public sealed class SpectralSpark() : HexaCard(0, CardType.Skill, CardRarity.Uncommon, TargetType.AnyEnemy)
{
    private bool _returnToHandAfterPlay;

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new IntVar("Soulburn", 3m)
    ];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        SoulburnHoverTip,
        IgniteHoverTip,
        RetractHoverTip,
        GhostflameHoverTip
    ];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        ArgumentNullException.ThrowIfNull(cardPlay.Target);
        _returnToHandAfterPlay = false;

        await ApplySoulburnAsync(choiceContext, cardPlay.Target, DynamicVars["Soulburn"].IntValue);

        var active = HexaMechanics.GetActiveGhostflame(Owner);
        if (active is { IsIgnited: true } && Owner.Creature.IsAlive && !CombatManager.Instance.IsOverOrEnding)
        {
            _returnToHandAfterPlay = true;
            await HexaMechanics.RetractAsync(choiceContext, Owner);
        }
    }

    public override async Task AfterCardChangedPiles(
        CardModel card,
        PileType oldPileType,
        AbstractModel? source)
    {
        if (card != this || !_returnToHandAfterPlay || oldPileType != PileType.Play)
            return;

        _returnToHandAfterPlay = false;
        if (Pile?.Type == PileType.Discard
            && Owner is not null
            && Owner.Creature.IsAlive
            && !CombatManager.Instance.IsOverOrEnding
            && PileType.Hand.GetPile(Owner).Cards.Count < CardPile.MaxCardsInHand)
        {
            await CardPileCmd.Add(this, PileType.Hand);
        }
    }

    protected override void OnUpgrade()
    {
        DynamicVars["Soulburn"].UpgradeValueBy(2m);
    }
}

/// <summary>
/// Deal 7 (10) damage. Draw 1 card for each Ignited Ghostflame.
/// </summary>
public sealed class StepThrough() : HexaCard(1, CardType.Attack, CardRarity.Uncommon, TargetType.AnyEnemy)
{
    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new DamageVar(7m, ValueProp.Move)
    ];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        IgniteHoverTip,
        GhostflameHoverTip
    ];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        ArgumentNullException.ThrowIfNull(cardPlay.Target);
        await DamageCmd.Attack(DynamicVars.Damage.BaseValue)
            .FromCard(this, cardPlay)
            .Targeting(cardPlay.Target)
            .WithHitFx("vfx/vfx_attack_slash")
            .Execute(choiceContext);

        int ignited = HexaMechanics.GetIgnitedCount(Owner);
        if (ignited > 0 && Owner.Creature.IsAlive && !CombatManager.Instance.IsOverOrEnding)
            await CardPileCmd.Draw(choiceContext, ignited, Owner);
    }

    protected override void OnUpgrade()
    {
        DynamicVars.Damage.UpgradeValueBy(3m);
    }
}

/// <summary>
/// Retain. Add a random Power card to your Hand. It costs 1 less this combat. Exhaust. Cost: 1 (0).
/// </summary>
public sealed class TimeOfNeed() : HexaCard(1, CardType.Skill, CardRarity.Uncommon, TargetType.Self)
{
    public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Retain, CardKeyword.Exhaust];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (Owner.Creature.CombatState is not { } combatState
            || !Owner.Creature.IsAlive
            || CombatManager.Instance.IsOverOrEnding)
        {
            return;
        }

        var powers = Owner.Character.CardPool
            .GetUnlockedCards(Owner.UnlockState, Owner.RunState.CardMultiplayerConstraint)
            .Where(c => c.CanBeGeneratedInCombat
                && c.Rarity is CardRarity.Common or CardRarity.Uncommon or CardRarity.Rare
                && c.Type == CardType.Power)
            .ToList();

        var rarePowers = powers.Where(c => c.Rarity == CardRarity.Rare).ToList();
        var nonRarePowers = powers.Where(c => c.Rarity != CardRarity.Rare).ToList();

        // Exact DownfallSTS weighting: 20% Rare, 80% non-Rare when both exist
        List<CardModel> bucket;
        if (rarePowers.Count > 0 && nonRarePowers.Count > 0)
        {
            bucket = Owner.RunState.Rng.CombatCardGeneration.NextInt(100) >= 80
                ? rarePowers
                : nonRarePowers;
        }
        else
        {
            bucket = powers;
        }

        CardModel canonical = bucket.Count > 0
            ? Owner.RunState.Rng.CombatCardGeneration.NextItem(bucket)!
            : ModelDb.Card<EmpoweredFlame>();

        var generated = combatState.CreateCard(canonical, Owner);
        if (!generated.EnergyCost.CostsX)
            generated.EnergyCost.AddThisCombat(-1, reduceOnly: true);

        await CardPileCmd.AddGeneratedCardToCombat(generated, PileType.Hand, Owner);
    }

    protected override void OnUpgrade()
    {
        EnergyCost.UpgradeBy(-1);
    }
}

/// <summary>
/// Flare Flick (Toasty): Deal 10 (14) damage. Ignite the active Ghostflame and Advance.
/// Upgraded: Choose to Retract, Advance, or do nothing instead of always Advancing.
/// </summary>
public sealed class Toasty() : HexaCard(2, CardType.Attack, CardRarity.Uncommon, TargetType.AnyEnemy)
{
    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new DamageVar(10m, ValueProp.Move)
    ];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
        IsUpgraded
            ? [IgniteHoverTip, AdvanceHoverTip, RetractHoverTip, GhostflameHoverTip]
            : [IgniteHoverTip, AdvanceHoverTip, GhostflameHoverTip];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        ArgumentNullException.ThrowIfNull(cardPlay.Target);
        await DamageCmd.Attack(DynamicVars.Damage.BaseValue)
            .FromCard(this, cardPlay)
            .Targeting(cardPlay.Target)
            .WithHitFx("vfx/vfx_attack_slash")
            .Execute(choiceContext);

        if (!Owner.Creature.IsAlive || CombatManager.Instance.IsOverOrEnding)
            return;

        await HexaMechanics.IgniteActiveAsync(choiceContext, Owner, extinguishFirstIfIgnited: true);

        if (!Owner.Creature.IsAlive || CombatManager.Instance.IsOverOrEnding)
            return;

        if (IsUpgraded)
            await HexaMechanics.ChooseMoveGhostflameAsync(choiceContext, Owner);
        else
            await HexaMechanics.AdvanceAsync(choiceContext, Owner, isEndTurn: false);
    }

    protected override void OnUpgrade()
    {
        DynamicVars.Damage.UpgradeValueBy(4m);
    }
}
