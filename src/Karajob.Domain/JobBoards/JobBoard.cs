using System.Diagnostics.CodeAnalysis;
using Karajob.Domain.Common;
using Karajob.Domain.Normalization;

namespace Karajob.Domain.JobBoards;

public class JobBoard
{
  public Guid Id { get; private set; }
  public string Name { get; private set; }
  public string NormalizedName { get; private set; }
  public string Url { get; private set; }
  public string? Description { get; set; }
  public string? FeedUrl { get; private set; }
  public bool RequiresPaidSubscription { get; set; }

  [MemberNotNull(nameof(Name), nameof(NormalizedName))]
  public void Rename(string name)
  {
    var trimmed = Require.NotBlank(name);
    NormalizedName = Normalize.Alias(trimmed);
    Name = trimmed;
  }

  [MemberNotNull(nameof(Url))]
  public void SetUrl(string url)
  {
    Url = Normalize.WebUrl(url);
  }

  public void SetFeedUrl(string? feedUrl)
  {
    FeedUrl = string.IsNullOrWhiteSpace(feedUrl) ? null : Normalize.WebUrl(feedUrl);
  }

  public JobBoard(string name, string url)
  {
    Id = Guid.CreateVersion7();
    Rename(name);
    SetUrl(url);
  }
}
