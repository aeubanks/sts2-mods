using Downfall.Core;
using Godot;

namespace Downfall.Hermit;

public sealed class HermitCardPool : CustomCardPoolModel
{
    public override string Title => TheHermit.CharacterId;

    public override string BigEnergyIconPath => "res://Downfall/images/hermit/charui/big_energy.png";
    public override string TextEnergyIconPath => "res://Downfall/images/hermit/charui/text_energy.png";

    public override Color ShaderColor => TheHermit.CharacterColor;
    public override Color DeckEntryCardColor => TheHermit.CharacterColor;

    public override bool IsColorless => false;
}

[Pool(typeof(HermitPotionPool))]
public abstract class HermitPotion : DownfallPotion
{
    protected override string CharacterKey => TheHermit.CharKey;
}

public sealed class HermitPotionPool : CustomPotionPoolModel
{
    public override Color LabOutlineColor => TheHermit.CharacterColor;

    public override string BigEnergyIconPath => "res://Downfall/images/hermit/charui/big_energy.png";
    public override string TextEnergyIconPath => "res://Downfall/images/hermit/charui/text_energy.png";
}

public abstract class HermitPower : DownfallPower
{
    protected override string CharacterKey => TheHermit.CharKey;
}

[Pool(typeof(HermitRelicPool))]
public abstract class HermitRelic : DownfallRelic
{
    protected override string CharacterKey => TheHermit.CharKey;
}

public sealed class HermitRelicPool : CustomRelicPoolModel
{
    public override Color LabOutlineColor => TheHermit.CharacterColor;

    public override string BigEnergyIconPath => "res://Downfall/images/hermit/charui/big_energy.png";
    public override string TextEnergyIconPath => "res://Downfall/images/hermit/charui/text_energy.png";
}
