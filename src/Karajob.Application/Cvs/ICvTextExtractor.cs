namespace Karajob.Application.Cvs;

public interface ICvTextExtractor
{
  /// <summary>Returns null when the file has no text or cannot be read; never throws on a bad file.</summary>
  /// <exception cref="ArgumentException"><paramref name="contentType"/> is not a supported CV type.</exception>
  string? Extract(Stream content, string contentType);
}
