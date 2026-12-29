namespace Distrodeck.Application.Maintenance;

public interface IDiskSpace
{
    VolumeSpace GetVolume(string path);
    bool IsSameVolume(string first, string second);
}
