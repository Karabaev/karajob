namespace Karajob.Application.Scanning;

// The schema.org JobPosting of a vacancy page. Description is Markdown.
public record JobPostingPage(string? Title, string? CompanyName, string? CompanyWebsite, string? Description, bool IsRemote);

public interface IJobPostingPageReader
{
  // Null when the page cannot be read or carries no JobPosting: the caller falls back to the feed entry.
  Task<JobPostingPage?> ReadAsync(string url, CancellationToken cancellationToken = default);
}
