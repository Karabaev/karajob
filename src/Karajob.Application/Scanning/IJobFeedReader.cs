namespace Karajob.Application.Scanning;

public interface IJobFeedReader
{
  // A feed that cannot be read is a failed result, not an exception, like an ATS board.
  Task<JobFeedResult> ReadAsync(string feedUrl, CancellationToken cancellationToken = default);
}
