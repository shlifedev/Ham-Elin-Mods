using System;
using System.IO;
using System.Collections;
using System.Linq;
using System.Reflection;
using BepInEx;
using HarmonyLib;
using UnityEngine;

// Screenshot driver for the editor interface. Runs only in the isolated player that
// UiShots.ps1 prepares; every step goes through Lab.Automate so screens come from real code paths.
[BepInPlugin("local.elin.devtools.uishots","Elin Kit UI shots","1.0.0")]
public sealed class UiFixture : BaseUnityPlugin {
    static string root;
    // The game's own speed level for the run: 1 normal, 2 double, 3 five times (ActionMode.GameSpeeds). Set by UiShots.ps1 -Speed.
    static int speed=1;
    string[] script;
    int line,waitUntil;
    bool busy,loading;
    object lab;
    [System.Runtime.InteropServices.DllImport("user32.dll")] static extern bool PostMessage(IntPtr hwnd,uint msg,IntPtr w,IntPtr l);
    [System.Runtime.InteropServices.DllImport("user32.dll")] static extern uint MapVirtualKey(uint code,uint kind);
    delegate bool EnumProc(IntPtr hwnd,IntPtr l);
    [System.Runtime.InteropServices.DllImport("user32.dll")] static extern bool EnumWindows(EnumProc cb,IntPtr l);
    [System.Runtime.InteropServices.DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr hwnd,out uint pid);
    [System.Runtime.InteropServices.DllImport("user32.dll",CharSet=System.Runtime.InteropServices.CharSet.Unicode)] static extern int GetClassName(IntPtr hwnd,System.Text.StringBuilder name,int max);
    readonly System.Collections.Generic.Queue<Action> pending=new System.Collections.Generic.Queue<Action>();
    IntPtr window;
    IntPtr Window() {
        if(window!=IntPtr.Zero)return window;
        uint me=(uint)System.Diagnostics.Process.GetCurrentProcess().Id;
        EnumWindows((h,l)=>{GetWindowThreadProcessId(h,out uint pid);if(pid!=me)return true;
            var sb=new System.Text.StringBuilder(64);GetClassName(h,sb,64);if(sb.ToString()=="UnityWndClass"){window=h;return false;}return true;},IntPtr.Zero);
        return window;
    }
    // Synthetic input goes through the player's own window procedure, one message per frame.
    void Post(uint msg,int w,int x,int y)=>pending.Enqueue(()=>PostMessage(Window(),msg,(IntPtr)w,(IntPtr)((y<<16)|(x&0xFFFF))));
    void Idle(int frames=1){for(int i=0;i<frames;i++)pending.Enqueue(()=>{});}
    void Mouse(string kind,int x,int y,int x2=0,int y2=0) {
        const uint MOVE=0x200,LDOWN=0x201,LUP=0x202,RDOWN=0x204,RUP=0x205;
        Post(MOVE,0,x,y);Idle(2);
        switch(kind) {
            case "move": break;
            case "click": Post(LDOWN,1,x,y);Idle();Post(LUP,0,x,y);break;
            case "rclick": Post(RDOWN,2,x,y);Idle();Post(RUP,0,x,y);break;
            case "middle": Post(0x207,16,x,y);Idle();Post(0x208,0,x,y);break;
            case "dbl": Post(LDOWN,1,x,y);Idle();Post(LUP,0,x,y);Idle();Post(LDOWN,1,x,y);Idle();Post(LUP,0,x,y);break;
            case "drag":
                Post(LDOWN,1,x,y);Idle();
                for(int i=1;i<=8;i++){Post(MOVE,1,x+(x2-x)*i/8,y+(y2-y)*i/8);Idle();}
                Post(LUP,0,x2,y2);break;
        }
        Idle(2);
    }
    MethodInfo automate;
    Rect PanelBounds(string field)=>(Rect)AccessTools.Field(lab.GetType(),field).GetValue(lab);
    Rect savedFirst,savedSecond;
    ContentConfigInput inputSettings;
    int originUid,rememberedTurns,originPolls;
    Point originPos;
    public void Awake() {
        root=Environment.GetEnvironmentVariable("ELIN_LAB_UISHOTS");
        if(string.IsNullOrEmpty(root)){enabled=false;return;}
        if(!Path.IsPathRooted(root)||!File.Exists(Path.Combine(root,"qa.marker")))throw new Exception("Missing isolated fixture");
        var h=new Harmony("local.elin.devtools.uishots");
        foreach(string suffix in new[]{"RootData","RootSave","RootSaveCloud"})
            h.Patch(AccessTools.PropertyGetter(typeof(CorePath),suffix),prefix:new HarmonyMethod(typeof(UiFixture),nameof(Redirect)));
        foreach(string name in new[]{"GetAchievement","ResetAchievement","ResetAllAchievement"})
            h.Patch(AccessTools.Method(typeof(Steam),name),prefix:new HarmonyMethod(typeof(UiFixture),nameof(Skip)));
        int.TryParse(Environment.GetEnvironmentVariable("ELIN_LAB_SPEED"),out speed);
        Application.runInBackground=true;
        script=File.ReadAllLines(Path.Combine(root,"script.txt")).Where(l=>l.Trim().Length>0&&!l.StartsWith("#")).ToArray();
        Report("START "+script.Length+" steps  save="+CorePath.RootSave);
    }
    static bool Skip()=>false;
    static bool Redirect(MethodBase __originalMethod,ref string __result) {
        string sub=__originalMethod.Name=="get_RootData"?"":__originalMethod.Name=="get_RootSave"?"Save":"Cloud Save";
        __result=Path.Combine(root,sub).TrimEnd('/','\\')+"/";return false;
    }
    static void Report(string s){File.AppendAllText(Path.Combine(root,"ui.log"),DateTime.Now.ToString("HH:mm:ss")+"  "+s+"\n");}
    // The Modding Kit warns when the copied save lists a mod the test player does not run (for
    // example a save made under an older package id). Answer it the way a player continues playing.
    static bool DismissMissingModWarning() {
        var dialog=EClass.ui!=null?EClass.ui.GetLayer<Dialog>():null;
        if(!dialog || !dialog.textDetail)return false;
        string probe="es_warn_missing_mods".lang("\u0001");int cut=probe.IndexOf('\u0001');
        string head=(cut>0?probe.Substring(0,cut):"").Trim();
        if(head.Length<4 || !dialog.textDetail.text.Contains(head))return false;
        dialog.Close();return true;
    }
    void End(string result){Report(result);enabled=false;Application.Quit();}
    void Update() {
        if(Time.realtimeSinceStartup>420){End("FAIL timed out at line "+line);return;}
        if(pending.Count>0){pending.Dequeue()();return;}
        if(busy||Time.frameCount<waitUntil||!EClass.core||!EClass.core.initialized)return;
        try {
            if(lab==null) {
                var type=AccessTools.TypeByName("HamElinKit.Lab");
                lab=type==null?null:AccessTools.Field(type,"Instance").GetValue(null);
                if(lab==null)return;
                automate=AccessTools.Method(type,"Automate");
                if(automate==null)throw new Exception("Lab.Automate missing");
                waitUntil=Time.frameCount+30;return;
            }
            if(loading) {
                if(!EClass.core.IsGameStarted||EClass.game.isLoading||EClass.game.activeZone?.map==null)return;
                loading=false;waitUntil=Time.frameCount+90;if(speed>1)EClass.game.gameSpeedIndex=Mathf.Min(speed,ActionMode.GameSpeeds.Length-1);Report("WORLD "+EClass._zone.Name+(speed>1?"  speed x"+ActionMode.GameSpeeds[EClass.game.gameSpeedIndex]:""));return;
            }
            if(EClass.core.IsGameStarted && DismissMissingModWarning()){Report("Missing-mod warning dismissed (continue playing)");waitUntil=Time.frameCount+10;return;}
            if(line>=script.Length){End("PASS");return;}
            string step=script[line++];var p=step.Split('|');
            switch(p[0]) {
                case "wait": waitUntil=Time.frameCount+int.Parse(p[1]);break;
                // stay ends the script and leaves the player open for hand testing (scripts/qa/Play.ps1).
                case "stay": Report("STAY");enabled=false;return;
                case "load": Game.Load("fixture",false);loading=true;waitUntil=Time.frameCount+30;break;
                case "language": EClass.core.SetLang(p[1]);break;
                case "reload-kit-prefs": {
                    var prefs=AccessTools.Field(lab.GetType(),"prefs").GetValue(lab);
                    AccessTools.Field(prefs.GetType(),"LanguageOverride").SetValue(prefs,null);
                    AccessTools.Method(lab.GetType(),"ReadPreferences").Invoke(lab,null);
                    break;
                }
                case "assert-kit-language": {
                    var prefs=AccessTools.Field(lab.GetType(),"prefs").GetValue(lab);
                    var setting=(string)AccessTools.Field(prefs.GetType(),"LanguageOverride").GetValue(prefs)??"auto";
                    var code=(string)AccessTools.PropertyGetter(AccessTools.TypeByName("HamElinKit.KitText"),"Code").Invoke(null,null);
                    if(setting!=p[1] || code!=p[2] || Lang.langCode!=p[3])throw new Exception("Selected "+setting+", kit "+code+", game "+Lang.langCode);
                    break;
                }
                case "assert-language-packs": {
                    var type=AccessTools.TypeByName("HamElinKit.KitText");
                    var choose=AccessTools.Method(type,"SelectLanguage");var display=AccessTools.Method(type,"Display");
                    foreach(string example in new[]{"DE:Werkzeuge","ES:Herramientas","FR:Outils","PTBR:Ferramentas","RU:Инструменты","TR:Araçlar","VN:Công cụ","ZHTW:工具","custom-lang:Tools"}){
                        var parts=example.Split(':');choose.Invoke(null,new object[]{parts[0]});
                        if((string)display.Invoke(null,new object[]{"도구"})!=parts[1])throw new Exception("Catalog "+example);
                    }
                    choose.Invoke(null,new object[]{Lang.langCode});
                    Report("Community catalogs and English fallback loaded");break;
                }
                case "assert-text": {
                    var type=AccessTools.TypeByName("HamElinKit.KitText");
                    string value=(string)AccessTools.Method(type,"Display").Invoke(null,new object[]{p[1]});
                    if(value!=p[2])throw new Exception("UI text: "+p[1]+" -> "+value+" (expected "+p[2]+")");
                    Report("LANG "+Lang.langCode+"  "+p[1]+" -> "+value);break;
                }
                // The Ham mods share one submenu of the system menu. open-ham-menu unfolds it, and
                // click-kit-entry clicks Elin Kit inside it.
                case "open-ham-menu":
                case "click-kit-entry": {
                    var menu=EClass.ui.contextMenu.currentMenu;
                    var ham=menu?menu.GetComponentsInChildren<UIContextMenuPopper>(true).FirstOrDefault(x=>x.id=="Ham" && ReferenceEquals(x.parent,menu) && x.menu):null;
                    if(!ham)throw new Exception("Missing Ham submenu in the system menu");
                    if(p[0]=="open-ham-menu"){ham.Pop();break;}
                    var row=ham.menu.GetComponentsInChildren<UIContextMenuItem>(true).SingleOrDefault(i=>i.textName.text=="Elin Kit");
                    if(!row)throw new Exception("Missing Elin Kit entry under Ham in the system menu");
                    row.button.onClick.Invoke();break;
                }
                case "input-settings": {
                    var config=EClass.ui.AddLayer<LayerConfig>();
                    inputSettings=(ContentConfigInput)config.windows[0].SwitchContent(3);
                    break;
                }
                case "pick-kit-key": {
                    var row=inputSettings.listMenu.GetComponentsInChildren<ItemKeymap>().Single(i=>i.text.text=="Elin Kit");
                    row.buttonKey.onClick.Invoke();break;
                }
                case "scroll-to-kit-key": {
                    var row=inputSettings.listMenu.GetComponentsInChildren<ItemKeymap>().Single(i=>i.text.text=="Elin Kit");
                    foreach(var scroll in row.GetComponentsInParent<UnityEngine.UI.ScrollRect>()) {
                        if(!scroll.vertical || !scroll.content)continue;
                        Canvas.ForceUpdateCanvases();
                        var viewport=scroll.viewport?scroll.viewport:(RectTransform)scroll.transform;
                        var bounds=RectTransformUtility.CalculateRelativeRectTransformBounds(viewport,scroll.content);
                        var item=RectTransformUtility.CalculateRelativeRectTransformBounds(viewport,row.transform);
                        float hidden=bounds.size.y-viewport.rect.height;
                        if(hidden>0)scroll.verticalNormalizedPosition=Mathf.Clamp01(scroll.verticalNormalizedPosition+(item.center.y-viewport.rect.center.y)/hidden);
                    }
                    break;
                }
                case "assert-binding": {
                    var key=(KeyCode)AccessTools.Field(lab.GetType(),"menuKey").GetValue(lab);
                    if(key.ToString()!=p[1])throw new Exception("Menu key: "+key);
                    Report("KEY "+key);break;
                }
                case "assert-kit-visible": {
                    bool shown=(bool)AccessTools.Field(lab.GetType(),"visible").GetValue(lab);
                    if(shown!=(p[1]=="1"))throw new Exception("Kit visible="+shown);
                    break;
                }
                case "close-layer": EClass.ui.GetTopLayer().Close();break;
                // widget-off|id closes a widget of the game's screen, such as QuestTracker, whose text would stand
                // beside a window in a capture.
                case "widget-off": {
                    var widget=EClass.ui.widgets.GetWidget(p[1]);
                    if(widget==null)throw new Exception("No widget "+p[1]+" is shown");
                    EClass.ui.widgets.DeactivateWidget(widget);
                    Report("WIDGET OFF "+p[1]);break;
                }
                // call|Namespace.Type|Method|argument: a public static string Method(string) of another mod under test.
                case "call": {
                    var type=AccessTools.TypeByName(p[1]);
                    var method=type==null?null:AccessTools.Method(type,p[2],new[]{typeof(string)});
                    if(method==null)throw new Exception("Missing "+p[1]+"."+p[2]+"(string)");
                    string answer;
                    try { answer=(string)method.Invoke(null,new object[]{string.Join("|",p.Skip(3))}); }
                    catch(TargetInvocationException e) { answer="ERROR "+e.InnerException; }
                    Report(step+"  =>  "+answer);
                    waitUntil=Time.frameCount+3;break;
                }
                // until|Namespace.Type|Method|argument|text|maxFrames: the same call every 10 frames until its answer
                // contains the text, such as a job that ends, for a recording that should stop with it.
                case "until": {
                    var type=AccessTools.TypeByName(p[1]);
                    var method=type==null?null:AccessTools.Method(type,p[2],new[]{typeof(string)});
                    if(method==null)throw new Exception("Missing "+p[1]+"."+p[2]+"(string)");
                    string want=p[p.Length-2];int max=int.Parse(p[p.Length-1]);
                    string answer=(string)method.Invoke(null,new object[]{string.Join("|",p.Skip(3).Take(p.Length-5))});
                    if(answer!=null&&answer.Contains(want)){Report(step+"  =>  "+answer+"  after "+untilFrames+" frames");untilFrames=0;break;}
                    if(untilFrames>=max){Report(step+"  =>  ERROR not reached after "+untilFrames+" frames: "+answer);untilFrames=0;break;}
                    untilFrames+=10;line--;waitUntil=Time.frameCount+10;break;
                }
                // place|thingId|dx|dz installs a thing next to the player; give|thingId|count adds items to the backpack.
                case "place": {
                    var thing=ThingGen.Create(p[1]);
                    var at=new Point(EClass.pc.pos.x+int.Parse(p[2]),EClass.pc.pos.z+int.Parse(p[3]));
                    EClass._zone.AddCard(thing,at).Install();
                    Report("PLACED "+thing.Name+" at "+at);break;
                }
                case "give": {
                    var thing=ThingGen.Create(p[1]).SetNum(int.Parse(p[2]));
                    EClass.pc.AddThing(thing);
                    Report("GAVE "+thing.Name);break;
                }
                // zone|zoneId moves the player into a local map of the save copy; without an id, into the first owned base.
                case "zone": {
                    Zone target=null;
                    foreach(var spatial in EClass.game.spatials.map.Values) {
                        var z=spatial as Zone;
                        if(z==null||z.IsRegion||z.IsClosed||z.IsInstance||z.id=="somewhere")continue;
                        if(p.Length>1&&p[1].Length>0?z.id==p[1]:z.IsPCFaction){target=z;break;}
                    }
                    if(target==null)throw new Exception("No zone "+(p.Length>1?p[1]:"owned by the player"));
                    EClass.pc.MoveZone(target);
                    Report("ZONE "+target.Name+" ("+target.id+")");
                    waitUntil=Time.frameCount+90;break;
                }
                // enclose|dx|dz puts solid blocks on the eight cells around a cell, so nothing can walk to it.
                case "enclose": {
                    var block=EClass.sources.blocks.rows.First(r=>r.id>0&&r.tileType.IsFullBlock);
                    int mat=EClass.sources.materials.alias["granite"].id;
                    int cx=EClass.pc.pos.x+int.Parse(p[1]),cz=EClass.pc.pos.z+int.Parse(p[2]);
                    for(int x=cx-1;x<=cx+1;x++)for(int z=cz-1;z<=cz+1;z++)
                        if(x!=cx||z!=cz)EClass._map.SetBlock(x,z,mat,block.id);
                    Report("ENCLOSED ("+cx+", "+cz+") with "+block.GetName());break;
                }
                case "zones": {
                    Report("ZONES "+string.Join(", ",EClass.game.spatials.map.Values.OfType<Zone>().Where(z=>!z.IsRegion).Select(z=>z.id+(z.IsPCFaction?"*":"")).Distinct()));
                    break;
                }
                case "set-pc": {
                    switch(p[1]) {
                        case "stamina": EClass.pc.stamina.value=int.Parse(p[2]);break;
                        case "hp": EClass.pc.hp=int.Parse(p[2]);break;
                        default: throw new Exception("Unknown PC value "+p[1]);
                    }
                    break;
                }
                case "shot": busy=true;StartCoroutine(Capture(p[1]));break;
                // record|name|fps|x|y|w|h captures a part of the screen (x, y from the top left) while the
                // next steps run, until record-stop. The frames go raw to name.rgb and their size to
                // name.txt; scripts/qa/Clip.ps1 turns them into a video.
                case "record": {
                    if(recording)throw new Exception("Already recording "+recName);
                    int x=int.Parse(p[3]),y=int.Parse(p[4]),w=int.Parse(p[5]),h=int.Parse(p[6]);
                    if(x<0||y<0||w<=0||h<=0||x+w>Screen.width||y+h>Screen.height)throw new Exception("Record area outside the screen "+Screen.width+"x"+Screen.height);
                    recName=p[1];recording=true;recFrames=0;
                    recFile=new FileStream(Path.Combine(root,recName+".rgb"),FileMode.Create,FileAccess.Write,FileShare.None,1<<20);
                    StartCoroutine(Record(new Rect(x,Screen.height-y-h,w,h),float.Parse(p[2],System.Globalization.CultureInfo.InvariantCulture)));
                    Report("RECORD "+recName+"  "+w+"x"+h+" at "+x+","+y);break;
                }
                case "record-stop": {
                    if(!recording)throw new Exception("Not recording");
                    recording=false;busy=true;break;
                }
                case "mouse": Mouse(p[1],int.Parse(p[2]),int.Parse(p[3]),p.Length>4?int.Parse(p[4]):0,p.Length>5?int.Parse(p[5]):0);break;
                case "key": {
                    int vk=int.Parse(p[1]),flags=1|((int)MapVirtualKey((uint)vk,0)<<16);
                    pending.Enqueue(()=>PostMessage(Window(),0x100,(IntPtr)vk,(IntPtr)flags));Idle(3);
                    pending.Enqueue(()=>PostMessage(Window(),0x101,(IntPtr)vk,(IntPtr)(flags|unchecked((int)0xc0000000))));Idle(3);break;
                }
                case "system-menu": HotItemContext.Show("system",new Vector2(Screen.width*.45f,Screen.height*.6f));break;
                case "mousepos": Report("mousepos  "+Input.mousePosition+"  focused="+Application.isFocused);break;
                case "gesture": {
                    int[] PointFor(string spec) => ((string)automate.Invoke(lab,new object[]{"dockpoint|"+spec.Replace(':','|')})).Split(',').Select(int.Parse).ToArray();
                    var from=PointFor(p[2]);var to=p.Length>3?PointFor(p[3]):from;
                    Report(step+" "+string.Join(",",from)+" -> "+string.Join(",",to));
                    Mouse(p[1],from[0],from[1],to[0],to[1]);break;
                }
                case "remember-origin": originUid=EClass._zone.uid;originPos=EClass.pc.pos.Copy();break;
                case "assert-side-layout": {
                    var first=PanelBounds("primaryRect");var second=PanelBounds("secondaryRect");var map=PanelBounds("viewRect");
                    bool stacked=p[1]=="rows";
                    bool meet=stacked?first.x==second.x && first.width==second.width && first.yMax==second.y:
                        first.y==second.y && first.height==second.height && first.xMax==second.x;
                    if(!meet || first.width<=0 || second.width<=0 || map.width<=0 || second.xMax!=map.x)
                        throw new Exception("Layout "+p[1]+" first="+first+" second="+second+" map="+map);
                    break;
                }
                case "remember-columns": savedFirst=PanelBounds("primaryRect");savedSecond=PanelBounds("secondaryRect");break;
                case "assert-column-delta": {
                    var first=PanelBounds("primaryRect");var second=PanelBounds("secondaryRect");
                    int delta=int.Parse(p[1]);
                    if(Mathf.Abs(first.width-savedFirst.width-delta)>1 || Mathf.Abs(second.width-savedSecond.width+delta)>1)
                        throw new Exception("Column resize "+savedFirst+" / "+savedSecond+" -> "+first+" / "+second);
                    Report("Column widths "+first.width+" / "+second.width);
                    break;
                }
                case "roundtrip-layout":
                    foreach(var method in new[]{"SavePreferences","ResetDockLayout","ReadPreferences"})
                        AccessTools.Method(lab.GetType(),method).Invoke(lab,null);
                    break;
                case "save-fixture":
                    if(Game.id!="fixture" || !EClass.game.Save(false,true))throw new Exception("Fixture save failed");
                    break;
                case "assert-origin":
                    if(EClass._zone.uid!=originUid || !EClass.pc.pos.Equals(originPos)) {
                        // The return loads the departure map from disk over several frames; poll instead of a fixed wait.
                        if(++originPolls<600){line--;waitUntil=Time.frameCount+1;break;}
                        throw new Exception("Return did not restore the departure position: "+EClass.pc.pos+" / "+originPos);
                    }
                    Report("ORIGIN restored after "+originPolls+" polls");originPolls=0;
                    break;
                case "assert-flat": {
                    var map=EClass._map;
                    if(!EClass._zone.IsInstance || map.bounds.Width!=41 || map.bounds.Height!=41)throw new Exception("Unexpected test field");
                    for(int x=map.bounds.x;x<=map.bounds.maxX;x++)for(int z=map.bounds.z;z<=map.bounds.maxZ;z++) {
                        var c=map.cells[x,z];
                        if(c.height!=0 || c._floor!=40 || c.HasBlock || c.obj!=0)throw new Exception("Uneven or occupied terrain at "+x+","+z);
                    }
                    break;
                }
                case "wall-brush": {
                    var wall=EClass.sources.blocks.rows.First(r=>r.id>0 && r.tileType.IsWall);
                    automate.Invoke(lab,new object[]{"asset|block|"+wall.id});
                    Report("wall brush "+wall.id+" "+wall.GetName());break;
                }
                case "assert-wall": {
                    var c=EClass._map.cells[EClass.pc.pos.x+int.Parse(p[1]),EClass.pc.pos.z+int.Parse(p[2])];
                    int expected=int.Parse(p[3]);
                    if(expected<0 ? c.HasBlock : !c.HasBlock || c.blockDir!=expected)throw new Exception("Wrong wall at "+step+" actual="+c._block+"/"+c.blockDir);
                    break;
                }
                case "assert-living":
                    if(EClass.pc.isDead || EClass._map.charas.Count(c=>c.id==p[1] && c.IsAliveInCurrentZone)!=int.Parse(p[2]))throw new Exception("Wrong survivors: "+step);
                    break;
                case "assert-rule": {
                    var field=typeof(CoreDebug).GetField(p[1]);
                    if(field==null || field.FieldType!=typeof(bool))throw new Exception("No CoreDebug switch "+p[1]);
                    bool on=(bool)field.GetValue(EClass.core.debug);
                    if(on!=(p[2]=="1"))throw new Exception("Rule "+p[1]+"="+on);
                    Report("RULE "+p[1]+" "+on);break;
                }
                case "assert-status": {
                    string status=(string)AccessTools.Field(lab.GetType(),"status").GetValue(lab);
                    if(status==null || !status.Contains(p[1]))throw new Exception("Status: "+status+" (expected "+p[1]+")");
                    break;
                }
                case "assert-pc": {
                    var pc=EClass.pc;int actual;
                    switch(p[1]) {
                        case "karma": actual=EClass.player.karma;break;
                        case "fame": actual=EClass.player.fame;break;
                        case "feat": actual=pc.feat;break;
                        case "sleepiness": actual=pc.sleepiness.value;break;
                        case "hungerphase": actual=pc.hunger.GetPhase();break;
                        case "corruption": actual=pc.corruption;break;
                        default: throw new Exception("Unknown PC value "+p[1]);
                    }
                    if(actual!=int.Parse(p[2]))throw new Exception("PC "+p[1]+"="+actual+" (expected "+p[2]+")");
                    Report("PC "+p[1]+" "+actual);break;
                }
                case "end-drama":
                    // Game tutorials (for example the first fame gain) open a scene that holds back zone travel.
                    if(LayerDrama.IsActive() && LayerDrama.Instance.drama?.sequence!=null) {
                        LayerDrama.Instance.drama.sequence.Exit();LayerDrama.Instance.Close();
                        Report("DRAMA ended by the test");originPolls=0;waitUntil=Time.frameCount+30;break;
                    }
                    if(++originPolls<int.Parse(p[1])){line--;waitUntil=Time.frameCount+1;break;}
                    Report("DRAMA none");originPolls=0;break;
                case "remember-turns": rememberedTurns=EClass.player.stats.turns;break;
                case "assert-turns": {
                    int passed=EClass.player.stats.turns-rememberedTurns;
                    if(passed<int.Parse(p[1]))throw new Exception("Turns passed "+passed+" (expected at least "+p[1]+")");
                    Report("TURNS "+passed);break;
                }
                case "assert-meter": {
                    long total=(long)AccessTools.Field(lab.GetType(),"meterTotal").GetValue(lab);
                    if(total<long.Parse(p[1]))throw new Exception("Meter total "+total+" (expected at least "+p[1]+")");
                    Report("METER "+total);break;
                }
                case "plant-medal": {
                    var medal=ThingGen.Create("medal");EClass._zone.AddCard(medal,EClass.pc.pos.Copy());medal.SetHidden(true);
                    Report("MEDAL planted in "+EClass._zone.NameWithLevel);break;
                }
                default:
                    string result;
                    try { result=(string)automate.Invoke(lab,new object[]{step}); }
                    catch(TargetInvocationException e) { result="ERROR "+e.InnerException; }
                    Report(step+"  =>  "+result);
                    waitUntil=Time.frameCount+3;break;
            }
        } catch(Exception e) { End("FAIL "+e); }
    }
    IEnumerator Capture(string name) {
        yield return null;yield return null;yield return new WaitForEndOfFrame();
        var prior=RenderTexture.active;
        var texture=new Texture2D(Screen.width,Screen.height,TextureFormat.RGB24,false);
        try {
            RenderTexture.active=null;texture.ReadPixels(new Rect(0,0,Screen.width,Screen.height),0,0);texture.Apply();
            File.WriteAllBytes(Path.Combine(root,name+".png"),texture.EncodeToPNG());Report("SHOT "+name+"  "+Screen.width+"x"+Screen.height);
        } finally { RenderTexture.active=prior;Destroy(texture);busy=false; }
    }
    int untilFrames;
    bool recording;
    string recName;
    FileStream recFile;
    int recFrames;
    // One frame every 1/fps seconds of real time, read at the end of the frame so the interface is in it.
    // The rows come bottom up, as ReadPixels gives them.
    IEnumerator Record(Rect area,float fps) {
        var texture=new Texture2D((int)area.width,(int)area.height,TextureFormat.RGB24,false);
        var end=new WaitForEndOfFrame();
        float next=0;
        try {
            while(recording) {
                yield return end;
                float now=Time.unscaledTime;
                if(now<next)continue;
                next=next==0||next+1/fps<now?now+1/fps:next+1/fps;
                var prior=RenderTexture.active;
                RenderTexture.active=null;texture.ReadPixels(area,0,0,false);RenderTexture.active=prior;
                var bytes=texture.GetRawTextureData();recFile.Write(bytes,0,bytes.Length);recFrames++;
            }
        } finally {
            recFile.Dispose();Destroy(texture);
            File.WriteAllText(Path.Combine(root,recName+".txt"),(int)area.width+" "+(int)area.height+" "+fps.ToString(System.Globalization.CultureInfo.InvariantCulture)+" "+recFrames);
            Report("RECORDED "+recName+"  "+recFrames+" frames");
            busy=false;
        }
    }
}
