using Saual.Domain;

namespace Saual.Services;

public record Share(string Label, int Count, decimal Percent);
public record Result(Question Question, int Answered, int Skipped, Share[] Distribution,
                     string[] Comments, decimal? Average)
{
    public string Conclusion()
    {
        if (Answered == 0) return "Бұл сұраққа жауап берілген жоқ.";
        if (Average.HasValue) return $"Орташа баға 5 балдың {Average:0.##} балын құрады.";
        if (Question.Kind == Kind.Text) return $"{Answered} жазбаша жауап түсті.";
        var winners = Distribution.Where(x => x.Count == Distribution.Max(c=>c.Count)).ToList();
        if (winners.Count > 1) return $"{winners.Count} нұсқа бірдей ең жоғары үлес алды ({winners[0].Percent:0.#}%).";
        var top = winners[0];
        return $"«{top.Label}» нұсқасын {top.Count} адам таңдады ({top.Percent:0.#}%).";
    }
}

public static class Statistics
{
    // Бөлімде осы сұраққа жауап берген адамдар саны қолданылады.
    public static decimal Percent(int count, int answered) => answered == 0 ? 0 :
        Math.Round(100m*count/answered,1,MidpointRounding.AwayFromZero);

    public static Result[] Calculate(Survey survey, List<Submission> rows)
    {
        return survey.Form.Questions.Select((q,i) =>
        {
            var valid = rows.Select(row=>row.Answers[i]).Where(a=>!a.Empty).ToArray();
            var counts = new int[q.Choices.Length];
            foreach (var a in valid)
                foreach (int pick in a.Picks) counts[pick]++;
            var distribution = q.Choices.Select((name,j)=>
                new Share(name,counts[j],Percent(counts[j],valid.Length))).ToArray();
            decimal? average = q.Kind == Kind.Rating && valid.Length>0
                ? Math.Round(valid.Average(a=>(decimal)a.Picks[0]+1),2,MidpointRounding.AwayFromZero) : null;
            return new Result(q,valid.Length,rows.Count-valid.Length,distribution,
                        valid.Select(a=>a.Text).Where(t=>t!="").ToArray(),average);
        }).ToArray();
    }
}
