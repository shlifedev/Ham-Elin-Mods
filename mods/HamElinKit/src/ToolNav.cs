using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace HamElinKit {
    // Tools panel: a category rail on the left and the pages of the selected category on the right,
    // each with its description. Every top-level page belongs to exactly one category; child pages
    // follow their parent. "All" keeps the group tree, and a search always uses the tree.
    public sealed partial class Lab {
        sealed class ToolCat { internal string Id,Label,Icon,Summary; internal string[] Pages; }
        const string CatFav="fav",CatAll="all",CatFirst="start",CatOther="data";
        // Pages are listed in the order shown. A page missing here falls back to groupCats,
        // so a new page appears without touching this table.
        static readonly ToolCat[] toolCats={
            new ToolCat{Id=CatAll,Label="전체",Icon=IcList,Summary="모든 페이지를 묶음별로 보기"},
            new ToolCat{Id=CatFav,Label="즐겨찾기",Icon=IcStarOn,Summary="별표한 페이지와 작업"},
            new ToolCat{Id=CatFirst,Label="시작",Icon=IcHome,Summary="빠른 조작, 치트, 세이브 실험과 설정",
                Pages=new[]{"overview","editor.quick","editor.cheats","sandbox","mods"}},
            new ToolCat{Id="items",Label="아이템",Icon=IcBox,Summary="아이템 생성, 가방과 장비, 제작",
                Pages=new[]{"content.items","content.inventory","content.craft"}},
            new ToolCat{Id="people",Label="인물",Icon=IcPerson,Summary="인물 생성, 상태, 관계, 전투와 주문",
                Pages=new[]{"content.actors","content.states","content.social","content.combat","content.magic"}},
            new ToolCat{Id="map",Label="지도",Icon=IcMap,Summary="타일과 범위 편집, 높이, 경로와 던전",
                Pages=new[]{"world.tile","world.area","world.height","world.map","world.path","world.dungeon"}},
            new ToolCat{Id="world",Label="세계",Icon=IcWorld,Summary="지역 이동, 날씨, 퀘스트, 이벤트, 신앙과 세력",
                Pages=new[]{"world.zone","world.weather","world.quest","world.event","world.faith","world.faction","activities.minigames"}},
            new ToolCat{Id="home",Label="거점",Icon=IcFlag,Summary="거점 운영, 건축, 농사와 낚시, 상점",
                Pages=new[]{"world.home","world.civic","world.build","world.farm","world.fish","world.trade"}},
            new ToolCat{Id="view",Label="화면",Icon=IcEye,Summary="장면 미리보기, 효과와 소리, 프레임 시간",
                Pages=new[]{"render.scene","render.media","render.compare","render.frames"}},
            new ToolCat{Id=CatOther,Label="데이터",Icon=IcTable,Summary="시나리오와 게임 원본 데이터",
                Pages=new[]{"scenarios","content.database","tables"}},
        };
        static readonly Dictionary<string,string> groupCats=new Dictionary<string,string>{
            {"작업 공간",CatFirst},{"콘텐츠","items"},{"인물","people"},{"전투","people"},{"지도·월드","map"},{"생활·거점","home"},
            {"이야기","world"},{"화면과 소리","view"},{"성능","view"},{"데이터·진단",CatOther}};
        readonly Dictionary<string,List<Section>> catPages=new Dictionary<string,List<Section>>();

        void BuildToolNav() {
            if(catPages.Count>0)return;
            foreach(var c in toolCats)catPages[c.Id]=new List<Section>();
            var placed=new HashSet<string>();
            foreach(var c in toolCats.Where(c=>c.Pages!=null))
                foreach(string id in c.Pages) {
                    var p=pages.FirstOrDefault(x=>x.Id==id&&x.Parent==null);
                    if(p!=null&&placed.Add(id))catPages[c.Id].Add(p);
                }
            foreach(var p in pages.Where(p=>p.Parent==null&&!placed.Contains(p.Id)))
                catPages[groupCats.TryGetValue(p.Group,out var id)?id:CatOther].Add(p);
        }
        ToolCat CurrentCat()=>toolCats.FirstOrDefault(c=>c.Id==prefs.ToolCategory)??toolCats.First(c=>c.Id==CatFirst);
        void SetToolCat(string id) {
            if(toolCats.All(c=>c.Id!=id))throw new InvalidOperationException("no category "+id);
            prefs.ToolCategory=id;navScroll=treeScroll=Vector2.zero;navRows.Clear();treeRows.Clear();MarkPrefs();
        }
        // The category that lists a page; a child page is listed under its parent.
        string CatOf(Section p) {
            BuildToolNav();
            var top=p.Parent==null?p:pages.FirstOrDefault(x=>x.Id==p.Parent)??p;
            foreach(var pair in catPages)if(pair.Value.Contains(top))return pair.Key;
            return null;
        }
        // QA: every page must be reachable from exactly one category, and the table must not name removed pages.
        string CheckToolNav() {
            BuildToolNav();
            var problems=new List<string>();
            foreach(var c in toolCats.Where(c=>c.Pages!=null))
                foreach(string id in c.Pages)if(pages.All(p=>p.Id!=id))problems.Add("unknown:"+id);
            foreach(var p in pages) {
                var top=p.Parent==null?p:pages.FirstOrDefault(x=>x.Id==p.Parent);
                int n=top==null?0:catPages.Values.Count(list=>list.Contains(top));
                if(n!=1)problems.Add(p.Id+"×"+n);
            }
            if(problems.Count>0)throw new InvalidOperationException("navcheck "+string.Join(" ",problems));
            return "navcheck ok pages="+pages.Count+" "+string.Join(" ",toolCats.Where(c=>c.Pages!=null).Select(c=>c.Id+"="+catPages[c.Id].Count));
        }

        struct NavRow { public Section Page; public bool Child,Kids; public float Y,H,TextH; public string Text; }
        readonly List<NavRow> navRows=new List<NavRow>();
        Vector2 navScroll;
        float navHeight,railLabelWidth,railLabelScale;
        string navBuilt,railLabelProbe;
        GUIStyle sNavDesc,sNavCap,navStyleBase;
        void NavStyles() {
            if(navStyleBase==sSmall&&sNavDesc!=null)return;
            navStyleBase=sSmall;
            sNavDesc=new GUIStyle(sSmall){wordWrap=true,alignment=TextAnchor.UpperLeft,clipping=TextClipping.Clip};
            sNavCap=new GUIStyle(sSmall){alignment=TextAnchor.UpperCenter,clipping=TextClipping.Clip,padding=new RectOffset(0,0,0,0)};
        }

        void DrawTools(Rect body) {
            var search=new Rect(body.x+S(4),body.y+S(4),body.width-S(8),RH);
            string q=SearchField(search,treeFilter,"기능 검색","lab.tree.search");
            if(q!=treeFilter){treeFilter=q;treeScroll=Vector2.zero;treeRows.Clear();}
            var area=new Rect(body.x,search.yMax+S(4),body.width,body.yMax-search.yMax-S(4));
            if(treeFilter.Trim().Length>0){DrawTreeList(area,false);return;}
            BuildToolNav();NavStyles();
            var cat=CurrentCat();
            var rail=new Rect(area.x,area.y,RailWidth(area),area.height);
            DrawRail(rail,cat);
            var list=new Rect(rail.xMax,area.y,area.xMax-rail.xMax,area.height);
            if(cat.Id==CatAll){DrawTreeList(list,false);return;}
            list=NavHeader(list,cat);
            if(cat.Id!=CatFav)DrawCatList(list,cat);
            else if(ShownStars().Count>0)DrawTreeList(list,true);
            else {
                const string hint="별표를 누르거나 우클릭 메뉴에서 즐겨찾기에 추가하세요.";
                Glyph(new Rect(list.x+S(6),list.y+S(8),S(18),S(18)),IcStar,kDim);
                Text(new Rect(list.x+S(hasIcons?28:8),list.y+S(9),list.width-S(hasIcons?36:16),list.height-S(12)),hint,sNavDesc);
            }
        }
        // Wide enough for the longest label of the current language, within limits; a narrow panel shows icons only.
        float RailWidth(Rect area) {
            if(!hasIcons)return Mathf.Min(S(64),area.width*.4f);
            if(area.width<S(190)||area.height<toolCats.Length*S(34))return S(30);
            string probe=KitText.Display(toolCats[0].Label);
            if(!ReferenceEquals(probe,railLabelProbe)||railLabelScale!=ui) {
                railLabelProbe=probe;railLabelScale=ui;
                railLabelWidth=toolCats.Max(c=>TextWidth(c.Label,sNavCap));
            }
            return Mathf.Clamp(Mathf.Ceil(railLabelWidth)+S(10),S(44),S(66));
        }
        void DrawRail(Rect rail,ToolCat current) {
            Fill(rail,new Color32(49,49,49,255));Fill(new Rect(rail.xMax-1,rail.y,1,rail.height),kLine);
            bool labels=!hasIcons||rail.width>S(30);
            float h=Mathf.Clamp(Mathf.Floor(rail.height/toolCats.Length),S(22),S(labels&&hasIcons?40:28));
            for(int i=0;i<toolCats.Length;i++) {
                var c=toolCats[i];
                var r=new Rect(rail.x,rail.y+i*h,rail.width-1,h);
                if(r.yMax>rail.yMax+1)break;
                bool on=c==current;
                if(on){Fill(r,new Color32(64,64,64,255));Fill(new Rect(r.x,r.y,S(2),r.height),kAccent);}
                else if(Over(r))Fill(r,kHover);
                Color ink=c.Id==CatFav?(Color)(on||prefs.Stars.Count>0?kWarn:kDim):on?Color.white:(Color)new Color32(170,196,222,255);
                if(!hasIcons)Text(r,Fit(c.Label,sCenter,r.width),sCenter,on?Color.white:(Color)kText);
                else if(!labels)Glyph(r,c.Icon,ink);
                else {
                    Glyph(new Rect(r.x,r.y+S(3),r.width,S(20)),c.Icon,ink);
                    Text(new Rect(r.x+S(1),r.y+S(22),r.width-S(2),S(16)),Fit(c.Label,sNavCap,r.width-S(2)),sNavCap,on?Color.white:(Color)kText);
                }
                Tip(r,c.Label+"\n"+c.Summary);
                if(Pressed(r)&&!on)SetToolCat(c.Id);
            }
        }
        Rect NavHeader(Rect list,ToolCat cat) {
            var head=new Rect(list.x,list.y,list.width,S(22));
            Fill(head,new Color32(52,52,52,255));Fill(new Rect(head.x,head.yMax-1,head.width,1),kLine);
            float lw=Mathf.Min(TextWidth(cat.Label,sBold),head.width-S(12));
            Text(new Rect(head.x+S(6),head.y,lw+S(4),head.height),Fit(cat.Label,sBold,lw+S(4)),sBold);
            float sx=head.x+S(12)+lw,sw=head.xMax-sx-S(4);
            if(sw>S(40))Text(new Rect(sx,head.y+S(1),sw,head.height),Fit(cat.Summary,sSmall,sw),sSmall);
            Tip(head,cat.Summary);
            return new Rect(list.x,head.yMax,list.width,list.yMax-head.yMax);
        }
        void DrawCatList(Rect list,ToolCat cat) {
            float bar=skin.verticalScrollbar.fixedWidth;
            string built=cat.Id+"|"+(int)list.width+"|"+KitText.Code;
            if(Event.current.type==EventType.Layout||navBuilt!=built||navRows.Count==0) {
                navRows.Clear();navBuilt=built;
                float y=0,textWidth=Mathf.Max(S(60),list.width-bar-NavTextX(false)-S(6));
                foreach(var p in catPages[cat.Id]) {
                    var kids=ChildPages(p).ToList();
                    // Two lines of the description; the tooltip has all of it.
                    string text=FitLines(p.Description,sNavDesc,textWidth,2);
                    float dh=text.Length==0?0:Mathf.Ceil(sNavDesc.CalcHeight(new GUIContent(text),textWidth));
                    float h=S(21)+dh+S(dh>0?5:1);
                    navRows.Add(new NavRow{Page=p,Kids=kids.Count>0,Y=y,H=h,Text=text,TextH=dh});y+=h;
                    if(kids.Count==0||prefs.ClosedGroups.Contains(TreeNodeKey(p.Id)))continue;
                    foreach(var c in kids){navRows.Add(new NavRow{Page=c,Child=true,Y=y,H=S(20)});y+=S(20);}
                    y+=S(3);
                }
                navHeight=y;
            }
            var view=new Rect(0,0,list.width-(navHeight>list.height?bar:0),Mathf.Max(navHeight,1));
            navScroll=UnityEngine.GUI.BeginScrollView(list,navScroll,view,false,false);
            for(int i=0;i<navRows.Count;i++) {
                var row=navRows[i];
                if(row.Y+row.H<navScroll.y||row.Y>navScroll.y+list.height)continue;
                if(DrawNavRow(row,new Rect(0,row.Y,view.width,row.H)))break;
            }
            UnityEngine.GUI.EndScrollView();
        }
        float NavTextX(bool child)=>S(child?(hasIcons?50:30):(hasIcons?34:16));
        // Returns true when the click changed the rows, so the caller stops drawing this pass.
        bool DrawNavRow(NavRow row,Rect r) {
            var p=row.Page;
            bool starred=prefs.Stars.Contains(p.Id),hover=Over(r),canPop=CanOpenWindow(p);
            bool selected=(sel.Kind==SelKind.Page&&sel.Page==p.Id)||(p.Wide&&IsPanelVisible(p.Id));
            float line=row.Child?r.height:S(21);
            var star=new Rect(r.xMax-S(21),r.y,S(19),line);
            var pop=new Rect(star.x-S(19),r.y,S(19),line);
            bool showStar=starred||hover,showPop=canPop&&hover;
            if(showStar&&Pressed(star)){ToggleStar(p.Id);return true;}
            if(showPop&&Pressed(pop)){OpenWindow(p.Id);return true;}
            if(Pressed(r,1)){OpenTreeMenu(new TreeRow{Page=p},p.Id,GUIUtility.GUIToScreenPoint(Event.current.mousePosition));return true;}
            if(selected)Fill(r,kSel);else if(hover)Fill(r,kHover);
            if(!row.Child&&!selected)Fill(new Rect(r.x+S(6),r.yMax-1,r.width-S(12),1),new Color32(255,255,255,9));
            if(canPop&&WindowOpen(p.Id))Fill(new Rect(r.x,r.y+S(2),S(2),r.height-S(4)),kAccent);
            Color ink=selected?Color.white:row.Child?(Color)kText:(Color)kBright;
            float tx=r.x+NavTextX(row.Child);
            if(row.Kids) {
                var arrow=new Rect(r.x+S(1),r.y,S(13),line);
                Tri(arrow,!prefs.ClosedGroups.Contains(TreeNodeKey(p.Id)),ink);
                if(Pressed(arrow)) {
                    string key=TreeNodeKey(p.Id);
                    if(!prefs.ClosedGroups.Remove(key))prefs.ClosedGroups.Add(key);
                    MarkPrefs();navRows.Clear();return true;
                }
            }
            Glyph(new Rect(tx-S(20),r.y,S(18),line),p.Icon,selected?Color.white:(Color)new Color32(170,196,222,255));
            int count=p.Commands.Count+(row.Kids?ChildPages(p).Sum(c=>c.Commands.Count):0);
            string tally=count>0&&!showStar&&!showPop?count.ToString():null;
            float tail=(showStar?S(21):0)+(showPop?S(19):0)+(tally!=null?S(22):0)+S(4);
            Text(new Rect(tx,r.y,r.xMax-tx-tail,line),Fit(p.Title,row.Child?sLabel:sBold,r.xMax-tx-tail),row.Child?sLabel:sBold,ink);
            if(tally!=null)Text(new Rect(r.x,r.y,r.width-S(6),line),tally,sRight,new Color32(110,110,110,255));
            if(row.TextH>0)
                DrawLiteral(new Rect(tx,r.y+S(19),r.xMax-tx-S(6),row.TextH+1),row.Text,sNavDesc,selected?(Color)new Color32(205,222,240,255):(Color)kDim);
            Tip(r,p.Title+"\n"+p.Description);
            if(showPop) {
                Glyph(pop,IcExpand,Over(pop)?(Color)kBright:(Color)kDim);
                Tip(pop,"창으로 띄우기");
            }
            if(showStar)DrawTreeStar(star,starred,selected);
            if(Pressed(r)){Go(p.Id);return true;}
            return false;
        }
    }
}
