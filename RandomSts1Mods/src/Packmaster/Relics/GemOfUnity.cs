using System.Text;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Relics;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.Rooms;
using MegaCrit.Sts2.Core.Runs;
using MegaCrit.Sts2.Core.ValueProps;
using Packmaster.Packs;

namespace Packmaster.Relics;

public sealed class GemOfUnity : PackmasterRelic
{
    private const string PackProgressKey = "PackProgress";

    private HashSet<string> _packsPlayed = new(StringComparer.OrdinalIgnoreCase);
    private List<string> _packsPlayedOrder = [];
    private bool _triggered;
    private int _targetCount;

    protected override string IconKey => "gem_of_unity";

    public override RelicRarity Rarity => RelicRarity.Uncommon;
    public override bool ShowCounter => !_triggered && _targetCount > 0;
    public override int DisplayAmount => Math.Max(0, _targetCount - _packsPlayed.Count);

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new BlockVar(20m, ValueProp.Unpowered),
        new PowerVar<StrengthPower>(1m),
        new PowerVar<DexterityPower>(1m),
        new HealVar(5m),
        new StringVar(PackProgressKey, string.Empty)
    ];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.Static(StaticHoverTip.Block),
        HoverTipFactory.FromPower<StrengthPower>(),
        HoverTipFactory.FromPower<DexterityPower>()
    ];

    protected override void DeepCloneFields()
    {
        base.DeepCloneFields();
        _packsPlayed = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        _packsPlayedOrder = [];
        _triggered = false;
        _targetCount = 0;
    }

    protected override bool IsAllowedInternal(IRunState runState) =>
        PackRunState.GetActivePackIds(runState) is { Count: > 0 };

    public override Task AfterObtained()
    {
        if (CombatManager.Instance.IsInProgress && Owner?.Creature.CombatState is not null)
        {
            return BeforeCombatStart();
        }
        SetPackProgressText(string.Empty);
        return Task.CompletedTask;
    }

    public override Task BeforeCombatStart()
    {
        _triggered = false;
        _packsPlayed.Clear();
        _packsPlayedOrder.Clear();
        _targetCount = PackRunState.GetActivePackIds(Owner)?.Count ?? 0;
        Status = _targetCount > 0 ? RelicStatus.Normal : RelicStatus.Disabled;
        UpdatePackProgressDescription();
        InvokeDisplayAmountChanged();
        return Task.CompletedTask;
    }

    public override async Task AfterCardPlayed(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (_triggered || cardPlay.Card.Owner != Owner || !Owner.Creature.IsAlive)
            return;

        var activePacks = PackRunState.GetActivePackIds(Owner);
        if (activePacks is null || activePacks.Count == 0)
            return;

        var pack = PackRegistry.GetForCard(cardPlay.Card);
        if (pack is null || !activePacks.Contains(pack.Id) || !_packsPlayed.Add(pack.Id))
            return;

        _packsPlayedOrder.Add(pack.Id);
        _targetCount = activePacks.Count;
        bool triggerNow = _packsPlayed.Count >= _targetCount;
        if (triggerNow)
        {
            _triggered = true;
            Status = RelicStatus.Disabled;
        }
        UpdatePackProgressDescription();
        InvokeDisplayAmountChanged();

        if (triggerNow)
        {
            Flash();
            await CreatureCmd.GainBlock(Owner.Creature, DynamicVars.Block, null);
            await PowerCmd.Apply<StrengthPower>(choiceContext, Owner.Creature, DynamicVars.Strength.BaseValue, Owner.Creature, null);
            await PowerCmd.Apply<DexterityPower>(choiceContext, Owner.Creature, DynamicVars.Dexterity.BaseValue, Owner.Creature, null);
            await CreatureCmd.Heal(Owner.Creature, DynamicVars.Heal.BaseValue);
        }
    }

    public override Task AfterCombatEnd(CombatRoom room)
    {
        _triggered = false;
        _packsPlayed.Clear();
        _packsPlayedOrder.Clear();
        _targetCount = 0;
        Status = RelicStatus.Normal;
        SetPackProgressText(string.Empty);
        InvokeDisplayAmountChanged();
        return Task.CompletedTask;
    }

    private void UpdatePackProgressDescription()
    {
        if (Owner is null || _targetCount <= 0)
        {
            SetPackProgressText(string.Empty);
            return;
        }

        var activePacks = PackRunState.GetActivePackDefinitions(Owner);
        if (activePacks.Count == 0)
        {
            SetPackProgressText(string.Empty);
            return;
        }

        var sb = new StringBuilder();
        if (_packsPlayedOrder.Count > 0)
        {
            var playedHeader = new LocString("relics", "PACKMASTER-GEM_OF_UNITY.packsPlayedHeader").GetFormattedText();
            sb.Append("\n\n[green]").Append(playedHeader).Append("[/green]");
            foreach (var packId in _packsPlayedOrder)
            {
                sb.Append('\n').Append(GetPackDisplayName(packId));
            }
        }

        if (!_triggered)
        {
            var remaining = activePacks.Where(p => !_packsPlayed.Contains(p.Id)).ToList();
            if (remaining.Count > 0)
            {
                var remainingHeader = new LocString("relics", "PACKMASTER-GEM_OF_UNITY.packsRemainingHeader").GetFormattedText();
                sb.Append("\n\n[gold]").Append(remainingHeader).Append("[/gold]");
                foreach (var pack in remaining)
                {
                    sb.Append('\n').Append(GetPackDisplayName(pack));
                }
            }
        }

        SetPackProgressText(sb.ToString());
    }

    private void SetPackProgressText(string text)
    {
        if (DynamicVars.ContainsKey(PackProgressKey) && DynamicVars[PackProgressKey] is StringVar sv)
        {
            sv.StringValue = text;
        }
    }

    private static string GetPackDisplayName(string packId)
    {
        var pack = PackRegistry.Get(packId);
        return pack is not null ? GetPackDisplayName(pack) : packId;
    }

    private static string GetPackDisplayName(PackDefinition pack) =>
        pack.Title.Exists() ? pack.Title.GetFormattedText() : pack.Id;
}
