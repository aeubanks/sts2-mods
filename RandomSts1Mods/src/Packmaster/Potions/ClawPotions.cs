using BaseLib.Abstracts;
using BaseLib.Utils;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Potions;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.PotionPools;
using Packmaster.Cards.Claw;
using Packmaster.Character;
using Packmaster.Core;

namespace Packmaster.Potions;

[Pool(typeof(TokenPotionPool))]
public abstract class PackmasterTokenPotion : CustomPotionModel
{
    protected abstract string IconKey { get; }

    public override PotionRarity Rarity => PotionRarity.Token;
    public override PotionUsage Usage => PotionUsage.CombatOnly;
    public override TargetType TargetType => TargetType.AnyPlayer;

    public override string CustomPackedImagePath => $"res://Packmaster/images/potions/{IconKey}.png";
    public override string CustomPackedOutlinePath => $"res://Packmaster/images/potions/{IconKey}_outline.png";
}

public sealed class AttackPotionButClaw : PackmasterTokenPotion
{
    protected override string IconKey => "attack_potion_but_claw";

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new CardsVar(1)
    ];

    public override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromCard<GhostClaw>()
    ];

    protected override async Task OnUse(PlayerChoiceContext choiceContext, Creature? target)
    {
        PotionModel.AssertValidForTargetedPotion(target);
        var player = target!.Player!;
        var combatState = player.Creature.CombatState;
        if (combatState is null)
            return;

        var attackPool = ModelDb.CardPool<PackmasterCardPool>().AllCards
            .Where(c => c.CanBeGeneratedInCombat && c.Type == CardType.Attack && c.Rarity is CardRarity.Common or CardRarity.Uncommon or CardRarity.Rare)
            .ToList();
        if (attackPool.Count == 0)
            return;

        var rng = player.RunState.Rng.CombatCardGeneration;
        var offered = new List<CardModel>();
        var usedIds = new HashSet<ModelId>();
        int guard = 0;
        while (offered.Count < 3 && usedIds.Count < attackPool.Count && guard++ < 60)
        {
            var pick = attackPool[rng.NextInt(attackPool.Count)];
            if (usedIds.Add(pick.Id))
            {
                var card = combatState.CreateCard(pick, player);
                PackmasterCardModifiers.AddClawTag(card);
                PackmasterCardModifiers.AddMakeGhostClawModifier(card, 1);
                offered.Add(card);
            }
        }

        if (offered.Count == 0)
            return;

        var chosen = await CardSelectCmd.FromChooseACardScreen(choiceContext, offered, player, canSkip: false);
        if (chosen is null)
            return;

        int copies = DynamicVars.Cards.IntValue;
        for (int i = 0; i < copies; i++)
        {
            var copy = i == 0 ? chosen : (CardModel)chosen.MutableClone();
            PackmasterCardModifiers.CopyModifiers(chosen, copy);
            if (!copy.EnergyCost.CostsX)
            {
                copy.EnergyCost.SetThisTurn(0, reduceOnly: true);
            }
            await CardPileCmd.AddGeneratedCardToCombat(copy, PileType.Hand, player);
        }
    }
}

public sealed class ClawPowerPotion : PackmasterTokenPotion
{
    protected override string IconKey => "claw_power_potion";

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new IntVar("Sharpen", 2m)
    ];

    protected override Task OnUse(PlayerChoiceContext choiceContext, Creature? target)
    {
        PotionModel.AssertValidForTargetedPotion(target);
        var player = target!.Player!;
        if (player.PlayerCombatState is not { } pcs)
            return Task.CompletedTask;

        foreach (var card in pcs.Hand.Cards)
        {
            if (card.Type == CardType.Attack && !PackmasterCardModifiers.IsClawCard(card))
            {
                PackmasterCardModifiers.AddClawTag(card);
            }
        }

        PackmasterCardModifiers.SharpenClaws(player, DynamicVars["Sharpen"].IntValue);
        return Task.CompletedTask;
    }
}

public sealed class DrawClawsPotion : PackmasterTokenPotion
{
    protected override string IconKey => "draw_claws_potion";

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new CardsVar(3)
    ];

    protected override async Task OnUse(PlayerChoiceContext choiceContext, Creature? target)
    {
        PotionModel.AssertValidForTargetedPotion(target);
        var player = target!.Player!;
        var drawn = await CardPileCmd.Draw(choiceContext, DynamicVars.Cards.BaseValue, player);
        int extraDraws = drawn.Count(PackmasterCardModifiers.IsClawCard);
        if (extraDraws > 0)
        {
            await CardPileCmd.Draw(choiceContext, extraDraws, player);
        }
    }
}

public sealed class GenerateClawsPotion : PackmasterTokenPotion
{
    protected override string IconKey => "generate_claws_potion";

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new CardsVar(3)
    ];

    public override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromCard<PMClaw>()
    ];

    protected override async Task OnUse(PlayerChoiceContext choiceContext, Creature? target)
    {
        PotionModel.AssertValidForTargetedPotion(target);
        var player = target!.Player!;
        var combatState = player.Creature.CombatState;
        if (combatState is null)
            return;

        int count = DynamicVars.Cards.IntValue;
        for (int i = 0; i < count; i++)
        {
            var claw = combatState.CreateCard<PMClaw>(player);
            await CardPileCmd.AddGeneratedCardToCombat(claw, PileType.Hand, player);
        }
    }
}
