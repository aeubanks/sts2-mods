using Downfall.Automaton.Cards;
using MegaCrit.Sts2.Core.Models.Cards;

namespace Downfall.Automaton.Powers;

/// <summary>
/// Clean Code (CleanCodePower): Remove all Compile Error effects from Encoded cards
/// for the next Amount Function(s) you create.
/// </summary>
public sealed class CleanCodePower : BronzePower, IPreCompileListener
{
    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Counter;

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        BronzeCard.CompileHoverTip,
        BronzeCard.FunctionHoverTip
    ];

    public async Task OnPreCompileAsync(
        PlayerChoiceContext choiceContext,
        Player player,
        IReadOnlyList<BronzeCard> encodedCards)
    {
        if (player != Owner.Player
            || Amount <= 0
            || !Owner.IsAlive
            || CombatManager.Instance.IsOverOrEnding)
        {
            return;
        }

        foreach (var card in encodedCards)
        {
            if (card.IsCompileError)
                card.CompileEnabled = false;
        }

        Flash();
        await PowerCmd.Decrement(this);
    }
}

/// <summary>
/// Merge (CloningPower): The next time you Encode a card, Encode Amount extra copies of it.
/// </summary>
public sealed class CloningPower : BronzePower, IEncodeCopyProvider
{
    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Counter;

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        BronzeCard.EncodeHoverTip
    ];

    public async Task<int> ConsumeExtraEncodeCopiesAsync(
        PlayerChoiceContext choiceContext,
        Player player,
        BronzeCard card,
        bool isFromCardPlay)
    {
        if (player != Owner.Player
            || Amount <= 0
            || !Owner.IsAlive
            || CombatManager.Instance.IsOverOrEnding)
        {
            return 0;
        }

        int copies = Amount;
        Flash();
        await PowerCmd.Remove(this);
        return copies;
    }
}

/// <summary>
/// Class Default (DefaultPower): Next Amount times you create a Function,
/// Encode a copy of the card that was in the first slot.
/// </summary>
public sealed class DefaultPower : BronzePower, IAfterFunctionOutputListener
{
    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Counter;

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        BronzeCard.FunctionHoverTip,
        BronzeCard.EncodeHoverTip
    ];

    public async Task OnAfterFunctionOutputAsync(PlayerChoiceContext choiceContext, Player player, BronzeCard? firstSlotCard)
    {
        if (player != Owner.Player
            || Amount <= 0
            || firstSlotCard is null
            || !Owner.IsAlive
            || CombatManager.Instance.IsOverOrEnding)
        {
            return;
        }

        Flash();
        await PowerCmd.Decrement(this);
        if (Owner.IsAlive && !CombatManager.Instance.IsOverOrEnding)
        {
            var copy = (BronzeCard)firstSlotCard.CreateClone();
            await AutomatonMechanics.EncodeCardAsync(choiceContext, player, copy, isFromCardPlay: false, isClone: false);
        }
    }
}

/// <summary>
/// It's a Feature (FeaturePower): Whenever you draw or Exhaust a Status card, gain Amount Block.
/// </summary>
public sealed class FeaturePower : BronzePower
{
    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Counter;

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.Static(StaticHoverTip.Block),
        HoverTipFactory.FromKeyword(CardKeyword.Exhaust)
    ];

    public override async Task AfterCardDrawn(PlayerChoiceContext choiceContext, CardModel card, bool fromHandDraw)
    {
        if (card.Owner != Owner.Player
            || card.Type != CardType.Status
            || Amount <= 0
            || !Owner.IsAlive
            || CombatManager.Instance.IsOverOrEnding)
        {
            return;
        }

        Flash();
        await CreatureCmd.GainBlock(Owner, Amount, ValueProp.Unpowered, null);
    }

    public override async Task AfterCardExhausted(PlayerChoiceContext choiceContext, CardModel card, bool causedByEthereal)
    {
        if (card.Owner != Owner.Player
            || card.Type != CardType.Status
            || Amount <= 0
            || !Owner.IsAlive
            || CombatManager.Instance.IsOverOrEnding)
        {
            return;
        }

        Flash();
        await CreatureCmd.GainBlock(Owner, Amount, ValueProp.Unpowered, null);
    }
}

/// <summary>
/// Free Function (FreeFunctionPower): The next Amount Function(s) you create cost 0 until played.
/// </summary>
public sealed class FreeFunctionPower : BronzePower, IOnFunctionCompiledListener
{
    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Counter;

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        BronzeCard.FunctionHoverTip
    ];

    public async Task OnFunctionCompiledAsync(PlayerChoiceContext choiceContext, Player player, FunctionCard function)
    {
        if (player != Owner.Player
            || Amount <= 0
            || !Owner.IsAlive
            || CombatManager.Instance.IsOverOrEnding)
        {
            return;
        }

        if (!function.EnergyCost.CostsX)
            function.EnergyCost.SetUntilPlayed(0);

        Flash();
        await PowerCmd.Decrement(this);
    }
}

/// <summary>
/// Full Release (FullReleasePower): At the start of your turn, trigger all stored Full Release
/// Function subcards in order (unpowered/random-target semantics matching DownfallSTS).
/// Supports playing multiple Full Release Functions in the same combat by appending each Function's
/// non-FullRelease subcards to the stored list.
/// </summary>
public sealed class FullReleasePower : BronzePower
{
    private List<List<BronzeCard>> _storedFunctions = [];

    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Counter;

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new StringVar("Effects", "Trigger your compiled Function effects.")
    ];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        BronzeCard.FunctionHoverTip
    ];

    public void RegisterFunction(FunctionCard function)
    {
        AssertMutable();
        var subCards = function.EncodedCards
            .Where(c => c is not FullRelease)
            .Select(c => (BronzeCard)c.CreateClone())
            .ToList();

        _storedFunctions.Add(subCards);
        ((StringVar)DynamicVars["Effects"]).StringValue = BuildEffectsDescription();
    }

    protected override void DeepCloneFields()
    {
        base.DeepCloneFields();
        _storedFunctions = [];
    }

    public override async Task AfterPlayerTurnStart(PlayerChoiceContext choiceContext, Player player)
    {
        if (player != Owner.Player
            || _storedFunctions.Count == 0
            || !Owner.IsAlive
            || CombatManager.Instance.IsOverOrEnding)
        {
            return;
        }

        Flash();
        foreach (var subCards in _storedFunctions.ToList())
        {
            foreach (var sub in subCards)
            {
                if (!Owner.IsAlive || CombatManager.Instance.IsOverOrEnding)
                    return;

                Creature? resolvedTarget = null;
                if (sub.TargetType == TargetType.AnyEnemy)
                {
                    resolvedTarget = BronzeCard.ResolveTarget(player, null);
                    if (resolvedTarget is null)
                        continue;
                }

                await sub.ExecuteEffectAsync(
                    choiceContext,
                    player,
                    resolvedTarget,
                    cardPlay: null,
                    sourceCard: null,
                    isFromPower: true);
            }
        }
    }

    private string BuildEffectsDescription()
    {
        var owner = Owner?.Player;
        var lines = new List<string>();
        foreach (var subCards in _storedFunctions)
        {
            foreach (var sub in subCards)
            {
                string line = sub.GetFunctionEffectSummary(owner, null);
                if (!string.IsNullOrWhiteSpace(line))
                    lines.Add(line);
            }
        }
        return lines.Count > 0 ? string.Join("\n", lines) : "Do nothing.";
    }
}

/// <summary>
/// Summon Orb (HardenedFormPower): Whenever you create or play a Function,
/// gain Amount Block and deal Amount damage to a random enemy.
/// </summary>
public sealed class HardenedFormPower : BronzePower, IOnFunctionCompiledListener
{
    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Counter;

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        BronzeCard.FunctionHoverTip,
        HoverTipFactory.Static(StaticHoverTip.Block)
    ];

    public async Task OnFunctionCompiledAsync(PlayerChoiceContext choiceContext, Player player, FunctionCard function)
    {
        if (player != Owner.Player)
            return;

        await TriggerOrbAsync(choiceContext, player);
    }

    public override async Task AfterCardPlayed(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (cardPlay.Card is not FunctionCard || cardPlay.Card.Owner != Owner.Player)
            return;

        await TriggerOrbAsync(choiceContext, cardPlay.Card.Owner);
    }

    private async Task TriggerOrbAsync(PlayerChoiceContext choiceContext, Player player)
    {
        if (Amount <= 0 || !Owner.IsAlive || CombatManager.Instance.IsOverOrEnding)
            return;

        var target = BronzeCard.ResolveTarget(player, null);
        if (target is null)
            return;

        Flash();
        await CreatureCmd.Damage(choiceContext, target, Amount, ValueProp.Unpowered, Owner);
        if (Owner.IsAlive && !CombatManager.Instance.IsOverOrEnding)
            await CreatureCmd.GainBlock(Owner, Amount, ValueProp.Unpowered, null);
    }
}

/// <summary>
/// Infinite Beams: At the start of each turn, add Amount Minor Beam(s) to your Hand.
/// </summary>
public sealed class InfiniteBeamsPower : BronzePower
{
    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Counter;

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromCard<MinorBeam>()
    ];

    public override async Task AfterPlayerTurnStart(PlayerChoiceContext choiceContext, Player player)
    {
        if (player != Owner.Player
            || Owner.CombatState is not { } combatState
            || Amount <= 0
            || !Owner.IsAlive
            || CombatManager.Instance.IsOverOrEnding)
        {
            return;
        }

        Flash();
        for (int i = 0; i < Amount; i++)
        {
            if (!Owner.IsAlive || CombatManager.Instance.IsOverOrEnding)
                break;

            var beam = combatState.CreateCard<MinorBeam>(player);
            await AutomatonMechanics.AddGeneratedCardToHandOrDiscardAsync(beam, player);
        }
    }
}

/// <summary>
/// Infinite Beams+: At the start of each turn, add Amount Minor Beam+(s) to your Hand.
/// </summary>
public sealed class InfiniteBeamsPlusPower : BronzePower
{
    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Counter;

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromCard<MinorBeam>(upgrade: true)
    ];

    public override async Task AfterPlayerTurnStart(PlayerChoiceContext choiceContext, Player player)
    {
        if (player != Owner.Player
            || Owner.CombatState is not { } combatState
            || Amount <= 0
            || !Owner.IsAlive
            || CombatManager.Instance.IsOverOrEnding)
        {
            return;
        }

        Flash();
        for (int i = 0; i < Amount; i++)
        {
            if (!Owner.IsAlive || CombatManager.Instance.IsOverOrEnding)
                break;

            var beam = combatState.CreateCard<MinorBeam>(player);
            CardCmd.Upgrade(beam);
            await AutomatonMechanics.AddGeneratedCardToHandOrDiscardAsync(beam, player);
        }
    }
}

/// <summary>
/// Library (LibraryPower): At the start of your turn, add Amount random card(s) with Encode
/// to your Hand; they cost 0 until played.
/// </summary>
public sealed class LibraryPower : BronzePower
{
    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Counter;

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        BronzeCard.EncodeHoverTip
    ];

    public override async Task AfterPlayerTurnStart(PlayerChoiceContext choiceContext, Player player)
    {
        if (player != Owner.Player
            || Amount <= 0
            || !Owner.IsAlive
            || CombatManager.Instance.IsOverOrEnding)
        {
            return;
        }

        Flash();
        for (int i = 0; i < Amount; i++)
        {
            if (!Owner.IsAlive || CombatManager.Instance.IsOverOrEnding)
                return;

            var card = AutomatonMechanics.CreateRandomEncodableCard(player);
            if (!card.EnergyCost.CostsX)
                card.EnergyCost.SetUntilPlayed(0);
            await AutomatonMechanics.AddGeneratedCardToHandOrDiscardAsync(card, player);
        }
    }
}

/// <summary>
/// Max Output (MaxOutputPower): At the start of each turn, draw Amount additional card(s)
/// and Insert Amount Dazed into your Draw Pile.
/// </summary>
public sealed class MaxOutputPower : BronzePower
{
    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Counter;

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        BronzeCard.InsertHoverTip,
        HoverTipFactory.FromCard<Dazed>()
    ];

    public override async Task AfterPlayerTurnStart(PlayerChoiceContext choiceContext, Player player)
    {
        if (player != Owner.Player
            || Amount <= 0
            || !Owner.IsAlive
            || CombatManager.Instance.IsOverOrEnding)
        {
            return;
        }

        Flash();
        await CardPileCmd.Draw(choiceContext, Amount, player);
        if (Owner.IsAlive && !CombatManager.Instance.IsOverOrEnding)
            await AutomatonMechanics.InsertCardIntoDrawPileAsync<Dazed>(player, Amount);
    }
}

/// <summary>
/// Optimized (OptimizePower): Upgrade the next Amount Upgradable card(s) you Encode.
/// </summary>
public sealed class OptimizePower : BronzePower, IOnBeforeEncodeListener
{
    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Counter;

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        BronzeCard.EncodeHoverTip
    ];

    public async Task OnBeforeEncodeAsync(PlayerChoiceContext choiceContext, Player player, BronzeCard card)
    {
        if (player != Owner.Player
            || Amount <= 0
            || !card.IsUpgradable
            || !Owner.IsAlive
            || CombatManager.Instance.IsOverOrEnding)
        {
            return;
        }

        CardCmd.Upgrade(card);
        Flash();
        await PowerCmd.Decrement(this);
    }
}

/// <summary>
/// Remove Errors (RemoveNextErrorPower): Remove the next Compile Error Encoded.
/// </summary>
public sealed class RemoveNextErrorPower : BronzePower, IOnBeforeEncodeListener
{
    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Counter;

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        BronzeCard.CompileHoverTip,
        BronzeCard.EncodeHoverTip
    ];

    public async Task OnBeforeEncodeAsync(PlayerChoiceContext choiceContext, Player player, BronzeCard card)
    {
        if (player != Owner.Player
            || Amount <= 0
            || !card.IsCompileError
            || !card.CompileEnabled
            || !Owner.IsAlive
            || CombatManager.Instance.IsOverOrEnding)
        {
            return;
        }

        card.CompileEnabled = false;
        Flash();
        await PowerCmd.Decrement(this);
    }
}

/// <summary>
/// Sentient Form (VerifyPower): Whenever you draw a Function, increase all numbers on it by Amount except cost.
/// </summary>
public sealed class VerifyPower : BronzePower
{
    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Counter;

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        BronzeCard.FunctionHoverTip
    ];

    public override Task AfterCardDrawn(PlayerChoiceContext choiceContext, CardModel card, bool fromHandDraw)
    {
        if (card.Owner != Owner.Player
            || card is not FunctionCard function
            || Amount <= 0
            || !Owner.IsAlive
            || CombatManager.Instance.IsOverOrEnding)
        {
            return Task.CompletedTask;
        }

        Flash();
        function.ApplyFineTune(Amount);
        return Task.CompletedTask;
    }
}
