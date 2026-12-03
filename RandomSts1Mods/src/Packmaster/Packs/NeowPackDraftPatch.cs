using Godot;
using HarmonyLib;
using MegaCrit.Sts2.Core.Context;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Events;
using MegaCrit.Sts2.Core.Helpers;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Events;
using MegaCrit.Sts2.Core.Nodes.Events;
using MegaCrit.Sts2.Core.Random;
using MegaCrit.Sts2.Core.Runs;
using Packmaster.Character;
using Packmaster.Config;

namespace Packmaster.Packs;

[HarmonyPatch(typeof(Neow), "GenerateInitialOptions")]
internal static class NeowPackDraftPatch
{
    private const string DraftKeyPrefix = "PACKMASTER_DRAFT_";
    private const int MaxChoicePicks = 3;
    private const int CandidatesPerPick = 3;

    private static readonly Action<EventModel, LocString, IEnumerable<EventOption>> SetEventState =
        AccessTools.MethodDelegate<Action<EventModel, LocString, IEnumerable<EventOption>>>(
            AccessTools.Method(typeof(EventModel), "SetEventState", [typeof(LocString), typeof(IEnumerable<EventOption>)])
            ?? throw new MissingMethodException(nameof(EventModel), "SetEventState"));

    private static readonly Func<EventModel, IReadOnlyList<EventOption>> GenerateInitialOptionsWrapper =
        AccessTools.MethodDelegate<Func<EventModel, IReadOnlyList<EventOption>>>(
            AccessTools.Method(typeof(EventModel), "GenerateInitialOptionsWrapper")
            ?? throw new MissingMethodException(nameof(EventModel), "GenerateInitialOptionsWrapper"));

    [HarmonyPrefix]
    private static bool Prefix(Neow __instance, ref IReadOnlyList<EventOption> __result)
    {
        var owner = __instance.Owner;
        if (owner?.Character is not ThePackmaster)
            return true;

        if (PackRunState.HasPersistedActivePacks(owner))
            return true;

        var allPacks = PackRegistry.AllPacks;
        if (allPacks.Count == 0)
            return true;

        bool isLocal = LocalContext.IsMe(owner);
        PackDraftConfig config;
        if (isLocal)
        {
            config = PackDraftConfig.FromLocalConfig();
            PackRunStateSync.BroadcastDraftPlan(owner, config);
        }
        else if (PackRunStateSync.TryGetRemoteDraftPlan(owner.NetId, out var syncedPlan))
        {
            config = syncedPlan;
        }
        else
        {
            // Never apply the local peer's Pack Filter to a remote Packmaster; use neutral defaults until their DraftPlan arrives.
            config = PackDraftConfig.Default;
        }

        if (TryBuildInitialDraftOptions(__instance, owner, config, out var draftOptions, out var immediateFinalPacks))
        {
            __result = draftOptions;
            return false;
        }

        if (immediateFinalPacks is not null)
        {
            PackRunState.SetActivePacksForPlayer(owner, immediateFinalPacks);
            if (isLocal)
                PackRunStateSync.BroadcastFinalPacksDeferred(owner, immediateFinalPacks);
        }

        return true;
    }

    internal static void ApplyRemoteDraftPlanIfActive(Player remotePlayer, PackDraftConfig plan)
    {
        if (PackRunState.HasPersistedActivePacks(remotePlayer))
            return;

        var neow = TryGetActiveNeow(remotePlayer);
        if (neow is null || neow.IsFinished)
            return;

        // Only rebuild if the remote player hasn't already advanced past Pick 1!
        bool isAtInitialDraft = neow.CurrentOptions.Count > 0
            && neow.CurrentOptions.All(o => o.TextKey.StartsWith($"{DraftKeyPrefix}1_", StringComparison.Ordinal));
        bool isAtVanillaNeow = neow.CurrentOptions.Count > 0
            && neow.CurrentOptions.All(o => !o.TextKey.StartsWith(DraftKeyPrefix, StringComparison.Ordinal));
        if (!isAtInitialDraft && !isAtVanillaNeow)
            return;

        if (TryBuildInitialDraftOptions(neow, remotePlayer, plan, out var draftOptions, out var immediateFinalPacks))
        {
            SetEventState(neow, neow.InitialDescription, draftOptions);
            return;
        }

        if (immediateFinalPacks is not null)
        {
            PackRunState.SetActivePacksForPlayer(remotePlayer, immediateFinalPacks);
        }

        if (isAtInitialDraft)
        {
            using (PackRunState.ScopePlayer(remotePlayer))
            {
                var neowOptions = GenerateInitialOptionsWrapper(neow);
                SetEventState(neow, neow.InitialDescription, neowOptions);
            }
        }
    }

    internal static void EnsureRemoteNeowExitedDraftIfNeeded(Player remotePlayer)
    {
        var neow = TryGetActiveNeow(remotePlayer);
        if (neow is null || neow.IsFinished)
            return;

        if (neow.CurrentOptions.Any(o => o.TextKey.StartsWith(DraftKeyPrefix, StringComparison.Ordinal)))
        {
            using (PackRunState.ScopePlayer(remotePlayer))
            {
                var neowOptions = GenerateInitialOptionsWrapper(neow);
                SetEventState(neow, neow.InitialDescription, neowOptions);
            }
        }
    }

    private static Neow? TryGetActiveNeow(Player player)
    {
        try
        {
            var synchronizer = RunManager.Instance.EventSynchronizer;
            if (synchronizer is null || synchronizer.Events.Count == 0)
                return null;
            return synchronizer.GetEventForPlayer(player) as Neow;
        }
        catch
        {
            return null;
        }
    }

    private static bool TryBuildInitialDraftOptions(
        Neow neow,
        Player owner,
        PackDraftConfig config,
        out IReadOnlyList<EventOption> draftOptions,
        out List<string>? immediateFinalPacks)
    {
        draftOptions = [];
        immediateFinalPacks = null;

        var allPacks = PackRegistry.AllPacks;
        var chosen = new List<string>();
        var remaining = new List<PackDefinition>();
        foreach (var pack in allPacks)
        {
            if (pack.AlwaysInclude)
                chosen.Add(pack.Id);
            else if (config.IsPackEnabled(pack.Id))
                remaining.Add(pack);
        }

        if (config.AllPacksMode)
        {
            // In multiplayer, explicitly persist the enabled pack list when Pack Filter disables any packs
            // (or in singleplayer leave unpersisted so AllPacksMode stays transparent).
            if (owner.RunState.Players.Count > 1)
            {
                immediateFinalPacks = chosen.Concat(remaining.Select(p => p.Id)).ToList();
            }
            return false;
        }

        int enabledTotal = chosen.Count + remaining.Count;
        int targetCount = Math.Min(config.PacksPerRun, enabledTotal);
        int slotsToFill = targetCount - chosen.Count;
        if (slotsToFill <= 0 || remaining.Count <= slotsToFill)
        {
            immediateFinalPacks = (slotsToFill <= 0 ? chosen : chosen.Concat(remaining.Select(p => p.Id))).ToList();
            return false;
        }

        var rng = new Rng((uint)StringHelper.GetDeterministicHashCode(PackRunState.GetDraftSeed(owner.RunState, owner)));
        int choicePicks = Math.Min(MaxChoicePicks, slotsToFill);
        int randomPicks = slotsToFill - choicePicks;

        for (int i = 0; i < randomPicks && remaining.Count > 0; i++)
        {
            int idx = rng.NextInt(remaining.Count);
            chosen.Add(remaining[idx].Id);
            remaining.RemoveAt(idx);
        }

        // Publish pre-chosen draft packs so Top Bar UI matches Neow while drafting!
        PackRunState.SetDraftPreviewPacks(owner, chosen);

        draftOptions = BuildDraftOptions(neow, chosen, remaining, rng, pickIndex: 1, totalPicks: choicePicks);
        return true;
    }

    private static IReadOnlyList<EventOption> BuildDraftOptions(
        Neow neow,
        List<string> chosen,
        List<PackDefinition> remaining,
        Rng rng,
        int pickIndex,
        int totalPicks)
    {
        var candidates = SampleCandidates(remaining, rng, Math.Min(CandidatesPerPick, remaining.Count));
        string activeNames = FormatActivePackNames(chosen);
        var options = new List<EventOption>(candidates.Count);

        foreach (var pack in candidates)
        {
            var title = pack.Title;
            var desc = new LocString("gameplay_ui", "PACKMASTER-DRAFT_OPTION.description");
            desc.Add("PackDesc", pack.Description.Exists() ? pack.Description.GetFormattedText() : pack.Id);
            desc.Add("Pick", pickIndex);
            desc.Add("Total", totalPicks);
            desc.Add("ActiveList", activeNames);

            var pickedPack = pack;
            var option = new EventOption(
                neow,
                () => OnPackPicked(neow, chosen, remaining, rng, pickedPack, pickIndex, totalPicks),
                title,
                desc,
                $"{DraftKeyPrefix}{pickIndex}_{pack.Id}",
                Array.Empty<IHoverTip>())
                .ThatWontSaveToChoiceHistory();

            options.Add(option);
        }

        return options;
    }

    private static Task OnPackPicked(
        Neow neow,
        List<string> chosen,
        List<PackDefinition> remaining,
        Rng rng,
        PackDefinition pickedPack,
        int pickIndex,
        int totalPicks)
    {
        if (!remaining.Remove(pickedPack))
            return Task.CompletedTask;

        chosen.Add(pickedPack.Id);

        if (pickIndex < totalPicks && remaining.Count > 0)
        {
            PackRunState.SetDraftPreviewPacks(neow.Owner!, chosen);

            int nextPick = pickIndex + 1;
            var pageDesc = new LocString("gameplay_ui", "PACKMASTER-DRAFT_PAGE.description");
            pageDesc.Add("Pick", nextPick);
            pageDesc.Add("Total", totalPicks);
            pageDesc.Add("ActiveList", FormatActivePackNames(chosen));

            var nextOptions = BuildDraftOptions(neow, chosen, remaining, rng, nextPick, totalPicks);
            SetEventState(neow, pageDesc, nextOptions);
            return Task.CompletedTask;
        }

        // Draft complete: persist chosen packs for this Packmaster, broadcast authoritatively in multiplayer,
        // then let vanilla Neow generate fresh blessings using the drafted pool!
        PackRunState.SetActivePacksForPlayer(neow.Owner!, chosen);
        if (LocalContext.IsMe(neow.Owner!))
        {
            PackRunStateSync.BroadcastFinalPacksDeferred(neow.Owner!, chosen);
        }

        using (PackRunState.ScopePlayer(neow.Owner))
        {
            var neowOptions = GenerateInitialOptionsWrapper(neow);
            SetEventState(neow, neow.InitialDescription, neowOptions);
        }
        return Task.CompletedTask;
    }

    private static List<PackDefinition> SampleCandidates(List<PackDefinition> pool, Rng rng, int count)
    {
        var copy = pool.ToList();
        var result = new List<PackDefinition>(count);
        for (int i = 0; i < count && copy.Count > 0; i++)
        {
            int idx = rng.NextInt(copy.Count);
            result.Add(copy[idx]);
            copy.RemoveAt(idx);
        }
        return result;
    }

    internal static bool TryExtractDraftPackId(string? textKey, out string packId)
    {
        packId = string.Empty;
        if (string.IsNullOrEmpty(textKey) || !textKey.StartsWith(DraftKeyPrefix, StringComparison.Ordinal))
            return false;

        int sep = textKey.IndexOf('_', DraftKeyPrefix.Length);
        if (sep <= DraftKeyPrefix.Length || sep + 1 >= textKey.Length)
            return false;

        packId = textKey[(sep + 1)..];
        return true;
    }

    private static string FormatActivePackNames(List<string> packIds)
    {
        if (packIds.Count == 0)
            return "None";

        return string.Join(", ", packIds.Select(id =>
        {
            var pack = PackRegistry.Get(id);
            return pack is not null && pack.Title.Exists() ? pack.Title.GetFormattedText() : id;
        }));
    }
}

[HarmonyPatch(typeof(NEventOptionButton), "_Ready")]
internal static class NeowPackDraftButtonIconPatch
{
    [HarmonyPostfix]
    private static void Postfix(NEventOptionButton __instance)
    {
        if (__instance.Event is not Neow)
            return;

        if (!NeowPackDraftPatch.TryExtractDraftPackId(__instance.Option?.TextKey, out var packId))
            return;

        var pack = PackRegistry.Get(packId);
        if (pack is null || !ResourceLoader.Exists(pack.IconPath))
            return;

        var texture = ResourceLoader.Load<Texture2D>(pack.IconPath);
        if (texture is null)
            return;

        var icon = __instance.GetNodeOrNull<TextureRect>("%RelicIcon");
        if (icon is null)
            return;

        icon.Texture = texture;
        var outline = icon.GetNodeOrNull<TextureRect>("%Outline");
        if (outline is not null)
        {
            outline.Texture = null;
            outline.Visible = false;
        }
        icon.Visible = true;
    }
}
