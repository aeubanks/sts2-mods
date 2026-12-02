using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using Packmaster.Powers;

namespace Packmaster.Cards.BardInspire;

public sealed class SplendidForm()
    : PackmasterCard(3, CardType.Power, CardRarity.Rare, TargetType.Self)
{
    protected override string PortraitKey => "splendid_form";

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new IntVar("Inspiration", 100m)
    ];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromPower<InspirationPower>()
    ];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        await SplendidFormPower.ApplyAsync(
            choiceContext,
            Owner.Creature,
            1,
            DynamicVars["Inspiration"].IntValue,
            Owner.Creature,
            this);
    }

    protected override void OnUpgrade()
    {
        DynamicVars["Inspiration"].UpgradeValueBy(100m);
    }
}
