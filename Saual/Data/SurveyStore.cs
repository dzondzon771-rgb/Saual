using Saual.Domain;

namespace Saual.Data;

public sealed class SurveyStore(string path, string? ownerId = null)
{
    public void Initialize(bool samples)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path))!);
        using var db = new Database(path, true);
        db.Run(Database.Schema);
        // Бос тізімге үлгілерді қайта қоспау үшін бірінші іске қосуды белгілейміз.
        var version = db.Read("PRAGMA user_version", r => r.GetInt32(0)).Single();
        if (version < 2)
        {
            // Бұрынғы сауалнамалар мен үлгілер әкімшіде қалады (OwnerId IS NULL).
            db.Run("ALTER TABLE Surveys ADD COLUMN OwnerId TEXT REFERENCES Accounts(Id)");
            db.Run("CREATE INDEX ix_survey_owner ON Surveys(OwnerId, Created)");
            if (version == 0 && samples) SampleData.Add(db);
        }
        if (version < 3)
        {
            db.Run("ALTER TABLE Accounts ADD COLUMN Registered TEXT");
            db.Run("ALTER TABLE Accounts ADD COLUMN Blocked INTEGER NOT NULL DEFAULT 0 CHECK(Blocked IN (0,1))");
            db.Run("ALTER TABLE Accounts ADD COLUMN Revision INTEGER NOT NULL DEFAULT 0");
            db.Run("PRAGMA user_version = 3");
        }
        db.Commit();
    }

    public List<Summary> All()
    {
        using var db = new Database(path);
        return db.Read("""
            SELECT s.Id,Title,Theme,State,Revision,Sample,Created,
              (SELECT COUNT(*) FROM Questions WHERE Survey=s.Id),
              (SELECT COUNT(*) FROM Submissions WHERE Survey=s.Id),
              (SELECT COUNT(*) FROM Submissions WHERE Survey=s.Id AND Sent >= @p0)
            FROM Surveys s WHERE s.OwnerId IS @p1 ORDER BY Created DESC, rowid DESC
            """, r => new Summary(r.GetString(0), r.GetString(1), r.GetString(2), (SurveyState)r.GetInt32(3),
                r.GetInt32(4), r.GetBoolean(5), r.GetDateTime(6), r.GetInt32(7), r.GetInt32(8), r.GetInt32(9)),
                Labels.Now.Date, ownerId);
    }

    public List<CatalogItem> Catalog()
    {
        using var db = new Database(path);
        return db.Read("""
            SELECT Id,Title,Theme,Sample,(SELECT COUNT(*) FROM Questions WHERE Survey=s.Id)
            FROM Surveys s WHERE State=@p0 ORDER BY Sample, Created DESC, rowid DESC
            """, r => new CatalogItem(r.GetString(0), r.GetString(1), r.GetString(2), r.GetBoolean(3),
                r.GetInt32(4)), (int)SurveyState.Live);
    }

    public List<Daily> Timeline(int days, string? id = null)
    {
        using var db = new Database(path);
        var first = Labels.Now.Date.AddDays(1-days);
        var data = db.Read("""
            SELECT date(Sent),COUNT(*) FROM Submissions JOIN Surveys ON Surveys.Id=Submissions.Survey
            WHERE Surveys.OwnerId IS @p2 AND Sent>=@p0 AND (@p1 IS NULL OR Survey=@p1) GROUP BY date(Sent)
            """, r => (r.GetDateTime(0), r.GetInt32(1)), first, id, ownerId).ToDictionary();
        return Enumerable.Range(0,days).Select(i => new Daily(first.AddDays(i),
                    data.GetValueOrDefault(first.AddDays(i)))).ToList();
    }

    public Survey? Find(string id)
    {
        using var db = new Database(path);
        return Load(db,id);
    }

    public Survey? PublicForm(string id)
    {
        using var db = new Database(path);
        return Load(db, id, published: true);
    }

    private Survey? Load(Database db, string id, bool published = false)
    {
        var info = db.Read("""
            SELECT Title,Description,Theme,State,Revision,Sample,
            (SELECT COUNT(*) FROM Submissions WHERE Survey=Id)
            FROM Surveys WHERE Id=@p0 AND ((@p2=0 AND OwnerId IS @p1) OR (@p2=1 AND State<>@p3))
            """, r => new { Title=r.GetString(0), Description=r.GetString(1), Theme=r.GetString(2),
                State=(SurveyState)r.GetInt32(3), Revision=r.GetInt32(4), Sample=r.GetBoolean(5), Total=r.GetInt32(6) },
                id, ownerId, published, (int)SurveyState.Draft).SingleOrDefault();
        if (info == null) return null;
        var choices = db.Read("SELECT QNo,Label FROM Choices WHERE Survey=@p0 ORDER BY QNo,CNo",
                    r => (r.GetInt32(0),r.GetString(1)),id).ToLookup(x=>x.Item1,x=>x.Item2);
        var questions = db.Read("SELECT QNo,Prompt,Kind,Required FROM Questions WHERE Survey=@p0 ORDER BY QNo",
                    r => new Question(r.GetString(1),(Kind)r.GetInt32(2),r.GetBoolean(3),choices[r.GetInt32(0)].ToArray()),id);
        return new Survey(id, new(info.Title,info.Description,info.Theme,questions.ToArray()), info.State,
                          info.Revision,info.Sample,info.Total);
    }

    private Survey Current(Database db, string id, int revision, bool published = false)
    {
        var s = Load(db,id,published) ?? throw new RuleException("Сауалнама табылмады.");
        if (s.Revision != revision)
            throw new RuleException("Сауалнама өзгерді. Бетті жаңартыңыз.");
        return s;
    }

    internal static string Create(Database db, FormData form, SurveyState state, DateTime created, bool sample, string? owner = null)
    {
        var id = Guid.NewGuid().ToString("N");
        db.Run("INSERT INTO Surveys(Id,Title,Description,Theme,State,Revision,Sample,Created,OwnerId) VALUES(@p0,@p1,@p2,@p3,@p4,1,@p5,@p6,@p7)",
                id, form.Title, form.Description, form.Theme, (int)state, sample, created, owner);
        StoreQuestions(db,id,form.Questions);
        return id;
    }

    private static void StoreQuestions(Database db, string id, Question[] questions)
    {
        for (int i=0; i<questions.Length; i++)
        {
            var q = questions[i];
            db.Run("INSERT INTO Questions VALUES(@p0,@p1,@p2,@p3,@p4)", id,i,q.Text,(int)q.Kind,q.Required);
            for (int j=0; j<q.Choices.Length; j++)
                db.Run("INSERT INTO Choices VALUES(@p0,@p1,@p2,@p3)",id,i,j,q.Choices[j]);
        }
    }

    public string Save(string? id, int revision, FormData? input, bool publish)
    {
        var form = Rules.Validate(input);
        using var db = new Database(path,true);
        if (id == null)
            id = Create(db,form,publish ? SurveyState.Live : SurveyState.Draft,Labels.Now,false,ownerId);
        else
        {
            var s = Current(db,id,revision);
            if (s.Total > 0) throw new RuleException("Жауаптар бар. Өзгерту үшін сауалнаманың көшірмесін жасаңыз.");
            var state = publish ? SurveyState.Live : s.State;
            db.Run("""
                UPDATE Surveys SET Title=@p0, Description=@p1, Theme=@p2, State=@p3,
                    Revision=Revision+1 WHERE Id=@p4
                """,form.Title,form.Description,form.Theme,(int)state,id);
            db.Run("DELETE FROM Questions WHERE Survey=@p0",id);
            StoreQuestions(db,id,form.Questions);
        }
        db.Commit();
        return id;
    }

    public string Manage(string id, int revision, string action, int total)
    {
        using var db = new Database(path,true);
        var s = Current(db,id,revision);
        switch (action)
        {
            case "copy":
                var title = s.Form.Title.Length > 107 ? s.Form.Title[..107] : s.Form.Title;
                id = Create(db,s.Form with { Title = title + " (көшірме)" }, SurveyState.Draft,Labels.Now,false,ownerId);
                break;
            case "delete":
                if (total != s.Total) throw new RuleException("Жаңа жауап келді. Жою алдында есепті тексеріңіз.");
                db.Run("DELETE FROM Surveys WHERE Id=@p0 AND OwnerId IS @p1",id,ownerId);
                break;
            case "open" when s.State != SurveyState.Live:
            case "close" when s.State == SurveyState.Live:
                db.Run("UPDATE Surveys SET State=@p0,Revision=Revision+1 WHERE Id=@p1",
                    (int)(action=="open" ? SurveyState.Live : SurveyState.Closed),id);
                break;
            default: throw new RuleException("Бұл әрекетті орындау мүмкін емес.");
        }
        db.Commit();
        return id;
    }

    internal static void InsertResponse(Database db, string id, string token, Answer[] answers, DateTime time)
    {
        db.Run("INSERT INTO Submissions VALUES (@p0,@p1,@p2)",id,token,time);
        for (int i=0; i<answers.Length; i++)
        {
            var a = answers[i];
            if (a.Text != "")
                db.Run("INSERT INTO Answers VALUES (@p0,@p1,@p2,NULL,@p3)",id,token,i,a.Text);
            foreach (int pick in a.Picks)
                db.Run("INSERT INTO Answers VALUES (@p0,@p1,@p2,@p3,NULL)",id,token,i,pick);
        }
    }

    public void Submit(string id, int revision, Guid token, Answer[] answers)
    {
        using var db = new Database(path,true);
        var s = Current(db,id,revision,published: true);
        if (s.State != SurveyState.Live) throw new RuleException("Жауап қабылдау тоқтатылды.");
        if (token == Guid.Empty) throw new RuleException("Бетті жаңартып, қайта көріңіз.");
        Rules.ValidateAnswers(s.Form.Questions,answers);
        var key = token.ToString("N");
        if (!db.Read("SELECT 1 FROM Submissions WHERE Survey=@p0 AND Token=@p1",r=>true,id,key).Any())
            InsertResponse(db,id,key,answers,Labels.Now);
        db.Commit();
    }

    public (int Total, int Revision)? ResponseCount(string id)
    {
        using var db = new Database(path);
        var rows = db.Read("""
            SELECT (SELECT COUNT(*) FROM Submissions WHERE Survey=s.Id), Revision
            FROM Surveys s WHERE Id=@p0 AND OwnerId IS @p1
            """, r => (r.GetInt32(0), r.GetInt32(1)), id, ownerId);
        return rows.Count == 0 ? null : rows[0];
    }

    public (Survey Survey, List<Submission> Rows)? Results(string id)
    {
        using var db = new Database(path);
        var s = Load(db,id);
        if (s == null) return null;
        var all = db.Read("""
            SELECT Token,QNo,CNo,Body FROM Answers WHERE Survey=@p0 ORDER BY QNo,CNo
            """,r => (Token:r.GetString(0),Q:r.GetInt32(1),Pick:r.IsDBNull(2)? -1:r.GetInt32(2),
                      Body:r.IsDBNull(3)?"":r.GetString(3)),id).ToLookup(a=>(a.Token,a.Q));
        var rows = db.Read("SELECT Token,Sent FROM Submissions WHERE Survey=@p0 ORDER BY Sent DESC,rowid DESC",r=>{
            var token = r.GetString(0);
            var list = new Answer[s.Form.Questions.Length];
            for (int i=0;i<list.Length;i++)
            {
                var items = all[(token,i)];
                list[i] = new(items.Where(a=>a.Pick>=0).Select(a=>a.Pick).ToArray(),items.FirstOrDefault().Body ?? "");
            }
            return new Submission(r.GetDateTime(1),list);
        },id);
        return (s,rows);
    }
}
