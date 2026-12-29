namespace Distrodeck.Application.Product;

// The Microsoft Store updates its apps, and refuses the ones that ask for administrator rights in any function.
public sealed record AppEdition(bool IsStorePackage, string CacheFolder)
{
    public const string StoreUpdates = "ms-windows-store://downloadsandupdates";

    public bool UpdatesItself => !IsStorePackage;
    public bool UsesAdministratorRights => !IsStorePackage;
}
