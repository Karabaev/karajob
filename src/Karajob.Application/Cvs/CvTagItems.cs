using Karajob.Application.Persistence;
using Karajob.Domain.Cvs;
using Microsoft.EntityFrameworkCore;

namespace Karajob.Application.Cvs;

internal static class CvTagItems
{
  public static async Task<Dictionary<Guid, TagItem>> LoadAsync(IKarajobDbContext db, CancellationToken cancellationToken)
  {
    var tags = await db.Tags.AsNoTracking().ToListAsync(cancellationToken);
    return tags.ToDictionary(t => t.Id, t => new TagItem(t.Id, t.Name, t.Color));
  }

  public static IReadOnlyList<TagItem> From(IEnumerable<CvDocumentTag> links, IReadOnlyDictionary<Guid, TagItem> tagItems)
  {
    return links
      .Where(l => tagItems.ContainsKey(l.TagId))
      .Select(l => tagItems[l.TagId])
      .OrderBy(t => t.Name, StringComparer.OrdinalIgnoreCase)
      .ToList();
  }
}
