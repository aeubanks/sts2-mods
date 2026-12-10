using Downfall.Core;
using Godot;

namespace Downfall.Gremlins;

[Pool(typeof(GremlinCardPool))]
public abstract class GremlinCard(
    int cost,
    CardType type,
    CardRarity rarity,
    TargetType target,
    bool showInCardLibrary = true)
    : DownfallCard(cost, type, rarity, target, showInCardLibrary)
{
    protected override string CharacterKey => TheGremlins.CharKey;

    public virtual bool ConsumesWiz => true;
    public virtual bool ScalesBlockWithWiz => false;

    internal static IHoverTip SwapHoverTip => new HoverTip(
        new LocString("gameplay_ui", "DOWNFALL-SWAP_KEYWORD.title"),
        new LocString("gameplay_ui", "DOWNFALL-SWAP_KEYWORD.description"));

    internal static IHoverTip TempHpHoverTip => new HoverTip(
        new LocString("gameplay_ui", "DOWNFALL-TEMP_HP_KEYWORD.title"),
        new LocString("gameplay_ui", "DOWNFALL-TEMP_HP_KEYWORD.description"));

    internal static IHoverTip EchoHoverTip => new HoverTip(
        new LocString("gameplay_ui", "DOWNFALL-ECHO_KEYWORD.title"),
        new LocString("gameplay_ui", "DOWNFALL-ECHO_KEYWORD.description"));

    public override async Task BeforeCombatStart()
    {
        await base.BeforeCombatStart();
        if (CombatState is not null && Owner is not null && Owner.Character is TheGremlins)
        {
            await GremlinMob.EnsureInitializedAsync(CombatState, Owner, new ThrowingPlayerChoiceContext());
        }
    }
}

public sealed class GremlinCardPool : CustomCardPoolModel
{
    public override string Title => TheGremlins.CharacterId;

    public override string BigEnergyIconPath => "res://Downfall/images/gremlins/charui/big_energy.png";
    public override string TextEnergyIconPath => "res://Downfall/images/gremlins/charui/text_energy.png";

    public override Color ShaderColor => TheGremlins.CharacterColor;
    public override Color DeckEntryCardColor => TheGremlins.CharacterColor;

    public override bool IsColorless => false;
}

public sealed class GremlinRelicPool : CustomRelicPoolModel
{
    public override Color LabOutlineColor => TheGremlins.CharacterColor;

    public override string BigEnergyIconPath => "res://Downfall/images/gremlins/charui/big_energy.png";
    public override string TextEnergyIconPath => "res://Downfall/images/gremlins/charui/text_energy.png";
}

public sealed class GremlinPotionPool : CustomPotionPoolModel
{
    public override Color LabOutlineColor => TheGremlins.CharacterColor;

    public override string BigEnergyIconPath => "res://Downfall/images/gremlins/charui/big_energy.png";
    public override string TextEnergyIconPath => "res://Downfall/images/gremlins/charui/text_energy.png";
}

[Pool(typeof(GremlinPotionPool))]
public abstract class GremlinPotion : DownfallPotion
{
    protected override string CharacterKey => TheGremlins.CharKey;
}

public abstract class GremlinPower : DownfallPower
{
    protected override string CharacterKey => TheGremlins.CharKey;
}

[Pool(typeof(GremlinRelicPool))]
public abstract class GremlinRelic : DownfallRelic
{
    protected override string CharacterKey => TheGremlins.CharKey;
}
