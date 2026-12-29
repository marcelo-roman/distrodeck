using Distrodeck.Domain.Workspaces;

namespace Distrodeck.Application.Distributions;

public interface ITemplateFiles
{
    void Save(string path, EnvironmentTemplate template);
    EnvironmentTemplate Load(string path);
}
