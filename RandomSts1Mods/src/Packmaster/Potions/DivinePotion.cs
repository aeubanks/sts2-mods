using Downfall.Core;

namespace Packmaster.Potions;

public sealed class DivinePotion : PackmasterTokenPotion
{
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
