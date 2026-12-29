using Distrodeck.Application.VirtualMachine;
using Distrodeck.Domain.VirtualMachine;
using Distrodeck.Presentation.Dialogs;
using Distrodeck.Presentation.Resources;

namespace Distrodeck.Presentation.VirtualMachine;

public sealed class VmOptionsEditor(ProfileService profiles, ProfileSwitcher switcher, IDialogService dialogs)
{
    private static readonly (string? Value, string Label)[] Networks =
        [(null, Strings.NetworkDefault), (VmOptions.MirroredNetwork, Strings.NetworkMirrored), (VmOptions.NoNetwork, Strings.NetworkNone)];

    private static readonly (string? Value, string Label)[] Reclaims =
        [(null, Strings.ReclaimDefault), (VmOptions.GradualReclaim, Strings.ReclaimGradual), (VmOptions.NoReclaim, Strings.ReclaimNever)];

    public async Task EditAsync()
    {
        var current = profiles.ReadOptions();
        var (networks, reclaims) = (Including(Networks, current.NetworkingMode), Including(Reclaims, current.MemoryReclaim));
        var result = dialogs.ShowForm(new(Strings.VmOptions, Strings.Save,
        [
            Choice(Strings.Network, networks, current.NetworkingMode),
            Choice(Strings.FreeMemory, reclaims, current.MemoryReclaim),
        ])
        {
            Message = Strings.VmOptionsMessage,
            Toggle = (Strings.KeepRunning, current.KeepsRunning),
        });
        if (result is not { Values: [var network, var reclaim] }) return;
        var chosen = new VmOptions(ValueOf(networks, network), ValueOf(reclaims, reclaim), result.Toggle);
        if (chosen != current) await switcher.ApplyAsync(chosen);
    }

    private static FormField Choice(string label, (string? Value, string Label)[] choices, string? current) =>
        new(label, choices.First(c => IsSame(c.Value, current)).Label, [.. choices.Select(c => c.Label)]);

    private static (string? Value, string Label)[] Including((string? Value, string Label)[] choices, string? current) =>
        choices.Any(c => IsSame(c.Value, current)) ? choices : [.. choices, (current, current!)];

    private static string? ValueOf((string? Value, string Label)[] choices, string label) => choices.First(c => c.Label == label).Value;

    private static bool IsSame(string? first, string? second) => string.Equals(first, second, StringComparison.OrdinalIgnoreCase);
}
