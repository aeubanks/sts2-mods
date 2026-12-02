using MegaCrit.Sts2.Core.CardSelection;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using Packmaster.Core;

namespace Packmaster.Cards.Basics;

public sealed class BackToBasic()
    : PackmasterCard(0, CardType.Skill, CardRarity.Rare, TargetType.Self)
{
    private bool _exhaustThisPlay;

    protected override string PortraitKey => "back_to_basic";

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromKeyword(CardKeyword.Exhaust)
    ];

    protected override void DeepCloneFields()
    {
        base.DeepCloneFields();
        _exhaustThisPlay = false;
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        _exhaustThisPlay = false;
        if (Owner.PlayerCombatState is not { } pcs || pcs.DiscardPile.IsEmpty)
            return;

        var prefs = new CardSelectorPrefs(SelectionScreenPrompt, 1);
        var selected = (await CardSelectCmd.FromSimpleGrid(choiceContext, pcs.DiscardPile.Cards.ToList(), Owner, prefs)).ToList();
        if (selected.Count == 0)
            return;

        var picked = selected[0];
        await CardPileCmd.Add(picked, PileType.Hand);
        if (!PackmasterCardModifiers.IsBasicCard(picked))
        {
            _exhaustThisPlay = true;
        }
    }

    public override async Task AfterCardPlayed(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (cardPlay.Card == this && _exhaustThisPlay)
        {
            _exhaustThisPlay = false;
            if (Pile?.Type != PileType.Exhaust)
            {
                await CardCmd.Exhaust(choiceContext, this);
            }
        }
    }

    protected override void OnUpgrade()
    {
        AddKeyword(CardKeyword.Retain);
    }
}
