using System;
using System.IO;
using System.Collections;
using System.Linq;
using System.Reflection;
using System.Collections.Generic;
using BepInEx;
using HarmonyLib;
using UnityEngine;

// A separate, explicitly activated QA plugin. Build outside the shipping package.
[BepInPlugin("local.elin.devtools.fixture","Elin Kit QA","1.0.0")]
public sealed class LabFixture : BaseUnityPlugin {
    static string root;
    string mode;
    int step,at;
    int pageScan;
    int craftAttempts;
    object lab;
    Type type;
    float[] frames=new float[90];
    int frameIndex;
    int initialTorch,initialGround,initialCoin;
    long startingBench;
    string travelFrom, floorBefore, medalZone;
    float physicsWait;
    public void Awake() {
        mode=Environment.GetEnvironmentVariable("ELIN_LAB_TEST");
        if(string.IsNullOrEmpty(mode)) {enabled=false; return;}
        root=Environment.GetEnvironmentVariable("ELIN_LAB_FIXTURE");
        if(!Path.IsPathRooted(root)||!File.Exists(Path.Combine(root,"qa.marker")))throw new Exception("Missing isolated fixture");
        var h=new Harmony("local.elin.devtools.fixture");
        foreach(string suffix in new[]{"RootData","RootSave","RootSaveCloud"})
            h.Patch(AccessTools.PropertyGetter(typeof(CorePath),suffix),prefix:new HarmonyMethod(typeof(LabFixture),"Redirect"));
        foreach(string name in new[]{"GetAchievement","ResetAchievement","ResetAllAchievement"})
            h.Patch(AccessTools.Method(typeof(Steam),name),prefix:new HarmonyMethod(typeof(LabFixture),"Skip"));
        h.Patch(AccessTools.Method(typeof(Game),"Load"),finalizer:new HarmonyMethod(typeof(LabFixture),"TraceLoad"));
        Application.runInBackground=true;
        Report("START "+mode+" RootSave="+CorePath.RootSave);
    }
    static bool Skip()=>false;
    static Exception TraceLoad(Exception __exception){if(__exception!=null)File.AppendAllText(Path.Combine(root,"load-error.log"),__exception+"\n");return __exception;}
    static bool Redirect(MethodBase __originalMethod,ref string __result) {
        string sub=__originalMethod.Name=="get_RootData"?"":__originalMethod.Name=="get_RootSave"?"Save":"Cloud Save";
        __result=Path.Combine(root,sub).TrimEnd('/','\\')+"/";return false;
    }
    void Report(string s){File.AppendAllText(Path.Combine(root,mode+".log"),DateTime.Now.ToString("HH:mm:ss")+"  "+s+"\n");}
    object Call(string name,params object[] args)=>AccessTools.Method(type,name).Invoke(lab,args);
    object Field(string key)=>AccessTools.Field(type,key).GetValue(lab);
    void Set(string key,object val)=>AccessTools.Field(type,key).SetValue(lab,val);
    void Cmd(string id, params string[] value) {
        var commands=(IDictionary)Field("commands");
        object cmd=commands[id]??throw new Exception(id+" missing");
        var run=(Func<string[],string>)AccessTools.Field(cmd.GetType(),"Run").GetValue(cmd);
        string result=run(value);Report("CMD "+id+" => "+result);
    }
    void Next(int delay=10){step++;at=Time.frameCount+delay;}
    static void PlantMedal(){var m=ThingGen.Create("medal");EClass._zone.AddCard(m,EClass.pc.pos.Copy());m.SetHidden(true);}
    // The Modding Kit warns when the copied save lists a mod the test player does not run (for
    // example a save made under an older package id). Answer it the way a player continues playing.
    internal static bool DismissMissingModWarning() {
        var dialog=EClass.ui!=null?EClass.ui.GetLayer<Dialog>():null;
        if(!dialog || !dialog.textDetail)return false;
        string probe="es_warn_missing_mods".lang("\u0001");int cut=probe.IndexOf('\u0001');
        string head=(cut>0?probe.Substring(0,cut):"").Trim();
        if(head.Length<4 || !dialog.textDetail.text.Contains(head))return false;
        dialog.Close();return true;
    }
    void Update() {
        if(lab!=null && Input.GetKeyDown(KeyCode.F9))Report("F9 event, panel="+Field("visible"));
        if(Time.realtimeSinceStartup>180){End("FAIL timed out at step "+step);return;}
        if(Time.frameCount<at || !EClass.core || !EClass.core.initialized)return;
        try {
            if(step==0){
                if(!Directory.Exists(Path.Combine(CorePath.RootSave,"fixture")))throw new Exception("Fixture path invalid");
                if(mode!="baseline"){
                    type=AccessTools.TypeByName("HamElinKit.Lab");
                    lab=type==null?null:AccessTools.Field(type,"Instance").GetValue(null);
                    if(lab==null){if(Time.timeSinceLevelLoad>120)throw new Exception("Lab missing");return;}
                    Call("SetVisible",true);Report("TITLE PANEL "+Field("selectedPage"));StartCoroutine(Capture("title"));
                }
                Next(20);return;
            }
            if(step==1){if(mode!="baseline") {Call("SetVisible",false);}
                Game.Load("fixture",false);Next(60);return;}
            if(!EClass.core.IsGameStarted || EClass.game.isLoading)return;
            if(DismissMissingModWarning()){Report("Missing-mod warning dismissed (continue playing)");at=Time.frameCount+10;return;}
            if(mode.StartsWith("interface") && step>=3) {InterfaceChecks();return;}
            if(step==2){frames[frameIndex++]=Time.unscaledDeltaTime*1000f;if(frameIndex<frames.Length)return;
                Report("FRAME mean ms="+frames.Average()+" median="+frames.OrderBy(x=>x).ElementAt(45)+" zone="+EClass._zone.Name);
                if(mode=="baseline"){End("PASS");return;} Next();return;}
            RunChecks();
        }catch(Exception e){End("FAIL "+e.GetBaseException()+"\n"+e);}
    }
    void InterfaceChecks(){
        switch(step){
            case 3:Call("SetVisible",true);Call("Automate","capture|1");Call("Go","content.items");Set("focusCommand","ct.item.create");Next(1600);Report("UI ready");break;
            case 4:if(pageScan==0){
                var catalogs=(IDictionary)Field("catalogs");
                foreach(DictionaryEntry item in catalogs)try{
                    var rows=(IEnumerable)((Delegate)item.Value).DynamicInvoke();
                    Report("INDEX "+item.Key+" "+rows.Cast<object>().Count());
                }catch(Exception e){Report("INDEX FAILED "+item.Key+" "+e.GetBaseException());}
            }
            var pages=(IList)Field("pages");
            if(pageScan>=pages.Count){Call("Go","content.items");Next();return;}
            var page=pages[pageScan++];var id=(string)AccessTools.Field(page.GetType(),"Id").GetValue(page);
            Call("Go",id);Report("PAGE "+id);at=Time.frameCount+3;break;
            case 5:RunScriptStep("setup");Next(45);physicsWait=Time.realtimeSinceStartup;break;
            case 6:
                if(!EClass.player.waitingInput && Time.realtimeSinceStartup-physicsWait<5f)return;
                Report("ACTION STATE "+EClass.scene.actionMode.GetType().Name+"   AI="+EClass.pc.ai.GetType().Name+" idle="+EClass.pc.HasNoGoal+" waiting="+EClass.player.waitingInput+" pause="+EClass.scene.paused+" gamewait="+Game.IsWaiting+" top="+EClass.ui.GetTopLayer()?.name);
                RunScriptStep("uicraft");Next(30);physicsWait=Time.realtimeSinceStartup;break;
            case 7:
                // Crafting the first workbench makes the tutorial fairy speak; end that scene so the craft can settle.
                if(LayerDrama.IsActive() && LayerDrama.Instance.drama?.sequence!=null){Report("Tutorial dialogue ended by the test");LayerDrama.Instance.drama.sequence.Exit();LayerDrama.Instance.Close();at=Time.frameCount+30;return;}
                if(EClass.pc.ai is AI_UseCrafter && Time.realtimeSinceStartup-physicsWait<45f)return;
                Cmd("ct.recipe.result");
                if(EClass.pc.things.List(t=>t.id=="workbench").Sum(t=>(long)t.Num)<=startingBench) {
                    if(++craftAttempts>2)throw new Exception("Workbench output not observed");
                    Report("Craft interrupted in world; retry "+craftAttempts);step=6;at=Time.frameCount+45;physicsWait=Time.realtimeSinceStartup;return;
                }
                End("PASS");break;
        }
    }
    void End(string result){Report(result);enabled=false;Application.Quit();}
    void RunChecks() {
        // Checks selected to exercise the public workflow against a cloned character.
        switch(step) {
            case 3:
                Call("SetVisible",true); Report("HOTKEY "+Field("menuKey"));
                string reason=""; object[] args={reason};bool allowed=(bool)Call("CanWrite",args);
                if(allowed)throw new Exception("Fixture source unexpectedly writable");
                Report("SOURCE gate "+args[0]);Cmd("world.map.info");Cmd("test.bag","torch","");
                Call("Go","content.items");Set("focusCommand","ct.item.create");StartCoroutine(Capture("items"));Next(60);break;
            case 4:
                RunScriptStep("setup");Next(35);break;
            case 5:
                RunScriptStep("clone");Next(35);break;
            case 6:
                RunScriptStep("world");Next(50);break;
            case 7:
                RunScriptStep("verify");Next(220);break;
            case 8:
                RunScriptStep("end");Next(60);break;
            case 9: RunScriptStep("final");Next(50);break;
            case 10: RunScriptStep("after");End("PASS");break;
        }
    }
    IEnumerator Capture(string name){
        yield return null;yield return new WaitForEndOfFrame();
        var prior=RenderTexture.active;
        var texture=new Texture2D(Screen.width,Screen.height,TextureFormat.RGB24,false);
        try{RenderTexture.active=null;texture.ReadPixels(new Rect(0,0,Screen.width,Screen.height),0,0);texture.Apply();
            File.WriteAllBytes(Path.Combine(root,name+".png"),texture.EncodeToPNG());Report("SCREEN "+name);}
        finally{RenderTexture.active=prior;Destroy(texture);}
    }
    void RunScriptStep(string file) {
        string path=Path.Combine(root,file+".txt");
        if(!File.Exists(path))throw new Exception("Missing "+path);
        foreach(var line in File.ReadAllLines(path)){
            if(string.IsNullOrWhiteSpace(line)||line.StartsWith("#"))continue;
            string[] p=line.Split('|'); 
            switch(p[0]){
                case "sandbox":
                    var method=AccessTools.Method(type,"ArmSandbox");
                    var op=Enum.Parse(method.GetParameters()[0].ParameterType,p[1]);
                    method.Invoke(lab,new[]{op});Set("sandboxQueued",op);Report("QUEUE "+p[1]);break;
                case "count":initialTorch=EClass.pc.things.Where(t=>t.id=="torch").Sum(t=>t.Num);initialGround=EClass.pc.pos.Things.Where(t=>t.id=="torch").Sum(t=>t.Num);Report("COUNTS "+initialTorch+"/"+initialGround);break;
                case "checkitems":Cmd("test.bag","torch",(initialTorch+2).ToString());Cmd("test.point","torch",(initialGround+1).ToString());break;
                case "checkreset":Cmd("test.bag","torch",initialTorch.ToString());break;
                case "coin":initialCoin=EClass.pc.GetCurrency();EClass.pc.ModCurrency(37);break;
                case "checkcoin":if(EClass.pc.GetCurrency()!=initialCoin+37)throw new Exception("Unsaved coins missing");Report("UNSAVED progress preserved");break;
                case "floor":
                    var f=EClass.sources.floors.rows.First(t=>t.id>0 && t.id!=EClass.pc.pos.sourceFloor.id);
                    floorBefore=EClass.pc.pos.sourceFloor.id.ToString();Cmd("world.tile.floor",f.id.ToString(),"","0");
                    if(EClass.pc.pos.sourceFloor.id!=f.id)throw new Exception("Floor did not change");Report("FLOOR "+floorBefore+" -> "+f.id);break;
                case "height": {
                    // One command call is one build-mode tick: the center moves by the radius, Shift-style steps flatten at once.
                    var pos=EClass.pc.pos;var hc=pos.cell;int h0=hc.height,top=EClass.setting.maxGenHeight;
                    Cmd("world.tile.height","up","3","0");
                    int raised=hc.height;
                    if(raised!=Math.Min(h0+3,top))throw new Exception("Height did not rise "+h0+" -> "+raised);
                    Cmd("world.tile.height","down","3","0");
                    if(hc.height!=Math.Max(raised-3,0))throw new Exception("Height did not fall "+raised+" -> "+hc.height);
                    Cmd("world.tile.height","up","1","1");
                    Cmd("world.tile.height","flatten","2","1");
                    var uneven=new List<string>();
                    EClass._map.ForeachSphere(pos.x,pos.z,2,q=>{if(q.cell.IsFloorWater==hc.IsFloorWater&&q.cell.height!=hc.height)uneven.Add(q.x+","+q.z);});
                    if(uneven.Count>0)throw new Exception("Flatten left "+string.Join(" ",uneven));
                    bool rejected=false;
                    try{Cmd("world.tile.height","sideways","3","0");}catch(ArgumentException){rejected=true;}
                    if(!rejected)throw new Exception("Unknown height mode accepted");
                    Report("HEIGHT "+h0+" -> "+raised+" -> flat "+hc.height);break;
                }
                case "travel":
                    travelFrom=EClass._zone.uid.ToString();
                    var z=EClass.game.spatials.Zones.First(t=>t.uid!=EClass._zone.uid && t.IsTown && !t.IsClosed && !t.IsInstance);
                    Cmd("world.zone.travel",z.uid.ToString());break;
                case "travelled":if(EClass._zone.uid.ToString()==travelFrom)throw new Exception("Zone unchanged");Report("TRAVELLED "+EClass._zone.Name);break;
                case "medalplant":
                    // Leave a hidden medal behind; after travelling it is read from the saved map of this zone.
                    if(EClass._zone.IsUserZone||EClass._zone.IsRegion){Report("MEDAL plant skipped in "+EClass._zone.Name);break;}
                    PlantMedal();medalZone=EClass._zone.uid.ToString();Report("MEDAL planted in "+EClass._zone.NameWithLevel);break;
                case "medals": {
                    Func<long> bag=()=>EClass.pc.things.List(t=>t.id=="medal").Sum(t=>(long)t.Num);
                    Func<bool> listed=()=>medalZone!=null&&((IList)Field("medalSites")).Cast<object>().Any(s=>((Zone)AccessTools.Field(s.GetType(),"Zone").GetValue(s)).uid.ToString()==medalZone);
                    long start=bag();
                    PlantMedal();
                    Cmd("cheat.medal.list");
                    if(medalZone!=null&&!listed())throw new Exception("Zone with the planted medal is not listed");
                    Cmd("cheat.medal.here");
                    long here=bag();
                    if(here<start+1||EClass._map.things.Any(t=>t.id=="medal"&&t.isHidden))throw new Exception("Hidden medal left on the active map");
                    Cmd("cheat.medal.all");
                    if(medalZone!=null&&bag()<here+1)throw new Exception("Medal from the saved map not collected");
                    Cmd("cheat.medal.list");
                    if(listed())throw new Exception("Saved map still lists a hidden medal");
                    Report("MEDALS "+start+" -> here "+here+" -> all "+bag());break;
                }
                case "checkpage":Report("PAGE "+Field("selectedPage")+"  "+Field("focusCommand"));break;
                case "catalog":Report("CATALOG "+Call("Automate","picker|"+p[1]+"|"));break;
                case "errorlog":Report("LAB STATUS "+Field("status"));break;
                case "combat":
                    var defender=EClass._map.charas.Last(c=>c.id=="putty" && !c.isDead);
                    Cmd("ct.fight.damage",defender.uid.ToString(),"2","");break;
                case "craft":
                    RecipeManager.BuildList();
                    startingBench=EClass.pc.things.List(t=>t.id=="workbench").Sum(t=>(long)t.Num);
                    var src=RecipeManager.list.First(r=>r.id=="workbench" && r.IsQuickCraft);
                    var recipe=Recipe.Create(src);recipe.BuildIngredientList();
                    foreach(var ing in recipe.ingredients.Where(i=>!i.optional)){
                        Report("ING "+ing.id+" / "+ing.IdThing+" × "+ing.req);
                        Cmd("ct.item.create",ing.IdThing,ing.req.ToString(),"","pc");
                    }
                    Cmd("ct.recipe.learn",src.id);Cmd("ct.recipe.inspect",src.id);
                    Cmd("ct.recipe.start",src.id,"1","");break;
                case "spell":
                    var spells=(IEnumerable)((Delegate)((IDictionary)Field("catalogs"))["ct.spells"]).DynamicInvoke();
                    var first=spells.Cast<object>().First();
                    string spellId=(string)AccessTools.Field(first.GetType(),"Id").GetValue(first);
                    Cmd("ct.spell.learn","pc",spellId,"100");break;
                case "scenario":
                    var cmds=(IDictionary)Field("commands");
                    var test=cmds["test.bag"];AccessTools.Field(test.GetType(),"Values").SetValue(test,new[]{"torch",initialTorch.ToString()});
                    Call("AddStep",test);Call("StartRun");break;
                case "succeeded":
                    var report=File.ReadAllText((string)Field("activeReport"));if(!report.Contains("통과"))throw new Exception("Scenario failed");Report("SCENARIO PASS");break;
                case "form":Call("Go","content.items");Set("focusCommand","ct.item.create");break;
                case "capture":StartCoroutine(Capture(p[1]));break;
                case "cmd": Cmd(p[1],p.Skip(2).ToArray());break;
                case "call": Call(p[1],p.Skip(2).Cast<object>().ToArray());Report("CALL "+p[1]);break;
                case "gate": var a=new object[]{""};if(!(bool)Call("CanWrite",a))throw new Exception("Write gate "+a[0]);Report("CLONE "+Game.id+" "+GameIO.pathCurrentSave);break;
                case "shot": ScreenCapture.CaptureScreenshot(Path.Combine(root,p[1]+".png"));break;
                case "save": if(!EClass.game.Save(false,true))throw new Exception("Save failed");Report("SAVE "+Game.id);break;
                case "load": var id=Game.id;Game.Load(id,false);Report("RELOAD "+id);break;
                case "field":Set(p[1],p[2]);break;
                default:throw new Exception("Unknown fixture step");
            }
        }
    }
}
