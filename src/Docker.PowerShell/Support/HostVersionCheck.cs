using System;
using System.Management.Automation;

namespace Docker.PowerShell.Support;

/// <summary>
/// Stops the module from loading on PowerShell 6.0 to 7.5. Docker.DotNet needs
/// System.Text.Json 10; those versions ship an older one, which wins over the copy next to
/// the module, so nearly every cmdlet would fail with an assembly load error. Windows
/// PowerShell ships none and uses the module's copy. The manifest can only state a single
/// minimum version, hence the check here.
/// </summary>
public sealed class HostVersionCheck : IModuleAssemblyInitializer
{
    private static readonly Version FirstCoreVersion = new(6, 0);
    private static readonly Version MinimumCoreVersion = new(7, 6);

    /// <summary>
    /// Runs when the module is imported; throwing makes the import fail.
    /// </summary>
    public void OnImport()
    {
        // Follows the PowerShell version, except in Windows PowerShell, where it is 3.0.
        var version = typeof(PSObject).Assembly.GetName().Version;
        if (version >= FirstCoreVersion && version < MinimumCoreVersion)
        {
            throw new PSNotSupportedException(
                $"The Docker module requires Windows PowerShell 5.1 or PowerShell {MinimumCoreVersion} or later. This is PowerShell {version.ToString(2)}.");
        }
    }
}
