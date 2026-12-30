using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using Distrodeck.Application.Backups;
using Distrodeck.Application.Errors;
using Distrodeck.Domain.Commands;
using Distrodeck.Domain.VirtualMachine;
using Distrodeck.Domain.Workspaces;
using Distrodeck.Infrastructure.Machine;
using Distrodeck.Infrastructure.Settings;
using Distrodeck.Infrastructure.Wsl;

namespace Distrodeck.Tests;

public sealed class InfrastructureTests : IDisposable
{
    private readonly string _home = Directory.CreateTempSubdirectory().FullName;

    public void Dispose() => Directory.Delete(_home, recursive: true);

    [Fact]
    public void Running_containers_come_first()
    {
        var containers = ContainerParser.Containers("Docker|b|exited|Exited (0) 1h ago|mysql:8.0\r\nPodman|a|running|Up 2 minutes|nats:2\nnoise\nOther|c|running|Up|x\n");
        Assert.Equal([new("a", "running", "Up 2 minutes", "nats:2", ContainerEngine.Podman), new("b", "exited", "Exited (0) 1h ago", "mysql:8.0")], containers);
    }

    [Fact]
    public void Containers_of_wsl_are_read_one_object_per_line()
    {
        const string output = """
            {"Command":"nginx","ID":"1a2b","Image":"nginx:latest","Labels":"a|b","Names":"web","Platform":{"architecture":"amd64","os":"linux"},"Ports":"","State":"running","Status":"Up 5 minutes"}
            {"Image":"alpine","Names":"job","State":"exited","Status":"Exited (0) 2 hours ago"}
            wslc: a warning
            {broken
            """;
        Container[] expected = [new("web", "running", "Up 5 minutes", "nginx:latest", ContainerEngine.Wsl), new("job", "exited", "Exited (0) 2 hours ago", "alpine", ContainerEngine.Wsl)];
        Assert.Equal(expected, ContainerParser.WslContainers(output));
        Assert.Equal(expected, ContainerParser.WslContainers(string.Concat(output.Select(c => $"{c}\0"))));
    }

    [Theory]
    [InlineData("docker podman", "Docker|x|running|Up|i\nPodman|x|running|Up|i\n", 0)]
    [InlineData("podman", "Podman|x|running|Up|i\n", 0)]
    [InlineData("docker-is-podman podman", "Podman|x|running|Up|i\n", 0)]
    [InlineData("docker-down", "", 1)]
    [InlineData("", "", 1)]
    public void Every_container_engine_is_asked_once(string installed, string expected, int expectedExitCode)
    {
        foreach (var engine in installed.Split(' ', StringSplitOptions.RemoveEmptyEntries)) InstallEngine(engine);
        foreach (var shell in new[] { "bash", "sh" })
            Assert.Equal((expectedExitCode, expected), Run($"PATH={_home}/bin:{ToolsWithoutEngines()}\n" + ShellScripts.ReadContainers, shell));
    }

    [Theory]
    [InlineData("web", "0f1 2026-12-28T10:00:00Z", 0)]
    [InlineData("web-2", "0f2 2026-12-28T10:00:00Z", 0)]
    [InlineData("we", "", 0)]
    [InlineData("w.b", "", 0)]
    [InlineData("it's; touch x", "", 0)]
    [InlineData("web", "", 1)]
    public void The_start_of_a_container_is_found_by_its_whole_name(string container, string expected, int expectedExitCode)
    {
        var answer = expectedExitCode > 0 ? "exit 1" : "case $1 in ps) echo '0f1 web'; echo '0f2 web-2';; inspect) echo 2026-12-28T10:00:00Z;; esac";
        Directory.CreateDirectory($"{_home}/bin");
        File.WriteAllText($"{_home}/bin/podman", $"#!/bin/sh\n{answer}\n");
        Run($"chmod +x '{_home}/bin/podman'");
        foreach (var shell in new[] { "bash", "sh" })
        {
            var (exitCode, output) = Run($"PATH={_home}/bin:$PATH\n" + ShellScripts.ReadContainerStart("podman", container), shell);
            Assert.Equal((expectedExitCode, expected), (exitCode, output.Trim()));
        }
    }

    [Theory]
    [InlineData("""[{"Id":"1a","Name":"web","State":{"Running":true,"StartedAt":"2026-12-28T10:00:00Z"}}]""", "1a 2026-12-28T10:00:00Z")]
    [InlineData("""{"Id":"1a","State":{"StartedAt":"2026-12-28T10:00:00Z"}}""", "1a 2026-12-28T10:00:00Z")]
    [InlineData("""[{"Id":"1a"}]""", "")]
    [InlineData("""[{"Id":"1a","State":{"StartedAt":null}}]""", "")]
    [InlineData("[]", "")]
    [InlineData("wslc: a warning", "")]
    [InlineData("", "")]
    public void The_start_of_a_container_of_wsl_is_read_or_unknown(string output, string expected)
    {
        Assert.Equal(expected, ContainerParser.WslStart(output));
        Assert.Equal(expected, ContainerParser.WslStart(string.Concat(output.Select(c => $"{c}\0"))));
    }

    private void InstallEngine(string engine)
    {
        var version = engine == "docker-is-podman" ? "podman version 5" : "Docker version 29";
        var answer = engine == "docker-down" ? "exit 1" : "printf '%s\\n' \"$4\" | sed 's/{{.Names}}/x/; s/{{.State}}/running/; s/{{.Status}}/Up/; s/{{.Image}}/i/'";
        var path = $"{_home}/bin/{engine.Split('-')[0]}";
        Directory.CreateDirectory($"{_home}/bin");
        File.WriteAllText(path, $"#!/bin/sh\nif [ \"$1\" = --version ]; then echo '{version}'; else {answer}; fi\n");
        Run($"chmod +x '{path}'");
    }

    private string ToolsWithoutEngines()
    {
        var folder = Directory.CreateDirectory($"{_home}/tools").FullName;
        foreach (var tool in new[] { "sh", "sed", "grep", "timeout", "cat", "mktemp", "rm", "awk", "find", "sort", "head", "cut", "stat", "tr", "getconf", "sleep", "xargs" })
        {
            if (!File.Exists($"{folder}/{tool}")) File.CreateSymbolicLink($"{folder}/{tool}", $"/usr/bin/{tool}");
        }

        return folder;
    }

    [Fact]
    public void Container_usage_is_read() =>
        Assert.Equal([new("web", 1_658_847, 0.005), new("job", 213_000, 0.0095, ContainerEngine.Podman)],
            ContainerParser.Usage("#Docker\tweb\t1.582MiB / 62.67GiB\t0.50%\n1\tsh\tme\t10\t0\t/\tsh\n#Podman\tjob\t213kB / 67.29GB\t0.95%\n#noise\n"));

    [Fact]
    public void Online_catalog_skips_the_text_before_the_table() =>
        Assert.Equal([new("Ubuntu", "Ubuntu"), new("Debian", "Debian GNU/Linux")], OutputParser.OnlineCatalog(
            "A seguir está uma lista.\r\nInstale usando 'wsl.exe'.\r\n\r\nNAME            FRIENDLY NAME\r\n* Ubuntu        Ubuntu\r\nDebian          Debian GNU/Linux\r\n"));

    [Fact]
    public void Alias_listing_is_unquoted() =>
        Assert.Equal(["-:cd -", "...:../..", "g:git", "gcm:git commit -m 'x'", "m:a'b c"],
            OutputParser.AliasListing("-='cd -'\n...=../..\ng=git\ngcm='git commit -m '\\''x'\\'\nm=$'a\\'b\\nc'\n").Select(a => $"{a.Name}:{a.Command}"));

    [Fact]
    public void Backup_format_follows_the_file_extension()
    {
        Assert.Equal(["--export", "U", "p", "--format", "vhd"], WslArguments.Export("U", "p", BackupFormat.FromPath("a.VHDX")));
        Assert.Equal("tar.gz", BackupFormat.FromPath("a.tar.gz").WslName);
        Assert.Equal(["--import", "N", "f", "a.vhdx", "--vhd"], WslArguments.Import("N", "f", "a.vhdx"));
        Assert.Equal(["--import", "N", "f", "a.tar"], WslArguments.Import("N", "f", "a.tar"));
    }

    [Fact]
    public void Settings_survive_a_round_trip()
    {
        var store = new JsonSettingsStore(_home);
        Assert.NotEmpty(store.Current.Commands);
        Assert.Contains(store.Current.Commands, c => c.Target == CommandTarget.Windows);
        store.Current.GetWorkspace("Ubuntu").Projects = [new("a/b", "main")];
        store.Save();
        Assert.Equal("b", new JsonSettingsStore(_home).Current.GetWorkspace("Ubuntu").Projects.Single().Name);
    }

    [Theory]
    [InlineData("yes", true)]
    [InlineData("no", false)]
    public void The_answer_given_in_the_installer_goes_to_the_settings_once(string answer, bool isShared)
    {
        var file = $"{_home}/statistics-answer";
        File.WriteAllText(file, answer);
        Assert.Equal(isShared, new JsonSettingsStore(_home).Current.SharesStatistics);
        Assert.False(File.Exists(file));

        // The installer looks for this text to know that there is already an answer.
        Assert.Contains($"\"sharesStatistics\": {(isShared ? "true" : "false")}", File.ReadAllText($"{_home}/settings.json"));
        Assert.Equal(isShared, new JsonSettingsStore(_home).Current.SharesStatistics);
    }

    [Fact]
    public void Broken_settings_are_kept_aside()
    {
        File.WriteAllText($"{_home}/settings.json", "{broken");
        Assert.NotEmpty(new JsonSettingsStore(_home).Current.Commands);
        Assert.True(File.Exists($"{_home}/settings.json.invalid"));
    }

    [Theory]
    [InlineData("bash")]
    [InlineData("sh")]
    public void Projects_have_branches_and_no_worktrees(string shell)
    {
        foreach (var (path, head) in new[]
        {
            ("a", "ref: refs/heads/main\n"), ("org/b c", "ref: refs/heads/feat/x\n"), ("org/d", "0123456789abcdef\n"), ("org/b c/.worktrees/w", "ref: refs/heads/z\n"),
        })
        {
            Directory.CreateDirectory($"{_home}/projects/{path}/.git");
            File.WriteAllText($"{_home}/projects/{path}/.git/HEAD", head);
        }

        var (exitCode, output) = Run(ShellScripts.ReadProjects(ProjectsFolder.Default), shell);
        Assert.Equal(0, exitCode);
        Assert.Equal([("a", "main"), ("org", ""), ("org/b c", "feat/x"), ("org/d", "0123456")], OutputParser.Projects(output).Select(p => (p.Path, p.Branch)));
        Assert.All(OutputParser.Projects(output).Where(p => p.IsRepository), p => Assert.NotNull(p.LastUsedAt));
    }

    [Theory]
    [InlineData("bash")]
    [InlineData("sh")]
    public void Load_of_a_distribution_is_measured(string shell)
    {
        var load = ActivityParser.Load(Run(ShellScripts.ReadLoad, shell).Output);
        Assert.InRange(load.MemoryBytes, 1, long.MaxValue);
        Assert.InRange(load.Cores, 0, Environment.ProcessorCount * 1.5);
    }

    [Theory]
    [InlineData("", "[user]\ndefault=ana\n")]
    [InlineData("[boot]\nsystemd=true\n", "[boot]\nsystemd=true\n[user]\ndefault=ana\n")]
    [InlineData("[user]\n[boot]\nsystemd=true\n", "[user]\ndefault=ana\n[boot]\nsystemd=true\n")]
    [InlineData("[user]\n default = old\n[network]\nhostname=x\n", "[user]\ndefault=ana\n[network]\nhostname=x\n")]
    public void Default_user_keeps_the_rest_of_the_configuration(string before, string after)
    {
        var file = $"{_home}/wsl.conf";
        File.WriteAllText(file, before);
        Assert.Equal(0, Run($"WSL_CONF='{file}'\n" + ShellScripts.SetDefaultUser("ana"), "sh").ExitCode);
        Assert.Equal(after, File.ReadAllText(file).TrimStart('\n'));
    }

    [Theory]
    [InlineData("/bin/zsh", ".config/aliases.zsh", ".zshrc")]
    [InlineData("/bin/bash", ".bash_aliases", ".bashrc")]
    [InlineData("/bin/sh", ".config/aliases.sh", ".profile")]
    [InlineData("/bin/dash", ".config/aliases.sh", ".profile")]
    [InlineData("/bin/ksh", ".config/aliases.sh", ".profile")]
    [InlineData("/bin/mksh", ".config/aliases.sh", ".profile")]
    [InlineData("/usr/bin/fish", ".config/fish/conf.d/aliases.fish", null)]
    public void Alias_file_is_written_loaded_and_backed_up(string userShell, string aliasFile, string? startupFile)
    {
        if (!File.Exists(userShell)) return;
        var prefix = $"export LC_ALL=C.UTF-8 DISTRODECK_SHELL={userShell}\n";
        var file = AliasFile.Parse("");
        file.Set(new("oi", "echo 'olá $USER'", "ação"));
        Assert.Equal(0, Run(prefix + ShellScripts.WriteAliasFile(file.ToText())).ExitCode);
        Assert.Equal(file.ToText(), Run(prefix + ShellScripts.ReadAliasFile).Output);
        Assert.Contains(OutputParser.AliasListing(Run(prefix + ShellScripts.ListAliases).Output), a => a is { Name: "oi", Command: "echo 'olá $USER'" });

        Assert.NotEqual(0, Run(prefix + ShellScripts.WriteAliasFile("alias x='open\n")).ExitCode);
        Assert.Equal(file.ToText(), File.ReadAllText($"{_home}/{aliasFile}"));

        Assert.Equal(0, Run(prefix + ShellScripts.WriteAliasFile("alias y='2'\n")).ExitCode);
        Assert.Equal(file.ToText(), File.ReadAllText($"{_home}/{aliasFile}.previous"));
        if (startupFile is not null) Assert.Equal(2, File.ReadAllText($"{_home}/{startupFile}").Split("# Aliases managed").Length);
        Assert.Equal(2, Directory.GetFiles(Path.GetDirectoryName($"{_home}/{aliasFile}")!, "*aliases*").Length);
    }

    [Theory]
    [InlineData("/bin/bash")]
    [InlineData("/bin/zsh")]
    [InlineData("/bin/sh")]
    [InlineData("/bin/dash")]
    [InlineData("/bin/ksh")]
    [InlineData("/bin/mksh")]
    [InlineData("/usr/bin/fish")]
    public void Command_runs_in_the_shell_of_the_user_and_its_exit_code_is_kept(string userShell)
    {
        if (!File.Exists(userShell)) return;
        var prefix = $"export LC_ALL=C.UTF-8 DISTRODECK_SHELL={userShell}\n";
        Assert.Equal(0, Run(prefix + ShellScripts.WriteAliasFile("alias oi='echo tudo-bem'\n")).ExitCode);
        var (exitCode, output) = Run(prefix + ShellScripts.RunCommand("oi; echo 'a b' | tr a-z A-Z; exit 7"));
        Assert.Contains("tudo-bem", output);
        Assert.Contains("A B", output);
        Assert.Equal(7, exitCode);
    }

    [Fact]
    public void Fish_files_kept_elsewhere_are_respected()
    {
        const string fish = "/usr/bin/fish";
        if (!File.Exists(fish)) return;
        var prefix = $"export LC_ALL=C.UTF-8 DISTRODECK_SHELL={fish} XDG_CONFIG_HOME={_home}/elsewhere\n";
        Assert.Equal(0, Run(prefix + ShellScripts.WriteAliasFile("alias oi='echo oi'\n")).ExitCode);
        Assert.True(File.Exists($"{_home}/elsewhere/fish/conf.d/aliases.fish"));
        Assert.Contains(OutputParser.AliasListing(Run(prefix + ShellScripts.ListAliases).Output), a => a.Name == "oi");
    }

    [Fact]
    public void Zsh_files_kept_elsewhere_are_respected()
    {
        Directory.CreateDirectory($"{_home}/.config/zsh");
        File.WriteAllText($"{_home}/.zshenv", "echo noise\nexport ZDOTDIR=$HOME/.config/zsh\n");
        File.WriteAllText($"{_home}/.config/zsh/.zshrc", "# mine\n");
        const string prefix = "export LC_ALL=C.UTF-8 DISTRODECK_SHELL=/bin/zsh\n";
        Assert.Equal(0, Run(prefix + ShellScripts.WriteAliasFile("alias oi='echo oi'\n")).ExitCode);
        Assert.Contains("aliases.zsh", File.ReadAllText($"{_home}/.config/zsh/.zshrc"));
        Assert.False(File.Exists($"{_home}/.zshrc"));
        Assert.Contains(OutputParser.AliasListing(Run(prefix + ShellScripts.ListAliases).Output), a => a.Name == "oi");
    }

    [Theory]
    [InlineData("bash")]
    [InlineData("sh")]
    public void Projects_and_cleanup_follow_the_chosen_folder(string shell)
    {
        CreateProject("old", isIdle: true);
        Directory.CreateDirectory($"{_home}/my work/it's");
        Directory.Move($"{_home}/projects/old", $"{_home}/my work/it's/old");
        foreach (var folder in new[] { "~/my work/it's", $"{_home}/my work/it's" })
        {
            Assert.Equal("old", Assert.Single(OutputParser.Projects(Run(ShellScripts.ReadProjects(folder), shell).Output)).Path);
            Assert.Contains(ActivityParser.Cleanup(Run(ShellScripts.ReadCleanup(folder), shell).Output).Items, i => i.ProjectPath == "old");
        }

        Assert.NotEqual(0, Run(ShellScripts.Clean("node_modules:old", ProjectsFolder.Default), shell).ExitCode);
        Assert.Equal(0, Run(ShellScripts.Clean("node_modules:old", "~/my work/it's"), shell).ExitCode);
        Assert.False(Directory.Exists($"{_home}/my work/it's/old/node_modules"));
    }

    [Theory]
    [InlineData("bash")]
    [InlineData("sh")]
    public void Windows_marks_are_found_and_deleted_without_touching_the_files(string shell)
    {
        Directory.CreateDirectory($"{_home}/docs/a b");
        Directory.CreateDirectory($"{_home}/.hidden");
        foreach (var file in new[] { "docs/a b/x.pdf", ".hidden/y" })
        {
            File.WriteAllText($"{_home}/{file}", "content");
            File.WriteAllText($"{_home}/{file}:Zone.Identifier", "[ZoneTransfer]\nZoneId=3\n");
        }

        Assert.Contains(ActivityParser.Cleanup(Run(ShellScripts.ReadCleanup(ProjectsFolder.Default), shell).Output).Items, i => i.IsClutter && i.Bytes > 0);
        Assert.Equal(0, Run(ShellScripts.Clean("zone-identifier", ProjectsFolder.Default), shell).ExitCode);
        Assert.Equal(["x.pdf"], Directory.GetFiles($"{_home}/docs/a b").Select(Path.GetFileName));
        Assert.Equal(2, Directory.GetFiles($"{_home}/.hidden").Length);
        Assert.DoesNotContain(ActivityParser.Cleanup(Run(ShellScripts.ReadCleanup(ProjectsFolder.Default), shell).Output).Items, i => i.IsClutter);
    }

    [Theory]
    [InlineData("bash")]
    [InlineData("sh")]
    public void Tools_are_listed(string shell)
    {
        var (exitCode, output) = Run(ShellScripts.ReadTools, shell);
        Assert.Equal(0, exitCode);
        Assert.Contains(OutputParser.Tools(output), t => t.IsPackage && t.Version.Length > 0);
    }

    [Theory]
    [InlineData("bash")]
    [InlineData("sh")]
    public void Projects_tell_what_they_can_run(string shell)
    {
        Directory.CreateDirectory($"{_home}/projects/web");
        File.WriteAllText($"{_home}/projects/web/package.json", """{ "name": "x", "scripts": { "dev": "vite", "test": "vitest", "danger;rm": "x" }, "dependencies": { "build": "1" } }""");
        File.WriteAllText($"{_home}/projects/web/pnpm-lock.yaml", "");
        File.WriteAllText($"{_home}/projects/web/compose.yaml", "");
        Assert.Equal(["pnpm run dev", "pnpm run test", "docker compose up -d", "docker compose down"], OutputParser.Projects(Run(ShellScripts.ReadProjects(ProjectsFolder.Default), shell).Output).Single().Commands);
    }

    [Theory]
    [InlineData("bash")]
    [InlineData("sh")]
    public void Processes_are_measured(string shell)
    {
        var (exitCode, output) = Run(ShellScripts.ReadActivity, shell);
        Assert.Equal(0, exitCode);
        var processes = ActivityParser.Processes(output);
        Assert.Contains(processes, p => p.Id == Environment.ProcessId && p.MemoryBytes > 10 << 20 && p.Directory.Length > 0);
        Assert.All(processes, p => Assert.InRange(p.Cores, 0, Environment.ProcessorCount + 1));
    }

    [Theory]
    [InlineData("bash")]
    [InlineData("sh")]
    public void Containers_without_a_known_group_are_measured_by_the_engine(string shell)
    {
        Directory.CreateDirectory($"{_home}/bin");
        var path = $"{_home}/bin/docker";
        File.WriteAllText(path, "#!/bin/sh\ncase $1 in\n  --version) echo Docker ;;\n  ps) printf 'Docker\\t%064d\\tweb\\tnginx:1\\n' 7 ;;\n  stats) printf '#Docker\\tweb\\t12.5MiB / 1GiB\\t150.0%%\\n' ;;\nesac\n");
        Run($"chmod +x '{path}'");

        var (exitCode, output) = Run($"PATH={_home}/bin:{ToolsWithoutEngines()}\n" + ShellScripts.ReadActivity, shell);
        Assert.Equal(0, exitCode);
        Assert.Equal([new("web", 12_800L << 10, 1.5)], ContainerParser.Usage(output));
        Assert.Contains(ActivityParser.Processes(output), p => p.Id == Environment.ProcessId);
    }

    [Theory]
    [InlineData("bash")]
    [InlineData("sh")]
    public void Language_is_the_one_of_most_files_in_git(string shell)
    {
        CreateRepository("api", "src/a.cs", "src/b.cs", "src/c.cs", "readme.md", "x.ts");
        CreateRepository("mixed", "a.ts", "b.tsx", "c.py", "d.py", "e.go", "f.ts");
        CreateRepository("scripts", "a.sh", "b.sh", "c.css");
        CreateRepository("notes", "a.md");
        var projects = OutputParser.Projects(Run(ShellScripts.ReadProjects(ProjectsFolder.Default), shell).Output);
        Assert.Equal(["api: .NET, TypeScript", "mixed: TypeScript, Python", "notes: ", "scripts: Shell"], projects.Select(p => $"{p.Path}: {string.Join(", ", p.Languages)}"));
    }

    [Fact]
    public void Only_the_process_with_the_expected_name_is_ended()
    {
        using var target = Process.Start("sleep", "60");
        Assert.NotEqual(0, Run(ShellScripts.EndProcesses([(target.Id, "other")])).ExitCode);
        Assert.False(target.HasExited);
        Assert.Equal(0, Run(ShellScripts.EndProcesses([(1, "other"), (target.Id, "sleep")])).ExitCode);
        Assert.True(target.WaitForExit(5000));
    }

    [Theory]
    [InlineData("bash")]
    [InlineData("sh")]
    public void Cleanup_offers_caches_and_only_idle_projects(string shell)
    {
        CreateProject("old", isIdle: true);
        CreateProject("active", isIdle: false);
        Directory.CreateDirectory($"{_home}/.npm/_cacache");
        File.WriteAllBytes($"{_home}/.npm/_cacache/x", new byte[100_000]);
        var report = ActivityParser.Cleanup(Run(ShellScripts.ReadCleanup(ProjectsFolder.Default), shell).Output);
        Assert.True(report.UsedBytes > 0);
        Assert.Contains(report.Items, i => i.Id == "npm" && i.Bytes >= 100_000);
        Assert.Equal("old", Assert.Single(report.Items, i => i.ProjectPath is not null).ProjectPath);
    }

    [Fact]
    public void Cleaning_never_leaves_the_projects_folder()
    {
        CreateProject("old", isIdle: true);
        Directory.CreateDirectory($"{_home}/outside/node_modules");
        File.WriteAllText($"{_home}/outside/package.json", "{}");
        Directory.CreateSymbolicLink($"{_home}/projects/link", $"{_home}/outside");
        foreach (var id in new[] { "node_modules:../outside", "node_modules:link", "node_modules:", "node_modules:none", "$(touch x)", "" })
            Assert.NotEqual(0, Run(ShellScripts.Clean(id, ProjectsFolder.Default)).ExitCode);
        Assert.True(Directory.Exists($"{_home}/outside/node_modules"));

        Assert.Equal(0, Run(ShellScripts.Clean("node_modules:old", ProjectsFolder.Default)).ExitCode);
        Assert.False(Directory.Exists($"{_home}/projects/old/node_modules"));
        Assert.True(File.Exists($"{_home}/projects/old/package.json"));
    }

    [Theory]
    [InlineData("bash")]
    [InlineData("sh")]
    public void A_program_that_reads_the_input_does_not_cut_the_script(string shell) =>
        Assert.Equal((0, "done\n"), Run("cat > /dev/null\necho done # the end", shell));

    [Theory]
    [InlineData("bash")]
    [InlineData("sh")]
    public void Drives_of_windows_are_found_where_they_are_mounted(string shell)
    {
        File.WriteAllText($"{_home}/mounts", "/dev/sdc / ext4 rw 0 0\nC:\\134 /win/c 9p rw,aname=drvfs;path=C:\\ 0 0\ndrvfsa /win/d virtiofs rw 0 0\n");
        const string questions = "for folder in /win/c /win/c/Users /win/d/x /win/cc /mnt/c /home; do is_on_windows $folder && echo $folder; done; true";
        Assert.Equal((0, "/win/c\n/win/c/Users\n/win/d/x\n"), Run($"MOUNTS='{_home}/mounts'\n{ShellScripts.WindowsDrives}{questions}", shell));
    }

    [Theory]
    [InlineData("bash")]
    [InlineData("sh")]
    public void Error_of_a_script_is_shown_in_its_place(string shell)
    {
        Assert.NotEqual(0, Run($"exec 2>&1\n{ShellScripts.EndProcesses([(1, "other")])}", shell).ExitCode);
        var (exitCode, output) = Run($"exec 2>&1\n{ShellScripts.RemoveTool("k9s", "/nowhere/100%s")}", shell);
        Assert.Equal(1, exitCode);
        Assert.Contains("✗ /nowhere/100%s: ", output);
    }

    [Fact]
    public void Health_facts_are_read()
    {
        var facts = ActivityParser.Facts(Run(ShellScripts.ReadHealth).Output);
        Assert.Subset(facts.Keys.ToHashSet(), new HashSet<string> { "dns", "systemd", "interop", "docker", "watches", "disk", "mnt", "epoch" });
    }

    [Fact]
    public void Ports_are_named_after_their_container_and_listed_once()
    {
        var (ports, address) = ActivityParser.Ports("=172.20.1.5\n3306\t0.0.0.0\t10\tdocker-proxy\troot\t/\n3306\t[::]\t11\tdocker-proxy\troot\t/\n8081\t*\t20\tnode\tme\t/home/me/app\n53\t127.0.0.53%lo\t5\tsystemd-resolve\tsystemd-resolve\t/\n@db\t0.0.0.0:3306->3306/tcp, [::]:3306->3306/tcp\n");
        Assert.Equal("172.20.1.5", address);
        Assert.Equal(["53::True", "3306:db:False", "8081::False"], ports.Select(p => $"{p.Number}:{p.Container}:{p.IsSystem}"));
    }

    [Theory]
    [InlineData("123.4MiB ", 129394278)]
    [InlineData("20.48kB", 20480)]
    [InlineData("1.5GB", 1500000000)]
    [InlineData("0B", 0)]
    [InlineData("77", 77)]
    [InlineData("N/A", 0)]
    public void Sizes_are_read(string text, long bytes) => Assert.Equal(bytes, ActivityParser.Size(text));

    [Fact]
    public void Limits_change_without_losing_the_rest_of_the_file()
    {
        var path = $"{_home}/.wslconfig";
        const string original = "[wsl2]\r\nmemory=10GB\r\nnetworkingMode=nat\r\n\r\n[experimental]\r\nautoMemoryReclaim=dropCache\r\n";
        File.WriteAllText(path, original);
        var file = new WslConfigFile(path);
        file.Apply(new VmProfile("x", 4, 2));
        Assert.Equal("[wsl2]\r\nprocessors=2\r\nmemory=4GB\r\nnetworkingMode=nat\r\n\r\n[experimental]\r\nautoMemoryReclaim=dropCache\r\n", File.ReadAllText(path));
        Assert.Equal(original, File.ReadAllText(path + ".previous"));
        Assert.True(new VmProfile("x", 4, 2).Matches(file.ReadLimits()));
        Assert.Equal("[wsl2]\r\nmemory=4GB\r\nprocessors=2\r\n", WslConfigText.Apply("", new VmProfile("x", 4, 2)));
        Assert.Equal("[wsl2]\nmemory=4GB\nprocessors=2", WslConfigText.Apply("[wsl2]\nmemory=8GB\nprocessors=9", new VmProfile("x", 4, 2)));
    }

    [Fact]
    [SupportedOSPlatform("windows")]
    public void Virtual_machine_of_containers_is_not_mixed_with_the_one_of_the_distributions()
    {
        var started = new DateTime(2026, 12, 28, 10, 0, 0);
        var found = FindVms(("System", 1, started), ("vmmemWSL", 4L << 30, started), ("vmmemwslc-cli-ana", 1L << 30, started), ("vmmemOther", 8L << 30, started), ("vmmemWSLA", 2, started));
        Assert.Equal((4L << 30, started, 1L << 30), (found.Distributions!.Value.MemoryBytes, found.Distributions.Value.StartedAt, found.ContainerMemoryBytes));
        Assert.Null(FindVms(("System", 1, started), ("vmmemwslc-cli-ana", 5, started)).Distributions);
    }

    [SupportedOSPlatform("windows")]
    private static VmProcessMonitor.VmProcesses FindVms(params (string Name, long Memory, DateTime Started)[] processes)
    {
        const int entrySize = 256;
        var names = processes.Select(p => Marshal.StringToHGlobalUni(p.Name)).ToList();
        var buffer = Marshal.AllocHGlobal(entrySize * processes.Length);
        try
        {
            for (var i = 0; i < processes.Length; i++)
            {
                var entry = buffer + i * entrySize;
                Marshal.Copy(new byte[entrySize], 0, entry, entrySize);
                Marshal.WriteInt32(entry, i == processes.Length - 1 ? 0 : entrySize);
                Marshal.WriteInt64(entry, 32, processes[i].Started.ToFileTime());
                Marshal.WriteInt16(entry, 56, (short)(processes[i].Name.Length * sizeof(char)));
                Marshal.WriteIntPtr(entry, 64, names[i]);
                Marshal.WriteInt64(entry, 144, processes[i].Memory);
            }

            return VmProcessMonitor.FindVms(buffer);
        }
        finally
        {
            Marshal.FreeHGlobal(buffer);
            names.ForEach(Marshal.FreeHGlobal);
        }
    }

    [Fact]
    public void Options_change_without_losing_the_rest_of_the_file()
    {
        const string original = "# mine\n[wsl2]\nmemory=10GB\nnetworkingMode = mirrored # as at work\n\n[experimental]\nhostAddressLoopback=true\n";
        Assert.Equal(new("mirrored", null, false), WslConfigText.ReadOptions(original));
        Assert.Equal(original, WslConfigText.Apply(original, new VmOptions("Mirrored", null, false)));
        Assert.Equal(
            "# mine\n[wsl2]\nmemory=10GB\n\n[experimental]\nautoMemoryReclaim=gradual\nhostAddressLoopback=true\n[general]\ninstanceIdleTimeout=-1\n",
            WslConfigText.Apply(original, new VmOptions(null, VmOptions.GradualReclaim, true)));
        Assert.Equal(original + "[general]\n", WslConfigText.Apply(original + "[general]\ninstanceIdleTimeout=-1\n", new VmOptions("mirrored", null, false)));
    }

    [Fact]
    public void Options_in_the_old_section_and_unknown_values_are_understood()
    {
        const string old = "[experimental]\nnetworkingMode=bridged\n[general]\ninstanceIdleTimeout=60000\n";
        Assert.Equal(new("bridged", null, false), WslConfigText.ReadOptions(old));
        Assert.Equal(old, WslConfigText.Apply(old, new VmOptions("bridged", null, false)));
        Assert.Equal("[experimental]\n[general]\ninstanceIdleTimeout=60000\n[wsl2]\nnetworkingMode=none\n", WslConfigText.Apply(old, new VmOptions(VmOptions.NoNetwork, null, false)));
        Assert.Equal(new(null, null, false), WslConfigText.ReadOptions(""));
        Assert.Equal("", WslConfigText.Apply("", new VmOptions(null, null, false)));
    }

    [Fact]
    public void Backup_plan_of_the_first_version_is_kept()
    {
        File.WriteAllText($"{_home}/settings.json", """{ "backup": { "isEnabled": true, "distribution": "Ubuntu", "folder": "D:\\b", "everyDays": 7, "keep": 3, "lastRunAt": "2026-12-20T10:00:00" } }""");
        var store = new JsonSettingsStore(_home);
        store.Save();
        var plan = new JsonSettingsStore(_home).Current.Backup;
        Assert.Equal(["Ubuntu"], plan.Distributions);
        Assert.Equal(new DateTime(2026, 12, 27, 10, 0, 0), plan.NextRunAt);
        Assert.Equal((null, null), (plan.Distribution, plan.LastRunAt));
    }

    [Theory]
    [InlineData("""{ "tag_name": "v1.2.3", "html_url": "x" }""", "1.2.3")]
    [InlineData("""{ "tag_name": "nightly" }""", null)]
    [InlineData("""{ "message": "Not Found" }""", null)]
    [InlineData("[]", null)]
    [InlineData("<html>", null)]
    public void Version_of_the_latest_release_is_read(string json, string? expected) =>
        Assert.Equal(expected, Infrastructure.Updates.GitHubReleaseFeed.ReadRelease(json, Architecture.X64)?.Version.ToString());

    [Fact]
    public async Task Damaged_backups_are_detected()
    {
        Directory.CreateDirectory($"{_home}/data");
        File.WriteAllBytes($"{_home}/data/x", System.Security.Cryptography.RandomNumberGenerator.GetBytes(200_000));
        var path = $"{_home}/b.tar.gz";
        Assert.Equal(0, Run($"tar -C '{_home}' -czf '{path}' data").ExitCode);
        var files = new Infrastructure.Machine.BackupFiles();
        await files.VerifyAsync(path);

        var bytes = File.ReadAllBytes(path);
        File.WriteAllBytes(path, [.. bytes, .. new byte[5000]]);
        await files.VerifyAsync(path);

        File.WriteAllBytes(path, bytes[..(bytes.Length / 2)]);
        await Assert.ThrowsAsync<DamagedBackupException>(() => files.VerifyAsync(path));
        bytes[bytes.Length / 2] ^= 0xFF;
        File.WriteAllBytes(path, bytes);
        await Assert.ThrowsAsync<DamagedBackupException>(() => files.VerifyAsync(path));
    }

    [Fact]
    public void Disk_path_cannot_inject_diskpart_commands() =>
        Assert.Throws<ArgumentException>(() => Infrastructure.Machine.VirtualDisk.BuildScript("C:\\a\"\r\nclean"));

    private void CreateRepository(string name, params string[] files)
    {
        var folder = $"{_home}/projects/{name}";
        foreach (var file in files)
        {
            Directory.CreateDirectory(Path.GetDirectoryName($"{folder}/{file}")!);
            File.WriteAllText($"{folder}/{file}", "");
        }

        Assert.Equal(0, Run($"cd '{folder}' && git init -q . && git add .").ExitCode);
    }

    private void CreateProject(string name, bool isIdle)
    {
        Directory.CreateDirectory($"{_home}/projects/{name}/node_modules/dep");
        File.WriteAllText($"{_home}/projects/{name}/node_modules/dep/index.js", "");
        File.WriteAllText($"{_home}/projects/{name}/package.json", "{}");
        if (isIdle) File.SetLastWriteTime($"{_home}/projects/{name}/package.json", DateTime.Now.AddDays(-60));
    }

    private (int ExitCode, string Output) Run(string script, string shell = "bash")
    {
        // The bash of Windows is the one of WSL. It ignores the temporary home, and the scripts would change the files of whoever runs the tests.
        if (OperatingSystem.IsWindows()) throw new PlatformNotSupportedException("Run the tests inside a distribution or on Linux.");
        var startInfo = new ProcessStartInfo(shell, "-s") { RedirectStandardInput = true, RedirectStandardOutput = true, RedirectStandardError = true };
        startInfo.Environment["HOME"] = _home;
        foreach (var variable in new[] { "ZDOTDIR", "XDG_CONFIG_HOME" }) startInfo.Environment.Remove(variable); // they point to the files of whoever runs the tests
        using var process = Process.Start(startInfo)!;
        process.ErrorDataReceived += (_, _) => { };
        process.BeginErrorReadLine();
        process.StandardInput.Write(ShellScripts.ReadWhole(script));
        process.StandardInput.Close();
        var output = process.StandardOutput.ReadToEnd();
        process.WaitForExit();
        return (process.ExitCode, output);
    }
}
