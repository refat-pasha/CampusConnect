using System.Globalization;

namespace CampusConnect.Application.Common;

/// <summary>
/// Formats monetary amounts for display.
/// <para>
/// Always uses one explicit culture, never the ambient one. <c>value.ToString("C0")</c> formats
/// with <see cref="CultureInfo.CurrentCulture"/>, so the symbol it produces depends on where the
/// process happens to run: the same dashboard tile read <c>$7,000</c> on a developer's Windows
/// machine and <c>¤7,000</c> on the Linux CI runner, where the default is invariant. A figure a
/// student is asked to pay must not change shape with the host.
/// </para>
/// <para>
/// <c>en-US</c> is pinned because that is the shape the interface already presents and the value
/// the existing assertions expect. An institution billing in another currency should bind this
/// to configuration rather than edit the four call sites — the point is that exactly one place
/// decides.
/// </para>
/// </summary>
public static class MoneyFormat
{
    /// <summary>The single culture every displayed amount is rendered in.</summary>
    public static readonly CultureInfo DisplayCulture = CultureInfo.GetCultureInfo("en-US");

    /// <summary>Whole-currency display, e.g. <c>$7,000</c>.</summary>
    public static string Display(decimal value) => value.ToString("C0", DisplayCulture);
}
