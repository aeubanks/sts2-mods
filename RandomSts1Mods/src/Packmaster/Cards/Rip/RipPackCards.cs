using Godot;
using HarmonyLib;
using MegaCrit.Sts2.Core.Entities.Actions;
using MegaCrit.Sts2.Core.Entities.Multiplayer;
using MegaCrit.Sts2.Core.GameActions;
using MegaCrit.Sts2.Core.Logging;
using MegaCrit.Sts2.Core.Multiplayer.Game;
using MegaCrit.Sts2.Core.Multiplayer.Replay;
using MegaCrit.Sts2.Core.Multiplayer.Serialization;
using MegaCrit.Sts2.Core.Multiplayer.Transport;
using MegaCrit.Sts2.Core.Nodes.Cards.Holders;
using MegaCrit.Sts2.Core.Nodes.Combat;
using MegaCrit.Sts2.Core.Nodes.Screens.Capstones;
using Packmaster.Core;
using Packmaster.Powers;

namespace Packmaster.Cards.Rip;

// 1. Art Attack — 1 (-1) E Rare Attack: Rippable. Deal 12 dmg. Its Art Card causes target to lose 12 HP.
public sealed class ArtAttack : PackmasterCard, IRipCard
{
    public ArtAttack() : base(1, CardType.Attack, CardRarity.Rare, TargetType.AnyEnemy) { }

    protected override IEnumerable<DynamicVar> CanonicalVars => [new DamageVar(12m, ValueProp.Move)];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        ArgumentNullException.ThrowIfNull(cardPlay.Target);
        await DamageCmd.Attack(DynamicVars.Damage.BaseValue)
            .FromCard(this, cardPlay)
            .Targeting(cardPlay.Target)
            .WithHitFx("vfx/vfx_attack_blunt")
            .Execute(choiceContext);
    }

    public Task OnRippedAsync(PlayerChoiceContext choiceContext) => Task.CompletedTask;
    protected override void OnUpgrade() => EnergyCost.UpgradeBy(-1);
}

// 2. Divided Fury — 1E Uncommon Power: (Innate.) Start of turn, make 1 card in hand Rippable.
public sealed class DividedFury : PackmasterCard
{
    public DividedFury() : base(1, CardType.Power, CardRarity.Uncommon, TargetType.Self) { }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        await PowerCmd.Apply<DividedFuryPower>(choiceContext, Owner.Creature, 1m, Owner.Creature, this);
    }

    protected override void OnUpgrade() => AddKeyword(CardKeyword.Innate);
}

// 3. Flimsy Bash — 2E Common Attack: Rippable. Deal 8 (+2) dmg. Apply 2 (+1) Vulnerable.
public sealed class FlimsyBash : PackmasterCard, IRipCard
{
    public FlimsyBash() : base(2, CardType.Attack, CardRarity.Common, TargetType.AnyEnemy) { }

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new DamageVar(8m, ValueProp.Move),
        new PowerVar<VulnerablePower>(2m),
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
            await PowerCmd.Apply<VulnerablePower>(choiceContext, cardPlay.Target, DynamicVars.Vulnerable.BaseValue, Owner.Creature, this);
        }
    }

    public Task OnRippedAsync(PlayerChoiceContext choiceContext) => Task.CompletedTask;

    protected override void OnUpgrade()
    {
        DynamicVars.Damage.UpgradeValueBy(2m);
        DynamicVars.Vulnerable.UpgradeValueBy(1m);
    }
}

// 4. Fragile Shrug — 1E Common Skill: Rippable. Gain 6 (+3) Block. Draw 1 card. When ripped, draw 1 card.
public sealed class FragileShrug : PackmasterCard, IRipCard
{
    public FragileShrug() : base(1, CardType.Skill, CardRarity.Common, TargetType.Self) { }

    public override bool GainsBlock => true;

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new BlockVar(6m, ValueProp.Move),
        new CardsVar(1),
    ];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        await CreatureCmd.GainBlock(Owner.Creature, DynamicVars.Block, cardPlay);
        await CardPileCmd.Draw(choiceContext, DynamicVars.Cards.BaseValue, Owner);
    }

    public async Task OnRippedAsync(PlayerChoiceContext choiceContext)
    {
        await CardPileCmd.Draw(choiceContext, DynamicVars.Cards.BaseValue, Owner);
    }

    protected override void OnUpgrade() => DynamicVars.Block.UpgradeValueBy(3m);
}

// 5. Hazardous Strike — 3E Uncommon Attack: Rippable. Deal 18 (+8) dmg. When ripped, Exhaust 2 random non-Art cards.
public sealed class HazardousStrike : PackmasterCard, IRipCard
{
    public HazardousStrike() : base(3, CardType.Attack, CardRarity.Uncommon, TargetType.AnyEnemy) { }

    protected override HashSet<CardTag> CanonicalTags => [CardTag.Strike];
    protected override IEnumerable<DynamicVar> CanonicalVars => [new DamageVar(18m, ValueProp.Move)];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        ArgumentNullException.ThrowIfNull(cardPlay.Target);
        await DamageCmd.Attack(DynamicVars.Damage.BaseValue)
            .FromCard(this, cardPlay)
            .Targeting(cardPlay.Target)
            .WithHitFx("vfx/vfx_attack_slash")
            .Execute(choiceContext);
    }

    public async Task OnRippedAsync(PlayerChoiceContext choiceContext)
    {
        if (Owner.PlayerCombatState is not { } pcs)
            return;

        for (int i = 0; i < 2; i++)
        {
            var hand = pcs.Hand.Cards.Where(c => c != this && c is not IRipArtCard).ToList();
            if (hand.Count == 0)
                break;
            var pick = hand[Owner.RunState.Rng.CombatCardSelection.NextInt(hand.Count)];
            await CardCmd.Exhaust(choiceContext, pick);
        }
    }

    protected override void OnUpgrade() => DynamicVars.Damage.UpgradeValueBy(8m);
}

// 6. Inspiration (RipInspiration) — 1E Uncommon Skill: Draw cards equal to Art & Status cards in Exhaust pile. Exhaust (removed on upgrade).
public sealed class RipInspiration : PackmasterCard
{
    public RipInspiration() : base(1, CardType.Skill, CardRarity.Uncommon, TargetType.Self) { }

    public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Exhaust];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (Owner.PlayerCombatState is not { } pcs)
            return;

        int count = pcs.ExhaustPile.Cards.Count(RipHelper.IsArtOrStatus);
        if (count > 0)
        {
            await CardPileCmd.Draw(choiceContext, count, Owner);
        }
    }

    protected override void OnUpgrade() => RemoveKeyword(CardKeyword.Exhaust);
}

// 7. Left Brain — 0E Rare Skill: Exhaust ALL your Art and Status cards (Hand/Draw/Discard). Gain 1 Strength for each.
public sealed class LeftBrain : PackmasterCard
{
    public LeftBrain() : base(0, CardType.Skill, CardRarity.Rare, TargetType.Self) { }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (Owner.PlayerCombatState is not { } pcs)
            return;

        var targets = pcs.Hand.Cards
            .Concat(pcs.DrawPile.Cards)
            .Concat(pcs.DiscardPile.Cards)
            .Where(RipHelper.IsArtOrStatus)
            .ToList();

        int exhausted = 0;
        foreach (var card in targets)
        {
            await CardCmd.Exhaust(choiceContext, card);
            exhausted++;
        }

        if (exhausted > 0)
        {
            await PowerCmd.Apply<StrengthPower>(choiceContext, Owner.Creature, exhausted, Owner.Creature, this);
        }
    }

    protected override void OnUpgrade() { }
}

// 8. Surprise Pack — 1E Rare Skill: Rippable. Draw 3 cards. When ripped, gain 1 (+1) Energy.
public sealed class SurprisePack : PackmasterCard, IRipCard
{
    public SurprisePack() : base(1, CardType.Skill, CardRarity.Rare, TargetType.Self) { }

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new CardsVar(3),
        new EnergyVar(1),
    ];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        await CardPileCmd.Draw(choiceContext, DynamicVars.Cards.BaseValue, Owner);
    }

    public async Task OnRippedAsync(PlayerChoiceContext choiceContext)
    {
        await PlayerCmd.GainEnergy(DynamicVars.Energy.IntValue, Owner);
    }

    protected override void OnUpgrade() => DynamicVars.Energy.UpgradeValueBy(1m);
}

// 9. Total Weakness — 2E Uncommon Skill: Rippable. Gain 6 (+2) Block. Apply 2 (+1) Weak to ALL enemies.
public sealed class TotalWeakness : PackmasterCard, IRipCard
{
    public TotalWeakness() : base(2, CardType.Skill, CardRarity.Uncommon, TargetType.Self) { }

    public override bool GainsBlock => true;

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new BlockVar(6m, ValueProp.Move),
        new PowerVar<WeakPower>(2m),
    ];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        await CreatureCmd.GainBlock(Owner.Creature, DynamicVars.Block, cardPlay);
        if (CombatState is not null)
        {
            foreach (var e in CombatState.HittableEnemies.ToList())
            {
                await PowerCmd.Apply<WeakPower>(choiceContext, e, DynamicVars.Weak.BaseValue, Owner.Creature, this);
            }
        }
    }

    public Task OnRippedAsync(PlayerChoiceContext choiceContext) => Task.CompletedTask;

    protected override void OnUpgrade()
    {
        DynamicVars.Block.UpgradeValueBy(2m);
        DynamicVars.Weak.UpgradeValueBy(1m);
    }
}

// 10. Vicious Cycle — 1E Uncommon Attack: Rippable. Deal 6 (+2) dmg, plus an extra hit per card ripped this turn.
public sealed class ViciousCycle : PackmasterCard, IRipCard
{
    public ViciousCycle() : base(1, CardType.Attack, CardRarity.Uncommon, TargetType.AnyEnemy) { }

    protected override IEnumerable<DynamicVar> CanonicalVars => [new DamageVar(6m, ValueProp.Move)];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        ArgumentNullException.ThrowIfNull(cardPlay.Target);
        int hits = 1 + PackmasterCombatTrackers.GetCardsRippedThisTurn(Owner);
        await DamageCmd.Attack(DynamicVars.Damage.BaseValue)
            .WithHitCount(hits)
            .FromCard(this, cardPlay)
            .Targeting(cardPlay.Target)
            .WithHitFx("vfx/vfx_attack_slash")
            .Execute(choiceContext);
    }

    public Task OnRippedAsync(PlayerChoiceContext choiceContext) => Task.CompletedTask;
    protected override void OnUpgrade() => DynamicVars.Damage.UpgradeValueBy(2m);
}

// Shared base for ripped Art halves: mirrors source art, title, and Energy cost, Exhausts when played.
[Pool(typeof(TokenCardPool))]
public abstract class RipArtCardBase(TargetType target)
    : PackmasterCard(0, CardType.Skill, CardRarity.Token, target, showInCardLibrary: false), IRipArtCard
{
    private string? _sourceTitle;
    private string? _sourcePortraitPath;
    private string? _sourceCustomPortraitPath;

    public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Exhaust];

    public override string Title =>
        !string.IsNullOrEmpty(_sourceTitle) ? $"{_sourceTitle} (Art)" : base.Title;

    public override string PortraitPath =>
        !string.IsNullOrEmpty(_sourcePortraitPath) && ResourceLoader.Exists(_sourcePortraitPath)
            ? _sourcePortraitPath
            : base.PortraitPath;

    public override string CustomPortraitPath =>
        !string.IsNullOrEmpty(_sourceCustomPortraitPath) && ResourceLoader.Exists(_sourceCustomPortraitPath)
            ? _sourceCustomPortraitPath
            : !string.IsNullOrEmpty(_sourcePortraitPath) && ResourceLoader.Exists(_sourcePortraitPath)
                ? _sourcePortraitPath
                : base.CustomPortraitPath;

    public void ConfigureFromSource(CardModel source)
    {
        _sourceTitle = source.Title;
        _sourcePortraitPath = source.PortraitPath;
        _sourceCustomPortraitPath = source is CustomCardModel custom ? custom.CustomPortraitPath : source.PortraitPath;

        if (source.EnergyCost.Canonical < 0)
        {
            AddKeyword(CardKeyword.Unplayable);
        }
        else if (!source.EnergyCost.CostsX)
        {
            int cost = Math.Max(0, source.EnergyCost.GetWithModifiers(CostModifiers.All));
            EnergyCost.SetThisCombat(cost);
        }
    }

    public override IEnumerable<LocString> GetTypeModifiers()
    {
        var plaque = new LocString("gameplay_ui", "PACKMASTER-ART_CARD_TYPE");
        return plaque.Exists() ? [plaque] : [];
    }

    protected override void OnUpgrade() { }
}

// Token 1: Rip Art Card — Inert Art half of a ripped card: Exhaust.
[Pool(typeof(TokenCardPool))]
public sealed class RipArtCard : RipArtCardBase
{
    public RipArtCard() : base(TargetType.Self) { }

    protected override Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay) => Task.CompletedTask;
}

// Token 2: Art Attack Art Card — Target loses 12 HP. Exhaust.
[Pool(typeof(TokenCardPool))]
public sealed class ArtAttackArtCard : RipArtCardBase
{
    public ArtAttackArtCard() : base(TargetType.AnyEnemy) { }

    protected override IEnumerable<DynamicVar> CanonicalVars => [new DynamicVar("HpLoss", 12m)];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        ArgumentNullException.ThrowIfNull(cardPlay.Target);
        await CreatureCmd.Damage(
            choiceContext,
            [cardPlay.Target],
            DynamicVars["HpLoss"].BaseValue,
            ValueProp.Unblockable | ValueProp.Unpowered,
            dealer: Owner.Creature,
            cardSource: this,
            cardPlay: cardPlay);
    }
}

// ============================================================================
// Right-Click Rip Input, Action Queue Integration & ENet Multiplayer Sync
// ============================================================================

public struct PackmasterRipCardMessage : INetMessage
{
    public const byte KindRequest = 1;
    public const byte KindEnqueue = 2;

    public byte kind;
    public ulong playerNetId;
    public uint combatCardIndex;

    public bool ShouldBroadcast => kind == KindEnqueue;
    public NetTransferMode Mode => NetTransferMode.Reliable;
    public LogLevel LogLevel => LogLevel.Debug;
    public bool ShouldBuffer => true;

    public void Serialize(PacketWriter writer)
    {
        writer.WriteByte(kind);
        writer.WriteULong(playerNetId);
        writer.WriteUInt(combatCardIndex, 16);
    }

    public void Deserialize(PacketReader reader)
    {
        kind = reader.ReadByte();
        playerNetId = reader.ReadULong();
        combatCardIndex = reader.ReadUInt(16);
    }

    public override string ToString() =>
        $"PackmasterRipCardMessage kind={kind} player={playerNetId} cardIdx={combatCardIndex}";
}

internal sealed class RipCardGameAction(Player player, CardModel card) : GameAction
{
    public override ulong OwnerId => player.NetId;
    public override GameActionType ActionType => GameActionType.CombatPlayPhaseOnly;
    public override bool RecordableToReplay => false;

    protected override async Task ExecuteAction()
    {
        var combatState = player.Creature.CombatState;
        if (combatState is null)
            return;

        await RipHelper.RipCardAsync(new BlockingPlayerChoiceContext(), combatState, player, card);
    }

    public override INetAction ToNetAction() =>
        throw new NotSupportedException("RipCardGameAction is synchronized via PackmasterRipCardMessage.");
}

internal static class RipCardSync
{
    private static INetGameService? _registeredNetService;
    private static readonly HashSet<CardModel> PendingRipCards = [];

    internal static void Attach(INetGameService? netService)
    {
        Detach();
        if (netService is null || netService.Type == NetGameType.Singleplayer)
            return;

        netService.RegisterMessageHandler<PackmasterRipCardMessage>(HandleMessage);
        _registeredNetService = netService;
    }

    internal static void Detach()
    {
        if (_registeredNetService is not null)
        {
            try
            {
                _registeredNetService.UnregisterMessageHandler<PackmasterRipCardMessage>(HandleMessage);
            }
            catch
            {
                // Ignore if net service already disposed.
            }
            _registeredNetService = null;
        }
        PendingRipCards.Clear();
    }

    internal static bool CanRipNow(Player? player, CardModel? card) =>
        player is not null
        && card is not null
        && CombatManager.Instance.IsInProgress
        && !CombatManager.Instance.IsOverOrEnding
        && !CombatManager.Instance.IsEnemyTurnStarted
        && !CombatManager.Instance.IsPlayerReadyToEndTurn(player)
        && player.Creature.CombatState?.CurrentSide == CombatSide.Player
        && player.Creature.IsAlive
        && card.Owner == player
        && card.Pile?.Type == PileType.Hand
        && PackmasterCardModifiers.IsRippableCard(card);

    internal static bool TryRequestRip(Player player, CardModel card)
    {
        if (!CanRipNow(player, card) || !PendingRipCards.Add(card))
            return false;

        var netService = RunManager.Instance.NetService;
        if (netService is null || netService.Type == NetGameType.Singleplayer)
        {
            EnqueueLocal(player, card);
            return true;
        }

        uint cardIdx = NetCombatCard.FromModel(card).CombatCardIndex;
        if (netService.Type == NetGameType.Host)
        {
            netService.SendMessage(new PackmasterRipCardMessage
            {
                kind = PackmasterRipCardMessage.KindEnqueue,
                playerNetId = player.NetId,
                combatCardIndex = cardIdx
            });
            EnqueueLocal(player, card);
            return true;
        }

        // Client: request Host to authoritatively order and broadcast the rip action.
        netService.SendMessage(new PackmasterRipCardMessage
        {
            kind = PackmasterRipCardMessage.KindRequest,
            playerNetId = player.NetId,
            combatCardIndex = cardIdx
        });
        return true;
    }

    private static void EnqueueLocal(Player player, CardModel card)
    {
        var action = new RipCardGameAction(player, card);
        _ = action.CompletionTask.ContinueWith(_ => PendingRipCards.Remove(card));
        RunManager.Instance.ActionQueueSet.EnqueueWithoutSynchronizing(action);
    }

    private static void HandleMessage(PackmasterRipCardMessage msg, ulong senderId)
    {
        var runState = RunManager.Instance.DebugOnlyGetState();
        var player = runState?.Players.FirstOrDefault(p => p.NetId == msg.playerNetId);
        var card = NetCombatCard.ForTesting(msg.combatCardIndex).ToCardModelOrNull();

        if (msg.kind == PackmasterRipCardMessage.KindRequest)
        {
            var netService = RunManager.Instance.NetService;
            if (netService is null || netService.Type != NetGameType.Host)
                return;
            if (player is null || player.NetId != senderId || card is null || !CanRipNow(player, card))
                return;

            netService.SendMessage(new PackmasterRipCardMessage
            {
                kind = PackmasterRipCardMessage.KindEnqueue,
                playerNetId = player.NetId,
                combatCardIndex = msg.combatCardIndex
            });
            EnqueueLocal(player, card);
        }
        else if (msg.kind == PackmasterRipCardMessage.KindEnqueue)
        {
            if (player is null || card is null)
            {
                if (card is not null)
                    PendingRipCards.Remove(card);
                return;
            }
            EnqueueLocal(player, card);
        }
    }
}

[HarmonyPatch(typeof(CombatReplayWriter), "RecordGameAction")]
internal static class RipCardReplayWriterPatch
{
    [HarmonyPrefix]
    private static bool Prefix(GameAction gameAction) => gameAction is not RipCardGameAction;
}

[HarmonyPatch(typeof(NHandCardHolder), "OnMousePressed")]
internal static class RipCardHandRightClickPatch
{
    [HarmonyPostfix]
    private static void Postfix(NHandCardHolder __instance, InputEvent inputEvent)
    {
        if (inputEvent is not InputEventMouseButton { ButtonIndex: MouseButton.Right, Pressed: true })
            return;

        if (NPlayerHand.Instance is not { CurrentMode: NPlayerHand.Mode.Play, InCardPlay: false })
            return;

        if (NCapstoneContainer.Instance?.InUse == true)
            return;

        if (__instance.CardModel is not { } card || card.Owner is not { } owner || !LocalContext.IsMe(owner))
            return;

        RipCardSync.TryRequestRip(owner, card);
    }
}
