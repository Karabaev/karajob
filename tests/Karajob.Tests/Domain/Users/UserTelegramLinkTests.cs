using Karajob.Domain.Users;

namespace Karajob.Tests.Domain.Users;

public class UserTelegramLinkTests
{
  private static readonly DateTime Now = new(2026, 11, 12, 10, 0, 0, DateTimeKind.Utc);
  private const string Hash = "hash-one";
  private const long ChatId = 123456789;

  [Fact]
  public void NewUser_HasNoTelegramLink()
  {
    var user = NewUser();

    Assert.Null(user.TelegramChatId);
    Assert.Null(user.TelegramLinkedAt);
    Assert.Null(user.TelegramLinkCodeHash);
    Assert.Null(user.TelegramLinkCodeExpiresAt);
  }

  [Fact]
  public void StartTelegramLink_StoresHashAndExpiryFifteenMinutesAhead()
  {
    var user = NewUser();

    user.StartTelegramLink(Hash, Now);

    Assert.Equal(Hash, user.TelegramLinkCodeHash);
    Assert.Equal(Now.AddMinutes(15), user.TelegramLinkCodeExpiresAt);
  }

  [Fact]
  public void StartTelegramLink_PreviousCodePending_ReplacesIt()
  {
    var user = NewUser();
    user.StartTelegramLink(Hash, Now);

    user.StartTelegramLink("hash-two", Now.AddMinutes(5));

    Assert.Equal("hash-two", user.TelegramLinkCodeHash);
    Assert.Equal(Now.AddMinutes(20), user.TelegramLinkCodeExpiresAt);
  }

  [Fact]
  public void CompleteTelegramLink_MatchingHash_ReturnsTrueAndLinksChat()
  {
    var user = NewUser();
    user.StartTelegramLink(Hash, Now);

    var result = user.CompleteTelegramLink(Hash, ChatId, Now.AddMinutes(1));

    Assert.True(result);
    Assert.Equal(ChatId, user.TelegramChatId);
    Assert.Equal(Now.AddMinutes(1), user.TelegramLinkedAt);
  }

  [Fact]
  public void CompleteTelegramLink_Success_ClearsPendingCode()
  {
    var user = NewUser();
    user.StartTelegramLink(Hash, Now);

    user.CompleteTelegramLink(Hash, ChatId, Now);

    Assert.Null(user.TelegramLinkCodeHash);
    Assert.Null(user.TelegramLinkCodeExpiresAt);
  }

  [Fact]
  public void CompleteTelegramLink_UsedCode_CannotBeReused()
  {
    var user = NewUser();
    user.StartTelegramLink(Hash, Now);
    user.CompleteTelegramLink(Hash, ChatId, Now);

    var result = user.CompleteTelegramLink(Hash, 987654321, Now.AddMinutes(1));

    Assert.False(result);
    Assert.Equal(ChatId, user.TelegramChatId);
  }

  [Fact]
  public void CompleteTelegramLink_WrongHash_ReturnsFalseAndKeepsCodePending()
  {
    var user = NewUser();
    user.StartTelegramLink(Hash, Now);

    var result = user.CompleteTelegramLink("other", ChatId, Now);

    Assert.False(result);
    Assert.Null(user.TelegramChatId);
    Assert.Null(user.TelegramLinkedAt);
    Assert.Equal(Hash, user.TelegramLinkCodeHash);
  }

  [Fact]
  public void CompleteTelegramLink_NoPendingCode_ReturnsFalse()
  {
    var user = NewUser();

    var result = user.CompleteTelegramLink(Hash, ChatId, Now);

    Assert.False(result);
    Assert.Null(user.TelegramChatId);
  }

  [Fact]
  public void CompleteTelegramLink_JustBeforeExpiry_ReturnsTrue()
  {
    var user = NewUser();
    user.StartTelegramLink(Hash, Now);

    var result = user.CompleteTelegramLink(Hash, ChatId, Now.AddMinutes(15).AddTicks(-1));

    Assert.True(result);
  }

  [Fact]
  public void CompleteTelegramLink_AtExpiry_ReturnsFalse()
  {
    var user = NewUser();
    user.StartTelegramLink(Hash, Now);

    var result = user.CompleteTelegramLink(Hash, ChatId, Now.AddMinutes(15));

    Assert.False(result);
    Assert.Null(user.TelegramChatId);
  }

  [Fact]
  public void CompleteTelegramLink_AfterExpiry_ReturnsFalse()
  {
    var user = NewUser();
    user.StartTelegramLink(Hash, Now);

    var result = user.CompleteTelegramLink(Hash, ChatId, Now.AddHours(1));

    Assert.False(result);
  }

  [Fact]
  public void CompleteTelegramLink_ReplacedCode_OldHashFails()
  {
    var user = NewUser();
    user.StartTelegramLink(Hash, Now);
    user.StartTelegramLink("hash-two", Now);

    Assert.False(user.CompleteTelegramLink(Hash, ChatId, Now));
    Assert.True(user.CompleteTelegramLink("hash-two", ChatId, Now));
  }

  [Fact]
  public void UnlinkTelegram_Linked_ClearsChatAndLinkedAt()
  {
    var user = NewUser();
    user.StartTelegramLink(Hash, Now);
    user.CompleteTelegramLink(Hash, ChatId, Now);

    user.UnlinkTelegram();

    Assert.Null(user.TelegramChatId);
    Assert.Null(user.TelegramLinkedAt);
  }

  [Fact]
  public void UnlinkTelegram_PendingCode_ClearsIt()
  {
    var user = NewUser();
    user.StartTelegramLink(Hash, Now);

    user.UnlinkTelegram();

    Assert.Null(user.TelegramLinkCodeHash);
    Assert.Null(user.TelegramLinkCodeExpiresAt);
    Assert.False(user.CompleteTelegramLink(Hash, ChatId, Now));
  }

  [Fact]
  public void UnlinkTelegram_NotLinked_DoesNothing()
  {
    var user = NewUser();

    user.UnlinkTelegram();

    Assert.Null(user.TelegramChatId);
  }

  private static User NewUser()
  {
    return new User("Anna", "#26a69a", Now);
  }
}
