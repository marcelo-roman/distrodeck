using Distrodeck.Presentation.Common;

namespace Distrodeck.Presentation.Tools;

internal static class ToolLogos
{
    private static readonly Dictionary<string, Logo> Known = new()
    {
        ["docker"] = Logo.Docker,
        ["podman"] = Logo.Podman,
        ["kubectl"] = Logo.Kubernetes,
        ["helm"] = Logo.Helm,
        ["k3d"] = Logo.K3s,
        ["argocd"] = Logo.Argo,
        ["node"] = Logo.NodeJs,
        ["npm"] = Logo.Npm,
        ["pnpm"] = Logo.Pnpm,
        ["bun"] = Logo.Bun,
        ["python"] = Logo.Python,
        ["uv"] = Logo.Uv,
        ["go"] = Logo.Go,
        ["gopls"] = Logo.Go,
        ["dotnet"] = Logo.DotNet,
        ["dotnet-ef"] = Logo.DotNet,
        ["rust"] = Logo.Rust,
        ["gcc"] = Logo.Gnu,
        ["terraform"] = Logo.Terraform,
        ["gh"] = Logo.GitHub,
        ["git"] = Logo.Git,
        ["nvim"] = Logo.Neovim,
        ["tmux"] = Logo.Tmux,
        ["zsh"] = Logo.Zsh,
        ["starship"] = Logo.Starship,
        ["psql"] = Logo.PostgreSql,
        ["claude"] = Logo.Claude,
        ["ngrok"] = Logo.Ngrok,
        ["doctl"] = Logo.DigitalOcean,
    };

    public static Logo? Of(string tool) => Known.TryGetValue(tool, out var logo) ? logo : null;
}
