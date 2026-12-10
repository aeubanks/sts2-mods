using System.Diagnostics;
using System.Runtime.InteropServices;
using Godot;
using MegaCrit.Sts2.Core.Assets;
using MegaCrit.Sts2.Core.AutoSlay.Helpers;
using MegaCrit.Sts2.Core.Entities.CardRewardAlternatives;
using MegaCrit.Sts2.Core.GameActions;
using MegaCrit.Sts2.Core.Map;
using MegaCrit.Sts2.Core.Nodes;
using MegaCrit.Sts2.Core.Random;
using MegaCrit.Sts2.Core.Saves;
using MegaCrit.Sts2.Core.Settings;
using MegaCrit.Sts2.Core.TestSupport;
using MegaCrit.Sts2.Core.Unlocks;

namespace RandomSts1Mods.Testing;

internal static class AutoTestAssert
{
    public static void True(bool condition, string message)
    {
        if (!condition)
            throw new Exception($"Assertion failed: {message}");
    }

    public static void Equal<T>(T expected, T actual, string message)
    {
        if (!EqualityComparer<T>.Default.Equals(expected, actual))
            throw new Exception($"Assertion failed ({message}): expected '{expected}', got '{actual}'");
    }

    public static T NotNull<T>(T? value, string message) where T : class
    {
        if (value is null)
            throw new Exception($"Assertion failed (not null): {message}");
        return value;
    }
}

internal static class AutoTestHarness
{
    private static int _unhandledErrors;
    private static ICardSelector _activeCardSelector = new AutoSlayCardSelector(new Rng(1));

    public static ICardSelector ActiveCardSelector
    {
        get => _activeCardSelector;
        set => _activeCardSelector = value;
    }

    private sealed class DelegatingCardSelector : ICardSelector
    {
        public Task<IEnumerable<CardModel>> GetSelectedCards(IEnumerable<CardModel> options, int minSelect, int maxSelect) =>
            _activeCardSelector.GetSelectedCards(options, minSelect, maxSelect);

        public CardRewardSelection GetSelectedCardReward(
            IReadOnlyList<CardCreationResult> options,
            IReadOnlyList<CardRewardAlternative> alternatives) =>
            _activeCardSelector.GetSelectedCardReward(options, alternatives);
    }

    private sealed class PredicateCardSelector(Func<CardModel, bool> preferred) : ICardSelector
    {
        public Task<IEnumerable<CardModel>> GetSelectedCards(IEnumerable<CardModel> options, int minSelect, int maxSelect)
        {
            var list = options.ToList();
            var matched = list.Where(preferred).Take(maxSelect).ToList();
            if (matched.Count < minSelect)
                matched.AddRange(list.Except(matched).Take(minSelect - matched.Count));
            return Task.FromResult<IEnumerable<CardModel>>(matched);
        }

        public CardRewardSelection GetSelectedCardReward(
            IReadOnlyList<CardCreationResult> options,
            IReadOnlyList<CardRewardAlternative> alternatives) =>
            new AutoSlayCardSelector(new Rng(1)).GetSelectedCardReward(options, alternatives);
    }

    private sealed class CancelSelector : ICardSelector
    {
        public Task<IEnumerable<CardModel>> GetSelectedCards(IEnumerable<CardModel> options, int minSelect, int maxSelect) =>
            Task.FromResult(Enumerable.Empty<CardModel>());

        public CardRewardSelection GetSelectedCardReward(
            IReadOnlyList<CardCreationResult> options,
            IReadOnlyList<CardRewardAlternative> alternatives) =>
            new AutoSlayCardSelector(new Rng(1)).GetSelectedCardReward(options, alternatives);
    }

    private sealed class CardSelectorScope : IDisposable
    {
        private readonly ICardSelector _previous;
        public CardSelectorScope(ICardSelector next)
        {
            _previous = _activeCardSelector;
            _activeCardSelector = next;
        }
        public void Dispose() => _activeCardSelector = _previous;
    }

    public static IDisposable PreferCards(Func<CardModel, bool> preferred) =>
        new CardSelectorScope(new PredicateCardSelector(preferred));

    public static IDisposable CancelCardSelection() =>
        new CardSelectorScope(new CancelSelector());

    public static void Log(string msg)
    {
        Console.WriteLine($"[AUTOTEST] {msg}");
        Console.Out.Flush();
    }

    public static async Task RunSuiteAsync(
        string filterEnvVar,
        string shardEnvVar,
        IReadOnlyList<(string Name, Func<Task> Run)> tests,
        Action cleanupRun,
        int perTestTimeoutSeconds = 45)
    {
        int passed = 0;
        int failed = 0;
        int exitCode = 1;
        Volatile.Write(ref _unhandledErrors, 0);

        void OnUnobserved(object? _, UnobservedTaskExceptionEventArgs e)
        {
            Interlocked.Increment(ref _unhandledErrors);
            Log($"UNOBSERVED EXCEPTION: {e.Exception}");
            e.SetObserved();
        }

        void OnUnhandled(object _, UnhandledExceptionEventArgs e)
        {
            Interlocked.Increment(ref _unhandledErrors);
            Log($"UNHANDLED EXCEPTION: {e.ExceptionObject}");
        }

        TaskScheduler.UnobservedTaskException += OnUnobserved;
        AppDomain.CurrentDomain.UnhandledException += OnUnhandled;

        try
        {
            Log("Waiting for NGame.GameStartupComplete...");
            var suiteTimer = Stopwatch.StartNew();
            await NGame.Instance!.GameStartupComplete.WaitAsync(TimeSpan.FromSeconds(45));
            Log($"Startup ready in {suiteTimer.Elapsed.TotalSeconds:F1}s");

            // Headless fast-execution settings: skip FTUE popups, skip asset preloads,
            // instant fast mode, and accelerate Godot card-pile Tweens so tests don't idle-sleep.
            NonInteractiveMode.AutoSlayerCheck = () => true;
            SaveManager.Instance.PrefsSave.FastMode = FastModeType.Instant;
            SaveManager.Instance.SetFtuesEnabled(false);
            PreloadManager.Enabled = false;

            var filter = System.Environment.GetEnvironmentVariable(filterEnvVar);
            var shardSpec = System.Environment.GetEnvironmentVariable(shardEnvVar);
            int shardIndex = 0;
            int shardCount = 1;
            if (!string.IsNullOrWhiteSpace(shardSpec))
            {
                var parts = shardSpec.Split('/');
                if (parts.Length != 2
                    || !int.TryParse(parts[0], out int idx)
                    || !int.TryParse(parts[1], out int cnt)
                    || cnt <= 0 || idx < 0 || idx >= cnt)
                {
                    throw new ArgumentException($"Invalid {shardEnvVar}='{shardSpec}' (expected 0-indexed 'i/N')");
                }
                shardIndex = idx;
                shardCount = cnt;
            }

            int matchedIndex = 0;
            foreach (var (name, run) in tests)
            {
                if (!string.IsNullOrEmpty(filter) && !name.Contains(filter, StringComparison.OrdinalIgnoreCase))
                    continue;
                if (matchedIndex++ % shardCount != shardIndex)
                    continue;

                var errorsBefore = Volatile.Read(ref _unhandledErrors);
                var testTimer = Stopwatch.StartNew();
                try
                {
                    _activeCardSelector = new AutoSlayCardSelector(new Rng(1));
                    using var selectorScope = CardSelectorStack.SetTestSelector(new DelegatingCardSelector());
                    Log($"RUN  {name}");
                    await run().WaitAsync(TimeSpan.FromSeconds(perTestTimeoutSeconds));
                    AutoTestAssert.Equal(errorsBefore, Volatile.Read(ref _unhandledErrors), $"{name} triggered unhandled background exceptions");
                    passed++;
                    Log($"PASS {name} ({testTimer.Elapsed.TotalSeconds:F1}s)");
                }
                catch (Exception ex)
                {
                    failed++;
                    Log($"FAIL {name} ({testTimer.Elapsed.TotalSeconds:F1}s): {ex}");
                }
                finally
                {
                    cleanupRun();
                }
            }

            var totalUnhandled = Volatile.Read(ref _unhandledErrors);
            if (failed == 0 && totalUnhandled == 0 && matchedIndex > 0)
            {
                exitCode = 0;
                Log($"SUMMARY: ALL PASSED ({passed}/{passed}) in {suiteTimer.Elapsed.TotalSeconds:F1}s");
            }
            else
            {
                exitCode = 1;
                Log($"SUMMARY: FAILED (passed={passed}, failed={failed}, matched={matchedIndex}, unhandled={totalUnhandled}) in {suiteTimer.Elapsed.TotalSeconds:F1}s");
            }
        }
        catch (Exception ex)
        {
            Log($"FATAL RUNNER ERROR: {ex}");
            exitCode = 1;
        }
        finally
        {
            TaskScheduler.UnobservedTaskException -= OnUnobserved;
            AppDomain.CurrentDomain.UnhandledException -= OnUnhandled;
            FastExit(exitCode);
        }
    }

    [DllImport("libc", EntryPoint = "_exit")]
    private static extern void PosixExit(int status);

    public static void FastExit(int exitCode)
    {
        Console.Out.Flush();
        Console.Error.Flush();
        if (OperatingSystem.IsLinux())
        {
            PosixExit(exitCode);
        }
        NGame.Instance?.GetTree()?.Quit(exitCode);
    }

    public static void CleanupRun()
    {
        if (RunManager.Instance.IsInProgress)
        {
            RunManager.Instance.CleanUp(graceful: false);
        }
    }

    public static void CollectNodes<T>(Node root, List<T> results) where T : Node
    {
        if (root is T match && !match.IsQueuedForDeletion())
            results.Add(match);
        foreach (var child in root.GetChildren())
            CollectNodes(child, results);
    }

    public static async Task<(Player Player, RunState RunState, CombatState CombatState)> StartCombatAsync<TCharacter>(string seed)
        where TCharacter : CharacterModel
    {
        var player = Player.CreateForNewRun<TCharacter>(new UnlockState(SaveManager.Instance.Progress), 1uL);
        var runState = await NGame.Instance!.StartNewSingleplayerRun(
            player,
            shouldSave: false,
            ActModel.GetDefaultList(),
            Array.Empty<ModifierModel>(),
            seed,
            GameMode.Standard,
            isCustomGame: false);

        var encounter = ModelDb.Encounter<MegaCrit.Sts2.Core.Models.Encounters.NibbitsWeak>().ToMutable();
        await RunManager.Instance.EnterRoomDebug(RoomType.Monster, MapPointType.Monster, encounter, showTransition: false);
        await WaitUntilAsync(() =>
            CombatManager.Instance.IsInProgress
            && !CombatManager.Instance.PlayerActionsDisabled
            && player.PlayerCombatState is not null
            && !RunManager.Instance.ActionExecutor.IsRunning);

        var combatRoom = AutoTestAssert.NotNull(runState.CurrentRoom as CombatRoom, "Entered CombatRoom");
        var combatState = AutoTestAssert.NotNull(combatRoom.CombatState, "CombatState active");
        return (player, runState, combatState);
    }

    public static async Task EndTurnAndWaitForRoundAsync(Player player, int targetRound)
    {
        var tcs = new TaskCompletionSource();
        void OnTurnStarted(CombatState state)
        {
            if (state.CurrentSide == CombatSide.Player && state.RoundNumber >= targetRound)
                tcs.TrySetResult();
        }

        CombatManager.Instance.TurnStarted += OnTurnStarted;
        try
        {
            int currentRound = player.Creature.CombatState?.RoundNumber ?? (targetRound - 1);
            RunManager.Instance.ActionQueueSynchronizer.RequestEnqueue(new EndPlayerTurnAction(player, currentRound));
            await tcs.Task.WaitAsync(TimeSpan.FromSeconds(15));
            await WaitUntilAsync(() => !CombatManager.Instance.PlayerActionsDisabled && !RunManager.Instance.ActionExecutor.IsRunning);
        }
        finally
        {
            CombatManager.Instance.TurnStarted -= OnTurnStarted;
        }
    }

    public static async Task WaitUntilAsync(Func<bool> predicate, int timeoutMs = 15000)
    {
        var deadline = System.Environment.TickCount64 + timeoutMs;
        while (!predicate())
        {
            if (System.Environment.TickCount64 > deadline)
                throw new TimeoutException($"Condition not met within {timeoutMs}ms.");
            await Task.Delay(5);
        }
    }
}
