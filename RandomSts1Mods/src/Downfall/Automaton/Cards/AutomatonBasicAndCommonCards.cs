using Downfall.Automaton.Powers;
using MegaCrit.Sts2.Core.Hooks;
using MegaCrit.Sts2.Core.Models.Cards;

namespace Downfall.Automaton.Cards;

/// <summary>
/// Bit Shift (Common, 0 cost, Exhaust; upgraded gains Retain):
/// Choose an Encoded card to return to your Hand. It gains Retain.
/// </summary>
public sealed class BitShift() : BronzeCard(0, CardType.Skill, CardRarity.Common, TargetType.Self)
{
    public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Exhaust];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        EncodeHoverTip,
        HoverTipFactory.FromKeyword(CardKeyword.Retain)
    ];

    protected override bool IsPlayable =>
        !IsMutable || Owner is null || !AutomatonMechanics.IsSequenceEmpty(Owner);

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

        var orbs = AutomatonMechanics.GetEncodedOrbs(owner);
        var encodedCards = orbs
            .Where(o => o.EncodedCard is not null)
            .Select(o => (CardModel)o.EncodedCard!)
            .ToList();
        if (encodedCards.Count == 0)
            return;

        CardModel? chosen;
        if (encodedCards.Count == 1)
        {
            chosen = encodedCards[0];
        }
        else
        {
            var prefs = new CardSelectorPrefs(SelectionScreenPrompt, 1);
            chosen = (await CardSelectCmd.FromSimpleGrid(choiceContext, encodedCards, owner, prefs)).FirstOrDefault();
        }

        if (chosen is not BronzeCard chosenBronze || !owner.Creature.IsAlive || CombatManager.Instance.IsOverOrEnding)
            return;

        var orb = AutomatonMechanics.GetEncodedOrbs(owner).FirstOrDefault(o => ReferenceEquals(o.EncodedCard, chosenBronze));
        if (orb is null)
            return;

        AutomatonMechanics.RemoveEncodedOrb(owner, orb);
        chosenBronze.SequenceSlotIndex = -1;
        chosenBronze.AddKeyword(CardKeyword.Retain);

        var hand = PileType.Hand.GetPile(owner);
        var dest = hand.Cards.Count < CardPile.MaxCardsInHand ? PileType.Hand : PileType.Discard;
        await CardPileCmd.Add(chosenBronze, dest);
    }

    protected override void OnUpgrade()
    {
        AddKeyword(CardKeyword.Retain);
    }
}

/// <summary>
/// Branch (Common, 1 cost, Exhaust):
/// Deal 7 (9) damage or gain 6 (8) Block. The option not chosen is Encoded.
/// </summary>
public sealed class Branch() : BronzeCard(1, CardType.Attack, CardRarity.Common, TargetType.AnyEnemy)
{
    public override bool GainsBlock => true;
    public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Exhaust];

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new DamageVar(7m, ValueProp.Move),
        new BlockVar(6m, ValueProp.Move)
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
        if (owner.Creature.CombatState is not { } combatState
            || !owner.Creature.IsAlive
            || CombatManager.Instance.IsOverOrEnding)
        {
            return;
        }

        var hitChoice = (BranchHit)combatState.CreateCard<BranchHit>(owner);
        var blockChoice = (BranchBlock)combatState.CreateCard<BranchBlock>(owner);
        if (IsUpgraded)
        {
            CardCmd.Upgrade(hitChoice);
            CardCmd.Upgrade(blockChoice);
        }

        var chosen = await CardSelectCmd.FromChooseACardScreen(choiceContext, [hitChoice, blockChoice], owner, canSkip: false);
        if (!owner.Creature.IsAlive || CombatManager.Instance.IsOverOrEnding)
            return;

        if (chosen is BranchBlock)
        {
            await GainBlockAsync(owner, cardPlay, isFromPower, DynamicVars.Block.BaseValue);
            if (owner.Creature.IsAlive && !CombatManager.Instance.IsOverOrEnding)
                await AutomatonMechanics.EncodeCardAsync(choiceContext, owner, hitChoice);
        }
        else
        {
            await DealDamageAsync(choiceContext, owner, target, cardPlay, sourceCard, isFromPower, DynamicVars.Damage.BaseValue);
            if (owner.Creature.IsAlive && !CombatManager.Instance.IsOverOrEnding)
                await AutomatonMechanics.EncodeCardAsync(choiceContext, owner, blockChoice);
        }
    }

    protected override void OnUpgrade()
    {
        DynamicVars.Damage.UpgradeValueBy(2m);
        DynamicVars.Block.UpgradeValueBy(2m);
    }
}

public sealed class BranchHit() : BronzeTokenCard(1, CardType.Attack, CardRarity.Token, TargetType.AnyEnemy)
{
    public override bool Encodes => true;
    public override string FunctionAdjective => "forked";
    public override string FunctionNoun => "Branch";

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new DamageVar(7m, ValueProp.Move)
    ];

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

    protected override void OnUpgrade()
    {
        DynamicVars.Damage.UpgradeValueBy(2m);
    }
}

public sealed class BranchBlock() : BronzeTokenCard(1, CardType.Skill, CardRarity.Token, TargetType.Self)
{
    public override bool Encodes => true;
    public override bool GainsBlock => true;
    public override string FunctionAdjective => "forked";
    public override string FunctionNoun => "Branch";

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new BlockVar(6m, ValueProp.Move)
    ];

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

    protected override void OnUpgrade()
    {
        DynamicVars.Block.UpgradeValueBy(2m);
    }
}

public sealed class BronzeDefend() : BronzeCard(1, CardType.Skill, CardRarity.Basic, TargetType.Self)
{
    public override string FunctionAdjective => "basic";
    public override string FunctionNoun => "Defend";
    public override bool GainsBlock => true;

    protected override HashSet<CardTag> CanonicalTags => [CardTag.Defend];

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new BlockVar(5m, ValueProp.Move)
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

    protected override void OnUpgrade()
    {
        DynamicVars.Block.UpgradeValueBy(3m);
    }
}

/// <summary>
/// Sticky Shield (BronzeShield, Common, 1 cost, Retain):
/// Gain 11 (14) Block. Insert 1 Slimed.
/// </summary>
public sealed class BronzeShield() : BronzeCard(1, CardType.Skill, CardRarity.Common, TargetType.Self)
{
    public override bool GainsBlock => true;
    public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Retain];

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new BlockVar(11m, ValueProp.Move)
    ];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        InsertHoverTip,
        HoverTipFactory.FromCard<Slimed>()
    ];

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
            await AutomatonMechanics.InsertCardIntoDrawPileAsync<Slimed>(owner, 1);
    }

    protected override void OnUpgrade()
    {
        DynamicVars.Block.UpgradeValueBy(3m);
    }
}

public sealed class BronzeStrike() : BronzeCard(1, CardType.Attack, CardRarity.Basic, TargetType.AnyEnemy)
{
    public override string FunctionAdjective => "simple";
    public override string FunctionNoun => "Strike";

    protected override HashSet<CardTag> CanonicalTags => [CardTag.Strike];

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new DamageVar(6m, ValueProp.Move)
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

    protected override void OnUpgrade()
    {
        DynamicVars.Damage.UpgradeValueBy(3m);
    }
}

/// <summary>
/// Turbo (BronzeTurbo, Common, 0 cost):
/// Gain 2 (3) Energy. Add a Void into your Discard Pile.
/// </summary>
public sealed class BronzeTurbo() : BronzeCard(0, CardType.Skill, CardRarity.Common, TargetType.Self)
{
    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new EnergyVar(2)
    ];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromCard<MegaCrit.Sts2.Core.Models.Cards.Void>()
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

        await PlayerCmd.GainEnergy(DynamicVars.Energy.BaseValue, owner);
        if (owner.Creature.IsAlive && !CombatManager.Instance.IsOverOrEnding)
        {
            var voidCard = combatState.CreateCard<MegaCrit.Sts2.Core.Models.Cards.Void>(owner);
            await CardPileCmd.AddGeneratedCardToCombat(voidCard, PileType.Discard, owner);
        }
    }

    protected override void OnUpgrade()
    {
        DynamicVars.Energy.UpgradeValueBy(1m);
    }
}

/// <summary>
/// Wild Strike (BronzeWildStrike, Common, 1 cost, Strike):
/// Deal 12 (17) damage. Insert a Wound.
/// </summary>
public sealed class BronzeWildStrike() : BronzeCard(1, CardType.Attack, CardRarity.Common, TargetType.AnyEnemy)
{
    protected override HashSet<CardTag> CanonicalTags => [CardTag.Strike];

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new DamageVar(12m, ValueProp.Move)
    ];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        InsertHoverTip,
        HoverTipFactory.FromCard<Wound>()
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
            await AutomatonMechanics.InsertCardIntoDrawPileAsync<Wound>(owner, 1);
    }

    protected override void OnUpgrade()
    {
        DynamicVars.Damage.UpgradeValueBy(5m);
    }
}

/// <summary>
/// Bug Barrage (Common, 1 cost):
/// Add 2 Wounds to your Hand. Cycle each Status card in your Hand, dealing 5 (7) damage for each.
/// </summary>
public sealed class BugBarrage() : BronzeCard(1, CardType.Attack, CardRarity.Common, TargetType.AnyEnemy)
{
    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new DamageVar(5m, ValueProp.Move),
        new IntVar("Wounds", 2m)
    ];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        CycleHoverTip,
        HoverTipFactory.FromCard<Wound>()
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

        int woundCount = DynamicVars["Wounds"].IntValue;
        var hand = PileType.Hand.GetPile(owner);
        for (int i = 0; i < woundCount; i++)
        {
            if (!owner.Creature.IsAlive || CombatManager.Instance.IsOverOrEnding)
                return;
            var wound = combatState.CreateCard<Wound>(owner);
            await AutomatonMechanics.AddGeneratedCardToHandOrDiscardAsync(wound, owner);
        }

        var statusesInHand = hand.Cards.Where(c => c.Type == CardType.Status).ToList();
        int cycled = 0;
        foreach (var status in statusesInHand)
        {
            if (!owner.Creature.IsAlive || CombatManager.Instance.IsOverOrEnding)
                return;

            if (status.Pile?.Type == PileType.Hand)
            {
                await CardCmd.Discard(choiceContext, status);
                cycled++;
                if (target is { IsAlive: true })
                    await DealDamageAsync(choiceContext, owner, target, cardPlay, sourceCard, isFromPower, DynamicVars.Damage.BaseValue);
            }
        }

        if (cycled > 0 && owner.Creature.IsAlive && !CombatManager.Instance.IsOverOrEnding)
        {
            await CardPileCmd.Draw(choiceContext, cycled, owner);
        }
    }

    protected override void OnUpgrade()
    {
        DynamicVars.Damage.UpgradeValueBy(2m);
    }
}

/// <summary>
/// Buggy Mess (Common, 1 -> 0 cost, Encodes):
/// Insert a Dazed. Gain 1 Energy.
/// </summary>
public sealed class BuggyMess() : BronzeCard(1, CardType.Skill, CardRarity.Common, TargetType.Self)
{
    public override bool Encodes => true;
    public override string FunctionAdjective => "buggy";
    public override string FunctionNoun => "Mess";

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new EnergyVar(1)
    ];

    protected override IEnumerable<string> ExtraFineTunableVarNames => ["Energy"];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        EncodeHoverTip,
        InsertHoverTip,
        FunctionHoverTip,
        HoverTipFactory.FromCard<Dazed>()
    ];

    public override string GetFunctionEffectSummary(Player? owner, Creature? target) =>
        $"[gold]Insert[/gold] a [gold]Dazed[/gold]. Gain [blue]{DynamicVars.Energy.IntValue}[/blue] Energy.";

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

        await AutomatonMechanics.InsertCardIntoDrawPileAsync<Dazed>(owner, 1);
        if (owner.Creature.IsAlive && !CombatManager.Instance.IsOverOrEnding)
            await PlayerCmd.GainEnergy(DynamicVars.Energy.BaseValue, owner);
    }

    protected override void OnUpgrade()
    {
        EnergyCost.UpgradeBy(-1);
    }
}

/// <summary>
/// Cut Through (Common, 1 cost, Encodes):
/// Deal 5 (7) damage. Scry 2 (3). Compile - Draw 1 card.
/// </summary>
public sealed class CutThrough() : BronzeCard(1, CardType.Attack, CardRarity.Common, TargetType.AnyEnemy)
{
    public override bool Encodes => true;
    public override string FunctionAdjective => "cutting";
    public override string FunctionNoun => "Cut";

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new DamageVar(5m, ValueProp.Move),
        new IntVar("Scry", 2m),
        new IntVar("CompileDraw", 1m)
    ];

    protected override IEnumerable<string> ExtraFineTunableVarNames => ["Scry", "CompileDraw"];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        EncodeHoverTip,
        CompileHoverTip,
        FunctionHoverTip
    ];

    public override string GetFunctionEffectSummary(Player? owner, Creature? target) =>
        $"Deal [blue]{DynamicVars.Damage.IntValue}[/blue] damage. Scry [blue]{DynamicVars["Scry"].IntValue}[/blue].";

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
            await AutomatonMechanics.ScryAsync(choiceContext, owner, DynamicVars["Scry"].IntValue, SelectionScreenPrompt);
    }

    public override async Task OnCompileAsync(PlayerChoiceContext choiceContext, Player player, FunctionCard function)
    {
        if (!player.Creature.IsAlive || CombatManager.Instance.IsOverOrEnding)
            return;

        await CardPileCmd.Draw(choiceContext, DynamicVars["CompileDraw"].BaseValue, player);
    }

    protected override void OnUpgrade()
    {
        DynamicVars.Damage.UpgradeValueBy(2m);
        DynamicVars["Scry"].UpgradeValueBy(1m);
    }
}

/// <summary>
/// Delayed Guard (Common, 0 cost, Encodes):
/// Next turn, gain 7 (10) Block.
/// </summary>
public sealed class DelayedGuard() : BronzeCard(0, CardType.Skill, CardRarity.Common, TargetType.Self)
{
    public override bool Encodes => true;
    public override string FunctionAdjective => "delayed";
    public override string FunctionNoun => "Guard";

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new BlockVar(7m, ValueProp.Move)
    ];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        EncodeHoverTip,
        FunctionHoverTip,
        HoverTipFactory.Static(StaticHoverTip.Block)
    ];

    public override string GetFunctionEffectSummary(Player? owner, Creature? target) =>
        $"Next turn, gain [blue]{DynamicVars.Block.IntValue}[/blue] [gold]Block[/gold].";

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

        decimal blockAmount = isFromPower
            ? DynamicVars.Block.BaseValue
            : Hook.ModifyBlock(combatState, owner.Creature, DynamicVars.Block.BaseValue, ValueProp.Move, sourceCard, cardPlay, out _);

        decimal floored = Math.Floor(blockAmount);
        if (floored > 0m)
        {
            await PowerCmd.Apply<BlockNextTurnPower>(
                choiceContext,
                owner.Creature,
                floored,
                owner.Creature,
                isFromPower ? null : sourceCard);
        }
    }

    protected override void OnUpgrade()
    {
        DynamicVars.Block.UpgradeValueBy(3m);
    }
}

/// <summary>
/// Robo-Chop (DelayedSlice, Common, 1 cost):
/// Deal 9 (10) damage. Next turn, draw 1 (2) additional card(s).
/// </summary>
public sealed class DelayedSlice() : BronzeCard(1, CardType.Attack, CardRarity.Common, TargetType.AnyEnemy)
{
    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new DamageVar(9m, ValueProp.Move),
        new CardsVar(1)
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
            await PowerCmd.Apply<DrawCardsNextTurnPower>(
                choiceContext,
                owner.Creature,
                DynamicVars.Cards.BaseValue,
                owner.Creature,
                isFromPower ? null : sourceCard);
        }
    }

    protected override void OnUpgrade()
    {
        DynamicVars.Damage.UpgradeValueBy(1m);
        DynamicVars.Cards.UpgradeValueBy(1m);
    }
}

/// <summary>
/// Deprecate (Common, 0 cost, Encodes): Apply 1 (2) Weak.
/// </summary>
public sealed class Deprecate() : BronzeCard(0, CardType.Skill, CardRarity.Common, TargetType.AnyEnemy)
{
    public override bool Encodes => true;
    public override string FunctionAdjective => "old";
    public override string FunctionNoun => "Insult";

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new PowerVar<WeakPower>(1m)
    ];

    protected override IEnumerable<string> ExtraFineTunableVarNames => [nameof(WeakPower)];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        EncodeHoverTip,
        FunctionHoverTip,
        HoverTipFactory.FromPower<WeakPower>()
    ];

    public override string GetFunctionEffectSummary(Player? owner, Creature? target) =>
        $"Apply [blue]{DynamicVars[nameof(WeakPower)].IntValue}[/blue] [gold]Weak[/gold].";

    public override async Task ExecuteEffectAsync(
        PlayerChoiceContext choiceContext,
        Player owner,
        Creature? target,
        CardPlay? cardPlay,
        CardModel? sourceCard,
        bool isFromPower)
    {
        if (CombatManager.Instance.IsOverOrEnding)
            return;

        var resolved = ResolveTarget(owner, target);
        if (resolved is null)
            return;

        await PowerCmd.Apply<WeakPower>(
            choiceContext,
            resolved,
            DynamicVars[nameof(WeakPower)].BaseValue,
            owner.Creature,
            isFromPower ? null : sourceCard);
    }

    protected override void OnUpgrade()
    {
        DynamicVars[nameof(WeakPower)].UpgradeValueBy(1m);
    }
}

/// <summary>
/// Fine Tuning (Common, 0 cost, Exhaust; upgraded gains Retain):
/// Increase all numbers on Encoded cards by 1 except cost.
/// </summary>
public sealed class FineTuning() : BronzeCard(0, CardType.Skill, CardRarity.Common, TargetType.Self)
{
    public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Exhaust];

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new IntVar("Amount", 1m)
    ];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        EncodeHoverTip
    ];

    public override Task ExecuteEffectAsync(
        PlayerChoiceContext choiceContext,
        Player owner,
        Creature? target,
        CardPlay? cardPlay,
        CardModel? sourceCard,
        bool isFromPower)
    {
        if (!owner.Creature.IsAlive || CombatManager.Instance.IsOverOrEnding)
            return Task.CompletedTask;

        int amount = DynamicVars["Amount"].IntValue;
        foreach (var encoded in AutomatonMechanics.GetEncodedCards(owner))
        {
            encoded.ApplyFineTune(amount);
        }
        AutomatonMechanics.RefreshOrbVisuals(owner);
        return Task.CompletedTask;
    }

    protected override void OnUpgrade()
    {
        AddKeyword(CardKeyword.Retain);
    }
}

/// <summary>
/// Frontload (Common, 2 cost, Encodes):
/// Gain 8 (11) Block. Compile - Function gains Retain.
/// </summary>
public sealed class Frontload() : BronzeCard(2, CardType.Skill, CardRarity.Common, TargetType.Self)
{
    public override bool Encodes => true;
    public override bool GainsBlock => true;
    public override string FunctionAdjective => "sturdy";
    public override string FunctionNoun => "Wall";

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new BlockVar(8m, ValueProp.Move)
    ];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        EncodeHoverTip,
        CompileHoverTip,
        FunctionHoverTip,
        HoverTipFactory.FromKeyword(CardKeyword.Retain)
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

    public override Task OnCompileAsync(PlayerChoiceContext choiceContext, Player player, FunctionCard function)
    {
        function.AddKeyword(CardKeyword.Retain);
        return Task.CompletedTask;
    }

    protected override void OnUpgrade()
    {
        DynamicVars.Block.UpgradeValueBy(3m);
    }
}

/// <summary>
/// Goto (Basic, 1 cost): Draw 1 (2) card(s). Encode.
/// Compile - Next turn, draw 1 (2) card(s).
/// </summary>
public sealed class Goto() : BronzeCard(1, CardType.Skill, CardRarity.Basic, TargetType.Self)
{
    public override bool Encodes => true;
    public override string FunctionAdjective => "running";
    public override string FunctionNoun => "Sprint";

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new CardsVar(1)
    ];

    protected override IEnumerable<string> ExtraFineTunableVarNames => ["Cards"];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        EncodeHoverTip,
        CompileHoverTip,
        FunctionHoverTip
    ];

    public override string GetFunctionEffectSummary(Player? owner, Creature? target)
    {
        int n = DynamicVars.Cards.IntValue;
        return n == 1 ? "Draw [blue]1[/blue] card." : $"Draw [blue]{n}[/blue] cards.";
    }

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
    }

    public override async Task OnCompileAsync(PlayerChoiceContext choiceContext, Player player, FunctionCard function)
    {
        if (!player.Creature.IsAlive || CombatManager.Instance.IsOverOrEnding)
            return;

        await PowerCmd.Apply<DrawCardsNextTurnPower>(
            choiceContext,
            player.Creature,
            DynamicVars.Cards.BaseValue,
            player.Creature,
            null);
    }

    protected override void OnUpgrade()
    {
        DynamicVars.Cards.UpgradeValueBy(1m);
    }
}

/// <summary>
/// Invalidate (Common, 0 cost, Encodes): Apply 1 (2) Vulnerable.
/// </summary>
public sealed class Invalidate() : BronzeCard(0, CardType.Skill, CardRarity.Common, TargetType.AnyEnemy)
{
    public override bool Encodes => true;
    public override string FunctionAdjective => "invalid";
    public override string FunctionNoun => "Error";

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new PowerVar<VulnerablePower>(1m)
    ];

    protected override IEnumerable<string> ExtraFineTunableVarNames => [nameof(VulnerablePower)];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        EncodeHoverTip,
        FunctionHoverTip,
        HoverTipFactory.FromPower<VulnerablePower>()
    ];

    public override string GetFunctionEffectSummary(Player? owner, Creature? target) =>
        $"Apply [blue]{DynamicVars[nameof(VulnerablePower)].IntValue}[/blue] [gold]Vulnerable[/gold].";

    public override async Task ExecuteEffectAsync(
        PlayerChoiceContext choiceContext,
        Player owner,
        Creature? target,
        CardPlay? cardPlay,
        CardModel? sourceCard,
        bool isFromPower)
    {
        if (CombatManager.Instance.IsOverOrEnding)
            return;

        var resolved = ResolveTarget(owner, target);
        if (resolved is null)
            return;

        await PowerCmd.Apply<VulnerablePower>(
            choiceContext,
            resolved,
            DynamicVars[nameof(VulnerablePower)].BaseValue,
            owner.Creature,
            isFromPower ? null : sourceCard);
    }

    protected override void OnUpgrade()
    {
        DynamicVars[nameof(VulnerablePower)].UpgradeValueBy(1m);
    }
}

/// <summary>
/// Oil Spill (Common, 1 cost, Encodes, Compile Error):
/// Deal 4 (5) damage and apply 4 (5) Poison. Compile Error - Insert a Slimed.
/// </summary>
public sealed class OilSpill() : BronzeCard(1, CardType.Attack, CardRarity.Common, TargetType.AnyEnemy)
{
    public override bool Encodes => true;
    public override bool IsCompileError => true;
    public override string FunctionAdjective => "oily";
    public override string FunctionNoun => "Spill";

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new DamageVar(4m, ValueProp.Move),
        new PowerVar<PoisonPower>(4m)
    ];

    protected override IEnumerable<string> ExtraFineTunableVarNames => [nameof(PoisonPower)];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        EncodeHoverTip,
        CompileHoverTip,
        InsertHoverTip,
        FunctionHoverTip,
        HoverTipFactory.FromPower<PoisonPower>(),
        HoverTipFactory.FromCard<Slimed>()
    ];

    public override string GetFunctionEffectSummary(Player? owner, Creature? target) =>
        $"Deal [blue]{DynamicVars.Damage.IntValue}[/blue] damage and apply [blue]{DynamicVars[nameof(PoisonPower)].IntValue}[/blue] [gold]Poison[/gold].";

    public override async Task ExecuteEffectAsync(
        PlayerChoiceContext choiceContext,
        Player owner,
        Creature? target,
        CardPlay? cardPlay,
        CardModel? sourceCard,
        bool isFromPower)
    {
        if (CombatManager.Instance.IsOverOrEnding)
            return;

        var resolved = ResolveTarget(owner, target);
        if (resolved is null)
            return;

        await DealDamageAsync(choiceContext, owner, resolved, cardPlay, sourceCard, isFromPower, DynamicVars.Damage.BaseValue);
        if (resolved.IsAlive && owner.Creature.IsAlive && !CombatManager.Instance.IsOverOrEnding)
        {
            await PowerCmd.Apply<PoisonPower>(
                choiceContext,
                resolved,
                DynamicVars[nameof(PoisonPower)].BaseValue,
                owner.Creature,
                isFromPower ? null : sourceCard);
        }
    }

    public override async Task OnCompileAsync(PlayerChoiceContext choiceContext, Player player, FunctionCard function)
    {
        await AutomatonMechanics.InsertCardIntoDrawPileAsync<Slimed>(player, 1);
    }

    protected override void OnUpgrade()
    {
        DynamicVars.Damage.UpgradeValueBy(1m);
        DynamicVars[nameof(PoisonPower)].UpgradeValueBy(1m);
    }
}

/// <summary>
/// Overheat (Common, 2 cost):
/// Deal 18 (22) damage. Remove the next Compile Error you would Encode.
/// </summary>
public sealed class Overheat() : BronzeCard(2, CardType.Attack, CardRarity.Common, TargetType.AnyEnemy)
{
    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new DamageVar(18m, ValueProp.Move)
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
        await DealDamageAsync(choiceContext, owner, target, cardPlay, sourceCard, isFromPower, DynamicVars.Damage.BaseValue);
        if (owner.Creature.IsAlive && !CombatManager.Instance.IsOverOrEnding)
        {
            await PowerCmd.Apply<RemoveNextErrorPower>(
                choiceContext,
                owner.Creature,
                1m,
                owner.Creature,
                isFromPower ? null : sourceCard);
        }
    }

    protected override void OnUpgrade()
    {
        DynamicVars.Damage.UpgradeValueBy(4m);
    }
}

/// <summary>
/// Replicate (Basic, 0 cost): Deal 5 (7) damage. Encode.
/// When Encoded, add a copy to your Discard Pile.
/// </summary>
public sealed class Replicate() : BronzeCard(0, CardType.Attack, CardRarity.Basic, TargetType.AnyEnemy)
{
    public override bool Encodes => true;
    public override string FunctionAdjective => "copying";
    public override string FunctionNoun => "Copy";

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new DamageVar(5m, ValueProp.Move)
    ];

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

    public override async Task OnEncodedAsync(PlayerChoiceContext choiceContext, Player player, int slotIndex)
    {
        if (!player.Creature.IsAlive || CombatManager.Instance.IsOverOrEnding)
            return;

        var copy = CreateClone();
        await CardPileCmd.AddGeneratedCardToCombat(copy, PileType.Discard, player);
    }

    protected override void OnUpgrade()
    {
        DynamicVars.Damage.UpgradeValueBy(2m);
    }
}

/// <summary>
/// Safeguard (Common, 0 cost, Encodes): Gain 4 (6) Block.
/// </summary>
public sealed class Safeguard() : BronzeCard(0, CardType.Skill, CardRarity.Common, TargetType.Self)
{
    public override bool Encodes => true;
    public override bool GainsBlock => true;
    public override string FunctionAdjective => "safe";
    public override string FunctionNoun => "Guard";

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new BlockVar(4m, ValueProp.Move)
    ];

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

    protected override void OnUpgrade()
    {
        DynamicVars.Block.UpgradeValueBy(2m);
    }
}

/// <summary>
/// Piercing Shot (WhirlingStrike, Common, 1 cost, Encodes):
/// Deal 6 (8) damage to ALL enemies.
/// </summary>
public sealed class WhirlingStrike() : BronzeCard(1, CardType.Attack, CardRarity.Common, TargetType.AllEnemies)
{
    public override bool Encodes => true;
    public override string FunctionAdjective => "piercing";
    public override string FunctionNoun => "Shot";

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new DamageVar(6m, ValueProp.Move)
    ];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        EncodeHoverTip,
        FunctionHoverTip
    ];

    public override string GetFunctionEffectSummary(Player? owner, Creature? target) =>
        $"Deal [blue]{DynamicVars.Damage.IntValue}[/blue] damage to ALL enemies.";

    public override async Task ExecuteEffectAsync(
        PlayerChoiceContext choiceContext,
        Player owner,
        Creature? target,
        CardPlay? cardPlay,
        CardModel? sourceCard,
        bool isFromPower)
    {
        await DealAllEnemiesDamageAsync(choiceContext, owner, cardPlay, sourceCard, isFromPower, DynamicVars.Damage.BaseValue);
    }

    protected override void OnUpgrade()
    {
        DynamicVars.Damage.UpgradeValueBy(2m);
    }
}

/// <summary>
/// Cleanse (WildBeam, Common, 1 cost):
/// Deal 10 (14) damage. Exhaust a random Status card in your Draw Pile.
/// </summary>
public sealed class WildBeam() : BronzeCard(1, CardType.Attack, CardRarity.Common, TargetType.AnyEnemy)
{
    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new DamageVar(10m, ValueProp.Move)
    ];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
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
        await DealDamageAsync(choiceContext, owner, target, cardPlay, sourceCard, isFromPower, DynamicVars.Damage.BaseValue);

        if (!owner.Creature.IsAlive || CombatManager.Instance.IsOverOrEnding)
            return;

        var statuses = PileType.Draw.GetPile(owner).Cards
            .Where(c => c.Type == CardType.Status)
            .ToList();
        if (statuses.Count > 0)
        {
            var chosen = owner.RunState.Rng.CombatCardSelection.NextItem(statuses);
            if (chosen is not null)
                await CardCmd.Exhaust(choiceContext, chosen, causedByEthereal: false);
        }
    }

    protected override void OnUpgrade()
    {
        DynamicVars.Damage.UpgradeValueBy(4m);
    }
}
