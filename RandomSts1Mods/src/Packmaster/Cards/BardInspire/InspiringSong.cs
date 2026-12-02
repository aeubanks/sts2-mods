using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models.Orbs;
using Packmaster.Powers;

namespace Packmaster.Cards.BardInspire;

public sealed class InspiringSong()
    : PackmasterCard(1, CardType.Skill, CardRarity.Common, TargetType.Self)
{
    protected override string PortraitKey => "inspiring_song";

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new IntVar("Orbs", 1m),
        new IntVar("Inspiration", 50m)
    ];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromOrb<FrostOrb>(),
        HoverTipFactory.FromPower<InspirationPower>()
    ];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        int toChannel = DynamicVars["Orbs"].IntValue;
        for (int i = 0; i < toChannel; i++)
        {
            await OrbCmd.Channel<FrostOrb>(choiceContext, Owner);
        }

        int channeledCount = Owner.PlayerCombatState?.OrbQueue.Orbs.Count ?? 0;
        if (channeledCount > 0)
        {
            await InspirationPower.ApplyAsync(
                choiceContext,
                Owner.Creature,
                channeledCount,
                DynamicVars["Inspiration"].IntValue,
                Owner.Creature,
                this);
        }
    }

    protected override void OnUpgrade()
    {
        DynamicVars["Inspiration"].UpgradeValueBy(25m);
    }
}
