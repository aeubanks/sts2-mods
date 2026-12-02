using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Helpers;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Models.Orbs;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.Runs;
using Packmaster.Cards;
using Packmaster.Cards.AllForOne;
using Packmaster.Cards.Bulwark;
using Packmaster.Cards.Creativity;
using Packmaster.Cards.Defect;
using Packmaster.Cards.Ironclad;
using Packmaster.Cards.Poison;
using Packmaster.Cards.Silent;
using Packmaster.Cards.Status;
using Packmaster.Cards.Watcher;
using Packmaster.Config;
using Packmaster.Packs;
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
        tests.Add(("AllForOnePackInCombat", TestAllForOnePackInCombat));
        tests.Add(("BulwarkPackInCombat", TestBulwarkPackInCombat));
        tests.Add(("PoisonPackInCombat", TestPoisonPackInCombat));
        tests.Add(("StatusPackInCombat", TestStatusPackInCombat));
        tests.Add(("PackFilterModConfig", TestPackFilterModConfig));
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
}
