using Downfall.Core;
using Downfall.Hexaghost.Orbs;
using Downfall.Hexaghost.Powers;

namespace Downfall.Hexaghost.Cards;

/// <summary>
/// Doomsday (ApocalypticArmor): The next time at least 6 (5) Ghostflames are Ignited,
/// take an extra turn.
/// </summary>
public sealed class ApocalypticArmor() : HexaCard(1, CardType.Power, CardRarity.Rare, TargetType.Self)
{
    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new PowerVar<ApocalypticArmorPower>(6m)
    ];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        IgniteHoverTip,
        GhostflameHoverTip
    ];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        int threshold = DynamicVars[nameof(ApocalypticArmorPower)].IntValue;
        var existing = Owner.Creature.GetPower<ApocalypticArmorPower>();
        if (existing is not null)
        {
            if (threshold < existing.Amount)
                await PowerCmd.ModifyAmount(choiceContext, existing, threshold - existing.Amount, Owner.Creature, this);
        }
        else
        {
            await PowerCmd.Apply<ApocalypticArmorPower>(choiceContext, Owner.Creature, threshold, Owner.Creature, this);
        }
    }

    protected override void OnUpgrade()
    {
        DynamicVars[nameof(ApocalypticArmorPower)].UpgradeValueBy(-1m);
    }
}

/// <summary>
/// Ethereal. Afterlife. Deal 10 (13) damage. Exhaust 1 card. Draw 1 (2) card(s).
/// Afterlife: Deal 10 (13) damage to a random enemy.
/// </summary>
public sealed class EtherStep() : HexaCard(1, CardType.Attack, CardRarity.Rare, TargetType.AnyEnemy)
{
    public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Ethereal];
    public override bool HasAfterlife => true;

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new DamageVar(10m, ValueProp.Move),
        new CardsVar(1)
    ];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        AfterlifeHoverTip,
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

        if (!Owner.Creature.IsAlive || CombatManager.Instance.IsOverOrEnding)
            return;

        var eligible = PileType.Hand.GetPile(Owner).Cards
            .Where(c => !ReferenceEquals(c, this))
            .ToList();
        if (eligible.Count > 0)
        {
            CardModel? chosen;
            if (eligible.Count == 1)
            {
                chosen = eligible[0];
            }
            else
            {
                var prefs = new CardSelectorPrefs(SelectionScreenPrompt, 1);
                chosen = (await CardSelectCmd.FromHand(choiceContext, Owner, prefs, c => !ReferenceEquals(c, this), this)).FirstOrDefault();
            }

            if (chosen is not null && Owner.Creature.IsAlive && !CombatManager.Instance.IsOverOrEnding)
                await CardCmd.Exhaust(choiceContext, chosen, causedByEthereal: false);
        }

        if (Owner.Creature.IsAlive && !CombatManager.Instance.IsOverOrEnding)
            await CardPileCmd.Draw(choiceContext, DynamicVars.Cards.BaseValue, Owner);
    }

    protected override async Task OnAfterlifeAsync(PlayerChoiceContext choiceContext, bool causedByEthereal)
    {
        var combatState = Owner.Creature.CombatState;
        if (combatState is null)
            return;

        var enemies = combatState.HittableEnemies.Where(e => e.IsAlive).ToList();
        var target = Owner.RunState.Rng.CombatTargets.NextItem(enemies);
        if (target is null)
            return;

        await CreatureCmd.Damage(
            choiceContext,
            target,
            DynamicVars.Damage.BaseValue,
            ValueProp.Move,
            Owner.Creature,
            this,
            null);
    }

    protected override void OnUpgrade()
    {
        DynamicVars.Damage.UpgradeValueBy(3m);
        DynamicVars.Cards.UpgradeValueBy(1m);
    }
}

/// <summary>
/// Deal 4 (8) damage. Ignite the previous Ghostflame, then Ignite the next Ghostflame.
/// </summary>
public sealed class ForkedFlame() : HexaCard(1, CardType.Attack, CardRarity.Rare, TargetType.AnyEnemy)
{
    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new DamageVar(4m, ValueProp.Move)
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

        if (!Owner.Creature.IsAlive || CombatManager.Instance.IsOverOrEnding)
            return;

        var prev = HexaMechanics.GetPreviousGhostflame(Owner);
        if (prev is not null)
            await HexaMechanics.IgniteAsync(choiceContext, Owner, prev, extinguishFirstIfIgnited: true);

        if (!Owner.Creature.IsAlive || CombatManager.Instance.IsOverOrEnding)
            return;

        var next = HexaMechanics.GetNextGhostflame(Owner);
        if (next is not null)
            await HexaMechanics.IgniteAsync(choiceContext, Owner, next, extinguishFirstIfIgnited: true);
    }

    protected override void OnUpgrade()
    {
        DynamicVars.Damage.UpgradeValueBy(4m);
    }
}

/// <summary>
/// Into Shadow (GhostOfSpireFuture): Ethereal. Whenever you Retract, your next card is free to play and Exhausts.
/// Cost: 3 (2).
/// </summary>
public sealed class GhostOfSpireFuture() : HexaCard(3, CardType.Power, CardRarity.Rare, TargetType.Self)
{
    public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Ethereal];

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new PowerVar<FuturePower>(1m)
    ];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        RetractHoverTip,
        HoverTipFactory.FromKeyword(CardKeyword.Exhaust)
    ];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        await PowerCmd.Apply<FuturePower>(
            choiceContext,
            Owner.Creature,
            DynamicVars[nameof(FuturePower)].BaseValue,
            Owner.Creature,
            this);
    }

    protected override void OnUpgrade()
    {
        EnergyCost.UpgradeBy(-1);
    }
}

/// <summary>
/// Here and Now (GhostOfSpirePresent): At the start of your turn, gain 1 Energy.
/// At the end of your turn, Extinguish the active Ghostflame instead of Advancing.
/// Cost: 2 (1).
/// </summary>
public sealed class GhostOfSpirePresent() : HexaCard(2, CardType.Power, CardRarity.Rare, TargetType.Self)
{
    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        EnergyHoverTip,
        ExtinguishHoverTip,
        GhostflameHoverTip
    ];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        await PowerCmd.Apply<HexaEnergyPerTurnPower>(choiceContext, Owner.Creature, 1m, Owner.Creature, this);
        if (Owner.Creature.IsAlive && !CombatManager.Instance.IsOverOrEnding)
            await PowerCmd.Apply<StopFromAdvancingPower>(choiceContext, Owner.Creature, 1m, Owner.Creature, this);
    }

    protected override void OnUpgrade()
    {
        EnergyCost.UpgradeBy(-1);
    }
}

/// <summary>
/// Instant Inferno (GhostflameInferno): Retain. Apply 12 (21) Soulburn.
/// Switch to Slot 5 and Ignite the Inferno Ghostflame. Exhaust.
/// </summary>
public sealed class GhostflameInferno() : HexaCard(1, CardType.Skill, CardRarity.Rare, TargetType.AnyEnemy)
{
    public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Retain, CardKeyword.Exhaust];

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new IntVar("Soulburn", 12m)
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
        await ApplySoulburnAsync(choiceContext, cardPlay.Target, DynamicVars["Soulburn"].IntValue);

        if (Owner.Creature.CombatState is not { } combatState
            || !Owner.Creature.IsAlive
            || CombatManager.Instance.IsOverOrEnding)
        {
            return;
        }

        var flames = HexaMechanics.GetGhostflames(Owner);
        if (flames.Count > 5)
        {
            HexaCombatState.Get(combatState).ActiveSlotIndex = 5;
            if (flames[5] is InfernoGhostflameOrb inferno)
                await HexaMechanics.IgniteAsync(choiceContext, Owner, inferno, extinguishFirstIfIgnited: true);
            HexaMechanics.RefreshGhostflameVisuals(Owner);
        }
    }

    protected override void OnUpgrade()
    {
        DynamicVars["Soulburn"].UpgradeValueBy(9m);
    }
}

/// <summary>
/// Gifts from Beyond (GiftsFromTheDead): At the start of your turn, add 1 random Afterlife card to your Hand.
/// Cost: 2 (1).
/// </summary>
public sealed class GiftsFromTheDead() : HexaCard(2, CardType.Power, CardRarity.Rare, TargetType.Self)
{
    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new PowerVar<GiftsFromTheDeadPower>(1m)
    ];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        AfterlifeHoverTip
    ];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        await PowerCmd.Apply<GiftsFromTheDeadPower>(
            choiceContext,
            Owner.Creature,
            DynamicVars[nameof(GiftsFromTheDeadPower)].BaseValue,
            Owner.Creature,
            this);
    }

    protected override void OnUpgrade()
    {
        EnergyCost.UpgradeBy(-1);
    }
}

/// <summary>
/// Infernal Form (HexaLevel): At the start of your turn, gain 2 Intensity.
/// Upgraded: Also immediately gain 2 Intensity.
/// </summary>
public sealed class HexaLevel() : HexaCard(3, CardType.Power, CardRarity.Rare, TargetType.Self)
{
    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new PowerVar<HexalevelPower>(2m)
    ];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        IntensityHoverTip
    ];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        decimal amt = DynamicVars[nameof(HexalevelPower)].BaseValue;
        await PowerCmd.Apply<HexalevelPower>(choiceContext, Owner.Creature, amt, Owner.Creature, this);
        if (IsUpgraded && Owner.Creature.IsAlive && !CombatManager.Instance.IsOverOrEnding)
            await PowerCmd.Apply<EnhancePower>(choiceContext, Owner.Creature, amt, Owner.Creature, this);
    }
}

[Pool(typeof(TokenCardPool))]
public sealed class HexaAdvanceChoice()
    : DownfallCard(0, CardType.Skill, CardRarity.Token, TargetType.Self, showInCardLibrary: false)
{
    protected override string CharacterKey => TheHexaghost.CharKey;
    public override bool CanBeGeneratedInCombat => false;
}

[Pool(typeof(TokenCardPool))]
public sealed class HexaRetractChoice()
    : DownfallCard(0, CardType.Skill, CardRarity.Token, TargetType.Self, showInCardLibrary: false)
{
    protected override string CharacterKey => TheHexaghost.CharKey;
    public override bool CanBeGeneratedInCombat => false;
}

[Pool(typeof(TokenCardPool))]
public sealed class HexaStayChoice()
    : DownfallCard(0, CardType.Skill, CardRarity.Token, TargetType.Self, showInCardLibrary: false)
{
    protected override string CharacterKey => TheHexaghost.CharKey;
    public override bool CanBeGeneratedInCombat => false;
}

/// <summary>
/// Retract. Apply 12 (17) Soulburn. Return all Ethereal cards from your Discard Pile to your Hand.
/// </summary>
public sealed class LingeringShades() : HexaCard(1, CardType.Skill, CardRarity.Rare, TargetType.AnyEnemy)
{
    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new IntVar("Soulburn", 12m)
    ];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        RetractHoverTip,
        SoulburnHoverTip,
        HoverTipFactory.FromKeyword(CardKeyword.Ethereal)
    ];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        ArgumentNullException.ThrowIfNull(cardPlay.Target);
        await HexaMechanics.RetractAsync(choiceContext, Owner);

        if (cardPlay.Target.IsAlive && Owner.Creature.IsAlive && !CombatManager.Instance.IsOverOrEnding)
            await ApplySoulburnAsync(choiceContext, cardPlay.Target, DynamicVars["Soulburn"].IntValue);

        if (!Owner.Creature.IsAlive || CombatManager.Instance.IsOverOrEnding)
            return;

        var hand = PileType.Hand.GetPile(Owner);
        var ethereals = PileType.Discard.GetPile(Owner).Cards
            .Where(c => c.Keywords.Contains(CardKeyword.Ethereal))
            .ToList();

        foreach (var card in ethereals)
        {
            if (hand.Cards.Count >= CardPile.MaxCardsInHand || !Owner.Creature.IsAlive || CombatManager.Instance.IsOverOrEnding)
                break;
            await CardPileCmd.Add(card, PileType.Hand);
        }
    }

    protected override void OnUpgrade()
    {
        DynamicVars["Soulburn"].UpgradeValueBy(5m);
    }
}

/// <summary>
/// Poltergeist (ParanormalForm): Whenever you play an Ethereal card, a random enemy loses 6 (8) HP.
/// </summary>
public sealed class ParanormalForm() : HexaCard(1, CardType.Power, CardRarity.Rare, TargetType.Self)
{
    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new PowerVar<ParanormalFormPower>(6m)
    ];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromKeyword(CardKeyword.Ethereal)
    ];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        await PowerCmd.Apply<ParanormalFormPower>(
            choiceContext,
            Owner.Creature,
            DynamicVars[nameof(ParanormalFormPower)].BaseValue,
            Owner.Creature,
            this);
    }

    protected override void OnUpgrade()
    {
        DynamicVars[nameof(ParanormalFormPower)].UpgradeValueBy(2m);
    }
}

/// <summary>
/// Incorporeal (RetreatToShadows): Retract. Lose 6 (3) HP. Gain 1 Intangible. Exhaust.
/// </summary>
public sealed class RetreatToShadows() : HexaCard(0, CardType.Skill, CardRarity.Rare, TargetType.Self)
{
    public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Exhaust];

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new HpLossVar(6m),
        new PowerVar<IntangiblePower>(1m)
    ];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        RetractHoverTip,
        HoverTipFactory.FromPower<IntangiblePower>()
    ];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        await HexaMechanics.RetractAsync(choiceContext, Owner);

        if (Owner.Creature.IsAlive && !CombatManager.Instance.IsOverOrEnding)
        {
            await CreatureCmd.Damage(
                choiceContext,
                Owner.Creature,
                DynamicVars.HpLoss.BaseValue,
                ValueProp.Unblockable | ValueProp.Unpowered,
                Owner.Creature,
                this,
                cardPlay);
        }

        if (Owner.Creature.IsAlive && !CombatManager.Instance.IsOverOrEnding)
        {
            await PowerCmd.Apply<IntangiblePower>(
                choiceContext,
                Owner.Creature,
                DynamicVars[nameof(IntangiblePower)].BaseValue,
                Owner.Creature,
                this);
        }
    }

    protected override void OnUpgrade()
    {
        DynamicVars.HpLoss.UpgradeValueBy(-3m);
    }
}

/// <summary>
/// ALL enemies lose HP equal to their Soulburn (without removing Soulburn).
/// Exhaust (Upgraded: does not Exhaust).
/// </summary>
public sealed class SearingWound() : HexaCard(1, CardType.Skill, CardRarity.Rare, TargetType.AllEnemies)
{
    public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Exhaust];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        SoulburnHoverTip
    ];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        var combatState = Owner.Creature.CombatState;
        if (combatState is null)
            return;

        foreach (var enemy in combatState.HittableEnemies.Where(e => e.IsAlive).ToList())
        {
            if (CombatManager.Instance.IsOverOrEnding)
                break;
            if (!enemy.IsAlive)
                continue;

            int burn = enemy.GetPowerAmount<SoulburnPower>();
            if (burn > 0)
            {
                await CreatureCmd.Damage(
                    choiceContext,
                    enemy,
                    burn,
                    ValueProp.Unblockable | ValueProp.Unpowered,
                    Owner.Creature,
                    this,
                    cardPlay);
            }
        }
    }

    protected override void OnUpgrade()
    {
        RemoveKeyword(CardKeyword.Exhaust);
    }
}

/// <summary>
/// Deal 4 (6) damage. Whenever you Advance or Retract (not end-of-turn auto-Advance),
/// return this card from your Discard Pile to your Hand.
/// </summary>
public sealed class TimeWarp()
    : HexaCard(0, CardType.Attack, CardRarity.Rare, TargetType.AnyEnemy),
      IGhostflameAdvanceListener,
      IGhostflameRetractListener
{
    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new DamageVar(4m, ValueProp.Move)
    ];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        AdvanceHoverTip,
        RetractHoverTip
    ];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        ArgumentNullException.ThrowIfNull(cardPlay.Target);
        await DamageCmd.Attack(DynamicVars.Damage.BaseValue)
            .FromCard(this, cardPlay)
            .Targeting(cardPlay.Target)
            .WithHitFx("vfx/vfx_attack_slash")
            .Execute(choiceContext);
    }

    public Task OnGhostflameAdvancedAsync(PlayerChoiceContext choiceContext, Player player, bool isEndTurn)
    {
        if (isEndTurn)
            return Task.CompletedTask;
        return TryReturnToHandAsync(player);
    }

    public Task OnGhostflameRetractedAsync(PlayerChoiceContext choiceContext, Player player)
    {
        return TryReturnToHandAsync(player);
    }

    private async Task TryReturnToHandAsync(Player player)
    {
        if (player != Owner
            || Pile?.Type != PileType.Discard
            || !Owner.Creature.IsAlive
            || CombatManager.Instance.IsOverOrEnding)
        {
            return;
        }

        if (PileType.Hand.GetPile(Owner).Cards.Count < CardPile.MaxCardsInHand)
            await CardPileCmd.Add(this, PileType.Hand);
    }

    protected override void OnUpgrade()
    {
        DynamicVars.Damage.UpgradeValueBy(2m);
    }
}

/// <summary>
/// Gain 3 temporary Intensity, 3 temporary Strength, and 3 temporary Dexterity.
/// Upgraded: adds Retain.
/// </summary>
public sealed class TurnItUp() : HexaCard(0, CardType.Skill, CardRarity.Rare, TargetType.Self)
{
    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new IntVar("Amount", 3m)
    ];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        IntensityHoverTip,
        HoverTipFactory.FromPower<StrengthPower>(),
        HoverTipFactory.FromPower<DexterityPower>()
    ];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        decimal amt = DynamicVars["Amount"].BaseValue;
        await PowerCmd.Apply<EnhancePower>(choiceContext, Owner.Creature, amt, Owner.Creature, this);
        if (!Owner.Creature.IsAlive || CombatManager.Instance.IsOverOrEnding)
            return;
        await PowerCmd.Apply<LoseIntensityPower>(choiceContext, Owner.Creature, amt, Owner.Creature, this);
        if (!Owner.Creature.IsAlive || CombatManager.Instance.IsOverOrEnding)
            return;
        await PowerCmd.Apply<FlexPotionPower>(choiceContext, Owner.Creature, amt, Owner.Creature, this);
        if (!Owner.Creature.IsAlive || CombatManager.Instance.IsOverOrEnding)
            return;
        await PowerCmd.Apply<SpeedPotionPower>(choiceContext, Owner.Creature, amt, Owner.Creature, this);
    }

    protected override void OnUpgrade()
    {
        AddKeyword(CardKeyword.Retain);
    }
}

/// <summary>
/// Deal 10 (13) damage to a random enemy. Repeat for each card Exhausted last turn.
/// </summary>
public sealed class UnleashSpirits() : HexaCard(2, CardType.Attack, CardRarity.Rare, TargetType.RandomEnemy)
{
    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new DamageVar(10m, ValueProp.Move),
        new CalculationBaseVar(1m),
        new CalculationExtraVar(1m),
        new CalculatedVar("Hits").WithMultiplier((card, _) =>
            card.Owner?.Creature.CombatState is { } cs
                ? HexaCombatState.Get(cs).CardsExhaustedLastTurn
                : 0)
    ];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromKeyword(CardKeyword.Exhaust)
    ];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        var combatState = Owner.Creature.CombatState;
        if (combatState is null)
            return;

        int hits = 1 + HexaCombatState.Get(combatState).CardsExhaustedLastTurn;
        await DamageCmd.Attack(DynamicVars.Damage.BaseValue)
            .WithHitCount(hits)
            .FromCard(this, cardPlay)
            .TargetingRandomOpponents(combatState)
            .WithHitFx("vfx/vfx_attack_slash")
            .Execute(choiceContext);
    }

    protected override void OnUpgrade()
    {
        DynamicVars.Damage.UpgradeValueBy(3m);
    }
}

/// <summary>
/// Extinguish and Ignite all Ghostflames in order (0..5), then set active slot to the last Ghostflame.
/// Exhaust. Cost: 4 (3).
/// </summary>
public sealed class UnlimitedPower() : HexaCard(4, CardType.Skill, CardRarity.Rare, TargetType.Self)
{
    public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Exhaust];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        IgniteHoverTip,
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

        foreach (var gf in flames)
        {
            if (!Owner.Creature.IsAlive || CombatManager.Instance.IsOverOrEnding)
                break;
            await HexaMechanics.IgniteAsync(choiceContext, Owner, gf, extinguishFirstIfIgnited: true);
        }

        if (Owner.Creature.IsAlive && !CombatManager.Instance.IsOverOrEnding)
        {
            HexaCombatState.Get(combatState).ActiveSlotIndex = flames.Count - 1;
            HexaMechanics.RefreshGhostflameVisuals(Owner);
        }
    }

    protected override void OnUpgrade()
    {
        EnergyCost.UpgradeBy(-1);
    }
}

/// <summary>
/// Whenever you Ignite a Ghostflame, apply 4 (6) Soulburn to ALL enemies.
/// </summary>
public sealed class VolcanoVisage() : HexaCard(1, CardType.Power, CardRarity.Rare, TargetType.Self)
{
    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new PowerVar<VolcanoVisagePower>(4m)
    ];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        IgniteHoverTip,
        SoulburnHoverTip
    ];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        await PowerCmd.Apply<VolcanoVisagePower>(
            choiceContext,
            Owner.Creature,
            DynamicVars[nameof(VolcanoVisagePower)].BaseValue,
            Owner.Creature,
            this);
    }

    protected override void OnUpgrade()
    {
        DynamicVars[nameof(VolcanoVisagePower)].UpgradeValueBy(2m);
    }
}
