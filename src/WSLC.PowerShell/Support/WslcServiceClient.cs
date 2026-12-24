using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Text;
using Microsoft.WSL.Containers;

namespace WSLC.PowerShell.Support;

/// <summary>
/// A container as the WSLC service lists it.
/// </summary>
internal sealed record ServiceContainerEntry(string Name, string Id, string Image, ContainerState State, string Status);

/// <summary>
/// Lists a session's containers through the WSLC service's own COM API, the one the wslc CLI
/// uses (IWSLCSessionManager::OpenSessionByName, then IWSLCSession::ListContainers): the SDK
/// can open a container but cannot enumerate them.
/// </summary>
/// <remarks>
/// That API is internal to WSL and unversioned. Between 2.9.9 and 3.0.0 ListContainers moved
/// one vtable slot and WSLCContainerEntry changed layout under the same IIDs, so calling it
/// against a service whose layout has not been checked could invoke the wrong method. The
/// definitions below are transcribed from src/windows/service/inc/wslc.idl at tag 3.1.0
/// (the parts used here are identical since 3.0.0), and the client refuses any service outside
/// the 3.0.x to 3.1.x range.
/// </remarks>
internal static class WslcServiceClient
{
    private const uint VerifiedMajor = 3;
    private const uint MaxVerifiedMinor = 1;

    private static readonly Guid CLSID_WSLCSessionManager = new("a9b7a1b9-0671-405c-95f1-e0612cb4ce8f");

    private const int WSLC_E_SESSION_NOT_FOUND = unchecked((int)0x8004060F);
    private const uint WSLCListContainersFlagsAll = 1;
    private const int NoLimit = -1;

    private static readonly Lazy<string?> UnsupportedReason = new(CheckServiceVersion);

    /// <summary>
    /// Why listing is unavailable (an unverified service version, or no service at all),
    /// or null when it can be used.
    /// </summary>
    public static string? Unavailable => UnsupportedReason.Value;

    /// <summary>
    /// Lists every container of a running session, including stopped ones and ones created
    /// by other clients. Returns false when listing is unavailable or the session is not
    /// running anywhere; <paramref name="reason"/> then says which.
    /// </summary>
    public static bool TryListContainers(string sessionName, out IReadOnlyList<ServiceContainerEntry> containers, out string? reason)
    {
        containers = [];
        reason = Unavailable;
        if (reason is not null)
        {
            return false;
        }

        var manager = CreateSessionManager();
        IWSLCSession? session = null;
        try
        {
            var hr = manager.OpenSessionByName(sessionName, out session);
            if (hr == WSLC_E_SESSION_NOT_FOUND)
            {
                reason = $"WSLC session '{sessionName}' is not running.";
                return false;
            }

            Marshal.ThrowExceptionForHR(hr);
            ConfigureForImpersonation(session!, typeof(IWSLCSession));

            containers = ListContainers(session!);
            return true;
        }
        finally
        {
            if (session is not null)
            {
                Marshal.ReleaseComObject(session);
            }

            Marshal.ReleaseComObject(manager);
        }
    }

    private static IReadOnlyList<ServiceContainerEntry> ListContainers(IWSLCSession session)
    {
        var options = new WSLCListContainersOptions { Flags = WSLCListContainersFlagsAll, Limit = NoLimit };
        Marshal.ThrowExceptionForHR(session.ListContainers(in options, out var entries, out var count, out var ports, out _));

        var entrySize = Marshal.SizeOf<WSLCContainerEntry>();
        var result = new List<ServiceContainerEntry>((int)count);
        try
        {
            for (var i = 0; i < count; i++)
            {
                var entry = Marshal.PtrToStructure<WSLCContainerEntry>(entries + i * entrySize);
                result.Add(new ServiceContainerEntry(
                    FromFixed(entry.Name),
                    FromFixed(entry.Id),
                    FromFixed(entry.Image),
                    (ContainerState)entry.State,
                    Marshal.PtrToStringUTF8(entry.Status) ?? string.Empty));
            }
        }
        finally
        {
            // The array and each entry's strings are separate CoTaskMem allocations; the port
            // mappings hold no pointers.
            for (var i = 0; i < count; i++)
            {
                var entry = Marshal.PtrToStructure<WSLCContainerEntry>(entries + i * entrySize);
                Marshal.FreeCoTaskMem(entry.Command);
                Marshal.FreeCoTaskMem(entry.Status);
                Marshal.FreeCoTaskMem(entry.Labels);
                Marshal.FreeCoTaskMem(entry.Networks);
                Marshal.FreeCoTaskMem(entry.Mounts);
            }

            Marshal.FreeCoTaskMem(entries);
            Marshal.FreeCoTaskMem(ports);
        }

        return result;
    }

    private static string? CheckServiceVersion()
    {
        IWSLCSessionManager manager;
        try
        {
            manager = CreateSessionManager();
        }
        catch (Exception e)
        {
            return $"The WSLC service could not be reached: {e.Message}";
        }

        try
        {
            Marshal.ThrowExceptionForHR(manager.GetVersion(out var version));
            return version.Major == VerifiedMajor && version.Minor <= MaxVerifiedMinor
                ? null
                : $"Listing containers relies on an internal WSL API verified only for WSL {VerifiedMajor}.0.x to {VerifiedMajor}.{MaxVerifiedMinor}.x, and this is WSL {version.Major}.{version.Minor}.{version.Revision}.";
        }
        catch (Exception e)
        {
            return $"The WSLC service version could not be read: {e.Message}";
        }
        finally
        {
            Marshal.ReleaseComObject(manager);
        }
    }

    private static IWSLCSessionManager CreateSessionManager()
    {
        var iid = typeof(IWSLCSessionManager).GUID;
        Marshal.ThrowExceptionForHR(NativeMethods.CoCreateInstance(
            CLSID_WSLCSessionManager, IntPtr.Zero, NativeMethods.CLSCTX_LOCAL_SERVER, iid, out var instance));

        var manager = (IWSLCSessionManager)instance;
        ConfigureForImpersonation(manager, typeof(IWSLCSessionManager));
        return manager;
    }

    /// <summary>
    /// Lets the service impersonate the caller, with dynamic cloaking, as the CLI's
    /// ConfigureForCOMImpersonation does: the service checks the session against the
    /// caller's token.
    /// </summary>
    private static void ConfigureForImpersonation(object instance, Type interfaceType)
    {
        var proxy = Marshal.GetComInterfaceForObject(instance, interfaceType);
        try
        {
            Marshal.ThrowExceptionForHR(NativeMethods.CoQueryProxyBlanket(
                proxy, out var authnSvc, out var authzSvc, IntPtr.Zero, out var authnLevel, IntPtr.Zero, IntPtr.Zero, out var capabilities));

            capabilities &= ~NativeMethods.EOAC_STATIC_CLOAKING;
            capabilities |= NativeMethods.EOAC_DYNAMIC_CLOAKING;
            Marshal.ThrowExceptionForHR(NativeMethods.CoSetProxyBlanket(
                proxy, authnSvc, authzSvc, IntPtr.Zero, authnLevel, NativeMethods.RPC_C_IMP_LEVEL_IMPERSONATE, IntPtr.Zero, capabilities));
        }
        finally
        {
            Marshal.Release(proxy);
        }
    }

    private static string FromFixed(byte[] buffer)
    {
        var length = Array.IndexOf(buffer, (byte)0);
        return Encoding.UTF8.GetString(buffer, 0, length < 0 ? buffer.Length : length);
    }

    #region wslc.idl (tag 3.1.0)

    [StructLayout(LayoutKind.Sequential)]
    private struct WSLCVersion
    {
        public uint Major;
        public uint Minor;
        public uint Revision;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct WSLCListContainersOptions
    {
        public uint Flags;
        public int Limit;
        public IntPtr Filters;
        public uint FiltersCount;
    }

    // 664 bytes on x64 and arm64, as MIDL lays it out.
    [StructLayout(LayoutKind.Sequential)]
    private struct WSLCContainerEntry
    {
        [MarshalAs(UnmanagedType.ByValArray, SizeConst = 256)] // WSLC_MAX_CONTAINER_NAME_LENGTH + 1
        public byte[] Name;

        [MarshalAs(UnmanagedType.ByValArray, SizeConst = 256)] // WSLC_MAX_IMAGE_NAME_LENGTH + 1
        public byte[] Image;

        public IntPtr Command;
        public IntPtr Status;
        public IntPtr Labels;
        public IntPtr Networks;
        public IntPtr Mounts;

        [MarshalAs(UnmanagedType.ByValArray, SizeConst = 65)] // WSLC_CONTAINER_ID_LENGTH + 1
        public byte[] Id;

        public long StateChangedAt;
        public long CreatedAt;
        public long SizeRw;
        public long SizeRootFs;
        public uint LocalVolumes;
        public int State; // WSLCContainerState, the same values as ContainerState
    }

    // Slots this module never calls are declared only to keep the vtable in order.
    [ComImport]
    [Guid("82A7ABC8-6B50-43FC-AB96-15FBBE7E8760")]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IWSLCSessionManager
    {
        [PreserveSig] int GetVersion(out WSLCVersion version);
        [PreserveSig] int CreateSession();
        [PreserveSig] int EnterSession();
        [PreserveSig] int ListSessions();
        [PreserveSig] int OpenSession();
        [PreserveSig] int OpenSessionByName([MarshalAs(UnmanagedType.LPWStr)] string displayName, out IWSLCSession session);
    }

    [ComImport]
    [Guid("EF0661E4-6364-40EA-B433-E2FDF11F3519")]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IWSLCSession
    {
        [PreserveSig] int GetId();
        [PreserveSig] int GetDisplayName();
        [PreserveSig] int GetState();
        [PreserveSig] int GetTerminationEvent();
        [PreserveSig] int GetTerminationReason();
        [PreserveSig] int GetEvents();
        [PreserveSig] int PullImage();
        [PreserveSig] int BuildImage();
        [PreserveSig] int LoadImage();
        [PreserveSig] int ImportImage();
        [PreserveSig] int SaveImage();
        [PreserveSig] int SaveImages();
        [PreserveSig] int ListImages();
        [PreserveSig] int DeleteImage();
        [PreserveSig] int TagImage();
        [PreserveSig] int InspectImage();
        [PreserveSig] int PruneImages();
        [PreserveSig] int CreateContainer();
        [PreserveSig] int OpenContainer();
        [PreserveSig] int ListContainers(in WSLCListContainersOptions options, out IntPtr containers, out uint count, out IntPtr ports, out uint portsCount);
    }

    #endregion

    private static class NativeMethods
    {
        public const uint CLSCTX_LOCAL_SERVER = 0x4;
        public const uint RPC_C_IMP_LEVEL_IMPERSONATE = 3;
        public const uint EOAC_STATIC_CLOAKING = 0x20;
        public const uint EOAC_DYNAMIC_CLOAKING = 0x40;

        [DllImport("ole32.dll")]
        public static extern int CoCreateInstance(
            in Guid clsid, IntPtr outer, uint context, in Guid iid, [MarshalAs(UnmanagedType.IUnknown)] out object instance);

        [DllImport("ole32.dll")]
        public static extern int CoQueryProxyBlanket(
            IntPtr proxy, out uint authnSvc, out uint authzSvc, IntPtr serverPrincipalName, out uint authnLevel,
            IntPtr impLevel, IntPtr authInfo, out uint capabilities);

        [DllImport("ole32.dll")]
        public static extern int CoSetProxyBlanket(
            IntPtr proxy, uint authnSvc, uint authzSvc, IntPtr serverPrincipalName, uint authnLevel,
            uint impLevel, IntPtr authInfo, uint capabilities);
    }
}
