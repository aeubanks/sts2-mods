using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Saves.Runs;
using Packmaster.Powers;

namespace Packmaster.Cards.BardInspire;

public sealed class MagnumOpus()
    : PackmasterCard(2, CardType.Skill, CardRarity.Rare, TargetType.Self)
{
    private const int BaseInspiration = 25;
    private int _extraInspiration;

    protected override string PortraitKey => "magnum_opus";

    public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Exhaust];

    [SavedProperty]
    public int ExtraInspiration
    {
        get => _extraInspiration;
        set
        {
            AssertMutable();
            _extraInspiration = value;
            SyncInspirationVar();
        }
    }

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new IntVar("Inspiration", BaseInspiration),
        new IntVar("Increase", 25m)
    ];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromPower<InspirationPower>()
    ];

    private void SyncInspirationVar()
    {
        if (DynamicVars.ContainsKey("Inspiration"))
        {
            DynamicVars["Inspiration"].BaseValue = BaseInspiration + _extraInspiration;
        }
    }

    protected override void DeepCloneFields()
    {
        base.DeepCloneFields();
        SyncInspirationVar();
    }

    public override Task AfterCardEnteredCombat(CardModel card)
    {
        if (card == this)
        {
            SyncInspirationVar();
        }
        return Task.CompletedTask;
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        SyncInspirationVar();
        int currentInspiration = DynamicVars["Inspiration"].IntValue;
        int increase = DynamicVars["Increase"].IntValue;

        await InspirationPower.ApplyAsync(
            choiceContext,
            Owner.Creature,
            1,
            currentInspiration,
            Owner.Creature,
            this);

        ExtraInspiration += increase;
        if (DeckVersion is MagnumOpus deckCopy)
        {
            deckCopy.ExtraInspiration += increase;
        }
    }

    protected override void OnUpgrade()
    {
        EnergyCost.UpgradeBy(-1);
    }
}
