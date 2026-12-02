using System.Net;
using System.Text.Json;
using Karajob.Application.Scanning;
using Karajob.Domain.Companies;
using Microsoft.Extensions.Logging;

namespace Karajob.Infrastructure.Scanning;

public abstract class AtsClientBase(HttpClient http, ILogger logger) : IAtsClient
{
  protected const int MaxPages = 50;

  private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

  public abstract AtsProvider Provider { get; }

  public async Task<AtsBoardResult> FetchPostingsAsync(AtsBoard board, CancellationToken cancellationToken = default)
  {
    try
    {
      return AtsBoardResult.Ok(await FetchAsync(board, cancellationToken));
    }
    catch (AtsFetchException ex)
    {
      logger.LogWarning("{Provider} board {Slug} not scanned: {Error} {Detail}", board.Provider, board.Slug, ex.Error, ex.Message);
      return AtsBoardResult.Failed(ex.Error, ex.Message);
    }
  }

  protected abstract Task<IReadOnlyList<AtsPosting>> FetchAsync(AtsBoard board, CancellationToken cancellationToken);

  protected async Task<T> GetJsonAsync<T>(string url, CancellationToken cancellationToken)
  {
    try
    {
      using var response = await http.GetAsync(url, cancellationToken);
      if (response.StatusCode == HttpStatusCode.NotFound) throw new AtsFetchException(AtsFetchError.NotFound, $"404 from {url}");
      if (!response.IsSuccessStatusCode) throw new AtsFetchException(AtsFetchError.HttpError, $"{(int)response.StatusCode} from {url}");

      await using var body = await response.Content.ReadAsStreamAsync(cancellationToken);
      return await JsonSerializer.DeserializeAsync<T>(body, JsonOptions, cancellationToken)
        ?? throw new AtsFetchException(AtsFetchError.InvalidResponse, $"Empty JSON from {url}");
    }
    catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
    {
      throw new AtsFetchException(AtsFetchError.Timeout, $"Timed out on {url}");
    }
    catch (HttpRequestException ex)
    {
      throw new AtsFetchException(AtsFetchError.HttpError, ex.Message);
    }
    catch (JsonException ex)
    {
      throw new AtsFetchException(AtsFetchError.InvalidResponse, ex.Message);
    }
  }

  protected void LogPageCapReached(AtsBoard board, int postings)
  {
    logger.LogWarning("{Provider} board {Slug} stopped at {MaxPages} pages with {Count} postings; the rest is not scanned", board.Provider, board.Slug, MaxPages, postings);
  }

  protected static string Escape(string slug)
  {
    return Uri.EscapeDataString(slug);
  }

  // Postings without an id, a title or a link cannot become a vacancy, so they are skipped.
  protected static AtsPosting? Posting(string? id, string? title, string? url, string? location, bool isRemote, string? description, DateTime? publishedAt)
  {
    if (string.IsNullOrWhiteSpace(id) || string.IsNullOrWhiteSpace(title) || string.IsNullOrWhiteSpace(url)) return null;

    return new AtsPosting(id.Trim(), title.Trim(), url.Trim(), BlankToNull(location), isRemote, description, publishedAt);
  }

  protected static string? JoinLocation(params string?[] parts)
  {
    return BlankToNull(string.Join(", ", parts.Where(p => !string.IsNullOrWhiteSpace(p)).Select(p => p!.Trim()).Distinct()));
  }

  protected static bool MentionsRemote(string? text)
  {
    return text?.Contains("remote", StringComparison.OrdinalIgnoreCase) == true;
  }

  protected static DateTime? ToUtc(DateTimeOffset? value)
  {
    return value?.UtcDateTime;
  }

  private static string? BlankToNull(string? value)
  {
    return string.IsNullOrWhiteSpace(value) ? null : value.Trim();
  }

  protected class AtsFetchException(AtsFetchError error, string message) : Exception(message)
  {
    public AtsFetchError Error { get; } = error;
  }
}
