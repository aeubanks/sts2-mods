using MegaCrit.Sts2.Core.CardSelection;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Orbs;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.ValueProps;
using Packmaster.Orbs;
using Packmaster.Powers;

namespace Packmaster.Cards.Orb;

// 1. Emptiness — 0E Common Skill: Discard 1 card. Channel 1 (+1) Oblivion.
public sealed class Emptiness : PackmasterCard
{
    public Emptiness() : base(0, CardType.Skill, CardRarity.Common, TargetType.Self) { }

    protected override IEnumerable<DynamicVar> CanonicalVars => [new DynamicVar("Orbs", 1m)];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (Owner.PlayerCombatState is { } pcs && pcs.Hand.Cards.Count > 0)
        {
            var prefs = new CardSelectorPrefs(CardSelectorPrefs.DiscardSelectionPrompt, 1);
            var chosen = (await CardSelectCmd.FromHandForDiscard(choiceContext, Owner, prefs, null, this)).ToList();
            if (chosen.Count > 0)
            {
                await CardCmd.Discard(choiceContext, chosen);
            }
        }

        int count = DynamicVars["Orbs"].IntValue;
        for (int i = 0; i < count; i++)
        {
            await OrbCmd.Channel<OblivionOrb>(choiceContext, Owner);
        }
    }

    protected override void OnUpgrade() => DynamicVars["Orbs"].UpgradeValueBy(1m);
}

// 2. Augment — 1E Common Skill: (Retain.) Gain 7 Block. If you have no empty Orb slots, gain 1 Orb slot.
public sealed class Augment : PackmasterCard
{
    public Augment() : base(1, CardType.Skill, CardRarity.Common, TargetType.Self) { }

    public override bool GainsBlock => true;

    private bool NoEmptySlots =>
        Owner?.PlayerCombatState?.OrbQueue is { } q && q.Orbs.Count >= q.Capacity;

    protected override bool ShouldGlowGoldInternal => NoEmptySlots;
    protected override IEnumerable<DynamicVar> CanonicalVars => [new BlockVar(7m, ValueProp.Move)];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        await CreatureCmd.GainBlock(Owner.Creature, DynamicVars.Block, cardPlay);
        if (NoEmptySlots)
        {
            await OrbCmd.AddSlots(Owner, 1);
        }
    }

    protected override void OnUpgrade() => AddKeyword(CardKeyword.Retain);
}

// 3. Icicle Crash — 2E Common Attack: Deal 13 (+4) dmg. Channel 1 Frost for each empty Orb slot.
public sealed class IcicleCrash : PackmasterCard
{
    public IcicleCrash() : base(2, CardType.Attack, CardRarity.Common, TargetType.AnyEnemy) { }

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new DamageVar(13m, ValueProp.Move),
        new DynamicVar("Orbs", 1m),
    ];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        ArgumentNullException.ThrowIfNull(cardPlay.Target);
        await DamageCmd.Attack(DynamicVars.Damage.BaseValue)
            .FromCard(this, cardPlay)
            .Targeting(cardPlay.Target)
            .WithHitFx("vfx/vfx_attack_slash")
            .Execute(choiceContext);

        if (Owner.PlayerCombatState?.OrbQueue is { } q)
        {
            int empty = Math.Max(0, q.Capacity - q.Orbs.Count);
            int total = empty * DynamicVars["Orbs"].IntValue;
            for (int i = 0; i < total; i++)
            {
                await OrbCmd.Channel<FrostOrb>(choiceContext, Owner);
            }
        }
    }

    protected override void OnUpgrade() => DynamicVars.Damage.UpgradeValueBy(4m);
}

// 4. Allocate — 1E Uncommon Power: (Innate.) Gain 1 Orb slot for each enemy in combat.
public sealed class Allocate : PackmasterCard
{
    public Allocate() : base(1, CardType.Power, CardRarity.Uncommon, TargetType.Self) { }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        int enemies = CombatState?.HittableEnemies.Count ?? 0;
        if (enemies > 0)
        {
            await OrbCmd.AddSlots(Owner, enemies);
        }
    }

    protected override void OnUpgrade() => AddKeyword(CardKeyword.Innate);
}

// 5. Fear — 2E Uncommon Skill: Gain 14 Block. Channel 1 (+1) Dark.
public sealed class Fear : PackmasterCard
{
    public Fear() : base(2, CardType.Skill, CardRarity.Uncommon, TargetType.Self) { }

    public override bool GainsBlock => true;

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new BlockVar(14m, ValueProp.Move),
        new DynamicVar("Orbs", 1m),
    ];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        await CreatureCmd.GainBlock(Owner.Creature, DynamicVars.Block, cardPlay);
        int count = DynamicVars["Orbs"].IntValue;
        for (int i = 0; i < count; i++)
        {
            await OrbCmd.Channel<DarkOrb>(choiceContext, Owner);
        }
    }

    protected override void OnUpgrade() => DynamicVars["Orbs"].UpgradeValueBy(1m);
}

// 6. Stockpile — 1E (0E) Uncommon Skill: Discard a card. If Power, Channel 1 Plasma; else Channel 2 Lightning.
public sealed class Stockpile : PackmasterCard
{
    public Stockpile() : base(1, CardType.Skill, CardRarity.Uncommon, TargetType.Self) { }

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new DynamicVar("PlasmaCount", 1m),
        new DynamicVar("LightningCount", 2m),
    ];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (Owner.PlayerCombatState is not { } pcs || pcs.Hand.Cards.Count == 0)
            return;

        var prefs = new CardSelectorPrefs(CardSelectorPrefs.DiscardSelectionPrompt, 1);
        var chosen = (await CardSelectCmd.FromHandForDiscard(choiceContext, Owner, prefs, null, this)).FirstOrDefault();
        if (chosen is null)
            return;

        await CardCmd.Discard(choiceContext, chosen);
        if (chosen.Type == CardType.Power)
        {
            int count = DynamicVars["PlasmaCount"].IntValue;
            for (int i = 0; i < count; i++)
                await OrbCmd.Channel<PlasmaOrb>(choiceContext, Owner);
        }
        else
        {
            int count = DynamicVars["LightningCount"].IntValue;
            for (int i = 0; i < count; i++)
                await OrbCmd.Channel<LightningOrb>(choiceContext, Owner);
        }
    }

    protected override void OnUpgrade() => EnergyCost.UpgradeBy(-1);
}

// 7. PmConsume — 2E Uncommon Skill: Gain 2 (+1) Focus. Lose 1 Orb slot.
public sealed class PmConsume : PackmasterCard
{
    public PmConsume() : base(2, CardType.Skill, CardRarity.Uncommon, TargetType.Self) { }

    protected override IEnumerable<DynamicVar> CanonicalVars => [new DynamicVar("FocusGain", 2m)];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        await PowerCmd.Apply<FocusPower>(choiceContext, Owner.Creature, DynamicVars["FocusGain"].BaseValue, Owner.Creature, this);
        OrbCmd.RemoveSlots(Owner, 1);
    }

    protected override void OnUpgrade() => DynamicVars["FocusGain"].UpgradeValueBy(1m);
}

// 8. Charge — 1E Rare Attack: Deal 8 (+4) dmg. Trigger the passive abilities of your Channeled Orbs.
public sealed class Charge : PackmasterCard
{
    public Charge() : base(1, CardType.Attack, CardRarity.Rare, TargetType.AnyEnemy) { }

    protected override IEnumerable<DynamicVar> CanonicalVars => [new DamageVar(8m, ValueProp.Move)];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        ArgumentNullException.ThrowIfNull(cardPlay.Target);
        await DamageCmd.Attack(DynamicVars.Damage.BaseValue)
            .FromCard(this, cardPlay)
            .Targeting(cardPlay.Target)
            .WithHitFx("vfx/vfx_attack_blunt")
            .Execute(choiceContext);

        if (Owner.PlayerCombatState?.OrbQueue is { } q)
        {
            foreach (var orb in q.Orbs.ToList())
            {
                await OrbCmd.Passive(choiceContext, orb, null);
            }
        }
    }

    protected override void OnUpgrade() => DynamicVars.Damage.UpgradeValueBy(4m);
}

// 9. Material Boost — 0E Rare Skill: (Retain.) Discard any number of cards. Evoke your next Orb once for each card discarded.
public sealed class MaterialBoost : PackmasterCard
{
    public MaterialBoost() : base(0, CardType.Skill, CardRarity.Rare, TargetType.Self) { }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (Owner.PlayerCombatState is not { } pcs || pcs.Hand.Cards.Count == 0)
            return;

        var prefs = new CardSelectorPrefs(CardSelectorPrefs.DiscardSelectionPrompt, 0, pcs.Hand.Cards.Count);
        var chosen = (await CardSelectCmd.FromHandForDiscard(choiceContext, Owner, prefs, null, this)).ToList();
        if (chosen.Count == 0)
            return;

        await CardCmd.Discard(choiceContext, chosen);
        if (pcs.OrbQueue.Orbs.Count > 0)
        {
            for (int i = 0; i < chosen.Count - 1; i++)
            {
                await OrbCmd.EvokeNext(choiceContext, Owner, dequeue: false);
            }
            await OrbCmd.EvokeNext(choiceContext, Owner, dequeue: true);
        }
    }

    protected override void OnUpgrade() => AddKeyword(CardKeyword.Retain);
}

// 10. Thunderstruck — 1E Rare Power: Whenever you play a Strike, Channel 1 (+1) Lightning.
public sealed class Thunderstruck : PackmasterCard
{
    public Thunderstruck() : base(1, CardType.Power, CardRarity.Rare, TargetType.Self) { }

    protected override IEnumerable<DynamicVar> CanonicalVars => [new DynamicVar("Orbs", 1m)];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        await PowerCmd.Apply<ThunderstruckPower>(choiceContext, Owner.Creature, DynamicVars["Orbs"].BaseValue, Owner.Creature, this);
    }

    protected override void OnUpgrade() => DynamicVars["Orbs"].UpgradeValueBy(1m);
}
