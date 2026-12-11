using Karajob.Application.Vacancies;
using Karajob.Tests.Infrastructure.Persistence;

namespace Karajob.Tests.Application.Vacancies;

public class VacancyServiceDescriptionTests : VacancyServiceFixture
{
  [Fact]
  public async Task QuickAddAsync_DescriptionWithWhitespace_StoresTrimmedDescription()
  {
    var result = await Service.QuickAddAsync(new QuickAddInput(DefaultUrl, null, Description: "  We make games.\n\nJoin us.  "));

    Assert.Equal("We make games.\n\nJoin us.", (await LoadAsync(result.VacancyId)).Description);
  }

  [Theory]
  [InlineData(null)]
  [InlineData("")]
  [InlineData("   ")]
  public async Task QuickAddAsync_BlankDescription_StoresNullDescription(string? description)
  {
    var result = await Service.QuickAddAsync(new QuickAddInput(DefaultUrl, null, Description: description));

    Assert.Null((await LoadAsync(result.VacancyId)).Description);
  }

  [Fact]
  public async Task QuickAddAsync_ExistingUrlWithDescription_ChangesNothing()
  {
    var first = await Service.QuickAddAsync(new QuickAddInput(DefaultUrl, null));

    var second = await Service.QuickAddAsync(new QuickAddInput(DefaultUrl, null, Description: "New text"));

    Assert.True(second.AlreadyExisted);
    Assert.Null((await LoadAsync(first.VacancyId)).Description);
  }

  [Fact]
  public async Task FindByUrlAsync_VacancyWithDescription_HasDescriptionIsTrue()
  {
    await Service.CreateAsync(Input(description: "We make games."));

    var found = await Service.FindByUrlAsync(DefaultUrl);

    Assert.True(found!.HasDescription);
  }

  [Theory]
  [InlineData(null)]
  [InlineData("")]
  [InlineData("   ")]
  public async Task FindByUrlAsync_VacancyWithBlankDescription_HasDescriptionIsFalse(string? description)
  {
    var id = (await Service.CreateAsync(Input())).Id;
    await MutateAsync(id, v => v.Description = description);

    var found = await Service.FindByUrlAsync(DefaultUrl);

    Assert.False(found!.HasDescription);
  }

  [Theory]
  [InlineData(null)]
  [InlineData("")]
  [InlineData("   ")]
  public async Task AddDescriptionIfEmptyAsync_BlankStoredDescription_SavesTrimmedAndReturnsTrue(string? stored)
  {
    var id = (await Service.CreateAsync(Input())).Id;
    await MutateAsync(id, v => v.Description = stored);

    var added = await Service.AddDescriptionIfEmptyAsync(id, "  We make games.  ");

    Assert.True(added);
    Assert.Equal("We make games.", (await LoadAsync(id)).Description);
  }

  [Theory]
  [InlineData(null)]
  [InlineData("")]
  [InlineData("   ")]
  public async Task AddDescriptionIfEmptyAsync_BlankGivenDescription_ReturnsFalseAndChangesNothing(string? description)
  {
    var id = (await Service.CreateAsync(Input())).Id;

    var added = await Service.AddDescriptionIfEmptyAsync(id, description);

    Assert.False(added);
    Assert.Null((await LoadAsync(id)).Description);
  }

  [Fact]
  public async Task AddDescriptionIfEmptyAsync_VacancyWithDescription_ReturnsFalseAndKeepsIt()
  {
    var id = (await Service.CreateAsync(Input(description: "Original"))).Id;

    var added = await Service.AddDescriptionIfEmptyAsync(id, "Replacement");

    Assert.False(added);
    Assert.Equal("Original", (await LoadAsync(id)).Description);
  }

  [Fact]
  public async Task AddDescriptionIfEmptyAsync_AnotherUsersVacancy_ThrowsKeyNotFoundAndChangesNothing()
  {
    var id = (await Service.CreateAsync(Input())).Id;
    var other = await PersistenceFixtures.AddUserAsync(Database);

    await Assert.ThrowsAsync<KeyNotFoundException>(() => ServiceFor(other.Id).AddDescriptionIfEmptyAsync(id, "Text"));

    Assert.Null((await LoadAsync(id)).Description);
  }

  [Fact]
  public async Task AddDescriptionIfEmptyAsync_UnknownVacancy_ThrowsKeyNotFound()
  {
    await Assert.ThrowsAsync<KeyNotFoundException>(() => Service.AddDescriptionIfEmptyAsync(Guid.NewGuid(), "Text"));
  }
}
