using Distrodeck.Domain.Activity;
using Distrodeck.Presentation.Common;

namespace Distrodeck.Presentation.Activity;

internal static class ProgramLogos
{
    private static readonly Dictionary<string, Logo> ByFamily = new()
    {
        ["node"] = Logo.NodeJs,
        ["npm"] = Logo.Npm,
        ["pnpm"] = Logo.Pnpm,
        ["yarn"] = Logo.Yarn,
        ["bun"] = Logo.Bun,
        ["deno"] = Logo.Deno,
        ["typescript"] = Logo.TypeScript,
        ["jest"] = Logo.Jest,
        ["vite"] = Logo.Vite,
        ["nextjs"] = Logo.NextJs,
        ["eslint"] = Logo.EsLint,
        ["expo"] = Logo.Expo,
        ["react"] = Logo.React,
        ["nestjs"] = Logo.NestJs,
        ["angular"] = Logo.Angular,
        ["storybook"] = Logo.Storybook,
        ["claude"] = Logo.Claude,
        ["python"] = Logo.Python,
        ["java"] = Logo.Java,
        ["kotlin"] = Logo.Kotlin,
        ["gradle"] = Logo.Gradle,
        ["ruby"] = Logo.Ruby,
        ["php"] = Logo.Php,
        ["dotnet"] = Logo.DotNet,
        ["go"] = Logo.Go,
        ["rust"] = Logo.Rust,
        ["bash"] = Logo.Bash,
        ["zsh"] = Logo.Zsh,
        ["tmux"] = Logo.Tmux,
        ["neovim"] = Logo.Neovim,
        ["git"] = Logo.Git,
        ["docker"] = Logo.Docker,
        ["podman"] = Logo.Podman,
        ["kubernetes"] = Logo.Kubernetes,
        ["terraform"] = Logo.Terraform,
        ["ngrok"] = Logo.Ngrok,
        ["postgresql"] = Logo.PostgreSql,
        ["mysql"] = Logo.MySql,
        ["mariadb"] = Logo.MariaDb,
        ["redis"] = Logo.Redis,
        ["mongodb"] = Logo.MongoDb,
        ["nginx"] = Logo.Nginx,
        ["rabbitmq"] = Logo.RabbitMq,
        ["kafka"] = Logo.Kafka,
        ["elasticsearch"] = Logo.Elasticsearch,
        ["grafana"] = Logo.Grafana,
        ["traefik"] = Logo.Traefik,
    };

    public static Logo? Of(ProgramIdentity program) => program.Family is { } family && ByFamily.TryGetValue(family, out var logo) ? logo : null;

    public static Logo? OfImage(string image) => Of(ProgramIdentifier.IdentifyImage(image));
}
