using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Models;
using Packmaster.Core;
using Packmaster.Potions;

namespace Packmaster.Cards.Claw;

public sealed class Alclawmize()
    : PackmasterCard(1, CardType.Skill, CardRarity.Rare, TargetType.Self), IClawCard
{
    protected override string PortraitKey => "alclawmize";

    public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Exhaust];

    public override bool CanBeGeneratedInCombat => false;

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        PotionModel[] candidates =
        [
            ModelDb.Potion<AttackPotionButClaw>(),
            ModelDb.Potion<ClawPowerPotion>(),
            ModelDb.Potion<DrawClawsPotion>(),
            ModelDb.Potion<GenerateClawsPotion>()
        ];

        var chosen = Owner.RunState.Rng.CombatPotionGeneration.NextItem(candidates)!;
        await PotionCmd.TryToProcure(chosen.ToMutable(), Owner);
    }

    protected override void OnUpgrade()
    {
        EnergyCost.UpgradeBy(-1);
    }
}
