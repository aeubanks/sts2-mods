using System.Reflection;
using BaseLib.Config;
using Downfall.Testing;
using Godot;
using Godot.Bridge;
using HarmonyLib;
using MegaCrit.Sts2.Core.Logging;
using MegaCrit.Sts2.Core.Modding;
using Packmaster.Config;
using Packmaster.Core;
using Packmaster.Packs;
using Packmaster.Testing;
using RandomSts1Mods.Testing;

namespace RandomSts1Mods;

[ModInitializer("Initialize")]
public static class MainFile
{
    public const string ModId = "RandomSts1Mods";

    public static MegaCrit.Sts2.Core.Logging.Logger Logger { get; } = new(ModId, LogType.Generic);

    public static void Initialize()
    {
        var assembly = Assembly.GetExecutingAssembly();
        ScriptManagerBridge.LookupScriptsInAssembly(assembly);

        ModConfigRegistry.Register(ModId, new PackmasterConfig());
        PackDefinitions.RegisterAll();
        PackRunState.Initialize();
        PackmasterCardModifiers.Initialize();

        var harmony = new Harmony(ModId);
        harmony.PatchAll(assembly);

        var mpRole = System.Environment.GetEnvironmentVariable("MP_AUTOTEST");
        if (!string.IsNullOrWhiteSpace(mpRole))
        {
            Callable.From(() => MultiplayerAutoTestRunner.Start(mpRole)).CallDeferred();
        }
        else if (System.Environment.GetEnvironmentVariable("ALL_AUTOTEST") == "1")
        {
            Callable.From(() =>
            {
                var combined = PackmasterAutoTestRunner.GetAllTests()
                    .Select(t => ($"Packmaster/{t.Name}", t.Run))
                    .Concat(DownfallAutoTestRunner.GetAllTests().Select(t => ($"Downfall/{t.Name}", t.Run)))
                    .ToList();
                _ = AutoTestHarness.RunSuiteAsync(
                    "ALL_AUTOTEST_FILTER",
                    "ALL_AUTOTEST_SHARD",
                    combined,
                    PackmasterAutoTestRunner.CleanupRun,
                    perTestTimeoutSeconds: 45);
            }).CallDeferred();
        }
        else if (System.Environment.GetEnvironmentVariable("PACKMASTER_AUTOTEST") == "1")
        {
            Callable.From(PackmasterAutoTestRunner.Start).CallDeferred();
        }
        else if (System.Environment.GetEnvironmentVariable("DOWNFALL_AUTOTEST") == "1")
        {
            Callable.From(DownfallAutoTestRunner.Start).CallDeferred();
        }

        Logger.Info($"{ModId} initialized.");
    }
}
