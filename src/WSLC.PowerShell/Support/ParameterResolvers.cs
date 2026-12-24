using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.WSL.Containers;

namespace WSLC.PowerShell.Support;

internal static class ParameterResolvers
{
    /// <summary>
    /// Uses either the list of container objects, or opens the list of names/ids from the
    /// session.
    /// </summary>
    /// <param name="containers">The list of container objects to use.</param>
    /// <param name="idsOrNames">The list of container names or ids.</param>
    /// <param name="session">
    /// The session to open names/ids from. A factory, enumerated lazily, so that resolving
    /// container objects never starts a session.
    /// </param>
    /// <returns>The containers to process.</returns>
    internal static IEnumerable<Container> GetContainers(
        Container[]? containers,
        string[]? idsOrNames,
        Func<Session> session)
    {
        if (idsOrNames is { Length: > 0 })
        {
            return idsOrNames.Select(idOrName => WslcRuntime.GetContainer(idOrName, session));
        }

        return containers ?? [];
    }

    /// <summary>
    /// Pairs each container with the text naming it in -WhatIf output and prompts, and the
    /// resolver producing it. A caller who typed a name gave us the readable form already,
    /// so nothing is opened until ShouldProcess has agreed to the change.
    /// </summary>
    /// <param name="containers">The list of container objects to use.</param>
    /// <param name="idsOrNames">The list of container names or ids.</param>
    /// <param name="session">The session to open names/ids from.</param>
    /// <returns>The containers to process, each with a description.</returns>
    internal static IEnumerable<(string Description, Func<Container> Resolve)> GetContainerTargets(
        Container[]? containers,
        string[]? idsOrNames,
        Func<Session> session)
    {
        if (idsOrNames is { Length: > 0 })
        {
            return idsOrNames.Select(idOrName =>
                (idOrName, (Func<Container>)(() => WslcRuntime.GetContainer(idOrName, session))));
        }

        return (containers ?? []).Select(container =>
            (Describe(container), (Func<Container>)(() => container)));
    }

    /// <summary>
    /// Names the single container a cmdlet was given, preferring the name the caller typed.
    /// </summary>
    /// <param name="container">The container object to use.</param>
    /// <param name="idOrName">The container name or id.</param>
    /// <returns>Text identifying the container to a person.</returns>
    internal static string DescribeContainer(Container? container, string? idOrName)
    {
        return string.IsNullOrEmpty(idOrName) ? Describe(container!) : idOrName!;
    }

    /// <summary>
    /// Names a container by its name and short id, so a prompt does not read as a
    /// 64 character hash.
    /// </summary>
    private static string Describe(Container container)
    {
        var name = WslcRuntime.GetContainerName(container);
        var shortId = Formatter.TruncateId(container.Id);
        return name is null || name == container.Id ? shortId : $"{name} ({shortId})";
    }

    /// <summary>
    /// Uses either the container object, or opens the name/id from the session.
    /// </summary>
    /// <param name="container">The container object to use.</param>
    /// <param name="idOrName">The container name or id.</param>
    /// <param name="session">
    /// The session to open the name/id from. A factory, so resolving a container object never
    /// starts a session.
    /// </param>
    /// <returns>The container to process.</returns>
    internal static Container GetContainer(Container? container, string? idOrName, Func<Session> session)
    {
        if (!string.IsNullOrEmpty(idOrName))
        {
            return WslcRuntime.GetContainer(idOrName!, session);
        }

        return container ?? throw new InvalidOperationException("No container was specified.");
    }

    /// <summary>
    /// Uses either the list of image names/ids, or gets the names from the list of image objects.
    /// </summary>
    /// <param name="images">The list of image objects to get values from.</param>
    /// <param name="idsOrNames">The list of image names or ids.</param>
    /// <returns>The image names to process.</returns>
    internal static IEnumerable<string> GetImageNames(ImageInfo[]? images, string[]? idsOrNames)
    {
        if (idsOrNames is { Length: > 0 })
        {
            return idsOrNames;
        }

        return (images ?? []).Select(i => i.Name);
    }

    /// <summary>
    /// Uses either the list of network ids/names, or gets the ids from the list of network objects.
    /// </summary>
    internal static IEnumerable<string> GetNetworkIds(NetworkInfo[]? networks, string[]? ids)
    {
        return ids is { Length: > 0 } ? ids : (networks ?? []).Select(n => n.Id);
    }

    /// <summary>
    /// Describes a container's connection to a network.
    /// </summary>
    internal static ContainerNetwork CreateContainerNetwork(string name, string[]? aliases, string? ipv4Address, string? ipv6Address)
    {
        var network = new ContainerNetwork(name);
        if (aliases is { Length: > 0 })
        {
            network.Aliases = aliases;
        }

        if (ipv4Address is not null)
        {
            network.IPv4Address = new Windows.Networking.HostName(ipv4Address);
        }

        if (ipv6Address is not null)
        {
            network.IPv6Address = new Windows.Networking.HostName(ipv6Address);
        }

        return network;
    }

    /// <summary>
    /// Determines whether an image matches a user-supplied name, name without tag, or sha256 id prefix.
    /// </summary>
    internal static bool ImageMatches(ImageInfo image, string idOrName)
    {
        if (string.Equals(image.Name, idOrName, StringComparison.OrdinalIgnoreCase) ||
            string.Equals(image.Name, idOrName + ":latest", StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        var sha = GetImageId(image);
        return sha is not null && sha.StartsWith(idOrName, StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>
    /// Gets the sha256 id of an image as a hex string, or null if unavailable.
    /// </summary>
    internal static string? GetImageId(ImageInfo image)
    {
        try
        {
            var buffer = image.Sha256;
            if (buffer is null || buffer.Length == 0)
            {
                return null;
            }

            var bytes = new byte[buffer.Length];
            using var reader = Windows.Storage.Streams.DataReader.FromBuffer(buffer);
            reader.ReadBytes(bytes);
            return Convert.ToHexString(bytes).ToLowerInvariant();
        }
        catch
        {
            return null;
        }
    }
}
