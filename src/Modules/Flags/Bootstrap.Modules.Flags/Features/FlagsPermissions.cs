using Bootstrap.BuildingBlocks.Authorization;

namespace Bootstrap.Modules.Flags.Features;

/// <summary>Who may read and change the flags from the admin screen.</summary>
internal static class FlagsPermissions
{
    public static readonly Permission Manage = new("flags.manage", "Read and change the feature flags of the catalog.", Roles.Admin);
}
