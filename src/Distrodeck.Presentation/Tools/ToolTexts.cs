using Distrodeck.Domain.Tools;
using Distrodeck.Presentation.Resources;

namespace Distrodeck.Presentation.Tools;

internal static class ToolTexts
{
    public static string Describe(ToolCategory category) => category switch
    {
        ToolCategory.Containers => Strings.CategoryContainers,
        ToolCategory.Languages => Strings.CategoryLanguages,
        ToolCategory.Cloud => Strings.CategoryCloud,
        _ => Strings.CategoryTerminal,
    };

    public static string DescribeOrigin(InstalledTool tool) => tool.Origin switch
    {
        InstalledTool.UserOrigin => Strings.OriginUser,
        InstalledTool.SharedOrigin => Strings.OriginShared,
        InstalledTool.SystemOrigin or InstalledTool.PackageOrigin => Strings.SystemPackages,
        var other => other,
    };

    public static string? Explain(string tool) => tool switch
    {
        "docker" => Strings.ToolDocker,
        "podman" => Strings.ToolPodman,
        "lazydocker" => Strings.ToolLazydocker,
        "kubectl" => Strings.ToolKubectl,
        "helm" => Strings.ToolHelm,
        "k9s" => Strings.ToolK9s,
        "k3d" => Strings.ToolK3d,
        "node" => Strings.ToolNode,
        "bun" => Strings.ToolBun,
        "uv" => Strings.ToolUv,
        "go" => Strings.ToolGo,
        "dotnet" => Strings.ToolDotNet,
        "rust" => Strings.ToolRust,
        "gcc" => Strings.ToolGcc,
        "terraform" => Strings.ToolTerraform,
        "aws" => Strings.ToolAws,
        "gh" => Strings.ToolGh,
        "psql" => Strings.ToolPsql,
        "git" => Strings.ToolGit,
        "lazygit" => Strings.ToolLazygit,
        "claude" => Strings.ToolClaude,
        "fzf" => Strings.ToolFzf,
        "rg" => Strings.ToolRipgrep,
        "jq" => Strings.ToolJq,
        "zoxide" => Strings.ToolZoxide,
        "starship" => Strings.ToolStarship,
        "tmux" => Strings.ToolTmux,
        "nvim" => Strings.ToolNeovim,
        "zsh" => Strings.ToolZsh,
        _ => null,
    };
}
