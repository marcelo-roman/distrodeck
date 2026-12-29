namespace Distrodeck.Application.Maintenance;

public readonly record struct VolumeSpace(long FreeBytes, long TotalBytes)
{
    public double UsedFraction => 1 - (double)FreeBytes / TotalBytes;
}
