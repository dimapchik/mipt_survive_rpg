using System;
using System.Collections.Generic;
using System.Collections;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEngine.InputSystem;

namespace MiptRpg
{
    public sealed class MiptGame : MonoBehaviour
    {
        public Material GreyboxMaterial;
        int uiFrames;
        bool tourCheck, demoMode, demoSaved, demoReloaded;
        float demoStarted, demoElapsed;
        bool HasActiveSave {get {return demoMode?File.Exists(SaveData.DemoPath):SaveData.HasSave;}}
        public GameModel Model {get;private set;}
        public string Modal {get;private set;}="intro";
        public string SelectedPlace {get;private set;}="";
        public string Notice {get;private set;}="Добро пожаловать. Начни учебную неделю или загрузи сохранение.";
        Camera view; CharacterController controller; Transform actor,roomRoot;
        string displayedLocation="";
        readonly Dictionary<Color,Material> materials=new Dictionary<Color,Material>();
        public const float MoveSpeed=8.5f;
        readonly Dictionary<string,GameObject> objects=new Dictionary<string,GameObject>();
        readonly List<Rect> walls=new List<Rect>();
        readonly Queue<Vector3> route=new Queue<Vector3>();
        GUIStyle text,small,title,heading,button,muted,center;
        Font font; Vector2 scroll; string courseMode="",saveNotice="",selectedQuest="";
        float scale=1,ox,oy,lastSave; bool started;
        static readonly Color Ink=new Color(.13f,.23f,.23f),Green=new Color(.24f,.40f,.33f),Paper=new Color(.96f,.97f,.92f),Gold=new Color(.82f,.68f,.40f);
        void Awake()
        {
            if(Environment.GetCommandLineArgs().Contains("--self-test"))
            {
                string report=SelfTests.Run();
                Debug.Log(report);
                var args=Environment.GetCommandLineArgs();int index=Array.IndexOf(args,"--test-output");
                if(index>=0&&index+1<args.Length)File.WriteAllText(args[index+1],report);
                Application.Quit(SelfTests.LastFailed==0?0:1);enabled=false;return;
            }
            tourCheck=Environment.GetCommandLineArgs().Contains("--tour-check");
            Application.targetFrameRate=60;
            Model=new GameModel();Model.Changed+=OnChanged;
            BuildWorld();SyncPlayer();
            if(tourCheck){Application.runInBackground=true;StartCoroutine(CheckLocationTour());}
            if(Environment.GetCommandLineArgs().Contains("--scene-check")){Application.runInBackground=true;Invoke("FinishSceneCheck",3f);}
        }
        void OnChanged()
        {
            if(displayedLocation!=Model.State.location){BuildLocation();route.Clear();SyncPlayer();SelectedPlace="";}
            if(started)Save(false);
            if(Model.State.phase!="playing")Modal="result";
            foreach(var pair in objects)
                if(Content.Place(pair.Key).kind=="pickup")pair.Value.SetActive(!Model.State.collected.Contains(pair.Key));
        }
        public bool Do(string type,string id="",int amount=0)
        {
            var result=Model.Execute(new GameCommand(type,id,amount));Notice=result.message;
            if(Model.State.phase!="playing")Modal="result";
            return result.ok;
        }
        void NewWeek()
        {
            demoMode=false;demoSaved=false;demoReloaded=false;started=true;Model.Replace(GameState.New());route.Clear();SyncPlayer();Modal="";
            Notice="Первая пара: матанализ, ПН 09:00. N — расписание. Одна стартовая точка навыков уже доступна.";
        }
        void Save(bool announce)
        {
            if(tourCheck)return;
            try {
                SaveData.Write(Model.State,demoMode?SaveData.DemoPath:null);
                if(demoMode&&announce&&Model.Progress("math").status=="passed")demoSaved=true;
                saveNotice=(demoMode?"Сейв демо: ":"Автосейв: ")+Content.Date(Model.State.minute);
                if(announce)Notice=demoMode?"Демо сохранено отдельно. F9 — проверить загрузку.":"Сохранено: "+SaveData.PathName;
            }
            catch(Exception e) {saveNotice="Ошибка сохранения";Notice="Не удалось сохранить: "+e.Message;}
        }
        void Load()
        {
            try
            {
                var loaded=SaveData.Read(demoMode?SaveData.DemoPath:null);started=true;Model.Replace(loaded);
                if(demoMode){demoReloaded=demoSaved&&Model.Progress("math").status=="passed";if(demoReloaded)demoElapsed=Time.unscaledTime-demoStarted;}route.Clear();SyncPlayer();
                Modal=loaded.phase!="playing"?"result":loaded.dialogueNode!=""?"dialogue":"";
                Notice="Сохранение загружено: "+Content.Date(loaded.minute)+".";
            }
            catch(Exception e) {Notice="Загрузка не удалась. Текущая неделя не изменена. "+e.Message;}
        }
        void StartDemo()
        {
            demoMode=true;demoSaved=false;demoReloaded=false;demoStarted=Time.unscaledTime;demoElapsed=0;
            started=true;Model.Replace(DemoScenario.Create());route.Clear();SyncPlayer();Modal="";courseMode="";
            Notice="Короткое демо: сдай матанализ. Следующий шаг показан справа. Личная неделя сохранена отдельно.";
        }
        void MainMenu()
        {
            if(started)Save(false);
            started=false;demoMode=false;demoSaved=false;demoReloaded=false;
            Model.Replace(GameState.New());route.Clear();SyncPlayer();Open("intro");
            Notice="Выбери короткое демо или полную неделю.";
        }
        public int DemoStep
        {
            get {
                if(!Model.Has("notes"))return 0;
                if(!Model.State.events.Any(e=>e.kind=="Study"&&e.id=="math"))return 1;
                if(Model.Progress("math").homework<2)return 2;
                if(!Model.State.events.Any(e=>e.kind=="UseApple"))return 3;
                if(!Model.State.events.Any(e=>e.kind=="Talk"&&e.id=="professor"))return 4;
                if(Model.Progress("math").status!="passed")return 5;
                if(!demoSaved)return 6;
                if(!demoReloaded)return 7;
                return 8;
            }
        }
        static readonly string[] DemoHints={
            "Навыки [K] → изучи «Конспектирование»: разбор даёт +3 знания вместо +2.",
            "Предметы [J] → Матанализ → «Разобрать». Посмотри, как выросли знания.",
            "Предметы [J] → Матанализ → «ДЗ»: заверши допуск 2/2.",
            "Рюкзак [I] → «Съесть яблоко». Расходник восстановит энергию и исчезнет.",
            "Закрой окно. Справа «К профессору» → дождись подхода → E → «Поговорить».",
            "Закрой диалог. Предметы [J] → Матанализ → «Защитить»: сравни балл с порогом 22.",
            "Матанализ зачтён! Закрой окно и нажми «Сохранить [F5]».",
            "Нажми «Загрузить [F9]»: проверь, что матанализ остался зачтён.",
            "Цикл завершён: навык → подготовка → предмет → NPC → зачёт → сохранение и загрузка."
        };
        void DrawDemoGuide()
        {
            int step=DemoStep;
            Label(new Rect(1080,465,320,30),step==8?"ДЕМО ЗАВЕРШЕНО":"ДЕМО · шаг "+(step+1)+" / 8",heading);
            Label(new Rect(1080,505,320,135),DemoHints[step],text);
            if(step==4||step==5)Btn(new Rect(1080,650,320,38),"К профессору",()=>GoTo("professor"));
            if(step==1||step==2)Btn(new Rect(1080,650,320,38),"К столу в боталке",()=>GoTo("desk"));
            if(step==8)Btn(new Rect(1080,650,320,38),"В главное меню",MainMenu);
            Label(new Rect(1080,707,320,73),"Личная неделя не заменяется.\n"+(step==8?"Время демо: "+Mathf.FloorToInt(demoElapsed/60)+" мин.":"Для полной игры выбери «Новая неделя» в меню."),small);
        }
        void SyncPlayer() {controller.enabled=false;actor.position=new Vector3(Model.State.x,.05f,Model.State.z);controller.enabled=true;}
        void Open(string modal) {route.Clear();Modal=modal;scroll=Vector2.zero;}
        void Close()
        {
            if(Modal=="intro"||Modal=="result")return;
            if(Modal=="quest"){Open("dialogue");return;}
            if(Modal=="dialogue"&&Model.State.dialogueNode!="")Do("CloseTalk");
            Modal="";courseMode="";
        }
        void Interact()
        {
            var near=Model.Nearest();if(near==null){Notice="Подойди ближе к NPC или объекту.";return;}
            if(near.kind=="pickup"){Do("Pickup",near.id);return;}
            SelectedPlace=near.id;Open("interaction");
        }
        void Update()
        {
            if(Model==null)return;
            UpdateCameraRect();
            if(tourCheck)return;
            if(started&&Time.unscaledTime-lastSave>8){Save(false);lastSave=Time.unscaledTime;}
            var k=Keyboard.current;if(k==null)return;
            if(k.f5Key.wasPressedThisFrame&&started)Save(true);
            if(k.f9Key.wasPressedThisFrame)Load();
            if(k.escapeKey.wasPressedThisFrame){if(Modal=="")Open("pause");else Close();}
            if(!started||Model.State.phase!="playing")return;
            if(Modal=="")
            {
                if(k.mKey.wasPressedThisFrame)Open("map");
                if(k.nKey.wasPressedThisFrame)Open("week");
                if(k.jKey.wasPressedThisFrame)Open("courses");
                if(k.kKey.wasPressedThisFrame)Open("skills");
                if(k.iKey.wasPressedThisFrame)Open("inventory");
                if(k.qKey.wasPressedThisFrame)Open("quests");
                if(k.eKey.wasPressedThisFrame)Interact();
            }
            if(Modal!="")return;
            float x=(k.dKey.isPressed||k.rightArrowKey.isPressed?1:0)-(k.aKey.isPressed||k.leftArrowKey.isPressed?1:0);
            float z=(k.wKey.isPressed||k.upArrowKey.isPressed?1:0)-(k.sKey.isPressed||k.downArrowKey.isPressed?1:0);
            var delta=new Vector3(x,0,z);
            if(delta.sqrMagnitude>0){route.Clear();delta.Normalize();}
            else if(route.Count>0)
            {
                var target=route.Peek();delta=target-actor.position;delta.y=0;
                while(route.Count>0&&Vector3.Distance(new Vector3(actor.position.x,0,actor.position.z),route.Peek())<.16f)route.Dequeue();
                delta=route.Count>0?route.Peek()-actor.position:Vector3.zero;delta.y=0;
                if(delta.magnitude>0)delta=delta.normalized*Mathf.Min(1,delta.magnitude/Mathf.Max(.001f,MoveSpeed*Time.deltaTime));
            }
            controller.Move((delta*MoveSpeed+Vector3.down*2f)*Time.deltaTime);
            var pos=actor.position;pos.x=Mathf.Clamp(pos.x,-15f,15f);pos.z=Mathf.Clamp(pos.z,-9f,9f);
            if(pos!=actor.position){controller.enabled=false;actor.position=pos;controller.enabled=true;}
            Model.State.x=actor.position.x;Model.State.z=actor.position.z;
            if(Mouse.current!=null&&Mouse.current.leftButton.wasPressedThisFrame)
            {
                var point=Mouse.current.position.ReadValue();
                if(view.pixelRect.Contains(point)&&(Screen.height-point.y-oy)/scale>170)
                {
                    var ray=view.ScreenPointToRay(point);var plane=new Plane(Vector3.up,Vector3.zero);
                    float distance;if(plane.Raycast(ray,out distance))WalkTo(ray.GetPoint(distance));
                }
            }
        }
        IEnumerator CaptureTour(string directory,string name)
        {
            yield return null;
            yield return new WaitForEndOfFrame();
            ScreenCapture.CaptureScreenshot(Path.Combine(directory,name+".png"));
            yield return new WaitForSeconds(.2f);
        }
        IEnumerator CheckLocationTour()
        {
            var args=Environment.GetCommandLineArgs();int arg=Array.IndexOf(args,"--tour-output");
            if(arg<0||arg+1>=args.Length){Debug.LogError("Tour requires --tour-output directory");Application.Quit(1);yield break;}
            string directory=Path.GetFullPath(args[arg+1]);Directory.CreateDirectory(directory);
            var results=new List<string>();bool passed=true;
            Action<bool,string> check=(ok,name)=>{results.Add((ok?"PASS ":"FAIL ")+name);if(!ok)passed=false;};
            Action<string> at=id=>{var p=Content.Place(id);Model.State.x=p.x;Model.State.z=p.z-1;SyncPlayer();};
            NewWeek();
            while(!UnityEngine.Rendering.SplashScreen.isFinished)yield return null;
            yield return new WaitForSeconds(.3f);
            foreach(var room in Content.Locations)
            {
                if(Model.State.location!=room.id)Travel(room.id);
                yield return CaptureTour(directory,room.id);
                check(displayedLocation==room.id&&objects.Keys.OrderBy(x=>x).SequenceEqual(Content.Places.Where(p=>p.location==room.id).Select(p=>p.id).OrderBy(x=>x)),"Only "+room.id+" objects are active");
                check(actor.position.z==Model.State.z&&actor.position.x==Model.State.x,"Player spawn in "+room.id);
            }
            Travel("dorm");Open("inventory");
            check(Model.InventoryItems.Length==0,"Empty inventory");
            yield return CaptureTour(directory,"inventory-empty");
            at("apple");Do("Pickup","apple");
            check(Model.InventoryItems.SequenceEqual(new[]{"apple"}),"Only owned apple shown");
            yield return CaptureTour(directory,"inventory-apple");
            Do("UseApple");check(Model.InventoryItems.Length==0,"Consumed item disappears");
            yield return CaptureTour(directory,"inventory-consumed");
            Travel("field");at("vending");SelectedPlace="vending";Open("interaction");
            yield return CaptureTour(directory,"vending");
            Do("Buy","coffee");
            check(Model.State.coffee==1&&Model.State.money==80,"Vending purchase");
            var loaded=SaveData.Decode(SaveData.Encode(Model.State));Model.Replace(loaded);
            check(Model.State.location=="field"&&Model.State.coffee==1,"Room and inventory survive reload");
            Travel("study");at("misha");Do("Talk","misha");Open("dialogue");Do("Reply","",0);
            check(Model.State.dialogueNode=="misha.advice"&&Model.State.flags.Contains("misha_advice"),"New C++ dialogue branch");
            yield return CaptureTour(directory,"cpp-dialogue");
            Close();at("desk");Model.State.health=25;Open("courses");
            check(Model.Productivity==75&&Model.PreparationMinutes(60)==80,"Low productivity prices");
            yield return CaptureTour(directory,"productivity");
            int before=Model.State.minute;Do("Homework","math");
            check(Model.State.minute-before==80,"Actual homework time");
            Model.State.health=1;Model.State.energy=20;Do("Wait","",15);
            check(Model.State.phase=="lost"&&Modal=="result"&&!Do("Travel","dorm"),"Health loss opens terminal screen");
            yield return CaptureTour(directory,"health-loss");
            NewWeek();Open("quests");yield return CaptureTour(directory,"quests-empty");
            at("liza");Do("Talk","liza");Open("dialogue");yield return CaptureTour(directory,"quest-dialogue");
            selectedQuest="film_club";Open("quest");yield return CaptureTour(directory,"quest-offer");
            check(Do("AcceptQuest","film_club")&&Model.State.quests.Count==1,"NPC grants a side quest in dialogue");
            at("cinema");Do("Film");Open("quests");
            check(Model.QuestReady("film_club"),"Quest journal tracks a completed objective");
            yield return CaptureTour(directory,"quests-ready");
            at("liza");Do("Talk","liza");selectedQuest="film_club";Open("quest");
            yield return CaptureTour(directory,"quest-turn-in");
            int rewardMoney=Model.State.money;Do("ClaimQuest","film_club");
            check(Model.QuestProgress("film_club").claimed&&Model.State.money==rewardMoney+25,"NPC delivers the quest reward once");
            yield return CaptureTour(directory,"quest-completed");
            Model.Replace(SaveData.Decode(SaveData.Encode(Model.State)));Open("quests");
            check(Model.QuestProgress("film_club").claimed&&!Do("ClaimQuest","film_club"),"Completed side quest survives reload without duplicate reward");
            at("sonya");Do("Talk","sonya");Do("AcceptQuest","apple_for_games");
            Travel("study");at("asya");Do("Talk","asya");Do("AcceptQuest","study_help");
            at("desk");Do("Study","math");
            Travel("field");at("sasha");Do("Talk","sasha");Do("AcceptQuest","friendly_match");
            Open("quests");yield return CaptureTour(directory,"quests-multiple");scroll=new Vector2(0,350);yield return CaptureTour(directory,"quests-scroll");
            check(Model.State.quests.Count==4,"Journal lists all accepted and completed quests");
            Travel("dorm");at("apple");Do("Pickup","apple");at("sonya");Do("Talk","sonya");selectedQuest="apple_for_games";Open("quest");
            yield return CaptureTour(directory,"quest-delivery");
            check(Do("ClaimQuest","apple_for_games")&&Model.State.apple==0,"Delivery consumes an item in the rendered game");
            StartDemo();
            check(demoMode&&DemoStep==0&&Model.State.minute==3360,"Demo starts from legal Wednesday state");
            yield return CaptureTour(directory,"demo-start");
            Open("skills");Do("Learn","notes");yield return CaptureTour(directory,"demo-skill");
            Open("courses");int knowledge=Model.Progress("math").knowledge;Do("Study","math");
            check(Model.Progress("math").knowledge==knowledge+3&&DemoStep==2,"Demo shows actual note-taking benefit");
            yield return CaptureTour(directory,"demo-study");
            Do("Homework","math");Do("UseApple");Travel("faculty");at("professor");
            Do("Talk","professor");Open("dialogue");yield return CaptureTour(directory,"demo-dialogue");
            Do("Reply","",1);Do("CloseTalk");Open("courses");Do("Exam","math");
            check(Model.Progress("math").status=="passed"&&DemoStep==6,"Demo exam passes through ordinary commands");
            yield return CaptureTour(directory,"demo-exam");
            Model.Replace(SaveData.Decode(SaveData.Encode(Model.State)));demoSaved=true;demoReloaded=true;Close();
            check(DemoStep==8,"Demo completion survives state round trip");
            yield return CaptureTour(directory,"demo-complete");
            MainMenu();yield return CaptureTour(directory,"intro");
            check(!started&&!demoMode&&Modal=="intro","Demo returns to menu without starting a personal week");
            check(uiFrames>0,"GUI rendered");
            File.WriteAllText(Path.Combine(directory,"tour-checks.txt"),string.Join("\n",results));
            Debug.Log("MIPT_TOUR_CHECK "+(passed?"PASS":"FAIL")+" checks="+results.Count);
            Application.Quit(passed?0:1);
        }
        void FinishSceneCheck()
        {
            var renderers=FindObjectsByType<Renderer>(FindObjectsSortMode.None);
            bool ok=controller!=null&&view!=null&&uiFrames>0&&renderers.Length>=10&&renderers.All(r=>r.sharedMaterial!=null&&r.sharedMaterial.shader!=null&&r.sharedMaterial.shader.isSupported);
            Debug.Log("MIPT_SCENE_CHECK "+(ok?"PASS":"FAIL")+" renderers="+renderers.Length+" guiFrames="+uiFrames);
            var args=Environment.GetCommandLineArgs();int index=Array.IndexOf(args,"--scene-output");
            if(index>=0&&index+1<args.Length)ScreenCapture.CaptureScreenshot(args[index+1]);
            Invoke(ok?"ExitScenePass":"ExitSceneFail",1f);
        }
        void ExitScenePass(){Application.Quit(0);}
        void ExitSceneFail(){Application.Quit(1);}
        void OnApplicationQuit(){if(started&&Model!=null)Save(false);}
        void OnApplicationFocus(bool focus){if(!focus&&started&&Model!=null)Save(false);}
        Material Mat(Color color)
        {
            if(GreyboxMaterial==null)throw new InvalidOperationException("Greybox material must be assigned in the scene before building.");
            Material mat;if(materials.TryGetValue(color,out mat))return mat;
            mat=new Material(GreyboxMaterial);mat.color=color;materials[color]=mat;return mat;
        }
        GameObject Primitive(string name,PrimitiveType type,Vector3 pos,Vector3 size,Color color,bool solid=true)
        {
            var go=GameObject.CreatePrimitive(type);go.name=name;go.transform.position=pos;go.transform.localScale=size;
            go.GetComponent<Renderer>().sharedMaterial=Mat(color);
            if(roomRoot!=null)go.transform.SetParent(roomRoot,true);
            if(!solid)Destroy(go.GetComponent<Collider>());
            return go;
        }
        void Wall(float x,float z,float w,float h)
        {
            walls.Add(new Rect(x-w/2,z-h/2,w,h));
            Primitive("Greybox wall",PrimitiveType.Cube,new Vector3(x,.48f,z),new Vector3(w,.96f,h),new Color(.53f,.61f,.54f));
        }
        void Room(float x,float z,float w,float h,bool northDoor)
        {
            Primitive("Room floor",PrimitiveType.Cube,new Vector3(x,0,z),new Vector3(w,.08f,h),new Color(.84f,.87f,.80f));
            Wall(x-w/2,z,.30f,h);Wall(x+w/2,z,.30f,h);
            float closed=z+(northDoor?-h/2:h/2),door=z+(northDoor?h/2:-h/2);
            Wall(x,closed,w,.30f);
            float piece=(w-2.6f)/2;
            Wall(x-w/2+piece/2,door,piece,.30f);Wall(x+w/2-piece/2,door,piece,.30f);
        }
        void BuildWorld()
        {
            view=Camera.main;
            if(view==null){var go=new GameObject("Main Camera");view=go.AddComponent<Camera>();go.tag="MainCamera";}
            view.orthographic=true;view.orthographicSize=12.5f;view.transform.position=new Vector3(0,32,-16);view.transform.LookAt(Vector3.zero);
            view.clearFlags=CameraClearFlags.SolidColor;view.backgroundColor=new Color(.73f,.79f,.72f);
            var light=FindAnyObjectByType<Light>();
            if(light==null)light=new GameObject("Main Light").AddComponent<Light>();
            light.type=LightType.Directional;light.transform.rotation=Quaternion.Euler(55,-25,0);light.intensity=1.6f;
            RenderSettings.ambientLight=new Color(.65f,.70f,.64f);
            BuildLocation();
            var player=new GameObject("Student");actor=player.transform;
            controller=player.AddComponent<CharacterController>();controller.height=1.8f;controller.radius=.35f;controller.center=new Vector3(0,.9f,0);controller.stepOffset=.25f;
            var capsule=Primitive("Player greybox",PrimitiveType.Capsule,new Vector3(0,.9f,0),new Vector3(.7f,.9f,.7f),new Color(.18f,.43f,.48f),false);
            capsule.transform.SetParent(actor,false);
        }
        void BuildLocation()
        {
            if(roomRoot!=null){roomRoot.gameObject.SetActive(false);Destroy(roomRoot.gameObject);}
            roomRoot=new GameObject("Location_"+Model.State.location).transform;
            displayedLocation=Model.State.location;objects.Clear();walls.Clear();
            bool field=displayedLocation=="field";
            var floor=field?new Color(.44f,.63f,.44f):displayedLocation=="dorm"?new Color(.81f,.75f,.63f):displayedLocation=="study"?new Color(.76f,.83f,.80f):new Color(.84f,.86f,.79f);
            Primitive("Floor",PrimitiveType.Cube,new Vector3(0,-.15f,0),new Vector3(33,.25f,21),floor);
            Wall(-15.7f,0,.3f,19.5f);Wall(15.7f,0,.3f,19.5f);Wall(0,9.7f,31.7f,.3f);Wall(0,-9.7f,31.7f,.3f);
            if(field)
            {
                foreach(float x in new[]{-6f,6f})Primitive("Goal",PrimitiveType.Cube,new Vector3(x,.7f,0),new Vector3(.12f,1.4f,3.8f),Color.white,false);
                foreach(float z in new[]{-4f,4f})Primitive("Sideline",PrimitiveType.Cube,new Vector3(0,.01f,z),new Vector3(14,.05f,.12f),Color.white,false);
                Primitive("Halfway",PrimitiveType.Cube,new Vector3(0,.01f,0),new Vector3(.12f,.05f,8),Color.white,false);
            }
            else
            {
                for(int n=0;n<6;n++)
                {
                    float x=-11+n*4.4f;
                    Primitive("Back shelf",PrimitiveType.Cube,new Vector3(x,.7f,8.5f),new Vector3(2.6f,1.4f,.55f),new Color(.54f,.62f,.57f),false);
                    Primitive("Shelf books",PrimitiveType.Cube,new Vector3(x,1.5f,8.5f),new Vector3(1.7f,.2f,.4f),Gold,false);
                }
                if(displayedLocation=="classroom")
                    for(int n=0;n<6;n++)Primitive("Student desk",PrimitiveType.Cube,new Vector3(-8+(n%3)*8,.4f,-3+(n/3)*4),new Vector3(2.8f,.8f,1.2f),new Color(.57f,.65f,.62f),false);
                if(displayedLocation=="faculty"||displayedLocation=="cafe")
                    Primitive("Counter",PrimitiveType.Cube,new Vector3(0,.5f,6.8f),new Vector3(9,1,1.2f),new Color(.55f,.61f,.52f),false);
            }
            foreach(var p in Content.Places.Where(p=>p.location==displayedLocation))
            {
                GameObject go;
                if(p.kind=="npc")
                {
                    go=Primitive(p.id,PrimitiveType.Capsule,new Vector3(p.x,.95f,p.z),new Vector3(.9f,.95f,.9f),new Color(.48f,.59f,.61f),false);
                    Primitive(p.id+" badge",PrimitiveType.Cube,new Vector3(p.x,1.1f,p.z-.43f),new Vector3(.22f,.28f,.05f),Gold,false);
                }
                else if(p.kind=="pickup")go=Primitive(p.id,p.id=="apple"?PrimitiveType.Sphere:PrimitiveType.Cube,new Vector3(p.x,.35f,p.z),p.id=="apple"?Vector3.one*.5f:new Vector3(.5f,.14f,.7f),Gold,false);
                else if(p.kind=="football")go=Primitive(p.id,PrimitiveType.Sphere,new Vector3(p.x,.35f,p.z),Vector3.one*.7f,Color.white,false);
                else if(p.kind=="cinema"||p.kind=="vending")go=Primitive(p.id,PrimitiveType.Cube,new Vector3(p.x,1.1f,p.z+.5f),p.kind=="cinema"?new Vector3(3,1.8f,.18f):new Vector3(1.5f,2.2f,1),new Color(.30f,.44f,.48f),false);
                else go=Primitive(p.id,PrimitiveType.Cube,new Vector3(p.x,.4f,p.z),new Vector3(2,.8f,1.3f),new Color(.57f,.65f,.62f),false);
                objects[p.id]=go;
                if(p.kind=="pickup")go.SetActive(!Model.State.collected.Contains(p.id));
            }
        }
        void Travel(string id)
        {
            if(Do("Travel",id)){Modal="";courseMode="";route.Clear();}
        }
        bool Walkable(float x,float z)
        {
            if(x< -15f||x>15f||z< -9f||z>9f)return false;
            return !walls.Any(r=>x>r.xMin-.43f&&x<r.xMax+.43f&&z>r.yMin-.43f&&z<r.yMax+.43f);
        }
        public bool WalkTo(Vector3 goal)
        {
            route.Clear();
            if(!Walkable(goal.x,goal.z)){Notice="Выбери свободный участок пола или проход.";return false;}
            const int width=77,height=53;
            Func<Vector3,int> index=v=>Mathf.Clamp(Mathf.RoundToInt((v.z+13)*2),0,height-1)*width+Mathf.Clamp(Mathf.RoundToInt((v.x+19)*2),0,width-1);
            Func<int,Vector3> point=i=>new Vector3(i%width*.5f-19,0,i/width*.5f-13);
            int start=index(actor.position),end=index(goal);
            var previous=new int[width*height];for(int i=0;i<previous.Length;i++)previous[i]=-1;
            var queue=new Queue<int>();queue.Enqueue(start);previous[start]=start;
            while(queue.Count>0&&previous[end]<0)
            {
                int current=queue.Dequeue();int cx=current%width,cz=current/width;
                foreach(var d in new[]{new Vector2Int(1,0),new Vector2Int(-1,0),new Vector2Int(0,1),new Vector2Int(0,-1)})
                {
                    int nx=cx+d.x,nz=cz+d.y;if(nx<0||nx>=width||nz<0||nz>=height)continue;
                    int next=nz*width+nx;var p=point(next);
                    if(previous[next]>=0||!Walkable(p.x,p.z))continue;
                    previous[next]=current;queue.Enqueue(next);
                }
            }
            if(previous[end]<0){Notice="Не найден проход к этой точке.";return false;}
            var path=new List<Vector3>();for(int i=end;i!=start;i=previous[i])path.Add(point(i));path.Reverse();
            foreach(var p in path)route.Enqueue(p);return true;
        }
        void GoTo(string id)
        {
            var place=Content.Place(id);if(place==null)return;Close();
            if(place.location!=Model.State.location){Travel(place.location);if(Model.State.location!=place.location)return;}
            WalkTo(new Vector3(place.x,0,place.z-1.6f));
        }
        void UpdateCameraRect()
        {
            scale=Mathf.Min(Screen.width/1440f,Screen.height/900f);ox=(Screen.width-1440*scale)/2;oy=(Screen.height-900*scale)/2;
            view.rect=new Rect((ox+12*scale)/Screen.width,(Screen.height-oy-741*scale)/Screen.height,1030*scale/Screen.width,635*scale/Screen.height);
        }
        void Styles()
        {
            if(text!=null)return;
            font=Font.CreateDynamicFontFromOSFont(new[]{"Arial","Segoe UI"},16);
            text=new GUIStyle(GUI.skin.label){font=font,fontSize=16,wordWrap=true,normal={textColor=Ink}};
            small=new GUIStyle(text){fontSize=13};
            muted=new GUIStyle(small){normal={textColor=new Color(.38f,.46f,.41f)}};
            title=new GUIStyle(text){fontSize=30,fontStyle=FontStyle.Bold};
            heading=new GUIStyle(text){fontSize=20,fontStyle=FontStyle.Bold};
            center=new GUIStyle(text){alignment=TextAnchor.MiddleCenter};
            button=new GUIStyle(GUI.skin.button){font=font,fontSize=15,wordWrap=true,padding=new RectOffset(10,10,6,6),border=new RectOffset(0,0,0,0)};
            foreach(var state in new[]{button.normal,button.hover,button.active,button.focused}){state.background=Texture2D.whiteTexture;state.textColor=Ink;}
        }
        void Box(Rect r,Color color){var old=GUI.color;GUI.color=color;GUI.DrawTexture(r,Texture2D.whiteTexture);GUI.color=old;}
        void Label(Rect r,string value,GUIStyle style=null){GUI.Label(r,value,style??text);}
        bool Btn(Rect r,string value,Action action,bool enabled=true,bool primary=false)
        {
            bool old=GUI.enabled;Color background=GUI.backgroundColor;GUI.enabled=old&&enabled;GUI.backgroundColor=primary?new Color(.50f,.74f,.60f):new Color(.86f,.91f,.83f);
            bool clicked=GUI.Button(r,value,button);GUI.enabled=old;GUI.backgroundColor=background;
            if(clicked)action();return clicked;
        }
        void Resource(float y,string label,int value)
        {
            Label(new Rect(1080,y,220,25),label,small);Label(new Rect(1320,y,85,25),value+" / 100",small);
            Box(new Rect(1080,y+27,320,7),new Color(.80f,.84f,.78f));
            Box(new Rect(1080,y+27,3.2f*value,7),value<25?new Color(.70f,.38f,.27f):Green);
        }
        void OnGUI()
        {
            if(Model==null||view==null)return;Styles();UpdateCameraRect();
            if(Event.current.type==EventType.Repaint)uiFrames++;
            var viewport=view.pixelRect;float top=Screen.height-viewport.yMax;
            Box(new Rect(0,0,Screen.width,top),Ink);
            Box(new Rect(0,Screen.height-viewport.y,Screen.width,viewport.y),Ink);
            Box(new Rect(0,top,viewport.x,viewport.height),Ink);
            Box(new Rect(viewport.xMax,top,Screen.width-viewport.xMax,viewport.height),Ink);
            GUI.matrix=Matrix4x4.TRS(new Vector3(ox,oy,0),Quaternion.identity,Vector3.one*scale);
            GUI.enabled=Modal=="";DrawHud();GUI.enabled=true;
            if(Modal!="")DrawModal();
            GUI.matrix=Matrix4x4.identity;
        }
        void DrawHud()
        {
            var s=Model.State;
            Box(new Rect(0,0,1440,88),Ink);Box(new Rect(0,86,1440,4),Gold);
            var white=new GUIStyle(title){normal={textColor=Paper}};
            Label(new Rect(24,16,365,45),"МФТИ / неделя",white);
            Label(new Rect(25,60,370,23),"RPG GREYBOX · WINDOWS · "+Content.Version,new GUIStyle(small){normal={textColor=Color.white}});
            Label(new Rect(400,18,240,30),Content.Days[Model.Day],new GUIStyle(heading){normal={textColor=Paper}});
            Label(new Rect(400,50,240,28),Content.Time(s.minute)+"  ·  день "+(Model.Day+1)+"/7",new GUIStyle(text){normal={textColor=Gold}});
            Btn(new Rect(650,23,138,42),"Неделя [N]",()=>Open("week"),started);
            Btn(new Rect(796,23,138,42),"Предметы [J]",()=>{courseMode="";Open("courses");},started);
            Btn(new Rect(942,23,138,42),"Навыки [K] "+s.skillPoints,()=>Open("skills"),started);
            Btn(new Rect(1088,23,138,42),"Рюкзак [I]",()=>Open("inventory"),started);
            Btn(new Rect(1234,23,94,42),"Правила",()=>Open("help"),started);
            Btn(new Rect(1336,23,82,42),"Меню",()=>Open("pause"),started);
            Box(new Rect(1056,105,365,773),Paper);
            Label(new Rect(1080,121,320,30),"ПЕРВОКУРСНИК",heading);
            Label(new Rect(1080,154,320,25),"Уровень "+s.level+" · опыт "+s.xp+" · очки "+s.skillPoints,small);
            Resource(187,"Здоровье",s.health);Resource(229,"Энергия",s.energy);Resource(271,"Концентрация",s.focus);Resource(313,"Настроение",s.morale);
            Label(new Rect(1080,356,320,26),"Продуктивность: "+Model.Productivity+"%",heading);
            Label(new Rect(1080,386,320,34),Model.Productivity==100?"Показатели выше 35: обычный темп.":Model.Productivity==75?"Подготовка дольше; пара даёт меньше знаний.":"Критическое состояние: подготовка вдвое дольше.",small);
            Box(new Rect(28,114,995,49),Paper);
            Label(new Rect(42,123,565,30),Content.Location(s.location).name+" · отдельная локация",heading);
            Btn(new Rect(620,120,190,37),"Задания [Q] · "+s.quests.Count(p=>!p.claimed),()=>Open("quests"),started);
            Btn(new Rect(823,120,190,37),"Карта кампуса [M]",()=>Open("map"),started);
            Label(new Rect(1080,426,320,28),"Бюджет: "+s.money+" ₽   ·   Рюкзак: "+Model.InventoryCount+"/8",small);
            if(demoMode)DrawDemoGuide();else
            {
            var next=Model.NextLesson();
            Label(new Rect(1080,465,320,27),"БЛИЖАЙШАЯ ПАРА",heading);
            Label(new Rect(1080,500,320,55),next==null?"Пар больше нет. Проверь сроки защит.":Content.Course(next.course).name+"\n"+Content.Date(next.Start)+"–"+Content.Time(next.End),text);
            if(next!=null)Btn(new Rect(1080,559,320,33),"Подойти к аудитории",()=>GoTo("lecturer"),started&&s.phase=="playing");
            Label(new Rect(1080,608,320,28),"ПРЕДМЕТЫ / ДЕДЛАЙНЫ",heading);
            for(int i=0;i<3;i++)
            {
                var c=Content.Courses[i];var p=Model.Progress(c.id);float y=646+i*48;
                Label(new Rect(1080,y,320,25),c.name+" · "+Status(p.status),small);
                Label(new Rect(1080,y+24,320,24),Content.Date(c.Deadline)+"  |  пары "+Model.Attendance(c.id)+"/2 · ДЗ "+p.homework+"/2",muted);
            }
            }
            Btn(new Rect(1080,796,154,36),"Сохранить [F5]",()=>Save(true),started);
            Btn(new Rect(1244,796,156,36),"Загрузить [F9]",Load,HasActiveSave);
            Label(new Rect(1080,840,320,24),saveNotice,muted);
            DrawWorldLabels();
            Box(new Rect(18,754,1025,124),Paper);
            var near=Model.Nearest();
            Label(new Rect(36,767,705,30),near==null?"Клик по земле или WASD — перемещение":near.name,heading);
            Btn(new Rect(778,767,245,40),"Взаимодействовать [E]",Interact,started&&s.phase=="playing"&&near!=null,true);
            Label(new Rect(36,808,980,42),Notice,small);
            Label(new Rect(36,855,980,20),"WASD / стрелки / клик — идти   ·   E — действие   ·   N — неделя   ·   J — предметы   ·   K — навыки   ·   I — рюкзак   ·   Q — задания",muted);
        }
        void WorldText(Vector3 world,string value,bool selected=false)
        {
            var point=view.WorldToScreenPoint(world);if(point.z<0)return;
            float x=(point.x-ox)/scale,y=(Screen.height-point.y-oy)/scale;
            float width=Mathf.Clamp(small.CalcSize(new GUIContent(value)).x+20,60,220);
            var r=new Rect(x-width/2,y-10,width,25);
            Box(r,selected?new Color(.92f,.85f,.63f,.95f):new Color(.94f,.96f,.89f,.85f));
            Label(r,value,new GUIStyle(small){alignment=TextAnchor.MiddleCenter,fontStyle=selected?FontStyle.Bold:FontStyle.Normal});
        }
        void DrawWorldLabels()
        {
            var near=Model.Nearest();
            foreach(var p in Content.Places.Where(p=>p.location==Model.State.location))
            {
                if(p.kind=="pickup"&&Model.State.collected.Contains(p.id))continue;
                string label=p.name.Split('·')[0].Trim();
                var quest=Content.QuestForNpc(p.id);
                if(quest!=null)
                {
                    var progress=Model.QuestProgress(quest.id);
                    if(Model.QuestReady(quest.id))label="! "+label+" · сдать";
                    else if(Model.QuestAvailable(quest.id))label="? "+label+" · задание";
                    else if(progress!=null&&!progress.claimed)label=label+" · задание";
                }
                WorldText(new Vector3(p.x,2.1f,p.z),label,near!=null&&near.id==p.id);
            }
        }
        string Status(string value){return value=="passed"?"ЗАЧТЕНО":value=="debt"?"ДОЛГ":"в процессе";}
        string ModalTitle()
        {
            switch(Modal){
                case "intro":return "Семь дней на Физтехе";
                case "map":return "Карта кампуса";
                case "week":return "Расписание на неделю";
                case "courses":return courseMode=="Group"?"Совместная подготовка":"Предметы, задания и дедлайны";
                case "skills":return "Дерево прокачки";
                case "inventory":return "Рюкзак";
                case "quests":return "Задания от NPC";
                case "quest":return Content.Quest(selectedQuest)?.title??"Задание";
                case "interaction":return Content.Place(SelectedPlace).name;
                case "dialogue":return Content.Place(Model.State.dialogueNpc)?.name??"Разговор";
                case "result":return Model.State.phase=="won"?"Неделя закрыта!":"Итог учебной недели";
                case "restart":return "Начать новую неделю?";
                case "help":return "Как устроена учебная неделя";
                default:return "Меню";
            }
        }
        void DrawModal()
        {
            Box(new Rect(0,0,1440,900),new Color(.05f,.12f,.13f,.72f));
            var area=new Rect(132,106,1176,670);Box(area,Paper);Box(new Rect(132,106,1176,5),Gold);
            Label(new Rect(162,128,1000,45),ModalTitle(),title);
            if(Modal!="intro"&&Modal!="result")Btn(new Rect(1220,125,58,40),"×",Close);
            switch(Modal)
            {
                case "intro":DrawIntro();break;
                case "map":DrawMap();break;
                case "week":DrawWeek();break;
                case "courses":DrawCourses();break;
                case "skills":DrawSkills();break;
                case "inventory":DrawInventory();break;
                case "quests":DrawQuests();break;
                case "quest":DrawQuestOffer();break;
                case "interaction":DrawInteraction();break;
                case "dialogue":DrawDialogue();break;
                case "result":DrawResult();break;
                case "help":DrawHelp();break;
                case "restart":
                    Label(new Rect(175,211,1080,90),"Автосохранение текущей недели будет заменено. Начать с понедельника?",heading);
                    Btn(new Rect(175,330,450,55),"Начать новую неделю",NewWeek,true,true);
                    Btn(new Rect(650,330,450,55),"Вернуться",()=>Modal=started?(Model.State.phase=="playing"?"pause":"result"):"intro");break;
                default:DrawPause();break;
            }
            Label(new Rect(162,727,1114,35),demoMode?"ДЕМО · "+DemoHints[DemoStep]:Notice,muted);
        }
        void DrawIntro()
        {
            Label(new Rect(175,202,1090,235),
                "Ты первокурсник. Закрой матанализ в среду, разработку на C++ в пятницу и программирование в воскресенье.\n\nДля каждого предмета нужны минимум 2 посещения и 2 домашних задания. Это допуск, но не гарантия балла: нужны знания и навыки. Затем — защита в свой день с 09:00 до 18:00. Ответ занимает час.\n\nУчёба тратит силы. Сон, разговоры, футбол и кино помогают восстановиться. Получай опыт, открывай связанные навыки и планируй неделю по расписанию.",text);
            Label(new Rect(175,440,1090,82),"WASD / стрелки или клик по земле — идти. E — взаимодействие. M — карта локаций, N — расписание, J — предметы, K — дерево навыков, I — рюкзак, Q — задания от NPC. Чтение, ходьба и переходы не тратят игровое время.",text);
            Btn(new Rect(175,545,1070,54),"Короткое демо · подготовка и зачёт · отдельное сохранение",StartDemo,true,true);
            Btn(new Rect(175,617,500,54),"Начать новую неделю",()=>{if(SaveData.HasSave)Open("restart");else NewWeek();},true,true);
            Btn(new Rect(699,617,500,54),"Продолжить сохранение",Load,SaveData.HasSave);
            Btn(new Rect(1144,682,100,35),"Выход",()=>Application.Quit());
            Label(new Rect(175,688,950,27),"Автосейв хранится на этом компьютере. Игра работает без браузера и подключения к сети.",muted);
        }
        void DrawMap()
        {
            Label(new Rect(175,190,1070,35),"Каждая локация — отдельный экран. Переход не тратит время; занятия тратят.",text);
            for(int i=0;i<Content.Locations.Length;i++)
            {
                var place=Content.Locations[i];float x=175+(i%3)*363,y=250+(i/3)*210;
                bool here=Model.State.location==place.id;
                Box(new Rect(x,y,344,188),here?new Color(.78f,.87f,.75f):new Color(.89f,.92f,.85f));
                Label(new Rect(x+14,y+12,316,30),place.name,heading);
                Label(new Rect(x+14,y+53,316,76),place.description,small);
                Btn(new Rect(x+14,y+137,316,36),here?"Ты здесь":"Перейти",()=>Travel(place.id),!here,true);
            }
        }
        void DrawWeek()
        {
            Label(new Rect(170,186,1095,37),"Пары — 90 минут. Приходи не раньше чем за 15 минут; после 15 минут опоздания посещение не засчитывается.",small);
            for(int d=0;d<7;d++)
            {
                float x=168+d*159;Box(new Rect(x,235,150,423),d==Model.Day?new Color(.85f,.91f,.82f):new Color(.90f,.93f,.87f));
                Label(new Rect(x+10,248,130,30),Content.ShortDays[d]+(d==Model.Day?" · сегодня":""),heading);
                float y=294;
                foreach(var l in Content.Lessons.Where(l=>l.day==d))
                {
                    string state=Model.State.attended.Contains(l.id)?"✓ Посещено":Model.State.missed.Contains(l.id)?"Пропущено":"По плану";
                    Label(new Rect(x+9,y,132,90),Content.Time(l.Start)+"–"+Content.Time(l.End)+"\n"+Content.Course(l.course).name+"\n"+state,small);y+=95;
                }
                if(!Content.Lessons.Any(l=>l.day==d))Label(new Rect(x+9,y,132,50),"Пар нет",muted);
                var due=Content.Courses.FirstOrDefault(c=>c.day==d);
                if(due!=null){Box(new Rect(x+6,572,138,78),new Color(.89f,.82f,.64f));Label(new Rect(x+12,578,125,73),"ЗАЩИТА 09–18\n"+due.name+"\nНачать до 17:00",small);}
            }
            Btn(new Rect(170,677,330,36),"Подойти к аудитории",()=>GoTo("lecturer"));
            Label(new Rect(530,679,720,30),"Пропуски и просрочки обновляются при занятиях, ожидании и сне.",muted);
        }
        void DrawCourses()
        {
            for(int i=0;i<3;i++)
            {
                var c=Content.Courses[i];var p=Model.Progress(c.id);var preview=Model.Preview(c.id);
                float x=171+i*372;Box(new Rect(x,203,350,499),new Color(.90f,.93f,.87f));
                Label(new Rect(x+17,221,320,33),c.name,heading);
                Label(new Rect(x+17,263,320,60),c.task,small);
                Label(new Rect(x+17,322,320,100),"Защита: "+Content.ShortDays[c.day]+" 09:00–18:00\nПосещения: "+Model.Attendance(c.id)+" / 2\nДомашние работы: "+p.homework+" / 2\nЗнания: "+p.knowledge+" / 12",text);
                Label(new Rect(x+17,430,320,65),Status(p.status)+(p.status=="passed"?"\nРезультат сохранён":"\nБалл: "+preview.score+" / "+c.threshold),heading);
                if(courseMode=="Group")
                    Btn(new Rect(x+17,518,316,68),"Ботать вместе · "+Model.PreparationMinutes(60)+" мин\n+1 ДЗ, +"+(Model.Has("group")?2:1)+" знания и настроение",()=>Do("Group",c.id),p.status=="pending"&&Model.Near("lev")&&Model.State.groupDay!=Model.Day,true);
                else
                {
                    bool here=Model.Near("desk")||Model.Near("asya");
                    Btn(new Rect(x+17,510,316,46),"ДЗ · "+Model.PreparationMinutes(60)+" мин · +"+(Model.Has("practice")?2:1)+" зн.",()=>Do("Homework",c.id),here&&p.status=="pending");
                    Btn(new Rect(x+17,564,316,46),"Разобрать · "+Model.PreparationMinutes(45)+" мин · +"+(Model.Has("notes")?3:2)+" зн.",()=>Do("Study",c.id),here&&p.status=="pending");
                    Btn(new Rect(x+17,618,316,46),"Защитить · 60 мин",()=>Do("Exam",c.id),Model.Near("professor")&&preview.admission&&preview.window,preview.Passes(c.threshold));
                }
            }
            if(courseMode=="")Label(new Rect(180,706,1050,22),"Допуск: здоровье, энергия, настроение ≥20; концентрация ≥30. Продуктивность меняет длительность подготовки.",muted);
        }
        void DrawSkills()
        {
            Label(new Rect(175,185,1080,35),"Очки: "+Model.State.skillPoints+"   ·   Новый уровень каждые 40 опыта (до 8-го). Навыки открываются сверху вниз.",text);
            var branches=new[]{"Учёба","Общение","Восстановление"};
            for(int b=0;b<3;b++)
            {
                float x=172+b*371;Label(new Rect(x+8,236,340,30),branches[b],heading);
                foreach(var skill in Content.Skills.Where(v=>v.branch==branches[b]))
                {
                    float y=282+skill.tier*135;bool owned=Model.Has(skill.id);
                    Box(new Rect(x,y,348,118),owned?new Color(.76f,.87f,.74f):new Color(.88f,.92f,.85f));
                    Label(new Rect(x+12,y+9,324,26),skill.name+(owned?" · изучено":""),text);
                    Label(new Rect(x+12,y+37,324,42),skill.description,small);
                    bool can=!owned&&(skill.parent==""||Model.Has(skill.parent))&&Model.State.skillPoints>=skill.cost;
                    Btn(new Rect(x+12,y+82,324,29),owned?"✓ Открыто":"Изучить · "+skill.cost+" очк.",()=>Do("Learn",skill.id),can,true);
                    if(skill.tier<2)Label(new Rect(x+145,y+116,58,22),"↓",center);
                }
            }
        }
        void DrawInventory()
        {
            var s=Model.State;float y=267;
            Label(new Rect(175,207,1090,30),"Место: "+Model.InventoryCount+" / 8. Здесь только предметы, которые есть у тебя.",text);
            if(Model.InventoryCount==0)
            {
                Label(new Rect(175,285,1070,80),"Рюкзак пуст. Подбери яблоко и конспект в общаге или купи еду в буфете / автомате.",heading);
            }
            foreach(string item in Model.InventoryItems)
            {
                if(item=="apple")
                {
                    Label(new Rect(175,y,730,60),"Яблоко × "+s.apple+"\n+25 энергии, +5 здоровья. Расходуется.",text);
                    Btn(new Rect(944,y,300,50),"Съесть яблоко",()=>Do("UseApple"),true,true);y+=100;
                }
                else if(item=="coffee")
                {
                    Label(new Rect(175,y,730,60),"Кофе × "+s.coffee+"\n+25 концентрации, −5 настроения. Расходуется.",text);
                    Btn(new Rect(944,y,300,50),"Выпить кофе",()=>Do("UseCoffee"),true,true);y+=100;
                }
                else
                {
                    Label(new Rect(175,y,1000,60),"Конспект × "+s.notes+"\n+1 знание по выбранному предмету. После чтения расходуется.",text);
                    for(int i=0;i<3;i++){var c=Content.Courses[i];Btn(new Rect(175+i*360,y+70,340,53),"Прочитать: "+c.name,()=>Do("UseNotes",c.id),Model.Progress(c.id).status=="pending");}
                }
            }
            Btn(new Rect(175,650,360,45),"Перейти к буфету",()=>GoTo("vendor"));
        }
        void ActionRow(int row,string label,string detail,Action action,bool enabled=true,bool primary=false)
        {
            float y=260+row*88;Btn(new Rect(175,y,460,66),label,action,enabled,primary);
            Label(new Rect(665,y+3,570,70),detail,small);
        }
        void DrawInteraction()
        {
            var id=SelectedPlace;bool canTalk=Content.Dialogue(id+".root")!=null;
            Label(new Rect(175,190,1080,50),"Выбери действие. Цена показана заранее; ходьба и чтение времени не требуют.",muted);
            int row=0;
            if(canTalk)ActionRow(row++,Content.QuestForNpc(id)!=null?"Поговорить · задание":"Поговорить","Разветвлённый разговор с выбором реплик. Первый полезный совет занимает 10 минут и даёт опыт.",()=>{if(Do("Talk",id))Open("dialogue");});
            if(id=="asya"||id=="desk")ActionRow(row++,"Выбрать предмет для подготовки","ДЗ: "+Model.PreparationMinutes(60)+" мин, −16 энергии, −10 концентрации, −8 настроения. Материал: "+Model.PreparationMinutes(45)+" мин, −14 / −12 / −6. Время учитывает продуктивность "+Model.Productivity+"%.",()=>{courseMode="";Open("courses");},true,true);
            if(id=="lecturer")
            {
                var next=Model.NextLesson();
                if(next!=null)
                {
                    bool now=Model.State.minute>=next.Start-15&&Model.State.minute<=next.Start+15;
                    ActionRow(row++,"Посетить: "+Content.Course(next.course).name,Content.Date(next.Start)+"–"+Content.Time(next.End)+". +"+Math.Max(1,2*Model.Productivity/100)+" знания, +"+(20*Model.Productivity/100)+" опыта; −12 энергии, −10 концентрации, −6 настроения.",()=>Do("Attend",next.id),now,true);
                    int wait=next.Start-Model.State.minute;
                    ActionRow(row++,"Дождаться начала пары",wait>0?"До "+Content.Date(next.Start)+": "+wait+" мин. Пропущенные сроки будут учтены.":"Пара уже доступна для посещения.",()=>Do("Wait","",wait),wait>0&&wait<=1440);
                }
                else Label(new Rect(180,356,1040,80),"Будущих пар больше нет. Проверь предметы и окна защиты.",heading);
            }
            if(id=="professor")ActionRow(row++,"Посмотреть предметы и сдать защиту","Два посещения, две домашние работы; здоровье, энергия, настроение ≥20; концентрация ≥30. Балл: 2×знания + ДЗ + целая часть концентрации/25 + навыки. Попытка: 60 мин, −10 энергии и концентрации; неудача −15 настроения.",()=>{courseMode="";Open("courses");},true,true);
            if(id=="lev")
            {
                ActionRow(row++,"Совместная подготовка","Раз в день. "+Model.PreparationMinutes(60)+" мин, +1 ДЗ, знания и +15 опыта; −10 энергии, −8 концентрации, +12 настроения.",()=>{courseMode="Group";Open("courses");},Model.State.groupDay!=Model.Day,true);
                ActionRow(row++,"Просто пообщаться","40 мин; −3 энергии, +25 настроения. Навык поддержки даёт ещё +15.",()=>Do("Chat"));
            }
            if(id=="bed")
            {
                ActionRow(row++,"Отдохнуть час","60 мин; +8 здоровья, +25 энергии, +20 концентрации, +5 настроения. Навык режима добавляет +15 энергии.",()=>Do("Rest"),true,true);
                ActionRow(row++,Model.Day<6?"Спать до следующего дня":"Закончить неделю",Model.Day<6?"До завтра 08:00. +25 здоровья, +70 энергии, +65 концентрации, +12 настроения. Пропущенные пары и дедлайны будут учтены.":"Подвести итог в воскресенье в 22:00. Незакрытые предметы станут долгами.",()=>Do("Sleep"));
            }
            if(id=="vendor"||id=="vending")
            {
                ActionRow(row++,"Купить яблоко · 25 ₽","10 мин. В рюкзаке появится яблоко: +25 энергии и +5 здоровья при использовании.",()=>Do("Buy","apple"),Model.State.money>=25);
                ActionRow(row++,"Купить кофе · 40 ₽","10 мин. При использовании +25 концентрации и −5 настроения.",()=>Do("Buy","coffee"),Model.State.money>=40);
            }
            if(new[]{"danya","liza","sonya","sasha","timur","misha","vera"}.Contains(id))
                ActionRow(row++,"Пообщаться","40 мин; −3 энергии, +25 настроения. Можно передохнуть от задач.",()=>Do("Chat",id));
            if(id=="boardgames")ActionRow(row++,"Играть в настолку","45 мин; −5 энергии, +12 концентрации, +20 настроения, +5 опыта.",()=>Do("BoardGames"),true,true);
            if(id=="console")ActionRow(row++,"Играть на приставке","60 мин; −8 энергии, −8 концентрации, +30 настроения, +5 опыта.",()=>Do("Console"),true,true);
            if(id=="football")ActionRow(row++,"Играть в футбол","90 мин; −18 энергии, +20 концентрации, +30 настроения, +10 опыта. Навыки восстановления улучшают эффект.",()=>Do("Football"),true,true);
            if(id=="cinema")ActionRow(row++,"Посмотреть фильм","120 мин; +10 энергии, +10 концентрации, +25 настроения, +5 опыта. Навык антистресса усиливает восстановление.",()=>Do("Film"),true,true);
            ActionRow(row,"Вернуться в локацию","E снова откроет взаимодействие рядом с объектом.",Close);
        }
        void DrawDialogue()
        {
            var node=Content.Dialogue(Model.State.dialogueNode);
            if(node==null){Modal="interaction";return;}
            Box(new Rect(175,205,1070,190),new Color(.88f,.92f,.85f));
            Label(new Rect(196,225,1025,155),node.text,new GUIStyle(text){fontSize=20});
            for(int i=0;i<node.replies.Length;i++)
            {
                int choice=i;var reply=node.replies[i];
                Btn(new Rect(175,400+i*58,1070,50),reply.text,()=>{Do("Reply","",choice);if(Model.State.phase=="playing"&&Model.State.dialogueNode=="")Modal="interaction";},true,i==0);
            }
            var quest=Content.QuestForNpc(node.npc);
            if(quest!=null&&node.id==quest.npc+".root")
            {
                var p=Model.QuestProgress(quest.id);
                string prompt=p==null?"Есть какое-нибудь поручение?":p.claimed?"О выполненном задании":Model.QuestReady(quest.id)?"Я выполнил задание. Забрать награду.":"Как продвигается моё задание?";
                Btn(new Rect(175,400+node.replies.Length*58,1070,50),prompt,()=>{selectedQuest=quest.id;Open("quest");},true,true);
            }
        }
        string QuestStatus(SideQuest q)
        {
            var p=Model.QuestProgress(q.id);
            return p==null?(Model.QuestAvailable(q.id)?"Ещё не принято":"Недоступно: нет открытых предметов"):p.claimed?"ВЫПОЛНЕНО":Model.QuestReady(q.id)?"ЦЕЛИ ВЫПОЛНЕНЫ · вернись к заказчику":"В процессе";
        }
        string QuestObjectives(SideQuest q)
        {
            var p=Model.QuestProgress(q.id);
            var lines=q.goals.Select((goal,i)=>goal.label+" · "+(p==null?0:p.counts[i])+"/"+goal.count).ToList();
            if(q.apples>0)lines.Add("Передать яблоко из рюкзака · "+(p!=null&&p.claimed?q.apples:Math.Min(Model.State.apple,q.apples))+"/"+q.apples);
            return string.Join("\n",lines);
        }
        void DrawQuestOffer()
        {
            var q=Content.Quest(selectedQuest);
            if(q==null||Model.State.dialogueNpc!=q.npc){Open("dialogue");return;}
            var p=Model.QuestProgress(q.id);
            Box(new Rect(175,205,1070,160),new Color(.88f,.92f,.85f));
            Label(new Rect(196,225,1025,125),p!=null&&p.claimed?q.thanks:q.description,new GUIStyle(text){fontSize=20});
            Label(new Rect(175,383,1070,35),QuestStatus(q),heading);
            Label(new Rect(175,430,1070,84),QuestObjectives(q),text);
            Label(new Rect(175,529,1070,35),"Награда: "+q.xp+" опыта и "+q.money+" ₽ · один раз за неделю.",heading);
            Label(new Rect(175,575,1070,45),q.apples>0?"Яблоко передаётся только при сдаче. Если съесть его раньше, понадобится другое.":"Засчитываются только успешные действия после получения задания. Вернись к NPC за наградой.",small);
            string label=p==null?"Взять задание":p.claimed?"Награда получена":Model.QuestReady(q.id)?"Сдать задание и получить награду":"Цели ещё не выполнены";
            Btn(new Rect(175,638,510,54),label,()=>Do(p==null?"AcceptQuest":"ClaimQuest",q.id),
                p==null?Model.QuestAvailable(q.id):Model.QuestReady(q.id),true);
            Btn(new Rect(705,638,540,54),"Вернуться к разговору",()=>Open("dialogue"));
        }
        void DrawQuests()
        {
            var quests=Model.State.quests.OrderBy(p=>p.claimed).ThenBy(p=>p.acceptedMinute).ToArray();
            Label(new Rect(175,190,1070,42),"Задания необязательны. Награду выдаёт заказчик после выполнения целей. ? — есть поручение; ! — можно сдать.",small);
            if(quests.Length==0)
            {
                Label(new Rect(175,275,1070,90),"Пока заданий нет. Поговори с Асей в боталке, Лизой или Соней в общаге, Сашей на футбольной площадке.",heading);
                Btn(new Rect(175,407,460,54),"Открыть карту кампуса",()=>Open("map"));return;
            }
            scroll=GUI.BeginScrollView(new Rect(175,242,1090,460),scroll,new Rect(0,0,1060,quests.Length*190));
            for(int i=0;i<quests.Length;i++)
            {
                var p=quests[i];var q=Content.Quest(p.id);float y=i*190;
                Box(new Rect(0,y,1040,178),new Color(.90f,.93f,.87f));
                Label(new Rect(16,y+10,740,30),q.title,heading);
                Label(new Rect(16,y+46,740,25),Content.Place(q.npc).name+" · "+Content.Location(Content.Place(q.npc).location).name,small);
                Label(new Rect(16,y+73,740,24),QuestStatus(q),small);
                Label(new Rect(16,y+99,730,48),QuestObjectives(q),small);
                Label(new Rect(16,y+147,740,24),(p.claimed?"Получено: ":"Награда: ")+q.xp+" опыта, "+q.money+" ₽",small);
                Btn(new Rect(784,y+54,238,54),"К заказчику",()=>GoTo(q.npc),!p.claimed);
            }
            GUI.EndScrollView();
        }
        void DrawPause()
        {
            ActionRow(0,"Продолжить","Вернуться к текущей неделе.",Close,true,true);
            ActionRow(1,"Сохранить",demoMode?"Отдельный прогресс короткого демо.":"Файл: "+SaveData.PathName,()=>Save(true));
            ActionRow(2,"Загрузить сохранение","Восстановить позицию, посещения, диалоги, навыки, предметы и сроки.",Load,HasActiveSave);
            ActionRow(3,"Новая неделя","Откроется подтверждение замены текущего прогресса.",()=>Open("restart"));
            ActionRow(4,"Главное меню","Прогресс сохранится. Здесь можно начать короткое демо.",MainMenu);
        }
        void DrawResult()
        {
            Label(new Rect(175,205,1070,80),Model.State.result,heading);
            for(int i=0;i<3;i++)
            {
                var c=Content.Courses[i];var p=Model.Progress(c.id);
                Label(new Rect(175,320+i*65,1070,53),c.name+" — "+Status(p.status)+"   |   пары: "+Model.Attendance(c.id)+"   |   ДЗ: "+p.homework+"   |   попытки: "+p.attempts,text);
            }
            Label(new Rect(175,535,1070,60),"Какой выбор был самым сложным? На следующей неделе попробуй другую ветку навыков и другой баланс учёбы и досуга.",text);
            Btn(new Rect(175,631,480,55),"Новая неделя",()=>Open("restart"),true,true);
            Btn(new Rect(690,631,480,55),"Выйти",()=>Application.Quit());
        }
        void DrawHelp()
        {
            string help="Цель — закрыть три предмета до своих дедлайнов. Математика: среда, разработка на C++: пятница, программирование: воскресенье. Защиты доступны в указанный день с 09:00 до 18:00; на ответ нужен час.\n\nНа каждый предмет нужны минимум два посещения и две домашние работы. Посещение засчитывается только через действие у NPC в аудитории. Допуск: за 15 минут до начала и не позже 15 минут после. Самостоятельная работа не заменяет пары. Одни обязательные пары и ДЗ дают максимум 18 баллов без навыков; пороги зачётов 22 / 24 / 26. Навыки экономят подготовку, но можно пройти и без них за счёт дополнительных занятий.\n\nУчись в боталке и у Аси, раз в день готовься с Лёвой. Читай реплики NPC, открывай ветки навыков за опыт. Кино и футбол — разные способы восстановления. Ноль здоровья, энергии, концентрации или настроения — проигрыш. Минимальный показатель ≤35: продуктивность 75%; ≤15: 50%. Подготовка дольше, пары дают меньше знаний и опыта. При энергии, концентрации или настроении ≤20 каждые 15 мин действия отнимают 1 здоровье (с округлением вверх). Сон и отдых восстанавливают здоровье.\n\nM — карта и переход между отдельными локациями. Клик по земле строит маршрут. WASD / стрелки отменяют маршрут. E — взаимодействие, N — неделя, J — предметы, K — навыки, I — рюкзак, Q — задания от NPC, Esc — закрыть окно. Чтение и ходьба не тратят время.\n\nСон восстанавливает только 12 настроения: общение и досуг эффективнее при учебной усталости. Сон в общежитии переводит к следующему дню. Он учитывает пропущенные пары и просроченные задания. Долг по одному предмету позволяет доиграть неделю, но для победы нужно закрыть все три.\n\nF5 — сохранить; F9 — загрузить. Автосейв после действий, при потере фокуса и каждые восемь секунд. Сейвы v4. Сохранения 0.2–0.4 переносятся автоматически; исходные файлы остаются целыми. Задания, их цели и полученные награды сохраняются. За поручением поговори с Асей, Лизой, Соней или Сашей. Задания необязательны; награда выдаётся один раз у заказчика.";
            scroll=GUI.BeginScrollView(new Rect(175,202,1070,492),scroll,new Rect(0,0,1040,1000));
            Label(new Rect(0,0,1020,990),help,text);GUI.EndScrollView();
        }
    }
}
