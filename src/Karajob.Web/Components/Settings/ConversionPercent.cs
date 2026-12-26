namespace Karajob.Web.Components.Settings;

public static class ConversionPercent
{
  public static decimal FromPermille(int permille)
  {
    return permille / 10m;
  }

  public static int ToPermille(decimal percent)
  {
    // Out-of-range input must reach the service as a validation error, not crash the circuit with OverflowException.
    var bounded = Math.Clamp(percent, int.MinValue / 10m, int.MaxValue / 10m);
    return (int)Math.Round(bounded * 10m, MidpointRounding.AwayFromZero);
  }
}
