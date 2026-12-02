using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Entities.Relics;
using MegaCrit.Sts2.Core.Entities.RestSite;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using Packmaster.Cards.Gems;

namespace Packmaster.Relics;

public sealed class HandyHaversack : PackmasterRelic
{
    protected override string IconKey => "handy_haversack";

    public override RelicRarity Rarity => RelicRarity.Starter;

    public override RelicModel GetUpgradeReplacement() => ModelDb.Relic<BagOfHolding>();

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new EnergyVar(1),
        new CardsVar(1)
    ];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.ForEnergy(this)
    ];

    public override decimal ModifyHandDraw(Player player, decimal count)
    {
        if (player != Owner || Owner.Creature.CombatState?.RoundNumber != 1)
        {
            return count;
        }
        return count + DynamicVars.Cards.BaseValue;
    }

    public override async Task AfterSideTurnStart(CombatSide side, IReadOnlyList<Creature> participants, ICombatState combatState)
    {
        if (participants.Contains(Owner.Creature) && combatState.RoundNumber == 1)
        {
            Flash();
            await PlayerCmd.GainEnergy(DynamicVars.Energy.BaseValue, Owner);
        }
    }

    public override bool TryModifyRestSiteOptions(Player player, ICollection<RestSiteOption> options)
    {
        if (player != Owner)
            return false;
        if (!player.Deck.Cards.Any(c => c is PackmasterGemCard))
            return false;
        if (options.OfType<PackmasterSocketGemRestSiteOption>().Any())
            return false;

        options.Add(new PackmasterSocketGemRestSiteOption(player));
        return true;
    }
}
