using Downfall.Core;
using Downfall.Snecko.Cards;
using MegaCrit.Sts2.Core.Extensions;
using MegaCrit.Sts2.Core.Nodes.CommonUi;
using MegaCrit.Sts2.Core.Saves.Runs;

namespace Downfall.Snecko.Relics;

public sealed class BlankCard : SneckoRelic
{
    public override RelicRarity Rarity => RelicRarity.Uncommon;

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        DownfallEcho.EchoHoverTip
    ];

    public override async Task AfterPlayerTurnStart(PlayerChoiceContext choiceContext, Player player)
    {
        if (player != Owner
            || Owner.Creature.CombatState is not { } combatState
            || Owner.PlayerCombatState is not { } pcs
            || combatState.RoundNumber != 1
            || !Owner.Creature.IsAlive
            || CombatManager.Instance.IsOverOrEnding)
        {
            return;
        }

        var candidates = pcs.AllCards
            .Where(c => c.DeckVersion is not null
                && c.Type is CardType.Attack or CardType.Skill or CardType.Power
                && !DownfallEcho.IsEcho(c))
            .ToList();
        if (candidates.Count == 0)
            return;

        var chosen = candidates[Owner.RunState.Rng.CombatCardGeneration.NextInt(candidates.Count)];
        var echo = DownfallEcho.MakeEcho(chosen);
        if (echo is null)
            return;

        if (!echo.EnergyCost.CostsX && echo.EnergyCost.Canonical >= 0)
        {
            echo.EnergyCost.SetThisTurnOrUntilPlayed(0, reduceOnly: true);
        }

        Flash();
        await CardPileCmd.AddGeneratedCardToCombat(echo, PileType.Hand, player);
    }
}

public sealed class ConfusingCodex : SneckoRelic, ISneckoOverflowListener
{
    public const int OverflowThreshold = 3;

    private int _overflowCount;

    [SavedProperty]
    public int OverflowCount
    {
        get => _overflowCount;
        set
        {
            AssertMutable();
            _overflowCount = value;
            InvokeDisplayAmountChanged();
        }
    }

    public override RelicRarity Rarity => RelicRarity.Rare;
    public override bool ShowCounter => true;
    public override int DisplayAmount => _overflowCount;

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new IntVar("Threshold", OverflowThreshold),
        new PowerVar<WeakPower>(1m),
        new PowerVar<VulnerablePower>(1m)
    ];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        SneckoCard.OverflowHoverTip,
        HoverTipFactory.FromPower<WeakPower>(),
        HoverTipFactory.FromPower<VulnerablePower>()
    ];

    public async Task OnOverflowTriggeredAsync(PlayerChoiceContext choiceContext, SneckoCard source)
    {
        if (!Owner.Creature.IsAlive
            || CombatManager.Instance.IsOverOrEnding
            || Owner.Creature.CombatState is not { } combatState)
        {
            return;
        }

        OverflowCount++;
        if (OverflowCount < OverflowThreshold)
            return;

        OverflowCount = 0;
        var enemies = combatState.HittableEnemies.Where(e => e.IsAlive).ToList();
        if (enemies.Count == 0)
            return;

        var target = enemies[Owner.RunState.Rng.CombatTargets.NextInt(enemies.Count)];
        Flash();
        await PowerCmd.Apply<WeakPower>(choiceContext, target, DynamicVars.Weak.BaseValue, Owner.Creature, null);
        if (target.IsAlive && !CombatManager.Instance.IsOverOrEnding)
        {
            await PowerCmd.Apply<VulnerablePower>(choiceContext, target, DynamicVars.Vulnerable.BaseValue, Owner.Creature, null);
        }
    }
}

public sealed class LoadedDie : SneckoRelic, ISneckoMuddleListener
{
    public override RelicRarity Rarity => RelicRarity.Common;

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new BlockVar(1m, ValueProp.Unpowered)
    ];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        SneckoCard.MuddleHoverTip,
        HoverTipFactory.Static(StaticHoverTip.Block)
    ];

    public async Task OnCardMuddledAsync(PlayerChoiceContext choiceContext, CardModel card)
    {
        if (!Owner.Creature.IsAlive || CombatManager.Instance.IsOverOrEnding)
            return;

        Flash();
        await CreatureCmd.GainBlock(Owner.Creature, DynamicVars.Block, null);
    }
}

public sealed class RareBoosterPack : SneckoRelic
{
    public override RelicRarity Rarity => RelicRarity.Shop;
    public override bool HasUponPickupEffect => true;

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new CardsVar(3)
    ];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        SneckoCard.OffclassHoverTip
    ];

    public override async Task AfterObtained()
    {
        Flash();
        await SneckoOffclass.OfferOffclassDeckChoiceAsync(
            Owner,
            DynamicVars.Cards.IntValue,
            c => c.Rarity == CardRarity.Rare,
            rng: Owner.PlayerRng.NonCombatGeneration);
    }
}

public sealed class SealOfApproval : SneckoRelic
{
    public override RelicRarity Rarity => RelicRarity.Common;
    public override bool HasUponPickupEffect => true;

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new CardsVar(5)
    ];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        SneckoCard.OffclassHoverTip
    ];

    public override async Task AfterObtained()
    {
        Flash();
        await SneckoOffclass.OfferOffclassDeckChoiceAsync(
            Owner,
            DynamicVars.Cards.IntValue,
            c => c.Type == CardType.Power && c.Rarity == CardRarity.Uncommon,
            rng: Owner.PlayerRng.NonCombatGeneration,
            selectionPrompt: new LocString("relics", "DOWNFALL-SEAL_OF_APPROVAL.selectionScreenPrompt"));
    }
}

public sealed class SleevedAce : SneckoRelic
{
    public override RelicRarity Rarity => RelicRarity.Uncommon;

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromCard<MarkedCard>(upgrade: true)
    ];

    public override async Task AfterPlayerTurnStart(PlayerChoiceContext choiceContext, Player player)
    {
        if (player != Owner
            || Owner.Creature.CombatState is not { } combatState
            || combatState.RoundNumber != 1
            || !Owner.Creature.IsAlive
            || CombatManager.Instance.IsOverOrEnding)
        {
            return;
        }

        Flash();
        var card = combatState.CreateCard<MarkedCard>(Owner);
        CardCmd.Upgrade(card);
        await CardPileCmd.AddGeneratedCardToCombat(card, PileType.Hand, player);
    }
}

public sealed class SneckoSoul : SneckoRelic
{
    public override RelicRarity Rarity => RelicRarity.Starter;

    public override RelicModel GetUpgradeReplacement() => ModelDb.Relic<SuperSneckoSoul>();

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromCard<SoulRoll>()
    ];

    public override async Task AfterPlayerTurnStart(PlayerChoiceContext choiceContext, Player player)
    {
        if (player != Owner
            || !Owner.Creature.IsAlive
            || CombatManager.Instance.IsOverOrEnding
            || Owner.Creature.CombatState is not { RoundNumber: 1 } combatState)
            return;

        Flash();
        var soulRoll = combatState.CreateCard<SoulRoll>(Owner);
        await CardPileCmd.AddGeneratedCardToCombat(soulRoll, PileType.Hand, Owner);
    }
}

public sealed class SuperSneckoSoul : SneckoRelic
{
    private bool _nextTurnDraws;

    public override RelicRarity Rarity => RelicRarity.Starter;

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromCard<SoulRoll>(),
        SneckoCard.MuddleHoverTip
    ];

    protected override void DeepCloneFields()
    {
        base.DeepCloneFields();
        _nextTurnDraws = false;
    }

    public override async Task AfterObtained()
    {
        if (Owner.Relics.OfType<SneckoSoul>().FirstOrDefault() is { } oldSoul)
        {
            await RelicCmd.Remove(oldSoul);
        }
        _nextTurnDraws = false;
    }

    public override Task BeforeCombatStart()
    {
        _nextTurnDraws = false;
        return Task.CompletedTask;
    }

    public override Task AfterCombatEnd(CombatRoom room)
    {
        _nextTurnDraws = false;
        return Task.CompletedTask;
    }

    public override async Task AfterPlayerTurnStart(PlayerChoiceContext choiceContext, Player player)
    {
        if (player != Owner
            || !Owner.Creature.IsAlive
            || CombatManager.Instance.IsOverOrEnding
            || Owner.Creature.CombatState is not { } combatState)
            return;

        Flash();
        if (!_nextTurnDraws)
        {
            _nextTurnDraws = true;
            var soulRoll = combatState.CreateCard<SoulRoll>(Owner);
            await CardPileCmd.AddGeneratedCardToCombat(soulRoll, PileType.Hand, Owner);
        }
        else
        {
            _nextTurnDraws = false;
            var drawn = (await CardPileCmd.Draw(choiceContext, 1m, Owner)).ToList();
            foreach (var card in drawn)
            {
                await SneckoMechanics.MuddleAsync(choiceContext, Owner, card);
            }
        }
    }
}

public sealed class UnknownEgg : SneckoRelic
{
    public override RelicRarity Rarity => RelicRarity.Rare;
    public override bool HasUponPickupEffect => true;

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new CardsVar(2)
    ];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        SneckoCard.OffclassHoverTip
    ];

    public override Task AfterObtained()
    {
        var upgradable = PileType.Deck.GetPile(Owner).Cards
            .Where(c => SneckoOffclass.IsOffclass(c, Owner) && c.IsUpgradable)
            .ToList()
            .StableShuffle(Owner.PlayerRng.NonCombatGeneration)
            .Take(DynamicVars.Cards.IntValue)
            .ToList();

        if (upgradable.Count > 0)
        {
            Flash();
            foreach (var card in upgradable)
            {
                CardCmd.Upgrade(card);
            }
        }

        return Task.CompletedTask;
    }

    public override bool TryModifyCardRewardOptionsLate(
        Player player,
        List<CardCreationResult> cardRewards,
        CardCreationOptions options)
    {
        if (player != Owner || options.Flags.HasFlag(CardCreationFlags.NoHookUpgrades))
            return false;

        return UpgradeOffclassResults(cardRewards);
    }

    public override void ModifyMerchantCardCreationResults(Player player, List<CardCreationResult> cards)
    {
        if (player == Owner)
        {
            UpgradeOffclassResults(cards);
        }
    }

    public override bool TryModifyCardBeingAddedToDeck(CardModel card, out CardModel? newCard)
    {
        newCard = null;
        if (card.Owner != Owner
            || !SneckoOffclass.IsOffclass(card, Owner)
            || !card.IsUpgradable
            || card.CurrentUpgradeLevel >= 1)
        {
            return false;
        }

        newCard = Owner.RunState.CloneCard(card);
        CardCmd.Upgrade(newCard, CardPreviewStyle.None);
        return true;
    }

    private bool UpgradeOffclassResults(List<CardCreationResult> cards)
    {
        bool modified = false;
        foreach (var result in cards)
        {
            var card = result.Card;
            if (SneckoOffclass.IsOffclass(card, Owner)
                && card.IsUpgradable
                && card.CurrentUpgradeLevel < 1)
            {
                var upgraded = Owner.RunState.CloneCard(card);
                CardCmd.Upgrade(upgraded, CardPreviewStyle.None);
                result.ModifyCard(upgraded, this);
                modified = true;
            }
        }
        return modified;
    }
}
