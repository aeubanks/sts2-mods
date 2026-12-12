using Downfall.Core;
using Godot;
using HarmonyLib;
using MegaCrit.Sts2.Core.Assets;
using MegaCrit.Sts2.Core.Entities.RestSite;
using MegaCrit.Sts2.Core.Factories;
using MegaCrit.Sts2.Core.Models.Orbs;
using MegaCrit.Sts2.Core.Nodes.Combat;
using Packmaster.Cards;
using Packmaster.Cards.AllForOne;
using Packmaster.Cards.BardInspire;
using Packmaster.Cards.Bulwark;
using Packmaster.Cards.Claw;
using Packmaster.Cards.Creativity;
using Packmaster.Cards.Defect;
using Packmaster.Cards.Farmer;
using Packmaster.Cards.Gems;
using Packmaster.Cards.GoddessOfExplosions;
using Packmaster.Cards.HighEnergy;
using Packmaster.Cards.Ironclad;
using Packmaster.Cards.Legacy;
using Packmaster.Cards.MonsterHunter;
using Packmaster.Cards.Orb;
using Packmaster.Cards.Poison;
using Packmaster.Cards.Rip;
using Packmaster.Cards.Silent;
using Packmaster.Cards.Status;
using Packmaster.Cards.Watcher;
using Packmaster.Cards.WomanInBlue;
using Packmaster.Character;
using Packmaster.Config;
using Packmaster.Core;
using Packmaster.Orbs;
using Packmaster.Packs;
using Packmaster.Potions;
using Packmaster.Powers;
using Packmaster.Relics;
using Packmaster.UI;
using VanillaCards = MegaCrit.Sts2.Core.Models.Cards;

namespace Packmaster.Testing;

internal static partial class PackmasterAutoTestRunner
{
    private static void RegisterClassicAndRegressionTests(List<(string Name, Func<Task> Run)> tests)
    {
        tests.Add(("IroncladPackInCombat", TestIroncladPackInCombat));
        tests.Add(("SilentPackInCombat", TestSilentPackInCombat));
        tests.Add(("DefectPackInCombat", TestDefectPackInCombat));
        tests.Add(("WatcherPackInCombat", TestWatcherPackInCombat));
        tests.Add(("AllForOnePackInCombat", TestAllForOnePackInCombat));
        tests.Add(("BulwarkPackInCombat", TestBulwarkPackInCombat));
        tests.Add(("PoisonPackInCombat", TestPoisonPackInCombat));
        tests.Add(("StatusPackInCombat", TestStatusPackInCombat));
        tests.Add(("PackFilterModConfig", TestPackFilterModConfig));
        tests.Add(("BugFixesRegression", TestBugFixesRegression));
        tests.Add(("BugFixesAuditRegression", TestBugFixesAuditRegression));
        tests.Add(("LessonLearnedFatalLastEnemy", TestLessonLearnedFatalLastEnemy));
        tests.Add(("TurnFlowAndExtraTurnInteractions", TestTurnFlowAndExtraTurnInteractions));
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

    private static async Task TestAllForOnePackInCombat()
    {
        var (player, _, combatState) = await StartCombatAsync("PM_AFO_01");
        var pcs = player.PlayerCombatState!;
        await PrepCombatArenaAsync(player, combatState);
        var enemy = combatState.HittableEnemies.First();

        foreach (var c in pcs.Hand.Cards.ToList())
            await CardPileCmd.Add(c, PileType.Draw);

        // BeamCell (0E) in Discard -> AllForOne returns it to Hand!
        var beam = combatState.CreateCard<PmBeamCell>(player);
        var afo = combatState.CreateCard<PmAllForOne>(player);
        await CardPileCmd.Add(beam, PileType.Discard);
        await CardPileCmd.Add(afo, PileType.Hand);
        AutoTestAssert.True(afo.TryManualPlay(enemy), "Play PmAllForOne");
        await RunManager.Instance.ActionExecutor.FinishedExecutingActions();
        AutoTestAssert.True(pcs.Hand.Cards.Contains(beam), "AllForOne returned 0-cost BeamCell from Discard to Hand");

        // Streamline reduces its cost 2 -> 1!
        var sl = combatState.CreateCard<PmStreamline>(player);
        await CardPileCmd.Add(sl, PileType.Hand);
        AutoTestAssert.True(sl.TryManualPlay(enemy), "Play PmStreamline");
        await RunManager.Instance.ActionExecutor.FinishedExecutingActions();
        AutoTestAssert.Equal(1, sl.EnergyCost.GetResolved(), "Streamline reduced cost 2->1");

        foreach (var card in new PackmasterCard[]
        {
            combatState.CreateCard<PmFlex>(player),
            combatState.CreateCard<PmGoForTheEyes>(player),
            combatState.CreateCard<PmFtl>(player),
            combatState.CreateCard<PmEscapePlan>(player),
            combatState.CreateCard<PmScrape>(player),
            combatState.CreateCard<PmFinisher>(player),
            combatState.CreateCard<PmMachineLearning>(player),
        })
        {
            if (pcs.Energy < 5) await PlayerCmd.GainEnergy(10, player);
            await CardPileCmd.Add(card, PileType.Hand);
            AutoTestAssert.True(card.TryManualPlay(card.TargetType == TargetType.AnyEnemy ? enemy : null), $"Play {card.GetType().Name}");
            await RunManager.Instance.ActionExecutor.FinishedExecutingActions();
        }
    }

    private static async Task TestBulwarkPackInCombat()
    {
        var (player, _, combatState) = await StartCombatAsync("PM_BULW_01");
        var pcs = player.PlayerCombatState!;
        await PrepCombatArenaAsync(player, combatState);
        var enemy = combatState.HittableEnemies.First();

        foreach (var c in pcs.Hand.Cards.ToList())
            await CardPileCmd.Add(c, PileType.Draw);

        // AfterImage grants +1 Block on every subsequent card play; SteamBarrier scales down 6 -> 5.
        var ai = combatState.CreateCard<PmAfterImage>(player);
        var sb = combatState.CreateCard<PmSteamBarrier>(player);
        await CardPileCmd.Add(ai, PileType.Hand);
        await CardPileCmd.Add(sb, PileType.Hand);
        AutoTestAssert.True(ai.TryManualPlay(null), "Play PmAfterImage");
        await RunManager.Instance.ActionExecutor.FinishedExecutingActions();
        int blkBeforeSb = player.Creature.Block;
        AutoTestAssert.True(sb.TryManualPlay(null), "Play PmSteamBarrier with AfterImage");
        await RunManager.Instance.ActionExecutor.FinishedExecutingActions();
        AutoTestAssert.Equal(blkBeforeSb + 7, player.Creature.Block, "SteamBarrier (6) + AfterImage (1) = +7 Block");
        AutoTestAssert.Equal(5m, sb.DynamicVars.Block.BaseValue, "SteamBarrier reduced base Block 6->5");

        foreach (var card in new PackmasterCard[]
        {
            combatState.CreateCard<PmBackflip>(player),
            combatState.CreateCard<PmConserveBattery>(player),
            combatState.CreateCard<PmSwivel>(player),
            combatState.CreateCard<PmEquilibrium>(player),
            combatState.CreateCard<PmSanctity>(player),
            combatState.CreateCard<PmSecondWind>(player),
            combatState.CreateCard<PmJuggernaut>(player),
            combatState.CreateCard<PmSpiritShield>(player),
        })
        {
            if (pcs.Energy < 5) await PlayerCmd.GainEnergy(10, player);
            await CardPileCmd.Add(card, PileType.Hand);
            AutoTestAssert.True(card.TryManualPlay(card.TargetType == TargetType.AnyEnemy ? enemy : null), $"Play {card.GetType().Name}");
            await RunManager.Instance.ActionExecutor.FinishedExecutingActions();
        }
    }

    private static async Task TestPoisonPackInCombat()
    {
        var (player, _, combatState) = await StartCombatAsync("PM_POIS_01");
        var pcs = player.PlayerCombatState!;
        await PrepCombatArenaAsync(player, combatState);
        var enemy = combatState.HittableEnemies.First();

        foreach (var c in pcs.Hand.Cards.ToList())
            await CardPileCmd.Add(c, PileType.Draw);

        // DeadlyPoison (5) + Catalyst+ (triple -> 15) + VenomDip + PoisonedStab (+3 + 2 from ToxicDip = 20)!
        var dp = combatState.CreateCard<PmDeadlyPoison>(player);
        var cat = combatState.CreateCard<PmCatalyst>(player);
        CardCmd.Upgrade(cat);
        var vd = combatState.CreateCard<VenomDip>(player);
        var ps = combatState.CreateCard<PmPoisonedStab>(player);
        await CardPileCmd.Add(dp, PileType.Hand);
        await CardPileCmd.Add(cat, PileType.Hand);
        await CardPileCmd.Add(vd, PileType.Hand);
        await CardPileCmd.Add(ps, PileType.Hand);

        AutoTestAssert.True(dp.TryManualPlay(enemy), "Play PmDeadlyPoison");
        await RunManager.Instance.ActionExecutor.FinishedExecutingActions();
        AutoTestAssert.Equal(5, enemy.GetPowerAmount<PoisonPower>(), "DeadlyPoison applied 5 Poison");

        AutoTestAssert.True(cat.TryManualPlay(enemy), "Play PmCatalyst+");
        await RunManager.Instance.ActionExecutor.FinishedExecutingActions();
        AutoTestAssert.Equal(15, enemy.GetPowerAmount<PoisonPower>(), "Catalyst+ tripled Poison 5->15");

        AutoTestAssert.True(vd.TryManualPlay(null), "Play VenomDip");
        await RunManager.Instance.ActionExecutor.FinishedExecutingActions();
        AutoTestAssert.True(ps.TryManualPlay(enemy), "Play PmPoisonedStab with ToxicDip");
        await RunManager.Instance.ActionExecutor.FinishedExecutingActions();
        AutoTestAssert.Equal(20, enemy.GetPowerAmount<PoisonPower>(), "PoisonedStab (3) + ToxicDip (2) raised Poison 15->20");

        foreach (var card in new PackmasterCard[]
        {
            combatState.CreateCard<PmNoxiousFumes>(player),
            combatState.CreateCard<PmBouncingFlask>(player),
            combatState.CreateCard<PmCripplingCloud>(player),
            combatState.CreateCard<PmMalaise>(player),
            combatState.CreateCard<PmBurst>(player),
            combatState.CreateCard<PmCorpseExplosion>(player),
        })
        {
            if (pcs.Energy < 5) await PlayerCmd.GainEnergy(10, player);
            await CardPileCmd.Add(card, PileType.Hand);
            AutoTestAssert.True(card.TryManualPlay(card.TargetType == TargetType.AnyEnemy ? enemy : null), $"Play {card.GetType().Name}");
            await RunManager.Instance.ActionExecutor.FinishedExecutingActions();
        }
    }

    private static async Task TestStatusPackInCombat()
    {
        var (player, _, combatState) = await StartCombatAsync("PM_STAT_01");
        var pcs = player.PlayerCombatState!;
        await PrepCombatArenaAsync(player, combatState);
        var enemy = combatState.HittableEnemies.First();

        foreach (var c in pcs.Hand.Cards.ToList())
            await CardPileCmd.Add(c, PileType.Draw);

        // Evolve + FireBreathing trigger when drawing a Status card (Wound)!
        var evo = combatState.CreateCard<PmEvolve>(player);
        var fb = combatState.CreateCard<PmFireBreathing>(player);
        var oc = combatState.CreateCard<PmOverclock>(player);
        await CardPileCmd.Add(evo, PileType.Hand);
        await CardPileCmd.Add(fb, PileType.Hand);
        await CardPileCmd.Add(oc, PileType.Hand);

        AutoTestAssert.True(evo.TryManualPlay(null), "Play PmEvolve");
        await RunManager.Instance.ActionExecutor.FinishedExecutingActions();
        AutoTestAssert.True(fb.TryManualPlay(null), "Play PmFireBreathing");
        await RunManager.Instance.ActionExecutor.FinishedExecutingActions();

        var wound = combatState.CreateCard<MegaCrit.Sts2.Core.Models.Cards.Wound>(player);
        await CardPileCmd.Add(wound, PileType.Draw, CardPilePosition.Top);
        int hpBeforeOc = enemy.CurrentHp;
        AutoTestAssert.True(oc.TryManualPlay(null), "Play PmOverclock (draws Wound -> triggers FireBreathing + Evolve)");
        await RunManager.Instance.ActionExecutor.FinishedExecutingActions();
        AutoTestAssert.Equal(hpBeforeOc - 6, enemy.CurrentHp, "FireBreathing dealt 6 AoE dmg on drawing Wound");

        foreach (var card in new PackmasterCard[]
        {
            combatState.CreateCard<PmWildStrike>(player),
            combatState.CreateCard<PmTurbo>(player),
            combatState.CreateCard<PmTrueGrit>(player),
            combatState.CreateCard<PmRecklessCharge>(player),
            combatState.CreateCard<PmPowerThrough>(player),
            combatState.CreateCard<PmImmolate>(player),
            combatState.CreateCard<DarkerEmbrace>(player),
        })
        {
            if (pcs.Energy < 5) await PlayerCmd.GainEnergy(10, player);
            await CardPileCmd.Add(card, PileType.Hand);
            AutoTestAssert.True(card.TryManualPlay(card.TargetType == TargetType.AnyEnemy ? enemy : null), $"Play {card.GetType().Name}");
            await RunManager.Instance.ActionExecutor.FinishedExecutingActions();
        }
    }

    private static Task TestPackFilterModConfig()
    {
        bool savedAllPacks = PackmasterConfig.AllPacksMode;
        int savedPacksPerRun = PackmasterConfig.PacksPerRun;
        var savedToggles = PackmasterConfig.GetPackToggleProperties()
            .ToDictionary(kv => kv.Key, kv => (bool)(kv.Value.GetValue(null) ?? true), StringComparer.OrdinalIgnoreCase);

        try
        {
            // 1. Verify every draftable pack has a config toggle + localized title & hover strings in settings_ui.
            var draftable = PackRegistry.AllPacks.Where(p => !p.AlwaysInclude).ToList();
            AutoTestAssert.Equal(59, draftable.Count, "59 draftable Packmaster packs registered");
            var props = PackmasterConfig.GetPackToggleProperties();
            AutoTestAssert.Equal(59, props.Count, "59 pack filter toggle properties in PackmasterConfig");

            foreach (var key in new[] { "PACK_FILTER", "ENABLE_ALL_PACKS", "ENABLE_ALL_BUTTON", "DISABLE_ALL_PACKS", "DISABLE_ALL_BUTTON" })
            {
                AutoTestAssert.True(
                    LocString.GetIfExists("settings_ui", $"PACKMASTER-{key}.title") is not null,
                    $"Missing settings_ui title for PACKMASTER-{key}");
            }

            foreach (var pack in draftable)
            {
                AutoTestAssert.True(props.TryGetValue(pack.Id, out var prop), $"Missing config toggle for pack {pack.Id}");
                string slug = StringHelper.Slugify(prop!.Name);
                AutoTestAssert.True(
                    LocString.GetIfExists("settings_ui", $"PACKMASTER-{slug}.title") is not null,
                    $"Missing settings_ui title for PACKMASTER-{slug}");
                AutoTestAssert.True(
                    LocString.GetIfExists("settings_ui", $"PACKMASTER-{slug}.hover.desc") is not null,
                    $"Missing settings_ui hover.desc for PACKMASTER-{slug}");
            }

            // 2. Disable all except Ironclad + Quiet -> RollPackIdsForSeed & AllPacksMode only include CoreSet + Ironclad + Quiet.
            PackmasterConfig.SetAllPacksEnabled(false);
            AutoTestAssert.True(!PackmasterConfig.AreAllPacksEnabled(), "AreAllPacksEnabled is false after DisableAll");
            AutoTestAssert.True(PackmasterConfig.IsPackEnabled(PackDefinitions.CoreSetId), "CoreSet is always enabled");

            PackmasterConfig.SetPackEnabled(PackDefinitions.IroncladId, true);
            PackmasterConfig.SetPackEnabled(PackDefinitions.QuietId, true);

            var rolled = PackRunState.RollPackIdsForSeed("FILTER_SEED_01", 7);
            AutoTestAssert.Equal(3, rolled.Count, "Rolled packs capped to CoreSet + 2 enabled packs");
            AutoTestAssert.True(rolled.Contains(PackDefinitions.CoreSetId), "Rolled includes CoreSet");
            AutoTestAssert.True(rolled.Contains(PackDefinitions.IroncladId), "Rolled includes enabled Ironclad");
            AutoTestAssert.True(rolled.Contains(PackDefinitions.QuietId), "Rolled includes enabled Quiet");

            PackmasterConfig.AllPacksMode = true;
            var enabledIds = PackRunState.GetActivePackIds((MegaCrit.Sts2.Core.Entities.Players.Player?)null);
            AutoTestAssert.NotNull(enabledIds, "AllPacksMode respects disabled packs instead of returning null");
            AutoTestAssert.Equal(3, enabledIds!.Count, "AllPacksMode with filter only includes CoreSet + 2 enabled packs");

            PackmasterConfig.SetAllPacksEnabled(true);
            AutoTestAssert.True(PackmasterConfig.AreAllPacksEnabled(), "SetAllPacksEnabled(true) re-enables all 59 packs");
            AutoTestAssert.True(PackRunState.GetActivePackIds((MegaCrit.Sts2.Core.Entities.Players.Player?)null) is null, "AllPacksMode with all enabled returns null fast-path");

            // 3. Smoke-test BaseLib's actual SetupConfigUI generation with the new PackFilter section, buttons, and 59 toggles.
            var container = new Godot.VBoxContainer();
            try
            {
                var cfg = new PackmasterConfig();
                cfg.SetupConfigUI(container);
                AutoTestAssert.True(container.GetChildCount() > 0, "PackmasterConfig.SetupConfigUI generated settings controls");
            }
            finally
            {
                container.Free();
            }
        }
        finally
        {
            PackmasterConfig.AllPacksMode = savedAllPacks;
            PackmasterConfig.PacksPerRun = savedPacksPerRun;
            foreach (var (id, val) in savedToggles)
            {
                PackmasterConfig.SetPackEnabled(id, val);
            }
        }

        return Task.CompletedTask;
    }

    private static async Task TestBugFixesRegression()
    {
        var (player, _, combatState) = await StartCombatAsync("PM_BUGFIX_01");
        await PrepCombatArenaAsync(player, combatState);
        var enemy = combatState.HittableEnemies.First();

        // 1. Bug #3: Rest site Socket Gem works WITHOUT HandyHaversack, is a FREE rest site action,
        // displays modifier text on the card, and survives serialization!
        var haversack = player.Relics.FirstOrDefault(r => r is HandyHaversack);
        if (haversack is not null)
            await RelicCmd.Remove(haversack);

        var deckGem = player.RunState.CreateCard<TempStrengthGem>(player);
        CardCmd.Upgrade(deckGem); // 2 uses
        await CardPileCmd.Add(deckGem, PileType.Deck);
        player.Gold = 100;

        var sync = RunManager.Instance.RestSiteSynchronizer;
        sync.BeginRestSite();
        var optionsBefore = sync.GetLocalOptions();
        int socketIdx = optionsBefore.ToList().FindIndex(o => o is PackmasterSocketGemRestSiteOption);
        AutoTestAssert.True(socketIdx >= 0, "Socket Gem rest site option generated even without HandyHaversack");
        AutoTestAssert.True(optionsBefore[socketIdx].IsEnabled, "Socket Gem rest site option is enabled");

        // Socket use 1/2 via real RestSiteSynchronizer.ChooseLocalOption!
        bool socketed1 = await sync.ChooseLocalOption(socketIdx);
        AutoTestAssert.True(socketed1, "Socket Gem ChooseLocalOption succeeded (use 1/2)");
        AutoTestAssert.Equal(75, player.Gold, "Spent 25 Gold on 1st Socket Gem");
        var optionsAfter1 = sync.GetLocalOptions();
        AutoTestAssert.True(optionsAfter1.OfType<HealRestSiteOption>().Any(), "Free Socket Gem left Heal rest site option enabled");
        AutoTestAssert.True(optionsAfter1.OfType<SmithRestSiteOption>().Any(), "Free Socket Gem left Smith rest site option enabled");
        AutoTestAssert.True(optionsAfter1.OfType<PackmasterSocketGemRestSiteOption>().Any(), "Socket Gem stayed available for 2nd Gem use");

        // Verify socketed card shows modifier text AND survives save/load round-trip!
        var modifiedCard = AutoTestAssert.NotNull(
            player.Deck.Cards.FirstOrDefault(PackmasterCardModifiers.IsModified),
            "Target deck card was modified by TempStrengthGem");
        string modDesc = modifiedCard.GetDescriptionForPile(PileType.Deck);
        AutoTestAssert.True(modDesc.Contains("temporary", StringComparison.OrdinalIgnoreCase),
            $"Modified card description displays Gem effect (got: {modDesc})");

        var roundTripped = CardModel.FromSerializable(modifiedCard.ToSerializable());
        AutoTestAssert.True(PackmasterCardModifiers.IsModified(roundTripped), "Gem IsModified survived CardModel serialization");
        AutoTestAssert.True(
            PackmasterCardModifiers.TryGet(roundTripped, out var rtState) && rtState is { TempStrengthOnPlay: 2 },
            "TempStrengthOnPlay survived CardModel serialization");

        // 2. Bug #4: Burn (IgnitePower) renders on enemy NHealthBar just like Poison!
        var hbScene = PreloadManager.Cache.GetScene("res://scenes/combat/health_bar.tscn");
        var healthBar = hbScene.Instantiate<NHealthBar>();
        var root = ((SceneTree)Engine.GetMainLoop()).Root;
        root.AddChild(healthBar);
        try
        {
            healthBar.SetCreature(enemy);
            await PowerCmd.Apply<IgnitePower>(new ThrowingPlayerChoiceContext(), enemy, 10m, player.Creature, null);
            healthBar.RefreshValues();

            var burnFg = AutoTestAssert.NotNull(
                PackmasterBurnHealthBarPatch.GetBurnForeground(healthBar),
                "PackmasterBurnForeground created inside NHealthBar");
            AutoTestAssert.True(burnFg.Visible, "Burn foreground visible when enemy has Ignite");

            var hpFg = AccessTools.Field(typeof(NHealthBar), "_hpForeground")?.GetValue(healthBar) as Control;
            AutoTestAssert.True(hpFg is { Visible: true }, "HP foreground still visible for non-lethal Ignite");

            // Make Ignite lethal -> HP foreground hides and Burn spans from 0!
            await PowerCmd.Apply<IgnitePower>(new ThrowingPlayerChoiceContext(), enemy, enemy.CurrentHp, player.Creature, null);
            healthBar.RefreshValues();
            AutoTestAssert.True(burnFg.Visible, "Burn foreground visible for lethal Ignite");
            AutoTestAssert.True(burnFg.OffsetLeft <= 0.01f, "Lethal Ignite Burn bar starts at left edge (0)");
            AutoTestAssert.True(hpFg is { Visible: false }, "HP foreground hidden when Ignite is lethal");
        }
        finally
        {
            healthBar.QueueFree();
        }

        // 3. Bug #5: WomanInBlue vial cards have NO duplicate Exhaust keyword!
        CardModel[] vials =
        [
            combatState.CreateCard<FireVial>(player),
            combatState.CreateCard<ExplosiveVial>(player),
            combatState.CreateCard<BlockVial>(player),
            combatState.CreateCard<AttackVial>(player),
            combatState.CreateCard<DynamicVial>(player),
            combatState.CreateCard<ToxicVial>(player),
            combatState.CreateCard<ChaosVial>(player),
            combatState.CreateCard<MetallicVial>(player),
            combatState.CreateCard<VialOfMemory>(player),
        ];
        foreach (var vial in vials)
        {
            string desc = vial.GetDescriptionForPile(PileType.Hand);
            int exhaustCount = CountSubstringOccurrences(desc, "Exhaust");
            AutoTestAssert.Equal(1, exhaustCount, $"{vial.GetType().Name} unupgraded has exactly 1 Exhaust keyword (desc: {desc})");

            CardCmd.Upgrade(vial);
            string upgDesc = vial.GetDescriptionForPile(PileType.Hand);
            int upgExhaustCount = CountSubstringOccurrences(upgDesc, "Exhaust");
            AutoTestAssert.Equal(1, upgExhaustCount, $"{vial.GetType().Name}+ has exactly 1 Exhaust mention (desc: {upgDesc})");
        }
        var quickBrew = combatState.CreateCard<QuickBrew>(player);
        AutoTestAssert.Equal(0, CountSubstringOccurrences(quickBrew.GetDescriptionForPile(PileType.Hand), "Exhaust"), "QuickBrew Power has 0 Exhaust keywords");

        // 4. Bug #6: Packmaster potion sprites are full-sized 256x256!
        PotionModel[] potions =
        [
            ModelDb.Potion<DivinePotion>(),
            ModelDb.Potion<BoosterBrew>(),
            ModelDb.Potion<ModdersDelight>(),
            ModelDb.Potion<SmithingOil>(),
        ];
        foreach (var potion in potions)
        {
            var tex = AutoTestAssert.NotNull(potion.Image, $"{potion.GetType().Name}.Image loaded");
            AutoTestAssert.Equal(256, (int)tex.GetWidth(), $"{potion.GetType().Name} width is 256");
            AutoTestAssert.Equal(256, (int)tex.GetHeight(), $"{potion.GetType().Name} height is 256");
        }

        // 5. VigorPower + MakeshiftSwordPower vs Entomancer (PersonalHivePower creates Dazed mid-attack):
        // Verify Vigor gained mid-attack does not leave a stale commandToModify and continues boosting subsequent attacks!
        var pcs = player.PlayerCombatState!;
        foreach (var c in pcs.Hand.Cards.ToList())
            await CardPileCmd.Add(c, PileType.Discard);
        await PlayerCmd.GainEnergy(6, player);
        await CreatureCmd.SetMaxAndCurrentHp(enemy, 200m);
        await PowerCmd.Apply<MakeshiftSwordPower>(new ThrowingPlayerChoiceContext(), player.Creature, 3m, player.Creature, null);
        await PowerCmd.Apply<PersonalHivePower>(new ThrowingPlayerChoiceContext(), enemy, 1m, enemy, null);

        var s1 = combatState.CreateCard<PackmasterStrike>(player);
        var s2 = combatState.CreateCard<PackmasterStrike>(player);
        var s3 = combatState.CreateCard<PackmasterStrike>(player);
        var s4 = combatState.CreateCard<PackmasterStrike>(player);
        await CardPileCmd.Add(s1, PileType.Hand);
        await CardPileCmd.Add(s2, PileType.Hand);
        await CardPileCmd.Add(s3, PileType.Hand);
        await CardPileCmd.Add(s4, PileType.Hand);

        // Attack #1 (0 Vigor): deals 6, Entomancer PersonalHive creates Dazed -> MakeshiftSword grants 3 Vigor.
        int hpBefore1 = enemy.CurrentHp;
        AutoTestAssert.True(s1.TryManualPlay(enemy), "Play Strike #1 vs PersonalHive");
        await RunManager.Instance.ActionExecutor.FinishedExecutingActions();
        AutoTestAssert.Equal(6, hpBefore1 - enemy.CurrentHp, "Strike #1 dealt base 6 damage");
        AutoTestAssert.Equal(3, player.Creature.GetPowerAmount<VigorPower>(), "MakeshiftSword granted 3 Vigor from Entomancer Dazed");

        // Attack #2 (3 Vigor): deals 6 + 3 = 9, Entomancer PersonalHive creates Dazed mid-attack -> +3 Vigor, consumes 3 -> 3 Vigor remains!
        int hpBefore2 = enemy.CurrentHp;
        AutoTestAssert.True(s2.TryManualPlay(enemy), "Play Strike #2 vs PersonalHive");
        await RunManager.Instance.ActionExecutor.FinishedExecutingActions();
        AutoTestAssert.Equal(9, hpBefore2 - enemy.CurrentHp, "Strike #2 boosted by 3 Vigor (dealt 9)");
        AutoTestAssert.Equal(3, player.Creature.GetPowerAmount<VigorPower>(), "3 Vigor remains after mid-attack MakeshiftSword gain + original 3 consumed");

        // Attack #3 (3 Vigor from surviving VigorPower instance!): MUST still boost damage to 9 (previously dealt 6 with stale commandToModify!).
        int hpBefore3 = enemy.CurrentHp;
        AutoTestAssert.True(s3.TryManualPlay(enemy), "Play Strike #3 vs PersonalHive");
        await RunManager.Instance.ActionExecutor.FinishedExecutingActions();
        AutoTestAssert.Equal(9, hpBefore3 - enemy.CurrentHp, "Strike #3 STILL boosted by surviving 3 Vigor (dealt 9)");
        AutoTestAssert.Equal(3, player.Creature.GetPowerAmount<VigorPower>(), "3 Vigor remains after Strike #3");

        // Remove PersonalHive -> Attack #4 deals 9 and consumes all remaining Vigor cleanly to 0!
        await PowerCmd.Remove<PersonalHivePower>(enemy);
        int hpBefore4 = enemy.CurrentHp;
        AutoTestAssert.True(s4.TryManualPlay(enemy), "Play Strike #4 after PersonalHive removed");
        await RunManager.Instance.ActionExecutor.FinishedExecutingActions();
        AutoTestAssert.Equal(9, hpBefore4 - enemy.CurrentHp, "Strike #4 boosted by 3 Vigor (dealt 9)");
        AutoTestAssert.Equal(0, player.Creature.GetPowerAmount<VigorPower>(), "All Vigor consumed cleanly to 0");
    }

    private static async Task TestBugFixesAuditRegression()
    {
        // 1. Audit ALL Packmaster & Downfall cards (unupgraded + upgraded) for duplicate rendered keyword lines.
        string[] autoKeywords = ["Exhaust.", "Innate.", "Retain.", "Ethereal.", "Unplayable."];
        var dupes = new List<string>();
        foreach (var canonical in ModelDb.AllCards)
        {
            if (canonical is not (PackmasterCard or DownfallCard))
                continue;

            for (int upg = 0; upg <= 1; upg++)
            {
                var card = (CardModel)canonical.MutableClone();
                if (upg == 1)
                {
                    if (!card.IsUpgradable)
                        continue;
                    card.UpgradeInternal(silent: true);
                    card.FinalizeUpgradeInternal();
                }

                string rendered = card.GetDescriptionForPile(PileType.None);
                // Strip BBCode tags so [gold]Exhaust.[/gold] and plain Exhaust. are counted consistently.
                string plain = System.Text.RegularExpressions.Regex.Replace(rendered, @"\[[^\]]+\]", "");
                foreach (var kw in autoKeywords)
                {
                    int matches = System.Text.RegularExpressions.Regex.Matches(
                        plain,
                        $@"(?:^|\n|\.\s+){System.Text.RegularExpressions.Regex.Escape(kw)}(?=$|\n|\s)").Count;
                    if (matches > 1)
                    {
                        dupes.Add($"{card.Id.Entry}{(upg == 1 ? "+" : "")}: '{kw}' x{matches}");
                    }
                }
            }
        }
        AutoTestAssert.Equal(0, dupes.Count, $"Zero duplicate auto-rendered keywords across all cards (found: {string.Join(", ", dupes.Take(10))})");

        // 2. Audit Token/Choice cards excluded from generated pools (GhostClaw, ShiftingAttack, ShiftingBlock, etc.).
        var leakedTokens = ModelDb.AllCards
            .Where(c => c is PackmasterCard or DownfallCard)
            .Where(c => c.Rarity == CardRarity.Token && (c.CanBeGeneratedInCombat || c.CanBeGeneratedByModifiers))
            .Select(c => c.Id.Entry)
            .ToList();
        AutoTestAssert.Equal(0, leakedTokens.Count, $"Zero Token cards allowed in generated pools (found: {string.Join(", ", leakedTokens.Take(10))})");

        AutoTestAssert.True(!ModelDb.Card<GhostClaw>().CanBeGeneratedInCombat, "GhostClaw excluded from combat generation");
        AutoTestAssert.True(!ModelDb.Card<ShiftingAttack>().CanBeGeneratedInCombat, "ShiftingAttack excluded from combat generation");
        AutoTestAssert.True(!ModelDb.Card<ShiftingBlock>().CanBeGeneratedInCombat, "ShiftingBlock excluded from combat generation");
        AutoTestAssert.True(!ModelDb.Card<RipArtCard>().CanBeGeneratedInCombat, "RipArtCard excluded from combat generation");
        AutoTestAssert.True(!ModelDb.Card<Cannonball>().CanBeGeneratedInCombat, "Cannonball excluded from combat generation");
        AutoTestAssert.True(!ModelDb.Card<Fertilizer>().CanBeGeneratedInCombat, "Fertilizer excluded from combat generation");
        AutoTestAssert.True(!ModelDb.Card<Miracle>().CanBeGeneratedInCombat, "Miracle excluded from combat generation");
        AutoTestAssert.True(!ModelDb.Card<PmLessonLearned>().CanBeGeneratedInCombat, "PmLessonLearned excluded from combat generation");
        AutoTestAssert.True(!ModelDb.Card<CarvingKnife>().CanBeGeneratedInCombat, "CarvingKnife excluded from combat generation");

        var filteredCombat = CardFactory.FilterForCombat(ModelDb.CardPool<PackmasterCardPool>().AllCards).ToList();
        AutoTestAssert.True(!filteredCombat.Any(c => c.Rarity == CardRarity.Token), "CardFactory.FilterForCombat excludes all Packmaster Token cards");

        // 3. HoverTip coverage for Oblivion Orb, Fallout Power, and Packmaster Orbs.
        var emptinessTips = ModelDb.Card<Emptiness>().HoverTips.OfType<HoverTip>().ToList();
        AutoTestAssert.True(emptinessTips.Any(t => t.Title == "Oblivion" && !string.IsNullOrWhiteSpace(t.Description)), "Emptiness shows Oblivion orb hover tip");
        AutoTestAssert.True(emptinessTips.Any(t => t.Title == "Ruin" && !string.IsNullOrWhiteSpace(t.Description)), "Emptiness shows Ruin power hover tip");

        var chainTips = ModelDb.Card<ChainReaction>().HoverTips.OfType<HoverTip>().ToList();
        AutoTestAssert.True(chainTips.Any(t => t.Title == "Fallout" && !string.IsNullOrWhiteSpace(t.Description)), "ChainReaction shows Fallout power hover tip");

        var atomicTips = ModelDb.Card<AtomicPiledriver>().HoverTips.OfType<HoverTip>().ToList();
        AutoTestAssert.True(atomicTips.Any(t => t.Title == "Fallout" && !string.IsNullOrWhiteSpace(t.Description)), "AtomicPiledriver shows Fallout power hover tip");

        var oblivionOrbTips = ModelDb.Orb<OblivionOrb>().HoverTips.OfType<HoverTip>().ToList();
        AutoTestAssert.True(oblivionOrbTips.Any(t => t.Title == "Oblivion" && !string.IsNullOrWhiteSpace(t.Description)), "OblivionOrb exposes own description");
        AutoTestAssert.True(oblivionOrbTips.Any(t => t.Title == "Ruin" && !string.IsNullOrWhiteSpace(t.Description)), "OblivionOrb exposes Ruin hover tip");

        // 4. Death animation support for ThePackmaster.
        AutoTestAssert.True(
            DownfallSpriteAnimatorHelper.TryGetIdleStyle(ModelDb.Character<ThePackmaster>(), out var pmIdleStyle),
            "ThePackmaster is supported by DownfallSpriteAnimatorHelper");
        AutoTestAssert.Equal(DownfallIdleStyle.Grounded, pmIdleStyle, "ThePackmaster uses Grounded idle style");

        // 5. PmAllForOne & PmScrape must NOT return/keep Infection or Dazed (-1 cost Status cards),
        //    while still returning/keeping real 0-cost playable cards.
        var (player, _, combatState) = await StartCombatAsync("PM_AUDIT_01");
        var pcs = player.PlayerCombatState!;
        await PrepCombatArenaAsync(player, combatState);
        var enemy = combatState.HittableEnemies.First();
        await CreatureCmd.SetMaxAndCurrentHp(enemy, 200m);

        foreach (var c in pcs.Hand.Cards.ToList())
            await CardPileCmd.Add(c, PileType.Draw);
        foreach (var c in pcs.DiscardPile.Cards.ToList())
            await CardPileCmd.Add(c, PileType.Draw);

        var infection1 = combatState.CreateCard<VanillaCards.Infection>(player);
        var dazed1 = combatState.CreateCard<VanillaCards.Dazed>(player);
        var zeroAtk = combatState.CreateCard<GhostClaw>(player);
        var oneCostAtk = combatState.CreateCard<PackmasterStrike>(player);
        await CardPileCmd.Add(infection1, PileType.Discard);
        await CardPileCmd.Add(dazed1, PileType.Discard);
        await CardPileCmd.Add(zeroAtk, PileType.Discard);
        await CardPileCmd.Add(oneCostAtk, PileType.Discard);

        var afo = combatState.CreateCard<PmAllForOne>(player);
        await CardPileCmd.Add(afo, PileType.Hand);
        AutoTestAssert.True(afo.TryManualPlay(enemy), "Play PmAllForOne");
        await RunManager.Instance.ActionExecutor.FinishedExecutingActions();

        AutoTestAssert.True(pcs.Hand.Cards.Contains(zeroAtk), "PmAllForOne pulled back 0-cost Attack");
        AutoTestAssert.True(!pcs.Hand.Cards.Contains(infection1), "PmAllForOne did NOT pull back Infection");
        AutoTestAssert.True(!pcs.Hand.Cards.Contains(dazed1), "PmAllForOne did NOT pull back Dazed");
        AutoTestAssert.True(!pcs.Hand.Cards.Contains(oneCostAtk), "PmAllForOne did NOT pull back 1-cost Attack");

        // Test PmScrape with Infection and 0-cost Attack on top of Draw Pile.
        foreach (var c in pcs.Hand.Cards.ToList())
            await CardPileCmd.Add(c, PileType.Discard);
        foreach (var c in pcs.DrawPile.Cards.ToList())
            await CardPileCmd.Add(c, PileType.Discard);

        var infection2 = combatState.CreateCard<VanillaCards.Infection>(player);
        var zeroSkill = combatState.CreateCard<Miracle>(player);
        await CardPileCmd.Add(infection2, PileType.Draw, CardPilePosition.Top);
        await CardPileCmd.Add(zeroSkill, PileType.Draw, CardPilePosition.Top);

        var scrape = combatState.CreateCard<PmScrape>(player);
        await CardPileCmd.Add(scrape, PileType.Hand);
        AutoTestAssert.True(scrape.TryManualPlay(enemy), "Play PmScrape");
        await RunManager.Instance.ActionExecutor.FinishedExecutingActions();

        AutoTestAssert.True(pcs.Hand.Cards.Contains(zeroSkill), "PmScrape kept 0-cost playable card in Hand");
        AutoTestAssert.True(!pcs.Hand.Cards.Contains(infection2), "PmScrape discarded Infection");

        // 6. Kaiser Crab SurroundedPower facing: NullHammer targeting left enemy flips SurroundedPower.Facing
        //    and DownfallSpriteAnimator preserves negative Scale.X across idle _Process frames, then flips back on right enemy.
        var leftEnemy = enemy;
        var rightEnemy = await CreatureCmd.Add<MegaCrit.Sts2.Core.Models.Monsters.Nibbit>(combatState);
        await CreatureCmd.SetMaxAndCurrentHp(rightEnemy, 200m);
        await PowerCmd.Apply<SurroundedPower>(new ThrowingPlayerChoiceContext(), player.Creature, 1m, rightEnemy, null);
        await PowerCmd.Apply<BackAttackLeftPower>(new ThrowingPlayerChoiceContext(), leftEnemy, 1m, leftEnemy, null);
        await PowerCmd.Apply<BackAttackRightPower>(new ThrowingPlayerChoiceContext(), rightEnemy, 1m, rightEnemy, null);

        var surrounded = AutoTestAssert.NotNull(player.Creature.GetPower<SurroundedPower>(), "SurroundedPower applied");
        AutoTestAssert.Equal(SurroundedPower.Direction.Right, surrounded.Facing, "SurroundedPower starts facing Right");

        var testSprite = new Sprite2D { Scale = new Vector2(1f, 1f) };
        try
        {
            var animator = AutoTestAssert.NotNull(
                DownfallSpriteAnimator.Attach(testSprite, DownfallIdleStyle.Grounded, player.Creature, allowInNonInteractive: true),
                "Attached DownfallSpriteAnimator for facing test");
            animator._Process(0.1);
            AutoTestAssert.True(testSprite.Scale.X > 0f, "Sprite faces right (+X) initially");

            var nullHammer = combatState.CreateCard<Packmaster.Cards.Thievery.NullHammer>(player);
            await CardPileCmd.Add(nullHammer, PileType.Hand);
            AutoTestAssert.True(nullHammer.TryManualPlay(leftEnemy), "Play NullHammer targeting left enemy");
            await RunManager.Instance.ActionExecutor.FinishedExecutingActions();
            AutoTestAssert.Equal(SurroundedPower.Direction.Left, surrounded.Facing, "NullHammer flipped SurroundedPower to Left");

            animator.SyncFacing();
            AutoTestAssert.True(testSprite.Scale.X < 0f, "Sprite scale flipped to negative (-X) when facing Left");
            animator._Process(0.25);
            AutoTestAssert.True(testSprite.Scale.X < 0f, "Sprite stays flipped (-X) across _Process idle frames");

            var rightStrike = combatState.CreateCard<PackmasterStrike>(player);
            await CardPileCmd.Add(rightStrike, PileType.Hand);
            AutoTestAssert.True(rightStrike.TryManualPlay(rightEnemy), "Play Strike targeting right enemy");
            await RunManager.Instance.ActionExecutor.FinishedExecutingActions();
            AutoTestAssert.Equal(SurroundedPower.Direction.Right, surrounded.Facing, "Targeting right enemy flipped SurroundedPower back to Right");

            animator.SyncFacing();
            animator._Process(0.25);
            AutoTestAssert.True(testSprite.Scale.X > 0f, "Sprite flipped back to positive (+X) when facing Right");
        }
        finally
        {
            testSprite.Free();
        }

        // 7. SkipNextTurnPower runs in AfterAutoPrePlayPhaseEnteredLate (NOT AfterPlayerTurnStart),
        //    so start-of-turn Flow hooks complete before the turn is ended.
        await PowerCmd.Apply<SkipNextTurnPower>(new ThrowingPlayerChoiceContext(), player.Creature, 1m, player.Creature, null);
        var skipPower = player.Creature.GetPower<SkipNextTurnPower>();
        AutoTestAssert.NotNull(skipPower, "SkipNextTurnPower applied");
        await skipPower!.AfterPlayerTurnStart(new ThrowingPlayerChoiceContext(), player);
        AutoTestAssert.Equal(1, player.Creature.GetPowerAmount<SkipNextTurnPower>(), "SkipNextTurnPower does NOT consume during AfterPlayerTurnStart");
        await skipPower.AfterAutoPrePlayPhaseEnteredLate(new ThrowingPlayerChoiceContext(), player);
        AutoTestAssert.Equal(0, player.Creature.GetPowerAmount<SkipNextTurnPower>(), "SkipNextTurnPower triggers and decrements in AfterAutoPrePlayPhaseEnteredLate");
    }

    private static async Task TestLessonLearnedFatalLastEnemy()
    {
        // PmLessonLearned Fatal upgrade MUST work even when killing the LAST enemy in combat (IsEnding == true)!
        var (llPlayer, _, llCombat) = await StartCombatAsync("PM_LL_FATAL_01");
        await PrepCombatArenaAsync(llPlayer, llCombat);
        var llEnemies = llCombat.HittableEnemies.ToList();
        for (int i = 1; i < llEnemies.Count; i++)
        {
            await CreatureCmd.Kill(llEnemies[i]);
        }
        var lastEnemy = llCombat.HittableEnemies.Single();
        await CreatureCmd.SetMaxAndCurrentHp(lastEnemy, 5m);

        int upgradedBefore = llPlayer.Deck.Cards.Count(c => c.IsUpgraded);
        var lessonLearned = llCombat.CreateCard<PmLessonLearned>(llPlayer);
        await CardPileCmd.Add(lessonLearned, PileType.Hand);
        AutoTestAssert.True(lessonLearned.TryManualPlay(lastEnemy), "Play PmLessonLearned killing last enemy");
        await RunManager.Instance.ActionExecutor.FinishedExecutingActions();

        int upgradedAfter = llPlayer.Deck.Cards.Count(c => c.IsUpgraded);
        AutoTestAssert.Equal(upgradedBefore + 1, upgradedAfter, "PmLessonLearned permanently upgraded a Deck card even when killing the final enemy");
    }

    private static async Task TestTurnFlowAndExtraTurnInteractions()
    {
        var (player, _, combatState) = await StartCombatAsync("PM_TURNFLOW_01");
        var pcs = player.PlayerCombatState!;
        await PrepCombatArenaAsync(player, combatState);

        // 1. Ally extra-turn (empty participants / non-owner participants) MUST NOT trigger RememberPower,
        //    expire CoalescencePower, or scale Retained hand cards (PmSandsOfTime / Greatsword).
        await PowerCmd.Apply<RememberPower>(new ThrowingPlayerChoiceContext(), player.Creature, 1m, player.Creature, null);
        await PowerCmd.Apply<Downfall.Hermit.Powers.CoalescencePower>(new ThrowingPlayerChoiceContext(), player.Creature, 1m, player.Creature, null);
        var sands = combatState.CreateCard<PmSandsOfTime>(player);
        var greatsword = combatState.CreateCard<Greatsword>(player);
        await CardPileCmd.Add(sands, PileType.Hand);
        await CardPileCmd.Add(greatsword, PileType.Hand);
        decimal gsDmgBefore = greatsword.DynamicVars.Damage.BaseValue;
        int sandsCostBefore = sands.EnergyCost.GetResolved();
        int handCountBefore = pcs.Hand.Cards.Count;

        var otherParticipants = Array.Empty<Creature>();
        var remember = player.Creature.GetPower<RememberPower>()!;
        var coalescence = player.Creature.GetPower<Downfall.Hermit.Powers.CoalescencePower>()!;
        await remember.BeforeSideTurnEnd(new ThrowingPlayerChoiceContext(), CombatSide.Player, otherParticipants);
        await coalescence.AfterSideTurnEnd(new ThrowingPlayerChoiceContext(), CombatSide.Player, otherParticipants);
        await sands.AfterSideTurnEnd(new ThrowingPlayerChoiceContext(), CombatSide.Player, otherParticipants);
        await greatsword.AfterSideTurnEnd(new ThrowingPlayerChoiceContext(), CombatSide.Player, otherParticipants);

        AutoTestAssert.Equal(handCountBefore, pcs.Hand.Cards.Count, "RememberPower did not fire when Owner not in participants");
        AutoTestAssert.Equal(1, player.Creature.GetPowerAmount<Downfall.Hermit.Powers.CoalescencePower>(), "CoalescencePower did not expire when Owner not in participants");
        AutoTestAssert.Equal(sandsCostBefore, sands.EnergyCost.GetResolved(), "PmSandsOfTime did not reduce cost on ally extra turn");
        AutoTestAssert.Equal(gsDmgBefore, greatsword.DynamicVars.Damage.BaseValue, "Greatsword did not gain damage on ally extra turn");

        // 2. CoalescencePower.BeforeFlush skips prompting when WellLaidPlansPower (ShouldFlush == false) is active.
        await PowerCmd.Apply<WellLaidPlansPower>(new ThrowingPlayerChoiceContext(), player.Creature, 1m, player.Creature, null);
        await coalescence.BeforeFlush(new ThrowingPlayerChoiceContext(), player);
        AutoTestAssert.Equal(0, player.Creature.GetPowerAmount<Downfall.Hermit.Powers.CoalescencePower>(), "CoalescencePower removed cleanly under WellLaidPlans without prompting");
        await PowerCmd.Remove<WellLaidPlansPower>(player.Creature);
        await PowerCmd.Remove<RememberPower>(player.Creature);

        // 3. Pael's Eye + SkipNextTurnPower: skipping turn without playing cards triggers Pael's Eye extra turn cleanly!
        var paelsEye = ModelDb.Relic<MegaCrit.Sts2.Core.Models.Relics.PaelsEye>().ToMutable();
        await RelicCmd.Obtain(paelsEye, player);
        await PowerCmd.Apply<SkipNextTurnPower>(new ThrowingPlayerChoiceContext(), player.Creature, 1m, player.Creature, null);
        AutoTestAssert.True(paelsEye.ShouldTakeExtraTurnEarly(player), "PaelsEye recognizes 0 cards played on turn");
    }

    private static int CountSubstringOccurrences(string text, string value)
    {
        int count = 0;
        int idx = 0;
        while ((idx = text.IndexOf(value, idx, StringComparison.OrdinalIgnoreCase)) >= 0)
        {
            count++;
            idx += value.Length;
        }
        return count;
    }
}
