namespace Karajob.Domain.Companies;

public static class JobBoardHosts
{
  private static readonly string[] BuiltIn =
  [
    "linkedin.com", "indeed.com", "glassdoor.com", "hh.ru",
    "greenhouse.io", "lever.co", "ashbyhq.com", "workable.com", "smartrecruiters.com",
  ];

  // A vacancy is often read on a board, and its host must never become the company's own domain.
  public static bool Contains(string domain, IEnumerable<string> catalogHosts)
  {
    return BuiltIn.Concat(catalogHosts).Any(host => domain == host || domain.EndsWith("." + host, StringComparison.Ordinal));
  }
}
