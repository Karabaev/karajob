namespace Karajob.Domain.Companies;

public record AtsBoard
{
  public AtsProvider Provider { get; }
  public string Slug { get; }

  public static AtsBoard? Detect(string? url)
  {
    throw new NotImplementedException();
  }

  public AtsBoard(AtsProvider provider, string slug)
  {
    throw new NotImplementedException();
  }
}
