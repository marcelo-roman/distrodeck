using static Distrodeck.Domain.Tools.ToolCategory;
using static Distrodeck.Domain.Tools.VersionSource;

namespace Distrodeck.Domain.Tools;

public static class ToolCatalog
{
    public static IReadOnlyList<CatalogTool> All { get; } =
    [
        new("docker", "Docker", Containers, "https://docs.docker.com/engine/"),
        new("podman", "Podman", Containers, "https://podman.io"),
        new("lazydocker", "lazydocker", Containers, "https://github.com/jesseduffield/lazydocker", GitHub("jesseduffield/lazydocker")),
        new("kubectl", "kubectl", Containers, "https://kubernetes.io/docs/reference/kubectl/", Text("https://dl.k8s.io/release/stable.txt")),
        new("helm", "Helm", Containers, "https://helm.sh", GitHub("helm/helm")),
        new("k9s", "K9s", Containers, "https://k9scli.io", GitHub("derailed/k9s")),
        new("k3d", "k3d", Containers, "https://k3d.io", GitHub("k3d-io/k3d")),

        new("node", "Node.js", Languages, "https://nodejs.org", new(VersionSourceKind.NodeLongSupport, "https://nodejs.org/dist/index.json")),
        new("bun", "Bun", Languages, "https://bun.sh", GitHub("oven-sh/bun")),
        new("uv", "uv", Languages, "https://docs.astral.sh/uv/", GitHub("astral-sh/uv")),
        new("go", "Go", Languages, "https://go.dev", Text("https://go.dev/VERSION?m=text")),
        new("dotnet", ".NET SDK", Languages, "https://dotnet.microsoft.com", Text("https://builds.dotnet.microsoft.com/dotnet/Sdk/LTS/latest.version")),
        new("rust", "Rust", Languages, "https://www.rust-lang.org", GitHub("rust-lang/rust")),
        new("gcc", "GCC", Languages, "https://gcc.gnu.org"),

        new("terraform", "Terraform", Cloud, "https://developer.hashicorp.com/terraform", GitHub("hashicorp/terraform")),
        new("aws", "AWS CLI", Cloud, "https://aws.amazon.com/cli/", Text("https://raw.githubusercontent.com/aws/aws-cli/v2/CHANGELOG.rst")),
        new("gh", "GitHub CLI", Cloud, "https://cli.github.com", GitHub("cli/cli")),
        new("psql", "psql", Cloud, "https://www.postgresql.org/docs/current/app-psql.html"),

        new("git", "Git", Terminal, "https://git-scm.com"),
        new("lazygit", "lazygit", Terminal, "https://github.com/jesseduffield/lazygit", GitHub("jesseduffield/lazygit")),
        new("claude", "Claude Code", Terminal, "https://code.claude.com/docs", Text("https://downloads.claude.ai/claude-code-releases/latest")),
        new("fzf", "fzf", Terminal, "https://github.com/junegunn/fzf", GitHub("junegunn/fzf")),
        new("rg", "ripgrep", Terminal, "https://github.com/BurntSushi/ripgrep"),
        new("jq", "jq", Terminal, "https://jqlang.org"),
        new("zoxide", "zoxide", Terminal, "https://github.com/ajeetdsouza/zoxide", GitHub("ajeetdsouza/zoxide")),
        new("starship", "Starship", Terminal, "https://starship.rs", GitHub("starship/starship")),
        new("tmux", "tmux", Terminal, "https://github.com/tmux/tmux/wiki"),
        new("nvim", "Neovim", Terminal, "https://neovim.io"),
        new("zsh", "Zsh", Terminal, "https://www.zsh.org"),
    ];

    public static CatalogTool? Find(string id) => All.FirstOrDefault(t => t.Id == id);
}
