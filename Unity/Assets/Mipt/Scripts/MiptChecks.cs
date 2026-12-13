using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;

namespace MiptRpg
{
    [Serializable] public sealed class CheckReport { public int passed,failed;public string version=Content.Version;public List<string> checks=new List<string>(); }
    public static class SelfTests
    {
        public static int LastFailed;
        static void Assert(bool condition,string message) {if(!condition)throw new Exception(message);}
        static void At(GameModel m,string id) {var p=Content.Place(id);m.State.x=p.x;m.State.z=p.z-1;}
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
                Assert(m.Progress("physics").status=="pending","later deadline remains open");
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
                Assert(!m.Execute(new GameCommand("Group","physics")).ok,"daily limit");
                Sleep(m);At(m,"lev");Act(m,"Group","physics");
            });
            check("Inventory pickup, storage, consumption and shop budget",()=>{
                var m=new GameModel();At(m,"notes");Act(m,"Pickup","notes");
                Assert(!m.Execute(new GameCommand("Pickup","notes")).ok,"one pickup");
                Act(m,"UseNotes","physics");Assert(m.State.notes==0&&m.Progress("physics").knowledge==1,"consume");
                At(m,"vendor");Act(m,"Buy","coffee");Act(m,"Buy","coffee");Act(m,"Buy","coffee");
                Assert(m.State.money==0&&m.State.coffee==3,"budget");
                Assert(!m.Execute(new GameCommand("Buy","apple")).ok,"insufficient money");
                Act(m,"UseCoffee");Assert(m.State.coffee==2,"coffee consumed");
            });
            check("Unknown and remote commands leave the model unchanged",()=>{
                var m=new GameModel();string before=JsonUtility.ToJson(m.State);
                foreach(var c in new[]{new GameCommand("Exam","math"),new GameCommand("Homework","physics"),new GameCommand("bad"),new GameCommand("Learn","unknown")})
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
                bool rejected=false;try{SaveData.Decode(json.Replace("\"version\": 2","\"version\": 3"));}catch{rejected=true;}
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
            check("Complete seven-day route closes all three subjects and survives reload",()=>{
                var m=new GameModel();
                Attend(m,"m1");Attend(m,"p1");Attend(m,"c1");
                Prepare(m,"Homework","math");Rest(m);Prepare(m,"Homework","math");Sleep(m);
                Attend(m,"m2");Attend(m,"p2");Attend(m,"c2");
                Prepare(m,"Homework","physics");Prepare(m,"Homework","physics");Rest(m);Sleep(m);
                Exam(m,"math");Assert(m.Progress("math").status=="passed","math on Wednesday");
                Prepare(m,"Study","physics");
                Prepare(m,"Homework","code");Prepare(m,"Homework","code");Prepare(m,"Study","code");
                At(m,"cinema");Act(m,"Film");
                m=new GameModel(SaveData.Decode(SaveData.Encode(m.State)));Sleep(m);
                At(m,"football");Act(m,"Football");Sleep(m);
                Exam(m,"physics");Assert(m.Progress("physics").status=="passed","physics on Friday");
                Sleep(m);Sleep(m);
                Exam(m,"code");
                Assert(m.Day==6&&m.State.phase=="won"&&m.State.courses.All(p=>p.status=="passed"),"Sunday victory");
                SaveData.Validate(SaveData.Decode(SaveData.Encode(m.State)));
            });
            LastFailed=report.failed;return JsonUtility.ToJson(report,true);
        }
    }
}
