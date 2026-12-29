using Distrodeck.Domain.Activity;
using Distrodeck.Domain.Workspaces;

namespace Distrodeck.Tests;

public sealed class ProgramTests
{
    [Theory]
    [InlineData("MainThread", "node /h/app/node_modules/.bin/../jest/bin/jest.js --watch", "Jest", "jest")]
    [InlineData("node", "/usr/bin/node /h/app/node_modules/jest-worker/build/workers/processChild.js", "Jest", "jest")]
    [InlineData("MainThread", "node --max-old-space-size=4096 -r dotenv/config /h/app/node_modules/.pnpm/vite@7/node_modules/vite/bin/vite.js", "Vite", "vite")]
    [InlineData("MainThread", "node /h/app/node_modules/@expo/cli/build/bin/cli start", "Expo", "expo")]
    [InlineData("MainThread", "node /h/app/node_modules/@acme/tool/index.js", "@acme/tool", "node")]
    [InlineData("node", "node server.js", "server.js", "node")]
    [InlineData("node", "node", "Node.js", "node")]
    [InlineData("next-server (v1", "next-server (v16.1.0)", "Next.js", "nextjs")]
    [InlineData("MainThread", "/h/.vscode-server/bin/abc/node /h/.vscode-server/bin/abc/out/server-main.js", "VS Code Server", "code")]
    [InlineData("python3", "/usr/bin/python3 -m uvicorn app:app", "Uvicorn", "python")]
    [InlineData("python3.12", "python3.12 /h/app/manage.py runserver", "Django", "python")]
    [InlineData("python", "python train.py", "train.py", "python")]
    [InlineData("java", "/opt/java -Xmx2g -cp /g/gradle.jar org.gradle.launcher.daemon.bootstrap.GradleDaemon 8.10", "Gradle", "gradle")]
    [InlineData("java", "java -jar /srv/api.jar", "api.jar", "java")]
    [InlineData("dotnet", "dotnet /sdk/MSBuild.dll /nodemode:1", "MSBuild", "dotnet")]
    [InlineData("dotnet", "dotnet /srv/Shop.Api.dll", "Shop.Api", "dotnet")]
    [InlineData("bash", "bash /h/deploy.sh now", "deploy.sh", "bash")]
    [InlineData("bash", "bash -c echo", "Bash", "bash")]
    [InlineData("postgres", "postgres: checkpointer", "PostgreSQL", "postgresql")]
    [InlineData("my-service", "/opt/my-service --port 80", "my-service", null)]
    [InlineData("my-service", "", "my-service", null)]
    public void Programs_are_named_after_what_they_run(string name, string commandLine, string expected, string? family) =>
        Assert.Equal(new ProgramIdentity(expected, family), ProgramIdentifier.Identify(name, commandLine));

    [Theory]
    [InlineData("postgres:16-alpine", "postgresql")]
    [InlineData("docker.io/library/redis@sha256:abc", "redis")]
    [InlineData("registry.local:5000/team/shop-api:1.2", null)]
    [InlineData("", null)]
    public void Images_are_recognized(string image, string? family) => Assert.Equal(family, ProgramIdentifier.IdentifyImage(image).Family);

    [Fact]
    public void Equal_programs_of_a_project_are_one_line()
    {
        var owners = new ProjectOwners([new("app", "main"), new("site", "main")], "/h/projects");
        RunningProcess[] processes =
        [
            Jest(1, "/h/projects/app", 100, 1), Jest(2, "/h/projects/app/src", 300, 2), Jest(3, "/h/projects/site", 50, 0), Jest(4, "/tmp", 10, 0),
        ];
        var groups = ProgramUsage.Group(processes, owners);
        Assert.Equal(["app 2,1 400 3", "site 3 50 0", " 4 10 0"], groups.Select(g => $"{g.Project?.Path} {string.Join(',', g.Processes.Select(p => p.Id))} {g.MemoryBytes} {g.Cores}"));
        Assert.Equal(4, ProgramUsage.List(processes, owners).Count);
    }

    [Theory]
    [InlineData("node compose lang:typescript lang:go", "TypeScript, Go")]
    [InlineData("node dotnet", ".NET, Node.js")]
    [InlineData("lang:unknown python", "Python")]
    [InlineData("make", "")]
    public void Files_in_git_tell_the_language_better_than_the_root_of_the_project(string hints, string expected) =>
        Assert.Equal(expected, string.Join(", ", ProjectLanguages.FromHints(hints.Split(' '))));

    private static RunningProcess Jest(int id, string folder, long memory, double cores) => new(id, "MainThread", "me", memory, cores, folder, "node /x/node_modules/jest/bin/jest.js");
}
