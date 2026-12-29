namespace Distrodeck.Application.VirtualMachine;

public interface IBackgroundJob
{
    Task OnSampledAsync();
}
