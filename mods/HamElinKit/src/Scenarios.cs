using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using UnityEngine;

namespace HamElinKit {
    internal sealed class Step {
        public string Command, Expect="";
        public string[] Values;
        public bool Pinned;
        public int Zone, X, Z, Entity;
        public string EntityId;
        [JsonProperty(DefaultValueHandling=DefaultValueHandling.Ignore)] public bool Relative { get; set; }
        [JsonProperty(DefaultValueHandling=DefaultValueHandling.Ignore)] public int Dx { get; set; }
        [JsonProperty(DefaultValueHandling=DefaultValueHandling.Ignore)] public int Dz { get; set; }
    }
    internal sealed class Scenario {
        public string Name="새 시나리오";
        public List<Step> Steps=new List<Step>();
        [JsonProperty(NullValueHandling=NullValueHandling.Ignore)] public string Id;
        [JsonProperty(NullValueHandling=NullValueHandling.Ignore)] public string Mod;
        [JsonProperty(NullValueHandling=NullValueHandling.Ignore)] public string Scope { get; set; }
        [JsonProperty(DefaultValueHandling=DefaultValueHandling.Ignore)] public bool Setup { get; set; }
        [JsonProperty(NullValueHandling=NullValueHandling.Ignore)] public Dictionary<string,string> Names;
        [JsonProperty(NullValueHandling=NullValueHandling.Ignore)] public Dictionary<string,string> Descriptions { get; set; }
        [JsonIgnore] public bool External;
        [JsonIgnore] public bool ReadOnly;
        [JsonIgnore] public string SourcePath;
    }
    internal sealed class Preferences {
        public List<string> Stars=new List<string>(), Recent=new List<string>();
        public List<Scenario> Scenarios=new List<Scenario>();
        // editor layout (unscaled pixels) and browser state
        // Keep the previous inspector-width JSON key when loading existing layouts.
        public float Scale, RightW=DefaultInspectorWidth, BottomH=250, IconSize=48;
        public string LanguageOverride;
        public const float DefaultPrimaryWidth=264, FormerPrimaryWidth=224, DefaultInspectorWidth=340;
        public float PrimaryWidth=DefaultPrimaryWidth, UpperShare=0.40f;
        public bool StackedSidebar;
        public Dictionary<string,PanelPosition> Panels=new Dictionary<string,PanelPosition>();
        public Dictionary<string,string> ActivePanels=new Dictionary<string,string>();
        public bool ShowLeft=true, ShowRight=true, ShowBottom=true;
        public HashSet<string> Folded=new HashSet<string>(), Unfolded=new HashSet<string>(), ClosedGroups=new HashSet<string>();
        public List<string> FavAssets=new List<string>(), RecentAssets=new List<string>();
        // Open tool windows (panel ids) and the category selected in the tool list.
        public HashSet<string> OpenWindows=new HashSet<string>();
        public string ToolCategory;
        // 2: purpose-built page views draw in the Inspector and windows float only on request.
        // Earlier builds saved tool windows that opened by themselves; they are reset once.
        public int WindowLayout;
    }
    public sealed partial class Lab {
        Preferences prefs=new Preferences();
        Scenario draft=new Scenario();
        readonly List<Scenario> externalScenarios=new List<Scenario>();
        Game originalForReplay;
        static Zone pendingTravelZone, travelOriginZone;
        Point scenarioAnchor;
        Zone scenarioAnchorZone;
        bool recording, running, lastScenarioPassed;
        int stepIndex,nextStepFrame;
        string activeReport, lastScenarioOutcome="";
        string comparison;
        float waitingSince;
        readonly List<object> runSteps=new List<object>();
        string PrefFile=>Path.Combine(DataDir,"workspace.json");
        string ScenarioDir=>Path.Combine(DataDir,"scenarios");
        string RepoScenarioDir=>Path.Combine(ScenarioDir,"repo");

        static void BeginZoneTravel(Zone destination) {
            travelOriginZone=EClass._zone;
            pendingTravelZone=destination;
        }
        void ClearScenarioRuntime() {
            pendingTravelZone=null;
            travelOriginZone=null;
            scenarioAnchor=null;
            scenarioAnchorZone=null;
            cachedAutoLandCrop=null;
        }
        void RefreshScenarioAnchor() {
            if(!WorldReady) { scenarioAnchor=null; scenarioAnchorZone=null; return; }
            scenarioAnchorZone=EClass._zone;
            var b=EClass._map.bounds;
            if(InFlatField) { scenarioAnchor=b.GetCenterPos().Copy(); return; }
            int ax=EClass.pc.pos.x, az=EClass.pc.pos.z;
            if(draft!=null && draft.Setup && draft.Steps!=null) {
                int minX=0,maxX=0,minZ=0,maxZ=0;
                foreach(var s in draft.Steps) {
                    if(!s.Relative) continue;
                    if(s.Dx<minX)minX=s.Dx; if(s.Dx>maxX)maxX=s.Dx;
                    if(s.Dz<minZ)minZ=s.Dz; if(s.Dz>maxZ)maxZ=s.Dz;
                }
                int loX=b.x-minX, hiX=b.maxX-maxX, loZ=b.z-minZ, hiZ=b.maxZ-maxZ;
                if(loX<=hiX) ax=Mathf.Clamp(ax,loX,hiX);
                if(loZ<=hiZ) az=Mathf.Clamp(az,loZ,hiZ);
            }
            scenarioAnchor=new Point(ax,az);
        }
        static string PickLocalized(Dictionary<string,string> map, string fallback) {
            if(map!=null && map.Count>0) {
                string code=KitText.Code;
                if(!string.IsNullOrEmpty(code) && map.TryGetValue(code,out var hit) && !string.IsNullOrWhiteSpace(hit)) return hit;
                if(map.TryGetValue("EN",out var en) && !string.IsNullOrWhiteSpace(en)) return en;
                foreach(var v in map.Values) if(!string.IsNullOrWhiteSpace(v)) return v;
            }
            return fallback??"";
        }
        static string ScenarioTitle(Scenario s)=>s==null?"":PickLocalized(s.Names,string.IsNullOrWhiteSpace(s.Name)?s.Id:s.Name);
        static string ScenarioDescription(Scenario s)=>s==null?"":PickLocalized(s.Descriptions,"");
        static string NormalizeScope(string scope)=>string.IsNullOrWhiteSpace(scope)?"":scope.Trim().ToLowerInvariant();
        static string ScopeBadge(string scope) {
            switch(NormalizeScope(scope)) {
                case "field": return "[평지]";
                case "base": return "[거점]";
                case "local": return "[지역]";
                default: return "";
            }
        }
        Color ScopeColor(string scope) {
            switch(NormalizeScope(scope)) {
                case "field": return new Color32(130,196,154,255);
                case "base": return new Color32(226,184,110,255);
                case "local": return new Color32(138,180,224,255);
                default: return kDim;
            }
        }
        static string ScopeIcon(string scope) {
            switch(NormalizeScope(scope)) {
                case "field": return IcTiles;
                case "base": return IcHome;
                case "local": return IcMap;
                default: return IcChecklist;
            }
        }
        static bool CheckScenarioScope(string scope, out string error) {
            error=null;
            var zone=EClass._zone;
            switch(NormalizeScope(scope)) {
                case "":
                case "any":
                    return true;
                case "local":
                    if(zone.IsRegion) { error="지역에 진입한 뒤 사용할 수 있습니다."; return false; }
                    return true;
                case "base":
                    if(!zone.IsPCFactionOrTent) { error="소유 거점이나 텐트 안에서 실행하세요."; return false; }
                    return true;
                case "field":
                    if(!InFlatField && (zone.IsInstance || zone.IsRegion || zone.Region==null)) {
                        error="월드 지도나 임시 지역을 나와 일반 지역에서 실행하세요.";
                        return false;
                    }
                    return true;
                default:
                    error="지원하지 않는 시나리오 범위입니다: "+scope;
                    return false;
            }
        }
        void LoadExternalScenarios() {
            externalScenarios.Clear();
            string root=ScenarioDir;
            if(!Directory.Exists(root)) return;
            string rootFull=Path.GetFullPath(root).TrimEnd(Path.DirectorySeparatorChar,Path.AltDirectorySeparatorChar);
            string repoFull=Path.GetFullPath(RepoScenarioDir).TrimEnd(Path.DirectorySeparatorChar,Path.AltDirectorySeparatorChar);
            string[] files;
            try { files=Directory.GetFiles(rootFull,"*.json",SearchOption.AllDirectories); }
            catch(Exception ex) { Logger.LogWarning("Failed to enumerate scenarios folder: "+ex.Message); return; }
            Array.Sort(files,StringComparer.OrdinalIgnoreCase);
            foreach(string path in files) {
                string full=Path.GetFullPath(path);
                string rel=full.Substring(rootFull.Length+1).Replace('\\','/');
                bool isRepo=full.StartsWith(repoFull+Path.DirectorySeparatorChar,StringComparison.OrdinalIgnoreCase);
                string trimmed=rel.EndsWith(".json",StringComparison.OrdinalIgnoreCase)?rel.Substring(0,rel.Length-5):rel;
                string defaultId=trimmed;
                string defaultMod="";
                if(isRepo && trimmed.StartsWith("repo/",StringComparison.OrdinalIgnoreCase)) {
                    defaultId=trimmed.Substring(5);
                    int slash=defaultId.IndexOf('/');
                    if(slash>0) defaultMod=defaultId.Substring(0,slash);
                } else {
                    int slash=trimmed.IndexOf('/');
                    if(slash>0) defaultMod=trimmed.Substring(0,slash);
                }
                try {
                    var loaded=JsonConvert.DeserializeObject<Scenario>(File.ReadAllText(full));
                    if(loaded==null || loaded.Steps==null) { Logger.LogWarning("Skipping empty scenario file: "+rel); continue; }
                    foreach(var st in loaded.Steps) {
                        if(st.Values==null) st.Values=new string[0];
                        if(st.Expect==null) st.Expect="";
                    }
                    if(string.IsNullOrWhiteSpace(loaded.Id)) loaded.Id=defaultId;
                    if(string.IsNullOrWhiteSpace(loaded.Mod)) loaded.Mod=defaultMod;
                    if(string.IsNullOrWhiteSpace(loaded.Name) || loaded.Name=="새 시나리오") loaded.Name=PickLocalized(loaded.Names,loaded.Id);
                    loaded.External=true;
                    loaded.ReadOnly=isRepo;
                    loaded.SourcePath=full;
                    externalScenarios.Add(loaded);
                } catch(Exception ex) {
                    Logger.LogWarning("Failed to read scenario "+rel+": "+ex.Message);
                }
            }
        }
        Scenario FindExternalScenario(string query, out string error) {
            error=null;
            if(string.IsNullOrWhiteSpace(query)) { error="시나리오 ID를 지정하세요."; return null; }
            string key=query.Trim().Replace('\\','/');
            var exact=externalScenarios.FirstOrDefault(s=>string.Equals(s.Id,key,StringComparison.OrdinalIgnoreCase));
            if(exact!=null) return exact;
            var suffix=externalScenarios.Where(s=>s.Id!=null && s.Id.EndsWith("/"+key,StringComparison.OrdinalIgnoreCase)).ToList();
            if(suffix.Count==1) return suffix[0];
            error=suffix.Count>1
                ? "일치하는 시나리오가 여러 개입니다: "+string.Join(", ",suffix.Select(s=>s.Id))
                : "시나리오를 찾을 수 없습니다: "+key;
            return null;
        }
        string AutomateScenario(string action, string arg) {
            switch(action) {
                case "list":
                    LoadExternalScenarios();
                    return string.Join(",",externalScenarios.Select(s=>s.Id));
                case "run": {
                    LoadExternalScenarios();
                    var found=FindExternalScenario(arg,out var err);
                    if(found==null) throw new InvalidOperationException(err);
                    StartRunPreset(found);
                    if(!running) return "FAILED "+status;
                    return "started "+found.Id;
                }
                case "state":
                    return running
                        ? "running "+(stepIndex+1)+"/"+draft.Steps.Count+" "+ScenarioTitle(draft)
                        : (lastScenarioPassed?"idle ok ":"idle fail ")+lastScenarioOutcome;
                default:
                    throw new InvalidOperationException("unknown scenario action "+action);
            }
        }
        static void AtomicText(string path,string contents) {
            var tmp=path+"."+Guid.NewGuid().ToString("N")+".tmp";
            try { File.WriteAllText(tmp,contents); if(File.Exists(path)) File.Replace(tmp,path,null); else File.Move(tmp,path); }
            finally { if(File.Exists(tmp)) File.Delete(tmp); }
        }
        void ReadPreferences() {
            try { if(File.Exists(PrefFile)) prefs=JsonConvert.DeserializeObject<Preferences>(File.ReadAllText(PrefFile))??new Preferences(); }
            catch(Exception ex){ Logger.LogWarning("작업 기록 읽기 실패  "+ex.Message); }
            if(prefs.Stars==null) prefs.Stars=new List<string>(); if(prefs.Recent==null) prefs.Recent=new List<string>();
            if(prefs.Scenarios==null) prefs.Scenarios=new List<Scenario>();
            if(prefs.Folded==null) prefs.Folded=new HashSet<string>(); if(prefs.Unfolded==null) prefs.Unfolded=new HashSet<string>();
            if(prefs.ClosedGroups==null) prefs.ClosedGroups=new HashSet<string>();
            if(prefs.FavAssets==null) prefs.FavAssets=new List<string>(); if(prefs.RecentAssets==null) prefs.RecentAssets=new List<string>();
            if(prefs.Panels==null)prefs.Panels=new Dictionary<string,PanelPosition>();
            if(prefs.OpenWindows==null)prefs.OpenWindows=new HashSet<string>();
            if(prefs.WindowLayout<2) {
                foreach(string key in prefs.Panels.Keys.Where(k=>k.StartsWith("win:")).ToList())prefs.Panels.Remove(key);
                prefs.OpenWindows.Clear();prefs.WindowLayout=2;
            }
            if(prefs.ActivePanels==null)prefs.ActivePanels=new Dictionary<string,string>();
            if(KitLanguage.Find(prefs.LanguageOverride)==null)prefs.LanguageOverride=null;
            // A workspace still at the former default width gets room for the category rail of the tools panel.
            if(prefs.PrimaryWidth<=0||prefs.PrimaryWidth==Preferences.FormerPrimaryWidth)prefs.PrimaryWidth=Preferences.DefaultPrimaryWidth;
            if(prefs.RightW<=0) prefs.RightW=Preferences.DefaultInspectorWidth; if(prefs.BottomH<=0) prefs.BottomH=250; if(prefs.IconSize<20) prefs.IconSize=48;
            LoadExternalScenarios();
        }
        void SavePreferences() { try{AtomicText(PrefFile,JsonConvert.SerializeObject(prefs,Formatting.Indented));}catch(Exception ex){Note(ex.Message);} }
        void RegisterScenarios() {
            Page("작업 공간","scenarios","시나리오","단계를 조합하고 매 실행의 입력·관측값·기대값을 파일로 남깁니다.",DrawScenario);
            var itemId=new Arg("아이템 ID","torch","인벤토리 최상위 스택의 합계를 검사합니다.");
            Cmd("scenarios","test.bag","가방 수량 검사","대상 아이템 수량이 기대값과 같은지 검사합니다. 기대값을 비우면 현재 수량만 읽습니다.",false,a=>{
                int count=EClass.pc.things.Where(t=>t.id==a[0]).Sum(t=>t.Num);
                if(a[1].Length!=0 && (!int.TryParse(a[1],out var expected)||expected!=count)) throw new InvalidOperationException("기대 "+a[1]+" / 실제 "+count);
                return a[0]+"  가방 수량 "+count;
            },itemId,new Arg("기대 수량"));
            Cmd("scenarios","test.point","바닥 수량 검사","선택한 칸의 아이템 수량을 확인합니다.",false,a=>{
                int count=TargetPoint.Things.Where(t=>t.id==a[0]).Sum(t=>t.Num);
                if(a[1].Length!=0 && (!int.TryParse(a[1],out var expected)||expected!=count)) throw new InvalidOperationException("기대 "+a[1]+" / 실제 "+count);
                return a[0]+"  바닥 수량 "+count;
            },itemId,new Arg("기대 수량"));
            Cmd("scenarios","test.place","인벤토리에서 한 개 놓기","가방의 지정된 아이템 한 개를 선택 칸에 옮깁니다.",true,a=>{
                var t=EClass.pc.things.FirstOrDefault(v=>v.id==a[0] && v.Num>0)??throw new InvalidOperationException("가방에 해당 아이템이 없습니다.");
                EClass._zone.AddCard(t.Num==1?t:t.Split(1),TargetPoint.Copy()); return a[0]+"  1개 배치";
            },itemId);
            RegisterScenarioCommands();
        }
        Step CurrentStep(Command c)=>CurrentStep(c,c.Values);
        Step CurrentStep(Command c,string[] values) {
            var p=TargetPoint;
            return new Step{Command=c.Id,Values=(string[])values.Clone(),Pinned=ValidSelection && pickedPoint!=null,Zone=WorldReady?EClass._zone.uid:0,
                X=p?.x??0,Z=p?.z??0,Entity=TargetCard?.uid??0,EntityId=TargetCard?.id};
        }
        void AddStep(Command c) {
            if(running || draft.Steps.Count>=250) {Note("시나리오가 실행 중이거나 250단계 한도에 도달했습니다.");return;}
            draft.Steps.Add(CurrentStep(c));Note("시나리오에 추가  "+c.Label);
        }
        void Submit(Command c) {
            if(c.Id=="cheat.kill.others" && WorldReady) ConfirmMapKill(()=>RunCommand(c,c.Values,true));
            else RunCommand(c,c.Values,true);
        }
        // `form` commands keep their result under the form; direct manipulation only reports to the status bar.
        bool RunCommand(Command c,string[] values,bool form) {
            if(!WorldReady || running)return false;
            if(values.Length<c.Args.Length){Note("실패 · "+c.Label+" · 인수가 부족합니다.");return false;}
            var step=CurrentStep(c,values); var game=EClass.game; var zone=EClass._zone; bool done=false;
            void Execute() {
                if(!WorldReady || !ReferenceEquals(game,EClass.game) || !ReferenceEquals(zone,EClass._zone)) {
                    Note("세계가 전환됐습니다. 대상을 확인하고 다시 실행하세요.");return;
                }
                try {
                    if(c.Writes && !CanWrite(out var reason)) throw new InvalidOperationException(reason);
                    string result=c.Run(step.Values);
                    if(form){c.Result=result;c.Failed=false;}
                    if(recording && draft.Steps.Count<250) draft.Steps.Add(step);
                    if(form){prefs.Recent.Remove(c.Id); prefs.Recent.Insert(0,c.Id); if(prefs.Recent.Count>8)prefs.Recent.RemoveAt(8); MarkPrefs();}
                    Note(c.Label+"  ·  "+result); done=true; hierarchyAt=0;
                } catch(Exception ex){
                    string message=ex.GetBaseException().Message;
                    if(form){c.Result=message;c.Failed=true;}
                    Note("실패 · "+c.Label+" · "+message);
                }
            }
            if(c.Writes) RequestWrite(Execute); else Execute();
            return done;
        }
        void StartRun() => StartRunPreset(null);
        void StartRunPreset(Scenario source) {
            if(source!=null) { draft=CopyScenario(source); comparison=null; }
            if(!WorldReady || running || draft.Steps.Count==0) return;
            if(draft.Steps.Any(s=>!commands.ContainsKey(s.Command))) {Note("현재 설치본에서 찾을 수 없는 작업이 있습니다.");return;}
            if(!CheckScenarioScope(draft.Scope,out var scopeError)) {Note("실패 · "+scopeError);return;}
            void Begin() {
                originalForReplay=EClass.game; stepIndex=0; recording=false; runSteps.Clear(); running=true;
                lastScenarioPassed=false; lastScenarioOutcome="";
                pendingTravelZone=null; travelOriginZone=null;
                RefreshScenarioAnchor();
                nextStepFrame=Time.frameCount+1; waitingSince=Time.realtimeSinceStartup;
                activeReport=draft.Setup?null:Path.Combine(DataDir,"run-"+DateTime.Now.ToString("yyyyMMdd-HHmmss-fff")+"-"+Guid.NewGuid().ToString("N").Substring(0,6)+".json");
                Note("시나리오 시작  "+ScenarioTitle(draft));
            }
            if(draft.Steps.Any(s=>commands[s.Command].Writes)) RequestWrite(Begin); else Begin();
        }
        static bool IsTravelCommand(string id)=>id=="world.zone.travel"||id=="world.dungeon.stairs"||id=="cheat.field.enter"||id=="cheat.field.return"||id=="scenario.field.ensure";
        static bool IsAsyncCommand(string id)=>id=="ct.recipe.start"||id=="world.path.walk"||IsTravelCommand(id);
        static string[] PrepareStepArgs(Command c, string[] raw) {
            int len=Math.Max(c.Args.Length,raw?.Length??0);
            var values=new string[len];
            for(int i=0;i<len;i++) values[i]=(raw!=null && i<raw.Length && raw[i]!=null)?raw[i]:(i<c.Args.Length?c.Args[i].Default:"");
            return values;
        }
        bool WaitPreviousStep(out string abortReason) {
            abortReason=null;
            if(stepIndex<=0) return false;
            string prev=draft.Steps[stepIndex-1].Command;
            bool fieldMove=prev=="cheat.field.enter"||prev=="cheat.field.return"||prev=="scenario.field.ensure";
            bool pending=(prev=="ct.recipe.start" && EClass.pc.ai is AI_UseCrafter && EClass.pc.ai.IsRunning)
                || (prev=="world.path.walk" && !EClass.pc.HasNoGoal)
                || ((prev=="world.zone.travel" || prev=="world.dungeon.stairs") && (EClass.player.simulatingZone || EClass.pc.currentZone!=EClass._zone))
                || (fieldMove && (EClass.player.simulatingZone || EClass.pc.currentZone!=EClass._zone || (pendingTravelZone!=null && !ReferenceEquals(EClass._zone,pendingTravelZone))));
            if(!pending) {
                if(fieldMove) { pendingTravelZone=null; travelOriginZone=null; }
                return false;
            }
            if(fieldMove && pendingTravelZone!=null && !ReferenceEquals(EClass._zone,travelOriginZone) && !ReferenceEquals(EClass._zone,pendingTravelZone)) {
                pendingTravelZone=null; travelOriginZone=null;
                abortReason="중단 · 지역 이동이 취소됐습니다.";
                return true;
            }
            if(Time.realtimeSinceStartup-waitingSince>45f) {
                pendingTravelZone=null; travelOriginZone=null;
                abortReason="중단 · 직전 게임 행동이 45초 안에 끝나지 않았습니다.";
            }
            return true;
        }
        void ScenarioTick() {
            if(!running || Time.frameCount<nextStepFrame) return;
            if(!WorldReady || !ReferenceEquals(originalForReplay,EClass.game)) {FinishRun("중단 · 세계 전환");return;}
            if(WaitPreviousStep(out var abortReason)) {
                if(abortReason!=null) FinishRun(abortReason);
                return;
            }
            int budget=draft.Setup?256:1;
            for(int ran=0;ran<budget && running;ran++) {
                if(!ReferenceEquals(scenarioAnchorZone,EClass._zone)) RefreshScenarioAnchor();
                var step=draft.Steps[stepIndex]; var c=commands[step.Command];
                var args=PrepareStepArgs(c,step.Values);
                try {
                    if(c.Writes && !CanWrite(out var reason))throw new InvalidOperationException(reason);
                    if(step.Relative) {
                        var p=new Point(scenarioAnchor.x+step.Dx,scenarioAnchor.z+step.Dz);
                        if(!p.IsValid || !EClass._map.bounds.Contains(p)) throw new InvalidOperationException("현재 지도에 해당 칸이 없습니다.");
                        pickedPoint=p; pickedCard=null;
                    } else if(step.Pinned) {
                        if(EClass._zone.uid!=step.Zone) throw new InvalidOperationException("기록된 지역과 현재 지역이 다릅니다.");
                        var p=new Point(step.X,step.Z);
                        if(!p.IsValid) throw new InvalidOperationException("현재 지도에 해당 칸이 없습니다.");
                        var item=step.Entity==0?null:p.ListCards(true).FirstOrDefault(t=>t.uid==step.Entity && t.id==step.EntityId);
                        if(step.Entity!=0 && item==null) throw new InvalidOperationException("기록된 대상이 해당 칸에 없습니다.");
                        pickedPoint=p; pickedCard=item;
                    } else {pickedPoint=null; pickedCard=null;}
                    var result=c.Run(args)??"";
                    bool pass=string.IsNullOrEmpty(step.Expect) || Matches(result,step.Expect);
                    if(!draft.Setup) {
                        runSteps.Add(new {step=stepIndex+1,command=c.Id,input=args,target=step,observed=result,pass});
                        Note((stepIndex+1)+". "+c.Label+"  ·  "+result);
                    }
                    if(!pass){FinishRun("실패 · 기대 문구 불일치");return;}
                    if(++stepIndex>=draft.Steps.Count){FinishRun("통과");return;}
                    if(!draft.Setup) {
                        nextStepFrame=Time.frameCount+5;
                        waitingSince=Time.realtimeSinceStartup;
                        return;
                    }
                    if(IsAsyncCommand(c.Id) && (!IsTravelCommand(c.Id) || pendingTravelZone!=null || EClass.player.simulatingZone || EClass.pc.currentZone!=EClass._zone)) {
                        nextStepFrame=Time.frameCount+1;
                        waitingSince=Time.realtimeSinceStartup;
                        return;
                    }
                } catch(Exception ex) {
                    if(!draft.Setup) runSteps.Add(new{step=stepIndex+1,command=c.Id,input=args,target=step,error=ex.GetBaseException().Message,pass=false});
                    FinishRun("중단 · "+ex.GetBaseException().Message);
                    return;
                }
            }
            if(running) { nextStepFrame=Time.frameCount+1; waitingSince=Time.realtimeSinceStartup; }
        }
        void FinishRun(string outcome) {
            running=false;
            pendingTravelZone=null;
            travelOriginZone=null;
            lastScenarioPassed=outcome=="통과";
            lastScenarioOutcome=outcome;
            string title=ScenarioTitle(draft);
            if(draft.Setup) {
                if(lastScenarioPassed && WorldReady) EClass._map.RefreshAllTiles();
                Note(outcome+"  ·  "+title);
                return;
            }
            try {
                var report=new {name=draft.Name,build=EClass.core.version.GetText(),slot=Game.id,modules=ActiveModules(),outcome,steps=runSteps};
                AtomicText(activeReport,JsonConvert.SerializeObject(report,Formatting.Indented));Note(outcome+"   /   "+Path.GetFileName(activeReport));
            }catch(Exception ex){Note(outcome+" · 결과 파일 쓰기 실패 "+ex.Message);}
        }
        void DrawScenario() {
            // header: name and transport
            var head=GUILayoutUtility.GetRect(10,RH+S(8),GUILayout.ExpandWidth(true));
            float x=head.x+S(6),y=head.y+S(4);
            Text(new Rect(x,y,S(34),RH),"이름",sDim);x+=S(34);
            UnityEngine.GUI.enabled=!running;
            string shownName=draft.ReadOnly?ScenarioTitle(draft):draft.Name;
            string editedName=TextBox(new Rect(x,y,Mathf.Min(S(150),head.width*0.22f),RH),shownName,70);
            if(editedName!=shownName) { draft.Name=editedName; draft.Names=null; draft.ReadOnly=false; }
            x+=Mathf.Min(S(150),head.width*0.22f)+S(6);
            UnityEngine.GUI.enabled=true;
            if(IconTextButton(new Rect(x,y,S(88),RH),recording?IcStop:IcPlay,recording?"기록 마치기":"조작 기록","켜 둔 동안 실행한 작업이 단계로 쌓입니다. 브라우저·인스펙터·지도 도구의 조작도 포함됩니다.",recording?sDanger:sButton))recording=!recording;
            x+=S(92);
            UnityEngine.GUI.enabled=WorldReady&&!running&&draft.Steps.Count>0;
            if(IconTextButton(new Rect(x,y,S(58),RH),IcPlay,"실행","단계를 처음부터 순서대로 실행하고 결과 파일을 남깁니다.",sPrimary))StartRun();
            x+=S(62);
            UnityEngine.GUI.enabled=running;
            if(IconTextButton(new Rect(x,y,S(56),RH),IcStop,"중단",null))FinishRun("사용자가 중단");
            x+=S(60);
            UnityEngine.GUI.enabled=!running;
            if(IconTextButton(new Rect(x,y,S(56),RH),IcSave,"저장",null)&&!string.IsNullOrWhiteSpace(draft.Name)) {
                var copy=CopyScenario(draft);
                copy.Name=ScenarioTitle(draft);
                copy.External=false; copy.ReadOnly=false; copy.SourcePath=null; copy.Id=null; copy.Names=null;
                prefs.Scenarios.RemoveAll(s=>s.Name==copy.Name);prefs.Scenarios.Add(copy);SavePreferences();Note("저장  "+copy.Name);
            }
            x+=S(60);
            if(IconTextButton(new Rect(x,y,S(56),RH),IcAdd,"새로",null)){draft=new Scenario();recording=false;comparison=null;}
            x+=S(60);
            UnityEngine.GUI.enabled=true;
            if(IconTextButton(new Rect(x,y,Mathf.Max(S(40),Mathf.Min(S(104),head.xMax-x-S(4))),RH),IcSwap,"최근 2회 비교","같은 이름으로 저장된 최근 두 실행 결과를 단계별로 비교합니다."))CompareReports();
            GUILayout.BeginHorizontal();
            // preset and saved lists
            GUILayout.BeginVertical(GUILayout.Width(S(268)));
            var ph=GUILayoutUtility.GetRect(10,S(20),GUILayout.ExpandWidth(true));
            Text(new Rect(ph.x+S(4),ph.y,ph.width-S(28),ph.height),"프리셋",sSection);
            if(IconButton(new Rect(ph.xMax-S(22),ph.y,S(20),ph.height),IcSync,"↻","시나리오 폴더를 다시 읽습니다.")) LoadExternalScenarios();
            if(externalScenarios.Count==0) {
                var empty=GUILayoutUtility.GetRect(10,S(18),GUILayout.ExpandWidth(true));
                Text(new Rect(empty.x+S(6),empty.y,empty.width-S(10),empty.height),"scenarios 폴더가 비어 있습니다.",sDim);
            } else {
                int groupIndex=0;
                foreach(var group in externalScenarios.GroupBy(s=>string.IsNullOrEmpty(s.Mod)?"":s.Mod)) {
                    if(groupIndex++>0) Gap(3);
                    var gh=GUILayoutUtility.GetRect(10,S(16),GUILayout.ExpandWidth(true));
                    if(string.IsNullOrEmpty(group.Key)) Text(new Rect(gh.x+S(6),gh.y,gh.width-S(10),gh.height),"기타",sSmall,kDim);
                    else DrawName(new Rect(gh.x+S(6),gh.y,gh.width-S(10),gh.height),group.Key,sSmall,kDim);
                    foreach(var s in group) {
                        var r=GUILayoutUtility.GetRect(10,S(20),GUILayout.ExpandWidth(true));
                        bool on=draft.External && string.Equals(draft.Id,s.Id,StringComparison.OrdinalIgnoreCase);
                        if(on)Fill(r,kSel);else if(Over(r))Fill(r,kHover);
                        Glyph(new Rect(r.x+S(4),r.y,S(16),r.height),ScopeIcon(s.Scope),ScopeColor(s.Scope));
                        var runBtn=new Rect(r.xMax-S(22),r.y,S(20),r.height);
                        string badge=ScopeBadge(s.Scope);
                        float bw=string.IsNullOrEmpty(badge)?0:TextWidth(badge,sSmall)+S(4);
                        if(bw>0) Text(new Rect(runBtn.x-bw-S(2),r.y,bw,r.height),badge,sSmall,ScopeColor(s.Scope));
                        float tx=r.x+S(hasIcons?22:6);
                        float tw=Mathf.Max(S(20),runBtn.x-bw-tx-S(4));
                        string title=ScenarioTitle(s);
                        DrawName(new Rect(tx,r.y,tw,r.height),title,sLabel);
                        string desc=ScenarioDescription(s);
                        UnityEngine.GUI.enabled=WorldReady && !running;
                        bool runNow=IconButton(runBtn,IcPlay,"▶","불러와서 바로 실행합니다.");
                        UnityEngine.GUI.enabled=true;
                        if(runNow) { StartRunPreset(s); break; }
                        else if(Pressed(r)) { draft=CopyScenario(s); comparison=null; }
                        if(Over(r)) Tip(r,string.IsNullOrEmpty(desc)?s.Id:title+"\n"+desc+"\n"+s.Id);
                    }
                }
            }
            SectionLabel("저장된 시나리오");
            foreach(var s in prefs.Scenarios.ToList()) {
                var r=GUILayoutUtility.GetRect(10,S(20),GUILayout.ExpandWidth(true));
                bool on=!draft.External && s.Name==draft.Name;
                if(on)Fill(r,kSel);else if(Over(r))Fill(r,kHover);
                Glyph(new Rect(r.x+S(4),r.y,S(16),r.height),IcChecklist,kDim);
                DrawName(new Rect(r.x+S(hasIcons?22:6),r.y,r.width-S(48),r.height),s.Name,sLabel);
                var del=new Rect(r.xMax-S(22),r.y,S(20),r.height);
                if(IconButton(del,IcTrash,"×","이 시나리오 삭제")){prefs.Scenarios.Remove(s);SavePreferences();}
                else if(Pressed(r)){draft=CopyScenario(s);comparison=null;}
            }
            SectionLabel("예제");
            void Example(string title,System.Action load,bool enabled) {
                var r=GUILayoutUtility.GetRect(10,S(20),GUILayout.ExpandWidth(true));
                if(enabled&&Over(r))Fill(r,kHover);
                Glyph(new Rect(r.x+S(4),r.y,S(16),r.height),IcBulb,enabled?(Color)kWarn:(Color)kDim);
                Text(new Rect(r.x+S(hasIcons?22:6),r.y,r.width-S(26),r.height),Fit(title,sLabel,r.width-S(26)),sLabel,enabled?(Color)kText:(Color)kDim);
                if(enabled&&Pressed(r))load();
            }
            Example("화톳불 3개 생성 후 하나 배치",()=>{
                int bag=EClass.pc.things.Where(t=>t.id=="torch").Sum(t=>t.Num);
                int ground=EClass.pc.pos.Things.Where(t=>t.id=="torch").Sum(t=>t.Num);
                draft=new Scenario{Name="화톳불 생성과 배치",Steps=new List<Step>{
                    new Step{Command="ct.item.create",Values=new[]{"torch","3","","pc"}},
                    new Step{Command="test.place",Values=new[]{"torch"}},
                    new Step{Command="test.bag",Values=new[]{"torch",(bag+2).ToString()}},
                    new Step{Command="test.point",Values=new[]{"torch",(ground+1).ToString()}}}};
            },WorldReady);
            Example("가방과 현재 칸의 화톳불 수량 검사",()=>draft=new Scenario{Name="화톳불 수량 검사",Steps=new List<Step>{
                new Step{Command="test.bag",Values=new[]{"torch",""}},new Step{Command="test.point",Values=new[]{"torch",""}}}},true);
            GUILayout.EndVertical();
            // steps
            GUILayout.BeginVertical(GUILayout.ExpandWidth(true));
            SectionLabel("단계 "+draft.Steps.Count+(running?"   ·   실행 중 "+(stepIndex+1)+" / "+draft.Steps.Count:recording?"   ·   기록 중":""));
            string draftDesc=ScenarioDescription(draft);
            string draftBadge=ScopeBadge(draft.Scope);
            if(draft.External || !string.IsNullOrEmpty(draftDesc) || !string.IsNullOrEmpty(draftBadge)) {
                var meta=GUILayoutUtility.GetRect(10,RH+S(2),GUILayout.ExpandWidth(true));
                float mx=meta.x+S(4);
                if(!string.IsNullOrEmpty(draftBadge)) {
                    float bw=TextWidth(draftBadge,sSmall)+S(8);
                    Text(new Rect(mx,meta.y,bw,meta.height),draftBadge,sSmall,ScopeColor(draft.Scope));
                    mx+=bw;
                }
                if(draft.ReadOnly) {
                    string ro="읽기 전용";
                    float rw=TextWidth(ro,sSmall)+S(10);
                    Text(new Rect(mx,meta.y,rw,meta.height),ro,sSmall,kDim);
                    mx+=rw;
                }
                if(!string.IsNullOrEmpty(draftDesc)) DrawName(new Rect(mx,meta.y,Mathf.Max(S(40),meta.xMax-mx-S(4)),meta.height),draftDesc,sSmall,kDim);
            }
            if(draft.Steps.Count==0)Hint("‘조작 기록’을 켜고 평소처럼 조작하거나, 각 작업 제목 줄의 체크리스트 버튼으로 단계를 추가하세요.");
            for(int i=0;i<draft.Steps.Count;i++) {
                var s=draft.Steps[i];
                var r=GUILayoutUtility.GetRect(10,RH+S(3),GUILayout.ExpandWidth(true));
                if(running&&i==stepIndex)Fill(r,new Color32(52,74,98,255));else if(i%2==1)Fill(r,new Color32(53,53,53,255));
                float w=r.width-S(8),ex=Mathf.Min(S(200),w*0.3f);
                Text(new Rect(r.x+S(4),r.y+1,S(22),RH),(i+1).ToString(),sRight);
                string label=commands.TryGetValue(s.Command,out var c)?c.Label:s.Command+" (없는 작업)";
                float lw=Mathf.Min(TextWidth(label,sLabel)+S(6),w*0.34f);
                Text(new Rect(r.x+S(30),r.y+1,lw,RH),Fit(label,sLabel,lw),sLabel,c==null?(Color)kBad:(Color)kBright);
                string values=string.Join("  /  ",(s.Values??new string[0]).Select(v=>string.IsNullOrEmpty(v)?"–":v));
                string loc=s.Relative
                    ?"   @("+(s.Dx>=0?"+":"")+s.Dx+", "+(s.Dz>=0?"+":"")+s.Dz+")"
                    :(s.Pinned?"   @("+s.X+", "+s.Z+")":"");
                float vw=w-S(30)-lw-ex-S(54);
                if(vw>S(30))Text(new Rect(r.x+S(32)+lw,r.y+1,vw,RH),Fit(values+loc,sSmall,vw),sSmall);
                var field=new Rect(r.xMax-ex-S(50),r.y+1,ex,RH);
                s.Expect=TextBox(field,s.Expect,160);
                if(string.IsNullOrEmpty(s.Expect))Text(new Rect(field.x+S(6),field.y,field.width,RH),"결과에 있어야 할 문구",sDim);
                bool up=IconButton(new Rect(r.xMax-S(46),r.y+1,S(22),RH),IcUp,"↑","위로"),remove=IconButton(new Rect(r.xMax-S(24),r.y+1,S(22),RH),IcClose,"×","단계 삭제");
                if(up&&i>0){draft.Steps[i]=draft.Steps[i-1];draft.Steps[i-1]=s;break;}
                if(remove){draft.Steps.RemoveAt(i);break;}
            }
            if(!string.IsNullOrEmpty(comparison)){SectionLabel("실행 결과 비교");Help(comparison);}
            GUILayout.EndVertical();
            GUILayout.EndHorizontal();
        }
        void CompareReports() {
            try {
                var found=new List<JObject>();
                foreach(string path in Directory.GetFiles(DataDir,"run-*.json").OrderByDescending(s=>s,StringComparer.Ordinal)) {
                    var record=JObject.Parse(File.ReadAllText(path));
                    if((string)record["name"]==draft.Name)found.Add(record);
                    if(found.Count==2)break;
                }
                if(found.Count<2){comparison="같은 이름으로 저장된 실행 결과가 두 개 필요합니다.";return;}
                var a=(JArray)found[1]["steps"];var b=(JArray)found[0]["steps"];
                var lines=new List<string>{"이전 "+found[1]["outcome"]+"  /  최근 "+found[0]["outcome"]};
                for(int i=0;i<Math.Max(a.Count,b.Count);i++){
                    string Read(JArray arr) {if(i>=arr.Count)return "단계 없음";var step=arr[i];return step["command"]+"  "+(step["observed"]??step["error"]);}
                    var old=Read(a);var current=Read(b);
                    lines.Add((i+1)+". "+(old==current?"동일   "+Short(current,120):Short(old,110)+"  →  "+Short(current,110)));
                }
                comparison=string.Join("\n",lines);
            }catch(Exception ex){comparison=ex.GetBaseException().Message;}
        }
        static Scenario CopyScenario(Scenario s) {
            var copy=JsonConvert.DeserializeObject<Scenario>(JsonConvert.SerializeObject(s));
            copy.External=s.External;
            copy.ReadOnly=s.ReadOnly;
            copy.SourcePath=s.SourcePath;
            return copy;
        }
    }
}
