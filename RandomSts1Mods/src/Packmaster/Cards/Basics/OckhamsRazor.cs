using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using Packmaster.Powers;

namespace Packmaster.Cards.Basics;

public sealed class OckhamsRazor()
    : PackmasterCard(1, CardType.Power, CardRarity.Uncommon, TargetType.Self)
{
    protected override string PortraitKey => "ockhams_razor";

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new PowerVar<OckhamsPower>(2m)
    ];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        await PowerCmd.Apply<OckhamsPower>(
            choiceContext,
            Owner.Creature,
            DynamicVars["OckhamsPower"].BaseValue,
            Owner.Creature,
            this);
    }

    protected override void OnUpgrade()
    {
        DynamicVars["OckhamsPower"].UpgradeValueBy(1m);
    }
}
