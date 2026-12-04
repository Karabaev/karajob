namespace Karajob.Application.Notifications;

public enum TelegramBotState
{
  Disabled = 0,
  Starting = 1,
  Active = 2,
  Failed = 3,
}

public record TelegramBotSnapshot(TelegramBotState State, string? Username, string? Name, string? Error);

// Written by the polling service, read by the UI.
public class TelegramBotStatus(bool configured)
{
  private volatile TelegramBotSnapshot _current = new(configured ? TelegramBotState.Starting : TelegramBotState.Disabled, null, null, null);

  public TelegramBotSnapshot Current => _current;

  public void MarkActive(string username, string name)
  {
    _current = new TelegramBotSnapshot(TelegramBotState.Active, username, name, null);
  }

  public void MarkFailed(string error)
  {
    var previous = _current;
    _current = new TelegramBotSnapshot(TelegramBotState.Failed, previous.Username, previous.Name, error);
  }
}
