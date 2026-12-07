using System.ComponentModel;
using Karajob.Application.MasterProfiles;
using ModelContextProtocol.Server;

namespace Karajob.Web.Mcp;

[McpServerToolType]
public class MasterProfileTools
{
  [McpServerTool(Name = "get_master_profile", ReadOnly = true, UseStructuredContent = true)]
  [Description(
    "Returns the current master profile of the profile: Markdown with fixed sections (experience, skills, achievements), "
    + "the source of truth for CVs and cover letters. exists is false when the profile has not written one yet.")]
  public static Task<MasterProfileText> GetMasterProfileAsync(MasterProfileService service, CancellationToken cancellationToken)
  {
    return service.GetCurrentTextAsync(cancellationToken);
  }
}
