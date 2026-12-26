using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Management.Automation;
using System.Security.Principal;
using System.Threading;
using Microsoft.WSL.Containers;

namespace WSLC.PowerShell.Support;

// https://learn.microsoft.com/en-us/windows/wsl/wsl-container?tabs=csharp
// https://github.com/microsoft/WSL/tree/master/nuget/Microsoft.WSL.Containers
// https://wsl.dev/api-reference/csharp/
// %LocalAppData%\wslc\sessions

internal static class WslcRuntime
{
    // Mirrors the wslc CLI's default-session conventions (WSLCSessionDefaults.h /
    // WSLCSessionManager::ResolveDefaultSessionName): a per-user, elevation-aware
    // name and storage under <LocalAppData>\wslc\sessions\<name>. The CLI's
    // "wslc-cli" prefix is reserved by the service, so this module uses its own base.
    private const string DefaultSessionBaseName = "wslc-pwsh";

    private const string DefaultAdminSessionBaseName = "wslc-pwsh-admin";

    private static readonly string DefaultStorageSubPath = Path.Combine("wslc", "sessions");

    private static readonly Lazy<string> ResolvedDefaultSessionName = new(ResolveDefaultSessionName);

    /// <summary>
    /// The default session name for the current user, qualified with the username and
    /// elevation status (e.g. "wslc-psh-alice", "wslc-psh-admin-alice"), so each user
    /// gets their own default session — the same scheme the wslc CLI's service uses.
    /// </summary>
    public static string DefaultSessionName => ResolvedDefaultSessionName.Value;

    private static string ResolveDefaultSessionName()
    {
        using var identity = WindowsIdentity.GetCurrent();
        var elevated = new WindowsPrincipal(identity).IsInRole(WindowsBuiltInRole.Administrator);
        var baseName = elevated ? DefaultAdminSessionBaseName : DefaultSessionBaseName;
        return $"{baseName}-{Environment.UserName}";
    }

    // The SDK sessions this process started, by name. They cannot be reopened (the SDK has no
    // way to join a running session) and a session ends with its object, so this is the only
    // handle to them. Session has no name of its own, hence the name is kept as the key.
    private static readonly ConcurrentDictionary<string, Session> Sessions = new(StringComparer.OrdinalIgnoreCase);

    public static Session RegisterSession(string name, Session session)
    {
        Sessions[name] = session;
        return session;
    }

    public static Session GetOrCreateDefaultSession()
    {
        return GetOrCreateSession(DefaultSessionName);
    }

    /// <summary>
    /// Returns the session registered under the given name, or creates, starts, and
    /// registers a new one. When <paramref name="settings"/> is null, defaults are used
    /// (storage under the local application data folder).
    /// </summary>
    public static Session GetOrCreateSession(string resolvedName, SessionSettings? settings = null)
    {
        if (TryGetSession(resolvedName, out var existing) && existing is not null)
        {
            return existing;
        }

        if (settings is null)
        {
            var storagePath = GetDefaultStoragePath(resolvedName);
            Directory.CreateDirectory(storagePath);
            settings = new SessionSettings(resolvedName, storagePath);
        }

        var session = new Session(settings);
        session.Start();
        return RegisterSession(resolvedName, session);
    }

    /// <summary>
    /// The storage directory for a session, following the CLI's convention:
    /// &lt;LocalAppData&gt;\wslc\sessions\&lt;name&gt; (the service creates storage.vhdx inside).
    /// </summary>
    public static string GetDefaultStoragePath(string sessionName)
    {
        return Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            DefaultStorageSubPath,
            sessionName);
    }

    public static Session ResolveSession(Session? session, string? name)
    {
        if (session is not null)
        {
            EnsureRegistered(session);
            return session;
        }

        return string.IsNullOrWhiteSpace(name) ? GetOrCreateDefaultSession() : GetSession(name!);
    }

    public static bool TryGetSession(string name, out Session? session)
    {
        return Sessions.TryGetValue(name, out session);
    }

    public static Session GetSession(string name)
    {
        if (!TryGetSession(name, out var session) || session is null)
        {
            throw new InvalidOperationException($"WSLC session '{name}' was not found in the current PowerShell process.");
        }

        return session;
    }

    public static bool RemoveSession(string name, out Session? session)
    {
        return Sessions.TryRemove(name, out session);
    }

    public static Session[] GetSessions()
    {
        return Sessions.Values.ToArray();
    }

    public static string GetSessionName(Session session)
    {
        if (TryGetSessionName(session, out var name))
        {
            return name;
        }

        throw new InvalidOperationException("WSLC session name is not tracked in the current PowerShell process.");
    }

    public static bool TryGetSessionName(Session session, out string name)
    {
        // A process holds a handful of sessions at most, so a scan beats keeping a reverse map.
        foreach (var pair in Sessions)
        {
            if (pair.Value.Equals(session))
            {
                name = pair.Key;
                return true;
            }
        }

        name = string.Empty;
        return false;
    }

    private static void EnsureRegistered(Session session)
    {
        if (!TryGetSessionName(session, out _))
        {
            RegisterSession($"Session-{session.GetHashCode():x8}", session);
        }
    }

    // Containers are not tracked: the service lists them and the SDK opens them on demand. A
    // Container has only an id, so the name and session it was found under are attached to it
    // as note properties. PowerShell keeps those with the object itself, so they follow it
    // through the pipeline and into the format file.
    public const string ContainerNameProperty = "Name";
    public const string ContainerSessionNameProperty = "SessionName";

    /// <summary>
    /// Attaches the name and session a container is known by, for display and prompts.
    /// </summary>
    private static Container Annotate(Container container, string sessionName, string name)
    {
        var properties = PSObject.AsPSObject(container).Properties;
        SetNote(properties, ContainerNameProperty, name);
        SetNote(properties, ContainerSessionNameProperty, sessionName);
        return container;
    }

    private static void SetNote(PSMemberInfoCollection<PSPropertyInfo> properties, string name, string value)
    {
        if (properties[name] is { } existing)
        {
            existing.Value = value;
        }
        else
        {
            properties.Add(new PSNoteProperty(name, value));
        }
    }

    /// <summary>
    /// The name attached to a container, or null for one this module did not create or open.
    /// </summary>
    public static string? GetContainerName(Container container)
    {
        return PSObject.AsPSObject(container).Properties[ContainerNameProperty]?.Value as string;
    }

    /// <summary>
    /// The session attached to a container, or null for one this module did not create or open.
    /// </summary>
    public static string? GetContainerSessionName(Container container)
    {
        return PSObject.AsPSObject(container).Properties[ContainerSessionNameProperty]?.Value as string;
    }

    /// <summary>
    /// Annotates a container this process just created with the name it was given, else the
    /// one the service generated for it, else its id: the name it is listed by.
    /// </summary>
    public static Container AnnotateNewContainer(string sessionName, string? containerName, Container container)
    {
        return Annotate(container, sessionName, containerName ?? FindServiceName(sessionName, container.Id) ?? container.Id);
    }

    /// <summary>
    /// Opens a container by name or id prefix from <paramref name="session"/>, a factory so
    /// that the session is only started once a container is actually needed.
    /// </summary>
    public static Container GetContainer(string nameOrId, Func<Session> session)
    {
        return OpenContainer(session(), nameOrId);
    }

    /// <summary>
    /// Opens a container of the session by name or id prefix. Event output mode is what
    /// Start-Container -Attach and Wait-Container need.
    /// </summary>
    public static Container OpenContainer(Session session, string nameOrId)
    {
        var sessionName = GetSessionName(session);

        Container container;
        try
        {
            container = session.OpenContainer(nameOrId, ProcessOutputMode.Event);
        }
        catch (Exception e) when (IsContainerGone(e))
        {
            throw new InvalidOperationException(
                $"WSLC container '{nameOrId}' was not found in session '{sessionName}'.", e);
        }
        catch (Exception e) when (e.HResult == (int)Error.ContainerPrefixAmbiguous)
        {
            throw new InvalidOperationException(
                $"WSLC container id prefix '{nameOrId}' is ambiguous in session '{sessionName}'.", e);
        }

        // Prefer the container's own name so one opened by id displays it; failing that, the
        // id, unless the caller typed a name.
        var name = FindServiceName(sessionName, container.Id)
            ?? (container.Id.StartsWith(nameOrId, StringComparison.OrdinalIgnoreCase) ? container.Id : nameOrId);

        return Annotate(container, sessionName, name);
    }

    /// <summary>
    /// Starts a container, which may have run before.
    /// </summary>
    public static void StartContainer(Container container)
    {
        // The init process of a container that has exited still holds the handle of that run,
        // and Start() then starts the container but throws instead of attaching to the new
        // run. Closing the process releases the handle and keeps its event handlers. Can go
        // once the SDK does this itself: https://github.com/microsoft/WSL/issues/42522
        if (container.State == ContainerState.Exited)
        {
            container.InitProcess.Dispose();
        }

        container.Start();
    }

    /// <summary>
    /// Whether an SDK error means the container no longer exists: never there, or deleted
    /// (SDK 3.0 reports the latter separately, as ContainerDeleted).
    /// </summary>
    public static bool IsContainerGone(Exception e)
    {
        return e.HResult is (int)Error.ContainerNotFound or (int)Error.ContainerDeleted;
    }

    // Reported once per process, so every Get-Container does not repeat it.
    private static int reportedListingUnavailable;

    /// <summary>
    /// The containers the service lists for <paramref name="sessionName"/>, or for every
    /// session registered in this process plus the default session when it is null, opened
    /// and annotated. Only the default session is started for this, and only when it has
    /// storage from earlier use. Problems go to <paramref name="warn"/>.
    /// </summary>
    public static List<Container> GetContainers(string? sessionName = null, Action<string>? warn = null)
    {
        var containers = new List<Container>();
        if (WslcServiceClient.Unavailable is { } reason)
        {
            if (Interlocked.Exchange(ref reportedListingUnavailable, 1) == 0)
            {
                warn?.Invoke($"{reason} Containers can still be used by name or id, but not listed.");
            }

            return containers;
        }

        foreach (var name in GetListedSessionNames(sessionName))
        {
            AddSessionContainers(name, containers, warn);
        }

        return containers;
    }

    private static void AddSessionContainers(string sessionName, List<Container> containers, Action<string>? warn)
    {
        // Containers are only listed from a running session, and the SDK can only open them
        // through a session of this process: the default one is started, if it has been used
        // before; a named one has to have been created or started here.
        if (!TryGetSession(sessionName, out var session) || session is null)
        {
            if (!string.Equals(sessionName, DefaultSessionName, StringComparison.OrdinalIgnoreCase))
            {
                WarnUnopened(sessionName, "it was not created or started in this PowerShell process", warn);
                return;
            }

            if (!File.Exists(Path.Combine(GetDefaultStoragePath(sessionName), "storage.vhdx")))
            {
                return;
            }

            try
            {
                session = GetOrCreateDefaultSession();
            }
            catch (Exception e)
            {
                // Most often ERROR_ALREADY_EXISTS: another process holds the session, and the
                // SDK has no way to join it.
                WarnUnopened(sessionName, $"it could not be started here: {FirstLine(e.Message)}", warn);
                return;
            }
        }

        if (!WslcServiceClient.TryListContainers(sessionName, out var entries, out var reason))
        {
            warn?.Invoke($"The containers of WSLC session '{sessionName}' could not be listed: {reason}");
            return;
        }

        foreach (var entry in entries)
        {
            Container container;
            try
            {
                container = session.OpenContainer(entry.Id, ProcessOutputMode.Event);
            }
            catch (Exception e) when (IsContainerGone(e))
            {
                // Deleted between listing and opening.
                continue;
            }
            catch (Exception e)
            {
                warn?.Invoke($"WSLC container '{Describe(entry)}' could not be opened in session '{sessionName}': {FirstLine(e.Message)}");
                continue;
            }

            containers.Add(Annotate(container, sessionName, entry.Name.Length > 0 ? entry.Name : entry.Id));
        }
    }

    /// <summary>
    /// The number of containers the service lists for a running session, or null when it
    /// cannot tell.
    /// </summary>
    public static int? CountContainers(string sessionName)
    {
        return WslcServiceClient.TryListContainers(sessionName, out var entries, out _) ? entries.Count : null;
    }

    /// <summary>
    /// The sessions whose containers are listed: the one named, or every session registered
    /// in this process plus the default one.
    /// </summary>
    private static string[] GetListedSessionNames(string? sessionName)
    {
        return sessionName is not null
            ? [sessionName]
            : Sessions.Keys.Append(DefaultSessionName).Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
    }

    /// <summary>
    /// Warns about a session whose containers cannot be opened here, when it is running
    /// elsewhere and actually has some.
    /// </summary>
    private static void WarnUnopened(string sessionName, string why, Action<string>? warn)
    {
        if (WslcServiceClient.TryListContainers(sessionName, out var entries, out _) && entries.Count > 0)
        {
            warn?.Invoke(
                $"WSLC session '{sessionName}' has {entries.Count} container(s) ({string.Join(", ", entries.Select(Describe))}), " +
                $"but they cannot be opened because {why.TrimEnd('.')}.");
        }
    }

    // SDK errors repeat their message on several lines.
    private static string FirstLine(string message)
    {
        return message.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).FirstOrDefault() ?? message;
    }

    private static string Describe(ServiceContainerEntry entry)
    {
        return entry.Name.Length > 0 ? entry.Name : Formatter.TruncateId(entry.Id);
    }

    /// <summary>
    /// The name the service lists for a container, or null when it has none or listing is
    /// unavailable.
    /// </summary>
    private static string? FindServiceName(string sessionName, string containerId)
    {
        if (!WslcServiceClient.TryListContainers(sessionName, out var entries, out _))
        {
            return null;
        }

        var name = entries.FirstOrDefault(e => string.Equals(e.Id, containerId, StringComparison.OrdinalIgnoreCase))?.Name;
        return string.IsNullOrEmpty(name) ? null : name;
    }

    /// <summary>
    /// The container names and ids the service lists for a session, or for every session
    /// registered in this process plus the default one, as far as they are running. Nothing
    /// is started or opened, so this is safe for tab completion.
    /// </summary>
    public static IEnumerable<(string Name, string Id)> GetContainerCandidates(string? sessionName = null)
    {
        return GetListedSessionNames(sessionName)
            .SelectMany(name => WslcServiceClient.TryListContainers(name, out var entries, out _) ? entries : [])
            .Select(e => (Name: e.Name.Length > 0 ? e.Name : e.Id, e.Id))
            .DistinctBy(c => c.Id, StringComparer.OrdinalIgnoreCase);
    }
}
