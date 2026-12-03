using MegaCrit.Sts2.Core.CardSelection;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.ValueProps;

namespace Packmaster.Cards.Strikes;

public sealed class DifferentStrikes()
    : PackmasterCard(1, CardType.Attack, CardRarity.Rare, TargetType.AnyEnemy)
{
    protected override string PortraitKey => "different_strikes";

    protected override HashSet<CardTag> CanonicalTags => [CardTag.Strike];

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new DamageVar(6m, ValueProp.Move)
    ];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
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

        if (CombatState is null || Owner.PlayerCombatState is not { } pcs)
            return;

        if (!pcs.Hand.IsEmpty)
        {
            var prefs = new CardSelectorPrefs(CardSelectorPrefs.ExhaustSelectionPrompt, 1);
            var toExhaust = await CardSelectCmd.FromHand(choiceContext, Owner, prefs, null, this);
            foreach (var card in toExhaust)
            {
                await CardCmd.Exhaust(choiceContext, card);
            }
        }

        var strikePool = ModelDb.AllCards
            .Where(c => c.CanBeGeneratedInCombat
                && c.Tags.Contains(CardTag.Strike)
                && c.Rarity is CardRarity.Common or CardRarity.Uncommon or CardRarity.Rare)
            .OrderBy(c => c.Id.Entry, StringComparer.Ordinal)
            .ToList();

        CardModel created;
        if (strikePool.Count > 0)
        {
            var picked = Owner.RunState.Rng.CombatCardGeneration.NextItem(strikePool)!;
            created = CombatState.CreateCard(picked, Owner);
        }
        else
        {
            created = CombatState.CreateCard<PackmasterStrike>(Owner);
        }

        if (IsUpgraded && created.CurrentUpgradeLevel < created.MaxUpgradeLevel)
        {
            CardCmd.Upgrade(created);
        }
        if (!created.EnergyCost.CostsX && created.EnergyCost.GetWithModifiers(CostModifiers.All) > 0)
        {
            created.EnergyCost.AddThisCombat(-1, reduceOnly: true);
        }
        if (!created.Keywords.Contains(CardKeyword.Exhaust))
        {
            CardCmd.ApplyKeyword(created, CardKeyword.Exhaust);
        }

        await CardPileCmd.AddGeneratedCardToCombat(created, PileType.Hand, Owner);
    }

    protected override void OnUpgrade()
    {
        DynamicVars.Damage.UpgradeValueBy(3m);
    }
}
