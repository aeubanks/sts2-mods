using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.ValueProps;
using Packmaster.Powers;
using VanillaCards = MegaCrit.Sts2.Core.Models.Cards;

namespace Packmaster.Cards.Bulwark;

// 1. Backflip — 1E Common Skill: Gain 5 (+3) Block. Draw 2 cards.
public sealed class PmBackflip : PackmasterCard
{
    public PmBackflip() : base(1, CardType.Skill, CardRarity.Common, TargetType.Self) { }
    protected override string? VanillaPortraitOverride => ModelDb.Card<VanillaCards.Backflip>().PortraitPath;
    public override bool GainsBlock => true;
    protected override IEnumerable<DynamicVar> CanonicalVars => [new BlockVar(5m, ValueProp.Move)];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        await CreatureCmd.GainBlock(Owner.Creature, DynamicVars.Block, cardPlay);
        await CardPileCmd.Draw(choiceContext, 2m, Owner);
    }

    protected override void OnUpgrade() => DynamicVars.Block.UpgradeValueBy(3m);
}

// 2. Charge Battery (ConserveBattery) — 1E Common Skill: Gain 7 (+3) Block. Next turn, gain 1 Energy.
public sealed class PmConserveBattery : PackmasterCard
{
    public PmConserveBattery() : base(1, CardType.Skill, CardRarity.Common, TargetType.Self) { }
    public override bool GainsBlock => true;
    protected override IEnumerable<DynamicVar> CanonicalVars => [new BlockVar(7m, ValueProp.Move), new EnergyVar(1)];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        await CreatureCmd.GainBlock(Owner.Creature, DynamicVars.Block, cardPlay);
        await PowerCmd.Apply<EnergyNextTurnPower>(choiceContext, Owner.Creature, DynamicVars.Energy.IntValue, Owner.Creature, this);
    }

    protected override void OnUpgrade() => DynamicVars.Block.UpgradeValueBy(3m);
}

// 3. Steam Barrier — 0E Common Skill: Gain 6 (+2) Block. Decrease this card's Block by 1 this combat.
public sealed class PmSteamBarrier : PackmasterCard
{
    public PmSteamBarrier() : base(0, CardType.Skill, CardRarity.Common, TargetType.Self) { }
    public override bool GainsBlock => true;
    protected override IEnumerable<DynamicVar> CanonicalVars => [new BlockVar(6m, ValueProp.Move)];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        await CreatureCmd.GainBlock(Owner.Creature, DynamicVars.Block, cardPlay);
        DynamicVars.Block.BaseValue = Math.Max(0m, DynamicVars.Block.BaseValue - 1m);
    }

    protected override void OnUpgrade() => DynamicVars.Block.UpgradeValueBy(2m);
}

// 4. Swivel — 2E Uncommon Skill: Gain 8 (+3) Block. The next Attack you play costs 0.
public sealed class PmSwivel : PackmasterCard
{
    public PmSwivel() : base(2, CardType.Skill, CardRarity.Uncommon, TargetType.Self) { }
    public override bool GainsBlock => true;
    protected override IEnumerable<DynamicVar> CanonicalVars => [new BlockVar(8m, ValueProp.Move)];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        await CreatureCmd.GainBlock(Owner.Creature, DynamicVars.Block, cardPlay);
        await PowerCmd.Apply<FreeAttackPower>(choiceContext, Owner.Creature, 1m, Owner.Creature, this);
    }

    protected override void OnUpgrade() => DynamicVars.Block.UpgradeValueBy(3m);
}

// 5. Equilibrium — 2E Uncommon Skill: Gain 13 (+3) Block. Retain your hand this turn.
public sealed class PmEquilibrium : PackmasterCard
{
    public PmEquilibrium() : base(2, CardType.Skill, CardRarity.Uncommon, TargetType.Self) { }
    protected override string? VanillaPortraitOverride => ModelDb.Card<VanillaCards.Equilibrium>().PortraitPath;
    public override bool GainsBlock => true;
    protected override IEnumerable<DynamicVar> CanonicalVars => [new BlockVar(13m, ValueProp.Move)];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        await CreatureCmd.GainBlock(Owner.Creature, DynamicVars.Block, cardPlay);
        await PowerCmd.Apply<RetainHandPower>(choiceContext, Owner.Creature, 1m, Owner.Creature, this);
    }

    protected override void OnUpgrade() => DynamicVars.Block.UpgradeValueBy(3m);
}

// 6. Sanctity — 1E Uncommon Skill: Gain 6 (+3) Block. If the last card played this turn was a Skill, draw 2 cards.
public sealed class PmSanctity : PackmasterCard
{
    public PmSanctity() : base(1, CardType.Skill, CardRarity.Uncommon, TargetType.Self) { }
    public override bool GainsBlock => true;
    protected override IEnumerable<DynamicVar> CanonicalVars => [new BlockVar(6m, ValueProp.Move)];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        var last = CombatState is null
            ? null
            : CombatManager.Instance.History.CardPlaysFinished
                .LastOrDefault(e => e.CardPlay.Card.Owner == Owner && e.HappenedThisTurn(CombatState));

        await CreatureCmd.GainBlock(Owner.Creature, DynamicVars.Block, cardPlay);
        if (last?.CardPlay.Card.Type == CardType.Skill)
        {
            await CardPileCmd.Draw(choiceContext, 2m, Owner);
        }
    }

    protected override void OnUpgrade() => DynamicVars.Block.UpgradeValueBy(3m);
}

// 7. Second Wind — 1E Uncommon Skill: Exhaust all non-Attack cards in hand and gain 5 (+2) Block for each.
public sealed class PmSecondWind : PackmasterCard
{
    public PmSecondWind() : base(1, CardType.Skill, CardRarity.Uncommon, TargetType.Self) { }
    protected override string? VanillaPortraitOverride => ModelDb.Card<VanillaCards.SecondWind>().PortraitPath;
    public override bool GainsBlock => true;
    protected override IEnumerable<DynamicVar> CanonicalVars => [new BlockVar(5m, ValueProp.Move)];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (Owner.PlayerCombatState is not { } pcs)
            return;

        var nonAttacks = pcs.Hand.Cards.Where(c => c != this && c.Type != CardType.Attack).ToList();
        foreach (var c in nonAttacks)
        {
            await CardCmd.Exhaust(choiceContext, c);
            await CreatureCmd.GainBlock(Owner.Creature, DynamicVars.Block, cardPlay);
        }
    }

    protected override void OnUpgrade() => DynamicVars.Block.UpgradeValueBy(2m);
}

// 8. Juggernaut — 2E Rare Power: Whenever you gain Block, deal 5 (+2) dmg to a random enemy.
public sealed class PmJuggernaut : PackmasterCard
{
    public PmJuggernaut() : base(2, CardType.Power, CardRarity.Rare, TargetType.Self) { }
    protected override string? VanillaPortraitOverride => ModelDb.Card<VanillaCards.Juggernaut>().PortraitPath;
    protected override IEnumerable<DynamicVar> CanonicalVars => [new DynamicVar("JuggAmt", 5m)];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        await PowerCmd.Apply<JuggernautPower>(choiceContext, Owner.Creature, DynamicVars["JuggAmt"].BaseValue, Owner.Creature, this);
    }

    protected override void OnUpgrade() => DynamicVars["JuggAmt"].UpgradeValueBy(2m);
}

// 9. After Image — 1E Rare Power: (Innate.) Whenever you play a card, gain 1 Block.
public sealed class PmAfterImage : PackmasterCard
{
    public PmAfterImage() : base(1, CardType.Power, CardRarity.Rare, TargetType.Self) { }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        await PowerCmd.Apply<PmAfterImagePower>(choiceContext, Owner.Creature, 1m, Owner.Creature, this);
    }

    protected override void OnUpgrade() => AddKeyword(CardKeyword.Innate);
}

// 10. Spirit Shield — 2E Rare Skill: Gain 3 (+1) Block for each other card in your hand.
public sealed class PmSpiritShield : PackmasterCard
{
    public PmSpiritShield() : base(2, CardType.Skill, CardRarity.Rare, TargetType.Self) { }
    public override bool GainsBlock => true;
    protected override IEnumerable<DynamicVar> CanonicalVars => [new BlockVar(3m, ValueProp.Move)];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (Owner.PlayerCombatState is not { } pcs)
            return;

        int otherCount = pcs.Hand.Cards.Count(c => c != this);
        if (otherCount > 0)
        {
            await CreatureCmd.GainBlock(Owner.Creature, DynamicVars.Block.BaseValue * otherCount, ValueProp.Move, cardPlay);
        }
    }

    protected override void OnUpgrade() => DynamicVars.Block.UpgradeValueBy(1m);
}
