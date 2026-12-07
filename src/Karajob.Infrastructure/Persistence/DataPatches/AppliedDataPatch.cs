namespace Karajob.Infrastructure.Persistence.DataPatches;

public class AppliedDataPatch
{
  public int Number { get; private set; }
  public string Name { get; private set; }
  public DateTime AppliedAt { get; private set; }

  public AppliedDataPatch(int number, string name, DateTime appliedAt)
  {
    Number = number;
    Name = name;
    AppliedAt = appliedAt;
  }
}
