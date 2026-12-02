using Karajob.Domain.Companies;
using Karajob.Domain.Vacancies;

namespace Karajob.Tests.Domain.Vacancies;

public class VacancyExternalIdTests
{
  private static readonly DateTime Now = new(2026, 11, 12, 10, 0, 0, DateTimeKind.Utc);

  private static Vacancy Create() => new(Guid.NewGuid(), "https://example.com/jobs/1", VacancySource.Manual, Now);

  [Fact]
  public void Ctor_Default_HasNoExternalId()
  {
    var vacancy = Create();

    Assert.Null(vacancy.ExternalProvider);
    Assert.Null(vacancy.ExternalPostingId);
  }

  [Fact]
  public void SetExternalId_Valid_SetsProviderAndPostingId()
  {
    var vacancy = Create();

    vacancy.SetExternalId(AtsProvider.Greenhouse, "4012345");

    Assert.Equal(AtsProvider.Greenhouse, vacancy.ExternalProvider);
    Assert.Equal("4012345", vacancy.ExternalPostingId);
  }

  [Fact]
  public void SetExternalId_PostingIdWithSpaces_IsTrimmed()
  {
    var vacancy = Create();

    vacancy.SetExternalId(AtsProvider.Lever, "  abc-123  ");

    Assert.Equal("abc-123", vacancy.ExternalPostingId);
  }

  [Fact]
  public void SetExternalId_MixedCasePostingId_PreservesCase()
  {
    var vacancy = Create();

    vacancy.SetExternalId(AtsProvider.Workable, "A1B2C3");

    Assert.Equal("A1B2C3", vacancy.ExternalPostingId);
  }

  [Fact]
  public void SetExternalId_CalledTwice_ReplacesPrevious()
  {
    var vacancy = Create();
    vacancy.SetExternalId(AtsProvider.Lever, "one");

    vacancy.SetExternalId(AtsProvider.Ashby, "two");

    Assert.Equal(AtsProvider.Ashby, vacancy.ExternalProvider);
    Assert.Equal("two", vacancy.ExternalPostingId);
  }

  [Fact]
  public void SetExternalId_UndefinedProvider_Throws()
  {
    var vacancy = Create();

    Assert.Throws<ArgumentOutOfRangeException>(() => vacancy.SetExternalId((AtsProvider)99, "123"));
  }

  [Theory]
  [InlineData("")]
  [InlineData("   ")]
  [InlineData(null)]
  public void SetExternalId_BlankPostingId_Throws(string? postingId)
  {
    var vacancy = Create();

    Assert.ThrowsAny<ArgumentException>(() => vacancy.SetExternalId(AtsProvider.Lever, postingId!));
  }
}
