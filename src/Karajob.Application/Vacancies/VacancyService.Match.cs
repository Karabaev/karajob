using Karajob.Application.Common;
using Karajob.Domain.Vacancies;
using Microsoft.EntityFrameworkCore;

namespace Karajob.Application.Vacancies;

public partial class VacancyService
{
  public async Task<VacancyMatchResult> SetMatchAsync(
    Guid vacancyId,
    Guid trackId,
    int score,
    string rationale,
    CancellationToken cancellationToken = default)
  {
    var errors = new Dictionary<string, string>();
    if (score is < 0 or > 100)
    {
      errors[nameof(score)] = localizer["Error.ScoreRange"];
    }

    if (string.IsNullOrWhiteSpace(rationale))
    {
      errors[nameof(rationale)] = localizer["Error.RationaleRequired"];
    }

    await using var db = await dbContextFactory.CreateDbContextAsync(cancellationToken);
    var vacancy = await FindVacancyAsync(db, vacancyId, cancellationToken);

    var created = vacancy.Matches.All(m => m.TrackId != trackId);
    if (created)
    {
      var tracksError = await FindTracksErrorAsync(db, [trackId], vacancy, vacancy.RoleId, cancellationToken);
      if (tracksError is not null)
      {
        errors[nameof(trackId)] = tracksError;
      }
    }

    if (errors.Count > 0)
    {
      throw new ValidationFailedException(errors);
    }

    var trackName = await db.Tracks.AsNoTracking()
      .Where(t => t.Id == trackId)
      .Select(t => t.Name)
      .FirstAsync(cancellationToken);
    var trimmed = rationale.Trim();
    vacancy.SetMatch(trackId, score, trimmed, MatchAuthor.Ai);
    await db.SaveChangesAsync(cancellationToken);
    return new VacancyMatchResult(vacancy.Id, trackId, trackName, score, trimmed, MatchAuthor.Ai, created);
  }
}
