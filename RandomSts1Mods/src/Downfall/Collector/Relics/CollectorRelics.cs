using Downfall.Collector.Cards.Collectibles;
using Downfall.Collector.Cards;
using Downfall.Collector.Powers;
using MegaCrit.Sts2.Core.Entities.RestSite;
using MegaCrit.Sts2.Core.Models.Cards;
using MegaCrit.Sts2.Core.Saves.Runs;

namespace Downfall.Collector.Relics;

/// <summary>
/// Hexx Talisman (AutoCurser, Common):
/// At the start of combat, apply 1 Weak and 1 Vulnerable to a random enemy.
/// </summary>
public sealed class AutoCurser : CollectorRelic
{
    public override RelicRarity Rarity => RelicRarity.Common;

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromPower<WeakPower>(),
        HoverTipFactory.FromPower<VulnerablePower>()
    ];

    public override async Task AfterPlayerTurnStart(PlayerChoiceContext choiceContext, Player player)
    {
        if (player != Owner
            || Owner.Creature.CombatState is not { RoundNumber: 1 }
            || !Owner.Creature.IsAlive
            || CombatManager.Instance.IsOverOrEnding)
        {
            return;
        }

        var target = CollectorCard.ResolveTarget(player, null);
        if (target is null)
            return;

        Flash();
        await PowerCmd.Apply<WeakPower>(choiceContext, target, 1m, Owner.Creature, null);
        if (target.IsAlive && !CombatManager.Instance.IsOverOrEnding)
            await PowerCmd.Apply<VulnerablePower>(choiceContext, target, 1m, Owner.Creature, null);
    }
}

/// <summary>
/// Bag of Tricks (Common):
/// At the start of each combat, draw 2 Collected cards.
/// </summary>
public sealed class BagOfTricks : CollectorRelic
{
    private const int ExtraCards = 2;

    public override RelicRarity Rarity => RelicRarity.Common;

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        CollectorCard.CollectedHoverTip
    ];

    public override async Task AfterPlayerTurnStart(PlayerChoiceContext choiceContext, Player player)
    {
        if (player != Owner
            || Owner.Creature.CombatState is not { RoundNumber: 1 }
            || !Owner.Creature.IsAlive
            || CombatManager.Instance.IsOverOrEnding)
        {
            return;
        }

        Flash();
        for (int i = 0; i < ExtraCards; i++)
        {
            if (!Owner.Creature.IsAlive || CombatManager.Instance.IsOverOrEnding)
                break;
            await CollectorMechanics.DrawFromCollectionAsync(choiceContext, player);
        }
    }
}

/// <summary>
/// The Bagpipes (Bagpipes, Rare):
/// Whenever you apply Weak or Vulnerable to an enemy, increase the amount applied by 1.
/// </summary>
public sealed class Bagpipes : CollectorRelic
{
    public override RelicRarity Rarity => RelicRarity.Rare;

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromPower<WeakPower>(),
        HoverTipFactory.FromPower<VulnerablePower>()
    ];

    public override decimal ModifyPowerAmountGivenAdditive(
        PowerModel power,
        Creature giver,
        decimal amount,
        Creature? target,
        CardModel? cardSource)
    {
        if (Owner is not null
            && giver == Owner.Creature
            && target is { IsEnemy: true }
            && amount > 0m
            && power is WeakPower or VulnerablePower)
        {
            Flash();
            return 1m;
        }
        return 0m;
    }
}

/// <summary>
/// Bottled Brain (BottledCollectible, Rare):
/// Upon pickup, Upgrade a card in your Collection. Start combats with it on top of your Collected pile.
/// </summary>
public sealed class BottledCollectible : CollectorRelic
{
    public override RelicRarity Rarity => RelicRarity.Rare;
    public override bool HasUponPickupEffect => true;

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        CollectorCard.CollectedHoverTip
    ];

    protected override bool IsAllowedInternal(IRunState runState) =>
        runState.Players.Any(p => CollectorRunState.GetOrCreate(p).Collection.Count > 0);

    public override async Task AfterObtained()
    {
        if (Owner is null)
            return;

        var runData = CollectorRunState.GetOrCreate(Owner);
        if (runData.Collection.Count == 0)
            return;

        var views = runData.CreateCollectionCardViews(Owner);
        if (views.Count == 0)
            return;

        CardModel? chosen;
        if (views.Count == 1)
        {
            chosen = views[0];
        }
        else
        {
            var prompt = new LocString("relics", "DOWNFALL-BOTTLED_COLLECTIBLE.selectPrompt");
            var prefs = new CardSelectorPrefs(prompt, 1);
            chosen = (await CardSelectCmd.FromSimpleGrid(
                new BlockingPlayerChoiceContext(),
                views,
                Owner,
                prefs)).FirstOrDefault();
        }

        if (chosen is null)
            return;

        int idx = views.FindIndex(c => ReferenceEquals(c, chosen));
        if (idx >= 0)
        {
            runData.UpgradeAndBottleAt(Owner, idx);
            Flash();
        }
    }
}

/// <summary>
/// Shared base for Collector's starter torch relics (EmeraldTorch & PrismaticTorch).
/// Persists Essence, Collection CSV, and Bottled Collection Index via [SavedProperty],
/// handles Collection combat init & start-of-turn draws, post-combat Essence + CollectibleCardReward,
/// Rest Site Release option, and Billow/Bellow expired-Block tracking.
/// </summary>
public abstract class CollectorTorchRelic : CollectorRelic
{
    private int _savedEssence = CollectorRunState.StartingEssence;
    private string _savedCollectionCsv = string.Empty;
    private int _savedBottledIndex = -1;
    private bool _firstTurnTriggered;

    [SavedProperty]
    public int SavedEssence
    {
        get => _savedEssence;
        set
        {
            AssertMutable();
            _savedEssence = value;
            InvokeDisplayAmountChanged();
        }
    }

    [SavedProperty]
    public string SavedCollectionCsv
    {
        get => _savedCollectionCsv;
        set
        {
            AssertMutable();
            _savedCollectionCsv = value ?? string.Empty;
        }
    }

    [SavedProperty]
    public int SavedBottledIndex
    {
        get => _savedBottledIndex;
        set
        {
            AssertMutable();
            _savedBottledIndex = value;
        }
    }

    public override RelicRarity Rarity => RelicRarity.Starter;
    public override bool ShowCounter => IsMutable && Owner is not null;
    public override int DisplayAmount => _savedEssence;

    internal void SyncFromRunState(int essence, string collectionCsv, int bottledIndex)
    {
        AssertMutable();
        _savedEssence = essence;
        _savedCollectionCsv = collectionCsv;
        _savedBottledIndex = bottledIndex;
        InvokeDisplayAmountChanged();
    }

    protected override void AfterCloned()
    {
        base.AfterCloned();
        _firstTurnTriggered = false;
    }

    public override Task AfterRemoved()
    {
        // Hydrate directly from this torch instance in case the run was loaded right at Touch of Orobas
        // and EmeraldTorch was already detached from player.Relics before AfterRemoved runs.
        if (Owner is not null)
        {
            CollectorRunState.EnsureHydratedFromTorch(Owner, this);
        }
        return Task.CompletedTask;
    }

    public override Task AfterObtained()
    {
        if (Owner is not null)
        {
            // When Touch of Orobas replaces EmeraldTorch -> PrismaticTorch, copy existing CollectorRunState into this relic.
            var existing = CollectorRunState.TryGetReadOnly(Owner);
            if (existing is not null)
            {
                existing.SyncToTorch(Owner);
            }
            else
            {
                _ = CollectorRunState.GetOrCreate(Owner);
            }
            InvokeDisplayAmountChanged();
        }
        return Task.CompletedTask;
    }

    public override Task BeforeCombatStart()
    {
        _firstTurnTriggered = false;
        if (Owner?.Creature.CombatState is { } combatState)
        {
            CollectorMechanics.InitializeCombatCollection(combatState, Owner);
        }
        return Task.CompletedTask;
    }

    public override Task AfterCombatEnd(CombatRoom room)
    {
        _firstTurnTriggered = false;
        return Task.CompletedTask;
    }

    public override Task BeforeSideTurnStart(
        PlayerChoiceContext choiceContext,
        CombatSide side,
        IReadOnlyList<Creature> participants,
        ICombatState combatState)
    {
        if (Owner is not null && side == Owner.Creature.Side)
        {
            var data = CollectorCombatState.Get(combatState).GetPlayer(Owner);
            data.LastTurnUnusedBlock = 0;
            data.BlockBeforeTurnStartClear = Owner.Creature.Block;
        }
        return Task.CompletedTask;
    }

    public override Task AfterBlockCleared(Creature creature)
    {
        if (Owner is not null && creature == Owner.Creature && creature.CombatState is { } combatState)
        {
            var data = CollectorCombatState.Get(combatState).GetPlayer(Owner);
            data.LastTurnUnusedBlock = Math.Max(0, data.BlockBeforeTurnStartClear - creature.Block);
        }
        return Task.CompletedTask;
    }

    public override Task AfterSideTurnStart(
        CombatSide side,
        IReadOnlyList<Creature> participants,
        ICombatState combatState)
    {
        if (Owner is null || !participants.Contains(Owner.Creature))
            return Task.CompletedTask;
        if (Owner is not null && side == Owner.Creature.Side)
        {
            var data = CollectorCombatState.Get(combatState).GetPlayer(Owner);
            data.BlockBeforeTurnStartClear = 0;
        }
        return Task.CompletedTask;
    }

    public override async Task AfterPlayerTurnStart(PlayerChoiceContext choiceContext, Player player)
    {
        if (player != Owner || !Owner.Creature.IsAlive || CombatManager.Instance.IsOverOrEnding)
            return;

        if (!_firstTurnTriggered)
        {
            _firstTurnTriggered = true;
            await OnFirstTurnStartAsync(choiceContext, player);
        }

        if (!Owner.Creature.IsAlive || CombatManager.Instance.IsOverOrEnding)
            return;

        // Draw Collected card(s) at the start of each turn (after normal 5-card draw).
        int draws = CollectorMechanics.GetTurnStartCollectionDrawCount(player);
        for (int i = 0; i < draws; i++)
        {
            if (!Owner.Creature.IsAlive || CombatManager.Instance.IsOverOrEnding)
                break;
            await CollectorMechanics.DrawFromCollectionAsync(choiceContext, player);
        }
    }

    public override Task AfterCardPlayed(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (cardPlay.Card.Owner == Owner
            && cardPlay.Card is CollectibleCard
            && Owner.Creature.CombatState is { } combatState)
        {
            CollectorCombatState.Get(combatState).GetPlayer(Owner).CollectedCardsPlayedThisCombat++;
        }
        return Task.CompletedTask;
    }

    public override Task AfterCombatVictory(CombatRoom room)
    {
        if (Owner is null)
            return Task.CompletedTask;

        var state = CollectorRunState.GetOrCreate(Owner);
        int essenceGain = CollectorMechanics.GetEssenceRewardForRoom(room.RoomType);
        state.ChangeEssence(Owner, essenceGain);

        var collectible = CollectorMechanics.CreateCollectibleForRoom(Owner, room);
        room.AddExtraReward(Owner, new CollectibleCardReward(collectible, Owner));
        return Task.CompletedTask;
    }

    public override bool TryModifyRestSiteOptions(Player player, ICollection<RestSiteOption> options)
    {
        if (player != Owner)
            return false;

        if (!options.Any(o => o is StashAwayRestSiteOption))
            options.Add(new StashAwayRestSiteOption(player));
        return true;
    }

    protected abstract Task OnFirstTurnStartAsync(PlayerChoiceContext choiceContext, Player player);

    protected IHoverTip BuildEssenceCollectionHoverTip()
    {
        var title = new LocString("gameplay_ui", "DOWNFALL-COLLECTOR_COLLECTION_STATUS.title");
        var desc = new LocString("gameplay_ui", "DOWNFALL-COLLECTOR_COLLECTION_STATUS.description");
        var ro = CollectorRunState.TryGetReadOnly(IsMutable ? Owner : null);
        int essence = ro?.Essence ?? _savedEssence;
        int count = ro?.Collection.Count ?? CountSavedCollectionEntries(_savedCollectionCsv);
        desc.Add("Essence", essence);
        desc.Add("Count", count);
        return new HoverTip(title, desc);
    }

    private static int CountSavedCollectionEntries(string? csv)
    {
        if (string.IsNullOrWhiteSpace(csv))
            return 0;

        int count = 0;
        foreach (var part in csv.Split(';'))
        {
            if (!string.IsNullOrWhiteSpace(part))
                count++;
        }
        return count;
    }
}

/// <summary>
/// Starter relic: Emerald Torch — Start each combat with 1 Reserve.
/// Upgrades via Touch of Orobas into Prismatic Torch.
/// </summary>
public sealed class EmeraldTorch : CollectorTorchRelic
{
    public override RelicModel? GetUpgradeReplacement() => ModelDb.Relic<PrismaticTorch>();

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        CollectorCard.ReservesHoverTip,
        BuildEssenceCollectionHoverTip()
    ];

    protected override async Task OnFirstTurnStartAsync(PlayerChoiceContext choiceContext, Player player)
    {
        Flash();
        await CollectorMechanics.GainReservesAsync(choiceContext, player, 1);
    }
}

/// <summary>
/// Orobas upgrade of Emerald Torch: Prismatic Torch —
/// At the start of each combat, add an Ember into your Hand and gain 1 Reserve.
/// The first time you Exhaust an Ember each turn, gain 1 Reserve.
/// </summary>
public sealed class PrismaticTorch : CollectorTorchRelic
{
    private bool _triggeredEmberThisTurn;

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        CollectorCard.ReservesHoverTip,
        HoverTipFactory.FromCard<Ember>(),
        BuildEssenceCollectionHoverTip()
    ];

    protected override void AfterCloned()
    {
        base.AfterCloned();
        _triggeredEmberThisTurn = false;
    }

    public override Task BeforeCombatStart()
    {
        _triggeredEmberThisTurn = false;
        return base.BeforeCombatStart();
    }

    public override Task AfterCombatEnd(CombatRoom room)
    {
        _triggeredEmberThisTurn = false;
        return base.AfterCombatEnd(room);
    }

    public override Task AfterPlayerTurnStart(PlayerChoiceContext choiceContext, Player player)
    {
        if (player == Owner)
            _triggeredEmberThisTurn = false;
        return base.AfterPlayerTurnStart(choiceContext, player);
    }

    protected override async Task OnFirstTurnStartAsync(PlayerChoiceContext choiceContext, Player player)
    {
        if (player.Creature.CombatState is not { } combatState)
            return;

        Flash();
        var ember = combatState.CreateCard<Ember>(player);
        await CollectorMechanics.AddGeneratedCardToHandOrDiscardAsync(ember, player);
        if (player.Creature.IsAlive && !CombatManager.Instance.IsOverOrEnding)
            await CollectorMechanics.GainReservesAsync(choiceContext, player, 1);
    }

    public override async Task AfterCardExhausted(PlayerChoiceContext choiceContext, CardModel card, bool causedByEthereal)
    {
        if (card.Owner != Owner
            || _triggeredEmberThisTurn
            || card is not Ember
            || !Owner.Creature.IsAlive
            || CombatManager.Instance.IsOverOrEnding)
        {
            return;
        }

        _triggeredEmberThisTurn = true;
        Flash();
        await CollectorMechanics.GainReservesAsync(choiceContext, Owner, 1);
    }
}

/// <summary>
/// Forbidden Fruit (Shop):
/// Upon pickup, add an Injury to your deck (StS 2 has no Parasite Curse) and gain 10 Max HP.
/// Start each combat with 1 Dexterity.
/// </summary>
public sealed class ForbiddenFruit : CollectorRelic
{
    public const int MaxHpGain = 10;
    public const int StartingDexterity = 1;

    public override RelicRarity Rarity => RelicRarity.Shop;
    public override bool HasUponPickupEffect => true;

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromCard<Injury>(),
        HoverTipFactory.FromPower<DexterityPower>()
    ];

    public override async Task AfterObtained()
    {
        if (Owner is null)
            return;

        var injury = Owner.RunState.CreateCard<Injury>(Owner);
        await CardPileCmd.Add(injury, PileType.Deck);
        await CreatureCmd.GainMaxHp(Owner.Creature, MaxHpGain);
    }

    public override async Task AfterPlayerTurnStart(PlayerChoiceContext choiceContext, Player player)
    {
        if (player != Owner
            || Owner.Creature.CombatState is not { RoundNumber: 1 }
            || !Owner.Creature.IsAlive
            || CombatManager.Instance.IsOverOrEnding)
        {
            return;
        }

        Flash();
        await PowerCmd.Apply<DexterityPower>(choiceContext, Owner.Creature, StartingDexterity, Owner.Creature, null);
    }
}

/// <summary>
/// Fuel Canister (Shop):
/// At the end of your turn, Retain the lowest-cost card in your hand (excluding Ethereal and already-Retained cards).
/// </summary>
public sealed class FuelCanister : CollectorRelic
{
    public override RelicRarity Rarity => RelicRarity.Shop;

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromKeyword(CardKeyword.Retain)
    ];

    protected override bool IsAllowedInternal(IRunState runState) =>
        !runState.Players.Any(p => p.Relics.Any(r => r.Id.Entry == "RUNIC_PYRAMID"));

    public override Task BeforeSideTurnEnd(
        PlayerChoiceContext choiceContext,
        CombatSide side,
        IEnumerable<Creature> participants)
    {
        if (Owner?.PlayerCombatState is not { } pcs
            || side != CombatSide.Player
            || !participants.Contains(Owner.Creature)
            || !Owner.Creature.IsAlive
            || CombatManager.Instance.IsOverOrEnding)
        {
            return Task.CompletedTask;
        }

        var eligible = pcs.Hand.Cards
            .Where(c => !c.Keywords.Contains(CardKeyword.Ethereal)
                        && !c.Keywords.Contains(CardKeyword.Retain)
                        && !c.ShouldRetainThisTurn)
            .ToList();

        if (eligible.Count == 0)
            return Task.CompletedTask;

        // Prefer non-X cards with cost >= 0 (lowest cost first); fall back to Unplayable/negative-cost cards.
        var nonNegative = eligible
            .Where(c => !c.EnergyCost.CostsX && c.EnergyCost.GetWithModifiers(CostModifiers.All) >= 0)
            .ToList();

        List<CardModel> candidates;
        if (nonNegative.Count > 0)
        {
            int minCost = nonNegative.Min(c => c.EnergyCost.GetWithModifiers(CostModifiers.All));
            candidates = nonNegative.Where(c => c.EnergyCost.GetWithModifiers(CostModifiers.All) == minCost).ToList();
        }
        else
        {
            var nonX = eligible.Where(c => !c.EnergyCost.CostsX).ToList();
            if (nonX.Count == 0)
                return Task.CompletedTask;
            candidates = nonX;
        }

        var chosen = Owner.RunState.Rng.CombatCardGeneration.NextItem(candidates);
        if (chosen is not null)
        {
            chosen.GiveSingleTurnRetain();
            Flash();
        }

        return Task.CompletedTask;
    }
}

/// <summary>
/// Krampian Coal (HolidayCoal, Shop):
/// When you would draw from an empty Collected pile, add a Lucky Wick into your hand instead.
/// </summary>
public sealed class HolidayCoal : CollectorRelic, IEmptyCollectionDrawProvider
{
    public override RelicRarity Rarity => RelicRarity.Shop;

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        CollectorCard.CollectedHoverTip,
        HoverTipFactory.FromCard<LuckyWick>()
    ];

    public CardModel? TryCreateFallbackCollectible(ICombatState combatState, Player player)
    {
        Flash();
        return combatState.CreateCard<LuckyWick>(player);
    }
}

/// <summary>
/// Jade Ring (Uncommon):
/// Enemies take 6 more damage from Doom.
/// </summary>
public sealed class JadeRing : CollectorRelic, IDoomBonusProvider
{
    public const int DoomBonus = 6;

    public override RelicRarity Rarity => RelicRarity.Uncommon;

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        CollectorCard.DoomHoverTip
    ];

    public int GetDoomDamageBonus() => DoomBonus;
}

/// <summary>
/// Soul-lit Lamp (SoullitLamp, Uncommon):
/// Upon pickup, gain 3 Essence. At the start of combat, add an Ember into your hand.
/// </summary>
public sealed class SoullitLamp : CollectorRelic
{
    public const int EssenceGain = 3;

    public override RelicRarity Rarity => RelicRarity.Uncommon;
    public override bool HasUponPickupEffect => true;

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromCard<Ember>()
    ];

    public override Task AfterObtained()
    {
        if (Owner is not null)
        {
            CollectorRunState.GetOrCreate(Owner).ChangeEssence(Owner, EssenceGain);
        }
        return Task.CompletedTask;
    }

    public override async Task AfterPlayerTurnStart(PlayerChoiceContext choiceContext, Player player)
    {
        if (player != Owner
            || Owner.Creature.CombatState is not { RoundNumber: 1 } combatState
            || !Owner.Creature.IsAlive
            || CombatManager.Instance.IsOverOrEnding)
        {
            return;
        }

        Flash();
        var ember = combatState.CreateCard<Ember>(player);
        await CollectorMechanics.AddGeneratedCardToHandOrDiscardAsync(ember, player);
    }
}

/// <summary>
/// The Contract (Shop):
/// Upon pickup, gain 10 Essence.
/// </summary>
public sealed class TheContract : CollectorRelic
{
    public const int EssenceGain = 10;

    public override RelicRarity Rarity => RelicRarity.Shop;
    public override bool HasUponPickupEffect => true;

    public override Task AfterObtained()
    {
        if (Owner is not null)
        {
            CollectorRunState.GetOrCreate(Owner).ChangeEssence(Owner, EssenceGain);
        }
        return Task.CompletedTask;
    }
}

/// <summary>
/// Thimble Helm (Rare):
/// Start each combat with 3 Temp HP. While you have Temp HP, cards grant 1 additional Block.
/// </summary>
public sealed class ThimbleHelm : CollectorRelic
{
    public const int StartingTempHp = 3;
    public const int BonusBlock = 1;

    public override RelicRarity Rarity => RelicRarity.Rare;

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        CollectorCard.TempHpHoverTip,
        HoverTipFactory.Static(StaticHoverTip.Block)
    ];

    public override async Task AfterPlayerTurnStart(PlayerChoiceContext choiceContext, Player player)
    {
        if (player != Owner
            || Owner.Creature.CombatState is not { RoundNumber: 1 }
            || !Owner.Creature.IsAlive
            || CombatManager.Instance.IsOverOrEnding)
        {
            return;
        }

        Flash();
        await CollectorMechanics.GainTempHpAsync(choiceContext, Owner.Creature, StartingTempHp, null);
        if (Owner.Creature.IsAlive && !CombatManager.Instance.IsOverOrEnding)
        {
            await PowerCmd.Apply<MoreBlockWithTempHPPower>(
                choiceContext,
                Owner.Creature,
                BonusBlock,
                Owner.Creature,
                null);
        }
    }
}
