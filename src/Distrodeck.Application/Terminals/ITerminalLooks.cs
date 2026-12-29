namespace Distrodeck.Application.Terminals;

public interface ITerminalLooks
{
    TerminalLook Find(string distribution);
}
