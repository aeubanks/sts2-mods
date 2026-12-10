using Downfall.Automaton.Cards;
using MegaCrit.Sts2.Core.Models.Cards;
using MegaCrit.Sts2.Core.Nodes.CommonUi;

namespace Downfall.Automaton.Relics;

/// <summary>
/// Starter relic: The first time you create a Function each combat, gain 1 Energy.
/// Upgrades via Touch of Orobas into Platinum Core.
/// </summary>
public sealed class BronzeCore : BronzeRelic, IOnFunctionCompiledListener
{
    private bool _triggeredThisCombat;

    public override RelicRarity Rarity => RelicRarity.Starter;

    public override RelicModel? GetUpgradeReplacement() => ModelDb.Relic<PlatinumCore>();

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        BronzeCard.FunctionHoverTip
    ];

    protected override void AfterCloned()
    {
        base.AfterCloned();
        _triggeredThisCombat = false;
    }

    public override Task BeforeCombatStart()
    {
        _triggeredThisCombat = false;
        return Task.CompletedTask;
    }

    public override Task AfterCombatEnd(CombatRoom room)
    {
        _triggeredThisCombat = false;
        return Task.CompletedTask;
    }

    public async Task OnFunctionCompiledAsync(PlayerChoiceContext choiceContext, Player player, FunctionCard function)
    {
        if (player != Owner
            || _triggeredThisCombat
            || !Owner.Creature.IsAlive
            || CombatManager.Instance.IsOverOrEnding)
        {
            return;
        }

        _triggeredThisCombat = true;
        Flash();
        await PlayerCmd.GainEnergy(1m, Owner);
    }
}

/// <summary>
/// Orobas upgrade of Bronze Core ("Platinum Core"):
/// The first 3 Functions you create each combat cost 0 until played.
/// </summary>
public sealed class PlatinumCore : BronzeRelic, IOnFunctionCompiledListener
{
    public const int FreeFunctionCount = 3;

    private bool _inCombat;
    private int _remaining;

    public override RelicRarity Rarity => RelicRarity.Starter;
    public override bool ShowCounter => _inCombat && _remaining > 0;
    public override int DisplayAmount => _remaining;

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        BronzeCard.FunctionHoverTip
    ];

    protected override void AfterCloned()
    {
        base.AfterCloned();
        _inCombat = false;
        _remaining = 0;
    }

    public override Task AfterObtained()
    {
        if (CombatManager.Instance.IsInProgress)
        {
            _inCombat = true;
            _remaining = FreeFunctionCount;
            InvokeDisplayAmountChanged();
        }
        return Task.CompletedTask;
    }

    public override Task BeforeCombatStart()
    {
        _inCombat = true;
        _remaining = FreeFunctionCount;
        InvokeDisplayAmountChanged();
        return Task.CompletedTask;
    }

    public override Task AfterCombatEnd(CombatRoom room)
    {
        _inCombat = false;
        _remaining = 0;
        InvokeDisplayAmountChanged();
        return Task.CompletedTask;
    }

    public Task OnFunctionCompiledAsync(PlayerChoiceContext choiceContext, Player player, FunctionCard function)
    {
        if (player != Owner
            || _remaining <= 0
            || !Owner.Creature.IsAlive
            || CombatManager.Instance.IsOverOrEnding)
        {
            return Task.CompletedTask;
        }

        // Skip Unplayable or already 0-cost Functions so charges are never wasted.
        if (function.Keywords.Contains(CardKeyword.Unplayable)
            || function.EnergyCost.CostsX
            || function.EnergyCost.GetWithModifiers(CostModifiers.All) <= 0)
        {
            return Task.CompletedTask;
        }

        function.EnergyCost.SetUntilPlayed(0);
        _remaining--;
        InvokeDisplayAmountChanged();
        Flash();
        return Task.CompletedTask;
    }
}

/// <summary>
/// Bronze Idol (Shop): Status cards may now be played for useful effects.
/// Uses native StS 2 AfterCardGeneratedForCombat + AfterCardDrawn + CardCmd.Transform
/// (in-place replacement preserving pile position, upgrades, and non-standard Ethereal/Exhaust keywords).
/// </summary>
public sealed class BronzeIdol : BronzeRelic
{
    public override RelicRarity Rarity => RelicRarity.Shop;

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromCard<BronzeDaze>(),
        HoverTipFactory.FromCard<BronzeGrievousWound>(),
        HoverTipFactory.FromCard<BronzeIgnite>(),
        HoverTipFactory.FromCard<BronzeIntoTheVoid>(),
        HoverTipFactory.FromCard<BronzeUsefulSlime>()
    ];

    public override async Task AfterCardGeneratedForCombat(CardModel card, Player? creator)
    {
        await TryReplaceStatusAsync(card);
    }

    public override async Task AfterCardDrawn(PlayerChoiceContext choiceContext, CardModel card, bool fromHandDraw)
    {
        await TryReplaceStatusAsync(card);
    }

    private async Task TryReplaceStatusAsync(CardModel card)
    {
        if (card.Owner != Owner
            || card.Type != CardType.Status
            || card is BronzeGoodStatusCard
            || card.Pile is not { IsCombatPile: true }
            || Owner.Creature.CombatState is not { } combatState
            || !Owner.Creature.IsAlive
            || CombatManager.Instance.IsOverOrEnding)
        {
            return;
        }

        var replacement = CreateGoodStatus(combatState, Owner, card);
        Flash();
        await CardCmd.Transform(card, replacement, CardPreviewStyle.None);
    }

    internal static BronzeGoodStatusCard CreateGoodStatus(ICombatState combatState, Player owner, CardModel original)
    {
        BronzeGoodStatusCard replacement = original switch
        {
            Dazed => (BronzeGoodStatusCard)combatState.CreateCard<BronzeDaze>(owner),
            Wound => (BronzeGoodStatusCard)combatState.CreateCard<BronzeGrievousWound>(owner),
            Burn => (BronzeGoodStatusCard)combatState.CreateCard<BronzeIgnite>(owner),
            MegaCrit.Sts2.Core.Models.Cards.Void => (BronzeGoodStatusCard)combatState.CreateCard<BronzeIntoTheVoid>(owner),
            Slimed => (BronzeGoodStatusCard)combatState.CreateCard<BronzeUsefulSlime>(owner),
            _ => CreateUnknownStatus(combatState, owner, original)
        };

        if (original.IsUpgraded && replacement.IsUpgradable)
            CardCmd.Upgrade(replacement);

        return replacement;
    }

    private static BronzeUnknownStatus CreateUnknownStatus(ICombatState combatState, Player owner, CardModel original)
    {
        var unknown = (BronzeUnknownStatus)combatState.CreateCard<BronzeUnknownStatus>(owner);
        if (original.Keywords.Contains(CardKeyword.Ethereal))
            unknown.AddKeyword(CardKeyword.Ethereal);
        if (original.Keywords.Contains(CardKeyword.Exhaust))
            unknown.AddKeyword(CardKeyword.Exhaust);
        return unknown;
    }
}

/// <summary>
/// Cable Spool (Uncommon): Encode a copy of the first Encodable card you play each combat.
/// </summary>
public sealed class CableSpool : BronzeRelic, IEncodeCopyProvider
{
    private bool _usedThisCombat;

    public override RelicRarity Rarity => RelicRarity.Uncommon;

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        BronzeCard.EncodeHoverTip
    ];

    protected override void AfterCloned()
    {
        base.AfterCloned();
        _usedThisCombat = false;
    }

    public override Task BeforeCombatStart()
    {
        _usedThisCombat = false;
        Status = RelicStatus.Active;
        return Task.CompletedTask;
    }

    public override Task AfterObtained()
    {
        if (CombatManager.Instance.IsInProgress)
        {
            _usedThisCombat = false;
            Status = RelicStatus.Active;
        }
        return Task.CompletedTask;
    }

    public override Task AfterCombatEnd(CombatRoom room)
    {
        _usedThisCombat = false;
        Status = RelicStatus.Normal;
        return Task.CompletedTask;
    }

    public Task<int> ConsumeExtraEncodeCopiesAsync(
        PlayerChoiceContext choiceContext,
        Player player,
        BronzeCard card,
        bool isFromCardPlay)
    {
        if (player != Owner
            || !isFromCardPlay
            || _usedThisCombat
            || !Owner.Creature.IsAlive
            || CombatManager.Instance.IsOverOrEnding)
        {
            return Task.FromResult(0);
        }

        _usedThisCombat = true;
        Status = RelicStatus.Normal;
        Flash();
        return Task.FromResult(1);
    }
}

/// <summary>
/// Deca's Washers (Uncommon): At the start of the first 3 turns of each combat, draw 1 additional card.
/// </summary>
public sealed class DecasWashers : BronzeRelic
{
    public const int TotalTurns = 3;

    private bool _inCombat;
    private int _turnsRemaining;

    public override RelicRarity Rarity => RelicRarity.Uncommon;
    public override bool ShowCounter => _inCombat && _turnsRemaining > 0;
    public override int DisplayAmount => _turnsRemaining;

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new IntVar("Turns", TotalTurns)
    ];

    protected override void AfterCloned()
    {
        base.AfterCloned();
        _inCombat = false;
        _turnsRemaining = 0;
    }

    public override Task AfterObtained()
    {
        if (CombatManager.Instance.IsInProgress)
        {
            _inCombat = true;
            _turnsRemaining = TotalTurns;
            InvokeDisplayAmountChanged();
        }
        return Task.CompletedTask;
    }

    public override Task BeforeCombatStart()
    {
        _inCombat = true;
        _turnsRemaining = TotalTurns;
        InvokeDisplayAmountChanged();
        return Task.CompletedTask;
    }

    public override Task AfterCombatEnd(CombatRoom room)
    {
        _inCombat = false;
        _turnsRemaining = 0;
        InvokeDisplayAmountChanged();
        return Task.CompletedTask;
    }

    public override async Task AfterPlayerTurnStart(PlayerChoiceContext choiceContext, Player player)
    {
        if (player != Owner
            || _turnsRemaining <= 0
            || !Owner.Creature.IsAlive
            || CombatManager.Instance.IsOverOrEnding)
        {
            return;
        }

        _turnsRemaining--;
        InvokeDisplayAmountChanged();
        Flash();
        await CardPileCmd.Draw(choiceContext, 1m, Owner);
    }
}

/// <summary>
/// Donu's Washers (Shop): At the start of combat, gain 2 Energy and Insert 1 Void into your Draw Pile.
/// </summary>
public sealed class DonusWashers : BronzeRelic
{
    private bool _triggeredThisCombat;

    public override RelicRarity Rarity => RelicRarity.Shop;

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new EnergyVar(2)
    ];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        BronzeCard.InsertHoverTip,
        HoverTipFactory.FromCard<MegaCrit.Sts2.Core.Models.Cards.Void>()
    ];

    protected override void AfterCloned()
    {
        base.AfterCloned();
        _triggeredThisCombat = false;
    }

    public override Task BeforeCombatStart()
    {
        _triggeredThisCombat = false;
        return Task.CompletedTask;
    }

    public override Task AfterCombatEnd(CombatRoom room)
    {
        _triggeredThisCombat = false;
        return Task.CompletedTask;
    }

    public override async Task AfterPlayerTurnStart(PlayerChoiceContext choiceContext, Player player)
    {
        if (player != Owner
            || _triggeredThisCombat
            || !Owner.Creature.IsAlive
            || CombatManager.Instance.IsOverOrEnding)
        {
            return;
        }

        _triggeredThisCombat = true;
        Flash();
        await PlayerCmd.GainEnergy(DynamicVars.Energy.BaseValue, Owner);
        if (Owner.Creature.IsAlive && !CombatManager.Instance.IsOverOrEnding)
            await AutomatonMechanics.InsertCardIntoDrawPileAsync<MegaCrit.Sts2.Core.Models.Cards.Void>(Owner, 1);
    }
}

/// <summary>
/// Mallet (Rare): At the start of each combat, add 2 copies of Fine Tuning+ to your Hand.
/// </summary>
public sealed class Mallet : BronzeRelic
{
    private bool _triggeredThisCombat;

    public override RelicRarity Rarity => RelicRarity.Rare;

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new CardsVar(2)
    ];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromCard<FineTuning>(upgrade: true)
    ];

    protected override void AfterCloned()
    {
        base.AfterCloned();
        _triggeredThisCombat = false;
    }

    public override Task BeforeCombatStart()
    {
        _triggeredThisCombat = false;
        return Task.CompletedTask;
    }

    public override Task AfterCombatEnd(CombatRoom room)
    {
        _triggeredThisCombat = false;
        return Task.CompletedTask;
    }

    public override async Task AfterPlayerTurnStart(PlayerChoiceContext choiceContext, Player player)
    {
        if (player != Owner
            || _triggeredThisCombat
            || player.Creature.CombatState is not { } combatState
            || !Owner.Creature.IsAlive
            || CombatManager.Instance.IsOverOrEnding)
        {
            return;
        }

        _triggeredThisCombat = true;
        Flash();
        int count = DynamicVars.Cards.IntValue;
        for (int i = 0; i < count; i++)
        {
            if (!Owner.Creature.IsAlive || CombatManager.Instance.IsOverOrEnding)
                break;

            var card = combatState.CreateCard<FineTuning>(Owner);
            CardCmd.Upgrade(card);
            await AutomatonMechanics.AddGeneratedCardToHandOrDiscardAsync(card, Owner);
        }
    }
}

/// <summary>
/// Protective Goggles (Common): If you end your turn with no Encoded cards, gain 4 Block.
/// </summary>
public sealed class ProtectiveGoggles : BronzeRelic
{
    public override RelicRarity Rarity => RelicRarity.Common;

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new BlockVar(4m, ValueProp.Unpowered)
    ];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        BronzeCard.EncodeHoverTip,
        HoverTipFactory.Static(StaticHoverTip.Block)
    ];

    public override async Task BeforeSideTurnEnd(
        PlayerChoiceContext choiceContext,
        CombatSide side,
        IEnumerable<Creature> participants)
    {
        if (side != CombatSide.Player
            || !participants.Contains(Owner.Creature)
            || !Owner.Creature.IsAlive
            || CombatManager.Instance.IsOverOrEnding)
        {
            return;
        }

        if (AutomatonMechanics.IsSequenceEmpty(Owner))
        {
            Flash();
            await CreatureCmd.GainBlock(Owner.Creature, DynamicVars.Block.BaseValue, ValueProp.Unpowered, null);
        }
    }
}

/// <summary>
/// Silver Bullet (Common): At the start of each combat, add a copy of Piercing Shot to your Hand.
/// It costs 0 until played.
/// </summary>
public sealed class SilverBullet : BronzeRelic
{
    private bool _triggeredThisCombat;

    public override RelicRarity Rarity => RelicRarity.Common;

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromCard<WhirlingStrike>()
    ];

    protected override void AfterCloned()
    {
        base.AfterCloned();
        _triggeredThisCombat = false;
    }

    public override Task BeforeCombatStart()
    {
        _triggeredThisCombat = false;
        return Task.CompletedTask;
    }

    public override Task AfterCombatEnd(CombatRoom room)
    {
        _triggeredThisCombat = false;
        return Task.CompletedTask;
    }

    public override async Task AfterPlayerTurnStart(PlayerChoiceContext choiceContext, Player player)
    {
        if (player != Owner
            || _triggeredThisCombat
            || player.Creature.CombatState is not { } combatState
            || !Owner.Creature.IsAlive
            || CombatManager.Instance.IsOverOrEnding)
        {
            return;
        }

        _triggeredThisCombat = true;
        Flash();
        var shot = combatState.CreateCard<WhirlingStrike>(Owner);
        shot.EnergyCost.SetUntilPlayed(0);
        await AutomatonMechanics.AddGeneratedCardToHandOrDiscardAsync(shot, Owner);
    }
}

/// <summary>
/// Frost Primer (Timepiece, Rare): All Functions you create gain Retain.
/// </summary>
public sealed class Timepiece : BronzeRelic, IOnFunctionCompiledListener
{
    public override RelicRarity Rarity => RelicRarity.Rare;

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        BronzeCard.FunctionHoverTip,
        HoverTipFactory.FromKeyword(CardKeyword.Retain)
    ];

    public Task OnFunctionCompiledAsync(PlayerChoiceContext choiceContext, Player player, FunctionCard function)
    {
        if (player != Owner || !Owner.Creature.IsAlive || CombatManager.Instance.IsOverOrEnding)
            return Task.CompletedTask;

        if (!function.Keywords.Contains(CardKeyword.Retain))
            function.AddKeyword(CardKeyword.Retain);

        Flash();
        return Task.CompletedTask;
    }
}
