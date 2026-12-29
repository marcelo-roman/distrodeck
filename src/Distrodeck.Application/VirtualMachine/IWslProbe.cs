namespace Distrodeck.Application.VirtualMachine;

public interface IWslProbe
{
    // Asks something short and never turns a distribution on.
    Task<bool> AnswersAsync(string? distribution);
}
