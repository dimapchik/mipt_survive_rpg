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
        public string id, name, kind, location; public float x,z;
        public Place(string id,string name,string kind,string location,float x,float z) { this.id=id;this.name=name;this.kind=kind;this.location=location;this.x=x;this.z=z; }
    }
    public sealed class Location
    {
        public string id,name,description;
        public Location(string id,string name,string description) {this.id=id;this.name=name;this.description=description;}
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
    public sealed class QuestGoal
    {
        public string command,id,label; public int count;
        public QuestGoal(string command,string id,string label,int count=1)
        {this.command=command;this.id=id;this.label=label;this.count=count;}
    }
    public sealed class SideQuest
    {
        public string id,npc,title,description,thanks; public int xp,money,apples; public QuestGoal[] goals;
        public SideQuest(string id,string npc,string title,string description,string thanks,int xp,int money,int apples,params QuestGoal[] goals)
        {this.id=id;this.npc=npc;this.title=title;this.description=description;this.thanks=thanks;this.xp=xp;this.money=money;this.apples=apples;this.goals=goals;}
    }
    public static class Content
    {
        public const string Version="0.5.0";
        public const int EndOfWeek=6*1440+1320;
        public static readonly string[] Days={"Понедельник","Вторник","Среда","Четверг","Пятница","Суббота","Воскресенье"};
        public static readonly string[] ShortDays={"ПН","ВТ","СР","ЧТ","ПТ","СБ","ВС"};
        public static readonly SideQuest[] Quests={
            new SideQuest("study_help","asya","Разобраться и объяснить",
                "Поможешь мне проверить план самостоятельной подготовки? Дважды разбери материал по любым незакрытым предметам, а потом расскажи, как прошло.",
                "Теперь ты умеешь не только переписывать, но и разбирать материал. Спасибо за помощь!",30,40,0,
                new QuestGoal("Study","","Разобрать материал по любому незакрытому предмету",2)),
            new SideQuest("film_club","liza","Первое заседание киноклуба",
                "Нам нужен ещё один зритель! Посмотри фильм в общаге после того, как возьмёшь задание, и возвращайся обсудить впечатления.",
                "Отличный вечер! В следующий раз вместе выберем фильм.",20,25,0,
                new QuestGoal("Film","","Посмотреть фильм в общаге")),
            new SideQuest("friendly_match","sasha","Товарищеский матч",
                "Тимур давно не выбирался из задач. Пообщайся с ним на площадке и сыграй один матч. Порядок не важен; потом зайди ко мне.",
                "Спасибо! Теперь у команды есть и игрок, и болельщик.",30,40,0,
                new QuestGoal("Chat","timur","Пообщаться с Тимуром на площадке · 40 мин"),
                new QuestGoal("Football","","Сыграть в футбол · 90 мин")),
            new SideQuest("apple_for_games","sonya","Перекус к настолкам",
                "Принесёшь яблоко к вечерним настолкам? Можно подобрать его в общаге или купить в буфете / автомате. При сдаче я заберу одно яблоко из рюкзака.",
                "Спасибо за перекус! Вот деньги за яблоко и небольшая благодарность.",20,35,1)
        };
        public static readonly Course[] Courses={
            new Course("math","Матанализ","Два листка задач и устный зачёт",2,22),
            new Course("cpp","Разработка на C++","Два задания на C++ и защита кода",4,24),
            new Course("code","Программирование","Две задачи и защита проекта",6,26)
        };
        public static readonly Lesson[] Lessons={
            new Lesson("m1","math","Лекция: пределы",0,540),
            new Lesson("p1","cpp","Лекция: память и указатели",0,645),
            new Lesson("c1","code","Практикум: алгоритмы",0,780),
            new Lesson("m2","math","Семинар: производные",1,540),
            new Lesson("p2","cpp","Практикум: классы и RAII",1,645),
            new Lesson("c2","code","Практикум: структуры",1,780),
            new Lesson("m3","math","Консультация перед зачётом",2,540),
            new Lesson("p3","cpp","Лабораторная: STL и отладка",3,540),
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
        public static readonly Location[] Locations={
            new Location("dorm","Общага","Сон, кино, настолки и приставка. Даня, Лиза и Соня ждут в гостиной."),
            new Location("study","Боталка","Домашние работы и разбор материала. Ася, Лёва, Миша и Вера."),
            new Location("classroom","Аудитория","Обязательные пары по расписанию. Отметь посещение у преподавателя."),
            new Location("faculty","Кабинет профессора","Защиты матанализа, разработки на C++ и программирования."),
            new Location("field","Футбольная площадка","Матч, общение с Сашей и Тимуром, автомат с яблоками и кофе."),
            new Location("cafe","Буфет","Покупки и разговор с буфетчицей. Расходники восстанавливают состояние.")
        };
        public static readonly Place[] Places={
            new Place("bed","Кровать · сон и отдых","bed","dorm",-10,5),
            new Place("notes","Конспект · подобрать","pickup","dorm",-10,-2),
            new Place("apple","Яблоко · подобрать","pickup","dorm",-5,-2),
            new Place("danya","Даня · сосед","npc","dorm",-5,5),
            new Place("liza","Лиза · киноман","npc","dorm",9,5),
            new Place("sonya","Соня · настолки","npc","dorm",9,-2),
            new Place("cinema","Кино · посмотреть фильм","cinema","dorm",3,5),
            new Place("boardgames","Настольные игры","boardgames","dorm",3,-2),
            new Place("console","Игровая приставка","console","dorm",-10,-6),
            new Place("asya","Ася · старшекурсница","npc","study",-10,5),
            new Place("desk","Стол · домашние задания","desk","study",-4,5),
            new Place("lev","Лёва · готовиться вместе","npc","study",4,5),
            new Place("misha","Миша · разработчик C++","npc","study",10,5),
            new Place("vera","Вера · матанализ","npc","study",-7,-2),
            new Place("lecturer","Преподаватель · пары","npc","classroom",0,5),
            new Place("professor","Профессор · защиты","npc","faculty",0,5),
            new Place("football","Мяч · начать матч","football","field",0,2),
            new Place("sasha","Саша · капитан","npc","field",-9,4),
            new Place("timur","Тимур · болельщик","npc","field",9,4),
            new Place("vending","Автомат · еда и кофе","vending","field",10,-4),
            new Place("vendor","Буфетчица · еда и кофе","npc","cafe",0,4)
        };
        public static readonly Dialogue[] Dialogues={
            new Dialogue("asya.root","asya","Привет, первокурсник. Неделя кажется длинной, пока не замечаешь три разных дедлайна. О чём поговорим?",
                new Reply("Как закрыть матанализ?","asya.math"),
                new Reply("Ты тоже боялась первой сессии?","asya.story"),
                new Reply("Есть совет по подготовке?","asya.advice","asya_advice"),
                new Reply("Спасибо, пойду заниматься.","")),
            new Dialogue("asya.math","asya","Два посещения и два листка дают допуск, но не гарантируют проходной балл. Нужны дополнительная подготовка или навыки, затем ответ у преподавателя в среду с 09:00 до 18:00. Самостоятельная работа даёт знания, но не заменяет посещаемость.",
                new Reply("То есть пары всё-таки обязательны?","asya.classes"),
                new Reply("Вернёмся к остальному.","asya.root")),
            new Dialogue("asya.classes","asya","Да. Три возможности по матанализу: понедельник, вторник и среда в девять. Нужно хотя бы две. Если опоздаешь больше чем на пятнадцать минут, отметку уже не получить.",
                new Reply("Открою недельное расписание.","")),
            new Dialogue("asya.story","asya","На первом курсе я считала, что сон можно одолжить у следующей недели. Оказалось, на защите нужен не только конспект, но и работающая голова.",
                new Reply("Знакомо. А как теперь планируешь?","asya.advice","asya_advice"),
                new Reply("Спасибо, что рассказала.","")),
            new Dialogue("asya.advice","asya","Два посещения и два ДЗ без навыков дают лишь 18 баллов даже при полной концентрации. Для матанализа нужно 22. Разбери материал или усили подготовку навыком. Перед защитой проверь концентрацию, а не только знания. И используй дерево навыков: специализация действительно меняет подготовку.",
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
            new Dialogue("lecturer.rules","lecturer","Полтора часа дают две единицы знаний и двадцать опыта при продуктивности 100%. При низких показателях знаний меньше. По каждому предмету нужны хотя бы два посещения. Отмеченные пары остаются в вашем недельном расписании.",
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
            new Dialogue("professor.dates","professor","Матанализ — среда, разработка на C++ — пятница, программирование — воскресенье. Окно защиты с 09:00 до 18:00. Сам ответ длится час: начинайте не позже 17:00.",
                new Reply("А какие требования?","professor.score"),
                new Reply("Записал.","")),
            new Dialogue("professor.score","professor","Балл — удвоенные знания по предмету, домашние работы, концентрация и навыки. Но сначала два посещения, две домашние работы, здоровье, энергия и настроение не ниже двадцати, концентрация не ниже тридцати. Всё видно в списке предметов.",
                new Reply("Спасибо за прозрачные критерии.","")),
            new Dialogue("professor.debt","professor","После срока появляется академический долг. Неделю можно доиграть и закрыть остальные предметы, но идеальный итог уже не получится. Одна неудачная попытка до дедлайна ещё не означает долг.",
                new Reply("Постараюсь не затягивать.","")),
            new Dialogue("vendor.root","vendor","Яблоки и кофе. У нас даже очередь включена в стоимость игрового времени.",
                new Reply("Что лучше взять?","vendor.items"),
                new Reply("Как проходит ваша неделя?","vendor.story","vendor_story"),
                new Reply("Я пока посмотрю меню.","")),
            new Dialogue("vendor.items","vendor","Яблоко даёт пять здоровья и двадцать пять энергии, кофе — двадцать пять концентрации, но немного снижает настроение. Покупка кладёт предмет в рюкзак — потом не забудьте его использовать.",
                new Reply("Спасибо!","")),
            new Dialogue("vendor.story","vendor","В понедельник все говорят, что будут готовиться заранее. В воскресенье просят кофе покрепче. Может, ваша неделя получится иначе?",
                new Reply("Попробую. Хорошего дня!","")),
            new Dialogue("danya.root","danya","В комнате снова кто-то компилирует проект до рассвета. Я сначала высыпаюсь: от недосыпа работа только растягивается.",
                new Reply("Как восстановиться?","danya.advice","danya_advice"),new Reply("Что есть в общаге?","danya.story"),new Reply("До встречи.","")),
            new Dialogue("danya.advice","danya","Сон возвращает здоровье и силы. Час отдыха тоже помогает. Если здоровье, энергия, концентрация или настроение дойдут до нуля — неделя закончится.",new Reply("Спасибо, учту.","danya.root")),
            new Dialogue("danya.story","danya","Настолки, фильм и приставка. У каждого занятия своя цена времени и свой эффект.",new Reply("Понятно.","danya.root")),
            new Dialogue("liza.root","liza","Сегодня в киноклубе фантастика. Два часа без мыслей о дедлайнах иногда полезнее ещё одного уставшего подхода к задачам.",
                new Reply("Что даёт фильм?","liza.advice","liza_advice"),new Reply("А как не забыть про пары?","liza.story"),new Reply("До встречи.","")),
            new Dialogue("liza.advice","liza","Немного энергии и концентрации, много настроения. Экран рядом: подойди и выбери просмотр.",new Reply("Спасибо, учту.","liza.root")),
            new Dialogue("liza.story","liza","Открой расписание до начала фильма. Во время просмотра игровые часы идут.",new Reply("Понятно.","liza.root")),
            new Dialogue("sonya.root","sonya","Есть короткая партия на сорок пять минут. После неё вернёшься к задачам с более свежей головой.",
                new Reply("Во что играем?","sonya.advice","sonya_advice"),new Reply("Зачем делать перерывы?","sonya.story"),new Reply("До встречи.","")),
            new Dialogue("sonya.advice","sonya","В кооперативную настолку: вместе выбираемся из лаборатории. Здесь важнее обсудить план, чем выиграть спор.",new Reply("Спасибо, учту.","sonya.root")),
            new Dialogue("sonya.story","sonya","Когда любой показатель не выше 35, подготовка замедляется. На 15 и ниже домашка занимает вдвое больше времени.",new Reply("Понятно.","sonya.root")),
            new Dialogue("misha.root","misha","C++ учит отвечать за время жизни объектов. Студенту тоже полезно следить за своим состоянием.",
                new Reply("Что будет на защите C++?","misha.advice","misha_advice"),new Reply("Как готовиться?","misha.story"),new Reply("До встречи.","")),
            new Dialogue("misha.advice","misha","Два задания, два посещения и защита в пятницу. На парах — память, RAII, классы и STL.",new Reply("Спасибо, учту.","misha.root")),
            new Dialogue("misha.story","misha","Разбери ошибку на маленьком примере и объясни владение памятью словами. Измученный мозг часто не замечает очевидного.",new Reply("Понятно.","misha.root")),
            new Dialogue("vera.root","vera","Я переписала доказательство три раза. Помогло не четвёртое переписывание, а перерыв и вопрос Асе.",
                new Reply("Есть совет по матану?","vera.advice","vera_advice"),new Reply("Как распределяешь неделю?","vera.story"),new Reply("До встречи.","")),
            new Dialogue("vera.advice","vera","После пары сделай домашку, пока понятны обозначения. Для зачёта нужны и знания, и посещения.",new Reply("Спасибо, учту.","vera.root")),
            new Dialogue("vera.story","vera","Сначала матанализ в среду, затем C++ в пятницу. У программирования срок в воскресенье; оставь на него силы.",new Reply("Понятно.","vera.root")),
            new Dialogue("sasha.root","sasha","Команда уже собралась. Хочешь на поле — подходи к мячу. Если сил мало, сначала перекуси.",
                new Reply("Сколько длится матч?","sasha.advice","sasha_advice"),new Reply("Где взять еду?","sasha.story"),new Reply("До встречи.","")),
            new Dialogue("sasha.advice","sasha","Полтора часа. Настроение и концентрация растут, энергия падает. Не выходи на поле на последнем издыхании.",new Reply("Спасибо, учту.","sasha.root")),
            new Dialogue("sasha.story","sasha","У края площадки стоит автомат: яблоко и кофе. Покупка кладёт еду в рюкзак — потом её надо использовать.",new Reply("Понятно.","sasha.root")),
            new Dialogue("timur.root","timur","Я болею за тех, кто успевает и на пары, и на футбол. Впрочем, сегодня могу просто поболтать.",
                new Reply("Можно восстановиться без матча?","timur.advice","timur_advice"),new Reply("Почему нельзя игнорировать усталость?","timur.story"),new Reply("До встречи.","")),
            new Dialogue("timur.advice","timur","Конечно. Разговор поднимает настроение, а в общаге можно отдохнуть или посмотреть фильм.",new Reply("Спасибо, учту.","timur.root")),
            new Dialogue("timur.story","timur","При энергии, концентрации или настроении не выше 20 длительные действия вредят здоровью. Отдыхать лучше заранее.",new Reply("Понятно.","timur.root"))
        };
        public static SideQuest Quest(string id) {return Quests.FirstOrDefault(q=>q.id==id);}
        public static SideQuest QuestForNpc(string npc) {return Quests.FirstOrDefault(q=>q.npc==npc);}
        public static Location Location(string id) { return Locations.FirstOrDefault(l=>l.id==id); }
        public static Course Course(string id) { return Courses.FirstOrDefault(c=>c.id==id); }
        public static Place Place(string id) { return Places.FirstOrDefault(p=>p.id==id); }
        public static Skill Skill(string id) { return Skills.FirstOrDefault(s=>s.id==id); }
        public static Dialogue Dialogue(string id) { return Dialogues.FirstOrDefault(d=>d.id==id); }
        public static string Time(int absolute) { int m=absolute%1440; return (m/60).ToString("00")+":"+(m%60).ToString("00"); }
        public static string Date(int absolute) { return ShortDays[Math.Min(6,absolute/1440)]+" "+Time(absolute); }
    }
}
