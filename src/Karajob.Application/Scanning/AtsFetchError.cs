namespace Karajob.Application.Scanning;

public enum AtsFetchError
{
  NotFound = 0,
  HttpError = 1,
  Timeout = 2,
  InvalidResponse = 3,
}
