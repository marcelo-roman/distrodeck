namespace Distrodeck.Domain.Activity;

internal static class ProgramName
{
    public static string Describe(string name) => name == "MainThread" ? "node" : name;
}
