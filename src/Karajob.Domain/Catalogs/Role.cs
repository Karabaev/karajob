namespace Karajob.Domain.Catalogs;

public class Role(string name) : CatalogEntry(name)
{
  public const int GroupMaxLength = 100;

  public string? Group { get; private set; }
  public string? NormalizedGroup { get; private set; }

  public void SetGroup(string? group)
  {
    throw new NotImplementedException();
  }
}
