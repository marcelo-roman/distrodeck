using Distrodeck.Presentation.Common;
using Distrodeck.Presentation.Distributions;

namespace Distrodeck.Presentation.Dialogs;

public sealed record FormField(string Label, string Value = "", IReadOnlyList<string>? Choices = null)
{
    private const string On = "on";

    public IReadOnlyList<Logo>? Logos { get; init; }
    public bool IsSecret { get; init; }
    public bool IsMultiline { get; init; }
    public Func<string?>? Browse { get; init; }
    public bool IsSwitch { get; init; }

    public static FormField Switch(string label, bool isOn) => new(label, WriteSwitch(isOn)) { IsSwitch = true };
    public static bool ReadSwitch(string value) => value == On;
    public static string WriteSwitch(bool isOn) => isOn ? On : "";
}

public sealed record FormRequest(string Title, string ActionLabel, IReadOnlyList<FormField> Fields)
{
    public string? Message { get; init; }
    public (string Label, bool Value)? Toggle { get; init; }

    public Func<FormResult, string?> Validate { get; init; } = _ => null;
}

public sealed record FormResult(IReadOnlyList<string> Values, bool Toggle);
