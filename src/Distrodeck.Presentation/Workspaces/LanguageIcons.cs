using Distrodeck.Presentation.Common;
using Distrodeck.Presentation.Tables;

namespace Distrodeck.Presentation.Workspaces;

internal static class LanguageIcons
{
    private static readonly Dictionary<string, Logo> Known = new()
    {
        ["TypeScript"] = Logo.TypeScript,
        ["JavaScript"] = Logo.JavaScript,
        ["Node.js"] = Logo.NodeJs,
        [".NET"] = Logo.DotNet,
        ["Go"] = Logo.Go,
        ["Python"] = Logo.Python,
        ["Rust"] = Logo.Rust,
        ["Java"] = Logo.Java,
        ["Kotlin"] = Logo.Kotlin,
        ["PHP"] = Logo.Php,
        ["Ruby"] = Logo.Ruby,
        ["Dart"] = Logo.Dart,
        ["Swift"] = Logo.Swift,
        ["C"] = Logo.C,
        ["C++"] = Logo.Cpp,
        ["Terraform"] = Logo.Terraform,
        ["Shell"] = Logo.Bash,
        ["HTML"] = Logo.Html,
        ["CSS"] = Logo.Css,
    };

    private static readonly Dictionary<string, string> Letters = new() { ["Vue.js"] = "V", ["PowerShell"] = "PS" };

    public static TableIcon Of(string language) => new(language, Known.TryGetValue(language, out var logo) ? logo : null, Letters.GetValueOrDefault(language) ?? language[..1]);
}
