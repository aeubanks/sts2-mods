using Downfall.Core;
using MegaCrit.Sts2.Core.Models.Orbs;
using MegaCrit.Sts2.Core.Saves.Runs;
using Packmaster.Powers;

namespace Packmaster.Cards.BardInspire;

public sealed class EchoEcho()
    : PackmasterCard(1, CardType.Attack, CardRarity.Common, TargetType.AnyEnemy)
{
    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new DamageVar(7m, ValueProp.Move),
        new DamageVar("SecondDamage", 3m, ValueProp.Move)
    ];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        ArgumentNullException.ThrowIfNull(cardPlay.Target);
        await DamageCmd.Attack(DynamicVars.Damage.BaseValue)
            .FromCard(this, cardPlay)
            .Targeting(cardPlay.Target)
            .WithHitFx("vfx/vfx_attack_blunt")
            .Execute(choiceContext);

        if (cardPlay.Target.IsAlive)
        {
            await DamageCmd.Attack(DynamicVars["SecondDamage"].BaseValue)
                .FromCard(this, cardPlay)
                .Targeting(cardPlay.Target)
                .WithHitFx("vfx/vfx_attack_blunt")
                .Execute(choiceContext);
        }
    }

    protected override void OnUpgrade()
    {
        DynamicVars.Damage.UpgradeValueBy(2m);
        DynamicVars["SecondDamage"].UpgradeValueBy(2m);
    }
}

public sealed class EnGarde()
    : PackmasterCard(2, CardType.Attack, CardRarity.Uncommon, TargetType.AnyEnemy)
{
    public int InspirationTimes => DynamicVars["Times"].IntValue;

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new BlockVar(7m, ValueProp.Move),
        new DamageVar(7m, ValueProp.Move),
        new IntVar("Times", 2m)
    ];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromPower<InspirationPower>()
    ];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        ArgumentNullException.ThrowIfNull(cardPlay.Target);
        await CreatureCmd.GainBlock(Owner.Creature, DynamicVars.Block, cardPlay);
        await DamageCmd.Attack(DynamicVars.Damage.BaseValue)
            .FromCard(this, cardPlay)
            .Targeting(cardPlay.Target)
            .WithHitFx("vfx/vfx_attack_slash")
            .Execute(choiceContext);
    }

    protected override void OnUpgrade()
    {
        DynamicVars["Times"].UpgradeValueBy(1m);
    }
}

public sealed class Heroism()
    : PackmasterCard(1, CardType.Skill, CardRarity.Uncommon, TargetType.Self)
{
    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new IntVar("TempHp", 5m),
        new IntVar("Inspiration", 50m)
    ];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromPower<DownfallTempHpPower>(),
        HoverTipFactory.FromPower<InspirationPower>()
    ];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        await PowerCmd.Apply<DownfallTempHpPower>(
            choiceContext,
            Owner.Creature,
            DynamicVars["TempHp"].BaseValue,
            Owner.Creature,
            this);

        await InspirationPower.ApplyAsync(
            choiceContext,
            Owner.Creature,
            1,
            DynamicVars["Inspiration"].IntValue,
            Owner.Creature,
            this);
    }

    protected override void OnUpgrade()
    {
        DynamicVars["TempHp"].UpgradeValueBy(3m);
    }
}

public sealed class InspiringSong()
    : PackmasterCard(1, CardType.Skill, CardRarity.Common, TargetType.Self)
{
    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new IntVar("Orbs", 1m),
        new IntVar("Inspiration", 50m)
    ];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromOrb<FrostOrb>(),
        HoverTipFactory.FromPower<InspirationPower>()
    ];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        int toChannel = DynamicVars["Orbs"].IntValue;
        for (int i = 0; i < toChannel; i++)
        {
            await OrbCmd.Channel<FrostOrb>(choiceContext, Owner);
        }

        int channeledCount = Owner.PlayerCombatState?.OrbQueue.Orbs.Count ?? 0;
        if (channeledCount > 0)
        {
            await InspirationPower.ApplyAsync(
                choiceContext,
                Owner.Creature,
                channeledCount,
                DynamicVars["Inspiration"].IntValue,
                Owner.Creature,
                this);
        }
    }

    protected override void OnUpgrade()
    {
        DynamicVars["Inspiration"].UpgradeValueBy(25m);
    }
}

public sealed class LifeDrain()
    : PackmasterCard(2, CardType.Attack, CardRarity.Uncommon, TargetType.AnyEnemy)
{
    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new DamageVar(8m, ValueProp.Move)
    ];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromPower<DownfallTempHpPower>()
    ];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        ArgumentNullException.ThrowIfNull(cardPlay.Target);
        var attackResult = await DamageCmd.Attack(DynamicVars.Damage.BaseValue)
            .FromCard(this, cardPlay)
            .Targeting(cardPlay.Target)
            .WithHitFx("vfx/vfx_attack_slash")
            .Execute(choiceContext);

        int unblocked = (int)attackResult.Results.SelectMany(r => r).Sum(r => r.UnblockedDamage);
        int tempHp = unblocked / 2;
        if (tempHp > 0 && Owner.Creature.IsAlive)
        {
            await PowerCmd.Apply<DownfallTempHpPower>(
                choiceContext,
                Owner.Creature,
                tempHp,
                Owner.Creature,
                this);
        }
    }

    protected override void OnUpgrade()
    {
        DynamicVars.Damage.UpgradeValueBy(4m);
    }
}

public sealed class MagnumOpus()
    : PackmasterCard(2, CardType.Skill, CardRarity.Rare, TargetType.Self)
{
    private const int BaseInspiration = 25;
    private int _extraInspiration;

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

public sealed class Shifting()
    : PackmasterCard(3, CardType.Attack, CardRarity.Rare, TargetType.AnyEnemy)
{
    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new DamageVar(12m, ValueProp.Move),
        new BlockVar(12m, ValueProp.Move)
    ];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (CombatState is null)
            return;

        for (int i = 0; i < 2; i++)
        {
            var attackChoice = CombatState.CreateCard<ShiftingAttack>(Owner);
            var blockChoice = CombatState.CreateCard<ShiftingBlock>(Owner);
            if (IsUpgraded)
            {
                CardCmd.Upgrade(attackChoice);
                CardCmd.Upgrade(blockChoice);
            }

            var chosen = await CardSelectCmd.FromChooseACardScreen(
                choiceContext,
                [attackChoice, blockChoice],
                Owner,
                canSkip: false);

            if (chosen is ShiftingAttack)
            {
                if (cardPlay.Target is { IsAlive: true })
                {
                    await DamageCmd.Attack(DynamicVars.Damage.BaseValue)
                        .FromCard(this, cardPlay)
                        .Targeting(cardPlay.Target)
                        .WithHitFx("vfx/vfx_attack_slash")
                        .Execute(choiceContext);
                }
            }
            else if (chosen is ShiftingBlock)
            {
                await CreatureCmd.GainBlock(Owner.Creature, DynamicVars.Block, cardPlay);
            }
        }
    }

    protected override void OnUpgrade()
    {
        DynamicVars.Damage.UpgradeValueBy(4m);
        DynamicVars.Block.UpgradeValueBy(4m);
    }
}

public sealed class ShiftingAttack()
    : PackmasterCard(0, CardType.Attack, CardRarity.Token, TargetType.None, showInCardLibrary: false)
{
    protected override string PortraitKey => "shifting";

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new DamageVar(12m, ValueProp.Move)
    ];

    protected override void OnUpgrade()
    {
        DynamicVars.Damage.UpgradeValueBy(4m);
    }
}

public sealed class ShiftingBlock()
    : PackmasterCard(0, CardType.Skill, CardRarity.Token, TargetType.None, showInCardLibrary: false)
{
    protected override string PortraitKey => "shifting";

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new BlockVar(12m, ValueProp.Move)
    ];

    protected override void OnUpgrade()
    {
        DynamicVars.Block.UpgradeValueBy(4m);
    }
}

public sealed class Sift()
    : PackmasterCard(1, CardType.Skill, CardRarity.Common, TargetType.Self)
{
    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new CardsVar(1)
    ];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.ForEnergy(this)
    ];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        var drawn = await CardPileCmd.Draw(choiceContext, DynamicVars.Cards.BaseValue, Owner);
        foreach (var card in drawn)
        {
            if (card.EnergyCost.CostsX)
            {
                int currentEnergy = Owner.PlayerCombatState?.Energy ?? 0;
                if (currentEnergy > 0)
                {
                    await PlayerCmd.GainEnergy(currentEnergy, Owner);
                }
            }
            else
            {
                int cost = card.EnergyCost.GetWithModifiers(CostModifiers.All);
                if (cost > 0)
                {
                    await PlayerCmd.GainEnergy(cost, Owner);
                }
            }
        }

        if (IsUpgraded)
        {
            await CardPileCmd.Draw(choiceContext, DynamicVars.Cards.BaseValue, Owner);
        }
    }

    protected override void OnUpgrade()
    {
        // Upgraded Sift draws an additional card after gaining energy.
    }
}

public sealed class SplendidForm()
    : PackmasterCard(3, CardType.Power, CardRarity.Rare, TargetType.Self)
{
    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new IntVar("Inspiration", 100m)
    ];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromPower<InspirationPower>()
    ];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        await SplendidFormPower.ApplyAsync(
            choiceContext,
            Owner.Creature,
            1,
            DynamicVars["Inspiration"].IntValue,
            Owner.Creature,
            this);
    }

    protected override void OnUpgrade()
    {
        DynamicVars["Inspiration"].UpgradeValueBy(100m);
    }
}

public sealed class ThickOfTheFight()
    : PackmasterCard(3, CardType.Attack, CardRarity.Uncommon, TargetType.RandomEnemy)
{
    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new DamageVar(12m, ValueProp.Move)
    ];

    public override bool TryModifyEnergyCostInCombat(CardModel card, decimal originalCost, out decimal modifiedCost)
    {
        if (card == this && CombatState is not null)
        {
            int livingEnemies = CombatState.HittableEnemies.Count;
            if (livingEnemies > 0)
            {
                modifiedCost = Math.Max(0m, originalCost - livingEnemies);
                return true;
            }
        }
        modifiedCost = originalCost;
        return false;
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (CombatState is null)
            return;

        int livingEnemies = CombatState.HittableEnemies.Count;
        if (livingEnemies <= 0)
            return;

        await DamageCmd.Attack(DynamicVars.Damage.BaseValue)
            .WithHitCount(livingEnemies)
            .FromCard(this, cardPlay)
            .TargetingRandomOpponents(CombatState)
            .WithHitFx("vfx/vfx_attack_slash")
            .Execute(choiceContext);
    }

    protected override void OnUpgrade()
    {
        DynamicVars.Damage.UpgradeValueBy(3m);
    }
}
