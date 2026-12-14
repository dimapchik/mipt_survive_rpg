using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;

namespace MiptRpg
{
    [Serializable] public sealed class CheckReport { public int passed,failed;public string version=Content.Version;public List<string> checks=new List<string>();public List<BalanceRoute> routes=new List<BalanceRoute>(); }
    [Serializable] public sealed class BalanceRoute
    {
        public string strategy,phase;
        public int studies,groups,skills,preparationMinutes,recoveryMinutes,health,energy,focus,morale;
    }
    public static class SelfTests
    {
        public static int LastFailed;
        static void Assert(bool condition,string message) {if(!condition)throw new Exception(message);}
        static void At(GameModel m,string id) {var p=Content.Place(id);m.State.location=p.location;m.State.x=p.x;m.State.z=p.z-1;}
        static void Act(GameModel m,string type,string id="",int amount=0)
        {var r=m.Execute(new GameCommand(type,id,amount));Assert(r.ok,type+": "+r.message);}
        static void WaitTo(GameModel m,int minute)
        {while(m.State.minute<minute&&m.State.phase=="playing")Act(m,"Wait","",Math.Min(1440,minute-m.State.minute));}
        static void Attend(GameModel m,string id)
        {var l=Content.Lessons.First(v=>v.id==id);At(m,"lecturer");WaitTo(m,l.Start);Act(m,"Attend",id);}
        static void Prepare(GameModel m,string type,string course) {At(m,"desk");Act(m,type,course);}
        static void Sleep(GameModel m) {At(m,"bed");Act(m,"Sleep");}
        static void Rest(GameModel m) {At(m,"bed");Act(m,"Rest");}
        static void Exam(GameModel m,string id) {At(m,"professor");WaitTo(m,Content.Course(id).Opens);Act(m,"Exam",id);}
        static GameModel Ready(string id)
        {
            var s=GameState.New();var c=Content.Course(id);s.minute=c.Opens;
            foreach(var p in s.courses)if(s.minute>Content.Course(p.id).Deadline)p.status="debt";
            var target=s.courses.First(p=>p.id==id);target.knowledge=10;target.homework=2;
            s.attended=Content.Lessons.Where(l=>l.course==id&&l.End<=s.minute).Take(2).Select(l=>l.id).ToList();
            var m=new GameModel(s);At(m,"professor");return m;
        }

        static GameModel BalancedWeek(string strategy)
        {
            var m=new GameModel();
            if(strategy=="academic")Act(m,"Learn","notes");
            if(strategy=="social")Act(m,"Learn","contact");
            Action<string> homework=id=>{
                if(strategy=="social"&&m.State.groupDay!=m.Day){At(m,"lev");Act(m,"Group",id);}
                else Prepare(m,"Homework",id);
            };
            Action leisure=()=>{At(m,"boardgames");Act(m,"BoardGames");};
            Action<string> prepare=id=>{
                int threshold=Content.Course(id).threshold;
                while(m.Progress(id).knowledge*2+m.Progress(id).homework+4<threshold)
                {
                    if(m.State.energy<40||m.State.focus<40)Rest(m);
                    if(m.State.morale<45)leisure();
                    Prepare(m,"Study",id);
                }
                while(m.State.focus<100)Rest(m);
            };
            Attend(m,"m1");Attend(m,"p1");Attend(m,"c1");
            if(strategy=="academic")Act(m,"Learn","practice");
            if(strategy=="social")Act(m,"Learn","group");
            homework("math");Rest(m);homework("math");leisure();Sleep(m);
            Attend(m,"m2");Attend(m,"p2");Attend(m,"c2");
            homework("cpp");homework("cpp");Rest(m);leisure();Sleep(m);
            prepare("math");Exam(m,"math");Assert(m.Progress("math").status=="passed","Wednesday math");
            homework("code");homework("code");Rest(m);leisure();
            m=new GameModel(SaveData.Decode(SaveData.Encode(m.State)));Sleep(m);
            prepare("cpp");Sleep(m);Exam(m,"cpp");Assert(m.Progress("cpp").status=="passed","Friday C++");
            Sleep(m);prepare("code");Sleep(m);Exam(m,"code");
            Assert(m.State.phase=="won"&&m.Day==6,"Sunday victory: "+strategy);
            SaveData.Validate(SaveData.Decode(SaveData.Encode(m.State)));
            return m;
        }
        static BalanceRoute Summarize(string strategy,GameModel m)
        {
            var result=new BalanceRoute {strategy=strategy,phase=m.State.phase,skills=m.State.skills.Count,
                studies=m.State.events.Count(e=>e.kind=="Study"),groups=m.State.events.Count(e=>e.kind=="Group"),
                health=m.State.health,energy=m.State.energy,focus=m.State.focus,morale=m.State.morale};
            int previous=480;
            foreach(var e in m.State.events)
            {
                if(new[]{"Homework","Study","Group"}.Contains(e.kind))result.preparationMinutes+=e.minute-previous;
                if(new[]{"Rest","BoardGames","Football","Film","Chat","Console"}.Contains(e.kind))result.recoveryMinutes+=e.minute-previous;
                previous=e.minute;
            }
            return result;
        }

        public static string Run()
        {
            var report=new CheckReport();
            Action<string,Action> check=(name,action)=>{
                try {action();report.passed++;report.checks.Add("PASS "+name);}
                catch(Exception e){report.failed++;report.checks.Add("FAIL "+name+": "+e.Message);}
            };
            check("Weekly schedule has seven days, unique lessons and distinct deadlines",()=>{
                Assert(Content.Days.Length==7,"seven days");
                Assert(Content.Lessons.Select(l=>l.id).Distinct().Count()==Content.Lessons.Length,"lesson ids");
                Assert(Content.Courses.Select(c=>c.Deadline).Distinct().Count()==3,"separate deadlines");
                foreach(var c in Content.Courses)Assert(Content.Lessons.Count(l=>l.course==c.id&&l.End<=c.Deadline)>=2,"attendance possible");
            });
            check("Hardcoded dialogue graph is valid and branches",()=>{
                foreach(var d in Content.Dialogues)
                {
                    Assert(Content.Place(d.npc)!=null&&d.replies.Length>0,"NPC and choices");
                    foreach(var r in d.replies)Assert(r.next==""||(Content.Dialogue(r.next)!=null&&Content.Dialogue(r.next).npc==d.npc),"valid next node");
                }
                Assert(Content.Dialogue("asya.root").replies.Length>=3,"branching");
            });
            check("Dialogue choices change nodes and reward only once",()=>{
                var m=new GameModel();At(m,"asya");Act(m,"Talk","asya");Act(m,"Reply","",2);
                Assert(m.State.dialogueNode=="asya.advice"&&m.State.flags.Contains("asya_advice"),"choice and flag");
                int xp=m.State.xp,time=m.State.minute;
                Act(m,"Talk","asya");Act(m,"Reply","",2);
                Assert(m.State.xp==xp&&m.State.minute==time,"no repeated reward");
                var loaded=SaveData.Decode(SaveData.Encode(m.State));
                Assert(loaded.dialogueNode=="asya.advice","conversation round trip");
            });
            check("Skill tree enforces prerequisites, cost and permanent effects",()=>{
                var m=new GameModel();
                Assert(!m.Execute(new GameCommand("Learn","exam")).ok,"prerequisite");
                Act(m,"Learn","notes");Assert(m.State.skillPoints==0,"point spent");
                Assert(!m.Execute(new GameCommand("Learn","notes")).ok,"no duplicates");
                Prepare(m,"Study","math");Assert(m.Progress("math").knowledge==3,"study bonus");
                Assert(!m.Execute(new GameCommand("Learn","practice")).ok,"insufficient points");
            });
            check("Attending requires location and time window; no duplicate credit",()=>{
                var m=new GameModel();
                Assert(!m.Execute(new GameCommand("Attend","m1")).ok,"must walk to class");
                At(m,"lecturer");Assert(!m.Execute(new GameCommand("Attend","m1")).ok,"too early");
                WaitTo(m,525);Act(m,"Attend","m1");
                Assert(m.State.minute==630&&m.Attendance("math")==1&&m.Progress("math").knowledge==2,"class result");
                Assert(!m.Execute(new GameCommand("Attend","m1")).ok,"duplicate");
            });
            check("Late arrival misses class; sleep records skipped lessons",()=>{
                var m=new GameModel();At(m,"lecturer");WaitTo(m,556);
                Assert(!m.Execute(new GameCommand("Attend","m1")).ok,"16 minutes late");
                Sleep(m);Assert(m.State.missed.Contains("m1")&&m.State.missed.Contains("p1")&&m.State.missed.Contains("c1"),"overnight missed lessons");
                Assert(m.Day==1&&m.State.minute%1440==480,"next morning");
            });
            check("Homework cannot substitute compulsory attendance",()=>{
                var m=Ready("math");m.State.attended.Clear();
                Assert(!m.Execute(new GameCommand("Exam","math")).ok,"missing attendance blocks admission");
                Assert(m.Progress("math").status=="pending"&&m.Progress("math").attempts==0,"no hidden success");
            });
            check("Exam opens only on its date and exact deadline is accepted",()=>{
                var early=Ready("math");early.State.minute=Content.Course("math").Opens-1;
                Assert(!early.Execute(new GameCommand("Exam","math")).ok,"opens at 09");
                var exact=Ready("math");exact.State.minute=Content.Course("math").Deadline-60;
                Act(exact,"Exam","math");Assert(exact.Progress("math").status=="passed","exact deadline");
                var late=Ready("math");late.State.minute=Content.Course("math").Deadline-59;
                Assert(!late.Execute(new GameCommand("Exam","math")).ok,"must have full hour");
            });
            check("One overdue subject becomes debt while week continues",()=>{
                var m=new GameModel();WaitTo(m,Content.Course("math").Deadline+1);
                Assert(m.Progress("math").status=="debt"&&m.State.phase=="playing","debt independent of week");
                Assert(m.Progress("cpp").status=="pending","later deadline remains open");
                At(m,"professor");Assert(!m.Execute(new GameCommand("Exam","math")).ok,"no late submission");
            });
            check("Football and cinema have different time/resource effects",()=>{
                var m=new GameModel();m.State.energy=50;m.State.focus=40;m.State.morale=30;At(m,"football");Act(m,"Football");
                Assert(m.State.minute==570&&m.State.energy==32&&m.State.focus==60&&m.State.morale==60,"football");
                At(m,"cinema");Act(m,"Film");
                Assert(m.State.minute==690&&m.State.energy==42&&m.State.focus==70&&m.State.morale==85,"film");
            });
            check("Group preparation is limited to once per day",()=>{
                var m=new GameModel();At(m,"lev");Act(m,"Group","math");
                Assert(m.Progress("math").homework==1,"group homework");
                Assert(!m.Execute(new GameCommand("Group","cpp")).ok,"daily limit");
                Sleep(m);At(m,"lev");Act(m,"Group","cpp");
            });
            check("Inventory pickup, storage, consumption and shop budget",()=>{
                var m=new GameModel();At(m,"notes");Act(m,"Pickup","notes");
                Assert(!m.Execute(new GameCommand("Pickup","notes")).ok,"one pickup");
                Act(m,"UseNotes","cpp");Assert(m.State.notes==0&&m.Progress("cpp").knowledge==1,"consume");
                At(m,"vendor");Act(m,"Buy","coffee");Act(m,"Buy","coffee");Act(m,"Buy","coffee");
                Assert(m.State.money==0&&m.State.coffee==3,"budget");
                Assert(!m.Execute(new GameCommand("Buy","apple")).ok,"insufficient money");
                Act(m,"UseCoffee");Assert(m.State.coffee==2,"coffee consumed");
            });
            check("Unknown and remote commands leave the model unchanged",()=>{
                var m=new GameModel();string before=JsonUtility.ToJson(m.State);
                foreach(var c in new[]{new GameCommand("Exam","math"),new GameCommand("Homework","cpp"),new GameCommand("bad"),new GameCommand("Learn","unknown")})
                {Assert(!m.Execute(c).ok,"invalid command");Assert(JsonUtility.ToJson(m.State)==before,"atomicity");}
            });
            check("Exhaustion and unfinished week produce terminal outcomes",()=>{
                var m=new GameModel();m.State.energy=10;Prepare(m,"Study","math");
                Assert(m.State.phase=="lost","energy loss");
                Assert(!m.Execute(new GameCommand("Rest")).ok,"terminal lock");
                var week=new GameModel();WaitTo(week,Content.EndOfWeek);
                Assert(week.State.phase=="lost"&&week.State.courses.All(p=>p.status=="debt"),"week end");
            });
            check("Save round-trip preserves skills, inventory, conversation and schedule",()=>{
                var m=new GameModel();Act(m,"Learn","routine");Attend(m,"m1");
                At(m,"apple");Act(m,"Pickup","apple");At(m,"lev");Act(m,"Talk","lev");Act(m,"Reply","",2);
                var decoded=SaveData.Decode(SaveData.Encode(m.State));
                Assert(JsonUtility.ToJson(decoded)==JsonUtility.ToJson(m.State),"round-trip");
            });
            check("Corrupted, incompatible and impossible saves are rejected",()=>{
                var json=SaveData.Encode(GameState.New());
                var envelope=JsonUtility.FromJson<SaveEnvelope>(json);envelope.version=99;
                bool rejected=false;try{SaveData.Decode(JsonUtility.ToJson(envelope));}catch{rejected=true;}
                Assert(rejected,"future version");
                rejected=false;try{SaveData.Decode("{broken");}catch{rejected=true;}Assert(rejected,"broken JSON");
                var bad=GameState.New();bad.energy=-1;
                rejected=false;try{SaveData.Encode(bad);}catch{rejected=true;}Assert(rejected,"invalid resource");
                bad=GameState.New();bad.skills.Add("exam");bad.skillPoints=0;
                rejected=false;try{SaveData.Encode(bad);}catch{rejected=true;}Assert(rejected,"invalid skill tree");
            });
            check("Observer fires for successful commands and loaded states only",()=>{
                var m=new GameModel();int calls=0;m.Changed+=()=>calls++;
                m.Execute(new GameCommand("bad"));Assert(calls==0,"no false event");
                Act(m,"Learn","routine");Assert(calls==1,"command event");
                m.Replace(GameState.New());Assert(calls==2,"load event");
            });
            check("Three distinct weekly routes win, and academic skills save preparation",()=>{
                foreach(string strategy in new[]{"unskilled","academic","social"})
                    report.routes.Add(Summarize(strategy,BalancedWeek(strategy)));
                var plain=report.routes.First(r=>r.strategy=="unskilled");
                var academic=report.routes.First(r=>r.strategy=="academic");
                var social=report.routes.First(r=>r.strategy=="social");
                Assert(plain.skills==0&&plain.studies>0,"winning without skills remains possible through extra preparation");
                Assert(academic.studies<plain.studies&&academic.preparationMinutes<plain.preparationMinutes,"skills must save actual actions and time");
                Assert(social.groups>=3&&social.preparationMinutes<plain.preparationMinutes,"social route has distinct preparation");
            });
            check("Bare attendance and homework are insufficient even at maximum focus",()=>{
                foreach(var c in Content.Courses)
                {
                    var m=Ready(c.id);m.Progress(c.id).knowledge=6;m.State.focus=100;
                    Assert(m.Preview(c.id).admission&&m.Preview(c.id).score==18,"minimum admission score");
                    Act(m,"Exam",c.id);
                    Assert(m.Progress(c.id).status=="pending"&&m.Progress(c.id).attempts==1,"additional preparation required");
                }
            });
            check("Demo skill changes the same preparation from failure to a passing grade",()=>{
                var seed=DemoScenario.Create();
                Assert(seed.minute==3360&&seed.location=="study"&&seed.skills.Count==0,"legal Wednesday demo");
                foreach(bool skilled in new[]{false,true})
                {
                    var m=new GameModel(SaveData.Decode(SaveData.Encode(seed)));
                    int before=m.Progress("math").knowledge;
                    if(skilled)Act(m,"Learn","notes");
                    Prepare(m,"Study","math");Assert(m.Progress("math").knowledge-before==(skilled?3:2),"observable skill effect");
                    Prepare(m,"Homework","math");Act(m,"UseApple");At(m,"professor");
                    Act(m,"Talk","professor");Act(m,"Reply","",1);Act(m,"CloseTalk");
                    var preview=m.Preview("math");Assert(preview.score==(skilled?23:21),"matched actions compare skill effect");
                    Act(m,"Exam","math");
                    Assert((m.Progress("math").status=="passed")==skilled,"skill affects this route, alternatives remain available");
                    var loaded=SaveData.Decode(SaveData.Encode(m.State));Assert(loaded.courses.First(p=>p.id=="math").status==m.Progress("math").status,"demo result survives reload");
                }
                Assert(SaveData.DemoPath!=SaveData.PathName&&SaveData.DemoPath!=SaveData.LegacyPath,"separate demo save path");
            });
            check("Sleep restores less mood than social and leisure activities",()=>{
                var m=new GameModel();m.State.morale=30;Sleep(m);Assert(m.State.morale==42,"sleep mood +12");
                At(m,"boardgames");Act(m,"BoardGames");Assert(m.State.morale==62,"board games mood +20");
                At(m,"danya");Act(m,"Chat","danya");Assert(m.State.morale==87,"conversation mood +25");
            });
            check("Locations isolate interactions, allow round trips and preserve saves",()=>{
                var m=new GameModel();
                foreach(var room in Content.Locations)
                {
                    if(m.State.location!=room.id)Act(m,"Travel",room.id);
                    Assert(m.State.location==room.id&&m.State.minute==480,"travel and clock");
                    foreach(var remote in Content.Places.Where(p=>p.location!=room.id))
                    {m.State.x=remote.x;m.State.z=remote.z;Assert(!m.Near(remote.id),"remote place blocked");}
                    m.State.x=0;m.State.z=-6;
                    m=new GameModel(SaveData.Decode(SaveData.Encode(m.State)));
                    Assert(m.State.location==room.id,"location round trip");
                }
                Assert(!m.Execute(new GameCommand("Travel","missing")).ok,"unknown location");
                Assert(Content.Locations.Select(p=>p.id).Distinct().Count()==6,"six locations");
                Assert(Content.Places.Count(p=>p.location=="study"&&p.kind=="npc")>=4,"study NPCs");
                foreach(var npc in Content.Places.Where(p=>p.kind=="npc"))Assert(Content.Dialogue(npc.id+".root")!=null,"all NPCs talk");
            });
            check("Inventory lists only owned items and removes the last consumed item",()=>{
                var m=new GameModel();Assert(m.InventoryItems.Length==0,"empty inventory");
                At(m,"apple");Act(m,"Pickup","apple");
                Assert(m.InventoryItems.SequenceEqual(new[]{"apple"}),"only apple");
                Act(m,"UseApple");Assert(m.InventoryItems.Length==0,"last apple removed");
                At(m,"vending");Act(m,"Buy","coffee");
                Assert(m.InventoryItems.SequenceEqual(new[]{"coffee"}),"vending purchase visible");
                Act(m,"UseCoffee");Assert(m.InventoryItems.Length==0,"last coffee removed");
            });
            check("Every depleted resource causes loss and terminal actions stay locked",()=>{
                foreach(string resource in new[]{"health","energy","focus","morale"})
                {
                    var m=new GameModel();At(m,"desk");
                    if(resource=="health"){m.State.health=1;m.State.energy=30;}
                    if(resource=="energy")m.State.energy=10;
                    if(resource=="focus")m.State.focus=10;
                    if(resource=="morale")m.State.morale=3;
                    Act(m,"Study","math");
                    Assert(m.State.phase=="lost",resource+" terminal");
                    Assert(!m.Execute(new GameCommand("Travel","dorm")).ok,"cannot escape loss");
                    SaveData.Validate(SaveData.Decode(SaveData.Encode(m.State)));
                }
            });
            check("Productivity uses all four resources and changes study duration at thresholds",()=>{
                foreach(string resource in new[]{"health","energy","focus","morale"})
                foreach(int value in new[]{36,35,16,15})
                {
                    var m=new GameModel();
                    if(resource=="health")m.State.health=value;
                    if(resource=="energy")m.State.energy=value;
                    if(resource=="focus")m.State.focus=value;
                    if(resource=="morale")m.State.morale=value;
                    int rate=value<=15?50:value<=35?75:100;
                    int expected=(int)Math.Ceiling(4500d/rate);
                    Assert(m.Productivity==rate&&m.PreparationMinutes(45)==expected,"threshold "+resource+" "+value);
                    int before=m.State.minute;Prepare(m,"Study","math");
                    Assert(m.State.minute-before==expected,"actual duration");
                }
            });
            check("Low productivity reduces lesson gain without extending a scheduled class",()=>{
                var m=new GameModel();m.State.health=15;Attend(m,"m1");
                Assert(m.Progress("math").knowledge==1&&m.State.xp==10&&m.State.minute==630,"reduced knowledge and XP");
            });
            check("Overwork harms health; recovery and food restore it without extra injury",()=>{
                var m=new GameModel();m.State.health=50;m.State.energy=20;
                Act(m,"Wait","",30);Assert(m.State.health==48,"one health per 15 min");
                Rest(m);Assert(m.State.health==56,"rest health");
                Sleep(m);Assert(m.State.health==81,"sleep health");
                At(m,"apple");Act(m,"Pickup","apple");Act(m,"UseApple");Assert(m.State.health==86,"food health");
            });
            check("Dorm leisure has distinct costs and cannot run from another room",()=>{
                var m=new GameModel();At(m,"boardgames");Act(m,"BoardGames");Assert(m.State.minute==525,"boardgame duration");
                At(m,"console");Act(m,"Console");Assert(m.State.minute==585,"console duration");
                Act(m,"Travel","field");Assert(!m.Execute(new GameCommand("BoardGames")).ok,"remote entertainment blocked");
            });
            check("Old v2 save migrates to C++ and rooms with progress intact",()=>{
                var m=new GameModel();Attend(m,"m1");Prepare(m,"Homework","cpp");
                m.State.version=2;m.Progress("cpp").id="physics";m.State.x=-10;m.State.z=6;
                string state=JsonUtility.ToJson(m.State).Replace("\"health\":100,","").Replace("\"location\":\"study\",",""),digest;
                using(var hash=System.Security.Cryptography.SHA256.Create())digest=BitConverter.ToString(hash.ComputeHash(System.Text.Encoding.UTF8.GetBytes(state))).Replace("-","");
                var json=JsonUtility.ToJson(new SaveEnvelope {version=2,state=state,digest=digest});
                var migrated=SaveData.Decode(json);
                Assert(migrated.version==4&&migrated.health==100&&migrated.location=="study","migration defaults");
                Assert(migrated.courses.First(p=>p.id=="cpp").homework==1&&migrated.attended.Contains("m1"),"progress preserved");
                Assert(migrated.minute==m.State.minute&&migrated.xp==m.State.xp,"clock and XP preserved");
            });
            check("Strong grades do not bypass health and morale requirements at exams",()=>{
                foreach(string resource in new[]{"health","morale"})
                {
                    var m=Ready("math");
                    if(resource=="health")m.State.health=19;else m.State.morale=19;
                    Assert(!m.Preview("math").ready,"low "+resource+" prevents readiness");
                    Act(m,"Exam","math");
                    Assert(m.Progress("math").status=="pending"&&m.Progress("math").attempts==1,"failed attempt with good grades");
                }
            });

            check("Side quest content has unique NPC owners and valid objectives",()=>{
                Assert(Content.Quests.Length==4&&Content.Quests.Select(q=>q.id).Distinct().Count()==4,"four unique quests");
                Assert(Content.Quests.Select(q=>q.npc).Distinct().Count()==4,"different owners");
                foreach(var q in Content.Quests)
                {
                    Assert(Content.Place(q.npc)!=null&&Content.Dialogue(q.npc+".root")!=null,"owner dialogue");
                    Assert(q.xp>0&&q.money>0&&(q.goals.Length>0||q.apples>0),"reward and objectives");
                    Assert(q.goals.All(g=>new[]{"Study","Film","Chat","Football"}.Contains(g.command)&&g.count>0),"supported goals");
                }
            });
            check("Quests require an in-person owner conversation and reject duplicate acceptance atomically",()=>{
                var m=new GameModel();
                foreach(string id in new[]{"film_club","unknown"})
                    Assert(!m.Execute(new GameCommand("AcceptQuest",id)).ok,"cannot accept remotely");
                At(m,"liza");Assert(!m.Execute(new GameCommand("AcceptQuest","film_club")).ok,"must talk first");
                Act(m,"Talk","liza");Assert(!m.Execute(new GameCommand("AcceptQuest","apple_for_games")).ok,"wrong owner");
                Act(m,"AcceptQuest","film_club");string before=JsonUtility.ToJson(m.State);
                Assert(!m.Execute(new GameCommand("AcceptQuest","film_club")).ok,"duplicate blocked");
                Assert(JsonUtility.ToJson(m.State)==before,"failed acceptance is atomic");
                Act(m,"Travel","study");Assert(!m.Execute(new GameCommand("ClaimQuest","film_club")).ok,"remote claim blocked");
            });
            check("Study quest counts only successful work after acceptance and survives event pruning",()=>{
                var m=new GameModel();Prepare(m,"Study","math");
                At(m,"asya");Act(m,"Talk","asya");Act(m,"AcceptQuest","study_help");
                Assert(m.QuestProgress("study_help").counts[0]==0,"no retroactive credit");
                At(m,"cinema");Act(m,"Film");Assert(m.QuestProgress("study_help").counts[0]==0,"unrelated action");
                At(m,"desk");Assert(!m.Execute(new GameCommand("Study","unknown")).ok,"failed action");
                Prepare(m,"Study","math");Assert(m.QuestProgress("study_help").counts[0]==1,"first goal");
                m=new GameModel(SaveData.Decode(SaveData.Encode(m.State)));
                Prepare(m,"Study","cpp");Assert(m.QuestReady("study_help"),"any pending subject counts");
                for(int i=0;i<305;i++)Act(m,"CloseTalk");
                Assert(m.State.events.Count==300&&m.QuestReady("study_help"),"progress independent of event history");
            });
            check("Football quest tracks both objectives independently after acceptance",()=>{
                var m=new GameModel();At(m,"football");Act(m,"Football");
                At(m,"sasha");Act(m,"Talk","sasha");Act(m,"AcceptQuest","friendly_match");
                At(m,"timur");Act(m,"Talk","timur");Assert(!m.QuestReady("friendly_match"),"opening dialogue is not a forty-minute chat");
                Act(m,"Chat","timur");Assert(m.QuestProgress("friendly_match").counts.SequenceEqual(new[]{1,0}),"one objective");
                m=new GameModel(SaveData.Decode(SaveData.Encode(m.State)));
                At(m,"football");Act(m,"Football");Assert(m.QuestReady("friendly_match"),"both objectives");
                Act(m,"Football");Assert(m.QuestProgress("friendly_match").counts[1]==1,"counter capped");
            });
            check("Delivery consumes one owned item only at turn-in and cannot reuse a consumed apple",()=>{
                var m=new GameModel();At(m,"apple");Act(m,"Pickup","apple");
                At(m,"sonya");Act(m,"Talk","sonya");Act(m,"AcceptQuest","apple_for_games");
                Assert(m.QuestReady("apple_for_games")&&m.State.apple==1,"owned item accepted, not consumed on acceptance");
                Act(m,"UseApple");string before=JsonUtility.ToJson(m.State);
                Assert(!m.QuestReady("apple_for_games")&&!m.Execute(new GameCommand("ClaimQuest","apple_for_games")).ok,"consumed item unavailable");
                Assert(JsonUtility.ToJson(m.State)==before,"failed delivery atomic");
                At(m,"vendor");Act(m,"Buy","apple");At(m,"sonya");Act(m,"Talk","sonya");
                int money=m.State.money,xp=m.State.xp;Act(m,"ClaimQuest","apple_for_games");
                Assert(m.State.apple==0&&m.State.money==money+35&&m.State.xp==xp+20,"one item and exact reward");
                SaveData.Validate(SaveData.Decode(SaveData.Encode(m.State)));
            });
            check("All four quests can be completed and rewards stay claimed after saving",()=>{
                foreach(var q in Content.Quests)
                {
                    var m=new GameModel();At(m,q.npc);Act(m,"Talk",q.npc);Act(m,"AcceptQuest",q.id);
                    foreach(var goal in q.goals)
                    for(int i=0;i<goal.count;i++)
                    {
                        string place=goal.command=="Study"?"desk":goal.command=="Film"?"cinema":goal.command=="Chat"?"timur":"football";
                        At(m,place);Act(m,goal.command,goal.command=="Study"?"math":goal.id);
                    }
                    if(q.apples>0){At(m,"apple");Act(m,"Pickup","apple");}
                    At(m,q.npc);Act(m,"Talk",q.npc);
                    int money=m.State.money,xp=m.State.xp;Act(m,"ClaimQuest",q.id);
                    Assert(m.State.money==money+q.money&&m.State.xp==xp+q.xp,"exact reward "+q.id);
                    m=new GameModel(SaveData.Decode(SaveData.Encode(m.State)));
                    string before=JsonUtility.ToJson(m.State);
                    Assert(m.QuestProgress(q.id).claimed&&!m.Execute(new GameCommand("ClaimQuest",q.id)).ok,"no reward farming "+q.id);
                    Assert(!m.Execute(new GameCommand("AcceptQuest",q.id)).ok&&JsonUtility.ToJson(m.State)==before,"cannot restart quest");
                }
            });
            check("Old v3 saves migrate to v4 without quests or losing existing progress",()=>{
                var m=new GameModel();Attend(m,"m1");Prepare(m,"Homework","cpp");
                m.State.version=3;
                string state=JsonUtility.ToJson(m.State).Replace("\"quests\":[],",""),digest;
                Assert(!state.Contains("\"quests\""),"legacy fixture has no quest field");
                using(var hash=System.Security.Cryptography.SHA256.Create())digest=BitConverter.ToString(hash.ComputeHash(System.Text.Encoding.UTF8.GetBytes(state))).Replace("-","");
                var migrated=SaveData.Decode(JsonUtility.ToJson(new SaveEnvelope {version=3,state=state,digest=digest}));
                Assert(migrated.version==4&&migrated.quests.Count==0,"new save defaults");
                Assert(migrated.minute==m.State.minute&&migrated.xp==m.State.xp&&migrated.attended.Contains("m1"),"week preserved");
                Assert(migrated.courses.First(p=>p.id=="cpp").homework==1,"homework preserved");
            });
            check("Malformed quest states are rejected without replacing the current game",()=>{
                var m=new GameModel();At(m,"asya");Act(m,"Talk","asya");Act(m,"AcceptQuest","study_help");
                var corruptions=new Action<GameState>[] {
                    s=>s.quests=null,
                    s=>s.quests.Add(s.quests[0]),
                    s=>s.quests[0].id="unknown",
                    s=>s.quests[0].counts.Clear(),
                    s=>s.quests[0].counts[0]=-1,
                    s=>s.quests[0].counts[0]=3,
                    s=>s.quests[0].acceptedMinute=s.minute+1,
                    s=>{s.quests[0].claimed=true;s.quests[0].claimedMinute=s.minute;},
                    s=>s.quests[0].claimedMinute=s.minute
                };
                foreach(var corrupt in corruptions)
                {
                    var bad=SaveData.Decode(SaveData.Encode(m.State));corrupt(bad);
                    string before=JsonUtility.ToJson(m.State);bool rejected=false;
                    try{m.Replace(bad);}catch(InvalidDataException){rejected=true;}
                    Assert(rejected&&JsonUtility.ToJson(m.State)==before,"invalid quest rejected atomically");
                }
            });
            check("Terminal states block quest rewards even when goals are ready",()=>{
                var m=new GameModel();At(m,"sonya");Act(m,"Talk","sonya");Act(m,"AcceptQuest","apple_for_games");
                At(m,"apple");Act(m,"Pickup","apple");m.State.energy=1;Prepare(m,"Study","math");
                Assert(m.State.phase=="lost","terminal setup");
                int xp=m.State.xp,money=m.State.money;
                Assert(!m.Execute(new GameCommand("ClaimQuest","apple_for_games")).ok&&m.State.xp==xp&&m.State.money==money,"no rescue after loss");
            });
            LastFailed=report.failed;return JsonUtility.ToJson(report,true);
        }
    }
}
