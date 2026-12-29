namespace Distrodeck.Presentation.Settings;

public sealed record Option<T>(T Value, string Label)
{
    public override string ToString() => Label;
}
