using Distrodeck.Presentation.Common;

namespace Distrodeck.Presentation.Tables;

// Letters stand for what has no logo.
public sealed record TableIcon(string Name, Logo? Logo, string Letters);
