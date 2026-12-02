using MegaCrit.Sts2.Core.CardSelection;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using Packmaster.Core;

namespace Packmaster.Cards.Claw;

public sealed class MutateClaw()
    : PackmasterCard(0, CardType.Skill, CardRarity.Rare, TargetType.Self), IClawCard
{
    protected override string PortraitKey => "mutate_claw";

    public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Exhaust];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromCard<GhostClaw>()
    ];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (Owner.PlayerCombatState is not { } pcs)
            return;

        var attacksInHand = pcs.Hand.Cards.Where(c => c.Type == CardType.Attack).ToList();
        if (attacksInHand.Count == 0)
            return;

        var prefs = new CardSelectorPrefs(SelectionScreenPrompt, 1);
        var selected = (await CardSelectCmd.FromHand(choiceContext, Owner, prefs, c => c.Type == CardType.Attack, this)).ToList();
        foreach (var card in selected)
        {
            PackmasterCardModifiers.AddClawTag(card);
            PackmasterCardModifiers.AddMakeGhostClawModifier(card, 1);
        }
    }

    protected override void OnUpgrade()
    {
        RemoveKeyword(CardKeyword.Exhaust);
    }
}
