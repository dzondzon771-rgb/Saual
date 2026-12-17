using Microsoft.AspNetCore.Html;
using System.Globalization;
using Saual.Domain;

namespace Saual.Services;

public static class Ui
{
    public static HtmlString Icon(string id, int size = 20) =>
        new($"<svg class=\"icon\" width=\"{size}\" height=\"{size}\" aria-hidden=\"true\"><use href=\"/icons.svg#{id}\"></use></svg>");
    public static string Css(decimal value) => value.ToString("0.##", CultureInfo.InvariantCulture)+"%";
    public static string StateClass(SurveyState state) => state.ToString().ToLowerInvariant();
    public static string DateStamp(DateTime d) => d.ToString("dd.MM.yyyy",CultureInfo.InvariantCulture);
}
