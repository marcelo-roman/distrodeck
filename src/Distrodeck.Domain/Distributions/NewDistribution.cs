using System.Text.RegularExpressions;

namespace Distrodeck.Domain.Distributions;

public sealed partial record NewDistribution(string OnlineId, string Name, string User, string Password)
{
    public static bool IsValidUser(string user) => ValidUser().IsMatch(user);

    [GeneratedRegex(@"^[a-z_][a-z0-9_-]{0,31}\z")]
    private static partial Regex ValidUser();
}
