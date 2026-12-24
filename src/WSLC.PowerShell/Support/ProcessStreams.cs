using System;
using System.IO;
using System.Management.Automation;
using Microsoft.WSL.Containers;

namespace WSLC.PowerShell.Support;

/// <summary>
/// Stream helpers for WSLC processes. Public because WSLC.Types.ps1xml calls them as code
/// methods: GetInputStream() returns a WinRT stream that script cannot convert to a .NET one.
/// </summary>
public static class ProcessStreams
{
    private const int E_INVALIDARG = unchecked((int)0x80070057);

    /// <summary>
    /// The OpenStandardInput() code method on Microsoft.WSL.Containers.Process.
    /// </summary>
    public static Stream OpenStandardInput(PSObject instance)
    {
        return OpenInput((Process)instance.BaseObject);
    }

    /// <summary>
    /// A started process's standard input as an unbuffered writable stream; disposing it
    /// closes the process's input. The process must have been created with
    /// EnableStandardInput (-Input).
    /// </summary>
    internal static Stream OpenInput(Process process)
    {
        try
        {
            return process.GetInputStream().AsStreamForWrite(0);
        }
        catch (Exception e) when (e.HResult == E_INVALIDARG)
        {
            // Since SDK 3.0 standard input is off unless the process asks for it, and the
            // SDK only says "The parameter is incorrect".
            throw new InvalidOperationException(
                "The process's standard input is not enabled. Create the container or process with -Input.", e);
        }
    }
}
