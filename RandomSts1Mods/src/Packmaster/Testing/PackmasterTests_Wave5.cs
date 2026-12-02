using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Models.Orbs;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.Runs;
using Packmaster.Cards;
using Packmaster.Cards.Creativity;
using Packmaster.Cards.Defect;
using Packmaster.Cards.Ironclad;
using Packmaster.Cards.Silent;
using Packmaster.Cards.Watcher;
using Packmaster.Powers;

namespace Packmaster.Testing;

internal static partial class PackmasterAutoTestRunner
{
    private static void RegisterWave5Tests(List<(string Name, Func<Task> Run)> tests)
    {
        tests.Add(("IroncladPackInCombat", TestIroncladPackInCombat));
        tests.Add(("SilentPackInCombat", TestSilentPackInCombat));
        tests.Add(("DefectPackInCombat", TestDefectPackInCombat));
        tests.Add(("WatcherPackInCombat", TestWatcherPackInCombat));
    }

    private static async Task TestIroncladPackInCombat()
    {
        var (player, _, combatState) = await StartCombatAsync("PM_IC_01");
        var pcs = player.PlayerCombatState!;
        await PrepCombatArenaAsync(player, combatState);
        var enemy = combatState.HittableEnemies.First();

        foreach (var c in pcs.Hand.Cards.ToList())
            await CardPileCmd.Add(c, PileType.Draw);

        // DoubleTap + Rampage plays Rampage twice (8 + 13 = 21 dmg, final base = 18)!
        var dt = combatState.CreateCard<PmDoubleTap>(player);
        var ramp = combatState.CreateCard<PmRampage>(player);
        await CardPileCmd.Add(dt, PileType.Hand);
        await CardPileCmd.Add(ramp, PileType.Hand);

        AutoTestAssert.True(dt.TryManualPlay(null), "Play PmDoubleTap");
        await RunManager.Instance.ActionExecutor.FinishedExecutingActions();
        int hpBefore = enemy.CurrentHp;
        AutoTestAssert.True(ramp.TryManualPlay(enemy), "Play PmRampage (DoubleTapped)");
        await RunManager.Instance.ActionExecutor.FinishedExecutingActions();
        AutoTestAssert.Equal(hpBefore - 21, enemy.CurrentHp, "DoubleTap + Rampage dealt 8 + 13 = 21 dmg");
        AutoTestAssert.Equal(18m, ramp.DynamicVars.Damage.BaseValue, "Rampage scaled twice 8->13->18");

        foreach (var card in new PackmasterCard[]
        {
            combatState.CreateCard<PmHeadbutt>(player),
            combatState.CreateCard<PmShrugItOff>(player),
            combatState.CreateCard<PmThunderclap>(player),
            combatState.CreateCard<PmInflame>(player),
            combatState.CreateCard<PmUppercut>(player),
            combatState.CreateCard<PmBarricade>(player),
            combatState.CreateCard<PmWhirlwind>(player),
            combatState.CreateCard<PmBattleTrance>(player),
        })
        {
            if (pcs.Energy < 5) await PlayerCmd.GainEnergy(10, player);
            await CardPileCmd.Add(card, PileType.Hand);
            AutoTestAssert.True(card.TryManualPlay(card.TargetType == TargetType.AnyEnemy ? enemy : null), $"Play {card.GetType().Name}");
            await RunManager.Instance.ActionExecutor.FinishedExecutingActions();
        }
    }

    private static async Task TestSilentPackInCombat()
    {
        var (player, _, combatState) = await StartCombatAsync("PM_SIL_01");
        var pcs = player.PlayerCombatState!;
        await PrepCombatArenaAsync(player, combatState);
        var enemy = combatState.HittableEnemies.First();

        foreach (var c in pcs.Hand.Cards.ToList())
            await CardPileCmd.Add(c, PileType.Draw);

        // Choke + BladeDance + Shivs -> Choke triggers on each card played!
        var choke = combatState.CreateCard<PmChoke>(player);
        var bd = combatState.CreateCard<PmBladeDance>(player);
        await CardPileCmd.Add(choke, PileType.Hand);
        await CardPileCmd.Add(bd, PileType.Hand);
        AutoTestAssert.True(choke.TryManualPlay(enemy), "Play PmChoke");
        await RunManager.Instance.ActionExecutor.FinishedExecutingActions();
        AutoTestAssert.Equal(3, enemy.GetPowerAmount<PmChokePower>(), "PmChoke applied 3 Choked");

        int hpBeforeBd = enemy.CurrentHp;
        AutoTestAssert.True(bd.TryManualPlay(null), "Play PmBladeDance");
        await RunManager.Instance.ActionExecutor.FinishedExecutingActions();
        AutoTestAssert.Equal(hpBeforeBd - 3, enemy.CurrentHp, "Choke triggered 3 HP loss on BladeDance");

        // Prepared discards a card -> SneakyStrike refunds 2 Energy.
        var prep = combatState.CreateCard<PmPrepared>(player);
        var sneaky = combatState.CreateCard<PmSneakyStrike>(player);
        await CardPileCmd.Add(prep, PileType.Hand);
        await CardPileCmd.Add(sneaky, PileType.Hand);
        AutoTestAssert.True(prep.TryManualPlay(null), "Play PmPrepared");
        await RunManager.Instance.ActionExecutor.FinishedExecutingActions();
        int energyBefore = pcs.Energy;
        AutoTestAssert.True(sneaky.TryManualPlay(enemy), "Play PmSneakyStrike after discard");
        await RunManager.Instance.ActionExecutor.FinishedExecutingActions();
        AutoTestAssert.Equal(energyBefore, pcs.Energy, "SneakyStrike refunded 2 Energy after discard");

        foreach (var card in new PackmasterCard[]
        {
            combatState.CreateCard<PmCloakAndDagger>(player),
            combatState.CreateCard<PmLegSweep>(player),
            combatState.CreateCard<PmFootwork>(player),
            combatState.CreateCard<PmCalculatedGamble>(player),
            combatState.CreateCard<PmStormOfSteel>(player),
            combatState.CreateCard<PmBulletTime>(player),
        })
        {
            if (pcs.Energy < 5) await PlayerCmd.GainEnergy(10, player);
            await CardPileCmd.Add(card, PileType.Hand);
            AutoTestAssert.True(card.TryManualPlay(card.TargetType == TargetType.AnyEnemy ? enemy : null), $"Play {card.GetType().Name}");
            await RunManager.Instance.ActionExecutor.FinishedExecutingActions();
        }
    }

    private static async Task TestDefectPackInCombat()
    {
        var (player, _, combatState) = await StartCombatAsync("PM_DEF_01");
        var pcs = player.PlayerCombatState!;
        await PrepCombatArenaAsync(player, combatState);
        var enemy = combatState.HittableEnemies.First();

        foreach (var c in pcs.Hand.Cards.ToList())
            await CardPileCmd.Add(c, PileType.Draw);

        var cap = combatState.CreateCard<PmCapacitor>(player);
        var defrag = combatState.CreateCard<PmDefragment>(player);
        var bl = combatState.CreateCard<PmBallLightning>(player);
        var rec = combatState.CreateCard<PmRecursion>(player);
        await CardPileCmd.Add(cap, PileType.Hand);
        await CardPileCmd.Add(defrag, PileType.Hand);
        await CardPileCmd.Add(bl, PileType.Hand);
        await CardPileCmd.Add(rec, PileType.Hand);

        AutoTestAssert.True(cap.TryManualPlay(null), "Play PmCapacitor");
        await RunManager.Instance.ActionExecutor.FinishedExecutingActions();
        AutoTestAssert.Equal(5, pcs.OrbQueue.Capacity, "PmCapacitor raised Orb slots 3->5");

        AutoTestAssert.True(defrag.TryManualPlay(null), "Play PmDefragment");
        await RunManager.Instance.ActionExecutor.FinishedExecutingActions();
        AutoTestAssert.Equal(1, player.Creature.GetPowerAmount<FocusPower>(), "PmDefragment granted 1 Focus");

        AutoTestAssert.True(bl.TryManualPlay(enemy), "Play PmBallLightning");
        await RunManager.Instance.ActionExecutor.FinishedExecutingActions();
        AutoTestAssert.True(pcs.OrbQueue.Orbs.FirstOrDefault() is LightningOrb, "BallLightning channeled Lightning");

        AutoTestAssert.True(rec.TryManualPlay(null), "Play PmRecursion");
        await RunManager.Instance.ActionExecutor.FinishedExecutingActions();
        AutoTestAssert.True(pcs.OrbQueue.Orbs.Any(o => o is LightningOrb), "PmRecursion re-channeled Lightning");

        foreach (var card in new PackmasterCard[]
        {
            combatState.CreateCard<PmCoolheaded>(player),
            combatState.CreateCard<PmHologram>(player),
            combatState.CreateCard<PmDoomAndGloom>(player),
            combatState.CreateCard<PmGlacier>(player),
            combatState.CreateCard<PmBiasedCognition>(player),
            combatState.CreateCard<PmMultiCast>(player),
        })
        {
            if (pcs.Energy < 5) await PlayerCmd.GainEnergy(10, player);
            await CardPileCmd.Add(card, PileType.Hand);
            AutoTestAssert.True(card.TryManualPlay(card.TargetType == TargetType.AnyEnemy ? enemy : null), $"Play {card.GetType().Name}");
            await RunManager.Instance.ActionExecutor.FinishedExecutingActions();
        }
    }

    private static async Task TestWatcherPackInCombat()
    {
        var (player, _, combatState) = await StartCombatAsync("PM_WAT_01");
        var pcs = player.PlayerCombatState!;
        await PrepCombatArenaAsync(player, combatState);
        var enemy = combatState.HittableEnemies.First();

        foreach (var c in pcs.Hand.Cards.ToList())
            await CardPileCmd.Add(c, PileType.Draw);

        // PressurePoints applies 8 Mark & deals 8 HP loss; second PressurePoints deals 16 HP loss!
        var pp1 = combatState.CreateCard<PmPressurePoints>(player);
        var pp2 = combatState.CreateCard<PmPressurePoints>(player);
        await CardPileCmd.Add(pp1, PileType.Hand);
        await CardPileCmd.Add(pp2, PileType.Hand);
        int hp0 = enemy.CurrentHp;
        AutoTestAssert.True(pp1.TryManualPlay(enemy), "Play PmPressurePoints #1");
        await RunManager.Instance.ActionExecutor.FinishedExecutingActions();
        AutoTestAssert.Equal(hp0 - 8, enemy.CurrentHp, "PressurePoints #1 dealt 8 Mark HP loss");
        AutoTestAssert.True(pp2.TryManualPlay(enemy), "Play PmPressurePoints #2");
        await RunManager.Instance.ActionExecutor.FinishedExecutingActions();
        AutoTestAssert.Equal(hp0 - 24, enemy.CurrentHp, "PressurePoints #2 dealt 16 Mark HP loss (total 24)");

        // CrushJoints after Skill (PressurePoints) applies Vulnerable; FollowUp after Attack grants +1 Energy.
        var cj = combatState.CreateCard<PmCrushJoints>(player);
        var fu = combatState.CreateCard<PmFollowUp>(player);
        await CardPileCmd.Add(cj, PileType.Hand);
        await CardPileCmd.Add(fu, PileType.Hand);
        AutoTestAssert.True(cj.TryManualPlay(enemy), "Play PmCrushJoints after Skill");
        await RunManager.Instance.ActionExecutor.FinishedExecutingActions();
        AutoTestAssert.Equal(1, enemy.GetPowerAmount<VulnerablePower>(), "CrushJoints applied 1 Vulnerable after Skill");

        int energyBeforeFu = pcs.Energy;
        AutoTestAssert.True(fu.TryManualPlay(enemy), "Play PmFollowUp after Attack");
        await RunManager.Instance.ActionExecutor.FinishedExecutingActions();
        AutoTestAssert.Equal(energyBeforeFu, pcs.Energy, "FollowUp refunded 1 Energy after Attack");

        // DeceiveReality adds PmSafety; Wallop gains Block equal to unblocked damage.
        var dr = combatState.CreateCard<PmDeceiveReality>(player);
        await CardPileCmd.Add(dr, PileType.Hand);
        AutoTestAssert.True(dr.TryManualPlay(null), "Play PmDeceiveReality");
        await RunManager.Instance.ActionExecutor.FinishedExecutingActions();
        AutoTestAssert.True(pcs.Hand.Cards.Any(c => c is PmSafety), "DeceiveReality added PmSafety to Hand");

        foreach (var card in new PackmasterCard[]
        {
            combatState.CreateCard<PmThirdEye>(player),
            combatState.CreateCard<PmWallop>(player),
            combatState.CreateCard<PmFasting>(player),
            combatState.CreateCard<PmSandsOfTime>(player),
            combatState.CreateCard<PmLessonLearned>(player),
            combatState.CreateCard<PmVault>(player),
        })
        {
            if (pcs.Energy < 5) await PlayerCmd.GainEnergy(10, player);
            await CardPileCmd.Add(card, PileType.Hand);
            AutoTestAssert.True(card.TryManualPlay(card.TargetType == TargetType.AnyEnemy ? enemy : null), $"Play {card.GetType().Name}");
            await RunManager.Instance.ActionExecutor.FinishedExecutingActions();
        }
    }
}
