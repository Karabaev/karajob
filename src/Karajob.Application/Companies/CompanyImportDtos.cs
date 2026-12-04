namespace Karajob.Application.Companies;

public enum CompanyImportFormat { Json = 0, Csv = 1 }

public enum CompanyImportOutcome { Created = 0, Updated = 1, Unchanged = 2, Failed = 3 }

public record CompanyImportRow(string? Name, string? Website, string? CareersUrl);

public record CompanyImportRowResult(int RowNumber, string? Name, CompanyImportOutcome Outcome, string? Message);

public record CompanyImportResult(IReadOnlyList<CompanyImportRowResult> Rows)
{
  public int Created => Count(CompanyImportOutcome.Created);
  public int Updated => Count(CompanyImportOutcome.Updated);
  public int Unchanged => Count(CompanyImportOutcome.Unchanged);
  public int Failed => Count(CompanyImportOutcome.Failed);

  private int Count(CompanyImportOutcome outcome)
  {
    return Rows.Count(r => r.Outcome == outcome);
  }
}
