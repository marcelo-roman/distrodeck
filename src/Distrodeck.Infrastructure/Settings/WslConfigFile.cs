using Distrodeck.Application.VirtualMachine;
using Distrodeck.Domain.VirtualMachine;

namespace Distrodeck.Infrastructure.Settings;

internal sealed class WslConfigFile(string path) : IVmConfiguration
{
    private VmLimits _lastLimits = new(null, null);

    public WslConfigFile() : this(AppPaths.WslConfig) { }

    public VmLimits ReadLimits()
    {
        try
        {
            return _lastLimits = VmLimits.Parse(ReadText());
        }
        catch (IOException)
        {
            return _lastLimits;
        }
    }

    public VmOptions ReadOptions() => WslConfigText.ReadOptions(ReadText());

    public void Apply(VmProfile profile) => Write(WslConfigText.Apply(ReadText(), profile));

    public void Apply(VmOptions options) => Write(WslConfigText.Apply(ReadText(), options));

    private void Write(string text)
    {
        if (File.Exists(path)) File.Copy(path, path + ".previous", overwrite: true);
        File.WriteAllText(path, text);
    }

    private string ReadText() => File.Exists(path) ? File.ReadAllText(path) : "";
}
