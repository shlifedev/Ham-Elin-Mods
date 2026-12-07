using System;
using System.IO;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using BepInEx.Configuration;
using HarmonyLib;
using UnityEngine;
using UnityEngine.EventSystems;

namespace HamElinKit {
    // Input ownership. The editor takes everything while the pointer is over a dock, a popup or
    // a focused text field; over the game view it takes only the left and right mouse buttons
    // (unless the pass-through tool is active), so keyboard movement and camera control keep working.
    public sealed partial class Lab {
        Harmony harmony;
        ConfigEntry<KeyCode> preferredKey;
        ConfigEntry<bool> explicitKey;
        KeyCode menuKey;
        Dialog bindingDialog;
        readonly HashSet<KeyCode> externalKeys=new HashSet<KeyCode>();
        IMECompositionMode savedIme;
        bool inputHeld, keyInitialized, capFull, capMouse;
        int nextMenuCheck;
        static readonly KeyCode[] keyOrder={KeyCode.F9,KeyCode.F10,KeyCode.F8,KeyCode.F5,KeyCode.F4,KeyCode.F3,KeyCode.F2,KeyCode.F1,KeyCode.F6,KeyCode.F7,KeyCode.F11,KeyCode.F12,KeyCode.BackQuote};
        internal static bool Capturing => Instance && (Instance.capFull || Time.frameCount <= Instance.swallowThrough);
        internal static bool MouseOwned => Instance && (Instance.capFull || Instance.capMouse || Time.frameCount <= Instance.swallowThrough);
        void InitInput() {
            preferredKey=Config.Bind("Input","Toggle",KeyCode.F9,"Set in the settings window of the Ham mods (Esc menu, Ham) or in Elin's Settings > Input > Elin Kit. None disables the shortcut.");
            explicitKey=Config.Bind("Input","FixedToggle",false,"Keep a shortcut chosen in game. A conflicting key can be changed from the Esc menu.");
            ReadExternalKeys();
            harmony=new Harmony("local.elin.devtools");
            // Every target here is listed in mods/HamElinKit/touchpoints.json. A game update may rename one;
            // the tool must still load, so a failed hook is recorded instead of thrown.
            PatchInput(typeof(ActionMode),"UpdateInput",nameof(AllowActionInput),null);
            PatchInput(typeof(UI),"UpdateInput",nameof(AllowInput),null);
            PatchInput(typeof(BaseTileSelector),"OnUpdate",nameof(AllowInput),null);
            PatchInput(typeof(CoreDebug),"UpdateAlways",nameof(AllowInput),null);
            PatchInput(typeof(WidgetCodex),"Update",nameof(AllowInput),null);
            PatchInput(typeof(StandaloneInputModule),"Process",nameof(AllowPointer),null);
            PatchInput(typeof(EInput),"Update",null,nameof(ConsumeInput));
            PatchInput(typeof(UIContextMenuManager),"Create",null,nameof(AddSystemMenuEntry));
            PatchInput(typeof(ContentConfigInput),"OnInstantiate",null,nameof(AddInputSetting));
            // Not input: the rule switches of the cheats tab must be off before another save loads.
            PatchInput(typeof(Game),"Kill",nameof(ResetRulesOnKill),null);
            // Not input either, and kept out of the all-or-none save hooks: it only labels the clone.
            PatchInput(typeof(GameIO),"WriteGame",null,nameof(MarkCloneIndex));
            InitGuide();
            foreach(string problem in patchProblems)Logger.LogWarning("입력 연결 실패  "+problem);
            HamShared.HamLog.Guard("settings page",RegisterOptions);
        }
        // The id of Elin Kit in the settings window the Ham mods share.
        const string OptionsId="ham.elinkit";
        // Elin Kit's page in that window (shared/HamOptions): a button that opens the kit, and its
        // shortcut. The row asks for the key with the dialog the game's own input settings use, so
        // a key that is taken is refused here as it is there, and both places show the same key.
        void RegisterOptions() {
            Func<string> open=()=>KitText.Display("Elin Kit 열기");
            HamShared.HamOptions.Mod(OptionsId,()=>"Elin Kit").Page("general",()=>"Elin Kit")
                .Button(open,()=>{
                    // The kit opens on the next frame, when the settings window is gone.
                    HamShared.HamOptions.Close();
                    EClass.core.actionsNextFrame.Add(()=>{if(Instance)Instance.SetVisible(true);});
                })
                .Header(()=>KitText.Display("단축키"))
                .Key(open,()=>HamShared.HamKeys.Name(menuKey),()=>PickBinding(),()=>{
                    preferredKey.Value=(KeyCode)preferredKey.DefaultValue;explicitKey.Value=false;RefreshMenuKey();
                })
                .Hint(()=>KitText.Display("게임과 다른 모드가 이미 쓰는 키는 고를 수 없습니다."));
        }
        // Elin Kit stands in the submenu the Ham mods share in the Esc menu: Ham > Elin Kit, after
        // the entry of the settings window.
        static void AddSystemMenuEntry(string menuName,UIContextMenu __result) {
            if(menuName!=HamShared.HamMenu.SystemMenu || !__result || !Instance)return;
            try {
                HamShared.HamOptions.Door(__result);
                Guide.Door(__result);
                HamShared.HamMenu.In(__result).AddButton("Elin Kit",()=>Instance.SetVisible(true));
            }
            catch(Exception ex) { Instance.Logger.LogWarning("System menu entry failed: "+ex.GetBaseException().Message); }
        }
        static void AddInputSetting(ContentConfigInput __instance) {
            var list=__instance.listMenu;
            if(!Instance || !(list.callbacks is UIList.Callback<EInput.KeyMap,ItemKeymap> callbacks))return;
            var entry=new EInput.KeyMap();
            var drawGameRow=callbacks.onInstantiate;
            callbacks.onList+=mode=>list.Add(entry);
            callbacks.onInstantiate=(key,row)=>{
                if(key!=entry){drawGameRow(key,row);return;}
                row.text.text="Elin Kit";
                row.buttonKey.mainText.text=Instance.menuKey==KeyCode.None?KitText.Display("없음"):Instance.menuKey.ToString();
                row.buttonKey.SetOnClick(()=>Instance.PickBinding(()=>{if(list)list.List();}));
            };
            list.List();
        }
        void PickBinding(Action refresh=null) {
            if(bindingDialog)return;
            bool reopen=visible;
            if(reopen)SetVisible(false);
            var pick=new EInput.KeyMap{action=EAction.None,key=menuKey};
            var original=pick.key;
            bindingDialog=Dialog.Keymap(pick);
            bindingDialog.textDetail.SetText("Elin Kit — "+KitText.Display("사용할 키를 누르세요. Esc로 취소합니다."));
            bindingDialog.SetOnKill(()=>{
                bindingDialog=null;
                bool conflict=pick.key!=original && pick.key!=KeyCode.None && !KeyFree(pick.key);
                if(pick.key!=original && !conflict){preferredKey.Value=pick.key;explicitKey.Value=true;RefreshMenuKey();}
                swallowThrough=Time.frameCount+1;
                if(reopen)SetVisible(true);
                refresh?.Invoke();
                if(conflict){
                    if(reopen)OpenDialog("단축키 선택","사용 중인 키입니다. 다른 키를 선택하세요.",new MenuItem(null,"확인",null));
                    else Dialog.Ok(KitText.Display("사용 중인 키입니다. 다른 키를 선택하세요."));
                }
            });
        }
        readonly List<string> patchProblems=new List<string>();
        int patchCount;
        // The kit keeps its own list of failed patches, in Korean, because the self test shows it.
        void PatchInput(Type type,string name,string prefix,string postfix) {
            var error=HamShared.HamHooks.TryPatch(harmony,type,name,typeof(Lab),prefix,postfix);
            if(error==null)patchCount++;
            else if(error is MissingMethodException)patchProblems.Add(type.Name+"."+name+" 메서드가 없습니다");
            else patchProblems.Add(type.Name+"."+name+" · "+error.GetBaseException().Message);
        }
        // The guide window (shared/HamMarkdown): its font hook and the pages beside the DLL. The hook
        // goes through HamHooks.Patch inside the shared unit, so a failure it records there is copied
        // into the kit's own list for the self test, and the kit still starts.
        void InitGuide() {
            int failed=HamShared.HamHooks.Failures.Count;
            HamShared.HamLog.Guard("guide",()=>{
                HamShared.HamMarkdown.Patch(harmony);
                Guide.Init();
            });
            var failures=HamShared.HamHooks.Failures;
            if(failures.Count==failed)patchCount++;
            for(int i=failed;i<failures.Count;i++)patchProblems.Add(failures[i]+" · 가이드 창 글꼴을 연결하지 못했습니다");
        }
        static bool AllowInput() => !Capturing;
        static bool AllowPointer() => !MouseOwned;
        static bool AllowActionInput(ActionMode __instance) {
            if(!Capturing)return true;
            // Adventure mode advances queued AI and establishes waitingInput in the same method as input.
            // Let that method tick only between physical events, after EInput has consumed pending input.
            if(__instance is AM_Adv adv && Instance.WorldReady && !Input.anyKey && Input.mouseScrollDelta==Vector2.zero
                && !EClass.ui.IsPauseGame && !Game.IsWaiting && EClass.pc.currentZone==EClass._zone
                && (!EClass.player.waitingInput || !EClass.pc.HasNoGoal || EClass.player.willEndTurn)) {
                adv.OnUpdateInput();
            }
            return false;
        }
        static void ConsumeInput() {
            if(Capturing) EInput.Consume(true,2);
            else if(Instance && Instance.capMouse) { EInput.leftMouse.Consume(); EInput.rightMouse.Consume(); }
        }
        void ReadExternalKeys() {
            externalKeys.Clear(); externalKeys.Add(KeyCode.F12);
            try {
                foreach(string file in Directory.GetFiles(BepInEx.Paths.ConfigPath,"*.cfg",SearchOption.AllDirectories)) {
                    if(string.Equals(Path.GetFileName(file),"local.elin.devtools.cfg",StringComparison.OrdinalIgnoreCase)) continue;
                    bool keySetting=false;
                    foreach(string line in File.ReadLines(file)) {
                        if(line.StartsWith("# Setting type:",StringComparison.Ordinal)){
                            keySetting=line.EndsWith("KeyCode",StringComparison.Ordinal)||line.EndsWith("KeyboardShortcut",StringComparison.Ordinal);
                            continue;
                        }
                        if(line.TrimStart().StartsWith("#") || !line.Contains("=")) continue;
                        var value=line.Substring(line.IndexOf('=')+1).Trim();
                        if(keySetting && value.Length>0 && char.IsLetter(value[0]) && Enum.TryParse(value,true,out KeyCode bound))
                            externalKeys.Add(bound);
                        keySetting=false;
                        var match=Regex.Match(line.Substring(line.IndexOf('=')+1),@"^\s*(F(?:1[0-2]|[1-9])|BackQuote)\s*$",RegexOptions.IgnoreCase);
                        if(match.Success && Enum.TryParse(match.Groups[1].Value,true,out KeyCode code)) externalKeys.Add(code);
                    }
                }
                var steam=Path.GetFullPath(Path.Combine(Application.dataPath,"../../../..","userdata"));
                if(Directory.Exists(steam)) foreach(var user in Directory.GetDirectories(steam)) {
                    var file=Path.Combine(user,"config","localconfig.vdf");
                    if(!File.Exists(file)) continue;
                    foreach(string line in File.ReadLines(file)) {
                        var m=Regex.Match(line,"(?i)\"ScreenshotHotkey\"\\s+\"(\\d+)\"");
                        if(m.Success && int.TryParse(m.Groups[1].Value,out int vk) && vk>=112 && vk<=126)
                            externalKeys.Add((KeyCode)((int)KeyCode.F1+vk-112));
                    }
                }
                var path=Path.Combine(BepInEx.Paths.GameRootPath,"Package","ElinDevTools","reserved-keys.txt");
                if(File.Exists(path)) foreach(string key in File.ReadAllLines(path))
                    if(Enum.TryParse(key.Trim(),out KeyCode code)) externalKeys.Add(code);
            } catch(Exception ex) { Logger.LogWarning(ex.Message); }
        }
        bool KeyFree(KeyCode key) {
            bool functionKey=key>=KeyCode.F1 && key<=KeyCode.F12;
            if(key<=KeyCode.None || key>=KeyCode.Mouse0 || key==KeyCode.Escape || key==KeyCode.Delete ||
                key==KeyCode.Return || key==KeyCode.KeypadEnter || key==KeyCode.Tab || key==KeyCode.Backspace ||
                key==KeyCode.PageUp || key==KeyCode.PageDown || (key>=KeyCode.UpArrow && key<=KeyCode.RightArrow) ||
                (key>=KeyCode.Keypad1 && key<=KeyCode.Keypad9) || (key>=KeyCode.Alpha1 && key<=KeyCode.Alpha9) ||
                (key>=KeyCode.Numlock&&key<=KeyCode.Break) || externalKeys.Contains(key))return false;
            if(EInput.keys!=null && EInput.keys.List().Any(binding=>binding.key==key)) return false;
            if(functionKey && EClass.core?.debug!=null && EClass.debug.enable && EClass.debug.debugInput && key<=KeyCode.F11) return false;
            if(functionKey && key<=KeyCode.F8 && WorldReady && WidgetHotbar.HotbarExtra && WidgetHotbar.HotbarExtra.hotbar!=null) {
                var h=WidgetHotbar.HotbarExtra.hotbar;
                if(h.pages.Any(p=>p.GetItem((int)key-(int)KeyCode.F1)!=null)) return false;
            }
            return true;
        }
        void RefreshMenuKey() {
            var next=preferredKey.Value;
            if(next!=KeyCode.None && !KeyFree(next))next=explicitKey.Value?KeyCode.None:keyOrder.FirstOrDefault(KeyFree);
            if(next!=menuKey || !keyInitialized) {
                menuKey=next; keyInitialized=true;
                Logger.LogInfo("실제 단축키  "+menuKey);
            }
        }
        // Korean composition is only wanted while one of the editor's text fields has focus.
        void HoldIme(bool typing) {
            if(typing) {
                if(!inputHeld) { savedIme=Input.imeCompositionMode; inputHeld=true; }
                Input.imeCompositionMode=IMECompositionMode.On;
            } else ReleaseInput();
        }
        void ReleaseInput() {
            if(inputHeld) { Input.imeCompositionMode=savedIme; inputHeld=false; }
        }
        // IMGUI has one keyboard focus for every mod in the process, and the other Ham mods read
        // GUIUtility.keyboardControl to tell that the player is typing (HamKeys.Down in shared/HamMenu).
        // A focus the editor leaves behind would block their hotkeys, so it is handed back whenever a
        // text field is done or gone. A write made outside OnGUI is not certain to last until the next
        // GUI event, so OnGUI repeats the release at the start of its next pass, hidden or not.
        bool dropFocus;
        // keyboardControl of the editor's own text field while one has the keyboard (FieldDrawn).
        int ownedFocus;
        void DropFocus() { GUIUtility.keyboardControl=0; guiKeyboard=0; ownedFocus=0; dropFocus=true; }
        // What the GUI event of this OnGUI pass was when the pass began. A control that takes the
        // event marks it as used, so it cannot be read afterwards: a text field uses up Enter, a
        // button the mouse press.
        bool passEnter,passPress;
        void ReadPassEvent() {
            var e=Event.current;
            passPress=e.rawType==EventType.MouseDown;
            // Enter that closes an IME composition belongs to the composition.
            passEnter=e.rawType==EventType.KeyDown&&(e.keyCode==KeyCode.Return||e.keyCode==KeyCode.KeypadEnter)&&string.IsNullOrEmpty(Input.compositionString);
        }
        // Call right after one of the editor's text fields was drawn under the control name `name`.
        // Enter ends typing there, as Esc does in CancelOne; in a picker Enter chooses the entry instead.
        void FieldDrawn(string name) {
            if(UnityEngine.GUI.GetNameOfFocusedControl()!=name)return;
            ownedFocus=GUIUtility.keyboardControl;
            if(passEnter&&!inWindow)GUIUtility.keyboardControl=0;
        }
        // End of the editor's OnGUI pass. A mouse press that did not land in the focused text field
        // ends typing: a button, a tab or a window's close box does not take the keyboard in IMGUI,
        // so the field, or its id after the field is gone, would keep it. A press inside the field
        // makes it the hot control. Only a focus that one of the editor's own fields reported is
        // released; another mod's field is left alone.
        void ReleaseFocusOnPress() {
            if(!passPress||PopupOpen)return;
            int kb=GUIUtility.keyboardControl;
            if(kb!=0&&kb==ownedFocus&&GUIUtility.hotControl!=kb){GUIUtility.keyboardControl=0;ownedFocus=0;}
        }
        // Esc unwinds editor state one step at a time and only reaches the game when nothing was left to cancel.
        bool CancelOne(bool typing) {
            if(dialog!=null) dialog=null;
            else if(popup!=null) ClosePopup();
            else if(dockDrag!=null) CancelDockDrag();
            else if(dragAsset!=null) dragAsset=null;
            else if(typing) DropFocus();
            else if(CloseFocusedWindow()) {}
            else if(tool==Tool.Place || tool==Tool.Paint || tool==Tool.Erase || tool==Tool.Terrain) tool=Tool.Select;
            else return false;
            return true;
        }
        void TickInput() {
            if(Time.frameCount>=nextMenuCheck) {
                nextMenuCheck=Time.frameCount+60; RefreshMenuKey();
                var top=EClass.ui.GetTopLayer();
                menuAccessible=top is LayerTitle || top is LayerPauseMenu || top is LayerConfig;
            }
            bool typing=visible && guiKeyboard!=0;
            if(bindingDialog){
                if(Input.GetKeyDown(KeyCode.Escape))bindingDialog.Close();
                return;
            }
            bool assigning=EClass.ui.GetTopLayer() is Dialog activeDialog && activeDialog.keymap!=null;
            bool modifier=Input.GetKey(KeyCode.LeftAlt) || Input.GetKey(KeyCode.RightAlt) || Input.GetKey(KeyCode.LeftControl) || Input.GetKey(KeyCode.RightControl) || Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift);
            if(!assigning && !typing && !EInput.isInputFieldActive && Time.frameCount>swallowThrough && menuKey!=KeyCode.None && Input.GetKeyDown(menuKey) && string.IsNullOrEmpty(Input.compositionString) && !modifier) {
                if(visible || (!EInput.isInputFieldActive && KeyFree(menuKey))) SetVisible(!visible);
            } else if(visible && Input.GetKeyDown(KeyCode.Escape) && string.IsNullOrEmpty(Input.compositionString)) {
                if(CancelOne(typing)) { swallowThrough=Time.frameCount+1; guiKeyboard=0; typing=false; }
            }
            if(!visible) { capFull=capMouse=gameUi=false; if(inputHeld) ReleaseInput(); return; }
            var m=GuiMouse();
            bool pointerBusy=dockDrag!=null || guiHot!=0 || dragAsset!=null || sceneDown;
            capFull=forceCapture || typing || PopupOpen || OverUi(m) || (pointerBusy && !sceneDown);
            // Clicks aimed at one of the game's own windows (bag, hotbar, dialogs) belong to the game.
            gameUi=!capFull && !sceneDown && viewRect.Contains(m) && GameUiUnder();
            capMouse=!capFull && !gameUi && tool!=Tool.Play && (viewRect.Contains(m) || sceneDown);
            HoldIme(typing);
        }
        bool gameUi;
        // Set only by the QA harness: behaves as if the pointer rested on a dock, so an unfocused
        // test window still takes the full-capture path that keeps queued AI turns advancing.
        bool forceCapture;
        PointerEventData rayData;
        readonly List<RaycastResult> rayHits=new List<RaycastResult>();
        bool GameUiUnder() {
            var system=EventSystem.current;
            if(!system)return false;
            try {
                if(rayData==null)rayData=new PointerEventData(system);
                rayData.position=Input.mousePosition;
                rayHits.Clear();
                system.RaycastAll(rayData,rayHits);
                return rayHits.Count>0 && rayHits[0].gameObject && rayHits[0].gameObject.layer==5;
            } catch(Exception) { return false; }
        }
    }
}
