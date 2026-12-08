using Karajob.Application.Common;
using ModelContextProtocol;

namespace Karajob.Web.Mcp;

internal static class McpValidation
{
  // The SDK hides the message of any exception but McpException, and the model needs it to correct the call.
  public static async Task<T> ReportingValidationAsync<T>(Func<Task<T>> call)
  {
    try
    {
      return await call();
    }
    catch (ValidationFailedException e)
    {
      throw new McpException(e.Message);
    }
  }
}
