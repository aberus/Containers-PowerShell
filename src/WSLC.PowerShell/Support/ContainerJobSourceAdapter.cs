using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Management.Automation;

namespace WSLC.PowerShell.Support;

/// <summary>
/// Holds the container jobs of a PowerShell session. PowerShell registers it when it imports
/// the module, and needs it to find and remove jobs based on <see cref="Job2"/>.
/// </summary>
public sealed class ContainerJobSourceAdapter : JobSourceAdapter
{
    private const string JobParameter = "Job";

    private readonly ConcurrentDictionary<Guid, Job2> jobs = new();

    public ContainerJobSourceAdapter()
    {
        Name = nameof(ContainerJobSourceAdapter);
    }

    /// <summary>
    /// Adds a job to the session's jobs, for Get-Job and the other job cmdlets.
    /// </summary>
    internal static void Register(JobManager manager, ContainerJob job)
    {
        var definition = new JobDefinition(typeof(ContainerJobSourceAdapter), string.Empty, job.Name);
        manager.NewJob(new JobInvocationInfo(definition, new Dictionary<string, object> { [JobParameter] = job }));
    }

    /// <summary>
    /// Takes the job that <see cref="Register"/> passes; the job already exists by then.
    /// </summary>
    public override Job2 NewJob(JobInvocationInfo specification)
    {
        var job = specification.Parameters
            .SelectMany(parameters => parameters)
            .Where(parameter => parameter.Name == JobParameter)
            .Select(parameter => parameter.Value)
            .OfType<ContainerJob>()
            .FirstOrDefault()
            ?? throw new PSNotSupportedException("Start container jobs with Invoke-ContainerImage or Start-Container.");
        jobs[job.InstanceId] = job;
        return job;
    }

    public override void RemoveJob(Job2 job)
    {
        if (jobs.TryRemove(job.InstanceId, out var removed))
        {
            removed.StopJob();
        }
    }

    public override IList<Job2> GetJobs()
    {
        return Find(_ => true);
    }

    public override IList<Job2> GetJobsByName(string name, bool recurse)
    {
        var pattern = new WildcardPattern(name, WildcardOptions.IgnoreCase);
        return Find(job => pattern.IsMatch(job.Name));
    }

    public override IList<Job2> GetJobsByCommand(string command, bool recurse)
    {
        var pattern = new WildcardPattern(command, WildcardOptions.IgnoreCase);
        return Find(job => pattern.IsMatch(job.Command));
    }

    public override IList<Job2> GetJobsByState(JobState state, bool recurse)
    {
        return Find(job => job.JobStateInfo.State == state);
    }

    public override Job2? GetJobByInstanceId(Guid instanceId, bool recurse)
    {
        return jobs.GetValueOrDefault(instanceId);
    }

    public override Job2? GetJobBySessionId(int id, bool recurse)
    {
        return Find(job => job.Id == id).FirstOrDefault();
    }

    /// <summary>
    /// Container jobs have no properties of their own to filter by.
    /// </summary>
    public override IList<Job2> GetJobsByFilter(Dictionary<string, object> filter, bool recurse)
    {
        return [];
    }

    private IList<Job2> Find(Func<Job2, bool> predicate)
    {
        return jobs.Values.Where(predicate).ToList();
    }
}
