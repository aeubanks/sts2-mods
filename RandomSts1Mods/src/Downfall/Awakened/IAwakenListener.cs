namespace Downfall.Awakened;

internal interface IAwakenListener
{
    Task OnAwakenedAsync(PlayerChoiceContext choiceContext);
}
