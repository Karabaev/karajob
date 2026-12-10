using Karajob.Application.Common;
using Karajob.Application.Users;
using Karajob.Domain.Users;
using Karajob.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Karajob.Tests.Application.Users;

public class UserServiceCoverLetterTests : UserServiceFixture
{
  [Fact]
  public async Task GetCoverLetterInstructionsAsync_NeverSet_ReturnsNull()
  {
    Assert.Null(await Service.GetCoverLetterInstructionsAsync(SeedData.OwnerId));
  }

  [Fact]
  public async Task GetCoverLetterInstructionsAsync_UnknownId_ThrowsKeyNotFoundException()
  {
    await Assert.ThrowsAsync<KeyNotFoundException>(() => Service.GetCoverLetterInstructionsAsync(Guid.NewGuid()));
  }

  [Fact]
  public async Task SetCoverLetterInstructionsAsync_Text_PersistsIt()
  {
    await Service.SetCoverLetterInstructionsAsync(SeedData.OwnerId, "Keep it short.");

    Assert.Equal("Keep it short.", await StoredAsync(SeedData.OwnerId));
    Assert.Equal("Keep it short.", await Service.GetCoverLetterInstructionsAsync(SeedData.OwnerId));
  }

  [Fact]
  public async Task SetCoverLetterInstructionsAsync_SurroundingWhitespace_PersistsTrimmed()
  {
    await Service.SetCoverLetterInstructionsAsync(SeedData.OwnerId, "  Keep it short. \n ");

    Assert.Equal("Keep it short.", await StoredAsync(SeedData.OwnerId));
  }

  [Fact]
  public async Task SetCoverLetterInstructionsAsync_SecondText_ReplacesFirst()
  {
    await Service.SetCoverLetterInstructionsAsync(SeedData.OwnerId, "First");

    await Service.SetCoverLetterInstructionsAsync(SeedData.OwnerId, "Second");

    Assert.Equal("Second", await StoredAsync(SeedData.OwnerId));
  }

  [Theory]
  [InlineData(null)]
  [InlineData("")]
  [InlineData("  \r\n ")]
  public async Task SetCoverLetterInstructionsAsync_Blank_ClearsToNull(string? text)
  {
    await Service.SetCoverLetterInstructionsAsync(SeedData.OwnerId, "Keep it short.");

    await Service.SetCoverLetterInstructionsAsync(SeedData.OwnerId, text);

    Assert.Null(await StoredAsync(SeedData.OwnerId));
    Assert.Null(await Service.GetCoverLetterInstructionsAsync(SeedData.OwnerId));
  }

  [Fact]
  public async Task SetCoverLetterInstructionsAsync_ExactlyMaxLength_PersistsIt()
  {
    var text = new string('a', User.MaxCoverLetterInstructionsLength);

    await Service.SetCoverLetterInstructionsAsync(SeedData.OwnerId, text);

    Assert.Equal(text, await StoredAsync(SeedData.OwnerId));
  }

  [Fact]
  public async Task SetCoverLetterInstructionsAsync_MaxLengthAfterTrimming_PersistsTrimmed()
  {
    var text = new string('a', User.MaxCoverLetterInstructionsLength);

    await Service.SetCoverLetterInstructionsAsync(SeedData.OwnerId, $"  {text}  ");

    Assert.Equal(text, await StoredAsync(SeedData.OwnerId));
  }

  [Fact]
  public async Task SetCoverLetterInstructionsAsync_OverMaxLength_ThrowsValidationFailedAndKeepsStoredValue()
  {
    await Service.SetCoverLetterInstructionsAsync(SeedData.OwnerId, "Keep it short.");

    var ex = await Assert.ThrowsAsync<ValidationFailedException>(
      () => Service.SetCoverLetterInstructionsAsync(SeedData.OwnerId, new string('a', User.MaxCoverLetterInstructionsLength + 1)));

    Assert.Equal([nameof(User.CoverLetterInstructions)], ex.Errors.Keys);
    Assert.False(string.IsNullOrWhiteSpace(ex.Errors[nameof(User.CoverLetterInstructions)]));
    Assert.Equal("Keep it short.", await StoredAsync(SeedData.OwnerId));
  }

  [Fact]
  public async Task SetCoverLetterInstructionsAsync_UnknownId_ThrowsKeyNotFoundException()
  {
    await Assert.ThrowsAsync<KeyNotFoundException>(() => Service.SetCoverLetterInstructionsAsync(Guid.NewGuid(), "Keep it short."));
  }

  [Fact]
  public async Task SetCoverLetterInstructionsAsync_OneProfile_DoesNotAffectOthers()
  {
    var anna = await Service.CreateAsync(new UserInput("Anna", "#26a69a"));
    var boris = await Service.CreateAsync(new UserInput("Boris", "#ef5350"));
    await Service.SetCoverLetterInstructionsAsync(boris.Id, "Boris instructions");

    await Service.SetCoverLetterInstructionsAsync(anna.Id, "Anna instructions");

    Assert.Equal("Anna instructions", await Service.GetCoverLetterInstructionsAsync(anna.Id));
    Assert.Equal("Boris instructions", await Service.GetCoverLetterInstructionsAsync(boris.Id));
    Assert.Null(await Service.GetCoverLetterInstructionsAsync(SeedData.OwnerId));
  }

  [Fact]
  public async Task UpdateAsync_ProfileWithCoverLetterInstructions_KeepsThem()
  {
    await Service.SetCoverLetterInstructionsAsync(SeedData.OwnerId, "Keep it short.");

    await Service.UpdateAsync(SeedData.OwnerId, new UserInput("Maria", "#ef5350", "Asia/Tokyo"));

    Assert.Equal("Keep it short.", await Service.GetCoverLetterInstructionsAsync(SeedData.OwnerId));
  }

  private async Task<string?> StoredAsync(Guid userId)
  {
    await using var context = Database.CreateContext(SeedData.OwnerId);
    return (await context.Users.SingleAsync(u => u.Id == userId)).CoverLetterInstructions;
  }
}
