using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Management.Automation;
using System.Management.Automation.Language;
using WSLC.PowerShell.Support;

namespace WSLC.PowerShell.Cmdlets;

/// <summary>
/// Completes network names and ids from the session's network list. Only a session already
/// running in this process is asked, so tab completion never starts one.
/// </summary>
public class NetworkArgumentCompleter : IArgumentCompleter
{
    /// <summary>
    /// Returns the completions that start with the text typed so far.
    /// </summary>
    public IEnumerable<CompletionResult> CompleteArgument(string commandName,
                                                          string parameterName,
                                                          string wordToComplete,
                                                          CommandAst commandAst,
                                                          IDictionary fakeBoundParameters)
    {
        var sessionName = fakeBoundParameters?["SessionName"] as string ?? WslcRuntime.DefaultSessionName;
        if (!WslcRuntime.TryGetSession(sessionName, out var session) || session is null)
        {
            return [];
        }

        // Only names for -Name, and names alone until something is typed; every other
        // parameter takes either.
        return session.GetNetworks()
            .SelectMany(network => parameterName == "Name" || wordToComplete.Length == 0
                ? [network.Name]
                : new[] { network.Name, network.Id })
            .Where(value => value.StartsWith(wordToComplete, StringComparison.CurrentCultureIgnoreCase))
            .OrderBy(value => value, StringComparer.OrdinalIgnoreCase)
            .Select(value => new CompletionResult(value, value, CompletionResultType.Text, value));
    }
}
