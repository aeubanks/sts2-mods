using Godot;
using HarmonyLib;
using MegaCrit.Sts2.Core.Logging;
using MegaCrit.Sts2.Core.Models.Events;
using MegaCrit.Sts2.Core.Multiplayer.Game;
using MegaCrit.Sts2.Core.Multiplayer.Serialization;
using MegaCrit.Sts2.Core.Multiplayer.Transport;
using Packmaster.Character;
using Packmaster.Config;

namespace Packmaster.Packs;

/// <summary>
/// Authoritatively synchronizes each Packmaster player's draft configuration (before Pick 1)
/// and final drafted active pack set (after draft completion) over StS 2's reliable ENet channel.
/// Guarantees every peer agrees on pre-chosen packs, draft candidates, and active pack pools even
/// when peers have different Pack Filter, PacksPerRun, or AllPacksMode settings.
/// </summary>
public struct PackmasterActivePacksSyncMessage : INetMessage
{
    public const byte KindDraftPlan = 0;
    public const byte KindFinalPacks = 1;

    public byte kind;
    public ulong playerNetId;
    public bool allPacksMode;
    public int packsPerRun;
    public string packIdsCsv;

    public bool ShouldBroadcast => true;
    public NetTransferMode Mode => NetTransferMode.Reliable;
    public LogLevel LogLevel => LogLevel.Info;
    public bool ShouldBuffer => true;

    public void Serialize(PacketWriter writer)
    {
        writer.WriteByte(kind);
        writer.WriteULong(playerNetId);
        writer.WriteBool(allPacksMode);
        writer.WriteInt(packsPerRun);
        writer.WriteString(packIdsCsv ?? string.Empty);
    }

    public void Deserialize(PacketReader reader)
    {
        kind = reader.ReadByte();
        playerNetId = reader.ReadULong();
        allPacksMode = reader.ReadBool();
        packsPerRun = reader.ReadInt();
        packIdsCsv = reader.ReadString();
    }

    public override string ToString() =>
        $"PackmasterActivePacksSyncMessage kind={kind} player={playerNetId} allPacks={allPacksMode} count={packsPerRun} csv={packIdsCsv}";
}

internal readonly record struct PackDraftConfig(
    bool AllPacksMode,
    int PacksPerRun,
    HashSet<string> DisabledPackIds)
{
    public static PackDraftConfig Default =>
        new(false, 7, new HashSet<string>(StringComparer.OrdinalIgnoreCase));

    public static PackDraftConfig FromLocalConfig()
    {
        var disabled = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var pack in PackRegistry.AllPacks)
        {
            if (!pack.AlwaysInclude && !PackmasterConfig.IsPackEnabled(pack.Id))
                disabled.Add(pack.Id);
        }
        return new PackDraftConfig(PackmasterConfig.AllPacksMode, PackmasterConfig.PacksPerRun, disabled);
    }

    public bool IsPackEnabled(string packId) => !DisabledPackIds.Contains(packId);
}

internal static class PackRunStateSync
{
    private static INetGameService? _registeredNetService;
    private static readonly Dictionary<ulong, PackDraftConfig> RemoteDraftPlans = new();

    internal static void Attach(INetGameService? netService)
    {
        Detach();
        RemoteDraftPlans.Clear();

        if (netService is null || netService.Type == NetGameType.Singleplayer)
            return;

        netService.RegisterMessageHandler<PackmasterActivePacksSyncMessage>(HandleMessage);
        _registeredNetService = netService;
    }

    internal static void Detach()
    {
        if (_registeredNetService is not null)
        {
            try
            {
                _registeredNetService.UnregisterMessageHandler<PackmasterActivePacksSyncMessage>(HandleMessage);
            }
            catch
            {
                // Best-effort cleanup during run teardown.
            }
            _registeredNetService = null;
        }
        RemoteDraftPlans.Clear();
    }

    internal static bool TryGetRemoteDraftPlan(ulong playerNetId, out PackDraftConfig config) =>
        RemoteDraftPlans.TryGetValue(playerNetId, out config);

    internal static void BroadcastDraftPlan(Player owner, PackDraftConfig config)
    {
        var netService = RunManager.Instance.NetService;
        if (netService is null || !netService.IsConnected || netService.Type == NetGameType.Singleplayer)
            return;
        if (!LocalContext.IsMe(owner))
            return;

        string disabledCsv = config.DisabledPackIds.Count > 0
            ? string.Join(",", config.DisabledPackIds.OrderBy(id => id, StringComparer.Ordinal))
            : string.Empty;

        netService.SendMessage(new PackmasterActivePacksSyncMessage
        {
            kind = PackmasterActivePacksSyncMessage.KindDraftPlan,
            playerNetId = owner.NetId,
            allPacksMode = config.AllPacksMode,
            packsPerRun = config.PacksPerRun,
            packIdsCsv = disabledCsv
        });
    }

    internal static void BroadcastFinalPacksDeferred(Player owner, IEnumerable<string> packIds)
    {
        var netService = RunManager.Instance.NetService;
        if (netService is null || !netService.IsConnected || netService.Type == NetGameType.Singleplayer)
            return;
        if (!LocalContext.IsMe(owner))
            return;

        ulong netId = owner.NetId;
        string csv = string.Join(",", packIds.OrderBy(id => id, StringComparer.Ordinal));

        // Defer by one tick so EventSynchronizer.ChooseLocalOption sends OptionIndexChosenMessage
        // BEFORE this final sync packet on the reliable ordered channel.
        Callable.From(() =>
        {
            var ns = RunManager.Instance.NetService;
            if (ns is null || !ns.IsConnected || ns.Type == NetGameType.Singleplayer)
                return;

            ns.SendMessage(new PackmasterActivePacksSyncMessage
            {
                kind = PackmasterActivePacksSyncMessage.KindFinalPacks,
                playerNetId = netId,
                allPacksMode = false,
                packsPerRun = 0,
                packIdsCsv = csv
            });
        }).CallDeferred();
    }

    private static void HandleMessage(PackmasterActivePacksSyncMessage message, ulong senderId)
    {
        var runState = RunManager.Instance.DebugOnlyGetState();
        if (runState is null)
            return;

        var player = runState.Players.FirstOrDefault(p => p.NetId == message.playerNetId);
        if (player is null || player.Character is not ThePackmaster)
            return;

        // Ignore echoes of our own messages.
        if (LocalContext.IsMe(player))
            return;

        if (message.kind == PackmasterActivePacksSyncMessage.KindDraftPlan)
        {
            var disabled = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            if (!string.IsNullOrWhiteSpace(message.packIdsCsv))
            {
                foreach (var id in message.packIdsCsv.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
                    disabled.Add(id);
            }

            var plan = new PackDraftConfig(message.allPacksMode, message.packsPerRun, disabled);
            RemoteDraftPlans[player.NetId] = plan;
            RandomSts1Mods.MainFile.Logger.Info(
                $"Received Packmaster DraftPlan for remote player {player.NetId}: allPacks={plan.AllPacksMode}, packsPerRun={plan.PacksPerRun}, disabled={plan.DisabledPackIds.Count}");

            // If Neow has already initialized for this remote player and is still on initial draft (or needs to enter/exit draft),
            // apply their exact draft plan immediately before their Pick 1 OptionIndexChosenMessage arrives!
            NeowPackDraftPatch.ApplyRemoteDraftPlanIfActive(player, plan);
        }
        else if (message.kind == PackmasterActivePacksSyncMessage.KindFinalPacks)
        {
            var validIds = (message.packIdsCsv ?? string.Empty)
                .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                .Where(id => PackRegistry.Get(id) is not null)
                .ToList();

            if (validIds.Count > 0)
            {
                PackRunState.SetActivePacksForPlayer(player, validIds);
                RandomSts1Mods.MainFile.Logger.Info(
                    $"Applied synced Packmaster active packs for remote player {player.NetId} ({validIds.Count}): {string.Join(", ", validIds)}");
                NeowPackDraftPatch.EnsureRemoteNeowExitedDraftIfNeeded(player);
            }
        }
    }
}

[HarmonyPatch(typeof(RunManager))]
internal static class PackRunStateSyncLifecyclePatches
{
    [HarmonyPatch("InitializeRunLobby")]
    [HarmonyPostfix]
    private static void InitializeRunLobbyPostfix(INetGameService netService)
    {
        PackRunStateSync.Attach(netService);
        Packmaster.Cards.Rip.RipCardSync.Attach(netService);
    }

    [HarmonyPatch(nameof(RunManager.CleanUp))]
    [HarmonyPrefix]
    private static void CleanUpPrefix()
    {
        PackRunStateSync.Detach();
        Packmaster.Cards.Rip.RipCardSync.Detach();
    }
}
