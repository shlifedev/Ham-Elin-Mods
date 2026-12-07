using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace HamElinKit {
    // Bags and equipment window for content.inventory. The owner (player, selected character or
    // selected tile) is a segmented switch; its things are a thumbnail grid with a breadcrumb into
    // containers, and characters get an equipment strip. Clicking an item selects it, so the
    // Inspector edits it; the action strip runs the page's ct.inv.* commands on it.
    public sealed partial class Lab {
        sealed class InventoryCell { internal Thing Thing; internal Thumb Thumb; }
        sealed class InventorySlot { internal BodySlot Slot; internal string Name; internal Thumb Icon, Worn; internal Thing Thing; }
        sealed class InventoryAct { internal string Icon,Label,Tip; internal Action Run; internal int Style; }

        const int InventoryPlayer=0,InventoryChara=1,InventoryTile=2;
        static readonly string[] inventoryModeLabels={"플레이어","선택한 인물","선택한 칸"};
        static readonly string[] inventoryModeIcons={IcPerson,IcPeople,IcTarget};
        static readonly string[] inventoryModeTips={"플레이어 가방과 장비","지도나 계층에서 선택한 인물의 소지품과 장비","선택한 칸에 놓인 물건"};
        const string InventorySlotIcons="Media/Graphics/Icon/Element/";

        int inventoryMode;
        string inventoryQuery="",inventoryOwnerKey,inventoryBuiltKey;
        bool inventoryShowEquip=true,inventoryActed,inventoryDirty=true;
        float inventoryAt;
        Vector2 inventoryScroll;
        readonly List<Thing> inventoryPath=new List<Thing>();
        readonly List<InventoryCell> inventoryCells=new List<InventoryCell>();
        readonly List<InventorySlot> inventorySlots=new List<InventorySlot>();
        readonly Dictionary<string,Thumb> inventorySlotIcons=new Dictionary<string,Thumb>();
        Card inventoryOwner;
        Point inventoryPoint;
        int inventoryStacks,inventoryCount=1;
        Thing inventoryCountFor;
        GUIStyle inventoryBadgeStyle,inventoryCenterStyle,inventoryBadgeBase;

        partial void RegisterInventoryWindow() { Window("content.inventory",520,460,DrawInventoryWindow); }

        void InventoryStyles() {
            if(inventoryBadgeBase==sSmall&&inventoryBadgeStyle!=null)return;
            inventoryBadgeBase=sSmall;
            inventoryBadgeStyle=new GUIStyle(sSmall){alignment=TextAnchor.LowerRight,padding=new RectOffset(0,(int)S(2),0,0),clipping=TextClipping.Overflow};
            inventoryCenterStyle=new GUIStyle(sSmall){alignment=TextAnchor.MiddleCenter};
        }

        // ── state ──
        Chara InventoryTargetChara()=>TargetCard as Chara;
        void InventoryResolveOwner() {
            inventoryOwner=null;inventoryPoint=null;
            if(inventoryMode==InventoryPlayer)inventoryOwner=EClass.pc;
            else if(inventoryMode==InventoryChara)inventoryOwner=InventoryTargetChara();
            else {
                var p=TargetPoint;
                if(p!=null&&p.IsInBounds)inventoryPoint=p;
            }
            string key=inventoryMode+":"+(inventoryOwner!=null?inventoryOwner.uid.ToString():inventoryPoint!=null?inventoryPoint.x+","+inventoryPoint.z:"-");
            if(key!=inventoryOwnerKey){inventoryOwnerKey=key;inventoryPath.Clear();inventoryScroll=Vector2.zero;inventoryDirty=true;}
        }
        bool InventoryHasOwner=>inventoryOwner!=null||inventoryPoint!=null;
        // Top-level things of the owner: a character's unequipped things, or what lies on the tile.
        IEnumerable<Thing> InventoryTop() {
            if(inventoryOwner!=null)return inventoryOwner.things.Where(t=>t!=null&&!t.isDestroyed&&!t.isEquipped);
            if(inventoryPoint!=null&&inventoryPoint.Things!=null)return inventoryPoint.Things.Where(t=>t!=null&&!t.isDestroyed);
            return Enumerable.Empty<Thing>();
        }
        // True when the thing belongs to the shown owner, so the ct.inv commands can resolve its UID.
        bool InventoryOwns(Thing t) {
            if(t==null||t.isDestroyed)return false;
            var root=t.GetRootCard();
            if(inventoryOwner!=null)return root==inventoryOwner;
            return inventoryPoint!=null&&root is Thing&&root.ExistsOnMap&&root.pos.Equals(inventoryPoint);
        }
        // Containers from the owner down to the thing, excluding the owner itself.
        List<Thing> InventoryChain(Thing t) {
            var chain=new List<Thing>();
            for(Card c=t;c is Thing;c=c.parent as Card)chain.Insert(0,(Thing)c);
            return chain;
        }
        static bool InventoryOpenable(Thing t)=>t!=null&&(t.IsContainer||t.things.Count>0);

        void InventoryRebuild() {
            inventoryCells.Clear();inventorySlots.Clear();inventoryStacks=0;
            if(!InventoryHasOwner)return;
            // Drop breadcrumb entries that were moved, destroyed or left the owner.
            var top=InventoryTop().ToList();
            for(int i=0;i<inventoryPath.Count;i++) {
                var t=inventoryPath[i];
                bool ok=t!=null&&!t.isDestroyed&&(i==0?top.Contains(t):t.parent==inventoryPath[i-1]);
                if(!ok){inventoryPath.RemoveRange(i,inventoryPath.Count-i);break;}
            }
            string q=inventoryQuery.Trim();
            IEnumerable<Thing> shown;
            if(q.Length>0) {
                var hits=new List<Thing>();
                var pending=new Stack<Thing>(Enumerable.Reverse(inventoryOwner!=null?inventoryOwner.things.Where(t=>t!=null).ToList():top));
                while(pending.Count>0&&hits.Count<2000) {
                    var t=pending.Pop();
                    if(t==null||t.isDestroyed)continue;
                    if(Matches(t.Name,q)||Matches(t.id,q)||t.uid.ToString()==q)hits.Add(t);
                    for(int i=t.things.Count-1;i>=0;i--)pending.Push(t.things[i]);
                }
                shown=hits;
            } else shown=inventoryPath.Count>0?inventoryPath[inventoryPath.Count-1].things.Where(t=>t!=null&&!t.isDestroyed):top;
            foreach(var t in shown)inventoryCells.Add(new InventoryCell{Thing=t,Thumb=CardThumb(t)});
            inventoryStacks=inventoryPath.Count>0?inventoryPath[inventoryPath.Count-1].things.Count:top.Count;
            var chara=inventoryOwner as Chara;
            if(chara?.body?.slots==null)return;
            foreach(var slot in chara.body.slots.Where(s=>s!=null&&s.elementId!=0&&s.elementId!=44).OrderBy(s=>chara.body.GetSortVal(s))) {
                string name;
                try { name=slot.name; } catch(Exception) { name="#"+slot.elementId; }
                var thing=slot.thing!=null&&!slot.thing.isDestroyed?slot.thing:null;
                inventorySlots.Add(new InventorySlot{Slot=slot,Name=name,Icon=InventorySlotIcon(slot),Thing=thing,Worn=thing!=null?CardThumb(thing):default(Thumb)});
            }
        }
        Thumb InventorySlotIcon(BodySlot slot) {
            string alias;
            try { alias=slot.element.alias; } catch(Exception) { return Icon(IcShield,kDim); }
            if(inventorySlotIcons.TryGetValue(alias,out var t))return t;
            Sprite s=null;
            try { s=SpriteSheet.Get(InventorySlotIcons,"eq_"+alias); } catch(Exception) { }
            return inventorySlotIcons[alias]=s?new Thumb{Sprite=s,Tint=Color.white}:Icon(IcShield,kDim);
        }

        // ── window ──
        void DrawInventoryWindow(Rect body) {
            InventoryStyles();
            InventoryResolveOwner();
            var e=Event.current;
            if(e.type==EventType.Layout&&(inventoryDirty||Time.realtimeSinceStartup>=inventoryAt||inventoryBuiltKey!=inventoryOwnerKey)) {
                inventoryDirty=false;inventoryAt=Time.realtimeSinceStartup+0.5f;inventoryBuiltKey=inventoryOwnerKey;
                InventoryRebuild();
            }
            float pad=S(4),y=body.y+pad;
            // Owner switch and search: one row when wide, two when narrow.
            bool wide=body.width>=S(430);
            float segW=wide?Mathf.Min(S(300),body.width*0.58f):body.width-pad*2;
            DrawInventoryModes(new Rect(body.x+pad,y,segW,RH));
            var search=wide?new Rect(body.x+pad*2+segW,y,body.xMax-pad-(body.x+pad*2+segW),RH):new Rect(body.x+pad,y+RH+pad,body.width-pad*2,RH);
            string q=SearchField(search,inventoryQuery,"이름, ID, UID 검색","lab.win.inventory.search");
            if(q!=inventoryQuery){inventoryQuery=q;inventoryScroll=Vector2.zero;inventoryDirty=true;}
            y=search.yMax+pad;
            var header=new Rect(body.x,y,body.width,S(24));
            DrawInventoryHeader(header);
            y=header.yMax;
            float statusH=inventoryActed?RH:0;
            float stripH=S(46);
            var bottom=new Rect(body.x,body.yMax-stripH-statusH,body.width,stripH);
            if(!InventoryHasOwner){DrawInventoryEmpty(new Rect(body.x,y,body.width,body.yMax-y));return;}
            if(inventoryOwner is Chara&&inventoryShowEquip&&inventorySlots.Count>0) {
                float h=DrawInventoryEquip(new Rect(body.x,y,body.width,bottom.y-y));
                y+=h;
            }
            DrawInventoryGrid(new Rect(body.x,y,body.width,Mathf.Max(0,bottom.y-y)));
            DrawInventoryActions(bottom);
            if(statusH>0) {
                var line=new Rect(body.x,bottom.yMax,body.width,statusH);
                Fill(line,new Color32(46,46,46,255));
                Color ink=statusKind==2?(Color)kBad:(Color)kDim;
                string text=KitText.Display(status);
                // The right end stays clear of the window resize grip.
                DrawLiteral(new Rect(line.x+S(6),line.y,line.width-S(26),line.height),FitLiteral(text,sSmall,line.width-S(26)),sSmall,ink);
                Tip(line,status);
            }
        }

        void DrawInventoryModes(Rect r) {
            float w=Mathf.Floor(r.width/3);
            for(int i=0;i<3;i++) {
                var cell=new Rect(r.x+i*w,r.y,i==2?r.xMax-(r.x+i*w):w,r.height);
                bool on=inventoryMode==i;
                string tip=inventoryModeTips[i];
                if(i==InventoryChara){var c=InventoryTargetChara();if(c!=null)tip+="\n"+c.Name;}
                if(Button(cell,"",on?sSegOn:sSeg,tip)&&!on){inventoryMode=i;inventoryOwnerKey=null;inventoryDirty=true;}
                bool icon=hasIcons;
                float iw=icon?S(16):0,tw=cell.width-iw-S(6);
                string label=Fit(inventoryModeLabels[i],sLabel,tw);
                float lw=Mathf.Min(tw,sLabel.CalcSize(new GUIContent(label)).x);
                float x=Mathf.Round(cell.center.x-(iw+lw)*0.5f);
                bool dim=i==InventoryChara&&InventoryTargetChara()==null;
                Color ink=on?Color.white:dim?(Color)kDim:(Color)kText;
                if(icon)Glyph(new Rect(x,cell.y,iw,cell.height),inventoryModeIcons[i],ink);
                DrawLiteral(new Rect(x+iw,cell.y,lw+S(2),cell.height),label,sLabel,ink);
            }
        }

        // Owner thumbnail, breadcrumb into containers, and the key numbers on the right.
        void DrawInventoryHeader(Rect r) {
            Fill(r,new Color32(52,52,52,255));Fill(new Rect(r.x,r.yMax-1,r.width,1),kLine);
            float x=r.x+S(5);
            var thumbRect=new Rect(x,r.y+S(2),r.height-S(4),r.height-S(4));
            if(inventoryOwner!=null)DrawThumb(thumbRect,CardThumb(inventoryOwner));
            else Glyph(thumbRect,inventoryMode==InventoryChara?IcCursor:IcTarget,kDim);
            x=thumbRect.xMax+S(4);
            float right=r.xMax-S(4);
            if(inventoryOwner is Chara) {
                var eq=new Rect(right-S(22),r.y+S(2),S(22),r.height-S(4));
                if(IconButton(eq,IcShield,"E",inventoryShowEquip?"장비 칸 숨기기":"장비 칸 보기",inventoryShowEquip))inventoryShowEquip=!inventoryShowEquip;
                right=eq.x-S(4);
            }
            string stats=InventoryStats();
            if(stats.Length>0) {
                float sw=Mathf.Min(sSmall.CalcSize(new GUIContent(stats)).x+S(2),(right-x)*0.5f);
                DrawLiteral(new Rect(right-sw,r.y,sw,r.height),FitLiteral(stats,sSmall,sw),sSmall,kDim);
                Tip(new Rect(right-sw,r.y,sw,r.height),stats);
                right-=sw+S(6);
            }
            DrawInventoryCrumbs(new Rect(x,r.y,right-x,r.height));
        }
        string InventoryStats() {
            if(!InventoryHasOwner)return "";
            if(inventoryQuery.Trim().Length>0)return string.Format(KitText.Display("검색 결과 {0}개"),inventoryCells.Count);
            string stacks=string.Format(KitText.Display("{0}묶음"),inventoryStacks);
            if(inventoryPath.Count==0&&inventoryOwner is Chara c)
                return stacks+" · "+string.Format(KitText.Display("무게 {0} / {1} s"),(c.ChildrenWeight/1000f).ToString("0.0"),(c.WeightLimit/1000f).ToString("0.0"));
            if(inventoryPath.Count>0) {
                var box=inventoryPath[inventoryPath.Count-1];
                int grid=box.things.GridSize;
                return grid>0?stacks+" / "+grid:stacks;
            }
            return stacks;
        }
        void DrawInventoryCrumbs(Rect r) {
            if(!InventoryHasOwner) {
                Text(r,Fit(inventoryMode==InventoryChara?"선택한 인물 없음":"선택한 칸 없음",sBold,r.width),sBold,kDim);
                return;
            }
            // Crumb 0 is the owner; crumb i (i>0) is inventoryPath[i-1].
            int n=inventoryPath.Count+1;
            var labels=new string[n];
            labels[0]=inventoryOwner==EClass.pc?KitText.Display("플레이어의 가방"):inventoryOwner!=null?inventoryOwner.NameSimple:string.Format(KitText.Display("좌표 ({0}, {1})"),inventoryPoint.x,inventoryPoint.z);
            for(int i=1;i<n;i++)labels[i]=inventoryPath[i-1].NameSimple;
            float sep=S(14),maxCrumb=Mathf.Max(S(60),r.width*0.45f);
            var widths=labels.Select((l,i)=>Mathf.Min(maxCrumb,(i==n-1?sBold:sLabel).CalcSize(new GUIContent(l)).x)).ToArray();
            int first=0;float total=widths.Sum()+sep*(n-1);
            float ellipsis=sLabel.CalcSize(new GUIContent("…")).x+sep;
            while(first<n-1&&total+(first>0?ellipsis:0)>r.width){total-=widths[first]+sep;first++;}
            float x=r.x;
            if(first>0) {
                var er=new Rect(x,r.y,ellipsis-sep,r.height);
                if(Over(er))Fill(er,kHover);
                DrawLiteral(er,"…",sLabel,kText);
                Tip(er,string.Join(" › ",labels.Take(first).ToArray()));
                if(Pressed(er))InventoryGoTo(first-1);
                x+=ellipsis-sep;Tri(new Rect(x,r.y,sep,r.height),false,kDim);x+=sep;
            }
            for(int i=first;i<n;i++) {
                bool last=i==n-1;
                float w=Mathf.Min(widths[i],r.xMax-x);
                if(w<=S(8))break;
                var cr=new Rect(x,r.y,w,r.height);
                if(!last&&Over(cr))Fill(cr,kHover);
                DrawName(cr,labels[i],last?sBold:sLabel,last?(Color)kBright:(Color)new Color32(170,196,222,255));
                if(!last){Tip(cr,KitText.Display("이 단계로 돌아가기")+"\n"+labels[i]);if(Pressed(cr))InventoryGoTo(i);}
                x+=w;
                if(!last){Tri(new Rect(x,r.y,sep,r.height),false,kDim);x+=sep;}
            }
        }
        // Keeps the first `depth` containers of the breadcrumb.
        void InventoryGoTo(int depth) {
            if(depth<inventoryPath.Count)inventoryPath.RemoveRange(depth,inventoryPath.Count-depth);
            inventoryQuery="";inventoryScroll=Vector2.zero;inventoryDirty=true;
        }
        void InventoryOpen(Thing t) {
            var chain=InventoryChain(t);
            inventoryPath.Clear();inventoryPath.AddRange(chain);
            inventoryQuery="";inventoryScroll=Vector2.zero;inventoryDirty=true;GUIUtility.keyboardControl=0;
        }

        void DrawInventoryEmpty(Rect r) {
            string text=inventoryMode==InventoryChara?"지도나 계층 패널에서 인물을 선택하면 소지품과 장비가 표시됩니다.":"지도에서 칸을 선택하면 그 칸의 물건이 표시됩니다.";
            Glyph(new Rect(r.x+S(8),r.y+S(10),S(18),S(18)),inventoryMode==InventoryChara?IcCursor:IcTarget,kDim);
            var style=sDimWrap;
            string fitted=FitLines(text,style,r.width-S(44),3);
            DrawLiteral(new Rect(r.x+S(30),r.y+S(10),r.width-S(40),S(60)),fitted,style,kDim);
            var b=new Rect(r.x+S(30),r.y+S(70),Mathf.Min(S(150),r.width-S(40)),RH);
            if(b.yMax<r.yMax&&IconTextButton(b,IcPerson,"플레이어 가방 보기",null)){inventoryMode=InventoryPlayer;inventoryOwnerKey=null;inventoryDirty=true;}
        }

        // Body slots in game order; returns the height used.
        float DrawInventoryEquip(Rect area) {
            float cell=S(30),gap=S(2);
            float avail=area.width-S(8);
            int n=inventorySlots.Count;
            int perRow=Mathf.Max(1,Mathf.FloorToInt((avail+gap)/(cell+gap)));
            int rows=(n+perRow-1)/perRow;
            // At most half of the space below the header; smaller cells before hiding slots.
            int fit=Mathf.Max(1,Mathf.FloorToInt((area.height*0.5f-S(6)+gap)/(cell+gap)));
            if(rows>fit) {
                rows=fit;perRow=Mathf.CeilToInt(n/(float)rows);
                cell=Mathf.Max(S(20),Mathf.Floor((avail+gap)/perRow)-gap);
                perRow=Mathf.Max(1,Mathf.FloorToInt((avail+gap)/(cell+gap)));
            }
            float h=rows*(cell+gap)+S(6);
            var strip=new Rect(area.x,area.y,area.width,h);
            Fill(strip,new Color32(46,46,46,255));Fill(new Rect(strip.x,strip.yMax-1,strip.width,1),kLine);
            int max=Mathf.Min(n,rows*perRow);
            for(int i=0;i<max;i++) {
                var s=inventorySlots[i];
                var r=new Rect(area.x+S(4)+(i%perRow)*(cell+gap),area.y+S(3)+(i/perRow)*(cell+gap),cell,cell);
                var t=s.Thing;
                bool live=t!=null&&!t.isDestroyed&&t.isEquipped;
                bool selected=live&&sel.Kind==SelKind.Card&&sel.Card==t;
                Fill(r,selected?(Color)kSel:Over(r)?(Color)kHover:(Color)new Color32(36,36,36,255));
                Outline(r,live?(Color)new Color32(76,146,214,160):(Color)new Color32(60,60,60,255));
                var inner=new Rect(r.x+S(2),r.y+S(2),r.width-S(4),r.height-S(4));
                if(live)DrawThumb(inner,s.Worn);else DrawThumb(inner,s.Icon,0.35f);
                Tip(r,s.Name+"\n"+(live?t.Name+"\n"+KitText.Display("클릭: 선택  ·  우클릭: 메뉴"):KitText.Display("빈 칸")));
                if(!live)continue;
                if(Pressed(r,1)){SelectCard(t);InventoryMenu(t);}
                else if(Pressed(r))SelectCard(t);
            }
            return h;
        }

        void DrawInventoryGrid(Rect area) {
            if(area.height<S(10))return;
            float cell=S(40);
            if(inventoryCells.Count==0) {
                string text=inventoryQuery.Trim().Length>0?"검색 결과가 없습니다.":inventoryPath.Count>0?"비어 있습니다.":inventoryPoint!=null?"이 칸에는 물건이 없습니다.":"소지품이 없습니다.";
                Text(new Rect(area.x+S(10),area.y+S(8),area.width-S(20),RH),Fit(text,sDim,area.width-S(20)),sDim);
                if(inventoryPath.Count>0) {
                    var b=new Rect(area.x+S(10),area.y+S(8)+RH+S(4),Mathf.Min(S(130),area.width-S(20)),RH);
                    if(IconTextButton(b,IcUp,"상위로",null))InventoryGoTo(inventoryPath.Count-1);
                }
                return;
            }
            float bar=skin.verticalScrollbar.fixedWidth;
            float inner=area.width-S(8);
            int perRow=Mathf.Max(1,Mathf.FloorToInt(inner/cell));
            int rows=(inventoryCells.Count+perRow-1)/perRow;
            float contentH=rows*cell+S(8);
            if(contentH>area.height){perRow=Mathf.Max(1,Mathf.FloorToInt((inner-bar)/cell));rows=(inventoryCells.Count+perRow-1)/perRow;contentH=rows*cell+S(8);}
            bool scroll=contentH>area.height;
            var view=new Rect(0,0,area.width-(scroll?bar:0),Mathf.Max(contentH,1));
            inventoryScroll=UnityEngine.GUI.BeginScrollView(area,inventoryScroll,view,false,false);
            int firstRow=Mathf.Max(0,Mathf.FloorToInt((inventoryScroll.y-S(4))/cell)),lastRow=Mathf.Min(rows-1,Mathf.CeilToInt((inventoryScroll.y+area.height)/cell));
            bool searching=inventoryQuery.Trim().Length>0;
            Thing open=null,menu=null;
            for(int row=firstRow;row<=lastRow;row++)
                for(int col=0;col<perRow;col++) {
                    int i=row*perRow+col;
                    if(i>=inventoryCells.Count)break;
                    var c=inventoryCells[i];
                    var t=c.Thing;
                    if(t==null||t.isDestroyed)continue;
                    var r=new Rect(S(4)+col*cell,S(4)+row*cell,cell-S(2),cell-S(2));
                    bool selected=sel.Kind==SelKind.Card&&sel.Card==t;
                    Fill(r,selected?(Color)kSel:Over(r)?(Color)kHover:(Color)new Color32(44,44,44,255));
                    if(selected)Outline(r,kAccent);
                    else if(t.isEquipped)Outline(r,new Color32(76,146,214,160));
                    DrawThumb(new Rect(r.x+S(3),r.y+S(3),r.width-S(6),r.height-S(6)),c.Thumb);
                    if(InventoryOpenable(t)) {
                        // Container tab in the lower left: it can be opened.
                        var tab=new Rect(r.x+1,r.yMax-S(12)-1,S(12),S(12));
                        Fill(tab,new Color32(150,112,48,235));Tri(tab,false,Color.white);
                    }
                    if(t.IsInstalled)Glyph(new Rect(r.xMax-S(13),r.y,S(13),S(13)),IcPin,kDim);
                    if(t.Num>1) {
                        string n=t.Num>9999?"9999+":t.Num.ToString();
                        var nr=new Rect(r.x,r.y,r.width,r.height-S(1));
                        DrawLiteral(new Rect(nr.x+1,nr.y+1,nr.width,nr.height),n,inventoryBadgeStyle,new Color(0,0,0,0.9f));
                        DrawLiteral(nr,n,inventoryBadgeStyle,Color.white);
                    }
                    string where=searching&&t.parent is Card holder&&holder!=inventoryOwner?"\n"+KitText.Display("들어 있는 곳")+": "+holder.NameSimple:"";
                    string flags=(t.isEquipped?"\n"+KitText.Display("착용 중"):"")+(t.IsInstalled?"\n"+KitText.Display("설치됨"):"")+(InventoryOpenable(t)?"\n"+string.Format(KitText.Display("{0}묶음"),t.things.Count):"");
                    string hint=InventoryOpenable(t)?"클릭: 선택  ·  더블클릭: 열기  ·  우클릭: 메뉴":"클릭: 선택  ·  우클릭: 메뉴";
                    Tip(r,t.Name+"\n"+t.id+"  #"+t.uid+where+flags+"\n"+KitText.Display(hint));
                    var e=Event.current;
                    if(e.type==EventType.MouseDown&&Over(r)) {
                        if(e.button==1){e.Use();SelectCard(t);menu=t;}
                        else if(e.button==0){e.Use();GUIUtility.keyboardControl=0;SelectCard(t);if(e.clickCount>=2&&InventoryOpenable(t))open=t;}
                    }
                }
            UnityEngine.GUI.EndScrollView();
            if(open!=null)InventoryOpen(open);
            if(menu!=null)InventoryMenu(menu);
        }

        // ── actions ──
        // The ct.inv commands that apply to the thing, in the order the strip shows them.
        List<InventoryAct> InventoryActs(Thing t) {
            var list=new List<InventoryAct>();
            if(t==null||t.isDestroyed)return list;
            string key=t.uid.ToString();
            var holder=t.parent as Card;
            var root=t.GetRootCard();
            string count=InventoryCountArg(t);
            bool loose=!t.isEquipped&&!t.IsInstalled;
            void Add(string icon,string label,string tip,Action run,int style=0)=>list.Add(new InventoryAct{Icon=icon,Label=label,Tip=tip,Run=run,Style=style});
            if(InventoryOpenable(t)&&!inventoryPath.Contains(t))Add(IcFolderOpen,"열기","보관함 안의 물건을 봅니다.",()=>InventoryOpen(t),1);
            if(t.isEquipped)Add(IcShield,"착용 해제","착용을 풀고 소지품으로 되돌립니다.",()=>InventoryDo("ct.inv.unequip",key));
            else if(holder is Chara wearer&&t.IsEquipmentOrRangedOrAmmo)Add(IcShield,"착용","알맞은 신체 부위에 착용합니다.",()=>InventoryDo("ct.inv.equip",CardKey(wearer),key));
            if(loose&&holder!=EClass.pc)Add(IcBag,"가방으로 옮기기","플레이어의 가방으로 옮깁니다.",()=>InventoryDo("ct.inv.move",key,"pc",count));
            var target=InventoryTargetChara();
            if(loose&&target!=null&&!target.IsPC&&root!=target)
                Add(IcPeople,"선택한 인물에게","선택한 인물의 소지품으로 옮깁니다."+"\n"+target.Name,()=>InventoryDo("ct.inv.move",key,CardKey(target),count));
            if(loose&&holder!=null) {
                if(root==EClass.pc)Add(IcDown,"발밑에 내려놓기","플레이어가 서 있는 칸에 내려놓습니다.",()=>InventoryDrop(key,count));
                else Add(IcDown,"바닥에 놓기","선택한 좌표의 바닥에 내려놓습니다.",()=>InventoryDo("ct.inv.move",key,"ground",count));
            }
            if(loose)Add(IcBox,"보관함에…","가까운 보관함을 골라 넣습니다.",()=>InventoryContainerMenu(t,count));
            return list;
        }
        // Empty means the whole stack, as the command expects.
        string InventoryCountArg(Thing t)=>t.Num<=1||inventoryCountFor!=t||inventoryCount>=t.Num?"":inventoryCount.ToString();
        void InventoryDo(string id,params string[] args) {
            inventoryActed=true;
            Do(id,args);
            inventoryDirty=true;inventoryCountFor=null;
        }
        // The player's feet: target the player's tile for the command, then restore the selection.
        void InventoryDrop(string key,string count) {
            var keep=pickedPoint;var card=pickedCard;
            SetTarget(EClass.pc.pos,null);
            inventoryActed=true;
            Do("ct.inv.move",key,"ground",count);
            pickedPoint=keep;pickedCard=card;
            inventoryDirty=true;inventoryCountFor=null;
        }
        void InventoryContainerMenu(Thing t,string count) {
            var boxes=CtOwners().OfType<Thing>().Where(b=>b!=t&&b!=t.parent&&!b.isDestroyed&&!InventoryInside(b,t)).Take(40).ToList();
            var at=GUIUtility.GUIToScreenPoint(Event.current.mousePosition);
            if(boxes.Count==0){OpenMenu(at,new MenuItem(IcInfo,"넣을 수 있는 보관함이 없습니다.",null,true));return;}
            OpenMenu(at,boxes.Select(b=>new MenuItem(IcBox,b.NameSimple,()=>InventoryDo("ct.inv.move",t.uid.ToString(),b.uid.ToString(),count),false,CtPlace(b))));
        }
        // True when `box` lies inside `t`, so moving t into it would loop.
        static bool InventoryInside(Thing box,Thing t) {
            for(Card c=box;c!=null;c=c.parent as Card)if(c==t)return true;
            return false;
        }
        void InventoryMenu(Thing t) {
            var acts=InventoryActs(t);
            if(acts.Count==0)return;
            var at=GUIUtility.GUIToScreenPoint(Event.current.mousePosition);
            OpenMenu(at,acts.Select(a=>new MenuItem(a.Icon,a.Label,a.Run)));
        }

        // Selected item: name and count on top, the command buttons below.
        void DrawInventoryActions(Rect r) {
            Fill(r,new Color32(48,48,48,255));Fill(new Rect(r.x,r.y,r.width,1),kLine);
            var t=sel.Kind==SelKind.Card?sel.Card as Thing:null;
            if(!InventoryOwns(t)) {
                string hint=InventoryHasOwner?"물건을 클릭하면 선택되고 인스펙터에서 편집할 수 있습니다.":"";
                if(hint.Length>0) {
                    Glyph(new Rect(r.x+S(6),r.y,S(16),r.height),IcInfo,kDim);
                    string fitted=FitLines(hint,sDimWrap,r.width-S(32),2);
                    DrawLiteral(new Rect(r.x+S(24),r.y+S(5),r.width-S(30),r.height-S(6)),fitted,sDimWrap,kDim);
                }
                return;
            }
            if(inventoryCountFor!=t){inventoryCountFor=t;inventoryCount=t.Num;}
            inventoryCount=Mathf.Clamp(inventoryCount,1,Mathf.Max(1,t.Num));
            var top=new Rect(r.x+S(4),r.y+S(2),r.width-S(8),RH);
            DrawThumb(new Rect(top.x,top.y,RH,RH),CardThumb(t));
            float right=top.xMax;
            if(t.Num>1&&!t.isEquipped) {
                // Quantity for moves: −/+ (Shift ×10); the number toggles between all and one.
                var plus=new Rect(right-S(20),top.y,S(20),RH);
                string label=inventoryCount+" / "+t.Num;
                float lw=sSmall.CalcSize(new GUIContent(label)).x+S(6);
                var num=new Rect(plus.x-lw,top.y,lw,RH);
                var minus=new Rect(num.x-S(20),top.y,S(20),RH);
                int step=Event.current.shift?10:1;
                if(IconButton(minus,IcMinus,"−","옮길 수량 줄이기 (Shift ×10)"))inventoryCount=Mathf.Max(1,inventoryCount-step);
                if(IconButton(plus,IcAdd,"+","옮길 수량 늘리기 (Shift ×10)"))inventoryCount=Mathf.Min(t.Num,inventoryCount+step);
                if(Over(num))Fill(num,kHover);
                DrawLiteral(num,label,inventoryCenterStyle,kText);
                Tip(num,"옮길 수량 · 클릭하면 전부와 1개를 오갑니다.");
                if(Pressed(num))inventoryCount=inventoryCount==t.Num?1:t.Num;
                right=minus.x-S(4);
            }
            float nx=top.x+RH+S(4);
            DrawName(new Rect(nx,top.y,Mathf.Max(0,right-nx),RH),t.Name,sLabel,kBright);
            Tip(new Rect(nx,top.y,Mathf.Max(0,right-nx),RH),t.Name+"\n"+t.id+"  #"+t.uid+"\n"+Place(t));
            var acts=InventoryActs(t);
            var row=new Rect(r.x+S(4),top.yMax+S(2),r.width-S(8)-(inventoryActed?0:S(16)),RH);
            if(acts.Count==0)return;
            float iw=hasIcons?S(19):0,gap=S(3);
            var widths=acts.Select(a=>iw+sLabel.CalcSize(new GUIContent(KitText.Display(a.Label))).x+S(10)).ToList();
            bool iconsOnly=hasIcons&&widths.Sum()+gap*(acts.Count-1)>row.width;
            float x=row.x;
            for(int i=0;i<acts.Count;i++) {
                var a=acts[i];
                float w=iconsOnly?S(26):widths[i];
                if(x+w>row.xMax+0.5f)break;
                var b=new Rect(x,row.y,w,RH);
                var style=a.Style==1?sPrimary:a.Style==2?sDanger:sButton;
                bool hit=iconsOnly?IconButton(b,a.Icon,a.Label,a.Label+"\n"+a.Tip):IconTextButton(b,a.Icon,a.Label,a.Tip,style);
                if(hit)a.Run();
                x+=w+gap;
            }
        }
    }
}
