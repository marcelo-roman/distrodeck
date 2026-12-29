using System.Text.Json;
using Distrodeck.Application.Distributions;
using Distrodeck.Application.Errors;
using Distrodeck.Domain.Workspaces;

namespace Distrodeck.Infrastructure.Settings;

internal sealed class JsonTemplateFiles : ITemplateFiles
{
    public void Save(string path, EnvironmentTemplate template) => JsonFile.Write(path, template);

    public EnvironmentTemplate Load(string path)
    {
        try
        {
            return JsonSerializer.Deserialize<EnvironmentTemplate>(File.ReadAllText(path), JsonFile.Options) is { Aliases: not null, Packages: not null } template
                ? template
                : throw new InvalidTemplateException();
        }
        catch (JsonException)
        {
            throw new InvalidTemplateException();
        }
    }
}
