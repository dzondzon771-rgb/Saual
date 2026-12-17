namespace Saual.Domain;

public static class Rules
{
    public static FormData Validate(FormData? input)
    {
        if (input == null) throw new RuleException("Сауалнама деректері оқылмады.");
        var title = (input.Title ?? "").Trim();
        var description = (input.Description ?? "").Trim();
        if (title.Length is 0 or > 120) throw new RuleException("Атауын енгізіңіз (120 таңбаға дейін).");
        if (description.Length > 600) throw new RuleException("Сипаттама 600 таңбадан аспауы керек.");
        if (input.Theme == null || !Labels.Themes.ContainsKey(input.Theme))
            throw new RuleException("Сауалнама белгішесін таңдаңыз.");
        if (input.Questions == null || input.Questions.Length is 0 or > 50)
            throw new RuleException("Сауалнамада 1–50 сұрақ болуы керек.");
        return new(title, description, input.Theme, input.Questions.Select(Normalize).ToArray());
    }

    private static Question Normalize(Question? q, int i)
    {
        string text = (q?.Text ?? "").Trim();
        if (q == null || !Enum.IsDefined(q.Kind) || text.Length is 0 or > 300)
            throw new RuleException($"{i+1}-сұрақтың түрі мен мәтінін тексеріңіз.");
        string[] choices = q.Kind switch
        {
            Kind.Rating => ["1", "2", "3", "4", "5"],
            Kind.YesNo => ["Иә", "Жоқ"],
            Kind.Text or Kind.ShortText => [],
            _ => (q.Choices ?? []).Select(c => (c ?? "").Trim()).ToArray()
        };
        if (!q.IsWritten && (choices.Length is < 2 or > 20 || choices.Any(x => x.Length is 0 or > 150)))
            throw new RuleException($"{i+1}-сұраққа 2–20 жауап нұсқасын жазыңыз (әрқайсысы 150 таңбаға дейін).");
        if (choices.Distinct(StringComparer.OrdinalIgnoreCase).Count() != choices.Length)
            throw new RuleException($"{i+1}-сұрақта жауап нұсқалары қайталанады.");
        return new(text, q.Kind, q.Required, choices);
    }

    // Тексеру браузерде де, дерекқорға жазу алдында да орындалады.
    public static void ValidateAnswers(Question[] questions, Answer[] answers)
    {
        if (questions.Length != answers.Length)
            throw new RuleException("Сұрақтар өзгерді. Бетті жаңартып, қайта толтырыңыз.");
        for (int i = 0; i < questions.Length; i++)
        {
            var q = questions[i];
            var a = answers[i];
            if (a.Empty && q.Required) throw new RuleException($"{i+1}-сұраққа жауап беріңіз.");
            if (q.IsWritten)
            {
                if (a.Picks.Length != 0 || a.Text.Length > q.TextLimit ||
                    (q.Kind == Kind.ShortText && a.Text.IndexOfAny(['\n','\r']) >= 0) || (q.Required && string.IsNullOrWhiteSpace(a.Text)))
                    throw new RuleException($"{i+1}-сұрақтың жауабын тексеріңіз ({q.TextLimit} таңбаға дейін).");
                continue;
            }
            if (a.Text != "" || a.Picks.Distinct().Count() != a.Picks.Length ||
                (q.Kind != Kind.Multiple && a.Picks.Length > 1) ||
                a.Picks.Any(p => p < 0 || p >= q.Choices.Length))
                throw new RuleException($"{i+1}-сұрақта жарамсыз жауап бар.");
        }
        if (answers.All(a => a.Empty)) throw new RuleException("Кем дегенде бір сұраққа жауап беріңіз.");
    }
}
