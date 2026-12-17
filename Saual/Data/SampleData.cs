using Saual.Domain;

namespace Saual.Data;

// Барлық бастапқы дерек қорғаныста мүмкіндіктерді көрсету үшін жасалған.
internal static class SampleData
{
    static Question One(string text, params string[] choices) => new(text,Kind.Single,true,choices);
    static Question Many(string text, params string[] choices) => new(text,Kind.Multiple,true,choices);
    static Question Rating(string text) => new(text,Kind.Rating,true,[]);
    static Question Text(string text) => new(text,Kind.Text,false,[]);

    public static void Add(Database db)
    {
        var random = new Random(1825);
        var now = Labels.Now;
        void AddForm(string title,string description,string theme,int age,SurveyState state,
                     int count,Question[] questions,string[] comments)
        {
            var form = Rules.Validate(new(title,description,theme,questions));
            var id = SurveyStore.Create(db,form,state,now.AddDays(-age),true);
            for (int n=0; n<count; n++)
            {
                var answers = form.Questions.Select((q,i) => q.Kind switch
                {
                    Kind.Rating => Answer.Choice(random.Next(10) switch { 0=>0, 1=>1, 2=>2, <6=>3, _=>4 }),
                    Kind.Text => Answer.Written(n < comments.Length ? comments[n] : ""),
                    Kind.Multiple => Answer.Choice(Enumerable.Range(0,q.Choices.Length)
                        .Where(j => j==n%q.Choices.Length || random.Next(4)==0).ToArray()),
                    // Тексеруге ыңғайлы үлестірім (52, 28, 15 және 5 жауап).
                    _ when theme=="study" && i==0 => Answer.Choice(n switch { <52=>0, <80=>1, <95=>2, _=>3 }),
                    _ => Answer.Choice(random.Next(q.Choices.Length))
                }).ToArray();
                Rules.ValidateAnswers(form.Questions,answers);
                double days = state == SurveyState.Closed ? 4 + random.NextDouble()*(age-4)
                                                         : Math.Pow(random.NextDouble(),1.42)*age;
                SurveyStore.InsertResponse(db,id,Guid.NewGuid().ToString("N"),answers,now.AddDays(-days));
            }
        }

        AddForm("Оқу сапасына қанағаттану", "Сабақ форматы мен оқу материалдары туралы пікіріңізді бөлісіңіз.",
            "study",7,SurveyState.Live,100,[
                One("Сізге қай оқу форматы ыңғайлы?", "Аудиторияда", "Аралас форматта", "Онлайн", "Айырмашылығы жоқ"),
                Rating("Сабақтың түсініктілігін қалай бағалайсыз?"),
                Many("Қандай материалдар сізге көбірек көмектеседі?", "Бейнесабақтар","Дәріс конспектілері","Практикалық тапсырмалар","Топтық жобалар"),
                One("Оқытушыдан кері байланыс қаншалықты жиі аласыз?","Әр сабақта","Аптасына бір рет","Сирек"),
                Rating("Практикалық сабақтардың сапасына қандай баға бересіз?"),
                Text("Оқу сапасын арттыру үшін не ұсынар едіңіз?")
            ],["Зертханалық сабақтарға көбірек уақыт бөлінсе екен.","Әр бөлімге қысқа бейнесабақ қоссаңыздар.","Шағын топпен жоба жасағым келеді.","Тапсырмаларды алдын ала жариялауды ұсынамын."]);
        AddForm("Цифрлық құралдарды пайдалану","Студенттердің цифрлық оқу құралдарын қалай пайдаланатынын зерттейміз.",
            "monitor",9,SurveyState.Live,86,[
                One("Қай құрылғыны жиі қолданасыз?","Ноутбук","Телефон","Компьютер","Планшет"),
                Many("Қандай қызметтерді қолданасыз?","Бұлттық сақтау","Бейнебайланыс","Онлайн тест","Электрондық кітапхана"),
                Rating("Оқу платформасының қолайлылығын бағалаңыз."),Text("Қандай жаңа мүмкіндік қажет?")
            ],["Офлайн режим.","Ортақ күнтізбе.","Тапсырмалар туралы еске салу."]);
        AddForm("Кампус асханасының қызметі","Тағам сапасы мен қызмет көрсету деңгейін бағалаңыз.",
            "cafe",11,SurveyState.Draft,0,[
                One("Асханаға қаншалықты жиі барасыз?","Күн сайын","Аптасына бірнеше рет","Сирек"),
                Rating("Тағам сапасын бағалаңыз."),Rating("Бағасы қаншалықты қолайлы?"),
                Many("Мәзірге не қосқанын қалайсыз?","Салаттар","Жемістер","Сорпа","Сүт өнімдері"),
                Text("Қосымша ұсынысыңыз бар ма?")
            ],[]);
        AddForm("Кітапхана қызметінің сапасы","Кітапхана қызметін жақсартуға көмектесіңіз.",
            "library",14,SurveyState.Closed,74,[
                Rating("Кітапхана қызметіне қаншалықты ризасыз?"),
                One("Қай форматты таңдайсыз?","Қағаз кітап","Электрондық кітап","Аудиокітап"),
                Many("Сізге қандай қызметтер қажет?","Кітапқа тапсырыс беру","Оқу залы","Көшірме жасау"),
                Text("Қандай кітапты кітапханадан таппадыңыз?")
            ],["Бағдарламалау бойынша практикум.","Деректер құрылымы туралы кітап."]);
        AddForm("Студенттік іс-шаралар", "Келесі семестрдегі іс-шараларды бірге жоспарлайық.",
            "people",18,SurveyState.Live,56,[
                Many("Неге қатысқыңыз келеді?","Пікірсайыс","Спорт","Хакатон","Концерт"),
                One("Қай уақыт ыңғайлы?","Түске дейін","Түстен кейін","Кешке"),
                Text("Қандай іс-шара өткізуді ұсынасыз?")
            ],["Зияткерлік сайыс.","Кинокеш.","Кітап алмасу күні."]);
        AddForm("Кәсіби практика нәтижелері","Практикадан алған тәжірибеңізбен бөлісіңіз.",
            "work",24,SurveyState.Closed,32,[
                Rating("Практиканың пайдасын бағалаңыз."),Rating("Жетекшінің қолдауын бағалаңыз."),
                One("Осы салада жұмыс істегіңіз келе ме?","Иә","Жоқ","Әлі шешкен жоқпын"),
                Text("Ең пайдалы тапсырма қандай болды?")
            ],["Дерекқор жобалау.","Жобаны таныстыру."]);
    }
}
