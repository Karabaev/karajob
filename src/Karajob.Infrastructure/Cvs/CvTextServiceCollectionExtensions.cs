using Karajob.Application.Cvs;
using Karajob.Infrastructure.Persistence.DataPatches;
using Microsoft.Extensions.DependencyInjection;

namespace Karajob.Infrastructure.Cvs;

public static class CvTextServiceCollectionExtensions
{
  // Needs IFileStorage, so it is registered next to the file storage rather than in AddKarajobPersistence.
  public static IServiceCollection AddKarajobCvText(this IServiceCollection services)
  {
    services.AddSingleton<ICvTextExtractor, CvTextExtractor>();
    services.AddScoped<IDataPatch, CvTextDataPatch>();
    return services;
  }
}
