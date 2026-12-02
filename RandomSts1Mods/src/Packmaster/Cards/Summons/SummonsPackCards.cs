using BaseLib.Utils;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.CardPools;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.ValueProps;
using Packmaster.Orbs;
using Packmaster.Powers;

namespace Packmaster.Cards.Summons;

// 1. Leprechaun — 1E Common Skill: Gain 6 (+3) Block. Channel 1 Leprechaun.
public sealed class Leprechaun : PackmasterCard
{
    public Leprechaun() : base(1, CardType.Skill, CardRarity.Common, TargetType.Self) { }

    public override bool GainsBlock => true;
    protected override IEnumerable<DynamicVar> CanonicalVars => [new BlockVar(6m, ValueProp.Move)];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        await CreatureCmd.GainBlock(Owner.Creature, DynamicVars.Block, cardPlay);
        await OrbCmd.Channel<LeprechaunOrb>(choiceContext, Owner);
    }

    protected override void OnUpgrade() => DynamicVars.Block.UpgradeValueBy(3m);
}

// 2. Porcupine — 1E Common Skill: Channel 1 Porcupine. Add 2 (+1) Quills into hand.
public sealed class Porcupine : PackmasterCard
{
    public Porcupine() : base(1, CardType.Skill, CardRarity.Common, TargetType.Self) { }

    protected override IEnumerable<DynamicVar> CanonicalVars => [new CardsVar(2)];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        await OrbCmd.Channel<PorcupineOrb>(choiceContext, Owner);
        if (CombatState is not null)
        {
            for (int i = 0; i < DynamicVars.Cards.IntValue; i++)
            {
                var quill = CombatState.CreateCard<Quill>(Owner);
                await CardPileCmd.AddGeneratedCardToCombat(quill, PileType.Hand, Owner);
            }
        }
    }

    protected override void OnUpgrade() => DynamicVars.Cards.UpgradeValueBy(1m);
}

// 3. Swarm of Bees — 1E Common Attack (All): Deal 5 (+3) dmg to ALL enemies. Channel 1 Swarm of Bees.
public sealed class SwarmOfBees : PackmasterCard
{
    public SwarmOfBees() : base(1, CardType.Attack, CardRarity.Common, TargetType.AllEnemies) { }

    protected override IEnumerable<DynamicVar> CanonicalVars => [new DamageVar(5m, ValueProp.Move)];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (CombatState is null)
            return;
        await DamageCmd.Attack(DynamicVars.Damage.BaseValue)
            .FromCard(this, cardPlay)
            .TargetingAllOpponents(CombatState)
            .WithHitFx("vfx/vfx_attack_slash")
            .Execute(choiceContext);
        await OrbCmd.Channel<SwarmOfBeesOrb>(choiceContext, Owner);
    }

    protected override void OnUpgrade() => DynamicVars.Damage.UpgradeValueBy(3m);
}

// 4. Wolves — 1E Common Attack: Deal 7 (+3) dmg. Channel 1 Wolf.
public sealed class Wolves : PackmasterCard
{
    public Wolves() : base(1, CardType.Attack, CardRarity.Common, TargetType.AnyEnemy) { }

    protected override IEnumerable<DynamicVar> CanonicalVars => [new DamageVar(7m, ValueProp.Move)];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        ArgumentNullException.ThrowIfNull(cardPlay.Target);
        await DamageCmd.Attack(DynamicVars.Damage.BaseValue)
            .FromCard(this, cardPlay)
            .Targeting(cardPlay.Target)
            .WithHitFx("vfx/vfx_attack_slash")
            .Execute(choiceContext);
        await OrbCmd.Channel<WolfOrb>(choiceContext, Owner);
    }

    protected override void OnUpgrade() => DynamicVars.Damage.UpgradeValueBy(3m);
}

// 5. Elephant — 1E Uncommon Attack (All): Deal 15 (+5) dmg to ALL enemies. Take 4 dmg.
public sealed class Elephant : PackmasterCard
{
    public Elephant() : base(1, CardType.Attack, CardRarity.Uncommon, TargetType.AllEnemies) { }

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new DamageVar(15m, ValueProp.Move),
        new DynamicVar("SelfDamage", 4m),
    ];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (CombatState is null)
            return;
        await DamageCmd.Attack(DynamicVars.Damage.BaseValue)
            .FromCard(this, cardPlay)
            .TargetingAllOpponents(CombatState)
            .WithHitFx("vfx/vfx_attack_blunt")
            .Execute(choiceContext);

        await CreatureCmd.Damage(
            choiceContext,
            [Owner.Creature],
            DynamicVars["SelfDamage"].BaseValue,
            ValueProp.Unpowered,
            dealer: Owner.Creature,
            cardSource: this,
            cardPlay: cardPlay);
    }

    protected override void OnUpgrade() => DynamicVars.Damage.UpgradeValueBy(5m);
}

// 6. Fire Spirit — 2E Uncommon Skill: Gain 8 (+4) Block. Channel 1 Fire Spirit.
public sealed class FireSpirit : PackmasterCard
{
    public FireSpirit() : base(2, CardType.Skill, CardRarity.Uncommon, TargetType.Self) { }

    public override bool GainsBlock => true;
    protected override IEnumerable<DynamicVar> CanonicalVars => [new BlockVar(8m, ValueProp.Move)];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        await CreatureCmd.GainBlock(Owner.Creature, DynamicVars.Block, cardPlay);
        await OrbCmd.Channel<FireSpiritOrb>(choiceContext, Owner);
    }

    protected override void OnUpgrade() => DynamicVars.Block.UpgradeValueBy(4m);
}

// 7. Pandas — X-cost Uncommon Skill: Channel X (+1 when upgraded) Pandas.
public sealed class Pandas : PackmasterCard
{
    public Pandas() : base(0, CardType.Skill, CardRarity.Uncommon, TargetType.Self) { }

    protected override bool HasEnergyCostX => true;

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        int count = ResolveEnergyXValue() + (IsUpgraded ? 1 : 0);
        for (int i = 0; i < count; i++)
        {
            await OrbCmd.Channel<PandaOrb>(choiceContext, Owner);
        }
    }

    protected override void OnUpgrade() { }
}

// 8. Rainbow Louse — 1E Uncommon Skill: Channel 1 Rainbow Louse. (Draw 1 card when upgraded.)
public sealed class RainbowLouse : PackmasterCard
{
    public RainbowLouse() : base(1, CardType.Skill, CardRarity.Uncommon, TargetType.Self) { }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        await OrbCmd.Channel<LouseOrb>(choiceContext, Owner);
        if (IsUpgraded)
        {
            await CardPileCmd.Draw(choiceContext, 1m, Owner);
        }
    }

    protected override void OnUpgrade() { }
}

// 9. Ambush — 2E Rare Power: Ethereal (removed on upgrade). Whenever you Channel an Orb, Evoke it without removing it.
public sealed class Ambush : PackmasterCard
{
    public Ambush() : base(2, CardType.Power, CardRarity.Rare, TargetType.Self) { }

    public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Ethereal];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        await PowerCmd.Apply<AmbushPower>(choiceContext, Owner.Creature, 1m, Owner.Creature, this);
    }

    protected override void OnUpgrade() => RemoveKeyword(CardKeyword.Ethereal);
}

// 10. Specialist — 0E Rare Power: Gain 2 (+1) Focus. Lose 1 Strength and 1 Dexterity.
public sealed class Specialist : PackmasterCard
{
    public Specialist() : base(0, CardType.Power, CardRarity.Rare, TargetType.Self) { }

    protected override IEnumerable<DynamicVar> CanonicalVars => [new DynamicVar("FocusGain", 2m)];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        await PowerCmd.Apply<FocusPower>(choiceContext, Owner.Creature, DynamicVars["FocusGain"].BaseValue, Owner.Creature, this);
        await PowerCmd.Apply<StrengthPower>(choiceContext, Owner.Creature, -1m, Owner.Creature, this);
        await PowerCmd.Apply<DexterityPower>(choiceContext, Owner.Creature, -1m, Owner.Creature, this);
    }

    protected override void OnUpgrade() => DynamicVars["FocusGain"].UpgradeValueBy(1m);
}

// Token: Quill — 0E Token Attack: Deal 3 (+3) dmg. Exhaust.
[Pool(typeof(TokenCardPool))]
public sealed class Quill : PackmasterCard
{
    public Quill() : base(0, CardType.Attack, CardRarity.Token, TargetType.AnyEnemy, showInCardLibrary: false) { }

    public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Exhaust];
    protected override IEnumerable<DynamicVar> CanonicalVars => [new DamageVar(3m, ValueProp.Move)];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        ArgumentNullException.ThrowIfNull(cardPlay.Target);
        await DamageCmd.Attack(DynamicVars.Damage.BaseValue)
            .FromCard(this, cardPlay)
            .Targeting(cardPlay.Target)
            .WithHitFx("vfx/vfx_attack_slash")
            .Execute(choiceContext);
    }

    protected override void OnUpgrade() => DynamicVars.Damage.UpgradeValueBy(3m);
}
