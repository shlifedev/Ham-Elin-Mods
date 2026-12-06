using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using UnityEngine;

namespace HamElinKit {
    sealed class Asset {
        public string Kind,Id,Name,Sub,Cat,Path,Search;
        public int Lv,Value,Order;
        public object Row;
        public string Key=>Kind+":"+Id;
    }
    // Project-window style browser over the loaded source data: pictures first, IDs second.
    public sealed partial class Lab {
        sealed class Facet { public string Id,Name; public int Depth,Count; }
        sealed class AssetKind {
            public string Id,Title,Icon;
            public List<Asset> All;
            public List<Facet> Facets=new List<Facet>();
            public Dictionary<string,Asset> ById=new Dictionary<string,Asset>();
        }
        readonly List<AssetKind> assetKinds=new List<AssetKind>{
            new AssetKind{Id="thing",Title="아이템",Icon=IcBox},new AssetKind{Id="chara",Title="인물",Icon=IcPerson},
            new AssetKind{Id="floor",Title="바닥",Icon=IcTiles},new AssetKind{Id="block",Title="벽",Icon=IcGrid},
            new AssetKind{Id="obj",Title="오브젝트",Icon=IcSun},new AssetKind{Id="element",Title="주문·기술",Icon=IcBolt},
            new AssetKind{Id="stat",Title="상태",Icon=IcPulse},new AssetKind{Id="effect",Title="효과",Icon=IcStarOn},
            new AssetKind{Id="sound",Title="소리",Icon=IcSound}};
        string browserKind="thing",browserQuery="",browserShown;
        readonly Dictionary<string,string> browserFacet=new Dictionary<string,string>();
        int browserSort;
        Vector2 browserScroll,facetScroll;
        List<Asset> browserHits=new List<Asset>();
        Asset dragCandidate,dragAsset,brush,lastClickAsset;
        float lastClickAt;
        Vector2 dragStart;
        static readonly string[] sortNames={"기본 순서","이름","레벨","가격"};

        AssetKind Kind(string id)=>assetKinds.First(k=>k.Id==id);
        void SetBrowserKind(string id){if(browserKind!=id){browserKind=id;browserScroll=Vector2.zero;facetScroll=Vector2.zero;browserShown=null;}}
        static string Lower(params string[] parts)=>string.Join(" ",parts.Where(p=>!string.IsNullOrEmpty(p))).ToLowerInvariant();
        bool LoadKind(AssetKind kind) {
            if(kind.All!=null)return true;
            if(!EClass.core.sources||!EClass.sources.initialized)return false;
            var src=EClass.sources;var list=new List<Asset>();
            try {
                switch(kind.Id) {
                    case "thing": {
                        var cats=src.categories.map;
                        foreach(var r in src.things.rows) {
                            string path="/";SourceCategory.Row cat;
                            if(!string.IsNullOrEmpty(r.category)&&cats.TryGetValue(r.category,out cat))
                                for(var c=cat;c!=null;c=c.parent)path="/"+c.id+path;
                            cats.TryGetValue(r.category??"",out cat);
                            list.Add(new Asset{Kind="thing",Id=r.id,Name=r.GetName(),Lv=r.LV,Value=r.value,Cat=r.category,Path=path,Row=r,
                                Sub=cat!=null?cat.GetName():r.category,Search=Lower(r.GetName(),r.id,r.name,r.category,cat?.GetName())});
                        }
                        // Category tree in sheet order, keeping only branches that hold items.
                        var counts=new Dictionary<string,int>();
                        foreach(var a in list)foreach(string part in a.Path.Split(new[]{'/'},StringSplitOptions.RemoveEmptyEntries)){counts.TryGetValue(part,out int n);counts[part]=n+1;}
                        System.Action<SourceCategory.Row,int> add=null;
                        add=(row,depth)=>{
                            if(!counts.TryGetValue(row.id,out int n))return;
                            kind.Facets.Add(new Facet{Id=row.id,Name=row.GetName(),Depth=depth,Count=n});
                            if(depth<2)foreach(var child in src.categories.rows.Where(c=>c.parent==row))add(child,depth+1);
                        };
                        foreach(var root in src.categories.rows.Where(c=>c.parent==null))add(root,0);
                        break;
                    }
                    case "chara":
                        foreach(var r in src.charas.rows) {
                            string race=src.races.map.TryGetValue(r.race??"",out var rr)?rr.GetName():r.race;
                            string job=src.jobs.map.TryGetValue(r.job??"",out var jj)?jj.GetName():r.job;
                            list.Add(new Asset{Kind="chara",Id=r.id,Name=r.GetName(),Lv=r.LV,Value=r.value,Cat=r.race,Path="/"+r.race+"/",Row=r,
                                Sub=race+" · "+job,Search=Lower(r.GetName(),r.id,r.name,race,job,r.race,r.job)});
                        }
                        foreach(var g in list.GroupBy(a=>a.Cat).OrderByDescending(g=>g.Count()))
                            kind.Facets.Add(new Facet{Id=g.Key,Name=g.First().Sub.Split('·')[0].Trim(),Count=g.Count()});
                        break;
                    case "floor": case "block": case "obj": {
                        IEnumerable<TileRow> rows=kind.Id=="floor"?src.floors.rows.Cast<TileRow>():kind.Id=="block"?src.blocks.rows.Cast<TileRow>():src.objs.rows.Cast<TileRow>();
                        foreach(var r in rows.Where(r=>r.id>0)) {
                            string cat=string.IsNullOrEmpty(r.category)?"기타":r.category;
                            list.Add(new Asset{Kind=kind.Id,Id=r.id.ToString(CultureInfo.InvariantCulture),Name=r.GetName(),Lv=r.LV,Value=r.value,Cat=cat,Path="/"+cat+"/",Row=r,
                                Sub=r.alias,Search=Lower(r.GetName(),r.id.ToString(),r.alias,r.name,cat)});
                        }
                        foreach(var g in list.GroupBy(a=>a.Cat).OrderByDescending(g=>g.Count()))kind.Facets.Add(new Facet{Id=g.Key,Name=g.Key,Count=g.Count()});
                        break;
                    }
                    case "element":
                        foreach(var r in src.elements.rows.Where(r=>CtIsAct(r)&&ACT.dict.ContainsKey(r.alias)).OrderBy(r=>CtIsSpell(r)?0:1)) {
                            string actName=r.GetName();
                            if(string.IsNullOrEmpty(actName)||actName.All(ch=>char.IsDigit(ch)||ch=='_'))continue;
                            bool spell=CtIsSpell(r);string cat=spell?"주문":"기술";
                            list.Add(new Asset{Kind="element",Id=r.alias,Name=r.GetName(),Lv=r.LV,Value=r.value,Cat=cat,Path="/"+cat+"/",Row=r,
                                Sub=cat+" · "+r.id,Search=Lower(r.GetName(),r.alias,r.name,r.id.ToString(),cat)});
                        }
                        foreach(var g in list.GroupBy(a=>a.Cat))kind.Facets.Add(new Facet{Id=g.Key,Name=g.Key,Count=g.Count()});
                        break;
                    case "stat":
                        foreach(var r in src.stats.rows.Where(CtIsCondition)) {
                            list.Add(new Asset{Kind="stat",Id=r.alias,Name=r.GetName(),Cat=r.group,Path="/"+r.group+"/",Row=r,Sub=r.group+" · "+r.id,Search=Lower(r.GetName(),r.alias,r.name,r.group)});
                        }
                        foreach(var g in list.GroupBy(a=>a.Cat).OrderByDescending(g=>g.Count()))kind.Facets.Add(new Facet{Id=g.Key,Name=g.Key,Count=g.Count()});
                        break;
                    case "effect": case "sound":
                        foreach(var c in kind.Id=="effect"?RenderEffectChoices():RenderSoundChoices())
                            list.Add(new Asset{Kind=kind.Id,Id=c.Id,Name=c.Label,Cat=c.Detail,Path="/"+c.Detail+"/",Sub=c.Id,Search=Lower(c.Label,c.Id,c.Detail)});
                        foreach(var g in list.GroupBy(a=>a.Cat).OrderByDescending(g=>g.Count()))kind.Facets.Add(new Facet{Id=g.Key,Name=g.Key,Count=g.Count()});
                        break;
                }
            } catch(Exception ex) { Logger.LogWarning("에셋 목록  "+kind.Id+"  "+ex);return false; }
            for(int i=0;i<list.Count;i++){list[i].Order=i;if(string.IsNullOrEmpty(list[i].Name))list[i].Name=list[i].Id;kind.ById[list[i].Id]=list[i];}
            kind.All=list;
            return true;
        }
        Asset FindAsset(string kind,string id) {
            var k=assetKinds.FirstOrDefault(v=>v.Id==kind);
            return k!=null&&LoadKind(k)&&id!=null&&k.ById.TryGetValue(id,out var a)?a:null;
        }
        Thumb AssetThumb(Asset a)=>a==null?default(Thumb):ThumbFor(a.Kind,a.Id);
        void RefreshHits(AssetKind kind,string facet) {
            string key=kind.Id+"|"+facet+"|"+browserQuery+"|"+browserSort+"|"+prefs.FavAssets.Count+"|"+prefs.RecentAssets.Count;
            if(key==browserShown)return;
            browserShown=key;
            IEnumerable<Asset> rows=kind.All;
            if(facet=="__fav")rows=prefs.FavAssets.Where(k=>k.StartsWith(kind.Id+":",StringComparison.Ordinal)).Select(k=>kind.ById.TryGetValue(k.Substring(kind.Id.Length+1),out var a)?a:null).Where(a=>a!=null);
            else if(facet=="__recent")rows=prefs.RecentAssets.Where(k=>k.StartsWith(kind.Id+":",StringComparison.Ordinal)).Select(k=>kind.ById.TryGetValue(k.Substring(kind.Id.Length+1),out var a)?a:null).Where(a=>a!=null);
            else if(!string.IsNullOrEmpty(facet)){string token="/"+facet+"/";rows=rows.Where(a=>a.Path.Contains(token));}
            string q=browserQuery.Trim().ToLowerInvariant();
            if(q.Length>0){var words=q.Split(new[]{' '},StringSplitOptions.RemoveEmptyEntries);rows=rows.Where(a=>words.All(w=>a.Search.Contains(w)));}
            if(facet!="__recent") {
                if(browserSort==1)rows=rows.OrderBy(a=>a.Name,StringComparer.CurrentCulture);
                else if(browserSort==2)rows=rows.OrderBy(a=>a.Lv).ThenBy(a=>a.Order);
                else if(browserSort==3)rows=rows.OrderByDescending(a=>a.Value).ThenBy(a=>a.Order);
            }
            browserHits=rows.ToList();
        }
        void TouchRecent(Asset a) {
            prefs.RecentAssets.Remove(a.Key);prefs.RecentAssets.Insert(0,a.Key);
            if(prefs.RecentAssets.Count>60)prefs.RecentAssets.RemoveAt(60);
            MarkPrefs();
        }
        void ToggleFavorite(Asset a){if(!prefs.FavAssets.Remove(a.Key))prefs.FavAssets.Insert(0,a.Key);MarkPrefs();}

        void DrawBrowser(Rect body) {
            var kind=Kind(browserKind);
            if(!LoadKind(kind)){Text(body,"게임 데이터를 불러오는 중입니다…",sDim);return;}
            browserFacet.TryGetValue(kind.Id,out string facet);facet=facet??"";
            Rect main;
            if(body.width<S(550)){
                var k=new Rect(body.x+S(4),body.y+S(3),body.width*.36f,RH);
                if(Button(k,kind.Title+" ▾"))OpenMenu(new Vector2(k.x,k.yMax),assetKinds.Select(v=>new MenuItem(v.Icon,v.Title,()=>SetBrowserKind(v.Id)){Checked=kind==v}));
                var f=new Rect(k.xMax+S(3),k.y,body.xMax-k.xMax-S(7),RH);
                string title=facet=="__fav"?"즐겨찾기":facet=="__recent"?"최근 사용":kind.Facets.FirstOrDefault(v=>v.Id==facet)?.Name??"전체";
                if(Button(f,title+" ▾")){
                    var choices=new[]{new Choice("","전체"),new Choice("__fav","즐겨찾기"),new Choice("__recent","최근 사용")}.Concat(kind.Facets.Select(v=>new Choice(v.Id,v.Name)));
                    OpenPicker(f,"browser.facet",facet,v=>{browserFacet[kind.Id]=v.Id;browserScroll=Vector2.zero;},"분류",choices);
                }
                main=new Rect(body.x,f.yMax+S(3),body.width,body.yMax-f.yMax-S(3));
            } else {
                float kw=S(96),fw=Mathf.Min(S(150),body.width*0.24f);
                var kindCol=new Rect(body.x,body.y,kw,body.height);
                Fill(kindCol,new Color32(49,49,49,255));Fill(new Rect(kindCol.xMax-1,body.y,1,body.height),kLine);
                float rh=S(21);
                for(int i=0;i<assetKinds.Count;i++) {
                    var k=assetKinds[i];var r=new Rect(kindCol.x,kindCol.y+S(2)+i*rh,kw-1,rh);
                    if(r.yMax>kindCol.yMax)break;
                    bool on=k.Id==browserKind;
                    if(on)Fill(r,kSel);else if(Over(r))Fill(r,kHover);
                    Glyph(new Rect(r.x+S(4),r.y,S(18),rh),k.Icon,on?Color.white:(Color)new Color32(170,196,222,255));
                    Text(new Rect(r.x+S(hasIcons?24:6),r.y,r.width-S(26),rh),k.Title,sLabel,on?Color.white:(Color)kText);
                    if(Pressed(r))SetBrowserKind(k.Id);
                }
                var rest=new Rect(kindCol.xMax,body.y,body.width-kw,body.height);
                // facet column
                var facetCol=new Rect(rest.x,rest.y,fw,rest.height);
                Fill(new Rect(facetCol.xMax-1,body.y,1,body.height),kLine);
                int fav=prefs.FavAssets.Count(k=>k.StartsWith(kind.Id+":",StringComparison.Ordinal)),recent=prefs.RecentAssets.Count(k=>k.StartsWith(kind.Id+":",StringComparison.Ordinal));
                int fixedRows=3;
                facetScroll=VirtualList(new Rect(facetCol.x,facetCol.y+S(2),fw-1,facetCol.height-S(2)),facetScroll,kind.Facets.Count+fixedRows,S(19),(i,r)=>{
                    string id,name;int count,depth=0;string icon=null;Color tint=kText;
                    if(i==0){id="";name="전체";count=kind.All.Count;icon=IcGrid;}
                    else if(i==1){id="__fav";name="즐겨찾기";count=fav;icon=IcStarOn;tint=kWarn;}
                    else if(i==2){id="__recent";name="최근 사용";count=recent;icon=IcHistory;}
                    else{var f=kind.Facets[i-fixedRows];id=f.Id;name=f.Name;count=f.Count;depth=f.Depth;}
                    bool on=facet==id;
                    if(on)Fill(r,kSel);else if(Over(r))Fill(r,kHover);
                    float x=r.x+S(5)+depth*S(11);
                    if(icon!=null){Glyph(new Rect(x-S(1),r.y,S(16),r.height),icon,on?Color.white:tint);x+=S(hasIcons?17:0);}
                    string cnt=count.ToString();float cw=TextWidth(cnt,sSmall);
                    Text(new Rect(x,r.y,r.xMax-x-cw-S(4),r.height),Fit(name,sLabel,r.xMax-x-cw-S(4)),sLabel,on?Color.white:depth>0?(Color)new Color32(190,190,190,255):(Color)kText);
                    Text(new Rect(r.xMax-cw-S(6),r.y,cw+S(4),r.height),cnt,sSmall,on?(Color)new Color32(200,220,240,255):(Color)new Color32(120,120,120,255));
                    if(Pressed(r)){browserFacet[kind.Id]=id;browserScroll=Vector2.zero;}
                });
                main=new Rect(facetCol.xMax,rest.y,rest.width-fw,rest.height);
            }
            RefreshHits(kind,facet);
            // toolbar
            var tb=new Rect(main.x,main.y,main.width,S(26));
            Fill(tb,new Color32(52,52,52,255));Fill(new Rect(tb.x,tb.yMax-1,tb.width,1),new Color32(38,38,38,255));
            float x2=tb.x+S(5),right=tb.xMax-S(6);
            float sw=Mathf.Min(S(74),main.width*.15f);
            var sizeR=new Rect(right-sw,tb.y+S(3),sw,RH);right=sizeR.x-S(6);
            float size=SliderBar(sizeR,prefs.IconSize,20,96);
            if(Mathf.Abs(size-prefs.IconSize)>0.5f){prefs.IconSize=Mathf.Round(size);MarkPrefs();}
            Tip(sizeR,"아이콘 크기 · 가장 작게 하면 목록 보기");
            float dw=Mathf.Min(S(84),main.width*.21f);
            var sortR=new Rect(right-dw,tb.y+S(3),dw,RH);right=sortR.x-S(6);
            int sort=Drop(sortR,browserSort,sortNames);
            if(sort!=browserSort){browserSort=sort;browserScroll=Vector2.zero;}
            string total=browserHits.Count+"개";float cw2=TextWidth(total,sSmall)+S(4);
            Text(new Rect(right-cw2,tb.y+S(3),cw2,RH),total,sSmall);right-=cw2+S(4);
            string q=SearchField(new Rect(x2,tb.y+S(3),Mathf.Max(S(60),right-x2),RH),browserQuery,kind.Title+" 검색  ·  이름, ID, 분류","lab.browser.search");
            if(q!=browserQuery){browserQuery=q;browserScroll=Vector2.zero;}
            var grid=new Rect(main.x,tb.yMax,main.width,main.height-tb.height);
            Fill(grid,new Color32(51,51,51,255));
            if(browserHits.Count==0){Text(new Rect(grid.x,grid.y+S(16),grid.width,RH),facet=="__fav"?"별표를 누르거나 우클릭 메뉴에서 즐겨찾기에 추가하세요.":"조건에 맞는 항목이 없습니다.",sCenter,kDim);return;}
            if(prefs.IconSize<30)DrawAssetList(grid);else DrawAssetGrid(grid);
            // drag start
            var e=Event.current;
            if(dragCandidate!=null&&e.type==EventType.MouseDrag&&(e.mousePosition-dragStart).magnitude>S(6)){dragAsset=dragCandidate;dragCandidate=null;}
            if(e.rawType==EventType.MouseUp)dragCandidate=null;
        }
        void DrawAssetGrid(Rect grid) {
            float icon=S(prefs.IconSize),cellW=Mathf.Max(icon+S(12),S(58)),cellH=icon+S(21);
            float bar=skin.verticalScrollbar.fixedWidth;
            int perRow=Mathf.Max(1,Mathf.FloorToInt((grid.width-bar-S(4))/cellW));
            cellW=Mathf.Floor((grid.width-bar-S(4))/perRow);
            int rows=(browserHits.Count+perRow-1)/perRow;
            browserScroll=VirtualList(new Rect(grid.x+S(2),grid.y,grid.width-S(2),grid.height),browserScroll,rows,cellH,(row,rr)=>{
                for(int k=0;k<perRow;k++) {
                    int i=row*perRow+k;if(i>=browserHits.Count)break;
                    var a=browserHits[i];
                    var cell=new Rect(rr.x+k*cellW,rr.y+1,cellW-S(2),cellH-2);
                    bool selected=sel.Kind==SelKind.Asset&&ReferenceEquals(sel.Asset,a),armed=ReferenceEquals(brush,a);
                    if(selected)Fill(cell,kSel);else if(Over(cell))Fill(cell,kHover);
                    if(armed)Outline(cell,kAccent);
                    DrawThumb(new Rect(Mathf.Round(cell.center.x-icon*0.5f),cell.y+S(2),icon,icon),AssetThumb(a));
                    DrawName(new Rect(cell.x,cell.y+icon+S(3),cell.width,S(15)),a.Name,sCell,selected?Color.white:(Color)kText);
                    if(prefs.FavAssets.Contains(a.Key))Glyph(new Rect(cell.xMax-S(15),cell.y,S(14),S(14)),IcStarOn,kWarn);
                    AssetCellEvents(cell,a);
                }
            });
        }
        void DrawAssetList(Rect grid) {
            float rh=S(20);
            browserScroll=VirtualList(grid,browserScroll,browserHits.Count,rh,(i,r)=>{
                var a=browserHits[i];
                bool selected=sel.Kind==SelKind.Asset&&ReferenceEquals(sel.Asset,a);
                if(selected)Fill(r,kSel);else if(Over(r))Fill(r,kHover);else if(i%2==1)Fill(r,new Color32(54,54,54,255));
                if(ReferenceEquals(brush,a))Fill(new Rect(r.x,r.y,S(2),r.height),kAccent);
                DrawThumb(new Rect(r.x+S(4),r.y+1,rh-2,rh-2),AssetThumb(a));
                float x=r.x+rh+S(8),w=r.width-rh-S(12);
                float nameW=w*0.36f,idW=w*0.22f,subW=w*0.26f,lvW=w*0.07f;
                DrawName(new Rect(x,r.y,nameW,rh),a.Name,sLabel,selected?Color.white:(Color)kText);
                Text(new Rect(x+nameW,r.y,idW,rh),Fit(a.Id,sSmall,idW),sSmall);
                Text(new Rect(x+nameW+idW,r.y,subW,rh),Fit(a.Sub??"",sSmall,subW),sSmall);
                if(a.Kind=="thing"||a.Kind=="chara"||a.Kind=="element")Text(new Rect(x+nameW+idW+subW,r.y,lvW,rh),"Lv."+a.Lv,sSmall);
                if(a.Value>0)Text(new Rect(r.x,r.y,r.width-S(8),rh),a.Value.ToString("#,0"),sRight);
                if(prefs.FavAssets.Contains(a.Key))Glyph(new Rect(r.x+rh-S(4),r.y,S(12),S(12)),IcStarOn,kWarn);
                AssetCellEvents(r,a);
            });
        }
        string AssetTip(Asset a) {
            string action=a.Kind=="thing"?"더블클릭: 가방에 넣기  ·  지도 클릭/끌어놓기: 그 칸에 놓기":a.Kind=="chara"?"더블클릭: 내 옆에 소환  ·  지도 클릭/끌어놓기: 그 칸에 소환":
                a.Kind=="floor"||a.Kind=="block"||a.Kind=="obj"?"더블클릭: 선택한 칸에 적용  ·  지도에서 끌어서 칠하기":a.Kind=="element"?"더블클릭: 플레이어가 현재 대상에게 사용":
                a.Kind=="stat"?"더블클릭: 선택한 인물(없으면 플레이어)에게 적용":a.Kind=="effect"?"더블클릭: 선택한 칸에서 재생":"더블클릭: 재생";
            string meta=a.Kind=="thing"||a.Kind=="chara"?a.Sub+"  ·  Lv."+a.Lv+(a.Value>0?"  ·  "+a.Value.ToString("#,0")+" 오렌":""):a.Sub;
            return a.Name+"\n"+a.Id+"   "+meta+"\n"+action+"\n우클릭: 메뉴";
        }
        void AssetCellEvents(Rect cell,Asset a) {
            Tip(cell,AssetTip(a));
            var e=Event.current;
            if(e.type!=EventType.MouseDown||!Over(cell))return;
            if(e.button==1){e.Use();OpenAssetMenu(a,GUIUtility.GUIToScreenPoint(e.mousePosition));return;}
            if(e.button!=0)return;
            e.Use();GUIUtility.keyboardControl=0;
            Select(new Sel{Kind=SelKind.Asset,Asset=a});
            ArmBrush(a);
            // Own double-click test: two presses on the same asset within the system-like interval.
            bool twice=ReferenceEquals(lastClickAsset,a)&&Time.realtimeSinceStartup-lastClickAt<0.4f;
            lastClickAsset=a;lastClickAt=Time.realtimeSinceStartup;
            if(twice||e.clickCount>=2){lastClickAsset=null;QuickUse(a);return;}
            dragCandidate=a;dragStart=e.mousePosition;
        }
        void ArmBrush(Asset a) {
            if(a.Kind=="thing"||a.Kind=="chara"){brush=a;tool=Tool.Place;}
            else if(a.Kind=="floor"||a.Kind=="block"||a.Kind=="obj"){brush=a;tool=Tool.Paint;}
        }
        void OpenAssetMenu(Asset a,Vector2 at) {
            var items=new List<MenuItem>();
            bool world=WorldReady;
            switch(a.Kind) {
                case "thing":
                    items.Add(new MenuItem(IcBag,"가방에 넣기",()=>SpawnThing(a,"pc",1),!world,"×1"));
                    items.Add(new MenuItem(IcBag,"가방에 넣기",()=>SpawnThing(a,"pc",10),!world,"×10"));
                    items.Add(new MenuItem(IcBag,"가방에 넣기",()=>SpawnThing(a,"pc",99),!world,"×99"));
                    items.Add(new MenuItem(IcDown,"발밑에 놓기",()=>{SetTarget(EClass.pc.pos,null);SpawnThing(a,"ground",spQty);},!world));
                    items.Add(new MenuItem(IcAdd,"지도에 배치…",()=>{brush=a;tool=Tool.Place;}));
                    break;
                case "chara":
                    items.Add(new MenuItem(IcAddUser,"내 옆에 소환",()=>{SetTarget(EClass.pc.pos,null);SpawnChara(a,1);},!world));
                    items.Add(new MenuItem(IcAddUser,"내 옆에 소환",()=>{SetTarget(EClass.pc.pos,null);SpawnChara(a,5);},!world,"×5"));
                    items.Add(new MenuItem(IcAdd,"지도에 배치…",()=>{brush=a;tool=Tool.Place;}));
                    break;
                case "floor": case "block": case "obj":
                    items.Add(new MenuItem(IcTarget,"선택한 칸에 적용",()=>PaintTile(a,TargetPoint),!world));
                    items.Add(new MenuItem(IcBrush,"칠하기 도구로 들기",()=>{brush=a;tool=Tool.Paint;}));
                    break;
                default:
                    items.Add(new MenuItem(IcPlay,a.Kind=="sound"?"재생":a.Kind=="effect"?"선택한 칸에서 재생":"사용",()=>QuickUse(a),!world&&a.Kind!="sound"));
                    break;
            }
            items.Add(MenuItem.Line);
            bool fav=prefs.FavAssets.Contains(a.Key);
            items.Add(new MenuItem(fav?IcStarOn:IcStar,fav?"즐겨찾기 해제":"즐겨찾기에 추가",()=>ToggleFavorite(a)));
            items.Add(new MenuItem(IcCopy,"ID 복사",()=>{GUIUtility.systemCopyBuffer=a.Id;Note("복사  "+a.Id);},false,Short(a.Id,18)));
            OpenMenu(at,items);
        }
        void DrawDragGhost() {
            if(dragAsset==null)return;
            var e=Event.current;
            if(e.rawType==EventType.MouseUp) {
                var a=dragAsset;dragAsset=null;
                if(!OverUi(e.mousePosition)&&WorldReady&&hoverPoint!=null)DropAsset(a,hoverPoint);
                return;
            }
            if(!Painting)return;
            float n=S(40);var m=e.mousePosition;
            DrawThumb(new Rect(m.x+S(10),m.y+S(6),n,n),AssetThumb(dragAsset),0.85f);
        }
    }
}
