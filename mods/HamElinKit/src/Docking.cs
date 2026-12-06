using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace HamElinKit {
    internal enum Dock { Primary, Secondary, Bottom, Floating }
    internal sealed class PanelPosition {
        public Dock Dock;
        public float X,Y,Width,Height;
    }

    public sealed partial class Lab {
        sealed class Panel {
            internal string Id,Title,Icon;
            internal Dock Home;
            internal Action<Rect> Draw;
            internal Color TabColor;
            internal Rect TabBounds;
            // Window: a closable tool window (Windows.cs), hidden until opened.
            internal bool Window;
            internal float DefaultW,DefaultH;
        }
        static readonly Color32[] tabColors={
            new Color32(48,58,70,255),new Color32(48,65,57,255),new Color32(67,52,66,255),
            new Color32(65,58,48,255),new Color32(48,64,67,255),new Color32(63,56,68,255),
            new Color32(65,61,49,255),new Color32(49,60,70,255),new Color32(56,65,54,255),
            new Color32(69,54,52,255)
        };
        readonly List<Panel> panels=new List<Panel>(),floats=new List<Panel>();
        readonly List<Panel>[] groups={new List<Panel>(),new List<Panel>(),new List<Panel>()};
        readonly Panel[] current=new Panel[3];
        readonly Rect[] dockHeaders=new Rect[3];
        // Enum values and active-tab keys are part of existing workspace.json files.
        static string DockKey(Dock host)=>host==Dock.Primary?"Upper":host==Dock.Secondary?"Lower":host.ToString();
        string DockName(Dock host) {
            if(host==Dock.Primary)return prefs.StackedSidebar?"왼쪽 위":"왼쪽 첫째 칸";
            if(host==Dock.Secondary)return prefs.StackedSidebar?"왼쪽 아래":"왼쪽 둘째 칸";
            return host==Dock.Bottom?"하단":"분리 창";
        }
        string DockAction(Dock host)=>string.Format(KitText.Display("{0}에 도킹"),KitText.Display(DockName(host)));
        Panel dockDrag,raiseFloat;
        Vector2 dockStart,dragOffset,dragPointer;
        bool movedTab,resizingFloat;
        float startWidth,startHeight;
        Rect sideDivider,innerDivider,bottomDivider;

        void RegisterPanels() {
            void Add(string id,string title,string icon,Dock home,Action<Rect> draw) {
                panels.Add(new Panel{Id=id,Title=title,Icon=icon,Home=home,Draw=draw,TabColor=tabColors[panels.Count%tabColors.Length]});
            }
            Add("tools","도구",IcList,Dock.Primary,DrawTools);
            Add("hierarchy","계층",IcLayers,Dock.Primary,DrawHierarchy);
            Add("cheats","치트",IcBolt,Dock.Primary,DrawCheats);
            Add("inspector","인스펙터",IcInfo,Dock.Secondary,DrawInspector);
            void AddWide(Section p)=>Add(p.Id,p.Title,p.Icon,Dock.Bottom,p.Id=="tables"?(Action<Rect>)DrawTables:r=>DrawWidePanel(p,r));
            Add("assets","에셋",IcGrid,Dock.Bottom,DrawBrowser);
            // Terrain height options sit next to the assets they are used with.
            AddWide(pages.First(p=>p.Id==HeightPage));
            Add("console","콘솔",IcList,Dock.Bottom,DrawConsole);
            foreach(var page in pages.Where(p=>p.Wide&&p.Id!=HeightPage))AddWide(page);
            foreach(var page in pages.Where(CanOpenWindow)) {
                var owner=page;
                panels.Add(new Panel{Id=WinId(owner.Id),Title=owner.Title,Icon=owner.Icon,Home=Dock.Floating,Window=true,DefaultW=owner.WindowW,DefaultH=owner.WindowH,
                    Draw=r=>DrawWindowBody(owner,r),TabColor=tabColors[panels.Count%tabColors.Length]});
            }
        }
        bool PanelShown(Panel p)=>!p.Window||prefs.OpenWindows.Contains(p.Id);
        // The Inspector tab takes the title of the page it shows.
        string PanelTitle(Panel p)=>p.Id=="inspector"&&sel.Kind==SelKind.Page?pages.FirstOrDefault(x=>x.Id==sel.Page)?.Title??p.Title:p.Title;
        Panel PanelById(string id)=>panels.First(p=>p.Id==id);
        PanelPosition Position(Panel p) {
            if(!prefs.Panels.TryGetValue(p.Id,out var pos)||pos==null||!Enum.IsDefined(typeof(Dock),pos.Dock))
                prefs.Panels[p.Id]=pos=new PanelPosition{Dock=p.Home};
            return pos;
        }
        void ShowPanel(string id) {
            var p=PanelById(id);
            if(p.Window&&prefs.OpenWindows.Add(p.Id)){PlaceWindow(p);MarkPrefs();}
            var host=Position(p).Dock;
            if(host==Dock.Floating){raiseFloat=focusFloat=p;return;}
            string key=DockKey(host);
            bool visible=host==Dock.Primary?prefs.ShowLeft:host==Dock.Secondary?prefs.ShowRight:prefs.ShowBottom;
            if(visible && prefs.ActivePanels.TryGetValue(key,out var active) && active==id)return;
            prefs.ActivePanels[key]=id;
            if(host==Dock.Primary)prefs.ShowLeft=true;
            if(host==Dock.Secondary)prefs.ShowRight=true;
            if(host==Dock.Bottom)prefs.ShowBottom=true;
            MarkPrefs();
        }
        bool IsPanelVisible(string id) {
            var p=PanelById(id);
            if(!PanelShown(p))return false;
            var host=Position(p).Dock;
            return host==Dock.Floating || (current[(int)host]==p && HostRect(host).width>0);
        }
        Rect HostRect(Dock host)=>host==Dock.Primary?primaryRect:host==Dock.Secondary?secondaryRect:bottomRect;
        Rect PanelRect(Panel p)=>Position(p).Dock==Dock.Floating?FloatingRect(p):HostRect(Position(p).Dock);
        Rect FloatingRect(Panel p) {
            var pos=Position(p);
            float w=Mathf.Min(Screen.width,S(pos.Width>0?pos.Width:p.Home==Dock.Bottom?670:340));
            float h=Mathf.Min(statusRect.y-toolbarRect.yMax,S(pos.Height>0?pos.Height:330));
            return new Rect(Mathf.Clamp(S(pos.X),0,Screen.width-w),Mathf.Clamp(S(pos.Y),toolbarRect.yMax,statusRect.y-h),w,h);
        }
        void ArrangePanel(Panel p,Dock host,Vector2 at) {
            var pos=Position(p);
            pos.Dock=host;
            if(host==Dock.Floating){pos.X=at.x/ui;pos.Y=at.y/ui;}
            ShowPanel(p.Id);MarkPrefs();
        }
        void ResetDockLayout() {
            prefs.Panels.Clear();prefs.ActivePanels.Clear();prefs.OpenWindows.Clear();floats.Clear();raiseFloat=null;
            prefs.PrimaryWidth=Preferences.DefaultPrimaryWidth;prefs.RightW=Preferences.DefaultInspectorWidth;
            prefs.StackedSidebar=false;prefs.UpperShare=.40f;prefs.BottomH=250;
            prefs.ShowLeft=prefs.ShowRight=prefs.ShowBottom=true;
            CancelDockDrag();MarkPrefs();
        }
        void CollectPanels() {
            foreach(var group in groups)group.Clear();
            floats.RemoveAll(p=>Position(p).Dock!=Dock.Floating||!PanelShown(p));
            foreach(var p in panels) {
                if(!PanelShown(p))continue;
                var host=Position(p).Dock;
                if(host!=Dock.Floating)groups[(int)host].Add(p);
                else if(!floats.Contains(p))floats.Add(p);
            }
            // Keep Unity's control IDs stable until the pressed control has seen its release.
            if(!pointerHeld && GUIUtility.hotControl==0){
                if(raiseFloat!=null && floats.Remove(raiseFloat))floats.Add(raiseFloat);
                raiseFloat=null;
            }
            for(int i=0;i<groups.Length;i++) {
                prefs.ActivePanels.TryGetValue(DockKey((Dock)i),out var id);
                current[i]=groups[i].FirstOrDefault(p=>p.Id==id)??groups[i].FirstOrDefault();
            }
        }
        float SidebarLimit(bool twoColumns)=>Screen.width*(twoColumns?.68f:.48f);
        float MinPrimary(float total)=>Mathf.Min(S(164),total*.4f);
        float MinSecondary(float total)=>Mathf.Min(S(228),total*.5f);
        void SidebarRects(bool first,bool second,out Rect primary,out Rect secondary) {
            primary=secondary=default;
            float top=toolbarRect.yMax,height=statusRect.y-top;
            bool columns=first&&second&&!prefs.StackedSidebar;
            float firstWidth=S(prefs.PrimaryWidth),secondWidth=S(prefs.RightW);
            float width=columns?firstWidth+secondWidth:second||prefs.StackedSidebar?secondWidth:firstWidth;
            width=Mathf.Min(width,SidebarLimit(columns));
            if(columns) {
                float split=Mathf.Clamp(Mathf.Round(width*firstWidth/(firstWidth+secondWidth)),MinPrimary(width),width-MinSecondary(width));
                primary=new Rect(0,top,split,height);
                secondary=new Rect(split,top,width-split,height);
            } else {
                float split=first&&second?Mathf.Round(height*Mathf.Clamp(prefs.UpperShare,.16f,.84f)):first?height:0;
                if(first)primary=new Rect(0,top,width,split);
                if(second)secondary=new Rect(0,top+split,width,height-split);
            }
        }
        void ComputeLayout() {
            if(Event.current.type==EventType.Layout || current.All(p=>p==null)&&floats.Count==0)CollectPanels();
            float w=Screen.width,h=Screen.height,th=S(28),sh=S(22),space=h-th-sh;
            bool first=prefs.ShowLeft&&current[0]!=null,second=prefs.ShowRight&&current[1]!=null;
            float bh=prefs.ShowBottom&&current[2]!=null?Mathf.Min(S(prefs.BottomH),space*.60f):0;
            toolbarRect=new Rect(0,0,w,th);statusRect=new Rect(0,h-sh,w,sh);
            SidebarRects(first,second,out primaryRect,out secondaryRect);
            float side=Mathf.Max(primaryRect.xMax,secondaryRect.xMax);
            bottomRect=bh>0?new Rect(side,h-sh-bh,w-side,bh):default;
            viewRect=new Rect(side,th,w-side,space-bh);
            float g=S(5);
            sideDivider=side>0?new Rect(side-g/2,th,g,space):default;
            innerDivider=default;
            if(first&&second)innerDivider=prefs.StackedSidebar?new Rect(0,secondaryRect.y-g/2,side,g):new Rect(secondaryRect.x-g/2,th,g,space);
            bottomDivider=bh>0?new Rect(side,bottomRect.y-g/2,w-side,g):default;
            float cw=PaletteChipWidth();
            float pw=PaletteBaseWidth()+(cw>0?cw+S(5):0);
            paletteRect=new Rect(Mathf.Round(viewRect.center.x-pw/2),viewRect.yMax-S(38),pw,S(30));
        }
        float PaletteBaseWidth()=>S(8)+6*(S(hasIcons?28:42)+S(2))+S(5)+(WorldReady?2*S(28):0);
        float PaletteChipWidth() {
            string name=tool==Tool.Terrain?HeightSummary():brush?.Name;
            if(name==null)return 0;
            float room=viewRect.width-PaletteBaseWidth()-S(17);
            return room<S(70)?0:Mathf.Min(S(170),TextWidth(name,sLabel)+S(46),room);
        }
        bool OverDivider(Vector2 m)=>sideDivider.Contains(m)||innerDivider.Contains(m)||bottomDivider.Contains(m);
        void DrawSplitters() {
            bool columns=innerDivider.width>0&&!prefs.StackedSidebar;
            if(sideDivider.width>0) {
                bool onlyFirst=secondaryRect.width==0&&!prefs.StackedSidebar;
                float width=columns?secondaryRect.width:viewRect.x;
                float max=SidebarLimit(columns)-(columns?primaryRect.width:0);
                float min=Mathf.Min(S(onlyFirst?164:228),max);
                float next=Splitter(sideDivider,width/ui,min/ui,max/ui,true,1);
                if(next!=width/ui) {
                    if(onlyFirst)prefs.PrimaryWidth=next;
                    else {prefs.RightW=next;if(columns)prefs.PrimaryWidth=primaryRect.width/ui;}
                }
            }
            if(columns) {
                float width=viewRect.x;
                float next=Splitter(innerDivider,primaryRect.width/ui,MinPrimary(width)/ui,(width-MinSecondary(width))/ui,true,1);
                if(next!=primaryRect.width/ui){prefs.PrimaryWidth=next;prefs.RightW=width/ui-next;}
            } else if(innerDivider.width>0){
                float space=(statusRect.y-toolbarRect.yMax)/ui;
                prefs.UpperShare=Splitter(innerDivider,prefs.UpperShare*space,space*.16f,space*.84f,false,1)/space;
            }
            if(bottomDivider.width>0)prefs.BottomH=Splitter(bottomDivider,prefs.BottomH,120,Mathf.Max(120,(statusRect.y-toolbarRect.yMax)*.6f/ui),false,-1);
            if(layoutDirty){layoutDirty=false;MarkPrefs();}
        }
        Panel FloatAt(Vector2 m) {
            for(int i=floats.Count-1;i>=0;i--)if(FloatingRect(floats[i]).Contains(m))return floats[i];
            return null;
        }
        // Floating frames share screen coordinates with pickers, asset drags and map tools.
        // Give each pointer gesture to its foremost surface through button release.
        Panel pointerOwner;
        bool pointerHeld;
        void DrawWorkspace() {
            var e=Event.current;
            var type=e.type;
            var under=FloatAt(e.mousePosition);
            if(type==EventType.MouseDown){pointerHeld=true;pointerOwner=focusFloat=under;if(under!=null)raiseFloat=under;}
            var owner=pointerHeld?pointerOwner:under;
            bool pointer=e.isMouse||type==EventType.ScrollWheel;
            bool blockBase=pointer && (owner!=null || PopupOpen);
            if(blockBase)e.type=EventType.Ignore;
            try {
                DrawSplitters();DrawSceneOverlay();
                for(int i=0;i<3;i++){
                    var rect=HostRect((Dock)i);
                    if(rect.width>0)DrawFrame(rect,(Dock)i,current[i],groups[i]);
                }
                DrawToolbar();DrawStatus();DrawPalette();
                if(Painting){foreach(var glow in splitGlow)Fill(glow,kAccent);splitGlow.Clear();}
            } finally {if(blockBase)e.type=type;}
            for(int i=0;i<floats.Count;i++) {
                var p=floats[i];
                var before=e.type;
                bool blockFloat=pointer && (owner!=p || PopupOpen);
                if(blockFloat)e.type=EventType.Ignore;
                try{DrawFrame(FloatingRect(p),Dock.Floating,p,null);}
                finally{if(blockFloat)e.type=before;}
            }
            if(e.rawType==EventType.MouseUp)pointerHeld=false;
        }
        void DrawFrame(Rect r,Dock host,Panel active,List<Panel> tabs) {
            if(active==null)return;
            float head=S(24);
            Fill(r,kWin);Outline(r,kLine);
            var bar=new Rect(r.x+1,r.y+1,r.width-2,head);
            Fill(bar,kDark);
            var menu=new Rect(bar.xMax-S(23),bar.y,S(23),head);
            if(active.Window) {
                var close=menu;menu=new Rect(close.x-S(23),bar.y,S(23),head);
                if(IconButton(close,IcClose,"×","창 닫기")){prefs.OpenWindows.Remove(active.Id);MarkPrefs();}
            }
            if(IconButton(menu,IcDown,"▾","탭 선택 · 도킹 위치"))PanelMenu(active,tabs,new Vector2(menu.x,menu.yMax));
            float end=menu.x;
            if(active.Id=="inspector" && selBack.Count>0) {
                var back=new Rect(end-S(23),bar.y,S(23),head);end=back.x;
                if(IconButton(back,IcLeft,"←","이전 선택으로")){
                    var prev=selBack[selBack.Count-1];selBack.RemoveAt(selBack.Count-1);Select(prev,false);
                }
            }
            int count=tabs?.Count??1;
            // Wrap translated labels. In very short docks, share the last available
            // rows between all tabs so the controls below still have room.
            float room=Mathf.Max(0,end-bar.x);
            int maxRows=Mathf.Max(1,Mathf.FloorToInt(r.height/(3*head)));
            int minPerRow=Mathf.CeilToInt((float)count/maxRows);
            float cap=Mathf.Floor(room/minPerRow);
            float x=bar.x,y=bar.y;
            for(int i=0;i<count;i++) {
                var p=tabs==null?active:tabs[i];
                float textWidth=TextWidth(PanelTitle(p),sTab);
                float iconWidth=hasIcons?S(20):0;
                float width=Mathf.Min(Mathf.Ceil(textWidth)+iconWidth+S(2),cap);
                if(x>bar.x && x+width>end) {
                    if(x<end)TabInput(active,new Rect(x,y,end-x,head),r,tabs);
                    x=bar.x;y+=head;
                    Fill(new Rect(x,y,bar.width,head),kDark);
                }
                p.TabBounds=new Rect(x,y,width,head);
                if(width-iconWidth<Mathf.Min(textWidth,S(28)))iconWidth=0;
                DrawPanelTab(p,p==active,iconWidth);
                TabInput(p,p.TabBounds,r,tabs);
                x=p.TabBounds.xMax;
            }
            if(x<end)TabInput(active,new Rect(x,y,end-x,head),r,tabs);
            float bodyTop=y+head;
            if(host!=Dock.Floating)dockHeaders[(int)host]=new Rect(bar.x,bar.y,bar.width,bodyTop-bar.y);
            var body=new Rect(r.x+1,bodyTop,r.width-2,r.yMax-bodyTop-(host==Dock.Floating?S(9):1));
            drawingPanel=active;
            active.Draw(body);
            drawingPanel=null;
            if(host==Dock.Floating) {
                var grip=new Rect(r.xMax-S(17),r.yMax-S(10),S(16),S(9));
                Fill(grip,kHead);Text(grip,"◢",sSmall);
                if(Pressed(grip)){BeginTabDrag(active,r);resizingFloat=true;startWidth=r.width;startHeight=r.height;}
            }
        }
        void DrawPanelTab(Panel p,bool selected,float iconWidth) {
            if(!Painting)return;
            var tab=p.TabBounds;
            bool hot=Over(tab);
            var face=new Rect(tab.x,tab.y,Mathf.Max(0,tab.width-S(1)),tab.height-S(1));
            Fill(face,Color.Lerp(p.TabColor,Color.white,selected ? .10f : hot ? .065f : 0f));
            if(selected)Fill(new Rect(tab.x,tab.y,face.width,S(2)),kAccent);
            Color ink=selected||hot?(Color)kBright:(Color)kText;
            if(iconWidth>0)Glyph(new Rect(tab.x+S(3),tab.y,S(16),tab.height),p.Icon,ink);
            var label=new Rect(tab.x+iconWidth,tab.y,Mathf.Max(0,face.width-iconWidth),tab.height);
            DrawName(label,KitText.Display(PanelTitle(p)),sTab,ink);
        }
        void PanelMenu(Panel p,List<Panel> tabs,Vector2 at) {
            var items=new List<MenuItem>();
            if(tabs!=null && tabs.Count>1) {
                foreach(var item in tabs)items.Add(new MenuItem(item.Icon,PanelTitle(item),()=>ShowPanel(item.Id)){Checked=item==p});
                items.Add(MenuItem.Line);
            }
            for(int i=0;i<4;i++) {
                var dest=(Dock)i;
                items.Add(new MenuItem(dest==Dock.Floating?IcExpand:IcPin,dest==Dock.Floating?"창으로 분리":DockAction(dest),
                    ()=>ArrangePanel(p,dest,viewRect.center-new Vector2(S(120),S(90))),dest==Position(p).Dock));
            }
            items.Add(MenuItem.Line);
            items.Add(new MenuItem(IcLayers,prefs.StackedSidebar?"왼쪽 두 칸 나란히 놓기":"왼쪽 두 칸 위아래로 놓기",
                ()=>{prefs.StackedSidebar=!prefs.StackedSidebar;MarkPrefs();}));
            OpenMenu(at,items);
        }
        void TabInput(Panel p,Rect tab,Rect frame,List<Panel> tabs) {
            Tip(tab,PanelTitle(p)+" · 끌어서 분리하거나 도킹 · 우클릭으로 위치 선택");
            if(Pressed(tab,1)){PanelMenu(p,tabs,Event.current.mousePosition);return;}
            if(!Pressed(tab))return;
            ShowPanel(p.Id);BeginTabDrag(p,frame);
        }
        void BeginTabDrag(Panel p,Rect frame) {
            dockDrag=p;dockStart=dragPointer=Event.current.mousePosition;
            dragOffset=new Vector2(Mathf.Min(dockStart.x-frame.x,S(100)),dockStart.y-frame.y);
            movedTab=resizingFloat=false;sceneDown=false;
        }
        void CancelDockDrag(){dockDrag=null;movedTab=resizingFloat=pointerHeld=false;}
        Rect DropTarget(Dock host) {
            if(host==Dock.Bottom)return new Rect(viewRect.center.x-S(59),statusRect.y-S(48),S(118),S(32));
            SidebarRects(true,true,out var first,out var second);
            var slot=host==Dock.Primary?first:second;
            float width=Mathf.Min(S(128),slot.width-S(4));
            return new Rect(slot.center.x-width/2,slot.y+slot.height*.27f,width,S(32));
        }
        Dock DropHost(Vector2 m) {
            for(int i=0;i<3;i++){
                var host=(Dock)i;
                if(DropTarget(host).Contains(m)||(HostRect(host).width>0 && dockHeaders[i].Contains(m)))return host;
            }
            // A tab dragged to the free edge can open the adjacent dock even when it is hidden or empty.
            if(primaryRect.Contains(m) && (prefs.StackedSidebar?primaryRect.yMax-m.y:primaryRect.xMax-m.x)<S(22))return Dock.Secondary;
            if(secondaryRect.Contains(m) && (prefs.StackedSidebar?m.y-secondaryRect.y:m.x-secondaryRect.x)<S(22))return Dock.Primary;
            return Dock.Floating;
        }
        void HandleTabDrag() {
            if(dockDrag==null)return;
            var e=Event.current;
            if(e.type!=EventType.MouseDrag && e.type!=EventType.MouseUp)return;
            dragPointer=e.mousePosition;
            if((dragPointer-dockStart).magnitude>S(5))movedTab=true;
            if(resizingFloat){
                var pos=Position(dockDrag);
                pos.Width=Mathf.Clamp((startWidth+dragPointer.x-dockStart.x)/ui,240,Screen.width/ui);
                pos.Height=Mathf.Clamp((startHeight+dragPointer.y-dockStart.y)/ui,140,Screen.height/ui);
            }
            if(e.type==EventType.MouseUp){
                if(resizingFloat)MarkPrefs();
                else if(movedTab)ArrangePanel(dockDrag,DropHost(dragPointer),dragPointer-dragOffset);
                CancelDockDrag();swallowThrough=Time.frameCount+1;
            }
            e.Use();
        }
        void DrawDockPreview() {
            if(!Painting || dockDrag==null || !movedTab || resizingFloat)return;
            var dest=DropHost(dragPointer);
            if(dest==Dock.Primary||dest==Dock.Secondary){
                bool first=dest==Dock.Primary || primaryRect.width>0 && (groups[0].Count>1 || Position(dockDrag).Dock!=Dock.Primary);
                bool second=dest==Dock.Secondary || secondaryRect.width>0 && (groups[1].Count>1 || Position(dockDrag).Dock!=Dock.Secondary);
                SidebarRects(first,second,out var a,out var b);
                var slot=dest==Dock.Primary?a:b;
                Fill(slot,new Color(kAccent.r/255f,kAccent.g/255f,kAccent.b/255f,.15f));Outline(slot,kAccent);
            }
            for(int i=0;i<3;i++){
                var r=DropTarget((Dock)i);Fill(r,dest==(Dock)i?kSel:kBar);Outline(r,kAccent);Text(r,Fit(DockAction((Dock)i),sCenter,r.width),sCenter);
            }
            if(dest==Dock.Floating){
                var pos=Position(dockDrag);
                float w=S(pos.Width>0?pos.Width:dockDrag.Home==Dock.Bottom?670:340);
                float h=S(pos.Height>0?pos.Height:330);
                w=Mathf.Min(w,Screen.width);h=Mathf.Min(h,statusRect.y-toolbarRect.yMax);
                var corner=dragPointer-dragOffset;
                Outline(new Rect(Mathf.Clamp(corner.x,0,Screen.width-w),Mathf.Clamp(corner.y,toolbarRect.yMax,statusRect.y-h),w,h),kAccent);
                var r=new Rect(dragPointer.x+S(10),dragPointer.y+S(8),S(135),S(24));
                Fill(r,kBar);Outline(r,kAccent);Text(r,dockDrag.Title+" · 분리 창",sCenter);
            }
        }
    }
}
