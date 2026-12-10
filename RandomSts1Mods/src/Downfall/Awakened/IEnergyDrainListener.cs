namespace Downfall.Awakened;

internal interface IEnergyDrainListener
{
    Task OnEnergyDrainedAsync(PlayerChoiceContext choiceContext, int energyLost);
}
