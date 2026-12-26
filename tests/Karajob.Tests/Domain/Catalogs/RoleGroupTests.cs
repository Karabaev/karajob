using Karajob.Domain.Catalogs;

namespace Karajob.Tests.Domain.Catalogs;

public class RoleGroupTests
{
  [Fact]
  public void Ctor_NewRole_HasNoGroup()
  {
    var role = new Role("Gameplay Programmer");

    Assert.Null(role.Group);
    Assert.Null(role.NormalizedGroup);
  }

  [Fact]
  public void SetGroup_PaddedValue_StoresTrimmedGroup()
  {
    var role = new Role("Gameplay Programmer");

    role.SetGroup("  Gameplay  ");

    Assert.Equal("Gameplay", role.Group);
  }

  [Fact]
  public void SetGroup_MixedCaseAndInnerWhitespace_NormalizesGroup()
  {
    var role = new Role("Gameplay Programmer");

    role.SetGroup("  Game   Play ");

    Assert.Equal("Game   Play", role.Group);
    Assert.Equal("game play", role.NormalizedGroup);
  }

  [Theory]
  [InlineData(null)]
  [InlineData("")]
  [InlineData("   ")]
  public void SetGroup_NullOrBlank_ClearsGroup(string? group)
  {
    var role = new Role("Gameplay Programmer");
    role.SetGroup("Gameplay");

    role.SetGroup(group);

    Assert.Null(role.Group);
    Assert.Null(role.NormalizedGroup);
  }
}
