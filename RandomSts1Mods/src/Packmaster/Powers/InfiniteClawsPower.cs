using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using Packmaster.Cards.Claw;

namespace Packmaster.Powers;

public sealed class InfiniteClawsPower : PackmasterPower
{
    protected override string IconKey => "infinite_claws";

    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Counter;

    public override async Task AfterPlayerTurnStart(PlayerChoiceContext choiceContext, Player player)
    {
        if (player.Creature != Owner || Amount <= 0 || CombatManager.Instance.IsOverOrEnding)
            return;

        Flash();
        for (int i = 0; i < Amount; i++)
        {
            var ghost = CombatState.CreateCard<GhostClaw>(player);
            await CardPileCmd.AddGeneratedCardToCombat(ghost, PileType.Hand, player);
        }
    }
}
