using System.Text;
using Saual.Domain;

namespace Saual.Services;

public static class CsvExport
{
    // Excel үшін UTF-8 BOM, нүктелі үтір және формуладан қорғау.
    static string Cell(string value)
    {
        if (value.TrimStart() is [ '=' or '+' or '-' or '@' or '＝' or '＋' or '－' or '＠', ..]
            || value.StartsWith('\t') || value.StartsWith('\r')) value="'"+value;
        return "\"" + value.Replace("\"", "\"\"") + "\"";
    }

    public static byte[] Write(Survey survey, List<Submission> rows, bool details)
    {
        var csv = new StringBuilder();
        void Line(params string[] values) =>
            csv.Append(string.Join(";", values.Select(Cell))).Append("\r\n");
        var questions = survey.Form.Questions;
        if (details)
        {
            Line(["Жіберілген уақыт (UTC+5)", ..questions.Select(q=>q.Text)]);
            foreach (var row in rows)
                Line([row.Time.ToString("yyyy-MM-dd HH:mm:ss"), ..row.Answers.Select((a,i)=>
                    a.Text.Length>0 ? a.Text : string.Join(" | ",a.Picks.Select(p=>questions[i].Choices[p])))]);
        }
        else
        {
            Line("Сауалнама",survey.Form.Title);
            Line("Күйі",survey.State.Kk(),"Жауаптар",rows.Count.ToString());
            if (survey.Sample) Line("Үлгі деректері бар");
            Line("Сұрақ","Түрі","Жауап берді","Өткізіп жіберді","Нұсқа","Саны","Үлесі","Қорытынды");
            foreach (var result in Statistics.Calculate(survey,rows))
            {
                var q=result.Question;
                var items=result.Distribution.DefaultIfEmpty(new Share("Жазбаша жауап",result.Answered,0));
                foreach (var x in items)
                    Line(q.Text,q.Kind.Kk(),result.Answered.ToString(),result.Skipped.ToString(),
                         x.Label,x.Count.ToString(),q.Kind==Kind.Text?"":$"{x.Percent:0.#}%", result.Conclusion());
            }
        }
        return [..Encoding.UTF8.GetPreamble(),..Encoding.UTF8.GetBytes(csv.ToString())];
    }
}
