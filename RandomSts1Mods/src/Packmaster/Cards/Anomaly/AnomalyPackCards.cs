using BaseLib.Utils;
using MegaCrit.Sts2.Core.CardSelection;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.CardPools;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.ValueProps;
using Packmaster.Core;
using Packmaster.Powers;

namespace Packmaster.Cards.Anomaly;

// 1. Free Space — 1E Uncommon Skill: Ethereal (removed on upgrade). When drawn, discarded, exhausted, or played, draw 1 card.
public sealed class FreeSpace : PackmasterCard
{
    public FreeSpace() : base(1, CardType.Skill, CardRarity.Uncommon, TargetType.Self) { }

    public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Ethereal];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        await CardPileCmd.Draw(choiceContext, 1m, Owner);
    }

    public override async Task AfterCardDrawn(PlayerChoiceContext choiceContext, CardModel card, bool fromHandDraw)
    {
        if (card == this)
        {
            await CardPileCmd.Draw(choiceContext, 1m, Owner);
        }
    }

    public override async Task AfterCardDiscarded(PlayerChoiceContext choiceContext, CardModel card)
    {
        if (card == this && !CombatManager.Instance.IsOverOrEnding)
        {
            await CardPileCmd.Draw(choiceContext, 1m, Owner);
        }
    }

    public override async Task AfterCardExhausted(PlayerChoiceContext choiceContext, CardModel card, bool causedByEthereal)
    {
        if (card == this && !CombatManager.Instance.IsOverOrEnding)
        {
            await CardPileCmd.Draw(choiceContext, 1m, Owner);
        }
    }

    protected override void OnUpgrade() => RemoveKeyword(CardKeyword.Ethereal);
}

// 2. Golden Gun — 1E Uncommon Attack: Deal 50 (+14) dmg. Must be Loaded. Startup: shuffle Golden Round into Draw pile.
public sealed class GoldenGun : PackmasterCard, IGatedPlayCard
{
    public bool IsLoaded { get; private set; }
    private bool _startupDone;

    public GoldenGun() : base(1, CardType.Attack, CardRarity.Uncommon, TargetType.AnyEnemy) { }

    protected override IEnumerable<DynamicVar> CanonicalVars => [new DamageVar(50m, ValueProp.Move)];

    public void Load() => IsLoaded = true;
    public bool IsPlayAllowed() => IsLoaded;

    public override async Task AfterPlayerTurnStart(PlayerChoiceContext choiceContext, Player player)
    {
        if (!_startupDone && player == Owner && CombatState is { RoundNumber: 1 })
        {
            _startupDone = true;
            var round = CombatState.CreateCard<GoldenRound>(Owner);
            await CardPileCmd.AddGeneratedCardToCombat(round, PileType.Draw, Owner, CardPilePosition.Random);
        }
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        ArgumentNullException.ThrowIfNull(cardPlay.Target);
        IsLoaded = false;
        await DamageCmd.Attack(DynamicVars.Damage.BaseValue)
            .FromCard(this, cardPlay)
            .Targeting(cardPlay.Target)
            .WithHitFx("vfx/vfx_attack_blunt")
            .Execute(choiceContext);
    }

    protected override void OnUpgrade() => DynamicVars.Damage.UpgradeValueBy(14m);
}

// 3. Midnight Oil — 0E Uncommon Skill: Exhaust 1 random (chosen) card. Gain 1 Energy. While Exhausted, gain 1 Energy each turn.
public sealed class MidnightOil : PackmasterCard
{
    public MidnightOil() : base(0, CardType.Skill, CardRarity.Uncommon, TargetType.Self) { }

    protected override IEnumerable<DynamicVar> CanonicalVars => [new EnergyVar(1)];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (Owner.PlayerCombatState is { } pcs)
        {
            var hand = pcs.Hand.Cards.Where(c => c != this).ToList();
            if (hand.Count > 0)
            {
                CardModel? toExhaust;
                if (IsUpgraded)
                {
                    var prefs = new CardSelectorPrefs(new LocString("cards", $"{Id.Entry}.title"), 1);
                    toExhaust = (await CardSelectCmd.FromHand(choiceContext, Owner, prefs, null, this)).FirstOrDefault();
                }
                else
                {
                    toExhaust = hand[Owner.RunState.Rng.CombatCardSelection.NextInt(hand.Count)];
                }

                if (toExhaust is not null)
                {
                    await CardCmd.Exhaust(choiceContext, toExhaust);
                }
            }
        }

        await PlayerCmd.GainEnergy(DynamicVars.Energy.IntValue, Owner);
    }

    protected override void OnUpgrade() { }
}

// 4. Mind Over Matter — 2E Rare Power: (Innate.) Whenever you draw a card, gain 1 Block.
public sealed class MindOverMatter : PackmasterCard
{
    public MindOverMatter() : base(2, CardType.Power, CardRarity.Rare, TargetType.Self) { }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        await PowerCmd.Apply<MindOverMatterPower>(choiceContext, Owner.Creature, 1m, Owner.Creature, this);
    }

    protected override void OnUpgrade() => AddKeyword(CardKeyword.Innate);
}

// 5. Ritual Sight — 1E Common Skill: Gain 7 (+3) Block. Exhaust 1 card. Shuffle a copy of it into Draw pile.
public sealed class RitualSight : PackmasterCard
{
    public RitualSight() : base(1, CardType.Skill, CardRarity.Common, TargetType.Self) { }

    public override bool GainsBlock => true;
    protected override IEnumerable<DynamicVar> CanonicalVars => [new BlockVar(7m, ValueProp.Move)];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        await CreatureCmd.GainBlock(Owner.Creature, DynamicVars.Block, cardPlay);
        if (Owner.PlayerCombatState is not { } pcs || CombatState is null || pcs.Hand.Cards.Count == 0)
            return;

        var prefs = new CardSelectorPrefs(new LocString("cards", $"{Id.Entry}.title"), 1);
        var chosen = (await CardSelectCmd.FromHand(choiceContext, Owner, prefs, null, this)).FirstOrDefault();
        if (chosen is not null)
        {
            var copy = CombatState.CloneCard(chosen);
            await CardCmd.Exhaust(choiceContext, chosen);
            await CardPileCmd.AddGeneratedCardToCombat(copy, PileType.Draw, Owner, CardPilePosition.Random);
        }
    }

    protected override void OnUpgrade() => DynamicVars.Block.UpgradeValueBy(3m);
}

// 6. Sealed Sword — 6E Rare Skill: Exhaust. When Exhausted, shuffle Souleater Strike(+) into Draw pile.
public sealed class SealedSword : PackmasterCard
{
    public SealedSword() : base(6, CardType.Skill, CardRarity.Rare, TargetType.Self) { }

    public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Exhaust];

    protected override Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay) => Task.CompletedTask;

    public override async Task AfterCardExhausted(PlayerChoiceContext choiceContext, CardModel card, bool causedByEthereal)
    {
        if (card == this && CombatState is not null && !CombatManager.Instance.IsOverOrEnding)
        {
            var strike = CombatState.CreateCard<SouleaterStrike>(Owner);
            if (IsUpgraded)
            {
                CardCmd.Upgrade(strike);
            }
            await CardPileCmd.AddGeneratedCardToCombat(strike, PileType.Draw, Owner, CardPilePosition.Random);
        }
    }

    protected override void OnUpgrade() { }
}

// 7. Strike Through Fate — 0E Common Attack: (Retain.) Deal 7 dmg. If 7th card played this turn, deal 7 dmg 3 times instead.
public sealed class StrikeThroughFate : PackmasterCard
{
    public StrikeThroughFate() : base(0, CardType.Attack, CardRarity.Common, TargetType.AnyEnemy) { }

    protected override HashSet<CardTag> CanonicalTags => [CardTag.Strike];
    protected override IEnumerable<DynamicVar> CanonicalVars => [new DamageVar(7m, ValueProp.Move)];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        ArgumentNullException.ThrowIfNull(cardPlay.Target);
        int playedBefore = CombatState is null
            ? 0
            : CombatManager.Instance.History.CardPlaysFinished
                .Count(e => e.CardPlay.Card.Owner == Owner && e.HappenedThisTurn(CombatState));

        // Including this card, 7th card means 6 played before it.
        int hits = (playedBefore + 1) == 7 ? 3 : 1;
        await DamageCmd.Attack(DynamicVars.Damage.BaseValue)
            .WithHitCount(hits)
            .FromCard(this, cardPlay)
            .Targeting(cardPlay.Target)
            .WithHitFx("vfx/vfx_attack_slash")
            .Execute(choiceContext);
    }

    protected override void OnUpgrade() => AddKeyword(CardKeyword.Retain);
}

// 8. Thoughtweaving — 2 (-1) E Rare Power: Whenever you play a Skill or Attack, draw 1 card of opposite type from a different Pack.
public sealed class Thoughtweaving : PackmasterCard
{
    public Thoughtweaving() : base(2, CardType.Power, CardRarity.Rare, TargetType.Self) { }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        await PowerCmd.Apply<ThoughtweavingPower>(choiceContext, Owner.Creature, 1m, Owner.Creature, this);
    }

    protected override void OnUpgrade() => EnergyCost.UpgradeBy(-1);
}

// 9. Voracious Sigil — 2E Rare Skill: (Innate.) Absorb a random Skill in hand. Play all cards this has Absorbed.
public sealed class VoraciousSigil : PackmasterCard
{
    private List<CardModel> _absorbed = new();

    public VoraciousSigil() : base(2, CardType.Skill, CardRarity.Rare, TargetType.Self) { }

    public int AbsorbedCount => _absorbed.Count;

    protected override void DeepCloneFields()
    {
        base.DeepCloneFields();
        _absorbed = new List<CardModel>(_absorbed);
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (Owner.PlayerCombatState is not { } pcs || CombatState is null)
            return;

        var skills = pcs.Hand.Cards
            .Where(c => c != this && c.Type == CardType.Skill && c is not VoraciousSigil)
            .ToList();
        if (skills.Count > 0)
        {
            var pick = skills[Owner.RunState.Rng.CombatCardSelection.NextInt(skills.Count)];
            _absorbed.Add(CombatState.CloneCard(pick));
            await CardPileCmd.RemoveFromCombat(pick);
        }

        foreach (var absorbed in _absorbed.ToList())
        {
            if (CombatManager.Instance.IsOverOrEnding || !Owner.Creature.IsAlive)
                break;

            var copy = CombatState.CloneCard(absorbed);
            copy.EnergyCost.SetThisTurnOrUntilPlayed(0);
            var target = CombatState.HittableEnemies.FirstOrDefault();
            await CardCmd.AutoPlay(choiceContext, copy, target, AutoPlayType.Default, skipXCapture: false, skipCardPileVisuals: true);
        }
    }

    protected override void OnUpgrade() => AddKeyword(CardKeyword.Innate);
}

// 10. Wonder — 0E Uncommon Skill: (Retain.) Discard hand. Draw 1 card and set your Energy to its cost.
public sealed class Wonder : PackmasterCard
{
    public Wonder() : base(0, CardType.Skill, CardRarity.Uncommon, TargetType.Self) { }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (Owner.PlayerCombatState is not { } pcs)
            return;

        var toDiscard = pcs.Hand.Cards.Where(c => c != this).ToList();
        if (toDiscard.Count > 0)
        {
            await CardCmd.Discard(choiceContext, toDiscard);
        }

        var drawn = (await CardPileCmd.Draw(choiceContext, 1m, Owner)).FirstOrDefault();
        if (drawn is not null)
        {
            int targetEnergy = Math.Max(0, drawn.EnergyCost.GetResolved());
            int current = pcs.Energy;
            if (targetEnergy > current)
            {
                await PlayerCmd.GainEnergy(targetEnergy - current, Owner);
            }
            else if (targetEnergy < current)
            {
                await PlayerCmd.LoseEnergy(current - targetEnergy, Owner);
            }
        }
    }

    protected override void OnUpgrade() => AddKeyword(CardKeyword.Retain);
}

// Token: Golden Round — 1 (-1) E Token Skill: Load a Golden Gun in hand; if none, put on top of Draw pile.
[Pool(typeof(TokenCardPool))]
public sealed class GoldenRound : PackmasterCard
{
    private bool _returnToDrawTop;

    public GoldenRound() : base(1, CardType.Skill, CardRarity.Token, TargetType.Self, showInCardLibrary: false) { }

    protected override Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        _returnToDrawTop = false;
        if (Owner.PlayerCombatState is { } pcs)
        {
            var gun = pcs.Hand.Cards.OfType<GoldenGun>().FirstOrDefault(g => !g.IsLoaded)
                ?? pcs.Hand.Cards.OfType<GoldenGun>().FirstOrDefault();
            if (gun is not null)
            {
                gun.Load();
            }
            else
            {
                _returnToDrawTop = true;
            }
        }
        return Task.CompletedTask;
    }

    public override async Task AfterCardPlayed(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (cardPlay.Card == this && _returnToDrawTop)
        {
            _returnToDrawTop = false;
            await CardPileCmd.Add(this, PileType.Draw, CardPilePosition.Top);
        }
    }

    protected override void OnUpgrade() => EnergyCost.UpgradeBy(-1);
}

// Token: Souleater Strike — 1 (-1) E Token Attack: Deal 13 dmg. Apply 13 Vulnerable and 13 Weak.
[Pool(typeof(TokenCardPool))]
public sealed class SouleaterStrike : PackmasterCard
{
    public SouleaterStrike() : base(1, CardType.Attack, CardRarity.Token, TargetType.AnyEnemy, showInCardLibrary: false) { }

    protected override HashSet<CardTag> CanonicalTags => [CardTag.Strike];

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new DamageVar(13m, ValueProp.Move),
        new PowerVar<VulnerablePower>(13m),
        new PowerVar<WeakPower>(13m),
    ];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        ArgumentNullException.ThrowIfNull(cardPlay.Target);
        await DamageCmd.Attack(DynamicVars.Damage.BaseValue)
            .FromCard(this, cardPlay)
            .Targeting(cardPlay.Target)
            .WithHitFx("vfx/vfx_attack_slash")
            .Execute(choiceContext);

        if (cardPlay.Target.IsAlive)
        {
            await PowerCmd.Apply<VulnerablePower>(choiceContext, cardPlay.Target, DynamicVars.Vulnerable.BaseValue, Owner.Creature, this);
            await PowerCmd.Apply<WeakPower>(choiceContext, cardPlay.Target, DynamicVars.Weak.BaseValue, Owner.Creature, this);
        }
    }

    protected override void OnUpgrade() => EnergyCost.UpgradeBy(-1);
}
