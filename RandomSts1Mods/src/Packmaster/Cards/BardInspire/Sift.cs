using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization.DynamicVars;

namespace Packmaster.Cards.BardInspire;

public sealed class Sift()
    : PackmasterCard(1, CardType.Skill, CardRarity.Common, TargetType.Self)
{
    protected override string PortraitKey => "sift";

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new CardsVar(1)
    ];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.ForEnergy(this)
    ];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        var drawn = await CardPileCmd.Draw(choiceContext, DynamicVars.Cards.BaseValue, Owner);
        foreach (var card in drawn)
        {
            if (card.EnergyCost.CostsX)
            {
                int currentEnergy = Owner.PlayerCombatState?.Energy ?? 0;
                if (currentEnergy > 0)
                {
                    await PlayerCmd.GainEnergy(currentEnergy, Owner);
                }
            }
            else
            {
                int cost = card.EnergyCost.GetWithModifiers(CostModifiers.All);
                if (cost > 0)
                {
                    await PlayerCmd.GainEnergy(cost, Owner);
                }
            }
        }

        if (IsUpgraded)
        {
            await CardPileCmd.Draw(choiceContext, DynamicVars.Cards.BaseValue, Owner);
        }
    }

    protected override void OnUpgrade()
    {
        // Upgraded Sift draws an additional card after gaining energy.
    }
}
