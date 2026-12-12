namespace BookTranslator.Core.Jobs;

/// <summary>What the project pages need to know of the jobs: is one running for the project, and drop its queue entry.</summary>
public interface IProjectJobs
{
    bool IsBusyWith(string slug);

    /// <summary>The project is gone, so its entry goes too.</summary>
    void Forget(string slug);
}

public static class ProjectJobsExtensions
{
    /// <summary>The one place of the refusal: a project's job running blocks changes to the project.</summary>
    public static void EnsureIdle(this IProjectJobs jobs, string slug)
    {
        if (jobs.IsBusyWith(slug)) throw new InvalidOperationException("A job is running for this project.");
    }
}
