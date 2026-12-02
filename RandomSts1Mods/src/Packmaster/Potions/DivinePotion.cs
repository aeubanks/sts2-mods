using Downfall.Core;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;

namespace Packmaster.Potions;

public sealed class DivinePotion : PackmasterTokenPotion
{
    protected override string IconKey => "divine_potion";

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new IntVar("TempHp", 8m)
    ];

    public override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromPower<DownfallTempHpPower>()
    ];

    protected override async Task OnUse(PlayerChoiceContext choiceContext, Creature? target)
    {
        PotionModel.AssertValidForTargetedPotion(target);
        await PowerCmd.Apply<DownfallTempHpPower>(
            choiceContext,
            target!,
            DynamicVars["TempHp"].BaseValue,
            target,
            null);
    }
}
