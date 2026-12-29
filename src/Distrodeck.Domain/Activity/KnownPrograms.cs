namespace Distrodeck.Domain.Activity;

internal static class KnownPrograms
{
    private static readonly Dictionary<string, ProgramIdentity> ByName = Index(
        // Node.js tools, by the name of the package or of the command.
        (new("Jest", "jest"), ["jest", "jest-cli", "jest-worker"]),
        (new("Vite", "vite"), ["vite"]),
        (new("Vitest", "vite"), ["vitest"]),
        (new("webpack", "node"), ["webpack", "webpack-cli", "webpack-dev-server"]),
        (new("Next.js", "nextjs"), ["next", "next-server"]),
        (new("ESLint", "eslint"), ["eslint", "eslint_d"]),
        (new("TypeScript", "typescript"), ["typescript", "tsc", "tsserver"]),
        (new("ts-node", "typescript"), ["ts-node", "ts-node-dev"]),
        (new("tsx", "typescript"), ["tsx"]),
        (new("Expo", "expo"), ["expo", "expo-cli", "@expo/cli"]),
        (new("React Native", "react"), ["react-native", "metro", "@react-native-community/cli", "@react-native/metro-config"]),
        (new("NestJS", "nestjs"), ["nest", "@nestjs/cli"]),
        (new("Angular", "angular"), ["ng", "@angular/cli"]),
        (new("Storybook", "storybook"), ["storybook", "@storybook/cli"]),
        (new("npm", "npm"), ["npm", "npx"]),
        (new("pnpm", "pnpm"), ["pnpm"]),
        (new("Yarn", "yarn"), ["yarn"]),
        (new("Turborepo", "node"), ["turbo"]),
        (new("Nx", "node"), ["nx"]),
        (new("Playwright", "node"), ["playwright", "@playwright/test", "@playwright/mcp"]),
        (new("Prisma", "node"), ["prisma"]),
        (new("PM2", "node"), ["pm2"]),
        (new("Claude Code", "claude"), ["claude", "@anthropic-ai/claude-code"]),

        // Python modules and scripts.
        (new("Django", "python"), ["manage.py"]),
        (new("Uvicorn", "python"), ["uvicorn"]),
        (new("Gunicorn", "python"), ["gunicorn"]),
        (new("Celery", "python"), ["celery"]),
        (new("Flask", "python"), ["flask"]),
        (new("Jupyter", "python"), ["jupyter", "jupyter-lab", "jupyter-notebook", "ipykernel_launcher"]),

        (new("Gradle", "gradle"), ["org.gradle.launcher.daemon.bootstrap.GradleDaemon", "org.gradle.wrapper.GradleWrapperMain"]),
        (new("Kotlin", "kotlin"), ["org.jetbrains.kotlin.daemon.KotlinCompileDaemon"]),
        (new("Maven", "java"), ["org.codehaus.plexus.classworlds.launcher.Launcher"]),
        (new("Kafka", "kafka"), ["kafka.Kafka", "kafka", "cp-kafka"]),
        (new("Elasticsearch", "elasticsearch"), ["org.elasticsearch.server/org.elasticsearch.bootstrap.Elasticsearch", "org.elasticsearch.bootstrap.Elasticsearch", "elasticsearch"]),

        (new("MSBuild", "dotnet"), ["MSBuild"]),
        (new("Roslyn", "dotnet"), ["VBCSCompiler"]),

        // Programs of their own.
        (new("Node.js", "node"), ["node", "nodejs"]),
        (new("Bun", "bun"), ["bun"]),
        (new("Deno", "deno"), ["deno"]),
        (new("Python", "python"), ["python"]),
        (new("Java", "java"), ["java"]),
        (new("Ruby", "ruby"), ["ruby"]),
        (new("PHP", "php"), ["php", "php-fpm"]),
        (new(".NET", "dotnet"), ["dotnet"]),
        (new("Go", "go"), ["go", "gopls"]),
        (new("Rust", "rust"), ["cargo", "rustc", "rust-analyzer"]),
        (new("Bash", "bash"), ["bash"]),
        (new("Zsh", "zsh"), ["zsh"]),
        (new("tmux", "tmux"), ["tmux"]),
        (new("Neovim", "neovim"), ["nvim"]),
        (new("Git", "git"), ["git"]),
        (new("Docker", "docker"), ["dockerd", "docker", "docker-proxy", "docker-compose"]),
        (new("containerd", "docker"), ["containerd", "containerd-shim", "containerd-shim-runc-v2"]),
        (new("Podman", "podman"), ["podman", "conmon"]),
        (new("kubectl", "kubernetes"), ["kubectl"]),
        (new("Terraform", "terraform"), ["terraform"]),
        (new("ngrok", "ngrok"), ["ngrok"]),
        (new("PostgreSQL", "postgresql"), ["postgres"]),
        (new("MySQL", "mysql"), ["mysqld", "mysql"]),
        (new("MariaDB", "mariadb"), ["mariadbd", "mariadb"]),
        (new("Redis", "redis"), ["redis-server", "redis"]),
        (new("MongoDB", "mongodb"), ["mongod", "mongo"]),
        (new("nginx", "nginx"), ["nginx"]),
        (new("RabbitMQ", "rabbitmq"), ["rabbitmq", "rabbitmq-server"]),
        (new("Grafana", "grafana"), ["grafana", "grafana-server"]),
        (new("Traefik", "traefik"), ["traefik"]),
        (new("Keycloak"), ["keycloak"]),
        (new("Chromium"), ["chrome", "chromium", "headless_shell", "chrome-headless-shell"]));

    public static ProgramIdentity? Find(string name) => ByName.GetValueOrDefault(name);

    private static Dictionary<string, ProgramIdentity> Index(params (ProgramIdentity Program, string[] Names)[] programs) =>
        programs.SelectMany(p => p.Names.Select(name => (name, p.Program))).ToDictionary(p => p.name, p => p.Program);
}
