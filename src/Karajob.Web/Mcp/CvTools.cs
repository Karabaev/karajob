using System.ComponentModel;
using Karajob.Application.Cvs;
using ModelContextProtocol;
using ModelContextProtocol.Server;

namespace Karajob.Web.Mcp;

[McpServerToolType]
public class CvTools
{
  [McpServerTool(Name = "get_cv_text", ReadOnly = true, UseStructuredContent = true)]
  [Description(
    "Returns the plain text of a CV version of the profile. The id is either a CV version id, or a CV id, "
    + "which resolves to its newest version (ids come from get_search_context). "
    + "text is null when no text could be extracted (for example a scanned PDF or an unreadable file).")]
  public static async Task<CvText> GetCvTextAsync(
    CvService service,
    [Description("A CV version id or a CV id.")] Guid id,
    CancellationToken cancellationToken)
  {
    return await service.GetTextAsync(id, cancellationToken)
      ?? throw new McpException($"CV or CV version {id} was not found.");
  }
}
