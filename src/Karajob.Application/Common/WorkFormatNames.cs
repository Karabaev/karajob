using Karajob.Domain.Tracks;

namespace Karajob.Application.Common;

internal static class WorkFormatNames
{
  private static readonly WorkFormat[] Flags = Enum.GetValues<WorkFormat>().Where(f => f != WorkFormat.None).ToArray();

  public static IReadOnlyList<string> Of(WorkFormat format)
  {
    return Flags.Where(f => format.HasFlag(f)).Select(f => f.ToString()).ToList();
  }
}
