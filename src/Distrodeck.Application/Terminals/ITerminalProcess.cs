namespace Distrodeck.Application.Terminals;

public interface ITerminalProcess : IDisposable
{
    void Write(string text);
    void Resize(TerminalSize size);
}
