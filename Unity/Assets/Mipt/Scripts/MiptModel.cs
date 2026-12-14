using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using UnityEngine;

namespace MiptRpg
{
    [Serializable] public sealed class CourseProgress
    {
        public string id, status="pending";
        public int knowledge, homework, attempts;
    }
    [Serializable] public sealed class QuestProgress
    {
        public string id; public int acceptedMinute,claimedMinute=-1; public bool claimed;
        public List<int> counts=new List<int>();
    }
    [Serializable] public sealed class GameEvent { public string kind,id; public int minute; }
    [Serializable] public sealed class GameState
    {
        public int version=4, minute=480, health=100, energy=85, focus=75, morale=75, money=120, xp, level=1, skillPoints=1;
        public float x=0,z=-6;
        public string location="dorm";
        public string phase="playing", result="", dialogueNpc="", dialogueNode="";
        public int apple,coffee,notes,groupDay=-1;
        public List<string> attended=new List<string>(),missed=new List<string>(),skills=new List<string>(),flags=new List<string>(),collected=new List<string>(),journal=new List<string>();
        public List<QuestProgress> quests=new List<QuestProgress>();
        public List<GameEvent> events=new List<GameEvent>();
        public List<CourseProgress> courses=new List<CourseProgress>();
        public static GameState New()
        {
            var s=new GameState();
            foreach(var c in Content.Courses) s.courses.Add(new CourseProgress {id=c.id});
            s.journal.Add("ПН 08:00 · Новая учебная неделя. Первая пара в 09:00. Проверь расписание.");
            return s;
        }
    }
    public sealed class GameCommand
    {
        public string type,id; public int amount;
        public GameCommand(string type,string id="",int amount=0) {this.type=type;this.id=id;this.amount=amount;}
    }
    public sealed class CommandResult
    {
        public bool ok; public string message;
        public CommandResult(bool ok,string message) {this.ok=ok;this.message=message;}
    }
    public sealed class ExamPreview
    {
        public int score; public bool admission,window,ready;
        public bool Passes(int threshold) { return admission&&window&&ready&&score>=threshold; }
    }
    public sealed class GameModel
    {
        public GameState State {get;private set;}
        public event Action Changed;
        public GameModel(GameState state=null) { State=state??GameState.New(); }
        public int Day {get {return Math.Min(6,State.minute/1440);}}
        public CourseProgress Progress(string id) {return State.courses.FirstOrDefault(c=>c.id==id);}
        public QuestProgress QuestProgress(string id) {return State.quests.FirstOrDefault(p=>p.id==id);}
        public bool QuestReady(string id)
        {
            var q=Content.Quest(id);var p=QuestProgress(id);
            return q!=null&&p!=null&&!p.claimed&&State.apple>=q.apples&&q.goals.Select((g,i)=>p.counts[i]>=g.count).All(v=>v);
        }
        public bool QuestAvailable(string id)
        {
            return Content.Quest(id)!=null&&QuestProgress(id)==null&&State.phase=="playing"
                &&(id!="study_help"||State.courses.Any(p=>p.status=="pending"));
        }
        void TrackQuests(GameCommand cmd)
        {
            foreach(var p in State.quests.Where(p=>!p.claimed))
            {
                var q=Content.Quest(p.id);
                for(int i=0;i<q.goals.Length;i++)
                {
                    var g=q.goals[i];
                    if(cmd.type==g.command&&(g.id==""||g.id==cmd.id))p.counts[i]=Math.Min(g.count,p.counts[i]+1);
                }
            }
        }
        public bool Has(string skill) {return State.skills.Contains(skill);}
        public int Attendance(string course) {return Content.Lessons.Count(l=>l.course==course&&State.attended.Contains(l.id));}
        public int InventoryCount {get {return State.apple+State.coffee+State.notes;}}
        public int Productivity
        {
            get {int lowest=new[]{State.health,State.energy,State.focus,State.morale}.Min();return lowest<=15?50:lowest<=35?75:100;}
        }
        public int PreparationMinutes(int minutes) {return (int)Math.Ceiling(minutes*100d/Productivity);}
        public string[] InventoryItems {get {return new[]{"apple","coffee","notes"}.Where(id=>id=="apple"?State.apple>0:id=="coffee"?State.coffee>0:State.notes>0).ToArray();}}
        public bool Near(string id)
        {
            var p=Content.Place(id);
            if(p==null||p.location!=State.location||(p.kind=="pickup"&&State.collected.Contains(id))) return false;
            return (State.x-p.x)*(State.x-p.x)+(State.z-p.z)*(State.z-p.z)<=2.7f*2.7f;
        }
        public Place Nearest()
        {
            return Content.Places.Where(p=>Near(p.id)).OrderBy(p=>(State.x-p.x)*(State.x-p.x)+(State.z-p.z)*(State.z-p.z)).FirstOrDefault();
        }
        public Lesson NextLesson()
        {
            return Content.Lessons.Where(l=>!State.attended.Contains(l.id)&&l.Start+15>=State.minute).OrderBy(l=>l.Start).FirstOrDefault();
        }
        public ExamPreview Preview(string id)
        {
            var c=Content.Course(id); var p=Progress(id);
            return new ExamPreview {
                score=p.knowledge*2+p.homework+State.focus/25+(Has("exam")?2:0)+(Has("support")?1:0),
                admission=Attendance(id)>=c.requiredAttendance&&p.homework>=c.requiredHomework,
                window=State.minute>=c.Opens&&State.minute+60<=c.Deadline&&p.status=="pending",
                ready=State.health>=20&&State.energy>=20&&State.focus>=30&&State.morale>=20
            };
        }
        public CommandResult Execute(GameCommand command)
        {
            if(command==null||State.phase!="playing") return new CommandResult(false,"Неделя закончена. Можно загрузить сохранение или начать заново.");
            var candidate=new GameModel(JsonUtility.FromJson<GameState>(JsonUtility.ToJson(State)));
            var result=candidate.Apply(command);
            if(!result.ok) return result;
            candidate.TrackQuests(command);
            var ready=candidate.State.quests.Where(p=>!p.claimed&&candidate.QuestReady(p.id)&&!QuestReady(p.id)).ToArray();
            if(ready.Length>0)result.message+=" Можно сдать: "+string.Join(", ",ready.Select(p=>Content.Quest(p.id).title))+". Вернись к заказчику.";
            candidate.Log(result.message);
            candidate.CheckEnd();
            candidate.State.events.Add(new GameEvent {kind=command.type,id=command.id,minute=candidate.State.minute});
            if(candidate.State.events.Count>300) candidate.State.events.RemoveAt(0);
            State=candidate.State;
            if(Changed!=null) Changed();
            return result;
        }
        public void Replace(GameState state) {SaveData.Validate(state);State=state;if(Changed!=null)Changed();}
        static CommandResult Yes(string message) {return new CommandResult(true,message);}
        static CommandResult No(string message) {return new CommandResult(false,message);}
        void Log(string message)
        {
            State.journal.Insert(0,Content.Date(State.minute)+" · "+message);
            if(State.journal.Count>30) State.journal.RemoveAt(State.journal.Count-1);
        }
        void Effects(int energy=0,int focus=0,int morale=0,int health=0)
        {
            if(energy<0&&Has("stamina")) energy=-(int)Math.Ceiling(-energy*.8);
            State.health=Math.Max(0,Math.Min(100,State.health+health));
            State.energy=Math.Max(0,Math.Min(100,State.energy+energy));
            State.focus=Math.Max(0,Math.Min(100,State.focus+focus));
            State.morale=Math.Max(0,Math.Min(100,State.morale+morale));
        }
        void Xp(int amount)
        {
            State.xp+=amount;
            int target=Math.Min(8,1+State.xp/40);
            while(State.level<target) {State.level++;State.skillPoints++;Log("Уровень "+State.level+". Доступно очко в дереве навыков.");}
        }
        void Advance(int minutes,bool recovery=false)
        {
            int elapsed=Math.Min(minutes,Content.EndOfWeek-State.minute);
            if(!recovery&&elapsed>0&&Math.Min(State.energy,Math.Min(State.focus,State.morale))<=20)
            {
                int damage=(int)Math.Ceiling(elapsed/15d);
                Effects(health:-damage);Log("Переутомление: −"+damage+" здоровья. Отдых и сон помогают восстановиться.");
            }
            State.minute=Math.Min(Content.EndOfWeek,State.minute+minutes);
            foreach(var l in Content.Lessons)
                if(l.End<=State.minute&&!State.attended.Contains(l.id)&&!State.missed.Contains(l.id))
                {State.missed.Add(l.id);Log("Пропущена пара: "+Content.Course(l.course).name+" ("+Content.Date(l.Start)+").");}
            foreach(var c in Content.Courses)
                if(State.minute>c.Deadline&&Progress(c.id).status=="pending")
                {Progress(c.id).status="debt";Log("Истёк дедлайн: "+c.name+". Академический долг.");}
        }
        void Finish(string phase,string reason)
        {
            State.phase=phase;State.result=reason;State.dialogueNpc="";State.dialogueNode="";Log(reason);
        }
        void CheckEnd()
        {
            if(State.health<=0) Finish("lost","Здоровье на нуле. Переутомление прервало неделю: восстанавливайся до критического состояния.");
            else if(State.energy<=0) Finish("lost","Сил не осталось. Неделя прервана: планируй отдых до истощения.");
            else if(State.focus<=0) Finish("lost","Концентрация иссякла. Неделя прервана: чередуй подготовку и восстановление.");
            else if(State.morale<=0) Finish("lost","Настроение на нуле. Неделя прервана: общение и досуг тоже нужны.");
            else if(State.courses.All(p=>p.status=="passed")) Finish("won","Все три предмета закрыты. Учебная неделя пережита!");
            else if(State.minute>=Content.EndOfWeek) Finish("lost","Неделя закончилась. Закрыто предметов: "+State.courses.Count(p=>p.status=="passed")+" из 3.");
        }
        CommandResult Apply(GameCommand cmd)
        {
            var s=State;
            if(cmd.type=="Travel")
            {
                var place=Content.Location(cmd.id);
                if(place==null||place.id==s.location)return No("Выбери другую локацию на карте.");
                s.location=place.id;s.x=0;s.z=-6;s.dialogueNpc="";s.dialogueNode="";
                return Yes("Локация: "+place.name+". Переход не расходует игровое время.");
            }
            if(cmd.type=="Talk")
            {
                if(!Near(cmd.id)||Content.Dialogue(cmd.id+".root")==null) return No("Подойди к собеседнику.");
                s.dialogueNpc=cmd.id;s.dialogueNode=cmd.id+".root";
                return Yes("Разговор: "+Content.Place(cmd.id).name+".");
            }
            if(cmd.type=="Reply")
            {
                var node=Content.Dialogue(s.dialogueNode);
                if(node==null||!Near(s.dialogueNpc)||cmd.amount<0||cmd.amount>=node.replies.Length) return No("Эта реплика сейчас недоступна.");
                var reply=node.replies[cmd.amount];
                if(reply.reward!=""&&!s.flags.Contains(reply.reward))
                {
                    s.flags.Add(reply.reward);Xp(10);
                    Effects(0,5,8+(Has("contact")?5:0));Advance(10);
                }
                s.dialogueNode=reply.next;if(reply.next=="")s.dialogueNpc="";
                return Yes(reply.reward!=""?"Полезный разговор. Повторный совет не даёт повторную награду.":"Разговор: "+reply.text);
            }
            if(cmd.type=="AcceptQuest"||cmd.type=="ClaimQuest")
            {
                var q=Content.Quest(cmd.id);
                if(q==null||s.dialogueNpc!=q.npc||s.dialogueNode==""||!Near(q.npc))
                    return No("Задание можно взять или сдать только в разговоре с его заказчиком.");
                var p=QuestProgress(q.id);
                if(cmd.type=="AcceptQuest")
                {
                    if(!QuestAvailable(q.id))return No("Задание уже взято или сейчас недоступно.");
                    s.quests.Add(new QuestProgress {id=q.id,acceptedMinute=s.minute,counts=q.goals.Select(g=>0).ToList()});
                    return Yes("Получено задание: "+q.title+". Цели и награда — в журнале [Q].");
                }
                if(p==null||p.claimed)return No("Задание не взято или награда уже получена.");
                if(!QuestReady(q.id))return No("Сначала выполни цели задания. Предмет для передачи должен оставаться в рюкзаке.");
                s.apple-=q.apples;p.claimed=true;p.claimedMinute=s.minute;
                s.money+=q.money;Xp(q.xp);
                return Yes(q.thanks+" +"+q.xp+" опыта, +"+q.money+" ₽.");
            }
            if(cmd.type=="CloseTalk") {s.dialogueNpc="";s.dialogueNode="";return Yes("Разговор завершён.");}
            if(cmd.type=="Learn")
            {
                var skill=Content.Skill(cmd.id);
                if(skill==null||Has(cmd.id))return No("Этот навык недоступен или уже изучен.");
                if(skill.parent!=""&&!Has(skill.parent))return No("Сначала изучи предыдущий навык ветки.");
                if(s.skillPoints<skill.cost)return No("Не хватает очков навыков.");
                s.skillPoints-=skill.cost;s.skills.Add(skill.id);
                return Yes("Изучен навык: "+skill.name+".");
            }
            if(cmd.type=="Pickup")
            {
                if(!Near(cmd.id)||(cmd.id!="apple"&&cmd.id!="notes"))return No("Подойди к предмету.");
                if(InventoryCount>=8)return No("Рюкзак полон.");
                s.collected.Add(cmd.id);
                if(cmd.id=="apple")s.apple++;else s.notes++;
                return Yes("Предмет в рюкзаке. Используй его клавишей I.");
            }
            if(cmd.type=="Buy")
            {
                if(!Near("vendor")&&!Near("vending"))return No("Покупка доступна у буфета или автомата на футбольной площадке.");
                if(cmd.id!="apple"&&cmd.id!="coffee")return No("Такой товар не продаётся.");
                int cost=cmd.id=="apple"?25:40;
                if(s.money<cost)return No("Недостаточно денег.");
                if(InventoryCount>=8)return No("Рюкзак полон.");
                s.money-=cost;if(cmd.id=="apple")s.apple++;else s.coffee++;
                Advance(10);return Yes("Куплено: "+(cmd.id=="apple"?"яблоко":"кофе")+". Используй в рюкзаке.");
            }
            if(cmd.type=="UseApple")
            {
                if(s.apple<1)return No("Яблока нет в рюкзаке.");
                s.apple--;Effects(25,health:5);return Yes("Яблоко: +25 энергии, +5 здоровья.");
            }
            if(cmd.type=="UseCoffee")
            {
                if(s.coffee<1)return No("Кофе нет в рюкзаке.");
                s.coffee--;Effects(0,25,-5);return Yes("Кофе: +25 концентрации, −5 настроения.");
            }
            if(cmd.type=="UseNotes")
            {
                var p=Progress(cmd.id);
                if(s.notes<1||p==null||p.status!="pending")return No("Нужны конспект и незакрытый предмет.");
                s.notes--;p.knowledge=Math.Min(12,p.knowledge+1);return Yes("Конспект: +1 знание по предмету "+Content.Course(cmd.id).name+".");
            }
            if(cmd.type=="Attend")
            {
                var lesson=Content.Lessons.FirstOrDefault(l=>l.id==cmd.id);
                if(!Near("lecturer"))return No("Нужно находиться у преподавателя в аудитории.");
                if(lesson==null||s.attended.Contains(cmd.id))return No("Пара недоступна или уже посещена.");
                if(s.minute<lesson.Start-15)return No("Рано. Дождись начала пары.");
                if(s.minute>lesson.Start+15)return No("Опоздание больше 15 минут. Посещение не засчитывается.");
                s.attended.Add(lesson.id);s.missed.Remove(lesson.id);
                int gain=Math.Max(1,2*Productivity/100),experience=20*Productivity/100;
                var p=Progress(lesson.course);p.knowledge=Math.Min(12,p.knowledge+gain);
                Effects(-12,-10,-6);Xp(experience);Advance(lesson.End-s.minute);
                return Yes("Посещена пара: "+Content.Course(lesson.course).name+". +"+gain+" знания, +"+experience+" опыта.");
            }
            if(cmd.type=="Wait")
            {
                if(cmd.amount<1||cmd.amount>1440)return No("Ожидание должно быть от 1 минуты до суток.");
                Advance(cmd.amount);return Yes("Прошло "+cmd.amount+" мин. Расписание и дедлайны обновлены.");
            }
            if(cmd.type=="Sleep")
            {
                if(!Near("bed"))return No("Следующий день начинается после сна в общежитии.");
                int end=Day<6?(Day+1)*1440+480:Content.EndOfWeek;
                Effects(70,65,12,25);Advance(Math.Max(0,end-s.minute),true);
                return Yes(Day==6&&s.minute==Content.EndOfWeek?"Учебная неделя завершена.":"Новый день. Сон восстановил силы; проверь ближайшую пару.");
            }
            if(cmd.type=="Rest")
            {
                if(!Near("bed"))return No("Отдохнуть можно в общежитии.");
                Effects(25+(Has("routine")?15:0),20,5,8);Advance(60,true);
                return Yes("Час отдыха: +8 здоровья, восстановлены энергия и концентрация.");
            }
            if(cmd.type=="Football")
            {
                if(!Near("football"))return No("Подойди к футбольной площадке.");
                Effects(-18,20+(Has("balance")?5:0),30+(Has("balance")?15:0));Xp(10);Advance(90);
                return Yes("Футбол: ясная голова и хорошее настроение, но ноги устали. +10 опыта.");
            }
            if(cmd.type=="Film")
            {
                if(!Near("cinema"))return No("Фильм показывают в киноклубе.");
                Effects(10,10+(Has("balance")?5:0),25+(Has("balance")?15:0));Xp(5);Advance(120);
                return Yes("Два часа в киноклубе: немного энергии, концентрации и хорошее настроение.");
            }
            if(cmd.type=="BoardGames"||cmd.type=="Console")
            {
                bool board=cmd.type=="BoardGames";
                if(!Near(board?"boardgames":"console"))return No("Подойди к развлечению в общаге.");
                Effects(board?-5:-8,board?12:-8,board?20:30);Xp(5);Advance(board?45:60);
                return Yes(board?"Настолки: 45 мин, +12 концентрации и +20 настроения, −5 энергии.":"Приставка: 60 мин, +30 настроения, −8 энергии и концентрации.");
            }
            if(cmd.type=="Chat")
            {
                string friend=cmd.id==""?"lev":cmd.id;
                if(!Near(friend)||!new[]{"lev","danya","liza","sonya","sasha","timur","misha","vera"}.Contains(friend))return No("Подойди к собеседнику.");
                Effects(-3,0,25+(Has("support")?15:0));Advance(40);
                return Yes("Поговорили о жизни. Настроение восстановилось.");
            }
            if(cmd.type=="Study"||cmd.type=="Homework"||cmd.type=="Group")
            {
                var p=Progress(cmd.id);if(p==null||p.status!="pending")return No("Выбери незакрытый предмет без просрочки.");
                bool group=cmd.type=="Group",homework=cmd.type=="Homework";
                int productivity=Productivity,duration=PreparationMinutes(group||homework?60:45);
                if(group&&!Near("lev"))return No("Совместная подготовка доступна рядом с Лёвой.");
                if(!group&&!Near("desk")&&!Near("asya"))return No("Подготовка доступна в боталке.");
                if(group&&s.groupDay==Day)return No("Совместная подготовка доступна один раз в день.");
                if(group)
                {
                    s.groupDay=Day;p.knowledge=Math.Min(12,p.knowledge+1+(Has("group")?1:0));p.homework=Math.Min(8,p.homework+1);
                    Effects(-10,-8,12);Xp(15);Advance(duration);
                }
                else if(homework)
                {
                    p.knowledge=Math.Min(12,p.knowledge+1+(Has("practice")?1:0));p.homework=Math.Min(8,p.homework+1);
                    Effects(-16,-10,-8);Xp(15);Advance(duration);
                }
                else
                {
                    p.knowledge=Math.Min(12,p.knowledge+2+(Has("notes")?1:0));
                    Effects(-14,-12,-6);Xp(10);Advance(duration);
                }
                return Yes(Content.Course(cmd.id).name+": "+(group?"совместная домашняя работа":homework?"домашняя работа выполнена":"материал разобран")+". "+duration+" мин, продуктивность "+productivity+"%.");
            }
            if(cmd.type=="Exam")
            {
                var c=Content.Course(cmd.id);var p=Progress(cmd.id);
                if(c==null||p==null||!Near("professor"))return No("Подойди к преподавателю и выбери предмет.");
                if(p.status!="pending")return No("Предмет уже закрыт или просрочен.");
                if(s.minute<c.Opens)return No("Защита откроется "+Content.Date(c.Opens)+".");
                if(s.minute+60>c.Deadline)return No("На ответ не осталось часа до дедлайна.");
                var preview=Preview(cmd.id);
                if(!preview.admission)return No("Нет допуска: нужны два посещения и две домашние работы.");
                p.attempts++;
                bool success=preview.Passes(c.threshold);
                if(success)p.status="passed";
                Effects(-10,-10,success?5:-15);if(success)Xp(30);
                Advance(60);
                return Yes(success?c.name+" закрыт! Балл "+preview.score+"/"+c.threshold+".":c.name+": попытка неудачна ("+preview.score+"/"+c.threshold+"). Проверь знания, здоровье/энергию/настроение ≥20 и концентрацию ≥30.");
            }
            return No("Неизвестная команда.");
        }
    }

    // A reproducible starting point built from ordinary commands; positioning only skips setup walking.
    public static class DemoScenario
    {
        public static GameState Create()
        {
            var m=new GameModel();
            Action<string> at=id=>{var p=Content.Place(id);m.State.location=p.location;m.State.x=p.x;m.State.z=p.z-1;};
            Action<string,string> act=(type,id)=>{var r=m.Execute(new GameCommand(type,id));if(!r.ok)throw new InvalidOperationException(r.message);};
            Action<string> attend=id=>{
                var lesson=Content.Lessons.First(l=>l.id==id);at("lecturer");
                if(m.State.minute<lesson.Start)m.Execute(new GameCommand("Wait","",lesson.Start-m.State.minute));
                act("Attend",id);
            };
            at("apple");act("Pickup","apple");at("notes");act("Pickup","notes");
            attend("m1");attend("p1");attend("c1");
            at("desk");act("Homework","math");at("bed");act("Rest","");
            at("cinema");act("Film","");at("bed");act("Sleep","");
            attend("m2");attend("p2");attend("c2");
            at("desk");act("Homework","cpp");act("Homework","cpp");at("bed");act("Rest","");act("Sleep","");
            at("desk");SaveData.Validate(m.State);return m.State;
        }
    }

    [Serializable] public sealed class SaveEnvelope { public int version=4;public string state,digest; }
    public static class SaveData
    {
        public static string DirectoryPath
        {
            get {
                var args=Environment.GetCommandLineArgs();int index=Array.IndexOf(args,"--save-directory");
                return index>=0&&index+1<args.Length?Path.GetFullPath(args[index+1]):Application.persistentDataPath;
            }
        }
        public static string PathName {get {return Path.Combine(DirectoryPath,"week-v4.json");}}
        public static string V3Path {get {return Path.Combine(DirectoryPath,"week-v3.json");}}
        public static string LegacyPath {get {return Path.Combine(DirectoryPath,"week-v2.json");}}
        public static string DemoPath {get {return Path.Combine(DirectoryPath,"demo-v4.json");}}
        public static bool HasSave {get {return File.Exists(PathName)||File.Exists(V3Path)||File.Exists(LegacyPath);}}
        static string Hash(string value)
        { using(var sha=SHA256.Create()) return BitConverter.ToString(sha.ComputeHash(Encoding.UTF8.GetBytes(value))).Replace("-",""); }
        public static string Encode(GameState state)
        {
            Validate(state);string json=JsonUtility.ToJson(state);
            return JsonUtility.ToJson(new SaveEnvelope {state=json,digest=Hash(json)},true);
        }
        public static GameState Decode(string json)
        {
            if(string.IsNullOrEmpty(json)||json.Length>250000)throw new InvalidDataException("Сохранение пустое или слишком большое.");
            var wrapper=JsonUtility.FromJson<SaveEnvelope>(json);
            if(wrapper==null||(wrapper.version!=2&&wrapper.version!=3&&wrapper.version!=4)||string.IsNullOrEmpty(wrapper.state)||wrapper.digest!=Hash(wrapper.state))
                throw new InvalidDataException("Сохранение повреждено или имеет другую версию.");
            var state=JsonUtility.FromJson<GameState>(wrapper.state);
            if(state==null||state.version!=wrapper.version)throw new InvalidDataException("Версии состояния и оболочки не совпадают.");
            if(state.version==2)
            {
                if(float.IsNaN(state.x)||float.IsNaN(state.z)||Math.Abs(state.x)>19||Math.Abs(state.z)>13)
                    throw new InvalidDataException("Повреждённая позиция старого сохранения.");
                state.version=3;state.health=100;
                foreach(var c in state.courses)if(c.id=="physics")c.id="cpp";
                state.location=state.z>3?(state.x< -6?"study":state.x<6?"classroom":"faculty"):state.x>5?"field":state.z>=-3?"cafe":"dorm";
                if(state.dialogueNpc!=""&&Content.Place(state.dialogueNpc)!=null)state.location=Content.Place(state.dialogueNpc).location;
                state.x=0;state.z=-6;state.dialogueNpc="";state.dialogueNode="";
            }
            if(state.version==3){state.version=4;state.quests=new List<QuestProgress>();}
            Validate(state);return state;
        }
        public static void Write(GameState state,string path=null)
        {
            path=path??PathName;Directory.CreateDirectory(Path.GetDirectoryName(path));
            File.WriteAllText(path+".tmp",Encode(state),new UTF8Encoding(false));
            if(File.Exists(path))File.Replace(path+".tmp",path,path+".bak");else File.Move(path+".tmp",path);
        }
        public static GameState Read(string path=null) {return Decode(File.ReadAllText(path??(File.Exists(PathName)?PathName:File.Exists(V3Path)?V3Path:LegacyPath),Encoding.UTF8));}
        public static void Validate(GameState s)
        {
            Action<bool> require=ok=>{if(!ok)throw new InvalidDataException("Недопустимое состояние сохранения.");};
            require(s!=null&&s.version==4);
            require(new[]{"playing","won","lost"}.Contains(s.phase)&&s.minute>=480&&s.minute<=Content.EndOfWeek);
            require(!float.IsNaN(s.x)&&!float.IsNaN(s.z)&&Math.Abs(s.x)<=15&&Math.Abs(s.z)<=9&&Content.Location(s.location)!=null);
            foreach(int n in new[]{s.health,s.energy,s.focus,s.morale})require(n>=0&&n<=100);
            require(s.money>=0&&s.money<=10000&&s.xp>=0&&s.xp<=100000&&s.level==Math.Min(8,1+s.xp/40));
            require(s.apple>=0&&s.coffee>=0&&s.notes>=0&&s.apple+s.coffee+s.notes<=8);
            require(s.groupDay>=-1&&s.groupDay<=s.minute/1440);
            require(s.attended!=null&&s.missed!=null&&s.skills!=null&&s.flags!=null&&s.collected!=null&&s.courses!=null&&s.journal!=null&&s.events!=null);
            require(s.courses.Count==3&&s.courses.Select(p=>p.id).Distinct().Count()==3);
            foreach(var p in s.courses)
            {
                require(Content.Course(p.id)!=null&&new[]{"pending","passed","debt"}.Contains(p.status));
                require(p.knowledge>=0&&p.knowledge<=12&&p.homework>=0&&p.homework<=8&&p.attempts>=0&&p.attempts<=200);
                if(p.status=="passed")require(p.homework>=2&&Content.Lessons.Count(l=>l.course==p.id&&s.attended.Contains(l.id))>=2);
                if(p.status=="debt")require(s.minute>Content.Course(p.id).Deadline);
                if(p.status=="pending")require(s.minute<=Content.Course(p.id).Deadline);
            }
            var lessonIds=Content.Lessons.Select(l=>l.id).ToArray();
            foreach(var list in new[]{s.attended,s.missed})require(list.Distinct().Count()==list.Count&&list.All(lessonIds.Contains));
            require(!s.attended.Intersect(s.missed).Any());
            require(s.attended.All(id=>Content.Lessons.First(l=>l.id==id).End<=s.minute));
            require(s.missed.All(id=>Content.Lessons.First(l=>l.id==id).End<=s.minute));
            require(s.skills.Distinct().Count()==s.skills.Count&&s.skills.All(id=>Content.Skill(id)!=null));
            foreach(string id in s.skills)require(Content.Skill(id).parent==""||s.skills.Contains(Content.Skill(id).parent));
            require(s.skillPoints>=0&&s.skillPoints+s.skills.Sum(id=>Content.Skill(id).cost)==s.level);
            require(s.collected.Distinct().Count()==s.collected.Count&&s.collected.All(id=>id=="apple"||id=="notes"));
            var rewards=Content.Dialogues.SelectMany(d=>d.replies).Select(r=>r.reward).Where(r=>r!="").ToArray();
            require(s.flags.Distinct().Count()==s.flags.Count&&s.flags.All(rewards.Contains));
            require(s.journal.Count<=30&&s.journal.All(t=>t!=null&&t.Length<=1000));
            require(s.events.Count<=300&&s.events.All(e=>e!=null&&e.kind!=null&&e.kind.Length<=80&&e.id!=null&&e.id.Length<=80&&e.minute>=480&&e.minute<=s.minute));
            require(s.quests!=null&&s.quests.Count<=Content.Quests.Length&&s.quests.All(p=>p!=null));
            require(s.quests.Select(p=>p.id).Distinct().Count()==s.quests.Count);
            foreach(var p in s.quests)
            {
                var q=Content.Quest(p.id);require(q!=null&&p.counts!=null);
                require(p.acceptedMinute>=480&&p.acceptedMinute<=s.minute&&p.counts.Count==q.goals.Length);
                for(int i=0;i<q.goals.Length;i++)require(p.counts[i]>=0&&p.counts[i]<=q.goals[i].count);
                if(p.claimed)require(p.claimedMinute>=p.acceptedMinute&&p.claimedMinute<=s.minute&&q.goals.Select((g,i)=>p.counts[i]==g.count).All(v=>v));
                else require(p.claimedMinute==-1);
            }
            require(s.result!=null&&s.result.Length<=1000);
            require(s.dialogueNpc!=null&&s.dialogueNode!=null);
            require((s.dialogueNpc==""&&s.dialogueNode=="")||(Content.Dialogue(s.dialogueNode)!=null&&Content.Dialogue(s.dialogueNode).npc==s.dialogueNpc));
            if(s.phase=="playing")require(s.result==""&&s.health>0&&s.energy>0&&s.focus>0&&s.morale>0&&s.minute<Content.EndOfWeek&&!s.courses.All(p=>p.status=="passed"));
            else require(s.result!="");
            if(s.phase=="won")require(s.courses.All(p=>p.status=="passed"));
        }
    }
}
