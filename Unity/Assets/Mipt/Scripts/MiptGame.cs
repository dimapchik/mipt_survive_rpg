using System;
using System.Collections.Generic;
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
        public GameModel Model {get;private set;}
        public string Modal {get;private set;}="intro";
        public string SelectedPlace {get;private set;}="";
        public string Notice {get;private set;}="Добро пожаловать. Начни учебную неделю или загрузи сохранение.";
        Camera view; CharacterController controller; Transform actor;
        readonly Dictionary<string,GameObject> objects=new Dictionary<string,GameObject>();
        readonly List<Rect> walls=new List<Rect>();
        readonly Queue<Vector3> route=new Queue<Vector3>();
        GUIStyle text,small,title,heading,button,muted,center;
        Font font; Vector2 scroll; string courseMode="",saveNotice="";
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
            Application.targetFrameRate=60;
            Model=new GameModel();Model.Changed+=OnChanged;
            BuildWorld();SyncPlayer();
            if(Environment.GetCommandLineArgs().Contains("--scene-check")){Application.runInBackground=true;Invoke("FinishSceneCheck",3f);}
        }
        void OnChanged()
        {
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
            started=true;Model.Replace(GameState.New());route.Clear();SyncPlayer();Modal="";
            Notice="Первая пара: матанализ, ПН 09:00. N — расписание. Одна стартовая точка навыков уже доступна.";
        }
        void Save(bool announce)
        {
            try {SaveData.Write(Model.State);saveNotice="Автосейв: "+Content.Date(Model.State.minute);if(announce)Notice="Сохранено: "+SaveData.PathName;}
            catch(Exception e) {saveNotice="Ошибка сохранения";Notice="Не удалось сохранить: "+e.Message;}
        }
        void Load()
        {
            try
            {
                var loaded=SaveData.Read();started=true;Model.Replace(loaded);route.Clear();SyncPlayer();
                Modal=loaded.phase!="playing"?"result":loaded.dialogueNode!=""?"dialogue":"";
                Notice="Сохранение загружено: "+Content.Date(loaded.minute)+".";
            }
            catch(Exception e) {Notice="Загрузка не удалась. Текущая неделя не изменена. "+e.Message;}
        }
        void SyncPlayer() {controller.enabled=false;actor.position=new Vector3(Model.State.x,.05f,Model.State.z);controller.enabled=true;}
        void Open(string modal) {route.Clear();Modal=modal;scroll=Vector2.zero;}
        void Close()
        {
            if(Modal=="intro"||Modal=="result")return;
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
            if(started&&Time.unscaledTime-lastSave>8){Save(false);lastSave=Time.unscaledTime;}
            var k=Keyboard.current;if(k==null)return;
            if(k.f5Key.wasPressedThisFrame&&started)Save(true);
            if(k.f9Key.wasPressedThisFrame)Load();
            if(k.escapeKey.wasPressedThisFrame){if(Modal=="")Open("pause");else Close();}
            if(!started||Model.State.phase!="playing")return;
            if(Modal=="")
            {
                if(k.nKey.wasPressedThisFrame)Open("week");
                if(k.jKey.wasPressedThisFrame)Open("courses");
                if(k.kKey.wasPressedThisFrame)Open("skills");
                if(k.iKey.wasPressedThisFrame)Open("inventory");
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
                if(delta.magnitude<.16f){route.Dequeue();delta=Vector3.zero;}else delta.Normalize();
            }
            controller.Move((delta*5f+Vector3.down*2f)*Time.deltaTime);
            var pos=actor.position;pos.x=Mathf.Clamp(pos.x,-18.5f,18.5f);pos.z=Mathf.Clamp(pos.z,-12.5f,12.5f);
            if(pos!=actor.position){controller.enabled=false;actor.position=pos;controller.enabled=true;}
            Model.State.x=actor.position.x;Model.State.z=actor.position.z;
            if(Mouse.current!=null&&Mouse.current.leftButton.wasPressedThisFrame)
            {
                var point=Mouse.current.position.ReadValue();
                if(view.pixelRect.Contains(point))
                {
                    var ray=view.ScreenPointToRay(point);var plane=new Plane(Vector3.up,Vector3.zero);
                    float distance;if(plane.Raycast(ray,out distance))WalkTo(ray.GetPoint(distance));
                }
            }
        }
        void FinishSceneCheck()
        {
            var renderers=FindObjectsByType<Renderer>(FindObjectsSortMode.None);
            bool ok=controller!=null&&view!=null&&uiFrames>0&&renderers.Length>=30&&renderers.All(r=>r.sharedMaterial!=null&&r.sharedMaterial.shader!=null&&r.sharedMaterial.shader.isSupported);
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
            var mat=new Material(GreyboxMaterial);mat.color=color;return mat;
        }
        GameObject Primitive(string name,PrimitiveType type,Vector3 pos,Vector3 size,Color color,bool solid=true)
        {
            var go=GameObject.CreatePrimitive(type);go.name=name;go.transform.position=pos;go.transform.localScale=size;
            go.GetComponent<Renderer>().sharedMaterial=Mat(color);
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
            view.orthographic=true;view.orthographicSize=15;view.transform.position=new Vector3(0,32,-16);view.transform.LookAt(Vector3.zero);
            view.clearFlags=CameraClearFlags.SolidColor;view.backgroundColor=new Color(.73f,.79f,.72f);
            var light=FindAnyObjectByType<Light>();
            if(light==null)light=new GameObject("Main Light").AddComponent<Light>();
            light.type=LightType.Directional;light.transform.rotation=Quaternion.Euler(55,-25,0);light.intensity=1.6f;
            RenderSettings.ambientLight=new Color(.65f,.70f,.64f);
            Primitive("Ground",PrimitiveType.Cube,new Vector3(0,-.18f,0),new Vector3(40,.25f,28),new Color(.71f,.77f,.68f));
            Primitive("Campus path",PrimitiveType.Cube,new Vector3(0,-.02f,0),new Vector3(36,.08f,2),new Color(.63f,.69f,.60f));
            Room(-12,7,10,8,false);Room(0,7,10,8,false);Room(12,7,10,8,false);Room(-12,-7,10,8,true);
            Primitive("Football field",PrimitiveType.Cube,new Vector3(11,-.01f,-5.7f),new Vector3(8,.08f,5.5f),new Color(.55f,.68f,.51f));
            Primitive("Cinema floor",PrimitiveType.Cube,new Vector3(11,0,-10.3f),new Vector3(8,.08f,2.4f),new Color(.69f,.71f,.66f));
            foreach(var p in Content.Places)
            {
                GameObject go;
                if(p.kind=="npc")
                {
                    go=Primitive(p.id,PrimitiveType.Capsule,new Vector3(p.x,.95f,p.z),new Vector3(.9f,.95f,.9f),new Color(.55f,.64f,.60f),false);
                    Primitive(p.id+" badge",PrimitiveType.Cube,new Vector3(p.x,1.1f,p.z-.43f),new Vector3(.22f,.28f,.05f),Gold,false);
                }
                else if(p.kind=="pickup")go=Primitive(p.id,p.id=="apple"?PrimitiveType.Sphere:PrimitiveType.Cube,new Vector3(p.x,.35f,p.z),p.id=="apple"?Vector3.one*.5f:new Vector3(.5f,.14f,.7f),Gold,false);
                else if(p.kind=="football")go=Primitive(p.id,PrimitiveType.Sphere,new Vector3(p.x,.35f,p.z),Vector3.one*.6f,Color.white,false);
                else if(p.kind=="cinema")go=Primitive(p.id,PrimitiveType.Cube,new Vector3(p.x,1.3f,p.z+.5f),new Vector3(4,2,.15f),new Color(.30f,.37f,.37f),false);
                else go=Primitive(p.id,PrimitiveType.Cube,new Vector3(p.x,.4f,p.z),new Vector3(2,.8f,1.3f),new Color(.57f,.65f,.62f),false);
                objects[p.id]=go;
            }
            var player=new GameObject("Student");actor=player.transform;
            controller=player.AddComponent<CharacterController>();controller.height=1.8f;controller.radius=.35f;controller.center=new Vector3(0,.9f,0);controller.stepOffset=.25f;
            var capsule=Primitive("Player greybox",PrimitiveType.Capsule,new Vector3(0,.9f,0),new Vector3(.7f,.9f,.7f),new Color(.18f,.43f,.48f),false);
            capsule.transform.SetParent(actor,false);
        }
        bool Walkable(float x,float z)
        {
            if(x< -18.5f||x>18.5f||z< -12.5f||z>12.5f)return false;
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
            var place=Content.Place(id);Close();if(place!=null)WalkTo(new Vector3(place.x,0,place.z-1.6f));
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
            Resource(192,"Энергия",s.energy);Resource(240,"Концентрация",s.focus);Resource(288,"Настроение",s.morale);
            Label(new Rect(1080,340,320,28),"Бюджет: "+s.money+" ₽   ·   Рюкзак: "+Model.InventoryCount+"/8",small);
            var next=Model.NextLesson();
            Label(new Rect(1080,388,320,27),"БЛИЖАЙШАЯ ПАРА",heading);
            Label(new Rect(1080,423,320,65),next==null?"Пар больше нет. Проверь сроки защит.":Content.Course(next.course).name+"\n"+Content.Date(next.Start)+"–"+Content.Time(next.End),text);
            if(next!=null)Btn(new Rect(1080,489,320,33),"Подойти к аудитории",()=>GoTo("lecturer"),started&&s.phase=="playing");
            Label(new Rect(1080,544,320,28),"ПРЕДМЕТЫ / ДЕДЛАЙНЫ",heading);
            for(int i=0;i<3;i++)
            {
                var c=Content.Courses[i];var p=Model.Progress(c.id);float y=586+i*65;
                Label(new Rect(1080,y,320,25),c.name+" · "+Status(p.status),small);
                Label(new Rect(1080,y+24,320,24),Content.Date(c.Deadline)+"  |  пары "+Model.Attendance(c.id)+"/2 · ДЗ "+p.homework+"/2",muted);
            }
            Btn(new Rect(1080,796,154,36),"Сохранить [F5]",()=>Save(true),started);
            Btn(new Rect(1244,796,156,36),"Загрузить [F9]",Load,File.Exists(SaveData.PathName));
            Label(new Rect(1080,840,320,24),saveNotice,muted);
            DrawWorldLabels();
            Box(new Rect(18,754,1025,124),Paper);
            var near=Model.Nearest();
            Label(new Rect(36,767,705,30),near==null?"Клик по земле или WASD — перемещение":near.name,heading);
            Btn(new Rect(778,767,245,40),"Взаимодействовать [E]",Interact,started&&s.phase=="playing"&&near!=null,true);
            Label(new Rect(36,808,980,28),Notice,small);
            Label(new Rect(36,845,980,25),"WASD / стрелки / клик — идти   ·   E — действие   ·   N — неделя   ·   J — предметы   ·   K — навыки   ·   I — рюкзак",muted);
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
            foreach(var p in Content.Places)
            {
                if(p.kind=="pickup"&&Model.State.collected.Contains(p.id))continue;
                string label=p.id=="notes"?"Конспект":p.id=="apple"?"Яблоко":p.id=="asya"?"Ася":p.id=="desk"?"Боталка":p.id=="lecturer"?"Аудитория / пары":p.id=="professor"?"Преподаватель / защиты":p.id=="lev"?"Лёва / общение":p.id=="vendor"?"Буфет":p.id=="bed"?"Общежитие / сон":p.id=="football"?"Футбол":"Киноклуб";
                WorldText(new Vector3(p.x,2.1f,p.z),label,near!=null&&near.id==p.id);
            }
        }
        string Status(string value){return value=="passed"?"ЗАЧТЕНО":value=="debt"?"ДОЛГ":"в процессе";}
        string ModalTitle()
        {
            switch(Modal){
                case "intro":return "Семь дней на Физтехе";
                case "week":return "Расписание на неделю";
                case "courses":return courseMode=="Group"?"Совместная подготовка":"Предметы, задания и дедлайны";
                case "skills":return "Дерево прокачки";
                case "inventory":return "Рюкзак";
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
                case "week":DrawWeek();break;
                case "courses":DrawCourses();break;
                case "skills":DrawSkills();break;
                case "inventory":DrawInventory();break;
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
            Label(new Rect(162,727,1114,35),Notice,muted);
        }
        void DrawIntro()
        {
            Label(new Rect(175,202,1090,235),
                "Ты первокурсник. Закрой матанализ в среду, физику в пятницу и программирование в воскресенье.\n\nДля каждого предмета нужны минимум 2 посещения и 2 домашних задания. Затем — защита в свой день с 09:00 до 18:00. Ответ занимает час.\n\nУчёба тратит силы. Сон, разговоры, футбол и кино помогают восстановиться. Получай опыт, открывай связанные навыки и планируй неделю по расписанию.",text);
            Label(new Rect(175,462,1090,90),"WASD / стрелки или клик по земле — идти. E — взаимодействие. N — расписание, J — предметы, K — дерево навыков, I — рюкзак. Чтение и ходьба не тратят игровое время.",text);
            Btn(new Rect(175,584,500,56),"Начать новую неделю",()=>{if(File.Exists(SaveData.PathName))Open("restart");else NewWeek();},true,true);
            Btn(new Rect(699,584,500,56),"Продолжить сохранение",Load,File.Exists(SaveData.PathName));
            Label(new Rect(175,661,1020,35),"Автосейв хранится на этом компьютере. Игра работает без браузера и подключения к сети.",muted);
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
                Label(new Rect(x+17,430,320,65),Status(p.status)+"\nБалл: "+preview.score+" / "+c.threshold,heading);
                if(courseMode=="Group")
                    Btn(new Rect(x+17,518,316,68),"Ботать вместе · 60 мин\n+1 ДЗ, знания и настроение",()=>Do("Group",c.id),p.status=="pending"&&Model.Near("lev")&&Model.State.groupDay!=Model.Day,true);
                else
                {
                    bool here=Model.Near("desk")||Model.Near("asya");
                    Btn(new Rect(x+17,510,316,46),"Домашняя работа · 60 мин",()=>Do("Homework",c.id),here&&p.status=="pending");
                    Btn(new Rect(x+17,564,316,46),"Разобрать материал · 45 мин",()=>Do("Study",c.id),here&&p.status=="pending");
                    Btn(new Rect(x+17,618,316,46),"Защитить · 60 мин",()=>Do("Exam",c.id),Model.Near("professor")&&preview.admission&&preview.window,preview.Passes(c.threshold));
                }
            }
            if(courseMode=="")Label(new Rect(180,706,1050,22),"Подготовка — в боталке; защита — у преподавателя. Энергия до ответа ≥20, концентрация ≥30.",muted);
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
            var s=Model.State;
            Label(new Rect(175,207,1090,30),"Место: "+Model.InventoryCount+" / 8. Предметы действуют только после использования.",text);
            Label(new Rect(175,265,730,60),"Яблоко × "+s.apple+"\n+25 энергии. Расходуется.",text);
            Btn(new Rect(944,264,300,50),"Съесть яблоко",()=>Do("UseApple"),s.apple>0,true);
            Label(new Rect(175,350,730,60),"Кофе × "+s.coffee+"\n+25 концентрации, −5 настроения. Расходуется.",text);
            Btn(new Rect(944,349,300,50),"Выпить кофе",()=>Do("UseCoffee"),s.coffee>0,true);
            Label(new Rect(175,445,1000,60),"Конспект × "+s.notes+"\n+1 знание по выбранному предмету. После чтения расходуется.",text);
            for(int i=0;i<3;i++){var c=Content.Courses[i];Btn(new Rect(175+i*360,530,340,53),"Прочитать: "+c.name,()=>Do("UseNotes",c.id),s.notes>0&&Model.Progress(c.id).status=="pending");}
            Btn(new Rect(175,630,360,45),"Подойти к буфету",()=>GoTo("vendor"));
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
            if(canTalk)ActionRow(row++,"Поговорить","Разветвлённый разговор с выбором реплик. Первый полезный совет занимает 10 минут и даёт опыт.",()=>{if(Do("Talk",id))Open("dialogue");});
            if(id=="asya"||id=="desk")ActionRow(row++,"Выбрать предмет для подготовки","Домашняя работа: 60 мин, −16 энергии, −10 концентрации, −4 настроения. Материал: 45 мин, −14 энергии, −12 концентрации, −3 настроения. Навыки улучшают результат.",()=>{courseMode="";Open("courses");},true,true);
            if(id=="lecturer")
            {
                var next=Model.NextLesson();
                if(next!=null)
                {
                    bool now=Model.State.minute>=next.Start-15&&Model.State.minute<=next.Start+15;
                    ActionRow(row++,"Посетить: "+Content.Course(next.course).name,Content.Date(next.Start)+"–"+Content.Time(next.End)+". +2 знания, +20 опыта; −12 энергии, −10 концентрации, −3 настроения.",()=>Do("Attend",next.id),now,true);
                    int wait=next.Start-Model.State.minute;
                    ActionRow(row++,"Дождаться начала пары",wait>0?"До "+Content.Date(next.Start)+": "+wait+" мин. Пропущенные сроки будут учтены.":"Пара уже доступна для посещения.",()=>Do("Wait","",wait),wait>0&&wait<=1440);
                }
                else Label(new Rect(180,356,1040,80),"Будущих пар больше нет. Проверь предметы и окна защиты.",heading);
            }
            if(id=="professor")ActionRow(row++,"Посмотреть предметы и сдать защиту","Два посещения, две домашние работы; энергия ≥20, концентрация ≥30. Балл: 2×знания + ДЗ + целая часть концентрации/25 + навыки. Попытка: 60 мин, −10 энергии и концентрации; неудача −15 настроения.",()=>{courseMode="";Open("courses");},true,true);
            if(id=="lev")
            {
                ActionRow(row++,"Совместная подготовка","Раз в день. 60 мин, +1 ДЗ, +1 знание, +15 опыта; −10 энергии, −8 концентрации, +12 настроения.",()=>{courseMode="Group";Open("courses");},Model.State.groupDay!=Model.Day,true);
                ActionRow(row++,"Просто пообщаться","40 мин; −3 энергии, +25 настроения. Навык поддержки даёт ещё +15.",()=>Do("Chat"));
            }
            if(id=="bed")
            {
                ActionRow(row++,"Отдохнуть час","60 мин; +25 энергии, +20 концентрации, +5 настроения. Навык режима добавляет +15 энергии.",()=>Do("Rest"),true,true);
                ActionRow(row++,Model.Day<6?"Спать до следующего дня":"Закончить неделю",Model.Day<6?"До завтра 08:00. +70 энергии, +65 концентрации, +35 настроения. Пропущенные пары и дедлайны будут учтены.":"Подвести итог в воскресенье в 22:00. Незакрытые предметы станут долгами.",()=>Do("Sleep"));
            }
            if(id=="vendor")
            {
                ActionRow(row++,"Купить яблоко · 25 ₽","10 мин в буфете. Предмет попадает в рюкзак; при использовании +25 энергии.",()=>Do("Buy","apple"),Model.State.money>=25);
                ActionRow(row++,"Купить кофе · 40 ₽","10 мин. При использовании +25 концентрации и −5 настроения.",()=>Do("Buy","coffee"),Model.State.money>=40);
            }
            if(id=="football")ActionRow(row++,"Играть в футбол","90 мин; −18 энергии, +20 концентрации, +30 настроения, +10 опыта. Навыки восстановления улучшают эффект.",()=>Do("Football"),true,true);
            if(id=="cinema")ActionRow(row++,"Посмотреть фильм","120 мин; +10 энергии, +10 концентрации, +25 настроения, +5 опыта. Навык антистресса усиливает восстановление.",()=>Do("Film"),true,true);
            ActionRow(row,"Вернуться в кампус","E снова откроет взаимодействие рядом с объектом.",Close);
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
                Btn(new Rect(175,425+i*65,1070,54),reply.text,()=>{Do("Reply","",choice);if(Model.State.phase=="playing"&&Model.State.dialogueNode=="")Modal="interaction";},true,i==0);
            }
        }
        void DrawPause()
        {
            ActionRow(0,"Продолжить","Вернуться к текущей неделе.",Close,true,true);
            ActionRow(1,"Сохранить","Файл: "+SaveData.PathName,()=>Save(true));
            ActionRow(2,"Загрузить сохранение","Восстановить позицию, посещения, диалоги, навыки, предметы и сроки.",Load,File.Exists(SaveData.PathName));
            ActionRow(3,"Новая неделя","Откроется подтверждение замены текущего прогресса.",()=>Open("restart"));
            ActionRow(4,"Выйти из игры","Текущий день сохранится автоматически.",()=>Application.Quit());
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
            string help="Цель — закрыть три предмета до своих дедлайнов. Математика: среда, физика: пятница, программирование: воскресенье. Защиты доступны в указанный день с 09:00 до 18:00; на ответ нужен час.\n\nНа каждый предмет нужны минимум два посещения и две домашние работы. Посещение засчитывается только через действие у NPC в аудитории. Допуск: за 15 минут до начала и не позже 15 минут после. Самостоятельная работа не заменяет пары.\n\nУчись в боталке и у Аси, раз в день готовься с Лёвой. Читай реплики NPC, открывай ветки навыков за опыт. Кино и футбол — разные способы восстановления. Ноль энергии, концентрации или настроения завершает неделю.\n\nКлик по земле строит маршрут через двери. WASD / стрелки отменяют маршрут. E — взаимодействие, N — неделя, J — предметы, K — навыки, I — рюкзак, Esc — закрыть окно. Чтение и ходьба не тратят время.\n\nСон в общежитии переводит к следующему дню. Он учитывает пропущенные пары и просроченные задания. Долг по одному предмету позволяет доиграть неделю, но для победы нужно закрыть все три.\n\nF5 — сохранить; F9 — загрузить. Автосейв после действий, при потере фокуса и каждые восемь секунд. Формат версии 2; старые браузерные сейвы не смешиваются с недельной игрой.";
            Label(new Rect(175,202,1070,492),help,text);
        }
    }
}
