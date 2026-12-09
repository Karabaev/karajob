using Karajob.Application.Common;
using Karajob.Application.Persistence;
using Karajob.Domain.Vacancies;

namespace Karajob.Application.Vacancies;

public partial class VacancyService
{
  public async Task<VacancyMoveResult> MoveVacancyAsync(
    Guid vacancyId,
    VacancyMoveInput input,
    CancellationToken cancellationToken = default)
  {
    await using var db = await dbContextFactory.CreateDbContextAsync(cancellationToken);
    var vacancy = await FindVacancyAsync(db, vacancyId, cancellationToken);
    var from = vacancy.Stage;
    var target = input.Target;
    if (!Enum.IsDefined(target) || input.Outcome is { } outcomeValue && !Enum.IsDefined(outcomeValue)
      || input.Reason is { } reasonValue && !Enum.IsDefined(reasonValue))
    {
      throw Failure(localizer["Error.ValueInvalid"]);
    }

    if (target == VacancyStage.Applied)
    {
      throw Failure(localizer["Error.MoveToAppliedViaDialog"]);
    }

    if (!VacancyStageRules.CanMove(from, target))
    {
      throw Failure(localizer["Error.MoveInvalid"]);
    }

    var entersBoard = from is VacancyStage.Inbox or VacancyStage.Dismissed && target is not (VacancyStage.Inbox or VacancyStage.Dismissed);
    if (input.TrackIds is { Count: > 0 } && !entersBoard)
    {
      throw Failure(localizer["Error.TrackIdsNotApplicable"]);
    }

    if (!string.IsNullOrWhiteSpace(input.Comment) && target != VacancyStage.Dismissed)
    {
      throw Failure(localizer["Error.CommentNotApplicable"]);
    }

    var now = timeProvider.GetUtcNow().UtcDateTime;
    try
    {
      switch (target)
      {
        case VacancyStage.Dismissed:
          var reason = input.Reason ?? throw Failure(localizer["Error.DismissReasonRequired"]);
          vacancy.Dismiss(reason, BlankToNull(input.Comment), now);
          break;
        case VacancyStage.Closed:
          var outcome = input.Outcome ?? throw Failure(localizer["Error.OutcomeRequired"]);
          vacancy.Close(outcome, now);
          break;
        case VacancyStage.Inbox:
          vacancy.MoveTo(target, now);
          break;
        default:
          await MatchTracksForBoardAsync(db, vacancy, input, cancellationToken);
          if (from == VacancyStage.Closed)
          {
            vacancy.Reopen(target, now);
          }
          else
          {
            vacancy.MoveTo(target, now);
          }

          break;
      }
    }
    catch (StageTransitionException)
    {
      throw Failure(localizer["Error.MoveInvalid"]);
    }

    await db.SaveChangesAsync(cancellationToken);
    return new VacancyMoveResult(vacancy.Id, from, vacancy.Stage);
  }

  private async Task MatchTracksForBoardAsync(
    IKarajobDbContext db,
    Vacancy vacancy,
    VacancyMoveInput input,
    CancellationToken cancellationToken)
  {
    if (vacancy.Stage is not (VacancyStage.Inbox or VacancyStage.Dismissed)) return;

    var ids = input.TrackIds?.Distinct().ToList() ?? [];
    if (ids.Count == 0)
    {
      if (vacancy.Matches.Count == 0)
      {
        throw new ValidationFailedException(new Dictionary<string, string> { [nameof(VacancyInput.TrackIds)] = localizer["Error.TrackRequired"] });
      }

      return;
    }

    var error = await FindTracksErrorAsync(db, ids, vacancy, vacancy.RoleId, cancellationToken);
    if (error is not null)
    {
      throw new ValidationFailedException(new Dictionary<string, string> { [nameof(VacancyInput.TrackIds)] = error });
    }

    ReplaceMatches(vacancy, ids);
  }
}
