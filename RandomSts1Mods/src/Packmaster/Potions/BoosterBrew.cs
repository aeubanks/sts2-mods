using Godot;
using Packmaster.Cards;
using Packmaster.Character;
using Packmaster.Packs;

namespace Packmaster.Potions;

[Pool(typeof(TokenCardPool))]
public sealed class BoosterPackChoice()
    : PackmasterCard(-1, CardType.Skill, CardRarity.Token, TargetType.None, showInCardLibrary: false)
{
    private PackDefinition? _pack;

    public PackDefinition? Pack => _pack;

    protected override string PortraitKey => "cardistry";

    public override string Title =>
        _pack is not null && _pack.Title.Exists() ? _pack.Title.GetFormattedText() : base.Title;

    public override string PortraitPath =>
        _pack is not null && ResourceLoader.Exists(_pack.IconPath) ? _pack.IconPath : base.PortraitPath;

    public override string CustomPortraitPath =>
        _pack is not null && ResourceLoader.Exists(_pack.IconPath) ? _pack.IconPath : base.CustomPortraitPath;

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new StringVar("PackDescription", string.Empty),
        new CardsVar(5)
    ];

    public void Configure(PackDefinition pack, int cardCount)
    {
        _pack = pack;
        string desc = pack.Description.Exists() ? pack.Description.GetFormattedText() : pack.Id;
        ((StringVar)DynamicVars["PackDescription"]).StringValue = desc;
        DynamicVars.Cards.BaseValue = cardCount;
    }

    public override IEnumerable<LocString> GetTypeModifiers()
    {
        var plaque = new LocString("gameplay_ui", "PACKMASTER-PACK_CHOICE_TYPE");
        return plaque.Exists() ? [plaque] : [];
    }
}

public sealed class BoosterBrew : PackmasterPotion
{
    private const int PackChoiceCount = 3;

    public override PotionRarity Rarity => PotionRarity.Uncommon;
    public override PotionUsage Usage => PotionUsage.CombatOnly;
    public override TargetType TargetType => TargetType.AnyPlayer;

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new CardsVar(5)
    ];

    protected override async Task OnUse(PlayerChoiceContext choiceContext, Creature? target)
    {
        PotionModel.AssertValidForTargetedPotion(target);
        var player = target!.Player!;
        var combatState = player.Creature.CombatState;
        if (combatState is null)
            return;

        var rng = player.RunState.Rng.CombatCardGeneration;
        var cardsByPack = ModelDb.CardPool<PackmasterCardPool>().AllCards
            .Where(c => c.CanBeGeneratedInCombat)
            .Select(c => (Card: c, Pack: PackRegistry.GetForCard(c)))
            .Where(x => x.Pack is not null)
            .GroupBy(x => x.Pack!)
            .OrderBy(g => g.Key.Id, StringComparer.Ordinal)
            .Select(g => (
                Pack: g.Key,
                Cards: g.Select(x => x.Card).OrderBy(c => c.Id.Entry, StringComparer.Ordinal).ToList()))
            .ToList();

        if (cardsByPack.Count == 0)
            return;

        int count = DynamicVars.Cards.IntValue;
        var offered = new List<(BoosterPackChoice Choice, List<CardModel> Cards)>();
        int choicesToOffer = Math.Min(PackChoiceCount, cardsByPack.Count);
        for (int i = 0; i < choicesToOffer; i++)
        {
            int idx = rng.NextInt(cardsByPack.Count);
            var (pack, cards) = cardsByPack[idx];
            cardsByPack.RemoveAt(idx);
            var choice = combatState.CreateCard<BoosterPackChoice>(player);
            choice.Configure(pack, count);
            offered.Add((choice, cards));
        }

        var picked = await CardSelectCmd.FromChooseACardScreen(
            choiceContext,
            offered.Select(o => (CardModel)o.Choice).ToList(),
            player,
            canSkip: false);

        var chosenCards = offered.FirstOrDefault(o => ReferenceEquals(o.Choice, picked)).Cards;
        if (chosenCards is null)
            return;

        var generated = new List<CardModel>(count);
        for (int i = 0; i < count; i++)
        {
            var canonical = chosenCards[rng.NextInt(chosenCards.Count)];
            var card = combatState.CreateCard(canonical, player);
            if (!card.EnergyCost.CostsX && card.EnergyCost.Canonical > 0)
            {
                card.EnergyCost.SetThisCombat(0);
            }
            generated.Add(card);
        }

        await CardPileCmd.AddGeneratedCardsToCombat(generated, PileType.Draw, player, CardPilePosition.Random);
    }
}
