using Saual.Domain;

namespace Saual.Data;

public sealed class SurveyStore(string path)
{
    public void Initialize(bool samples)
    {
        if(!path.StartsWith("postgres",StringComparison.OrdinalIgnoreCase))
            Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path))!);
        using var db=new Database(path,true);
        db.Run(Database.Schema);
        if(db.Postgres)
        {
            db.Run("ALTER TABLE Surveys ADD COLUMN IF NOT EXISTS Owner TEXT");
            db.Run("ALTER TABLE Submissions ADD COLUMN IF NOT EXISTS Respondent TEXT");
        }
        else
        {
            if(!db.Read("PRAGMA table_info(Surveys)",r=>r.GetString(1)).Contains("Owner",StringComparer.OrdinalIgnoreCase))
                db.Run("ALTER TABLE Surveys ADD COLUMN Owner TEXT");
            if(!db.Read("PRAGMA table_info(Submissions)",r=>r.GetString(1)).Contains("Respondent",StringComparer.OrdinalIgnoreCase))
                db.Run("ALTER TABLE Submissions ADD COLUMN Respondent TEXT");
        }
        db.Run("CREATE UNIQUE INDEX IF NOT EXISTS ix_one_response ON Submissions(Survey,Respondent)");
        if(!db.Read("SELECT 1 FROM AppMeta WHERE KeyName='initialized'",r=>true).Any())
        {
            if(samples && !db.Read("SELECT 1 FROM Surveys",r=>true).Any() && (db.Postgres || db.Read("PRAGMA user_version",r=>r.GetInt32(0)).Single()==0)) SampleData.Add(db);
            db.Run("INSERT INTO AppMeta VALUES('initialized','1')");
        }
        db.Commit();
    }

    public List<Summary> All(string? owner=null)
    {
        using var db = new Database(path);
        return db.Read("""
            SELECT s.Id,Title,Theme,State,Revision,Sample,Created,
              (SELECT COUNT(*) FROM Questions WHERE Survey=s.Id),
              (SELECT COUNT(*) FROM Submissions WHERE Survey=s.Id),
              (SELECT COUNT(*) FROM Submissions WHERE Survey=s.Id AND Sent >= @p0)
            FROM Surveys s WHERE (@p1 IS NULL OR Owner=@p1) ORDER BY Created DESC, Id DESC
            """, r => new Summary(r.GetString(0), r.GetString(1), r.GetString(2), (SurveyState)r.GetInt32(3),
                r.GetInt32(4), Database.Int(r,5)!=0, Database.Date(r,6), Database.Int(r,7), Database.Int(r,8), Database.Int(r,9)),
                Labels.Now.Date,owner);
    }

    public List<Daily> Timeline(int days, string? id = null, string? owner=null)
    {
        using var db = new Database(path);
        var first = Labels.Now.Date.AddDays(1-days);
        var data = db.Read("""
            SELECT substr(Sent,1,10),COUNT(*) FROM Submissions
            WHERE Sent>=@p0 AND (@p1 IS NULL OR Survey=@p1) AND (@p2 IS NULL OR Survey IN (SELECT Id FROM Surveys WHERE Owner=@p2)) GROUP BY substr(Sent,1,10)
            """, r => (Database.Date(r,0), Database.Int(r,1)), first, id, owner).ToDictionary();
        return Enumerable.Range(0,days).Select(i => new Daily(first.AddDays(i),
                    data.GetValueOrDefault(first.AddDays(i)))).ToList();
    }

    public Survey? Find(string id,string? owner=null)
    {
        using var db = new Database(path);
        return owner!=null && !Owns(db,id,owner)?null:Load(db,id);
    }

    private static Survey? Load(Database db, string id)
    {
        var info = db.Read("""
            SELECT Title,Description,Theme,State,Revision,Sample,
            (SELECT COUNT(*) FROM Submissions WHERE Survey=Id)
            FROM Surveys WHERE Id=@p0
            """, r => new { Title=r.GetString(0), Description=r.GetString(1), Theme=r.GetString(2),
                State=(SurveyState)r.GetInt32(3), Revision=r.GetInt32(4), Sample=Database.Int(r,5)!=0, Total=Database.Int(r,6) },
                id).SingleOrDefault();
        if (info == null) return null;
        var choices = db.Read("SELECT QNo,Label FROM Choices WHERE Survey=@p0 ORDER BY QNo,CNo",
                    r => (r.GetInt32(0),r.GetString(1)),id).ToLookup(x=>x.Item1,x=>x.Item2);
        var questions = db.Read("SELECT QNo,Prompt,Kind,Required FROM Questions WHERE Survey=@p0 ORDER BY QNo",
                    r => new Question(r.GetString(1),(Kind)r.GetInt32(2),Database.Int(r,3)!=0,choices[r.GetInt32(0)].ToArray()),id);
        return new Survey(id, new(info.Title,info.Description,info.Theme,questions.ToArray()), info.State,
                          info.Revision,info.Sample,info.Total);
    }

    private static bool Owns(Database db,string id,string owner)=>db.Read("SELECT 1 FROM Surveys WHERE Id=@p0 AND Owner=@p1",r=>true,id,owner).Any();

    private static Survey Current(Database db, string id, int revision,string? owner=null)
    {
        if(owner!=null && !Owns(db,id,owner)) throw new RuleException("Сауалнама табылмады.");
        var s = Load(db,id) ?? throw new RuleException("Сауалнама табылмады.");
        if (s.Revision != revision)
            throw new RuleException("Сауалнама өзгерді. Бетті жаңартыңыз.");
        return s;
    }

    internal static string Create(Database db, FormData form, SurveyState state, DateTime created, bool sample,string? owner=null)
    {
        var id = Guid.NewGuid().ToString("N");
        db.Run("INSERT INTO Surveys(Id,Title,Description,Theme,State,Revision,Sample,Created,Owner) VALUES(@p0,@p1,@p2,@p3,@p4,1,@p5,@p6,@p7)",
                id, form.Title, form.Description, form.Theme, (int)state, sample?1:0, created,owner);
        StoreQuestions(db,id,form.Questions);
        return id;
    }

    private static void StoreQuestions(Database db, string id, Question[] questions)
    {
        for (int i=0; i<questions.Length; i++)
        {
            var q = questions[i];
            db.Run("INSERT INTO Questions VALUES(@p0,@p1,@p2,@p3,@p4)", id,i,q.Text,(int)q.Kind,q.Required?1:0);
            for (int j=0; j<q.Choices.Length; j++)
                db.Run("INSERT INTO Choices VALUES(@p0,@p1,@p2,@p3)",id,i,j,q.Choices[j]);
        }
    }

    public string Save(string? id, int revision, FormData? input, bool publish,string? owner=null)
    {
        var form = Rules.Validate(input);
        using var db = new Database(path,true);
        if (id == null)
            id = Create(db,form,publish ? SurveyState.Live : SurveyState.Draft,Labels.Now,false,owner);
        else
        {
            var s = Current(db,id,revision,owner);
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

    public string Manage(string id, int revision, string action, int total,string? owner=null)
    {
        using var db = new Database(path,true);
        var s = Current(db,id,revision,owner);
        switch (action)
        {
            case "copy":
                var title = s.Form.Title.Length > 107 ? s.Form.Title[..107] : s.Form.Title;
                id = Create(db,s.Form with { Title = title + " (көшірме)" }, SurveyState.Draft,Labels.Now,false,owner);
                break;
            case "delete":
                if (total != s.Total) throw new RuleException("Жаңа жауап келді. Жою алдында есепті тексеріңіз.");
                db.Run("DELETE FROM Surveys WHERE Id=@p0",id);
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

    internal static void InsertResponse(Database db, string id, string token, Answer[] answers, DateTime time,string? respondent=null)
    {
        db.Run("INSERT INTO Submissions(Survey,Token,Sent,Respondent) VALUES (@p0,@p1,@p2,@p3)",id,token,time,respondent);
        for (int i=0; i<answers.Length; i++)
        {
            var a = answers[i];
            if (a.Text != "")
                db.Run("INSERT INTO Answers VALUES (@p0,@p1,@p2,NULL,@p3)",id,token,i,a.Text);
            foreach (int pick in a.Picks)
                db.Run("INSERT INTO Answers VALUES (@p0,@p1,@p2,@p3,NULL)",id,token,i,pick);
        }
    }

    public void Submit(string id, int revision, Guid token, Answer[] answers,string? respondent=null)
    {
        using var db = new Database(path,true);
        var s = Current(db,id,revision);
        if (s.State != SurveyState.Live) throw new RuleException("Жауап қабылдау тоқтатылды.");
        if (token == Guid.Empty) throw new RuleException("Бетті жаңартып, қайта көріңіз.");
        Rules.ValidateAnswers(s.Form.Questions,answers);
        var key = token.ToString("N");
        if (!db.Read("SELECT 1 FROM Submissions WHERE Survey=@p0 AND Token=@p1",r=>true,id,key).Any())
            {
            if(respondent!=null && db.Read("SELECT 1 FROM Submissions WHERE Survey=@p0 AND Respondent=@p1",r=>true,id,respondent).Any()) throw new RuleException("Бұл сауалнамаға жауап беріп қойғансыз.");
            InsertResponse(db,id,key,answers,Labels.Now,respondent);
        }
        db.Commit();
    }

    public bool HasResponded(string id,string account)
    {
        using var db=new Database(path);
        return db.Read("SELECT 1 FROM Submissions WHERE Survey=@p0 AND Respondent=@p1",r=>true,id,account).Any();
    }

    public (Survey Survey, List<Submission> Rows)? Results(string id,string? owner=null)
    {
        using var db = new Database(path);
        if(owner!=null && !Owns(db,id,owner)) return null;
        var s = Load(db,id);
        if (s == null) return null;
        var all = db.Read("""
            SELECT Token,QNo,CNo,Body FROM Answers WHERE Survey=@p0 ORDER BY QNo,CNo
            """,r => (Token:r.GetString(0),Q:r.GetInt32(1),Pick:r.IsDBNull(2)? -1:r.GetInt32(2),
                      Body:r.IsDBNull(3)?"":r.GetString(3)),id).ToLookup(a=>(a.Token,a.Q));
        var rows = db.Read("SELECT Token,Sent FROM Submissions WHERE Survey=@p0 ORDER BY Sent DESC,Token DESC",r=>{
            var token = r.GetString(0);
            var list = new Answer[s.Form.Questions.Length];
            for (int i=0;i<list.Length;i++)
            {
                var items = all[(token,i)];
                list[i] = new(items.Where(a=>a.Pick>=0).Select(a=>a.Pick).ToArray(),items.FirstOrDefault().Body ?? "");
            }
            return new Submission(Database.Date(r,1),list);
        },id);
        return (s,rows);
    }
}
