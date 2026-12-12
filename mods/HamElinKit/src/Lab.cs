using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using BepInEx;
using HarmonyLib;
using UnityEngine;

namespace HamElinKit {
    public enum ArgKind { Auto, Text, Int, Float, Bool, Choice }
    public sealed class Arg {
        public readonly string Label, Default, Hint, Source;
        internal ArgKind Kind;
        internal float Min=float.NaN, Max=float.NaN;
        internal bool Resolved;
        public Arg(string label, string defaultValue="", string hint="", string source=null) {
            Label=label; Default=defaultValue??""; Hint=hint??""; Source=source;
        }
        public Arg Int(int min,int max){Kind=ArgKind.Int;Min=min;Max=max;return this;}
        public Arg Float(float min,float max){Kind=ArgKind.Float;Min=min;Max=max;return this;}
        public Arg Bool(){Kind=ArgKind.Bool;return this;}
    }
    public sealed class Choice {
        public readonly string Id, Label, Detail;
        public Choice(string id, string label, string detail="") { Id=id; Label=label; Detail=detail; }
    }
    internal sealed class Section {
        // Parent: id of the page this one nests under in the tool tree (null for top-level pages).
        internal string Group, Id, Title, Description, Icon, Parent;
        // FoldForms: the page draws its own controls, so its command forms start folded away.
        internal bool Wide, FoldForms;
        internal Action Render;
        // Window: purpose-built view (Win*.cs). The Inspector draws it in place of the command forms,
        // and the page can also float in a window; null means the page has no such view.
        internal Action<Rect> Window;
        internal float WindowW=420, WindowH=460;
        internal readonly List<Command> Commands=new List<Command>();
    }
    internal sealed class Command {
        internal string Id, Label, Detail, Page, Result;
        internal bool Writes, Failed, Hidden;
        internal Func<string[],string> Run;
        internal Arg[] Args;
        internal string[] Values;
    }

    // BepInEx plugin class of Elin Kit.
    [BepInPlugin("local.elin.devtools","Elin Kit",BuildInfo.ModVersion)]
    [DefaultExecutionOrder(-9000)]
    public sealed partial class Lab : BaseUnityPlugin {
        internal static Lab Instance;
        readonly List<Section> pages = new List<Section>();
        readonly Dictionary<string, Command> commands = new Dictionary<string, Command>(StringComparer.Ordinal);
        readonly Dictionary<string, Func<IEnumerable<Choice>>> catalogs = new Dictionary<string, Func<IEnumerable<Choice>>>();
        readonly List<LogLine> console = new List<LogLine>();
        bool visible;
        bool menuAccessible;
        int swallowThrough=-1;
        Game observedGame;
        Zone observedZone;
        Point pickedPoint;
        Card pickedCard;
        string status="준비됨", selectedPage="overview";
        int statusKind;
        sealed class LogLine { internal string Time,Text,Trace; internal int Kind,Count=1; }
        public static string DataDir => Path.Combine(CorePath.RootData, "ElinDevTools");
        public bool WorldReady => EClass.core && EClass.core.IsGameStarted && !EClass.game.isLoading && EClass.game.activeZone?.map != null && EClass.game.player?.chara != null;
        public Point TargetPoint => ValidSelection && pickedPoint!=null ? pickedPoint : (WorldReady ? EClass.pc.pos : null);
        public Card TargetCard => ValidSelection && pickedCard != null && !pickedCard.isDestroyed && pickedPoint != null && pickedCard.pos.Equals(pickedPoint) && pickedCard.parent == observedZone ? pickedCard : null;
        bool ValidSelection => WorldReady && ReferenceEquals(EClass.game,observedGame) && ReferenceEquals(EClass._zone,observedZone);
        public void Page(string group,string id,string title,string description,Action render=null) {
            if(pages.Any(p=>p.Id==id)) throw new ArgumentException("Duplicate page "+id);
            pages.Add(new Section {Group=group,Id=id,Title=title,Description=description,Render=render});
        }
        // A page nested under another page in the tool tree. It shares the parent's group.
        internal Section SubPage(string parent,string id,string title,string description,string icon,Action render) {
            var owner=pages.First(p=>p.Id==parent);
            if(owner.Parent!=null) throw new ArgumentException("Pages nest one level only: "+id);
            Page(owner.Group,id,title,description,render);
            var page=pages[pages.Count-1];
            page.Parent=parent; page.Icon=icon;
            return page;
        }
        public void Cmd(string page,string id,string label,string detail,bool writes,Func<string[],string> run,params Arg[] args) {
            var c=new Command {Page=page,Id=id,Label=label,Detail=detail,Writes=writes,Run=run,Args=args,Values=args.Select(a=>a.Default).ToArray()};
            commands.Add(id,c); pages.First(p=>p.Id==page).Commands.Add(c);
        }
        public void Catalog(string id,Func<IEnumerable<Choice>> entries) { catalogs.Add(id,entries); }
        // kind: 0 info, 1 warning, 2 error, 3 success
        void Log(string text,int kind,string trace=null) {
            var last=console.Count>0?console[console.Count-1]:null;
            if(last!=null && last.Text==text && last.Kind==kind){last.Count++;last.Time=DateTime.Now.ToString("HH:mm:ss");return;}
            if(console.Count>=400)console.RemoveRange(0,100);
            console.Add(new LogLine{Time=DateTime.Now.ToString("HH:mm:ss"),Text=text,Kind=kind,Trace=trace});
            consoleFollow=true;
        }
        public void Note(string text) {
            status=text??"완료";
            statusKind=status.StartsWith("실패")||status.Contains(" 실패")||status.Contains("중단")?2:3;
            Log(status,statusKind==2?2:0);
            Logger.LogInfo(status);
        }
        void Awake() {
            Instance=this; Directory.CreateDirectory(DataDir);
            ReadPreferences();
            Page("작업 공간","overview","시작","자주 쓰는 기능과 조작법입니다.",DrawOverview);
            RegisterSandbox(); RegisterContent(); RegisterActivities(); RegisterWorld(); RegisterArea(); RegisterHeight(); RegisterRender();
            RegisterDiagnostics(); RegisterScenarios(); RegisterEditorCommands(); RegisterCheats();
            RegisterToolWindows(); AttachQuickPanels(); DecoratePages();
            InitInput(); Application.logMessageReceived+=OnLog;
            Logger.LogInfo("READY  pages="+pages.Count+"  commands="+commands.Count+"  catalogs="+catalogs.Count+"  built-for="+BuildInfo.GameVersionText);
            CheckGameBuild();
        }
        // The build embeds the MVID of the Elin.dll it was compiled against. A different MVID means
        // the game was updated since; see scripts/docs/game-update.md in the project for what to do.
        string buildWarning;
        void CheckGameBuild() {
            try {
                if(HamShared.HamMod.BuiltForRunningGame)return;
                buildWarning="이 도구는 엘린 "+BuildInfo.GameVersionText+" 기준으로 빌드됐습니다. 지금 게임은 다른 빌드라서 일부 기능이 동작하지 않을 수 있습니다. ‘데이터·진단 → 설정·모드 → 자가 진단’을 실행해 확인하세요.";
                Logger.LogWarning(buildWarning+"  built="+BuildInfo.GameMvid+"  running="+HamShared.HamMod.RunningGameMvid);
                Log(buildWarning,1);
            } catch(Exception ex) { Logger.LogWarning("게임 빌드 확인 실패  "+ex.Message); }
        }
        void OnLog(string line,string trace,LogType kind) {
            // Plain game logs are only shown while a judgement log switch (cheats tab) is on.
            if(kind==LogType.Log){if(forwardGameLog)Log(line,0);return;}
            if(kind!=LogType.Exception && kind!=LogType.Error && kind!=LogType.Warning) return;
            Log(line,kind==LogType.Warning?1:2,kind==LogType.Warning?null:trace);
        }
        void Update() {
            if(!EClass.core || !EClass.core.initialized) return;
            UpdateDisplayLanguage();
            if(!ReferenceEquals(observedGame,EClass.game) || !ReferenceEquals(observedZone,EClass.game?.activeZone)) {
                pickedPoint=null; pickedCard=null;
                comparisonGame=null;beforeValues=null;areaCells=null;areaGame=null;areaZone=null;
                if(!ReferenceEquals(observedGame,EClass.game)) { originalForReplay=null; ClearScenarioRuntime(); ClearCatalog(); ResetKitRules(); }
                observedGame=EClass.game; observedZone=EClass.game?.activeZone;
                OnWorldChanged();
            }
            TickInput(); SandboxTick(); RenderTick(); ScenarioTick(); SceneTick(); CheatTick();
            if(prefsDirty && Time.realtimeSinceStartup>=prefsSaveAt){prefsDirty=false;SavePreferences();}
        }
        void RefreshLanguage() {
            var package=EClass.core.mods.packages.FirstOrDefault(p=>p.id=="local.elin.devtools");
            if(package!=null)package.description=KitText.Display("콘텐츠 검사, 세이브 복제, 렌더링 비교 및 반복 테스트");
            foreach(var kind in assetKinds){kind.All=null;kind.ById.Clear();kind.Facets.Clear();}
            browserShown=null;treeRows.Clear();fitCache.Clear();skinScale=-1;
            ForgetChoices();ClearCatalog();
            if(brush!=null)brush=FindAsset(brush.Kind,brush.Id);
            if(sel.Kind==SelKind.Asset && sel.Asset!=null)sel.Asset=FindAsset(sel.Asset.Kind,sel.Asset.Id);
            selBack.RemoveAll(s=>s.Kind==SelKind.Asset);
        }
        void OnDestroy() {
            Application.logMessageReceived-=OnLog;
            if(Instance==this) {
                if(prefsDirty)SavePreferences();
                // No OnGUI pass follows, so this write is the only chance to hand the keyboard back.
                if(visible&&ownedFocus!=0&&GUIUtility.keyboardControl==ownedFocus)GUIUtility.keyboardControl=0;
                RestorePreview(); ReleaseInput(); harmony?.UnpatchSelf(); DestroySkin(); Instance=null;
            }
        }
        void SetVisible(bool value) {
            visible=value; swallowThrough=Time.frameCount+1;
            popup=null; dragAsset=null; CancelDockDrag();
            if(value) { RefreshMenuKey(); hierarchyAt=0; }
            else { RestorePreview(); ReleaseInput(); tool=Tool.Select; DropFocus(); }
        }
        // Opens a page: wide pages live in the bottom dock, the rest in the inspector.
        void Go(string id) {
            var page=pages.FirstOrDefault(p=>p.Id==id);
            if(page==null)return;
            selectedPage=id; prefs.ClosedGroups.Remove(page.Group);
            if(page.Parent!=null)prefs.ClosedGroups.Remove(TreeNodeKey(page.Parent));
            if(page.Wide)ShowPanel(id);
            else Select(new Sel{Kind=SelKind.Page,Page=id});
            ClosePopup();
        }
    }
}
