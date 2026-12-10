using Downfall.Core;
using Godot;

namespace Downfall.Awakened;

public sealed class AwakenedCardPool : CustomCardPoolModel
{
    public override string Title => TheAwakenedOne.CharacterId;

    public override string BigEnergyIconPath => "res://Downfall/images/awakened/charui/big_energy.png";
    public override string TextEnergyIconPath => "res://Downfall/images/awakened/charui/text_energy.png";

    public override Color ShaderColor => TheAwakenedOne.CharacterColor;
    public override Color DeckEntryCardColor => TheAwakenedOne.CharacterColor;

    public override bool IsColorless => false;
}

[Pool(typeof(AwakenedPotionPool))]
public abstract class AwakenedPotion : DownfallPotion
{
    protected override string CharacterKey => TheAwakenedOne.CharKey;

    protected async Task AddRandomPowerToHandAsync()
    {
        if (Owner.Creature.CombatState is not { } combatState)
            return;

        var powers = Owner.Character.CardPool.AllCards
            .Where(c => c.Type == CardType.Power
                && c.CanBeGeneratedInCombat
                && c.Rarity is CardRarity.Common or CardRarity.Uncommon or CardRarity.Rare)
            .ToList();

        if (powers.Count == 0)
            return;

        var chosen = powers[Owner.RunState.Rng.CombatCardGeneration.NextInt(powers.Count)];
        var card = combatState.CreateCard(chosen, Owner);
        if (!card.EnergyCost.CostsX)
        {
            card.SetToFreeThisTurn();
        }
        await CardPileCmd.AddGeneratedCardToCombat(card, PileType.Hand, Owner);
    }
}

public sealed class AwakenedPotionPool : CustomPotionPoolModel
{
    public override Color LabOutlineColor => TheAwakenedOne.CharacterColor;

    public override string BigEnergyIconPath => "res://Downfall/images/awakened/charui/big_energy.png";
    public override string TextEnergyIconPath => "res://Downfall/images/awakened/charui/text_energy.png";
}

public abstract class AwakenedPower : DownfallPower
{
    protected override string CharacterKey => TheAwakenedOne.CharKey;
}

[Pool(typeof(AwakenedRelicPool))]
public abstract class AwakenedRelic : DownfallRelic
{
    protected override string CharacterKey => TheAwakenedOne.CharKey;

    public override async Task AfterCardPlayed(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (cardPlay.Card.Owner == Owner
            && cardPlay.Card.Type == CardType.Power
            && Owner.Creature.CombatState is { } combatState)
        {
            await AwakenedSpellbook.TryCheckAwakeningAsync(combatState, Owner, choiceContext);
        }
        await base.AfterCardPlayed(choiceContext, cardPlay);
    }
}

public sealed class AwakenedRelicPool : CustomRelicPoolModel
{
    public override Color LabOutlineColor => TheAwakenedOne.CharacterColor;

    public override string BigEnergyIconPath => "res://Downfall/images/awakened/charui/big_energy.png";
    public override string TextEnergyIconPath => "res://Downfall/images/awakened/charui/text_energy.png";
}
