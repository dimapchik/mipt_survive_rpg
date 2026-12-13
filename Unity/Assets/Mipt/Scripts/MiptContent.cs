using System;
using System.Collections.Generic;
using System.Linq;

namespace MiptRpg
{
    [Serializable] public sealed class Course
    {
        public string id, name, task;
        public int day, requiredAttendance, requiredHomework, threshold;
        public Course(string id, string name, string task, int day, int threshold)
        { this.id=id; this.name=name; this.task=task; this.day=day; this.threshold=threshold; requiredAttendance=2; requiredHomework=2; }
        public int Opens { get { return day*1440+540; } }
        public int Deadline { get { return day*1440+1080; } }
    }
    [Serializable] public sealed class Lesson
    {
        public string id, course, title; public int day, minute;
        public Lesson(string id,string course,string title,int day,int minute)
        { this.id=id; this.course=course; this.title=title; this.day=day; this.minute=minute; }
        public int Start { get { return day*1440+minute; } }
        public int End { get { return Start+90; } }
    }
    [Serializable] public sealed class Skill
    {
        public string id, branch, name, description, parent; public int cost, tier;
        public Skill(string id,string branch,string name,string description,string parent,int cost,int tier)
        { this.id=id; this.branch=branch; this.name=name; this.description=description; this.parent=parent; this.cost=cost; this.tier=tier; }
    }
    public sealed class Place
    {
        public string id, name, kind; public float x,z;
        public Place(string id,string name,string kind,float x,float z) { this.id=id;this.name=name;this.kind=kind;this.x=x;this.z=z; }
    }
    public sealed class Reply
    {
        public string text,next,reward;
        public Reply(string text,string next,string reward="") {this.text=text;this.next=next;this.reward=reward;}
    }
    public sealed class Dialogue
    {
        public string id,npc,text; public Reply[] replies;
        public Dialogue(string id,string npc,string text,params Reply[] replies) {this.id=id;this.npc=npc;this.text=text;this.replies=replies;}
    }
    public static class Content
    {
        public const string Version="0.2.0";
        public const int EndOfWeek=6*1440+1320;
        public static readonly string[] Days={"Понедельник","Вторник","Среда","Четверг","Пятница","Суббота","Воскресенье"};
        public static readonly string[] ShortDays={"ПН","ВТ","СР","ЧТ","ПТ","СБ","ВС"};
        public static readonly Course[] Courses={
            new Course("math","Матанализ","Два листка задач и устный зачёт",2,15),
            new Course("physics","Физика","Два отчёта и защита лабораторной",4,16),
            new Course("code","Программирование","Две задачи и защита проекта",6,17)
        };
        public static readonly Lesson[] Lessons={
            new Lesson("m1","math","Лекция: пределы",0,540),
            new Lesson("p1","physics","Лекция: механика",0,645),
            new Lesson("c1","code","Практикум: алгоритмы",0,780),
            new Lesson("m2","math","Семинар: производные",1,540),
            new Lesson("p2","physics","Семинар: энергия",1,645),
            new Lesson("c2","code","Практикум: структуры",1,780),
            new Lesson("m3","math","Консультация перед зачётом",2,540),
            new Lesson("p3","physics","Лабораторная работа",3,540),
            new Lesson("c3","code","Семинар: тестирование",4,645),
            new Lesson("c4","code","Консультация по проекту",5,645)
        };
        public static readonly Skill[] Skills={
            new Skill("notes","Учёба","Конспектирование","+1 знание при самостоятельном разборе материала.","",1,0),
            new Skill("practice","Учёба","Метод решения","+1 знание при выполнении домашней работы.","notes",1,1),
            new Skill("exam","Учёба","Системное мышление","+2 балла на любой защите.","practice",2,2),
            new Skill("contact","Общение","Первый контакт","+5 настроения за каждый первый полезный разговор.","",1,0),
            new Skill("group","Общение","Учебная группа","+1 знание при совместной подготовке.","contact",1,1),
            new Skill("support","Общение","Поддержка друзей","+1 балл на защите; разговор восстанавливает ещё 15 настроения.","group",2,2),
            new Skill("routine","Восстановление","Режим дня","Час отдыха восстанавливает ещё 15 энергии.","",1,0),
            new Skill("stamina","Восстановление","Выносливость","Расход энергии от занятий и досуга ниже на 20%.","routine",1,1),
            new Skill("balance","Восстановление","Антистресс","Футбол и фильм дают ещё 15 настроения и 5 концентрации.","stamina",2,2)
        };
        public static readonly Place[] Places={
            new Place("bed","Кровать · отдых и следующий день","bed",-14,-7),
            new Place("notes","Конспект · подобрать","pickup",-10,-8),
            new Place("apple","Яблоко · подобрать","pickup",-15,-9),
            new Place("asya","Ася · старшекурсница","npc",-14,7),
            new Place("desk","Боталка · домашние задания","desk",-10,7),
            new Place("lecturer","Аудитория · пары","npc",0,7),
            new Place("professor","Преподаватель · защиты","npc",12,7),
            new Place("vendor","Буфет · еда и кофе","npc",-4,0),
            new Place("lev","Лёва · одногруппник","npc",0,-6),
            new Place("football","Футбольная площадка","football",11,-5),
            new Place("cinema","Киноклуб · вечерний фильм","cinema",11,-10)
        };
        public static readonly Dialogue[] Dialogues={
            new Dialogue("asya.root","asya","Привет, первокурсник. Неделя кажется длинной, пока не замечаешь три разных дедлайна. О чём поговорим?",
                new Reply("Как закрыть матанализ?","asya.math"),
                new Reply("Ты тоже боялась первой сессии?","asya.story"),
                new Reply("Есть совет по подготовке?","asya.advice","asya_advice"),
                new Reply("Спасибо, пойду заниматься.","")),
            new Dialogue("asya.math","asya","Два посещения, два листка домашней работы и ответ у преподавателя в среду с 09:00 до 18:00. Самостоятельная работа даёт знания, но не заменяет посещаемость.",
                new Reply("То есть пары всё-таки обязательны?","asya.classes"),
                new Reply("Вернёмся к остальному.","asya.root")),
            new Dialogue("asya.classes","asya","Да. Три возможности по матанализу: понедельник, вторник и среда в девять. Нужно хотя бы две. Если опоздаешь больше чем на пятнадцать минут, отметку уже не получить.",
                new Reply("Открою недельное расписание.","")),
            new Dialogue("asya.story","asya","На первом курсе я считала, что сон можно одолжить у следующей недели. Оказалось, на защите нужен не только конспект, но и работающая голова.",
                new Reply("Знакомо. А как теперь планируешь?","asya.advice","asya_advice"),
                new Reply("Спасибо, что рассказала.","")),
            new Dialogue("asya.advice","asya","После пары сделай один небольшой блок домашки. Перед защитой проверь концентрацию, а не только знания. И используй дерево навыков: специализация действительно меняет подготовку.",
                new Reply("Запомню. Спасибо за совет.","")),
            new Dialogue("lev.root","lev","Я между боталкой и двором. Если всё время сидеть над задачами, начинаешь видеть интегралы даже на футбольном поле.",
                new Reply("Давай готовиться вместе?","lev.group"),
                new Reply("Почему ты играешь в футбол перед дедлайном?","lev.football"),
                new Reply("Нервничаю из-за недели.","lev.support","lev_support"),
                new Reply("Ещё увидимся.","")),
            new Dialogue("lev.group","lev","Раз в день можем разобрать одну домашнюю работу вместе. Это час, плюс знания и настроение. Выбери предмет в меню совместной подготовки — я не умею угадывать твои дедлайны.",
                new Reply("Хорошо, сначала посмотрю предметы.","")),
            new Dialogue("lev.football","lev","Полтора часа игры тратят силы, зато прочищают голову. Кино спокойнее, но занимает два часа. Я выбираю по тому, чего мне сейчас не хватает.",
                new Reply("Звучит разумно.","lev.root")),
            new Dialogue("lev.support","lev","Разобьём неделю на маленькие решения. Сейчас ближайшая пара, потом один листок. Не надо мысленно сдавать все три предмета одновременно.",
                new Reply("Стало спокойнее. Спасибо.","")),
            new Dialogue("lecturer.root","lecturer","Проходите. Здесь идут пары по расписанию. Ваше присутствие не считается автоматически: подойдите и выберите посещение текущей пары.",
                new Reply("Что даёт посещение?","lecturer.rules"),
                new Reply("Можно просто сделать больше домашки?","lecturer.attendance"),
                new Reply("Как не пропустить начало?","lecturer.clock","lecturer_advice"),
                new Reply("До начала пары.","")),
            new Dialogue("lecturer.rules","lecturer","Полтора часа дают две единицы знаний и двадцать опыта. По каждому предмету нужны хотя бы два посещения. Отмеченные пары остаются в вашем недельном расписании.",
                new Reply("Понятно.","lecturer.root")),
            new Dialogue("lecturer.attendance","lecturer","Домашняя работа и посещаемость — разные требования. Если пропустили пару, ищите следующую именно по этому предмету. После последней возможности её уже не заменить.",
                new Reply("Проверю расписание.","")),
            new Dialogue("lecturer.clock","lecturer","Можно прийти за пятнадцать минут или опоздать максимум на пятнадцать. Если раньше — дождитесь начала. Чтение диалога и ходьба время не тратят, но занятия, ожидание и досуг тратят.",
                new Reply("Спасибо, теперь понятно.","")),
            new Dialogue("professor.root","professor","Принимаю три защиты на этой неделе. По каждому предмету свой день, своя подготовка и собственный дедлайн.",
                new Reply("Когда сдавать каждый предмет?","professor.dates"),
                new Reply("Как оценивается ответ?","professor.score"),
                new Reply("Что будет при просрочке?","professor.debt"),
                new Reply("Я ещё подготовлюсь.","")),
            new Dialogue("professor.dates","professor","Матанализ — среда, физика — пятница, программирование — воскресенье. Окно защиты с 09:00 до 18:00. Сам ответ длится час: начинайте не позже 17:00.",
                new Reply("А какие требования?","professor.score"),
                new Reply("Записал.","")),
            new Dialogue("professor.score","professor","Балл — удвоенные знания по предмету, домашние работы, концентрация и навыки. Но сначала два посещения, две домашние работы, энергия не ниже двадцати и концентрация не ниже тридцати. Всё видно в списке предметов.",
                new Reply("Спасибо за прозрачные критерии.","")),
            new Dialogue("professor.debt","professor","После срока появляется академический долг. Неделю можно доиграть и закрыть остальные предметы, но идеальный итог уже не получится. Одна неудачная попытка до дедлайна ещё не означает долг.",
                new Reply("Постараюсь не затягивать.","")),
            new Dialogue("vendor.root","vendor","Яблоки и кофе. У нас даже очередь включена в стоимость игрового времени.",
                new Reply("Что лучше взять?","vendor.items"),
                new Reply("Как проходит ваша неделя?","vendor.story","vendor_story"),
                new Reply("Я пока посмотрю меню.","")),
            new Dialogue("vendor.items","vendor","Яблоко даёт двадцать пять энергии, кофе — двадцать пять концентрации, но немного снижает настроение. Покупка кладёт предмет в рюкзак — потом не забудьте его использовать.",
                new Reply("Спасибо!","")),
            new Dialogue("vendor.story","vendor","В понедельник все говорят, что будут готовиться заранее. В воскресенье просят кофе покрепче. Может, ваша неделя получится иначе?",
                new Reply("Попробую. Хорошего дня!",""))
        };
        public static Course Course(string id) { return Courses.FirstOrDefault(c=>c.id==id); }
        public static Place Place(string id) { return Places.FirstOrDefault(p=>p.id==id); }
        public static Skill Skill(string id) { return Skills.FirstOrDefault(s=>s.id==id); }
        public static Dialogue Dialogue(string id) { return Dialogues.FirstOrDefault(d=>d.id==id); }
        public static string Time(int absolute) { int m=absolute%1440; return (m/60).ToString("00")+":"+(m%60).ToString("00"); }
        public static string Date(int absolute) { return ShortDays[Math.Min(6,absolute/1440)]+" "+Time(absolute); }
    }
}
