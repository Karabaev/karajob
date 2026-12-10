using Karajob.Domain.Users;

namespace Karajob.Tests.Domain.Users;

public class UserTests
{
  private static readonly DateTime Now = new(2026, 11, 12, 10, 0, 0, DateTimeKind.Utc);

  [Fact]
  public void Ctor_Valid_SetsFieldsAndTrimsName()
  {
    var user = new User("  Anna ", "#26a69a", Now);

    Assert.NotEqual(Guid.Empty, user.Id);
    Assert.Equal("Anna", user.Name);
    Assert.Equal(Now, user.CreatedAt);
  }

  [Theory]
  [InlineData("")]
  [InlineData("   ")]
  public void Ctor_BlankName_Throws(string name)
  {
    Assert.ThrowsAny<ArgumentException>(() => new User(name, "#26a69a", Now));
  }

  [Theory]
  [InlineData(DateTimeKind.Local)]
  [InlineData(DateTimeKind.Unspecified)]
  public void Ctor_NonUtcCreatedAt_Throws(DateTimeKind kind)
  {
    Assert.ThrowsAny<ArgumentException>(() => new User("Anna", "#26a69a", new DateTime(2026, 11, 12, 10, 0, 0, kind)));
  }

  [Fact]
  public void Ctor_UpperCaseColor_StoresLowerCase()
  {
    var user = new User("Anna", "#26A69A", Now);

    Assert.Equal("#26a69a", user.Color);
  }

  [Theory]
  [InlineData("")]
  [InlineData("   ")]
  [InlineData("red")]
  [InlineData("#abc")]
  [InlineData("#gggggg")]
  public void Ctor_InvalidColor_ThrowsArgumentException(string color)
  {
    Assert.ThrowsAny<ArgumentException>(() => new User("Anna", color, Now));
  }

  [Fact]
  public void SetColor_UpperCase_StoresLowerCase()
  {
    var user = new User("Anna", "#26a69a", Now);

    user.Color = "#7E57C2";

    Assert.Equal("#7e57c2", user.Color);
  }

  [Theory]
  [InlineData("")]
  [InlineData("   ")]
  [InlineData("7e57c2")]
  [InlineData("#7e57c2ff")]
  public void SetColor_Invalid_ThrowsArgumentExceptionAndKeepsOldColor(string color)
  {
    var user = new User("Anna", "#26a69a", Now);

    Assert.ThrowsAny<ArgumentException>(() => user.Color = color);
    Assert.Equal("#26a69a", user.Color);
  }

  [Fact]
  public void Ctor_Valid_DefaultsTimeZoneToUtc()
  {
    var user = new User("Anna", "#26a69a", Now);

    Assert.Equal("UTC", user.TimeZoneId);
  }

  [Fact]
  public void SetTimeZoneId_Iana_StoresIt()
  {
    var user = new User("Anna", "#26a69a", Now);

    user.TimeZoneId = "Europe/Moscow";

    Assert.Equal("Europe/Moscow", user.TimeZoneId);
  }

  [Fact]
  public void SetTimeZoneId_WindowsId_StoresIana()
  {
    var user = new User("Anna", "#26a69a", Now);

    user.TimeZoneId = "Russian Standard Time";

    Assert.Equal("Europe/Moscow", user.TimeZoneId);
  }

  [Theory]
  [InlineData("")]
  [InlineData("   ")]
  [InlineData("Mars/Olympus_Mons")]
  public void SetTimeZoneId_Invalid_ThrowsArgumentExceptionAndKeepsOldValue(string id)
  {
    var user = new User("Anna", "#26a69a", Now) { TimeZoneId = "Asia/Tokyo" };

    Assert.ThrowsAny<ArgumentException>(() => user.TimeZoneId = id);
    Assert.Equal("Asia/Tokyo", user.TimeZoneId);
  }

  [Fact]
  public void Ctor_Valid_DefaultsCoverLetterInstructionsToNull()
  {
    var user = new User("Anna", "#26a69a", Now);

    Assert.Null(user.CoverLetterInstructions);
  }

  [Fact]
  public void SetCoverLetterInstructions_Text_StoresIt()
  {
    var user = new User("Anna", "#26a69a", Now);

    user.CoverLetterInstructions = "Keep it short.\nNo buzzwords.";

    Assert.Equal("Keep it short.\nNo buzzwords.", user.CoverLetterInstructions);
  }

  [Fact]
  public void SetCoverLetterInstructions_SurroundingWhitespace_StoresTrimmed()
  {
    var user = new User("Anna", "#26a69a", Now);

    user.CoverLetterInstructions = "  \n Keep it short. \r\n ";

    Assert.Equal("Keep it short.", user.CoverLetterInstructions);
  }

  [Theory]
  [InlineData(null)]
  [InlineData("")]
  [InlineData("   ")]
  [InlineData(" \r\n\t ")]
  public void SetCoverLetterInstructions_Blank_ClearsToNull(string? text)
  {
    var user = new User("Anna", "#26a69a", Now) { CoverLetterInstructions = "Keep it short." };

    user.CoverLetterInstructions = text;

    Assert.Null(user.CoverLetterInstructions);
  }

  [Fact]
  public void SetCoverLetterInstructions_ExactlyMaxLength_StoresIt()
  {
    var user = new User("Anna", "#26a69a", Now);
    var text = new string('a', 2000);

    user.CoverLetterInstructions = text;

    Assert.Equal(2000, User.MaxCoverLetterInstructionsLength);
    Assert.Equal(text, user.CoverLetterInstructions);
  }

  [Fact]
  public void SetCoverLetterInstructions_MaxLengthAfterTrimming_StoresTrimmed()
  {
    var user = new User("Anna", "#26a69a", Now);
    var text = new string('a', User.MaxCoverLetterInstructionsLength);

    user.CoverLetterInstructions = $"  {text}  ";

    Assert.Equal(text, user.CoverLetterInstructions);
  }

  [Fact]
  public void SetCoverLetterInstructions_OverMaxLength_ThrowsArgumentExceptionAndKeepsOldValue()
  {
    var user = new User("Anna", "#26a69a", Now) { CoverLetterInstructions = "Keep it short." };

    Assert.ThrowsAny<ArgumentException>(() => user.CoverLetterInstructions = new string('a', User.MaxCoverLetterInstructionsLength + 1));
    Assert.Equal("Keep it short.", user.CoverLetterInstructions);
  }
}
