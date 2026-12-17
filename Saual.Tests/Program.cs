using System.Globalization;
using System.Text;
using Microsoft.Data.Sqlite;
using Saual.Data;
using Saual.Domain;
using Saual.Services;

CultureInfo.CurrentCulture=CultureInfo.GetCultureInfo("kk-KZ");
var root=Path.Combine(Path.GetTempPath(),"Saual.Tests-"+Guid.NewGuid().ToString("N"));
int checks=0;
void Check(bool ok,string name)
{
    if (!ok) throw new InvalidOperationException("FAIL | "+name);
    Console.WriteLine($"OK {++checks} | {name}");
}
void Reject(Action action,string name)
{
    try { action(); }
    catch (RuleException){ Check(true,name);return; }
    throw new InvalidOperationException("FAIL | "+name);
}

try
{
    var db = new SurveyStore(Path.Combine(root,"test.db"));
    db.Initialize(false);
    var form = new FormData("Зерттеу","Тексеру","study",[
        new("Пішім",Kind.Single,true,["Күндізгі","Қашықтан"]),
        new("Материал",Kind.Multiple,false,["Кітап","Бейне","Аудио"]),
        new("Сапа",Kind.Rating,true,[]), new("Пікір",Kind.Text,false,[])
    ]);
    Check(Statistics.Percent(0,0)==0 && Statistics.Percent(2,3)==66.7m,"Бос жиын және дөңгелектеу");
    Reject(()=>db.Save(null,0,form with {Title="  "},false),"Бос атау");
    Reject(()=>db.Save(null,0,form with {Questions=[]},false),"Бос сауалнама");
    Reject(()=>db.Save(null,0,form with {Questions=[new("Сұрақ",Kind.Single,true,["Иә"," иә "])]},true),
        "Қайталанатын жауаптар");
    var id=db.Save(null,0,form,false);
    var s=db.Find(id)!;
    Check(s.State==SurveyState.Draft && s.Total==0 && s.Form.Questions[2].Choices.Length==5,"Жоба және баға шкаласы");
    Answer[] first=[Answer.Choice(0),Answer.Choice(0,1),Answer.Choice(4),Answer.Written("=2+2")];
    Answer[] second=[Answer.Choice(0),Answer.Choice(0),Answer.Choice(2),Answer.Written("Сауал; \"пікір\"")];
    Answer[] third=[Answer.Choice(1),Answer.Choice(),Answer.Choice(1),Answer.Written("")];
    Reject(()=>db.Submit(id,1,Guid.NewGuid(),first),"Жоба жауап қабылдамайды");
    db.Save(id,1,form,true);
    Reject(()=>db.Submit(id,1,Guid.NewGuid(),first),"Ескі нұсқаны қабылдамау");
    Reject(()=>db.Submit(id,2,Guid.NewGuid(),[Answer.Choice(),..first.Skip(1)]),"Міндетті сұрақ");
    Reject(()=>db.Submit(id,2,Guid.NewGuid(),[Answer.Choice(2),..first.Skip(1)]),"Бөгде жауап нұсқасы");
    Reject(()=>db.Submit(id,2,Guid.NewGuid(),[Answer.Choice(0,1),..first.Skip(1)]),"Бір жауап шектеуі");
    Reject(()=>db.Submit(id,2,Guid.NewGuid(),[first[0],Answer.Choice(0,0),..first.Skip(2)]),"Қайта таңдау");
    var token=Guid.NewGuid();
    db.Submit(id,2,token,first);db.Submit(id,2,token,first);
    Check(db.Find(id)!.Total==1,"Бір форманы екі рет жіберуден қорғау");
    db.Submit(id,2,Guid.NewGuid(),second);
    db.Submit(id,2,Guid.NewGuid(),third);
    var result=db.Results(id)!.Value;
    var stats=Statistics.Calculate(result.Survey,result.Rows);
    Check(stats[0].Distribution[0].Percent==66.7m && stats[0].Distribution[1].Percent==33.3m,"Бір жауаптың үлесі");
    Check(stats[1].Distribution[0].Percent==100m && stats[1].Distribution[1].Percent==50m &&
        stats[1].Answered==2 && stats[1].Skipped==1,"Бірнеше жауап және бос жауап");
    Check(stats[2].Average==3.33m,"Орташа баға");
    Check(stats[3].Comments.Length==2 && stats[3].Skipped==1,"Ашық сұрақ");
    var csv=Encoding.UTF8.GetString(CsvExport.Write(result.Survey,result.Rows,true));
    Check(csv.Contains("'=2+2") && csv.Contains("Сауал; \"\"пікір\"\""),"CSV формуласы, тырнақша және UTF-8");
    Check(db.Timeline(7,id).Sum(d=>d.Count)==3,"Күндік есеп");
    Reject(()=>db.Save(id,2,form,false),"Жауаптар түскен соң өңдеуді бұғаттау");
    Reject(()=>db.Manage(id,2,"delete",2),"Жаңа жауап келгенде жоюды тоқтату");
    var copy=db.Manage(id,2,"copy",3);
    Check(db.Find(copy) is {State:SurveyState.Draft,Total:0,Sample:false},"Жауапсыз көшірме");
    db.Manage(id,2,"close",3);
    Reject(()=>db.Submit(id,3,Guid.NewGuid(),first),"Аяқталған сауалнама");
    db.Manage(id,3,"open",3);
    db.Submit(id,4,Guid.NewGuid(),first);
    Check(new SurveyStore(Path.Combine(root,"test.db")).Find(id)!.Total==4,"Қайта ашу және дискіден оқу");
    db.Manage(id,4,"delete",4);
    db.Manage(copy,1,"delete",0);
    db.Initialize(true);
    Check(db.All().Count==0,"Каскадты жою және үлгілердің қайталанбауы");
    var demo=new SurveyStore(Path.Combine(root,"demo.db"));
    demo.Initialize(true);
    var list=demo.All();
    Check(list.Count==6 && list.Sum(x=>x.Total)==348,"Алғашқы үлгі деректері");
    var data=demo.Results(list[0].Id)!.Value;
    Check(Statistics.Calculate(data.Survey,data.Rows)[0].Distribution[0].Percent==52,"Үлгі есебіндегі 52%");

    var accounts = new AccountStore(Path.Combine(root, "demo.db"));
    var student = accounts.Register("Аяулым", "student@example.org", "TestStudent9", "student");
    var teacher = accounts.Register("Аружан", "teacher@example.org", "TestTeacher8", "teacher");
    Check(accounts.Authenticate(" STUDENT@example.org ", "TestStudent9") == student &&
        accounts.Authenticate("student@example.org", "wrong") == null, "Кіру және құпиясөзді тексеру");
    Reject(() => accounts.Register("Басқа", "Student@example.org", "Different1", "teacher"),
        "Бір поштамен екі рет тіркелуге болмайды");
    Reject(() => accounts.Register("Басқа", "fake@example.org", "Different1", "admin"),
        "Тіркелгенде әкімші рөлін алуға болмайды");

    var author = new SurveyStore(Path.Combine(root, "demo.db"), teacher.Id);
    var other = new SurveyStore(Path.Combine(root, "demo.db"), student.Id);
    var extended = form with { Questions = [
        new("Сабақ ұнады ма?", Kind.YesNo, true, []),
        new("Ұсыныс", Kind.ShortText, true, [])
    ]};
    var key = author.Save(null, 0, extended, false);
    Check(author.All().Count == 1 && other.All().Count == 0 && demo.All().Count == 6,
        "Жеке кабинет пен әкімші деректері бөлінген");
    Check(other.Find(key) == null && other.PublicForm(key) == null && !other.Catalog().Any(x=>x.Id==key),
        "Жоба басқа авторға да, каталогқа да көрінбейді");
    Reject(() => other.Save(key, 1, form, true), "Өзгенің сауалнамасын өңдеуге болмайды");
    Reject(() => other.Manage(key, 1, "delete", 0), "Өзгенің сауалнамасын жоюға болмайды");
    author.Manage(key, 1, "open", 0);
    Check(other.PublicForm(key)!.Form.Questions[0].Choices.SequenceEqual(["Иә","Жоқ"]) &&
        other.Catalog().Any(x=>x.Id==key), "Жарияланған сауалнама және Иә/Жоқ нұсқалары");
    Reject(() => other.Submit(key, 2, Guid.NewGuid(), [Answer.Choice(0), Answer.Written(new string('x',201))]),
        "Қысқа жауап 200 таңбамен шектеледі");
    other.Submit(key, 2, Guid.NewGuid(), [Answer.Choice(1), Answer.Written("Тәжірибе")]);
    Check(other.Results(key) == null && other.ResponseCount(key) == null &&
        other.Timeline(7).Sum(x=>x.Count) == 0 && author.Timeline(7).Sum(x=>x.Count) == 1,
        "Нәтижелер мен статистика тек авторға көрінеді");
    var privateData = author.Results(key)!.Value;
    Check(author.ResponseCount(key) == (1,2) &&
        Statistics.Calculate(privateData.Survey,privateData.Rows)[1].Comments.Single()=="Тәжірибе",
        "Қысқа жауап есепте сақталады");
    var draft = author.Manage(key, 2, "copy", 1);
    Check(author.Find(draft) != null && other.Find(draft) == null && demo.Find(draft) == null,
        "Көшірме автордың өзіне тиесілі");
    author.Manage(key, 2, "close", 1);
    Check(!other.Catalog().Any(x=>x.Id==key), "Жабық сауалнама каталогтан алынады");

    var directory = new MemberDirectory(Path.Combine(root, "demo.db"));
    var members = directory.List("АРУЖАН", "teacher", "active", 1);
    Check(members is { Total:2, Teachers:1, Students:1, Blocked:0, Matches:1 } &&
        members.Members.Single() is { Surveys:2, Registered:not null }, "Әкімші тізімі, рөл мен қазақша іздеу");
    Check(directory.List("STUDENT@EXAMPLE", "", "", 99).Members.Single().Id == student.Id &&
        directory.List("%", "", "", 1).Matches == 0, "Пошта бойынша іздеу және арнайы таңбалар");
    Reject(() => directory.Update(student.Id, 0, "admin", "active"), "Тізімнен әкімші рөлін тағайындауға болмайды");
    Reject(() => directory.Update(student.Id, 0, "student", "other"), "Белгісіз күй қабылданбайды");
    Check(!directory.Update(student.Id, 0, "student", "active") && accounts.IsCurrent(student.Id,"student",0),
        "Өзгеріссіз сақтау сессияны үзбейді");
    Check(directory.Update(teacher.Id, 0, "teacher", "blocked") &&
        accounts.Authenticate(teacher.Email, "TestTeacher8") == null && !accounts.IsCurrent(teacher.Id,"teacher",0),
        "Бұғатталғанда кіру мен ескі сессия тоқтайды");
    Check(directory.List("", "", "blocked", 1) is { Matches:1, Blocked:1 } && author.All().Count == 2 &&
        author.ResponseCount(key)!.Value.Total == 1, "Бұғаттау сауалнама мен жауаптарды сақтайды");
    Reject(() => directory.Update(teacher.Id, 0, "teacher", "active"), "Ескірген беттен өзгертуге болмайды");
    Check(directory.Update(teacher.Id, 1, "teacher", "active") && !accounts.IsCurrent(teacher.Id,"teacher",0) &&
        accounts.Authenticate(teacher.Email, "TestTeacher8") is { Revision:2 }, "Қайта ашқанда бұрынғы сессия жарамсыз");
    Check(directory.Update(teacher.Id, 2, "student", "active") && !accounts.IsCurrent(teacher.Id,"teacher",2) &&
        accounts.Authenticate(teacher.Email, "TestTeacher8") is { Role:"student", Revision:3 },
        "Рөл ауысқанда жаңа рөл қайта кіргеннен кейін қолданылады");

    var authConfig = new Microsoft.Extensions.Configuration.ConfigurationManager();
    var setupCode = Guid.NewGuid().ToString("N");
    authConfig["SAUAL_ADMIN_SETUP_HASH"] = Convert.ToHexString(
        System.Security.Cryptography.SHA256.HashData(Encoding.UTF8.GetBytes(setupCode)));
    var access = new AdminAccess(Path.Combine(root, "demo.db"), authConfig);
    var http = new Microsoft.AspNetCore.Http.DefaultHttpContext();
    var adminPass = Guid.NewGuid().ToString("N");
    Reject(() => access.SetPassword(http, "bad", adminPass, adminPass), "Қате код әкімші құпиясөзін орнатпайды");
    Reject(() => access.SetPassword(http, setupCode, adminPass, "bad"), "Құпиясөздерді салыстыру");
    access.SetPassword(http, setupCode, adminPass, adminPass);
    Check(access.IsSet && access.Authenticate(adminPass) && !access.Authenticate(setupCode),
        "Жеке құпиясөз арқылы әкімшіге кіру");
    Reject(() => access.SetPassword(http, setupCode, adminPass, adminPass), "Бір реттік код екінші рет қолданылмайды");
    authConfig["SAUAL_ADMIN_PASSWORD"] = "ExistingAdminSetting";
    var configured = new AdminAccess(Path.Combine(root, "demo.db"), authConfig);
    Check(configured.Authenticate("ExistingAdminSetting") && !configured.Authenticate(adminPass),
        "Сервердегі әкімші құпиясөзіне басымдық беріледі");

    var oldAccounts = Path.Combine(root, "old-accounts.db");
    using (var oldDb = new SqliteConnection($"Data Source={oldAccounts}"))
    {
        oldDb.Open();
        using var command = oldDb.CreateCommand();
        command.CommandText = """
            CREATE TABLE Accounts(Id TEXT PRIMARY KEY,Name TEXT,Email TEXT,EmailKey TEXT,PasswordHash TEXT,Role TEXT);
            INSERT INTO Accounts VALUES('old','Айдана','old@example.org','OLD@EXAMPLE.ORG','unused','student');
            CREATE TABLE Surveys(Id TEXT PRIMARY KEY,OwnerId TEXT);
            PRAGMA user_version = 2;
            """;
        command.ExecuteNonQuery();
    }
    var previous = new SurveyStore(oldAccounts);
    previous.Initialize(false);
    previous.Initialize(false);
    Check(new MemberDirectory(oldAccounts).List("", "", "", 1).Members.Single() is
        { Name:"Айдана", Registered:null, Blocked:false, Revision:0 }, "Алдыңғы аккаунттар сақталады");
    var oldAccess = new AdminAccess(oldAccounts, new Microsoft.Extensions.Configuration.ConfigurationManager());
    Reject(() => oldAccess.SetPassword(http, "", adminPass, adminPass), "Кодсыз қашықтан әкімші құруға болмайды");

    // Simulate a version 1 database created before personal accounts.
    var legacyFile = Path.Combine(root, "legacy.db");
    using (var legacy = new SqliteConnection($"Data Source={legacyFile}"))
    {
        legacy.Open();
        using var command = legacy.CreateCommand();
        command.CommandText = """
            CREATE TABLE Surveys (Id TEXT PRIMARY KEY, Title TEXT, Description TEXT, Theme TEXT,
                State INTEGER, Revision INTEGER, Sample INTEGER, Created TEXT);
            INSERT INTO Surveys VALUES ('old','Сақталған сауалнама','','study',1,1,0,'2025-01-01');
            PRAGMA user_version = 1;
            """;
        command.ExecuteNonQuery();
    }
    var migrated = new SurveyStore(legacyFile);
    migrated.Initialize(true);
    migrated.Initialize(true);
    Check(migrated.All().Single().Id == "old" && migrated.Catalog().Single().Id == "old" &&
        new SurveyStore(legacyFile, student.Id).Find("old") == null, "Бұрынғы деректерді сақтау");
    Console.WriteLine($"Барлығы {checks} тексеріс сәтті өтті.");
}
finally
{
    SqliteConnection.ClearAllPools();
    if(Directory.Exists(root)) Directory.Delete(root,true);
}
