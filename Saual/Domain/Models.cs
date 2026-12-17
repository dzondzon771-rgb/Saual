namespace Saual.Domain;

public enum SurveyState { Draft, Live, Closed }
public enum Kind { Single, Multiple, Rating, Text, YesNo, ShortText }

public record Question(string Text, Kind Kind, bool Required, string[] Choices)
{
    public bool IsWritten => Kind is Kind.Text or Kind.ShortText;
    public int TextLimit => Kind == Kind.ShortText ? 200 : 2000;
}
public record FormData(string Title, string Description, string Theme, Question[] Questions);
public record Survey(string Id, FormData Form, SurveyState State, int Revision, bool Sample, int Total);
public record CatalogItem(string Id, string Title, string Theme, bool Sample, int Questions);
public record Summary(string Id, string Title, string Theme, SurveyState State, int Revision, bool Sample,
                      DateTime Created, int Questions, int Total, int Today);
public record Answer(int[] Picks, string Text)
{
    public bool Empty => Picks.Length == 0 && Text.Length == 0;
    public static Answer Choice(params int[] indices) => new(indices, "");
    public static Answer Written(string text) => new([], text);
}
public record Submission(DateTime Time, Answer[] Answers);
public record Daily(DateTime Date, int Count);
public record Category(string Icon, string Title, string Color);

public static class Labels
{
    public static readonly Dictionary<string, Category> Themes = new()
    {
        ["study"] = new("graduation-cap", "Білім", "blue"),
        ["monitor"] = new("monitor", "Технология", "purple"),
        ["cafe"] = new("coffee", "Тамақтану", "amber"),
        ["library"] = new("book-open", "Кітапхана", "teal"),
        ["work"] = new("briefcase-business", "Жұмыс", "rose"),
        ["people"] = new("users", "Қоғам", "indigo"),
        ["sport"] = new("bike", "Спорт", "green"),
        ["survey"] = new("clipboard-list", "Жалпы", "blue")
    };
    public static string Kk(this SurveyState state) => state switch
    {
        SurveyState.Draft => "Жоба", SurveyState.Live => "Белсенді", _ => "Аяқталған"
    };
    public static string Kk(this Kind kind) => kind switch
    {
        Kind.Single => "Бір жауап", Kind.Multiple => "Бірнеше жауап",
        Kind.Rating => "Бағалау", Kind.YesNo => "Иә / Жоқ",
        Kind.ShortText => "Қысқа жауап", _ => "Ашық сұрақ"
    };
    public static DateTime Now => DateTime.UtcNow.AddHours(5); // Қазақстан уақыты
    public static string ShortDate(this DateTime date) =>
        $"{date.Day} {Months[date.Month - 1]} {date.Year}";
    private static readonly string[] Months =
        ["қаң", "ақп", "нау", "сәу", "мам", "мау", "шіл", "там", "қыр", "қаз", "қар", "жел"];
}

public class RuleException(string message) : Exception(message);
