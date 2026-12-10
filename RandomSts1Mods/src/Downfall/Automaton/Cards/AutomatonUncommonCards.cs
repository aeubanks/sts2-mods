using Downfall.Automaton.Powers;
using Downfall.Guardian.Powers;
using MegaCrit.Sts2.Core.Models.Cards;

namespace Downfall.Automaton.Cards;

/// <summary>
/// Allocate (Uncommon, 1 -> 0 cost):
/// Gain 1 Energy for each Status card in your Draw Pile.
/// </summary>
public sealed class Allocate() : BronzeCard(1, CardType.Skill, CardRarity.Uncommon, TargetType.Self)
{
    protected override void AddExtraArgsToDescription(LocString description)
    {
        base.AddExtraArgsToDescription(description);
        bool inCombat = IsMutable && CombatState is not null && Owner?.PlayerCombatState is not null;
        int statusCount = inCombat
            ? PileType.Draw.GetPile(Owner!).Cards.Count(c => c.Type == CardType.Status)
            : 0;
        description.Add("InCombat", inCombat);
        description.Add("StatusCount", statusCount);
    }

    public override async Task ExecuteEffectAsync(
        PlayerChoiceContext choiceContext,
        Player owner,
        Creature? target,
        CardPlay? cardPlay,
        CardModel? sourceCard,
        bool isFromPower)
    {
        if (owner.PlayerCombatState is null || !owner.Creature.IsAlive || CombatManager.Instance.IsOverOrEnding)
            return;

        int statusCount = PileType.Draw.GetPile(owner).Cards.Count(c => c.Type == CardType.Status);
        if (statusCount > 0)
            await PlayerCmd.GainEnergy(statusCount, owner);
    }

    protected override void OnUpgrade()
    {
        EnergyCost.UpgradeBy(-1);
    }
}

/// <summary>
/// Bronze Armor (Uncommon, 0 cost, Encodes, Compile Error):
/// Gain 1 Artifact. Compile Error - ALL enemies gain 12 (8) Block.
/// </summary>
public sealed class AutomatonBronzeArmor() : BronzeCard(0, CardType.Skill, CardRarity.Uncommon, TargetType.Self)
{
    public override bool Encodes => true;
    public override bool IsCompileError => true;
    public override string FunctionAdjective => "bronze";
    public override string FunctionNoun => "Armor";

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new PowerVar<ArtifactPower>(1m),
        new IntVar("EnemyBlock", 12m)
    ];

    protected override IEnumerable<string> ExtraFineTunableVarNames => [nameof(ArtifactPower)];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        EncodeHoverTip,
        CompileHoverTip,
        FunctionHoverTip,
        HoverTipFactory.FromPower<ArtifactPower>(),
        HoverTipFactory.Static(StaticHoverTip.Block)
    ];

    public override string GetFunctionEffectSummary(Player? owner, Creature? target) =>
        $"Gain [blue]{DynamicVars[nameof(ArtifactPower)].IntValue}[/blue] [gold]Artifact[/gold].";

    public override async Task ExecuteEffectAsync(
        PlayerChoiceContext choiceContext,
        Player owner,
        Creature? target,
        CardPlay? cardPlay,
        CardModel? sourceCard,
        bool isFromPower)
    {
        if (!owner.Creature.IsAlive || CombatManager.Instance.IsOverOrEnding)
            return;

        await PowerCmd.Apply<ArtifactPower>(
            choiceContext,
            owner.Creature,
            DynamicVars[nameof(ArtifactPower)].BaseValue,
            owner.Creature,
            isFromPower ? null : sourceCard);
    }

    public override async Task OnCompileAsync(PlayerChoiceContext choiceContext, Player player, FunctionCard function)
    {
        if (player.Creature.CombatState is not { } combatState || CombatManager.Instance.IsOverOrEnding)
            return;

        int enemyBlock = DynamicVars["EnemyBlock"].IntValue;
        if (enemyBlock <= 0)
            return;

        foreach (var enemy in combatState.HittableEnemies.Where(e => e.IsAlive).ToList())
        {
            if (CombatManager.Instance.IsOverOrEnding)
                break;
            await CreatureCmd.GainBlock(enemy, enemyBlock, ValueProp.Unpowered, null);
        }
    }

    protected override void OnUpgrade()
    {
        DynamicVars["EnemyBlock"].UpgradeValueBy(-4m);
    }
}

/// <summary>
/// Bronze Orb (Uncommon, 1 cost, Innate, Exhaust):
/// Deal 8 (12) damage. Encode a random card with Encode in your Draw Pile.
/// </summary>
public sealed class AutomatonBronzeOrb() : BronzeCard(1, CardType.Attack, CardRarity.Uncommon, TargetType.AnyEnemy)
{
    public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Innate, CardKeyword.Exhaust];

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new DamageVar(8m, ValueProp.Move)
    ];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        EncodeHoverTip,
        FunctionHoverTip
    ];

    public override async Task ExecuteEffectAsync(
        PlayerChoiceContext choiceContext,
        Player owner,
        Creature? target,
        CardPlay? cardPlay,
        CardModel? sourceCard,
        bool isFromPower)
    {
        await DealDamageAsync(choiceContext, owner, target, cardPlay, sourceCard, isFromPower, DynamicVars.Damage.BaseValue);

        if (!owner.Creature.IsAlive || CombatManager.Instance.IsOverOrEnding)
            return;

        var encodables = PileType.Draw.GetPile(owner).Cards
            .OfType<BronzeCard>()
            .Where(c => c.Encodes)
            .ToList();
        if (encodables.Count > 0)
        {
            var chosen = owner.RunState.Rng.CombatCardSelection.NextItem(encodables);
            if (chosen is not null)
                await AutomatonMechanics.EncodeCardAsync(choiceContext, owner, chosen);
        }
    }

    protected override void OnUpgrade()
    {
        DynamicVars.Damage.UpgradeValueBy(4m);
    }
}

/// <summary>
/// Backtrace (Uncommon, 0 cost, Innate, Encodes, Compile Error):
/// Deal 8 (12) damage. Compile Error - Function Exhausts.
/// </summary>
public sealed class Backtrace() : BronzeCard(0, CardType.Attack, CardRarity.Uncommon, TargetType.AnyEnemy)
{
    public override bool Encodes => true;
    public override bool IsCompileError => true;
    public override string FunctionAdjective => "sneaky";
    public override string FunctionNoun => "Trace";

    public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Innate];

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new DamageVar(8m, ValueProp.Move)
    ];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        EncodeHoverTip,
        CompileHoverTip,
        FunctionHoverTip,
        HoverTipFactory.FromKeyword(CardKeyword.Exhaust)
    ];

    public override string GetFunctionEffectSummary(Player? owner, Creature? target) =>
        $"Deal [blue]{DynamicVars.Damage.IntValue}[/blue] damage.";

    public override async Task ExecuteEffectAsync(
        PlayerChoiceContext choiceContext,
        Player owner,
        Creature? target,
        CardPlay? cardPlay,
        CardModel? sourceCard,
        bool isFromPower)
    {
        await DealDamageAsync(choiceContext, owner, target, cardPlay, sourceCard, isFromPower, DynamicVars.Damage.BaseValue);
    }

    public override Task OnCompileAsync(PlayerChoiceContext choiceContext, Player player, FunctionCard function)
    {
        function.AddKeyword(CardKeyword.Exhaust);
        return Task.CompletedTask;
    }

    protected override void OnUpgrade()
    {
        DynamicVars.Damage.UpgradeValueBy(4m);
    }
}

/// <summary>
/// Boost (Uncommon, 2 cost, Encodes):
/// Gain 6 Block. Compile - Gain 2 (3) Strength.
/// </summary>
public sealed class Boost() : BronzeCard(2, CardType.Skill, CardRarity.Uncommon, TargetType.Self)
{
    public override bool Encodes => true;
    public override bool GainsBlock => true;
    public override string FunctionAdjective => "boosted";
    public override string FunctionNoun => "Boost";

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new BlockVar(6m, ValueProp.Move),
        new PowerVar<StrengthPower>(2m)
    ];

    protected override IEnumerable<string> ExtraFineTunableVarNames => [nameof(StrengthPower)];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        EncodeHoverTip,
        CompileHoverTip,
        FunctionHoverTip,
        HoverTipFactory.FromPower<StrengthPower>()
    ];

    public override string GetFunctionEffectSummary(Player? owner, Creature? target) =>
        $"Gain [blue]{DynamicVars.Block.IntValue}[/blue] [gold]Block[/gold].";

    public override async Task ExecuteEffectAsync(
        PlayerChoiceContext choiceContext,
        Player owner,
        Creature? target,
        CardPlay? cardPlay,
        CardModel? sourceCard,
        bool isFromPower)
    {
        await GainBlockAsync(owner, cardPlay, isFromPower, DynamicVars.Block.BaseValue);
    }

    public override async Task OnCompileAsync(PlayerChoiceContext choiceContext, Player player, FunctionCard function)
    {
        if (!player.Creature.IsAlive || CombatManager.Instance.IsOverOrEnding)
            return;

        await PowerCmd.Apply<StrengthPower>(
            choiceContext,
            player.Creature,
            DynamicVars[nameof(StrengthPower)].BaseValue,
            player.Creature,
            null);
    }

    protected override void OnUpgrade()
    {
        DynamicVars[nameof(StrengthPower)].UpgradeValueBy(1m);
    }
}

/// <summary>
/// Return (BronzeReturn, Uncommon, 1 cost):
/// Put a card from your Discard Pile on top of your Draw Pile. Next turn, gain 1 (2) Energy.
/// </summary>
public sealed class BronzeReturn() : BronzeCard(1, CardType.Skill, CardRarity.Uncommon, TargetType.Self)
{
    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new EnergyVar(1)
    ];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromPower<EnergyNextTurnPower>()
    ];

    public override async Task ExecuteEffectAsync(
        PlayerChoiceContext choiceContext,
        Player owner,
        Creature? target,
        CardPlay? cardPlay,
        CardModel? sourceCard,
        bool isFromPower)
    {
        if (!owner.Creature.IsAlive || CombatManager.Instance.IsOverOrEnding)
            return;

        var discard = PileType.Discard.GetPile(owner);
        if (discard.Cards.Count > 0)
        {
            CardModel? chosen;
            if (discard.Cards.Count == 1)
            {
                chosen = discard.Cards[0];
            }
            else
            {
                var prefs = new CardSelectorPrefs(SelectionScreenPrompt, 1);
                chosen = (await CardSelectCmd.FromSimpleGrid(choiceContext, discard.Cards.ToList(), owner, prefs)).FirstOrDefault();
            }

            if (chosen is not null && owner.Creature.IsAlive && !CombatManager.Instance.IsOverOrEnding)
                await CardPileCmd.Add(chosen, PileType.Draw, CardPilePosition.Top);
        }

        if (owner.Creature.IsAlive && !CombatManager.Instance.IsOverOrEnding)
        {
            await PowerCmd.Apply<EnergyNextTurnPower>(
                choiceContext,
                owner.Creature,
                DynamicVars.Energy.BaseValue,
                owner.Creature,
                isFromPower ? null : sourceCard);
        }
    }

    protected override void OnUpgrade()
    {
        DynamicVars.Energy.UpgradeValueBy(1m);
    }
}

/// <summary>
/// Class Default (Uncommon, 1 -> 0 cost, Power):
/// Next 2 times you create a Function, Encode a copy of the card in the first slot.
/// </summary>
public sealed class ClassDefault() : BronzeCard(1, CardType.Power, CardRarity.Uncommon, TargetType.Self)
{
    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new PowerVar<DefaultPower>(2m)
    ];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        FunctionHoverTip,
        EncodeHoverTip,
        HoverTipFactory.FromPower<DefaultPower>()
    ];

    public override async Task ExecuteEffectAsync(
        PlayerChoiceContext choiceContext,
        Player owner,
        Creature? target,
        CardPlay? cardPlay,
        CardModel? sourceCard,
        bool isFromPower)
    {
        if (!owner.Creature.IsAlive || CombatManager.Instance.IsOverOrEnding)
            return;

        await PowerCmd.Apply<DefaultPower>(
            choiceContext,
            owner.Creature,
            DynamicVars[nameof(DefaultPower)].BaseValue,
            owner.Creature,
            isFromPower ? null : sourceCard);
    }

    protected override void OnUpgrade()
    {
        EnergyCost.UpgradeBy(-1);
    }
}

/// <summary>
/// Clean Code (Uncommon, 1 cost, Power; upgraded gains Innate):
/// Remove the next 3 Compile Errors you would Encode.
/// </summary>
public sealed class CleanCode() : BronzeCard(1, CardType.Power, CardRarity.Uncommon, TargetType.Self)
{
    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new PowerVar<RemoveNextErrorPower>(3m)
    ];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        CompileHoverTip,
        EncodeHoverTip,
        HoverTipFactory.FromPower<RemoveNextErrorPower>()
    ];

    public override async Task ExecuteEffectAsync(
        PlayerChoiceContext choiceContext,
        Player owner,
        Creature? target,
        CardPlay? cardPlay,
        CardModel? sourceCard,
        bool isFromPower)
    {
        if (!owner.Creature.IsAlive || CombatManager.Instance.IsOverOrEnding)
            return;

        await PowerCmd.Apply<RemoveNextErrorPower>(
            choiceContext,
            owner.Creature,
            DynamicVars[nameof(RemoveNextErrorPower)].BaseValue,
            owner.Creature,
            isFromPower ? null : sourceCard);
    }

    protected override void OnUpgrade()
    {
        AddKeyword(CardKeyword.Innate);
    }
}

/// <summary>
/// Merge Conflict (CloningBeam, Uncommon, 2 cost, Exhaust; upgraded removes Exhaust):
/// Deal 14 damage. The next time you Encode a card, Encode a copy of it.
/// </summary>
public sealed class CloningBeam() : BronzeCard(2, CardType.Attack, CardRarity.Uncommon, TargetType.AnyEnemy)
{
    public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Exhaust];

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new DamageVar(14m, ValueProp.Move)
    ];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        EncodeHoverTip,
        HoverTipFactory.FromPower<CloningPower>()
    ];

    public override async Task ExecuteEffectAsync(
        PlayerChoiceContext choiceContext,
        Player owner,
        Creature? target,
        CardPlay? cardPlay,
        CardModel? sourceCard,
        bool isFromPower)
    {
        await DealDamageAsync(choiceContext, owner, target, cardPlay, sourceCard, isFromPower, DynamicVars.Damage.BaseValue);
        if (owner.Creature.IsAlive && !CombatManager.Instance.IsOverOrEnding)
        {
            await PowerCmd.Apply<CloningPower>(
                choiceContext,
                owner.Creature,
                1m,
                owner.Creature,
                isFromPower ? null : sourceCard);
        }
    }

    protected override void OnUpgrade()
    {
        RemoveKeyword(CardKeyword.Exhaust);
    }
}

/// <summary>
/// Constructor (Uncommon, 1 cost, Encodes):
/// Gain 5 (7) Block. When Encoded as the first card, increase its Block by 5 (7).
/// </summary>
public sealed class Constructor() : BronzeCard(1, CardType.Skill, CardRarity.Uncommon, TargetType.Self)
{
    public override bool Encodes => true;
    public override bool GainsBlock => true;
    public override string FunctionAdjective => "build";
    public override string FunctionNoun => IsFirstInSequence ? "Greatness" : "Sadness";

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new BlockVar(5m, ValueProp.Move),
        new IntVar("Bonus", 5m)
    ];

    protected override IEnumerable<string> ExtraFineTunableVarNames => ["Bonus"];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        EncodeHoverTip,
        FunctionHoverTip
    ];

    public override string GetFunctionEffectSummary(Player? owner, Creature? target) =>
        $"Gain [blue]{DynamicVars.Block.IntValue}[/blue] [gold]Block[/gold].";

    public override async Task ExecuteEffectAsync(
        PlayerChoiceContext choiceContext,
        Player owner,
        Creature? target,
        CardPlay? cardPlay,
        CardModel? sourceCard,
        bool isFromPower)
    {
        await GainBlockAsync(owner, cardPlay, isFromPower, DynamicVars.Block.BaseValue);
    }

    public override Task OnEncodedAsync(PlayerChoiceContext choiceContext, Player player, int slotIndex)
    {
        if (slotIndex == 0)
        {
            DynamicVars.Block.BaseValue += DynamicVars["Bonus"].IntValue;
        }
        return Task.CompletedTask;
    }

    protected override void OnUpgrade()
    {
        DynamicVars.Block.UpgradeValueBy(2m);
        DynamicVars["Bonus"].UpgradeValueBy(2m);
    }
}

/// <summary>
/// Digital Carnage (Uncommon, 2 cost, Encodes, Compile Error):
/// Deal 15 (20) damage. Compile Error - Function is Ethereal.
/// </summary>
public sealed class DigitalCarnage() : BronzeCard(2, CardType.Attack, CardRarity.Uncommon, TargetType.AnyEnemy)
{
    public override bool Encodes => true;
    public override bool IsCompileError => true;
    public override string FunctionAdjective => "digital";
    public override string FunctionNoun => "Carnage";

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new DamageVar(15m, ValueProp.Move)
    ];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        EncodeHoverTip,
        CompileHoverTip,
        FunctionHoverTip,
        HoverTipFactory.FromKeyword(CardKeyword.Ethereal)
    ];

    public override string GetFunctionEffectSummary(Player? owner, Creature? target) =>
        $"Deal [blue]{DynamicVars.Damage.IntValue}[/blue] damage.";

    public override async Task ExecuteEffectAsync(
        PlayerChoiceContext choiceContext,
        Player owner,
        Creature? target,
        CardPlay? cardPlay,
        CardModel? sourceCard,
        bool isFromPower)
    {
        await DealDamageAsync(choiceContext, owner, target, cardPlay, sourceCard, isFromPower, DynamicVars.Damage.BaseValue);
    }

    public override Task OnCompileAsync(PlayerChoiceContext choiceContext, Player player, FunctionCard function)
    {
        function.AddKeyword(CardKeyword.Ethereal);
        return Task.CompletedTask;
    }

    protected override void OnUpgrade()
    {
        DynamicVars.Damage.UpgradeValueBy(5m);
    }
}

/// <summary>
/// Flail (Uncommon, 2 cost, Exhaust):
/// Deal 7 (8) damage to ALL enemies 2 times. Gain 1 (2) Artifact.
/// </summary>
public sealed class Flail() : BronzeCard(2, CardType.Attack, CardRarity.Uncommon, TargetType.AllEnemies)
{
    public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Exhaust];

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new DamageVar(7m, ValueProp.Move),
        new IntVar("Hits", 2m),
        new PowerVar<ArtifactPower>(1m)
    ];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromPower<ArtifactPower>()
    ];

    public override async Task ExecuteEffectAsync(
        PlayerChoiceContext choiceContext,
        Player owner,
        Creature? target,
        CardPlay? cardPlay,
        CardModel? sourceCard,
        bool isFromPower)
    {
        await DealAllEnemiesDamageAsync(
            choiceContext,
            owner,
            cardPlay,
            sourceCard,
            isFromPower,
            DynamicVars.Damage.BaseValue,
            DynamicVars["Hits"].IntValue);

        if (owner.Creature.IsAlive && !CombatManager.Instance.IsOverOrEnding)
        {
            await PowerCmd.Apply<ArtifactPower>(
                choiceContext,
                owner.Creature,
                DynamicVars[nameof(ArtifactPower)].BaseValue,
                owner.Creature,
                isFromPower ? null : sourceCard);
        }
    }

    protected override void OnUpgrade()
    {
        DynamicVars.Damage.UpgradeValueBy(1m);
        DynamicVars[nameof(ArtifactPower)].UpgradeValueBy(1m);
    }
}

/// <summary>
/// Follow Through (FollowUp, Uncommon, 1 cost):
/// Gain 4 (6) Block. Deal 7 (9) damage. If the last played card was a Function, play this again.
/// </summary>
public sealed class FollowUp() : BronzeCard(1, CardType.Attack, CardRarity.Uncommon, TargetType.AnyEnemy)
{
    public override bool GainsBlock => true;

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new BlockVar(4m, ValueProp.Move),
        new DamageVar(7m, ValueProp.Move)
    ];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        FunctionHoverTip
    ];

    private bool WasLastCardAFunction()
    {
        if (!IsMutable || Owner is null || CombatState is null)
            return false;

        var last = CombatManager.Instance.History.CardPlaysFinished
            .LastOrDefault(e => e.CardPlay.Player == Owner);
        return last?.CardPlay.Card is FunctionCard;
    }

    protected override bool ShouldGlowGoldInternal => WasLastCardAFunction();

    public override int ModifyCardPlayCount(CardModel card, Creature? target, int playCount)
    {
        if (card == this && WasLastCardAFunction())
            return playCount + 1;
        return playCount;
    }

    public override async Task ExecuteEffectAsync(
        PlayerChoiceContext choiceContext,
        Player owner,
        Creature? target,
        CardPlay? cardPlay,
        CardModel? sourceCard,
        bool isFromPower)
    {
        await GainBlockAsync(owner, cardPlay, isFromPower, DynamicVars.Block.BaseValue);
        if (owner.Creature.IsAlive && !CombatManager.Instance.IsOverOrEnding)
            await DealDamageAsync(choiceContext, owner, target, cardPlay, sourceCard, isFromPower, DynamicVars.Damage.BaseValue);
    }

    protected override void OnUpgrade()
    {
        DynamicVars.Block.UpgradeValueBy(2m);
        DynamicVars.Damage.UpgradeValueBy(2m);
    }
}

/// <summary>
/// For Loop (Uncommon, X cost, Exhaust):
/// The next card you Encode causes X (+1 when upgraded) additional copies to also be Encoded.
/// </summary>
public sealed class ForLoop() : BronzeCard(0, CardType.Skill, CardRarity.Uncommon, TargetType.Self)
{
    protected override bool HasEnergyCostX => true;
    public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Exhaust];

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new IntVar("Bonus", 0m)
    ];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        EncodeHoverTip,
        HoverTipFactory.FromPower<CloningPower>()
    ];

    public override async Task ExecuteEffectAsync(
        PlayerChoiceContext choiceContext,
        Player owner,
        Creature? target,
        CardPlay? cardPlay,
        CardModel? sourceCard,
        bool isFromPower)
    {
        if (!owner.Creature.IsAlive || CombatManager.Instance.IsOverOrEnding)
            return;

        int total = ResolveEnergyXValue() + DynamicVars["Bonus"].IntValue;
        if (total > 0)
        {
            await PowerCmd.Apply<CloningPower>(
                choiceContext,
                owner.Creature,
                total,
                owner.Creature,
                isFromPower ? null : sourceCard);
        }
    }

    protected override void OnUpgrade()
    {
        DynamicVars["Bonus"].UpgradeValueBy(1m);
    }
}

/// <summary>
/// Force Shield (Uncommon, 4 cost):
/// Costs 1 less Energy for each Function created this combat. Gain 12 (16) Block.
/// </summary>
public sealed class ForceShield() : BronzeCard(4, CardType.Skill, CardRarity.Uncommon, TargetType.Self), IFunctionCompiledCardListener
{
    public override bool GainsBlock => true;

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new BlockVar(12m, ValueProp.Move)
    ];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        FunctionHoverTip
    ];

    public override Task AfterCardEnteredCombat(CardModel card)
    {
        if (!ReferenceEquals(card, this) || IsClone || CombatState is null || Owner is null)
            return Task.CompletedTask;

        int compiled = AutomatonMechanics.GetFunctionsCompiledThisCombat(Owner);
        if (compiled > 0)
            EnergyCost.AddThisCombat(-compiled);
        return Task.CompletedTask;
    }

    public void OnFunctionCompiled(Player player, int totalFunctionsCompiled)
    {
        if (player == Owner)
            EnergyCost.AddThisCombat(-1);
    }

    public override async Task ExecuteEffectAsync(
        PlayerChoiceContext choiceContext,
        Player owner,
        Creature? target,
        CardPlay? cardPlay,
        CardModel? sourceCard,
        bool isFromPower)
    {
        await GainBlockAsync(owner, cardPlay, isFromPower, DynamicVars.Block.BaseValue);
    }

    protected override void OnUpgrade()
    {
        DynamicVars.Block.UpgradeValueBy(4m);
    }
}

/// <summary>
/// Fragment (FormatEncoded, Uncommon, 1 cost, Encodes):
/// Gain 4 (5) Block. Deal 4 (5) damage.
/// </summary>
public sealed class FormatEncoded() : BronzeCard(1, CardType.Attack, CardRarity.Uncommon, TargetType.AnyEnemy)
{
    public override bool Encodes => true;
    public override bool GainsBlock => true;
    public override string FunctionAdjective => "clean";
    public override string FunctionNoun => "Fragment";

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new BlockVar(4m, ValueProp.Move),
        new DamageVar(4m, ValueProp.Move)
    ];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        EncodeHoverTip,
        FunctionHoverTip
    ];

    public override string GetFunctionEffectSummary(Player? owner, Creature? target) =>
        $"Gain [blue]{DynamicVars.Block.IntValue}[/blue] [gold]Block[/gold]. Deal [blue]{DynamicVars.Damage.IntValue}[/blue] damage.";

    public override async Task ExecuteEffectAsync(
        PlayerChoiceContext choiceContext,
        Player owner,
        Creature? target,
        CardPlay? cardPlay,
        CardModel? sourceCard,
        bool isFromPower)
    {
        await GainBlockAsync(owner, cardPlay, isFromPower, DynamicVars.Block.BaseValue);
        if (owner.Creature.IsAlive && !CombatManager.Instance.IsOverOrEnding)
            await DealDamageAsync(choiceContext, owner, target, cardPlay, sourceCard, isFromPower, DynamicVars.Damage.BaseValue);
    }

    protected override void OnUpgrade()
    {
        DynamicVars.Block.UpgradeValueBy(1m);
        DynamicVars.Damage.UpgradeValueBy(1m);
    }
}

/// <summary>
/// Fortify (Uncommon, 2 cost, Encodes):
/// Deal 8 damage. Compile - Gain 2 (3) Dexterity.
/// </summary>
public sealed class Fortify() : BronzeCard(2, CardType.Attack, CardRarity.Uncommon, TargetType.AnyEnemy)
{
    public override bool Encodes => true;
    public override string FunctionAdjective => "solid";
    public override string FunctionNoun => "Fortress";

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new DamageVar(8m, ValueProp.Move),
        new PowerVar<DexterityPower>(2m)
    ];

    protected override IEnumerable<string> ExtraFineTunableVarNames => [nameof(DexterityPower)];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        EncodeHoverTip,
        CompileHoverTip,
        FunctionHoverTip,
        HoverTipFactory.FromPower<DexterityPower>()
    ];

    public override string GetFunctionEffectSummary(Player? owner, Creature? target) =>
        $"Deal [blue]{DynamicVars.Damage.IntValue}[/blue] damage.";

    public override async Task ExecuteEffectAsync(
        PlayerChoiceContext choiceContext,
        Player owner,
        Creature? target,
        CardPlay? cardPlay,
        CardModel? sourceCard,
        bool isFromPower)
    {
        await DealDamageAsync(choiceContext, owner, target, cardPlay, sourceCard, isFromPower, DynamicVars.Damage.BaseValue);
    }

    public override async Task OnCompileAsync(PlayerChoiceContext choiceContext, Player player, FunctionCard function)
    {
        if (!player.Creature.IsAlive || CombatManager.Instance.IsOverOrEnding)
            return;

        await PowerCmd.Apply<DexterityPower>(
            choiceContext,
            player.Creature,
            DynamicVars[nameof(DexterityPower)].BaseValue,
            player.Creature,
            null);
    }

    protected override void OnUpgrade()
    {
        DynamicVars[nameof(DexterityPower)].UpgradeValueBy(1m);
    }
}

/// <summary>
/// Get Latest (Uncommon, 1 -> 0 cost, Exhaust):
/// Add a random card with Encode to your Hand. It costs 0 until played.
/// </summary>
public sealed class GetLatest() : BronzeCard(1, CardType.Skill, CardRarity.Uncommon, TargetType.Self)
{
    public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Exhaust];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        EncodeHoverTip
    ];

    public override async Task ExecuteEffectAsync(
        PlayerChoiceContext choiceContext,
        Player owner,
        Creature? target,
        CardPlay? cardPlay,
        CardModel? sourceCard,
        bool isFromPower)
    {
        if (!owner.Creature.IsAlive || CombatManager.Instance.IsOverOrEnding)
            return;

        var generated = AutomatonMechanics.CreateRandomEncodableCard(owner);
        if (!generated.EnergyCost.CostsX)
            generated.EnergyCost.SetUntilPlayed(0);

        await AutomatonMechanics.AddGeneratedCardToHandOrDiscardAsync(generated, owner);
    }

    protected override void OnUpgrade()
    {
        EnergyCost.UpgradeBy(-1);
    }
}

/// <summary>
/// Infinite Beams (Uncommon, 1 cost, Power):
/// At the start of each turn, add a Minor Beam (Minor Beam+ when upgraded) to your Hand.
/// </summary>
public sealed class InfiniteBeams() : BronzeCard(1, CardType.Power, CardRarity.Uncommon, TargetType.Self)
{
    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromCard<MinorBeam>(upgrade: IsUpgraded)
    ];

    public override async Task ExecuteEffectAsync(
        PlayerChoiceContext choiceContext,
        Player owner,
        Creature? target,
        CardPlay? cardPlay,
        CardModel? sourceCard,
        bool isFromPower)
    {
        if (!owner.Creature.IsAlive || CombatManager.Instance.IsOverOrEnding)
            return;

        if (IsUpgraded)
        {
            await PowerCmd.Apply<InfiniteBeamsPlusPower>(
                choiceContext,
                owner.Creature,
                1m,
                owner.Creature,
                isFromPower ? null : sourceCard);
        }
        else
        {
            await PowerCmd.Apply<InfiniteBeamsPower>(
                choiceContext,
                owner.Creature,
                1m,
                owner.Creature,
                isFromPower ? null : sourceCard);
        }
    }
}

/// <summary>
/// Infinite Loop (Uncommon, 1 cost, Encodes):
/// Deal 6 damage. Compile - Add a copy of this to your Hand and increase its damage by 2 (4).
/// </summary>
public sealed class InfiniteLoop() : BronzeCard(1, CardType.Attack, CardRarity.Uncommon, TargetType.AnyEnemy)
{
    public override bool Encodes => true;
    public override string FunctionAdjective => "infinite";
    public override string FunctionNoun => "Loop";

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new DamageVar(6m, ValueProp.Move),
        new IntVar("Bonus", 2m)
    ];

    protected override IEnumerable<string> ExtraFineTunableVarNames => ["Bonus"];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        EncodeHoverTip,
        CompileHoverTip,
        FunctionHoverTip
    ];

    public override string GetFunctionEffectSummary(Player? owner, Creature? target) =>
        $"Deal [blue]{DynamicVars.Damage.IntValue}[/blue] damage.";

    public override async Task ExecuteEffectAsync(
        PlayerChoiceContext choiceContext,
        Player owner,
        Creature? target,
        CardPlay? cardPlay,
        CardModel? sourceCard,
        bool isFromPower)
    {
        await DealDamageAsync(choiceContext, owner, target, cardPlay, sourceCard, isFromPower, DynamicVars.Damage.BaseValue);
    }

    public override async Task OnCompileAsync(PlayerChoiceContext choiceContext, Player player, FunctionCard function)
    {
        if (!player.Creature.IsAlive || CombatManager.Instance.IsOverOrEnding)
            return;

        var copy = (InfiniteLoop)CreateClone();
        copy.DynamicVars.Damage.BaseValue += DynamicVars["Bonus"].IntValue;
        await AutomatonMechanics.AddGeneratedCardToHandOrDiscardAsync(copy, player);
    }

    protected override void OnUpgrade()
    {
        DynamicVars["Bonus"].UpgradeValueBy(2m);
    }
}

/// <summary>
/// Iterate (Uncommon, 1 cost, Encodes): Deal 2 damage 3 (4) times.
/// </summary>
public sealed class Iterate() : BronzeCard(1, CardType.Attack, CardRarity.Uncommon, TargetType.AnyEnemy)
{
    public override bool Encodes => true;
    public override string FunctionAdjective => "parsed";
    public override string FunctionNoun => "Iterate";

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new DamageVar(2m, ValueProp.Move),
        new IntVar("Hits", 3m)
    ];

    protected override IEnumerable<string> ExtraFineTunableVarNames => ["Hits"];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        EncodeHoverTip,
        FunctionHoverTip
    ];

    public override string GetFunctionEffectSummary(Player? owner, Creature? target) =>
        $"Deal [blue]{DynamicVars.Damage.IntValue}[/blue] damage [blue]{DynamicVars["Hits"].IntValue}[/blue] times.";

    public override async Task ExecuteEffectAsync(
        PlayerChoiceContext choiceContext,
        Player owner,
        Creature? target,
        CardPlay? cardPlay,
        CardModel? sourceCard,
        bool isFromPower)
    {
        await DealDamageAsync(
            choiceContext,
            owner,
            target,
            cardPlay,
            sourceCard,
            isFromPower,
            DynamicVars.Damage.BaseValue,
            DynamicVars["Hits"].IntValue);
    }

    protected override void OnUpgrade()
    {
        DynamicVars["Hits"].UpgradeValueBy(1m);
    }
}

/// <summary>
/// It's a Feature (ItsAFeature, Uncommon, 1 cost, Power):
/// Whenever you draw or Exhaust a Status card, gain 3 (4) Block.
/// </summary>
public sealed class ItsAFeature() : BronzeCard(1, CardType.Power, CardRarity.Uncommon, TargetType.Self)
{
    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new PowerVar<FeaturePower>(3m)
    ];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromPower<FeaturePower>(),
        HoverTipFactory.Static(StaticHoverTip.Block),
        HoverTipFactory.FromKeyword(CardKeyword.Exhaust)
    ];

    public override async Task ExecuteEffectAsync(
        PlayerChoiceContext choiceContext,
        Player owner,
        Creature? target,
        CardPlay? cardPlay,
        CardModel? sourceCard,
        bool isFromPower)
    {
        if (!owner.Creature.IsAlive || CombatManager.Instance.IsOverOrEnding)
            return;

        await PowerCmd.Apply<FeaturePower>(
            choiceContext,
            owner.Creature,
            DynamicVars[nameof(FeaturePower)].BaseValue,
            owner.Creature,
            isFromPower ? null : sourceCard);
    }

    protected override void OnUpgrade()
    {
        DynamicVars[nameof(FeaturePower)].UpgradeValueBy(1m);
    }
}

/// <summary>
/// Max Output (Uncommon, 1 -> 0 cost, Power):
/// Draw 3 cards. At the start of each turn, draw 1 additional card and Insert 1 Dazed.
/// </summary>
public sealed class MaxOutput() : BronzeCard(1, CardType.Power, CardRarity.Uncommon, TargetType.Self)
{
    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new CardsVar(3)
    ];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        InsertHoverTip,
        HoverTipFactory.FromCard<Dazed>(),
        HoverTipFactory.FromPower<MaxOutputPower>()
    ];

    public override async Task ExecuteEffectAsync(
        PlayerChoiceContext choiceContext,
        Player owner,
        Creature? target,
        CardPlay? cardPlay,
        CardModel? sourceCard,
        bool isFromPower)
    {
        if (!owner.Creature.IsAlive || CombatManager.Instance.IsOverOrEnding)
            return;

        await CardPileCmd.Draw(choiceContext, DynamicVars.Cards.BaseValue, owner);
        if (owner.Creature.IsAlive && !CombatManager.Instance.IsOverOrEnding)
        {
            await PowerCmd.Apply<MaxOutputPower>(
                choiceContext,
                owner.Creature,
                1m,
                owner.Creature,
                isFromPower ? null : sourceCard);
        }
    }

    protected override void OnUpgrade()
    {
        EnergyCost.UpgradeBy(-1);
    }
}

/// <summary>
/// Null Pointer (Uncommon, 1 cost, Encodes, Compile Error):
/// Gain 12 (15) Block. Deal 12 (15) damage. Compile Error - Function is Unplayable.
/// </summary>
public sealed class NullPointer() : BronzeCard(1, CardType.Attack, CardRarity.Uncommon, TargetType.AnyEnemy)
{
    public override bool Encodes => true;
    public override bool IsCompileError => true;
    public override bool GainsBlock => true;
    public override string FunctionAdjective => "null";
    public override string FunctionNoun => "Pointer";

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new BlockVar(12m, ValueProp.Move),
        new DamageVar(12m, ValueProp.Move)
    ];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        EncodeHoverTip,
        CompileHoverTip,
        FunctionHoverTip,
        HoverTipFactory.FromKeyword(CardKeyword.Unplayable)
    ];

    public override string GetFunctionEffectSummary(Player? owner, Creature? target) =>
        $"Gain [blue]{DynamicVars.Block.IntValue}[/blue] [gold]Block[/gold]. Deal [blue]{DynamicVars.Damage.IntValue}[/blue] damage.";

    public override async Task ExecuteEffectAsync(
        PlayerChoiceContext choiceContext,
        Player owner,
        Creature? target,
        CardPlay? cardPlay,
        CardModel? sourceCard,
        bool isFromPower)
    {
        await GainBlockAsync(owner, cardPlay, isFromPower, DynamicVars.Block.BaseValue);
        if (owner.Creature.IsAlive && !CombatManager.Instance.IsOverOrEnding)
            await DealDamageAsync(choiceContext, owner, target, cardPlay, sourceCard, isFromPower, DynamicVars.Damage.BaseValue);
    }

    public override Task OnCompileAsync(PlayerChoiceContext choiceContext, Player player, FunctionCard function)
    {
        function.AddKeyword(CardKeyword.Unplayable);
        return Task.CompletedTask;
    }

    protected override void OnUpgrade()
    {
        DynamicVars.Block.UpgradeValueBy(3m);
        DynamicVars.Damage.UpgradeValueBy(3m);
    }
}

/// <summary>
/// Optimize (Uncommon, 0 cost, Power):
/// Upgrade the next 3 (5) Upgradable cards you Encode.
/// </summary>
public sealed class Optimize() : BronzeCard(0, CardType.Power, CardRarity.Uncommon, TargetType.Self)
{
    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new PowerVar<OptimizePower>(3m)
    ];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        EncodeHoverTip,
        HoverTipFactory.FromPower<OptimizePower>()
    ];

    public override async Task ExecuteEffectAsync(
        PlayerChoiceContext choiceContext,
        Player owner,
        Creature? target,
        CardPlay? cardPlay,
        CardModel? sourceCard,
        bool isFromPower)
    {
        if (!owner.Creature.IsAlive || CombatManager.Instance.IsOverOrEnding)
            return;

        await PowerCmd.Apply<OptimizePower>(
            choiceContext,
            owner.Creature,
            DynamicVars[nameof(OptimizePower)].BaseValue,
            owner.Creature,
            isFromPower ? null : sourceCard);
    }

    protected override void OnUpgrade()
    {
        DynamicVars[nameof(OptimizePower)].UpgradeValueBy(2m);
    }
}

/// <summary>
/// Copy Paste (Overload, Uncommon, 1 cost, Exhaust; upgraded removes Exhaust):
/// Play a copy of each Encoded card. They do not Encode.
/// </summary>
public sealed class Overload() : BronzeCard(1, CardType.Skill, CardRarity.Uncommon, TargetType.Self)
{
    public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Exhaust];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        EncodeHoverTip
    ];

    public override async Task ExecuteEffectAsync(
        PlayerChoiceContext choiceContext,
        Player owner,
        Creature? target,
        CardPlay? cardPlay,
        CardModel? sourceCard,
        bool isFromPower)
    {
        if (!owner.Creature.IsAlive || CombatManager.Instance.IsOverOrEnding)
            return;

        var encodedCopies = AutomatonMechanics.GetEncodedCards(owner)
            .Select(c => (BronzeCard)c.CreateClone())
            .ToList();

        foreach (var copy in encodedCopies)
        {
            if (!owner.Creature.IsAlive || CombatManager.Instance.IsOverOrEnding)
                break;

            await copy.ExecuteEffectAsync(choiceContext, owner, target: null, cardPlay: cardPlay, sourceCard: copy, isFromPower: false);
        }
    }

    protected override void OnUpgrade()
    {
        RemoveKeyword(CardKeyword.Exhaust);
    }
}

/// <summary>
/// Philosophize (Uncommon, 1 cost, Encodes, Compile Error):
/// Gain 1 Strength. Compile Error - ALL enemies gain 2 (1) Strength.
/// </summary>
public sealed class Philosophize() : BronzeCard(1, CardType.Skill, CardRarity.Uncommon, TargetType.Self)
{
    public override bool Encodes => true;
    public override bool IsCompileError => true;
    public override string FunctionAdjective => "smart";
    public override string FunctionNoun => "Idea";

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new PowerVar<StrengthPower>(1m),
        new IntVar("EnemyStrength", 2m)
    ];

    protected override IEnumerable<string> ExtraFineTunableVarNames => [nameof(StrengthPower)];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        EncodeHoverTip,
        CompileHoverTip,
        FunctionHoverTip,
        HoverTipFactory.FromPower<StrengthPower>()
    ];

    public override string GetFunctionEffectSummary(Player? owner, Creature? target) =>
        $"Gain [blue]{DynamicVars[nameof(StrengthPower)].IntValue}[/blue] [gold]Strength[/gold].";

    public override async Task ExecuteEffectAsync(
        PlayerChoiceContext choiceContext,
        Player owner,
        Creature? target,
        CardPlay? cardPlay,
        CardModel? sourceCard,
        bool isFromPower)
    {
        if (!owner.Creature.IsAlive || CombatManager.Instance.IsOverOrEnding)
            return;

        await PowerCmd.Apply<StrengthPower>(
            choiceContext,
            owner.Creature,
            DynamicVars[nameof(StrengthPower)].BaseValue,
            owner.Creature,
            isFromPower ? null : sourceCard);
    }

    public override async Task OnCompileAsync(PlayerChoiceContext choiceContext, Player player, FunctionCard function)
    {
        if (player.Creature.CombatState is not { } combatState || CombatManager.Instance.IsOverOrEnding)
            return;

        int enemyStr = DynamicVars["EnemyStrength"].IntValue;
        if (enemyStr <= 0)
            return;

        foreach (var enemy in combatState.HittableEnemies.Where(e => e.IsAlive).ToList())
        {
            if (CombatManager.Instance.IsOverOrEnding)
                break;
            await PowerCmd.Apply<StrengthPower>(choiceContext, enemy, enemyStr, player.Creature, null);
        }
    }

    protected override void OnUpgrade()
    {
        DynamicVars["EnemyStrength"].UpgradeValueBy(-1m);
    }
}

/// <summary>
/// Recursive Strike (Uncommon, 2 cost, Strike):
/// Deal 6 (9) damage 2 times. Encode 2 copies of Strike (Strike+ when upgraded).
/// </summary>
public sealed class RecursiveStrike() : BronzeCard(2, CardType.Attack, CardRarity.Uncommon, TargetType.AnyEnemy)
{
    protected override HashSet<CardTag> CanonicalTags => [CardTag.Strike];

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new DamageVar(6m, ValueProp.Move),
        new IntVar("Count", 2m)
    ];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        EncodeHoverTip,
        FunctionHoverTip,
        HoverTipFactory.FromCard<BronzeStrike>(upgrade: IsUpgraded)
    ];

    public override async Task ExecuteEffectAsync(
        PlayerChoiceContext choiceContext,
        Player owner,
        Creature? target,
        CardPlay? cardPlay,
        CardModel? sourceCard,
        bool isFromPower)
    {
        if (owner.Creature.CombatState is not { } combatState)
            return;

        int count = DynamicVars["Count"].IntValue;
        await DealDamageAsync(choiceContext, owner, target, cardPlay, sourceCard, isFromPower, DynamicVars.Damage.BaseValue, count);

        for (int i = 0; i < count; i++)
        {
            if (!owner.Creature.IsAlive || CombatManager.Instance.IsOverOrEnding)
                break;

            var strike = (BronzeStrike)combatState.CreateCard<BronzeStrike>(owner);
            if (IsUpgraded)
                CardCmd.Upgrade(strike);
            await AutomatonMechanics.EncodeCardAsync(choiceContext, owner, strike);
        }
    }

    protected override void OnUpgrade()
    {
        DynamicVars.Damage.UpgradeValueBy(3m);
    }
}

/// <summary>
/// Refactor (Uncommon, 1 cost):
/// Scry 4. Exhaust all Status cards discarded. Gain 4 (6) Block for each Status card exhausted.
/// </summary>
public sealed class Refactor() : BronzeCard(1, CardType.Skill, CardRarity.Uncommon, TargetType.Self)
{
    public override bool GainsBlock => true;

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new IntVar("Scry", 4m),
        new BlockVar(4m, ValueProp.Move)
    ];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromKeyword(CardKeyword.Exhaust),
        HoverTipFactory.Static(StaticHoverTip.Block)
    ];

    public override async Task ExecuteEffectAsync(
        PlayerChoiceContext choiceContext,
        Player owner,
        Creature? target,
        CardPlay? cardPlay,
        CardModel? sourceCard,
        bool isFromPower)
    {
        if (!owner.Creature.IsAlive || CombatManager.Instance.IsOverOrEnding)
            return;

        var discarded = await AutomatonMechanics.ScryAsync(
            choiceContext,
            owner,
            DynamicVars["Scry"].IntValue,
            SelectionScreenPrompt);

        foreach (var card in discarded)
        {
            if (!owner.Creature.IsAlive || CombatManager.Instance.IsOverOrEnding)
                break;

            if (card.Type == CardType.Status && card.Pile?.Type != PileType.Exhaust)
            {
                await GainBlockAsync(owner, cardPlay, isFromPower, DynamicVars.Block.BaseValue);
                if (owner.Creature.IsAlive && !CombatManager.Instance.IsOverOrEnding)
                    await CardCmd.Exhaust(choiceContext, card, causedByEthereal: false);
            }
        }
    }

    protected override void OnUpgrade()
    {
        DynamicVars.Block.UpgradeValueBy(2m);
    }
}

/// <summary>
/// Repair (Uncommon, 1 cost, Encodes, Healing - non-generatable in combat):
/// Gain 4 Block. Compile - Heal 7 (10) HP.
/// </summary>
public sealed class Repair() : BronzeCard(1, CardType.Skill, CardRarity.Uncommon, TargetType.Self)
{
    public override bool Encodes => true;
    public override bool GainsBlock => true;
    public override bool CanBeGeneratedInCombat => false;
    public override string FunctionAdjective => "tinkers";
    public override string FunctionNoun => "Wrench";

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new BlockVar(4m, ValueProp.Move),
        new HealVar(7m)
    ];

    protected override IEnumerable<string> ExtraFineTunableVarNames => ["Heal"];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        EncodeHoverTip,
        CompileHoverTip,
        FunctionHoverTip
    ];

    public override string GetFunctionEffectSummary(Player? owner, Creature? target) =>
        $"Gain [blue]{DynamicVars.Block.IntValue}[/blue] [gold]Block[/gold].";

    public override async Task ExecuteEffectAsync(
        PlayerChoiceContext choiceContext,
        Player owner,
        Creature? target,
        CardPlay? cardPlay,
        CardModel? sourceCard,
        bool isFromPower)
    {
        await GainBlockAsync(owner, cardPlay, isFromPower, DynamicVars.Block.BaseValue);
    }

    public override async Task OnCompileAsync(PlayerChoiceContext choiceContext, Player player, FunctionCard function)
    {
        if (!player.Creature.IsAlive || CombatManager.Instance.IsOverOrEnding)
            return;

        await CreatureCmd.Heal(player.Creature, DynamicVars.Heal.BaseValue);
    }

    protected override void OnUpgrade()
    {
        DynamicVars.Heal.UpgradeValueBy(3m);
    }
}

/// <summary>
/// Repulsor (Uncommon, 2 -> 1 cost, Power):
/// When you draw the first Status or Curse card each turn, Exhaust it and draw a card.
/// Reuses Guardian's ExhaustStatusesPower (exact DownfallSTS cross-character reuse).
/// </summary>
public sealed class Repulsor() : BronzeCard(2, CardType.Power, CardRarity.Uncommon, TargetType.Self)
{
    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new PowerVar<ExhaustStatusesPower>(1m)
    ];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromKeyword(CardKeyword.Exhaust),
        HoverTipFactory.FromPower<ExhaustStatusesPower>()
    ];

    public override async Task ExecuteEffectAsync(
        PlayerChoiceContext choiceContext,
        Player owner,
        Creature? target,
        CardPlay? cardPlay,
        CardModel? sourceCard,
        bool isFromPower)
    {
        if (!owner.Creature.IsAlive || CombatManager.Instance.IsOverOrEnding)
            return;

        await PowerCmd.Apply<ExhaustStatusesPower>(
            choiceContext,
            owner.Creature,
            DynamicVars[nameof(ExhaustStatusesPower)].BaseValue,
            owner.Creature,
            isFromPower ? null : sourceCard);
    }

    protected override void OnUpgrade()
    {
        EnergyCost.UpgradeBy(-1);
    }
}

/// <summary>
/// Separator (Uncommon, 1 cost, Encodes):
/// Deal 6 (8) damage. When Encoded in the middle (slot 1), increase its damage by 6 (8).
/// </summary>
public sealed class Separator() : BronzeCard(1, CardType.Attack, CardRarity.Uncommon, TargetType.AnyEnemy)
{
    public override bool Encodes => true;
    public override string FunctionAdjective => "split";
    public override string FunctionNoun => "Child";

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new DamageVar(6m, ValueProp.Move),
        new IntVar("Bonus", 6m)
    ];

    protected override IEnumerable<string> ExtraFineTunableVarNames => ["Bonus"];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        EncodeHoverTip,
        FunctionHoverTip
    ];

    public override string GetFunctionEffectSummary(Player? owner, Creature? target) =>
        $"Deal [blue]{DynamicVars.Damage.IntValue}[/blue] damage.";

    public override async Task ExecuteEffectAsync(
        PlayerChoiceContext choiceContext,
        Player owner,
        Creature? target,
        CardPlay? cardPlay,
        CardModel? sourceCard,
        bool isFromPower)
    {
        await DealDamageAsync(choiceContext, owner, target, cardPlay, sourceCard, isFromPower, DynamicVars.Damage.BaseValue);
    }

    public override Task OnEncodedAsync(PlayerChoiceContext choiceContext, Player player, int slotIndex)
    {
        if (!IsFirstInSequence && !IsLastInSequence)
        {
            DynamicVars.Damage.BaseValue += DynamicVars["Bonus"].IntValue;
        }
        return Task.CompletedTask;
    }

    protected override void OnUpgrade()
    {
        DynamicVars.Damage.UpgradeValueBy(2m);
        DynamicVars["Bonus"].UpgradeValueBy(2m);
    }
}

/// <summary>
/// Blockchain (Shell, Uncommon, 1 cost, Encodes):
/// Gain 1 Blur. Upgraded: Compile - Gain 1 Blur.
/// </summary>
public sealed class Shell() : BronzeCard(1, CardType.Skill, CardRarity.Uncommon, TargetType.Self)
{
    public override bool Encodes => true;
    public override string FunctionAdjective => "block";
    public override string FunctionNoun => "Chain";

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new PowerVar<BlurPower>(1m)
    ];

    protected override IEnumerable<string> ExtraFineTunableVarNames => [nameof(BlurPower)];

    protected override IEnumerable<IHoverTip> ExtraHoverTips => IsUpgraded
        ? [EncodeHoverTip, CompileHoverTip, FunctionHoverTip, HoverTipFactory.FromPower<BlurPower>()]
        : [EncodeHoverTip, FunctionHoverTip, HoverTipFactory.FromPower<BlurPower>()];

    public override string GetFunctionEffectSummary(Player? owner, Creature? target) =>
        $"Gain [blue]{DynamicVars[nameof(BlurPower)].IntValue}[/blue] [gold]Blur[/gold].";

    public override async Task ExecuteEffectAsync(
        PlayerChoiceContext choiceContext,
        Player owner,
        Creature? target,
        CardPlay? cardPlay,
        CardModel? sourceCard,
        bool isFromPower)
    {
        if (!owner.Creature.IsAlive || CombatManager.Instance.IsOverOrEnding)
            return;

        await PowerCmd.Apply<BlurPower>(
            choiceContext,
            owner.Creature,
            DynamicVars[nameof(BlurPower)].BaseValue,
            owner.Creature,
            isFromPower ? null : sourceCard);
    }

    public override async Task OnCompileAsync(PlayerChoiceContext choiceContext, Player player, FunctionCard function)
    {
        if (!IsUpgraded || !player.Creature.IsAlive || CombatManager.Instance.IsOverOrEnding)
            return;

        await PowerCmd.Apply<BlurPower>(
            choiceContext,
            player.Creature,
            DynamicVars[nameof(BlurPower)].BaseValue,
            player.Creature,
            null);
    }
}

/// <summary>
/// Terminator (Uncommon, 1 -> 0 cost, Encodes):
/// Compile - If this is the last card of the Function (slot 2), it gains 'Play this again'.
/// </summary>
public sealed class Terminator() : BronzeCard(1, CardType.Skill, CardRarity.Uncommon, TargetType.Self)
{
    public override bool Encodes => true;
    public override string FunctionAdjective => "sad";
    public override string FunctionNoun => "End";

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        EncodeHoverTip,
        CompileHoverTip,
        FunctionHoverTip
    ];

    public override Task OnCompileAsync(PlayerChoiceContext choiceContext, Player player, FunctionCard function)
    {
        if (IsLastInSequence)
            function.SetPlayTwice();
        return Task.CompletedTask;
    }

    protected override void OnUpgrade()
    {
        EnergyCost.UpgradeBy(-1);
    }
}

/// <summary>
/// Undervolt (Uncommon, 1 cost, Exhaust):
/// ALL enemies lose 2 (3) Strength. Add 2 Burns to your Hand.
/// </summary>
public sealed class Undervolt() : BronzeCard(1, CardType.Skill, CardRarity.Uncommon, TargetType.AllEnemies)
{
    public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Exhaust];

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new PowerVar<StrengthPower>(2m),
        new IntVar("Burns", 2m)
    ];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromPower<StrengthPower>(),
        HoverTipFactory.FromCard<Burn>()
    ];

    public override async Task ExecuteEffectAsync(
        PlayerChoiceContext choiceContext,
        Player owner,
        Creature? target,
        CardPlay? cardPlay,
        CardModel? sourceCard,
        bool isFromPower)
    {
        if (owner.Creature.CombatState is not { } combatState
            || !owner.Creature.IsAlive
            || CombatManager.Instance.IsOverOrEnding)
        {
            return;
        }

        decimal strLoss = DynamicVars[nameof(StrengthPower)].BaseValue;
        foreach (var enemy in combatState.HittableEnemies.Where(e => e.IsAlive).ToList())
        {
            if (CombatManager.Instance.IsOverOrEnding)
                return;
            await PowerCmd.Apply<StrengthPower>(
                choiceContext,
                enemy,
                -strLoss,
                owner.Creature,
                isFromPower ? null : sourceCard);
        }

        int burnCount = DynamicVars["Burns"].IntValue;
        for (int i = 0; i < burnCount; i++)
        {
            if (!owner.Creature.IsAlive || CombatManager.Instance.IsOverOrEnding)
                break;
            var burn = combatState.CreateCard<Burn>(owner);
            await AutomatonMechanics.AddGeneratedCardToHandOrDiscardAsync(burn, owner);
        }
    }

    protected override void OnUpgrade()
    {
        DynamicVars[nameof(StrengthPower)].UpgradeValueBy(1m);
    }
}
