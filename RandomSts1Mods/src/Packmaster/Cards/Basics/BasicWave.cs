using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Models;
using Packmaster.Core;

namespace Packmaster.Cards.Basics;

public sealed class BasicWave()
    : PackmasterCard(1, CardType.Skill, CardRarity.Common, TargetType.AnyEnemy), IBasicCard
{
    protected override string PortraitKey => "basic_wave";

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromCard<PackmasterDefend>(IsUpgraded),
        HoverTipFactory.FromCard<PackmasterStrike>(IsUpgraded)
    ];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (CombatState is null)
            return;

        var defend = CombatState.CreateCard<PackmasterDefend>(Owner);
        var strike = CombatState.CreateCard<PackmasterStrike>(Owner);
        if (CurrentUpgradeLevel > 0)
        {
            PackmasterCardModifiers.ForceUpgrade(defend, CurrentUpgradeLevel);
            PackmasterCardModifiers.ForceUpgrade(strike, CurrentUpgradeLevel);
        }

        await CardCmd.AutoPlay(choiceContext, defend, null);
        if (cardPlay.Target is { IsAlive: true })
        {
            await CardCmd.AutoPlay(choiceContext, strike, cardPlay.Target);
        }
    }

    protected override void OnUpgrade()
    {
        // Upgrade level scales the generated Defend and Strike played by BasicWave.
    }
}
