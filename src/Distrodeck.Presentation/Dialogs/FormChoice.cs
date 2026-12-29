using Distrodeck.Presentation.Common;
using Distrodeck.Presentation.Distributions;

namespace Distrodeck.Presentation.Dialogs;

public sealed record FormChoice(string Text, Logo? Logo)
{
    public override string ToString() => Text;
}
