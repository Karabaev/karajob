namespace Karajob.Domain.JobBoards;

public class JobBoard
{
  public Guid Id { get; private set; }
  public string Name { get; private set; }
  public string NormalizedName { get; private set; }
  public string Url { get; private set; }
  public string? Description { get; set; }

  public void Rename(string name)
  {
    throw new NotImplementedException();
  }

  public void SetUrl(string url)
  {
    throw new NotImplementedException();
  }

  public JobBoard(string name, string url)
  {
    throw new NotImplementedException();
  }
}
