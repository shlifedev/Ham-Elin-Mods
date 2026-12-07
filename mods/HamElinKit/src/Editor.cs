using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace HamElinKit {
    public sealed partial class Lab {
        enum SelKind { None, Page, Asset, Card, Tile }
        struct Sel {
            public SelKind Kind; public string Page; public Asset Asset; public Card Card; public Point Tile;
            public bool Same(Sel o)=>Kind==o.Kind&&Page==o.Page&&ReferenceEquals(Asset,o.Asset)&&ReferenceEquals(Card,o.Card)&&(Tile==null?o.Tile==null:o.Tile!=null&&Tile.Equals(o.Tile));
        }
        Sel sel;
        readonly List<Sel> selBack=new List<Sel>();
        Rect toolbarRect,statusRect,primaryRect,secondaryRect,bottomRect,viewRect,paletteRect;
        float inspectorWidth;
        Vector2 treeScroll,inspectorScroll;
        readonly Dictionary<string,Vector2> wideScroll=new Dictionary<string,Vector2>();
        string treeFilter="",focusCommand;
        bool layoutDirty,prefsDirty;
        float prefsSaveAt;
        int guiHot,guiKeyboard;
        static readonly Dictionary<string,string> groupIcons=new Dictionary<string,string>{
            {"작업 공간",IcHome},{"콘텐츠",IcBox},{"인물",IcPerson},{"전투",IcShield},{"지도·월드",IcWorld},{"생활·거점",IcBulb},
            {"이야기",IcBook},{"화면과 소리",IcEye},{"성능",IcChart},{"데이터·진단",IcChip}};
        static readonly Dictionary<string,string> pageIcons=new Dictionary<string,string>{
            {"overview",IcHome},{"sandbox",IcSave},{"scenarios",IcChecklist},{"editor.quick",IcBolt},{"editor.cheats",IcBolt},{"content.items",IcBox},{"content.inventory",IcBag},
            {"content.craft",IcWrench},{"content.data",IcLibrary},{"activities.minigames",IcGamepad},{"content.actors",IcPerson},{"content.states",IcPulse},
            {"content.social",IcPeople},{"content.combat",IcShield},{"content.magic",IcBolt},{"world.map",IcMap},{"world.tile",IcTiles},{"world.area",IcGrid},{"world.height",IcTerrain},
            {"world.path",IcTarget},{"world.zone",IcWorld},{"world.dungeon",IcLayers},{"world.weather",IcCloud},{"world.farm",IcSun},{"world.fish",IcPin},
            {"world.build",IcHome},{"world.home",IcFlag},{"world.civic",IcDoc},{"world.trade",IcCart},{"world.faction",IcFlag},{"world.quest",IcBook},
            {"world.event",IcWarn},{"world.faith",IcSun},{"render.scene",IcEye},{"render.compare",IcPicture},{"render.media",IcSound},{"render.frames",IcChart},
            {"tables",IcTable},{"mods",IcPuzzle},{"history",IcHistory}};

        void DecoratePages() {
            foreach(var p in pages) {
                if(p.Icon==null&&!pageIcons.TryGetValue(p.Id,out p.Icon)&&!groupIcons.TryGetValue(p.Group,out p.Icon))p.Icon=IcDoc;
                p.Wide=p.Id=="scenarios"||p.Id=="tables"||p.Id=="render.compare"||p.Id=="render.frames"||p.Id==HeightPage;
            }
            RegisterPanels();
        }
        void OnWorldChanged() {
            if(sel.Kind==SelKind.Card||sel.Kind==SelKind.Tile)sel=default(Sel);
            selBack.RemoveAll(s=>s.Kind==SelKind.Card||s.Kind==SelKind.Tile);
            hierarchyAt=0;hoverPoint=null;lastPaint=null;clickStack=null;pendKey=null;
            ForgetChoices();
        }
        void Select(Sel next,bool remember=true) {
            if(next.Kind!=SelKind.None)ShowPanel("inspector");
            if(sel.Same(next))return;
            if(remember&&sel.Kind!=SelKind.None){selBack.Add(sel);if(selBack.Count>40)selBack.RemoveAt(0);}
            sel=next;inspectorScroll=Vector2.zero;pendKey=null;GUIUtility.keyboardControl=0;
            if(next.Kind==SelKind.Page)selectedPage=next.Page;
            if(next.Kind==SelKind.Card&&next.Card!=null&&next.Card.ExistsOnMap){pickedCard=next.Card;pickedPoint=next.Card.pos.Copy();}
            else if(next.Kind==SelKind.Tile){pickedCard=null;pickedPoint=next.Tile.Copy();}
        }
        void SelectCard(Card c){if(c!=null&&!c.isDestroyed)Select(new Sel{Kind=SelKind.Card,Card=c});}
        bool SelValid() {
            switch(sel.Kind) {
                case SelKind.Card: return WorldReady&&sel.Card!=null&&!sel.Card.isDestroyed&&(sel.Card.ExistsOnMap||sel.Card.GetRootCard()?.ExistsOnMap==true||sel.Card.GetRootCard()==EClass.pc);
                case SelKind.Tile: return WorldReady&&sel.Tile!=null&&sel.Tile.IsValid;
            }
            return true;
        }

        void OnGUI() {
            if(!EClass.core||!EClass.core.initialized)return;
            // Before the hidden-editor exits below: a release asked for outside OnGUI (DropFocus).
            if(dropFocus){dropFocus=false;GUIUtility.keyboardControl=0;}
            if(!visible) {
                if(!menuAccessible)return;
                var top=EClass.ui.GetTopLayer();
                if(!(top is LayerTitle||top is LayerPauseMenu||top is LayerConfig))return;
            }
            float want=prefs.Scale>0?prefs.Scale:AutoScale();
            if(!skin||skinScale!=want){ui=want;BuildSkin();}
            var oldSkin=UnityEngine.GUI.skin;int depth=UnityEngine.GUI.depth;
            UnityEngine.GUI.skin=skin;UnityEngine.GUI.depth=-10000;
            drawingPanel=null;
            try {
                if(!visible) {
                    var r=new Rect(Screen.width-S(132),S(10),S(122),S(24));
                    var st=new GUIStyle(sButton){fixedHeight=r.height};
                    if(IconTextButton(r,IcWrench,"Elin Kit  "+KeyLabel(),null,st))SetVisible(true);
                    return;
                }
                ReadPassEvent();
                PopupGuard();
                ComputeLayout();
                HandleTabDrag();
                DrawWorkspace();
                HandleScene();
                DrawDockPreview();
                DrawPopups();
                DrawDragGhost();
                DrawTip();
                ReleaseFocusOnPress();
                if(Event.current.type==EventType.Repaint){guiHot=GUIUtility.hotControl;guiKeyboard=GUIUtility.keyboardControl;}
            } catch(ExitGUIException) { throw; }
            catch(Exception ex) {
                // Layout groups are unbalanced after an exception; drop this pass and report once.
                if(lastGuiError!=ex.Message){lastGuiError=ex.Message;Logger.LogError(ex);}
                CloseFailingWindow();
                GUIUtility.ExitGUI();
            } finally { UnityEngine.GUI.skin=oldSkin;UnityEngine.GUI.depth=depth; }
        }
        string lastGuiError;
        // The panel whose body was being drawn (DrawFrame) when a pass threw.
        Panel drawingPanel,failingPanel;
        int failCount;
        float failAt;
        // A dropped pass also drops everything drawn after the failing panel, so a tool window that
        // throws on every pass would take the editor with it, and it is saved in prefs.OpenWindows,
        // so it would be back after a restart. Such a window is closed after a few failures in a row.
        void CloseFailingWindow() {
            var p=drawingPanel;drawingPanel=null;
            if(p==null||!p.Window)return;
            float now=Time.realtimeSinceStartup;
            if(p!=failingPanel||now-failAt>2f){failingPanel=p;failCount=0;}
            failAt=now;
            if(++failCount<5)return;
            failingPanel=null;
            if(!prefs.OpenWindows.Remove(p.Id))return;
            MarkPrefs();
            Log(KitText.Display("오류가 반복되어 창을 닫았습니다.")+"  "+KitText.Display(p.Title)+"  ·  "+lastGuiError,2);
        }
        string KeyLabel()=>menuKey==KeyCode.BackQuote?"`":menuKey==KeyCode.None?"":menuKey.ToString();
        static string Short(string s,int length) {
            s=(s??"").Replace('\n',' ').Replace('\r',' ');return s.Length<=length?s:s.Substring(0,length-1)+"…";
        }
        bool Matches(string a,string b)=>(KitText.Display(a)??"").IndexOf(b,StringComparison.OrdinalIgnoreCase)>=0 || (a??"").IndexOf(b,StringComparison.OrdinalIgnoreCase)>=0;

        void MarkPrefs(){prefsDirty=true;prefsSaveAt=Time.realtimeSinceStartup+1.5f;}
        bool OverUi(Vector2 m) {
            if(!visible)return false;
            if(PopupOpen)return true;
            return dockDrag!=null || toolbarRect.Contains(m) || statusRect.Contains(m) || paletteRect.Contains(m)
                || primaryRect.Contains(m) || secondaryRect.Contains(m) || bottomRect.Contains(m) || OverDivider(m) || FloatAt(m)!=null;
        }

        // ── toolbar ──
        void DrawToolbar() {
            var bar=toolbarRect;
            Fill(bar,kBar);Fill(new Rect(0,bar.yMax-1,bar.width,1),kLine);
            float x=S(6),y=S(3),bh=bar.height-S(7);
            var logo=new Rect(x,y,S(hasIcons?86:66),bh);
            Glyph(new Rect(x,y,S(20),bh),IcWrench,kAccent);
            Text(new Rect(x+S(hasIcons?21:2),y,S(66),bh),"Elin Kit",sBold);
            Tip(logo,"시작 화면 열기");
            if(Pressed(logo))Select(new Sel{Kind=SelKind.None});
            x=logo.xMax;
            // right side
            float rx=bar.width-S(6);
            var closeR=new Rect(rx-S(26),y,S(26),bh);rx=closeR.x-S(2);
            if(IconButton(closeR,IcClose,"×","닫기  ("+KeyLabel()+")"))SetVisible(false);
            DrawLanguageButton(ref rx,y,bh);
            var scaleR=new Rect(rx-S(50),y,S(50),bh);rx=scaleR.x-S(4);
            Tip(scaleR,"화면 배율");
            if(UnityEngine.GUI.Button(scaleR,Mathf.RoundToInt(ui*100)+"%",sMini)) {
                var sr=scaleR;
                OpenMenu(new Vector2(sr.x,sr.yMax),new[]{0f,1f,1.25f,1.5f,1.75f,2f}.Select(v=>new MenuItem(null,v==0?"자동 ("+Mathf.RoundToInt(AutoScale()*100)+"%)":Mathf.RoundToInt(v*100)+"%",()=>{prefs.Scale=v;MarkPrefs();}){Checked=prefs.Scale==v}));
            }
            Fill(new Rect(rx,S(5),1,bar.height-S(10)),new Color32(36,36,36,255));rx-=S(5);
            DockToggle(ref rx,y,bh,2,DockName(Dock.Secondary),()=>prefs.ShowRight,v=>prefs.ShowRight=v);
            DockToggle(ref rx,y,bh,1,"아래 도크 (에셋·콘솔)",()=>prefs.ShowBottom,v=>prefs.ShowBottom=v);
            DockToggle(ref rx,y,bh,0,DockName(Dock.Primary),()=>prefs.ShowLeft,v=>prefs.ShowLeft=v);
            Fill(new Rect(rx,S(5),1,bar.height-S(10)),new Color32(36,36,36,255));rx-=S(6);
            // slot state
            if(WorldReady) {
                bool clone=SandboxGuard.Active(EClass.game),open=SandboxOriginalAllowed;
                string label=clone?"실험 복제본":open?"원본 · 수정 허용":"원본 · 읽기 전용";
                Color tint=clone?(Color)kGood:open?(Color)kWarn:(Color)kDim;
                float bw=TextWidth(label,sLabel)+S(hasIcons?26:10);
                var badge=new Rect(rx-bw,y,bw,bh);rx=badge.x-S(6);
                Tip(badge,SlotLabel+"\n"+(clone?"명령이 복제 슬롯에만 기록됩니다.":open?"명령이 원본 세이브에 직접 적용됩니다.":"변경 명령을 실행하면 복제본을 만들지, 원본을 수정할지 묻습니다.")+"\n클릭: 세이브 실험실");
                if(UnityEngine.GUI.Button(badge,"",sMini))Go("sandbox");
                Glyph(new Rect(badge.x+S(2),y,S(20),bh),clone?IcSave:open?IcUnlock:IcLock,tint);
                Text(new Rect(badge.x+S(hasIcons?22:5),y,bw,bh),label,sLabel,tint);
                if(activeRuleCount>0) {
                    // Rule switches stay on across zones; keep them visible while the tool is open.
                    string cheat=string.Format(KitText.Display("치트 {0}개"),activeRuleCount);
                    float cw=TextWidth(cheat,sLabel)+S(hasIcons?26:10);
                    var cr=new Rect(rx-cw,y,cw,bh);rx=cr.x-S(6);
                    Tip(cr,"켜진 치트 스위치\n"+activeRuleNames+"\n클릭: 치트 탭");
                    if(UnityEngine.GUI.Button(cr,"",sMini))ShowPanel("cheats");
                    Glyph(new Rect(cr.x+S(2),y,S(20),bh),IcBolt,kWarn);
                    Text(new Rect(cr.x+S(hasIcons?22:5),y,cw,bh),cheat,sLabel,kWarn);
                }
                string zone=EClass._zone.NameWithLevel;
                float zw=Mathf.Min(TextWidth(zone,sDim)+S(4),Mathf.Max(0,rx-x-S(8)));
                if(zw>S(30))Text(new Rect(rx-zw,y,zw,bh),Fit(zone,sDim,zw),sDim);
            } else {
                float zw=TextWidth("타이틀 화면",sDim)+S(4);
                Text(new Rect(rx-zw,y,zw,bh),"타이틀 화면",sDim);
            }
        }
        void DrawPalette() {
            var bar=paletteRect;
            Fill(bar,kBar);Outline(bar,kLine);
            float x=bar.x+S(4),y=bar.y+S(3),bh=bar.height-S(6);
            ToolButton(ref x,Tool.Play,IcGamepad,"조작","게임 조작 통과\n지도 클릭이 게임에 그대로 전달됩니다.");
            ToolButton(ref x,Tool.Select,IcCursor,"선택","선택 도구\n좌클릭: 인물·물건·칸 선택 (같은 칸을 다시 누르면 다음 대상)\n우클릭: 빠른 메뉴");
            ToolButton(ref x,Tool.Place,IcAdd,"배치","배치 도구\n에셋 브라우저에서 고른 아이템·인물을 클릭한 칸에 만듭니다.");
            ToolButton(ref x,Tool.Paint,IcBrush,"칠하기","칠하기 도구\n고른 바닥·벽·오브젝트를 끌어서 칠합니다.");
            ToolButton(ref x,Tool.Erase,IcErase,"지우기","지우기 도구\n클릭한 칸의 오브젝트, 없으면 벽을 지웁니다.");
            ToolButton(ref x,Tool.Terrain,IcTerrain,"높이","지형 높이 도구\n누르고 있으면 브러시 범위의 땅을 평탄화하거나 올리고 내립니다.\n끌기: 브러시 이동 · Shift: 한 단계씩");
            if(PaletteChipWidth()>0) {
                if(tool==Tool.Terrain) {
                    int hit=PaletteChip(ref x,y,bh,r=>Glyph(r,IcTerrain,kAccent),HeightSummary(),"지형 높이 도구\n클릭하면 아래 지형 높이 탭에서 모드와 브러시 반경을 바꿉니다.");
                    if(hit==2)tool=Tool.Select;
                    else if(hit==1)Go(HeightPage);
                } else {
                    int hit=PaletteChip(ref x,y,bh,r=>DrawThumb(r,AssetThumb(brush)),brush.Name,"현재 브러시 · "+brush.Name+"\n클릭하면 인스펙터에서 옵션을 엽니다.");
                    if(hit==2){brush=null;if(tool==Tool.Place||tool==Tool.Paint)tool=Tool.Select;}
                    else if(hit==1)Select(new Sel{Kind=SelKind.Asset,Asset=brush});
                }
            }
            x+=S(5);
            if(WorldReady) {
                var pcR=new Rect(x,y,S(26),bh);
                if(IconButton(pcR,IcPerson,"PC","플레이어 선택",sel.Kind==SelKind.Card&&sel.Card==EClass.pc))SelectCard(EClass.pc);
                x+=S(28);
                var focus=new Rect(x,y,S(26),bh);
                if(IconButton(focus,IcTarget,"◎","선택 대상으로 화면 이동"))FocusSelection();
                x+=S(28);
            }
        }
        // The chip beside the tools shows the current brush. Returns 1 for a click and 2 for its close button.
        int PaletteChip(ref float x,float y,float bh,Action<Rect> icon,string name,string tip) {
            x+=S(5);
            var chip=new Rect(x,y,PaletteChipWidth(),bh);
            Fill(chip,new Color32(46,46,46,255));Outline(chip,new Color32(30,30,30,255));
            icon(new Rect(chip.x+S(2),chip.y+1,bh-2,bh-2));
            DrawName(new Rect(chip.x+bh+S(2),chip.y,chip.width-bh-S(22),bh),name,sLabel);
            var close=new Rect(chip.xMax-S(18),chip.y,S(18),bh);
            Glyph(close,IcClose,Over(close)?(Color)kBright:(Color)kDim);if(!hasIcons)Text(close,"×",sCenter);
            Tip(chip,tip);
            x=chip.xMax;
            return Pressed(close)?2:Pressed(chip)?1:0;
        }
        void ToolButton(ref float x,Tool t,string glyph,string fallback,string tip) {
            var r=new Rect(x,paletteRect.y+S(3),S(hasIcons?28:42),paletteRect.height-S(6));
            bool usable=t==Tool.Play||t==Tool.Select||t==Tool.Erase||t==Tool.Terrain||(brush!=null&&(t==Tool.Place)==(brush.Kind=="thing"||brush.Kind=="chara")&&(brush.Kind=="thing"||brush.Kind=="chara"||brush.Kind=="floor"||brush.Kind=="block"||brush.Kind=="obj"));
            if(IconButton(r,glyph,fallback,tip+(usable?"":"\n\n먼저 에셋 브라우저에서 "+(t==Tool.Place?"아이템이나 인물":"바닥·벽·오브젝트")+"을 고르세요."),tool==t,usable?(Color?)null:new Color32(110,110,110,255))) {
                if(usable){tool=t;if(t==Tool.Terrain)Go(HeightPage);}
                else{ShowPanel("assets");SetBrowserKind(t==Tool.Place?"thing":"floor");}
            }
            x+=r.width+S(2);
        }
        void DockToggle(ref float rx,float y,float bh,int side,string tip,Func<bool> get,Action<bool> set) {
            var r=new Rect(rx-S(24),y,S(24),bh);rx=r.x-S(1);
            bool on=get();
            Tip(r,tip+(on?" 숨기기":" 보이기"));
            if(UnityEngine.GUI.Button(r,"",sMini)){set(!on);MarkPrefs();}
            if(!Painting)return;
            // Small layout pictogram: a frame with the matching edge filled.
            var f=new Rect(Mathf.Round(r.center.x-S(7)),Mathf.Round(r.center.y-S(5)),S(14),S(11));
            Color c=on?(Color)kBright:(Color)new Color32(120,120,120,255);
            Outline(f,c);
            if(side==1)Fill(new Rect(f.x+1,f.yMax-S(4)-1,f.width-2,S(4)),c);
            else if(prefs.StackedSidebar)Fill(new Rect(f.x+1,side==0?f.y+1:f.center.y,S(5),f.height/2-1),c);
            else Fill(new Rect(f.x+1+(side==0?0:S(4)),f.y+1,S(3),f.height-2),c);
        }
        void DrawStatus() {
            var bar=statusRect;
            Fill(bar,new Color32(46,46,46,255));Fill(new Rect(0,bar.y,bar.width,1),kLine);
            int warn=0,err=0;
            foreach(var l in console){if(l.Kind==1)warn+=l.Count;else if(l.Kind==2)err+=l.Count;}
            float rx=bar.width-S(8);
            string counts=err+"";
            float cw=TextWidth(counts,sSmall)+S(20);
            var er=new Rect(rx-cw,bar.y+1,cw,bar.height-1);rx=er.x-S(2);
            Glyph(new Rect(er.x,er.y,S(18),er.height),IcError,err>0?(Color)kBad:(Color)new Color32(110,110,110,255));
            Text(new Rect(er.x+S(hasIcons?17:0),er.y,cw,er.height),hasIcons?counts:"오류 "+counts,sSmall);
            counts=warn+"";cw=TextWidth(counts,sSmall)+S(20);
            var wr=new Rect(rx-cw,bar.y+1,cw,bar.height-1);rx=wr.x-S(8);
            Glyph(new Rect(wr.x,wr.y,S(18),wr.height),IcWarn,warn>0?(Color)kWarn:(Color)new Color32(110,110,110,255));
            Text(new Rect(wr.x+S(hasIcons?17:0),wr.y,cw,wr.height),hasIcons?counts:"경고 "+counts,sSmall);
            var counters=new Rect(wr.x,bar.y,er.xMax-wr.x,bar.height);
            Tip(counters,"게임 경고·오류 수 · 클릭하면 콘솔을 엽니다.");
            if(Pressed(counters)){ShowPanel("console");}
            if(renderCount>0&&renderMean>0) {
                string fps=(1000f/renderMean).ToString("0")+" FPS";
                float fw=TextWidth(fps,sSmall)+S(8);
                Text(new Rect(rx-fw,bar.y+1,fw,bar.height-1),fps,sSmall);rx-=fw+S(6);
            }
            string hover=HoverInfo();
            if(hover!=null) {
                float hw=Mathf.Min(TextWidth(hover,sSmall)+S(8),bar.width*0.45f);
                Text(new Rect(rx-hw,bar.y+1,hw,bar.height-1),Fit(hover,sSmall,hw),sSmall,kText);rx-=hw+S(10);
            }
            var msg=new Rect(S(6),bar.y+1,Mathf.Max(0,rx-S(6)),bar.height-1);
            Glyph(new Rect(msg.x,msg.y,S(18),msg.height),statusKind==2?IcError:IcInfo,statusKind==2?(Color)kBad:(Color)kDim);
            Text(new Rect(msg.x+S(hasIcons?19:0),msg.y,msg.width-S(20),msg.height),Fit(Short(status,400),sLabel,msg.width-S(20)),sLabel,statusKind==2?(Color)kBad:(Color)kText);
            if(Pressed(msg)){ShowPanel("console");}
        }

        // ── docks ──
        // Pages whose purpose-built view the player switched to command forms for this session.
        readonly HashSet<string> pageForms=new HashSet<string>();
        void DrawInspector(Rect body) {
            inspectorWidth=body.width;
            if(!SelValid()){sel=default(Sel);}
            if(sel.Kind==SelKind.Page) {
                var page=pages.First(p=>p.Id==sel.Page);
                if(page.Window!=null&&!pageForms.Contains(page.Id)){DrawInspectorView(page,body);return;}
            }
            GUILayout.BeginArea(body);
            inspectorScroll=GUILayout.BeginScrollView(inspectorScroll,false,false);
            GUILayout.BeginVertical();
            try {
                switch(sel.Kind) {
                    case SelKind.Page: DrawPageInspector(pages.First(p=>p.Id==sel.Page));break;
                    case SelKind.Asset: DrawAssetInspector(sel.Asset);break;
                    case SelKind.Card: DrawCardInspector(sel.Card);break;
                    case SelKind.Tile: DrawTileInspector(sel.Tile);break;
                    default: DrawOverview();break;
                }
                Gap(10);
            } finally {
                GUILayout.EndVertical();
                GUILayout.EndScrollView();
                GUILayout.EndArea();
            }
        }
        // A purpose-built page view fills the Inspector; the tab shows the page title (PanelTitle).
        // The strip above it switches to the command forms or floats the view in a window.
        void DrawInspectorView(Section page,Rect body) {
            var bar=new Rect(body.x,body.y,body.width,S(24));
            Fill(bar,new Color32(52,52,52,255));Fill(new Rect(bar.x,bar.yMax-1,bar.width,1),kLine);
            var star=new Rect(bar.xMax-S(25),bar.y+S(1),S(23),S(22));
            StarButton(star,page.Id,"이 페이지");
            var pop=new Rect(star.x-S(24),star.y,S(23),S(22));
            if(IconButton(pop,IcExpand,"⇱","창으로 띄우기"))OpenWindow(page.Id);
            float fw=Mathf.Min(TextWidth("명령 양식",sLabel)+S(hasIcons?28:12),Mathf.Max(0,pop.x-bar.x-S(8)));
            var forms=new Rect(pop.x-S(3)-fw,bar.y+S(2),fw,S(20));
            if(fw>S(30)&&IconTextButton(forms,IcList,"명령 양식","버튼에 없는 값으로 실행하거나 시나리오 단계에 넣을 때 씁니다.")){pageForms.Add(page.Id);inspectorScroll=Vector2.zero;}
            float dw=forms.x-bar.x-S(10);
            if(dw>S(40)){Text(new Rect(bar.x+S(6),bar.y,dw,bar.height),Fit(page.Description,sSmall,dw),sSmall);Tip(new Rect(bar.x,bar.y,dw,bar.height),page.Description);}
            DrawWindowBody(page,new Rect(body.x,bar.yMax,body.width,body.yMax-bar.yMax));
        }
        void DrawWidePanel(Section page,Rect body) {
            GUILayout.BeginArea(body);
            wideScroll.TryGetValue(page.Id,out var scroll);
            wideScroll[page.Id]=GUILayout.BeginScrollView(scroll,false,false);
            try {
                bool narrow=body.width<S(540);
                if(narrow)GUILayout.BeginVertical();else GUILayout.BeginHorizontal();
                GUILayout.BeginVertical(GUILayout.ExpandWidth(true));
                Gap(4);
                if(WorldReady||page.Id=="tables")page.Render?.Invoke();else Help("게임을 불러오면 사용할 수 있습니다.",IcInfo);
                Gap(6);
                GUILayout.EndVertical();
                if(page.Commands.Count>0) {
                    GUILayout.BeginVertical(GUILayout.Width(narrow?body.width-S(18):Mathf.Min(S(330),body.width*0.42f)));
                    foreach(var c in page.Commands)DrawCommand(c);
                    Gap(6);
                    GUILayout.EndVertical();
                }
                if(narrow)GUILayout.EndVertical();else GUILayout.EndHorizontal();
            } finally { GUILayout.EndScrollView();GUILayout.EndArea(); }
        }

        // ── tool tree ──
        // Kids: the page has child pages and draws an expand arrow in the gutter left of its icon.
        // Star: the row is drawn in the favorites list, where its menu can reorder it.
        struct TreeRow { public int Depth; public string Group; public Section Page; public Command Cmd; public bool Star, Kids; }
        readonly List<TreeRow> treeRows=new List<TreeRow>();
        // Pages with children are open by default; the closed ones share ClosedGroups with the groups.
        static string TreeNodeKey(string pageId)=>"page:"+pageId;
        bool PageHit(Section p,string f)=>f.Length==0||Matches(p.Title,f)||Matches(p.Group,f)||p.Commands.Any(c=>Matches(c.Label,f)||Matches(c.Id,f));
        IEnumerable<Section> ChildPages(Section p)=>pages.Where(c=>c.Parent==p.Id);
        void AddTreePage(Section p,int depth,string f,bool kids) {
            treeRows.Add(new TreeRow{Depth=depth,Page=p,Kids=kids});
            if(f.Length!=0)foreach(var c in p.Commands.Where(c=>Matches(c.Label,f)||Matches(c.Id,f)))treeRows.Add(new TreeRow{Depth=depth+1,Page=p,Cmd=c});
        }
        // The single-line list of the tools panel (ToolNav.cs): the favorites in their saved order,
        // or every page by group, narrowed by the search.
        void DrawTreeList(Rect list,bool stars) {
            if(Event.current.type==EventType.Layout||treeRows.Count==0) {
                treeRows.Clear();
                string f=stars?"":treeFilter.Trim();
                if(stars)foreach(string id in prefs.Stars) {
                    var page=pages.FirstOrDefault(p=>p.Id==id);
                    if(page!=null)treeRows.Add(new TreeRow{Page=page,Star=true});
                    else if(commands.TryGetValue(id,out var cmd))treeRows.Add(new TreeRow{Cmd=cmd,Page=pages.First(p=>p.Id==cmd.Page),Star=true});
                }
                else foreach(var group in pages.Where(p=>p.Parent==null).GroupBy(p=>p.Group)) {
                    var hits=group.Where(p=>PageHit(p,f)||ChildPages(p).Any(c=>PageHit(c,f))).ToList();
                    if(hits.Count==0)continue;
                    treeRows.Add(new TreeRow{Group=group.Key});
                    if(f.Length==0&&prefs.ClosedGroups.Contains(group.Key))continue;
                    foreach(var p in hits) {
                        var kids=ChildPages(p).ToList();
                        AddTreePage(p,1,f,kids.Count>0);
                        if(kids.Count==0||(f.Length==0&&prefs.ClosedGroups.Contains(TreeNodeKey(p.Id))))continue;
                        // A search that names the parent itself lists all of its children.
                        bool all=f.Length==0||Matches(p.Title,f)||Matches(p.Group,f);
                        foreach(var c in kids)if(all||PageHit(c,f))AddTreePage(c,2,f,false);
                    }
                }
            }
            float rh=S(20);
            treeScroll=VirtualList(list,treeScroll,treeRows.Count,rh,(i,r)=>{
                if(i>=treeRows.Count)return;
                var row=treeRows[i];
                float x=r.x+S(4)+row.Depth*S(14);
                if(row.Group!=null) {
                    bool open=treeFilter.Trim().Length>0||!prefs.ClosedGroups.Contains(row.Group);
                    if(Over(r))Fill(r,kHover);
                    Tri(new Rect(x,r.y,S(12),r.height),open,kText);
                    Glyph(new Rect(x+S(13),r.y,S(18),r.height),groupIcons.TryGetValue(row.Group,out var gi)?gi:IcFolder,new Color32(170,196,222,255));
                    Text(new Rect(x+S(hasIcons?32:14),r.y,r.xMax-x-S(34),r.height),row.Group,sBold);
                    if(Pressed(r)){if(!prefs.ClosedGroups.Remove(row.Group))prefs.ClosedGroups.Add(row.Group);MarkPrefs();treeRows.Clear();}
                    return;
                }
                // Pages and commands show a star at the right edge: always when starred, otherwise on hover.
                string starId=row.Cmd!=null?row.Cmd.Id:row.Page.Id;
                bool starred=prefs.Stars.Contains(starId);
                var star=new Rect(r.xMax-S(20),r.y,S(18),r.height);
                bool showStar=starred||Over(r);
                float tail=showStar?S(20):0;
                if(showStar&&Pressed(star)){ToggleStar(starId);return;}
                if(Pressed(r,1)){OpenTreeMenu(row,starId,GUIUtility.GUIToScreenPoint(Event.current.mousePosition));return;}
                bool wideOn=row.Page.Wide&&IsPanelVisible(row.Page.Id);
                bool selected=row.Cmd==null&&((sel.Kind==SelKind.Page&&sel.Page==row.Page.Id)||wideOn);
                if(selected)Fill(r,kSel);else if(Over(r))Fill(r,kHover);
                if(row.Cmd!=null) {
                    Glyph(new Rect(x+S(2),r.y,S(16),r.height),IcPlay,row.Cmd.Writes?(Color)new Color32(214,170,96,255):(Color)kDim);
                    Text(new Rect(x+S(hasIcons?20:2),r.y,r.xMax-x-S(22)-tail,r.height),Fit(row.Cmd.Label,sLabel,r.xMax-x-S(22)-tail),sLabel);
                    Tip(r,row.Cmd.Label+"  ·  "+row.Page.Title+"\n"+row.Cmd.Detail);
                    if(showStar)DrawTreeStar(star,starred,false);
                    if(Pressed(r)){Go(row.Page.Id);FocusCommand(row.Page,row.Cmd.Id);}
                    return;
                }
                if(row.Kids) {
                    // The arrow sits in the gutter, as in Unity's hierarchy, so sibling icons stay aligned.
                    var arrow=new Rect(x-S(13),r.y,S(14),r.height);
                    bool open=treeFilter.Trim().Length>0||!prefs.ClosedGroups.Contains(TreeNodeKey(row.Page.Id));
                    Tri(arrow,open,selected?Color.white:(Color)kText);
                    if(treeFilter.Trim().Length==0&&Pressed(arrow)) {
                        string key=TreeNodeKey(row.Page.Id);
                        if(!prefs.ClosedGroups.Remove(key))prefs.ClosedGroups.Add(key);
                        MarkPrefs();treeRows.Clear();return;
                    }
                }
                Glyph(new Rect(x+S(2),r.y,S(16),r.height),row.Page.Icon,selected?Color.white:(Color)kText);
                Text(new Rect(x+S(hasIcons?21:2),r.y,r.xMax-x-S(24)-tail,r.height),Fit(row.Page.Title,sLabel,r.xMax-x-S(24)-tail),sLabel,selected?Color.white:(Color)kText);
                int count=row.Page.Commands.Count+(row.Kids?ChildPages(row.Page).Sum(c=>c.Commands.Count):0);
                if(count>0&&!selected)Text(new Rect(r.x,r.y,r.width-S(6)-tail,r.height),count.ToString(),sRight,new Color32(110,110,110,255));
                Tip(r,row.Page.Title+"\n"+row.Page.Description);
                if(showStar)DrawTreeStar(star,starred,selected);
                if(Pressed(r))Go(row.Page.Id);
            });
        }
        // Drawn after the row tooltip so the star's own tooltip wins while the pointer is on it.
        void DrawTreeStar(Rect r,bool starred,bool selected) {
            Color c=starred?(Color)kWarn:Over(r)?(selected?Color.white:(Color)kText):(Color)kDim;
            if(hasIcons)Glyph(r,starred?IcStarOn:IcStar,c);
            else Text(r,starred?"★":"☆",sLabel,c);
            Tip(r,starred?"즐겨찾기 해제":"즐겨찾기에 추가");
        }
        void ToggleStar(string id) {
            if(!prefs.Stars.Remove(id))prefs.Stars.Add(id);
            MarkPrefs();treeRows.Clear();
        }
        // Favorites whose page or command still exists, in the order shown in the tree.
        List<string> ShownStars()=>prefs.Stars.Where(id=>pages.Any(p=>p.Id==id)||commands.ContainsKey(id)).ToList();
        // Swaps a favorite with its visible neighbour; entries of removed pages stay where they are.
        void MoveStar(string id,int dir) {
            var shown=ShownStars();
            int k=shown.IndexOf(id)+dir;
            if(k<0||k>=shown.Count||!shown.Contains(id))return;
            int a=prefs.Stars.IndexOf(id),b=prefs.Stars.IndexOf(shown[k]);
            prefs.Stars[a]=shown[k];prefs.Stars[b]=id;
            MarkPrefs();treeRows.Clear();
        }
        void OpenTreeMenu(TreeRow row,string id,Vector2 at) {
            bool on=prefs.Stars.Contains(id);
            var toggle=new MenuItem(on?IcStarOn:IcStar,on?"즐겨찾기 해제":"즐겨찾기에 추가",()=>ToggleStar(id));
            if(on)toggle.Tint=(Color)kWarn;
            var items=new List<MenuItem>{toggle};
            if(row.Cmd==null&&CanOpenWindow(row.Page))
                items.Add(new MenuItem(IcExpand,"창으로 띄우기",()=>OpenWindow(row.Page.Id)));
            if(on&&row.Star) {
                var shown=ShownStars();
                int k=shown.IndexOf(id);
                items.Add(MenuItem.Line);
                items.Add(new MenuItem(IcUp,"위로 이동",()=>MoveStar(id,-1),k<=0));
                items.Add(new MenuItem(IcDown,"아래로 이동",()=>MoveStar(id,1),k<0||k>=shown.Count-1));
            }
            OpenMenu(at,items);
        }

        // ── page inspector and command forms ──
        void InspectorHeader(Thumb thumb,string title,string line1,string line2,Action<Rect> corner=null,bool gameName=false) {
            var r=GUILayoutUtility.GetRect(10,S(58),GUILayout.ExpandWidth(true));
            Fill(r,new Color32(60,60,60,255));Fill(new Rect(r.x,r.yMax-1,r.width,1),kLine);
            var box=new Rect(r.x+S(6),r.y+S(5),S(48),S(48));
            Fill(box,new Color32(38,38,38,255));Outline(box,new Color32(28,28,28,255));
            DrawThumb(new Rect(box.x+S(3),box.y+S(3),box.width-S(6),box.height-S(6)),thumb);
            float x=box.xMax+S(8),w=r.xMax-x-S(6)-(corner==null?0:S(30));
            DrawName(new Rect(x,r.y+S(4),w,S(20)),gameName?title:KitText.Display(title),sTitle);
            Text(new Rect(x,r.y+S(23),r.xMax-x-S(6),S(16)),Fit(line1??"",sSmall,r.xMax-x-S(6)),sSmall,kText);
            Text(new Rect(x,r.y+S(38),r.xMax-x-S(6),S(16)),Fit(line2??"",sSmall,r.xMax-x-S(6)),sSmall);
            corner?.Invoke(new Rect(r.xMax-S(30),r.y+S(4),S(26),S(22)));
        }
        bool StarButton(Rect r,string id,string what) {
            bool on=prefs.Stars.Contains(id);
            if(IconButton(r,on?IcStarOn:IcStar,on?"★":"☆",on?"즐겨찾기 해제":what+" 즐겨찾기",false,on?(Color)kWarn:(Color)kDim))ToggleStar(id);
            return on;
        }
        void DrawPageInspector(Section p) {
            InspectorHeader(Icon(p.Icon,new Color32(170,196,222,255)),p.Title,p.Group,p.Commands.Count>0?"작업 "+p.Commands.Count+"개":"",r=>StarButton(r,p.Id,"이 페이지"));
            Hint(p.Description);
            if(p.Window!=null) {
                // Back to the purpose-built view that this page normally shows.
                var open=GUILayoutUtility.GetRect(10,RH+S(8),GUILayout.ExpandWidth(true));
                if(IconTextButton(new Rect(open.x+S(6),open.y+S(4),Mathf.Min(S(170),open.width-S(12)),RH),IcLeft,"전용 화면","이 페이지를 한눈에 다루는 전용 화면으로 돌아갑니다.")){pageForms.Remove(p.Id);inspectorScroll=Vector2.zero;}
            }
            if(!WorldReady&&p.Id!="mods"&&p.Id!="overview")Help("게임을 불러오면 실행할 수 있습니다.",IcInfo);
            bool usesTarget=p.Render!=null&&p.Render.Method.Name==nameof(CtSelection);
            if(p.Id=="mods"||p.Id=="overview")p.Render?.Invoke();
            else if(WorldReady&&p.Render!=null&&!usesTarget)p.Render();
            if(usesTarget||p.Group=="지도·월드"||p.Commands.Any(c=>c.Args.Any(a=>a.Default=="target")))TargetStrip();
            var forms=p.Commands.Where(c=>!c.Hidden).ToList();
            if(p.FoldForms&&forms.Count>0) {
                Gap(4);
                if(!Fold(FormsKey(p),"명령 양식",IcList,false,null,forms.Count.ToString()))return;
                Hint("버튼에 없는 값으로 실행하거나 시나리오 단계에 넣을 때 씁니다.");
            }
            foreach(var c in forms)DrawCommand(c);
        }
        static string FormsKey(Section p)=>"forms."+p.Id;
        // Opens a command form from the tree or the command search and scrolls it into view.
        void FocusCommand(Section page,string id) {
            focusCommand=id;
            prefs.Folded.Remove("cmd."+id);prefs.Unfolded.Add("cmd."+id);
            if(page.FoldForms)prefs.Unfolded.Add(FormsKey(page));
        }
        // One line showing what "target" currently means for the commands below.
        void TargetStrip() {
            if(!WorldReady)return;
            var r=GUILayoutUtility.GetRect(10,RH+S(6),GUILayout.ExpandWidth(true));
            var card=TargetCard;var p=TargetPoint;
            var inner=new Rect(r.x+S(4),r.y+S(3),r.width-S(8),RH);
            Fill(inner,new Color32(46,46,46,255));Outline(inner,new Color32(34,34,34,255));
            Glyph(new Rect(inner.x+S(1),inner.y,S(18),RH),IcTarget,kAccent);
            float x=inner.x+S(hasIcons?20:4);
            Text(new Rect(x,inner.y,S(34),RH),"대상",sDim);x+=S(32);
            if(card!=null){DrawThumb(new Rect(x,inner.y+1,RH-2,RH-2),CardThumb(card));x+=RH+S(1);}
            string text=card!=null?card.Name+"  #"+card.uid:"칸 ("+p.x+", "+p.z+")"+(pickedPoint==null?"  · 플레이어 위치":"");
            Text(new Rect(x,inner.y,inner.xMax-x-S(4),RH),Fit(text,sLabel,inner.xMax-x-S(4)),sLabel);
            Tip(inner,"아래 명령에서 ‘현재 선택’으로 쓰이는 대상입니다.\n선택 도구로 지도에서 인물·물건·칸을 클릭하면 바뀝니다.");
            if(Pressed(inner)){if(card!=null)SelectCard(card);else Select(new Sel{Kind=SelKind.Tile,Tile=p.Copy()});}
        }
        void DrawCommand(Command c) {
            string key="cmd."+c.Id;
            bool open=Fold(key,c.Label,null,c.Args.Length>0,area=>{
                float bw=S(46);
                var run=new Rect(area.xMax-bw,area.y,bw,area.height);
                var st=new GUIStyle(sPrimary){fixedHeight=area.height,fontSize=Mathf.Max(9,F-1),padding=new RectOffset(2,2,0,1)};
                UnityEngine.GUI.enabled=WorldReady&&!running;
                if(IconTextButton(run,IcPlay,"실행",c.Detail,st))Submit(c);
                UnityEngine.GUI.enabled=true;
                var add=new Rect(run.x-S(24),area.y,S(22),area.height);
                if(IconButton(add,IcChecklist,"+S","지금 값으로 시나리오 단계에 추가"))AddStep(c);
                StarButton(new Rect(add.x-S(23),area.y,S(22),area.height),c.Id,"이 작업");
            },c.Writes?"변경":null,new Color32(132,104,58,255));
            if(!open&&string.IsNullOrEmpty(c.Result))return;
            if(open) {
                Gap(2);
                Hint(c.Detail);
                for(int i=0;i<c.Args.Length;i++)ArgRow(c,i);
            }
            if(!string.IsNullOrEmpty(c.Result)) {
                Help(c.Result,c.Failed?IcError:IcCheck,c.Failed?(Color)kBad:(Color)kGood);
                var r=GUILayoutUtility.GetLastRect();
                var x=new Rect(r.xMax-S(18),r.y+S(2),S(16),S(16));
                Glyph(x,IcClose,Over(x)?(Color)kBright:(Color)kDim);
                if(Pressed(x))c.Result=null;
            }
            Gap(3);
        }

        // ── start page ──
        void BigButton(Rect r,string icon,string title,string sub,System.Action run,bool enabled=true) {
            UnityEngine.GUI.enabled=enabled;
            var st=new GUIStyle(sButton){fixedHeight=r.height};
            bool hit=UnityEngine.GUI.Button(r,"",st);
            UnityEngine.GUI.enabled=true;
            Color c=enabled?(Color)kBright:(Color)new Color32(120,120,120,255);
            Glyph(new Rect(r.x+S(4),r.y,S(30),r.height),icon,enabled?(Color)new Color32(170,200,232,255):c,true);
            float x=r.x+S(hasIcons?36:8);
            Text(new Rect(x,r.y+S(4),r.xMax-x-S(4),S(18)),Fit(title,sBold,r.xMax-x-S(4)),sBold,c);
            Text(new Rect(x,r.y+S(21),r.xMax-x-S(4),S(16)),Fit(sub,sSmall,r.xMax-x-S(4)),sSmall);
            if(hit)run();
        }
        void DrawOverview() {
            InspectorHeader(Icon(IcWrench,kAccent),"Elin Kit","엘린 인게임 개발도구  ·  "+KeyLabel()+" 키로 열고 닫기",WorldReady?EClass._zone.NameWithLevel+"  ·  "+SlotLabel:"타이틀 화면  ·  세이브를 불러오면 모든 기능이 켜집니다.");
            if(buildWarning!=null)Help(buildWarning,IcWarn,kWarn);
            if(patchProblems.Count>0||SandboxGuard.InstallError!=null)Help("게임 연결 "+(patchProblems.Count+(SandboxGuard.InstallError!=null?1:0))+"곳이 실패했습니다. 설정·모드의 자가 진단에서 내용을 확인하세요.",IcError,kBad);
            SectionLabel("빠른 시작");
            var actions=new List<(string icon,string title,string sub,System.Action run,bool on)>{
                (IcBox,"아이템 만들기","그림에서 골라 더블클릭",()=>{ShowPanel("assets");SetBrowserKind("thing");},true),
                (IcPerson,"인물 소환","골라서 지도에 클릭",()=>{ShowPanel("assets");SetBrowserKind("chara");},true),
                (IcCursor,"플레이어 편집","능력치·상태·소지품",()=>SelectCard(EClass.pc),WorldReady),
                (IcTiles,"지형 칠하기","바닥·벽을 끌어서 칠하기",()=>{ShowPanel("assets");SetBrowserKind("floor");},true),
                (IcCloud,"날씨·시간","날씨 변경, 시간 진행",()=>Go("world.weather"),true),
                (IcEye,"화면 미리보기","조명·안개·색감 슬라이더",()=>Go("render.scene"),true),
                (IcSave,"세이브 실험실","복제본·체크포인트",()=>Go("sandbox"),true),
                (IcBolt,"빠른 조작","회복·순간이동·재화",()=>Go("editor.quick"),true)};
            for(int i=0;i<actions.Count;i+=2) {
                var row=GUILayoutUtility.GetRect(10,S(46),GUILayout.ExpandWidth(true));
                float half=(row.width-S(12))*0.5f;
                for(int k=0;k<2&&i+k<actions.Count;k++) {
                    var a=actions[i+k];
                    BigButton(new Rect(row.x+S(4)+k*(half+S(4)),row.y+S(2),half,S(42)),a.icon,a.title,a.sub,a.run,a.on);
                }
            }
            Gap(4);
            if(Fold("ov.keys","조작법",IcHelp)) {
                Hint("· 툴바의 선택 도구로 지도에서 인물·물건·칸을 클릭하면 여기 인스펙터에 표시됩니다. 같은 칸을 다시 누르면 겹친 대상이 차례로 선택됩니다.\n"+
                     "· 지도 우클릭: 순간이동, 아이템 놓기, 처치 같은 빠른 메뉴.\n"+
                     "· 에셋 브라우저: 더블클릭은 즉시 생성, 한 번 클릭 후 지도 클릭은 그 칸에 배치, 지도로 끌어다 놓기도 됩니다.\n"+
                     "· 숫자 칸: 라벨을 좌우로 끌면 값이 바뀝니다(Shift ×10). −/+ 버튼, 직접 입력도 가능합니다.\n"+
                     "· ‘조작’ 도구를 켜면 도구 창을 연 채로 평소처럼 플레이할 수 있습니다. 키보드 이동은 어느 도구에서나 됩니다.\n"+
                     "· Esc: 팝업 닫기 → 도구를 선택으로 되돌리기.");
            }
            if(prefs.Recent.Count>0&&Fold("ov.recent","최근 실행",IcHistory)) {
                foreach(string id in prefs.Recent.ToArray()) {
                    if(!commands.TryGetValue(id,out var c))continue;
                    var r=GUILayoutUtility.GetRect(10,S(20),GUILayout.ExpandWidth(true));
                    if(Over(r))Fill(r,kHover);
                    Glyph(new Rect(r.x+S(6),r.y,S(16),r.height),IcPlay,kDim);
                    Text(new Rect(r.x+S(hasIcons?24:6),r.y,r.width-S(30),r.height),Fit(c.Label,sLabel,r.width-S(30)),sLabel);
                    if(Pressed(r)){Go(c.Page);FocusCommand(pages.First(p=>p.Id==c.Page),id);}
                }
            }
            Gap(4);
            Hint("도구 "+pages.Count+"페이지  ·  작업 "+commands.Count+"개  ·  Elin "+EClass.core.version.GetText());
        }
    }
}
