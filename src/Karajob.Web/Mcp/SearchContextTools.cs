using System.ComponentModel;
using Karajob.Application.SearchContexts;
using ModelContextProtocol.Server;

namespace Karajob.Web.Mcp;

[McpServerToolType]
public class SearchContextTools
{
  [McpServerTool(Name = "get_search_context", ReadOnly = true, UseStructuredContent = true)]
  [Description(
    "Returns the job search context of the profile: the search goal, the active tracks in brief "
    + "(id, name, role, locations, work formats, language, positioning, primary CV) and the CV list with versions, newest first. "
    + "A vacancy location fits a track (or the goal) when it is in its fittingLocations: "
    + "the listed locations, everything inside them and everything that contains them. "
    + "Also returns coverLetterInstructions, the user's free-text preferences for how cover letters should be written (null when not set). "
    + "Call it first in any scenario.")]
  public static Task<SearchContext> GetSearchContextAsync(SearchContextService service, CancellationToken cancellationToken)
  {
    return service.GetAsync(cancellationToken);
  }
}
