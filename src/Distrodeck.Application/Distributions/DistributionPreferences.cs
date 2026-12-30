using Distrodeck.Domain.Sessions;

namespace Distrodeck.Application.Distributions;

public sealed class DistributionPreferences
{
    public string Note { get; set; } = "";
    public bool StartsWithApp { get; set; }

    // By the folder of the repository.
    public Dictionary<string, WorkSession> Sessions { get; set; } = [];
    public Dictionary<string, OpenSession> OpenSessions { get; set; } = [];
}
