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
    var extended = new FormData("Алты түр","Тексеру","survey",[
        new("Иә ме?",Kind.YesNo,true,["Жарамсыз"]), new("Қысқа жауап",Kind.ShortText,true,[])
    ]);
    var extendedId=db.Save(null,0,extended,true);
    var extendedSurvey=db.Find(extendedId)!;
    Check(extendedSurvey.Form.Questions[0].Choices.SequenceEqual(new[]{"Иә","Жоқ"}),"Иә / Жоқ нұсқалары");
    Reject(()=>db.Submit(extendedId,1,Guid.NewGuid(),[Answer.Choice(0),Answer.Written(new string('а',151))]),"Қысқа мәтін шегі");
    Reject(()=>db.Submit(extendedId,1,Guid.NewGuid(),[Answer.Choice(0,1),Answer.Written("Жауап")]),"Иә / Жоқ бір таңдау");
    db.Submit(extendedId,1,Guid.NewGuid(),[Answer.Choice(0),Answer.Written("Жауап")]);
    var extendedResult=db.Results(extendedId)!.Value;
    var extendedStats=Statistics.Calculate(extendedResult.Survey,extendedResult.Rows);
    Check(extendedStats[0].Distribution[0].Percent==100 && extendedStats[1].Comments.Single()=="Жауап","Жаңа сұрақ түрлерінің статистикасы");
    var accounts=new AccountStore(Path.Combine(root,"test.db"));
    accounts.Initialize("owner-test-password");
    var alice=accounts.Register("alice123","Alice","test-password-1");
    var bob=accounts.Register("bob123","Bob","test-password-2");
    Check(accounts.Authenticate("ALICE123","test-password-1")?.Id==alice.Id && accounts.Authenticate("alice123","bad")==null,"Логин және құпиясөз");
    Reject(()=>accounts.Register("alice123","Other","test-password-3"),"Бірегей логин");
    Check(alice.PasswordHash!="test-password-1","Құпиясөз хэші");
    var privateId=db.Save(null,0,form,true,alice.Id);
    Check(db.All(alice.Id).Any(x=>x.Id==privateId) && !db.All(bob.Id).Any(x=>x.Id==privateId),"Жеке кабинет");
    Check(db.Find(privateId,bob.Id)==null && db.Results(privateId,bob.Id)==null,"Бөгде сауалнама қорғанысы");
    Reject(()=>db.Manage(privateId,1,"delete",0,bob.Id),"Бөгде сауалнаманы жоюға болмайды");
    db.Submit(privateId,1,Guid.NewGuid(),first,alice.Id);
    db.Submit(privateId,1,Guid.NewGuid(),second,bob.Id);
    Reject(()=>db.Submit(privateId,1,Guid.NewGuid(),first,bob.Id),"Бір аккаунт бір жауап");
    Check(db.Results(privateId,alice.Id)!.Value.Rows.Count==2,"Екі қатысушының жауабы");
    var ownerAccount=accounts.Authenticate(AccountStore.OwnerLogin,"owner-test-password")!;
    Check(ownerAccount.Role=="SuperAdmin","Бас әкімші рөлі");
    Reject(()=>accounts.Manage(alice.Id,bob.Id,"block"),"Қарапайым аккаунтқа әкімші әрекеті тыйым салынған");
    accounts.Manage(ownerAccount.Id,bob.Id,"block");
    Check(accounts.Authenticate("bob123","test-password-2")==null,"Бұғатталған аккаунт кірмейді");
    accounts.Manage(ownerAccount.Id,bob.Id,"unblock");
    accounts.Manage(ownerAccount.Id,bob.Id,"grant");
    Check(accounts.Authenticate("bob123","test-password-2")?.Role=="Admin","Әкімші рөлін беру");
    accounts.Manage(ownerAccount.Id,bob.Id,"revoke");
    var demo=new SurveyStore(Path.Combine(root,"demo.db"));
    demo.Initialize(true);
    var list=demo.All();
    Check(list.Count==6 && list.Sum(x=>x.Total)==348,"Алғашқы үлгі деректері");
    var data=demo.Results(list[0].Id)!.Value;
    Check(Statistics.Calculate(data.Survey,data.Rows)[0].Distribution[0].Percent==52,"Үлгі есебіндегі 52%");
    Console.WriteLine($"Барлығы {checks} тексеріс сәтті өтті.");
}
finally
{
    SqliteConnection.ClearAllPools();
    if(Directory.Exists(root)) Directory.Delete(root,true);
}
