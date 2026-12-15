namespace Karajob.Domain.Catalogs;

public class Platform(string name) : CatalogEntry(name)
{
  public string? IconUrl => throw new NotImplementedException();

  public void SetIconUrl(string? iconUrl)
  {
    throw new NotImplementedException();
  }
}
