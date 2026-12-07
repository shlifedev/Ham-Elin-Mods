using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using UnityEngine;

namespace HamElinKit {
    // Spellbook window for the content.magic page: the spells and combat abilities of the player
    // or the selected character as an icon list, with learn, refill, cast and cooldown actions for
    // the selected entry. Every change goes through the page's registered commands.
    public sealed partial class Lab {
        sealed class SpellsEntry {
            internal SourceElement.Row Row;
            internal string Alias,Name,Search,Cost;
            internal bool Spell,Known,Added,HasLevel;
            internal int Level,Stock,Cooldown;
        }
        static readonly int[] spellsRefill={50,100,300,1000};
        readonly List<SpellsEntry> spellsShown=new List<SpellsEntry>();
        List<SpellsEntry> spellsCatalog;
        string spellsCatalogLang,spellsQuery="",spellsSel,spellsResult;
        int spellsKind,spellsRefillIndex=1,spellsTargetMode,spellsKnownSpells,spellsKnownActs,spellsCooling;
        bool spellsAll,spellsFollow,spellsDirty=true,spellsResultBad,spellsNoSelection;
        float spellsAt;
        Vector2 spellsScroll;
        Chara spellsSubject;

        partial void RegisterSpellsWindow() { Window("content.magic",560,460,DrawSpellsWindow); }

        // ── data ──
        static bool SpellsUsable(SourceElement.Row r) {
            if(r==null||!CtIsAct(r)||!ACT.dict.ContainsKey(r.alias))return false;
            string name=r.GetName();
            return !string.IsNullOrEmpty(name)&&!name.All(ch=>char.IsDigit(ch)||ch=='_');
        }
        static SpellsEntry SpellsNew(SourceElement.Row r,string name) {
            name=name??r.GetName();
            return new SpellsEntry{Row=r,Alias=r.alias,Name=name,Spell=CtIsSpell(r),
                Search=(name+"|"+r.alias+"|"+r.id.ToString(CultureInfo.InvariantCulture)).ToLowerInvariant()};
        }
        // Every spell and ability the game can perform, rebuilt when the game language changes.
        List<SpellsEntry> SpellsCatalog() {
            string lang=Lang.langCode;
            if(spellsCatalog!=null&&spellsCatalogLang==lang)return spellsCatalog;
            spellsCatalogLang=lang;
            // Abilities without an AI use type are internal actions (walking, attacking), not something to grant.
            spellsCatalog=EClass.sources.elements.rows.Where(r=>SpellsUsable(r)&&(CtIsSpell(r)||(r.abilityType!=null&&r.abilityType.Length>0)))
                .Select(r=>SpellsNew(r,null)).ToList();
            return spellsCatalog;
        }
        // The character's combat ability table. An NPC's table is read from its source and added
        // abilities when it has not been built yet, because building it can roll new abilities.
        static IEnumerable<SourceElement.Row> SpellsCombatRows(Chara c) {
            var src=EClass.sources.elements;
            if(c._ability!=null) {
                foreach(var item in c._ability.list.items)if(item?.act!=null&&item.act.source!=null)yield return item.act.source;
                yield break;
            }
            Element main=null;
            try { main=c.MainElement; } catch(Exception) { }
            foreach(string entry in c.source.actCombat??new string[0]) {
                string alias=entry.Split('/')[0].Trim();
                if(!src.alias.TryGetValue(alias,out var r))continue;
                if(r.aliasRef=="mold"&&main!=null&&main!=Element.Void&&main.source!=null&&
                    src.alias.TryGetValue(alias+main.source.alias.Replace("ele",""),out var molded))r=molded;
                yield return r;
            }
            if(c._listAbility!=null)foreach(int id in c._listAbility)if(src.map.TryGetValue(Math.Abs(id),out var r))yield return r;
        }
        static string SpellsCost(Chara c,SpellsEntry x) {
            try {
                Element e=c.elements.GetElement(x.Row.id);
                if(e==null&&ACT.dict.TryGetValue(x.Alias,out var act))e=act;
                if(e==null)return "";
                var cost=e.GetCost(c);
                if(cost.type==Act.CostType.None||cost.cost<=0)return "";
                return (cost.type==Act.CostType.MP?"MP ":"SP ")+cost.cost.ToString(CultureInfo.InvariantCulture);
            } catch(Exception) { return ""; }
        }
        Chara SpellsWanted(out bool missing) {
            missing=false;
            if(!spellsFollow)return EClass.pc;
            if(TargetCard is Chara t&&!t.isDestroyed&&t.IsAliveInCurrentZone)return t;
            missing=true;return EClass.pc;
        }
        void SpellsRefresh() {
            var c=SpellsWanted(out spellsNoSelection);spellsSubject=c;
            var map=new Dictionary<int,SpellsEntry>();
            foreach(var e in c.elements.dict.Values) {
                var r=e.source;
                if(e.Value==0||!SpellsUsable(r))continue;
                bool spell=e is Spell;
                // The game marks an ability taken away from the player with a negative potential.
                if(!spell&&e.vPotential<0&&!e.HasTag("dontForget"))continue;
                var x=SpellsNew(r,e.Name);x.Known=true;x.HasLevel=true;x.Level=e.Value;x.Stock=e.vPotential;
                map[r.id]=x;
            }
            foreach(var r in SpellsCombatRows(c))if(SpellsUsable(r)&&!map.ContainsKey(r.id))map[r.id]=new SpellsEntry{Row=r,Alias=r.alias,Name=r.GetName(),Spell=CtIsSpell(r),Known=true,
                Search=(r.GetName()+"|"+r.alias+"|"+r.id.ToString(CultureInfo.InvariantCulture)).ToLowerInvariant()};
            spellsKnownSpells=map.Values.Count(x=>x.Spell);spellsKnownActs=map.Count-spellsKnownSpells;
            if(spellsAll)foreach(var x in SpellsCatalog())if(!map.ContainsKey(x.Row.id))
                map[x.Row.id]=new SpellsEntry{Row=x.Row,Alias=x.Alias,Name=x.Name,Search=x.Search,Spell=x.Spell};
            spellsCooling=0;
            foreach(var x in map.Values) {
                x.Cooldown=c.GetCooldown(x.Row.id);if(x.Cooldown>0)spellsCooling++;
                x.Added=c._listAbility!=null&&c._listAbility.Contains(x.Row.id);
            }
            string q=(spellsQuery??"").Trim().ToLowerInvariant();
            spellsShown.Clear();
            spellsShown.AddRange(map.Values.Where(x=>(spellsKind==0||(spellsKind==1)==x.Spell)&&(q.Length==0||x.Search.Contains(q)))
                .OrderBy(x=>x.Known?0:1).ThenBy(x=>x.Spell?0:1).ThenBy(x=>x.Row.id));
            foreach(var x in spellsShown)x.Cost=SpellsCost(c,x);
            if(spellsShown.All(x=>x.Alias!=spellsSel))spellsSel=spellsShown.Count>0?spellsShown[0].Alias:null;
            spellsAt=Time.realtimeSinceStartup;spellsDirty=false;
        }
        SpellsEntry SpellsSelected()=>spellsShown.FirstOrDefault(x=>x.Alias==spellsSel);

        // ── actions ──
        void SpellsDo(string id,params string[] args) {
            Do(id,args);
            SpellsNoteResult();
        }
        // The cast command reports a refused cast as a normal result; show it as a failure here.
        void SpellsNoteResult() {
            spellsResult=status;spellsResultBad=statusKind==2||(status??"").Contains("발동 거절");spellsDirty=true;
        }
        float SpellsSegmentWidth(string[] options)=>options.Length*(options.Max(o=>TextWidth(o,sSeg))+S(8));
        string SpellsWho()=>CardKey(spellsSubject??EClass.pc);
        // "target" when another character is selected, otherwise the selected tile; "self" casts on the caster.
        string SpellsTargetKey() {
            var c=spellsSubject??EClass.pc;
            if(spellsTargetMode==1)return CardKey(c);
            return TargetCard is Chara t&&t!=c&&t.IsAliveInCurrentZone?"target":"point";
        }
        string SpellsTargetLabel() {
            var c=spellsSubject??EClass.pc;
            if(spellsTargetMode==1)return c.NameSimple;
            if(TargetCard is Chara t&&t!=c&&t.IsAliveInCurrentZone)return t.NameSimple;
            var p=TargetPoint;
            return KitText.Display("좌표")+" "+(p==null?"-":CtPosition(p));
        }
        void SpellsLearn(SpellsEntry x)=>SpellsDo("ct.spell.learn",SpellsWho(),x.Alias,spellsRefill[spellsRefillIndex].ToString(CultureInfo.InvariantCulture));
        void SpellsCast(SpellsEntry x)=>SpellsDo("ct.ability.cast",SpellsWho(),x.Alias,SpellsTargetKey());
        void SpellsClearCooldown(SpellsEntry x)=>SpellsDo("ct.ability.cooldown",SpellsWho(),x.Alias,"0");
        void SpellsBook(SpellsEntry x)=>SpellsDo("ct.spell.book",x.Alias,"3");
        void SpellsGrant(SpellsEntry x)=>SpellsDo("ct.ability.add",SpellsWho(),x.Alias);
        void SpellsRevoke(SpellsEntry x)=>SpellsDo("ct.ability.remove",SpellsWho(),x.Alias);
        void SpellsClearAll() {
            string who=SpellsWho();
            foreach(var x in spellsShown.Where(x=>x.Cooldown>0).ToList()) {
                if(!Do("ct.ability.cooldown",who,x.Alias,"0"))break;
            }
            SpellsNoteResult();
        }
        void SpellsMenu(SpellsEntry x,Vector2 at) {
            var items=new List<MenuItem>();
            if(x.Spell) {
                items.Add(new MenuItem(IcDownload,x.Known?"보충":"습득",()=>SpellsLearn(x),false,spellsRefill[spellsRefillIndex]+"%"));
                items.Add(new MenuItem(IcBook,"주문서",()=>SpellsBook(x)));
            } else {
                items.Add(new MenuItem(IcAddUser,"능력 부여",()=>SpellsGrant(x),x.Added));
                items.Add(new MenuItem(IcMinus,"부여 회수",()=>SpellsRevoke(x),!x.Added));
            }
            items.Add(MenuItem.Line);
            items.Add(new MenuItem(IcTarget,"시전",()=>SpellsCast(x)));
            items.Add(new MenuItem(IcTimer,"대기 해제",()=>SpellsClearCooldown(x),x.Cooldown<=0));
            OpenMenu(at,items);
        }

        // ── drawing ──
        void DrawSpellsWindow(Rect body) {
            var e=Event.current;
            var wanted=SpellsWanted(out _);
            if(spellsSubject==null||!ReferenceEquals(wanted,spellsSubject)||spellsSubject.isDestroyed) {
                // A result line about another character would be misleading.
                if(spellsSubject!=null&&!ReferenceEquals(wanted,spellsSubject))spellsResult=null;
                spellsDirty=true;
            }
            if(spellsSubject==null||(e.type==EventType.Layout&&(spellsDirty||Time.realtimeSinceStartup-spellsAt>0.5f)))SpellsRefresh();
            float pad=S(4);
            var head=SpellsHeader(new Rect(body.x,body.y,body.width,S(36)));
            var bar=new Rect(body.x+pad,head.yMax+S(4),body.width-pad*2,RH);
            SpellsToolbar(bar);
            float statusH=S(20),detailH=S(98);
            var status=new Rect(body.x,body.yMax-statusH,body.width,statusH);
            var detail=new Rect(body.x,status.y-detailH,body.width,detailH);
            var list=new Rect(body.x,bar.yMax+S(4),body.width,detail.y-bar.yMax-S(4));
            if(list.height<S(100)) {
                // Short window: keep about three rows of the list and draw a one-row detail strip.
                detailH=S(56);
                detail=new Rect(body.x,status.y-detailH,body.width,detailH);
                list=new Rect(body.x,bar.yMax+S(4),body.width,Mathf.Max(0,detail.y-bar.yMax-S(4)));
            }
            SpellsList(list);
            SpellsDetail(detail);
            SpellsStatus(status);
        }

        Rect SpellsHeader(Rect head) {
            Fill(head,new Color32(52,52,52,255));Fill(new Rect(head.x,head.yMax-1,head.width,1),kLine);
            var c=spellsSubject??EClass.pc;
            float x=head.x+S(6);
            var icon=new Rect(x,head.y+S(3),S(30),S(30));
            Fill(icon,new Color32(40,40,40,255));DrawThumb(icon,CardThumb(c));
            x=icon.xMax+S(6);
            // Right side, from the right edge: caster switch, clear-all, then the meters when there is room.
            float right=head.xMax-S(6);
            var whoOptions=new[]{"플레이어","선택한 인물"};
            float segW=Mathf.Clamp(SpellsSegmentWidth(whoOptions),S(110),Mathf.Max(S(110),head.width-S(130)));
            var seg=new Rect(right-segW,head.y+Mathf.Round((head.height-RH)*0.5f),segW,RH);
            int who=Segments(seg,spellsFollow?1:0,whoOptions,
                new[]{"플레이어의 주문과 기술을 봅니다.","지도에서 선택한 인물의 주문과 기술을 봅니다."});
            if((who==1)!=spellsFollow){spellsFollow=who==1;spellsDirty=true;spellsScroll=Vector2.zero;}
            right=seg.x-S(4);
            if(spellsCooling>0) {
                var all=new Rect(right-S(24),seg.y,S(24),RH);
                if(IconButton(all,IcTimer,"⌛","재사용 대기 모두 해제"))SpellsClearAll();
                right=all.x-S(4);
            }
            float meterW=S(78);
            if(right-x>=S(110)+meterW*2+S(8)) {
                var sp=new Rect(right-meterW,head.y+S(19),meterW,S(13));
                var mp=new Rect(right-meterW,head.y+S(4),meterW,S(13));
                Meter(mp,c.mana.value,c.mana.max,new Color32(58,104,176,255),"MP "+c.mana.value+"/"+c.mana.max);
                Meter(sp,c.stamina.value,c.stamina.max,new Color32(70,140,82,255),"SP "+c.stamina.value+"/"+c.stamina.max);
                right=mp.x-S(6);
            }
            float w=Mathf.Max(S(20),right-x);
            DrawName(new Rect(x,head.y+S(2),w,S(18)),c.NameSimple,sBold);
            var line=new Rect(x,head.y+S(18),w,S(16));
            if(spellsNoSelection)Text(line,Fit("인물을 선택하지 않아 플레이어를 표시합니다.",sSmall,w),sSmall,kWarn);
            else {
                string counts=KitText.Display("주문")+" "+spellsKnownSpells+"  ·  "+KitText.Display("전투 기술")+" "+spellsKnownActs+
                    (spellsCooling>0?"  ·  "+KitText.Display("재사용 대기")+" "+spellsCooling:"");
                DrawName(line,counts,sSmall);
            }
            return head;
        }

        void SpellsToolbar(Rect bar) {
            var kindOptions=new[]{"전체","주문","전투 기술"};
            float kindW=Mathf.Clamp(SpellsSegmentWidth(kindOptions),S(130),S(230));
            float showW=Mathf.Min(S(110),Mathf.Ceil(TextWidth("모두 보기",sLabel))+S(26));
            // Narrow window: the show-all switch keeps only its checkbox, explained by the tooltip.
            bool labelled=bar.width>=kindW+showW+S(150);
            if(!labelled)showW=S(20);
            var show=new Rect(bar.xMax-showW,bar.y,showW,bar.height);
            var kind=new Rect(show.x-S(6)-kindW,bar.y,kindW,bar.height);
            var search=new Rect(bar.x,bar.y,Mathf.Max(S(60),kind.x-S(6)-bar.x),bar.height);
            string q=SearchField(search,spellsQuery,Fit("주문·기술 검색",sDim,search.width-S(hasIcons?38:24)),"lab.spells.search");
            if(q!=spellsQuery){spellsQuery=q;spellsDirty=true;spellsScroll=Vector2.zero;}
            int k=Segments(kind,spellsKind,kindOptions);
            if(k!=spellsKind){spellsKind=k;spellsDirty=true;spellsScroll=Vector2.zero;}
            bool all=CheckBox(new Rect(show.x,show.y,S(20),show.height),spellsAll);
            var label=new Rect(show.x+S(20),show.y,show.width-S(20),show.height);
            if(labelled)Text(label,Fit("모두 보기",sLabel,label.width),sLabel);
            Tip(show,labelled?"배우지 않은 주문과 기술도 모두 보여 줍니다.":KitText.Display("모두 보기")+"\n"+KitText.Display("배우지 않은 주문과 기술도 모두 보여 줍니다."));
            if(labelled&&Pressed(label))all=!all;
            if(all!=spellsAll){spellsAll=all;spellsDirty=true;}
        }

        bool spellsShowLevel,spellsShowCost;
        void SpellsList(Rect area) {
            if(area.height<S(8))return;
            Fill(area,new Color32(46,46,46,255));
            var cols=new Rect(area.x,area.y,area.width,S(18));
            Fill(cols,new Color32(58,58,58,255));Fill(new Rect(cols.x,cols.yMax-1,cols.width,1),kLine);
            var rows=new Rect(area.x,cols.yMax,area.width,area.height-cols.height);
            spellsShowCost=area.width>=S(400);spellsShowLevel=area.width>=S(330);
            float bar=spellsShown.Count*S(24)>rows.height?skin.verticalScrollbar.fixedWidth:0;
            SpellsColumns(new Rect(cols.x,cols.y,cols.width-bar,cols.height),true,null);
            if(spellsShown.Count==0){SpellsEmpty(rows);return;}
            spellsScroll=VirtualList(rows,spellsScroll,spellsShown.Count,S(24),SpellsRow);
        }
        // Column header (head=true) or the value cells of one entry. Returns the space left for the name.
        Rect SpellsColumns(Rect r,bool head,SpellsEntry x) {
            float right=r.xMax-S(6);
            Rect Col(float width){var c=new Rect(right-width,r.y,width,r.height);right-=width+S(4);return c;}
            var cd=Col(S(62));
            var cost=spellsShowCost?Col(S(58)):default(Rect);
            var stock=Col(S(52));
            var lv=spellsShowLevel?Col(S(34)):default(Rect);
            if(head) {
                float nx=r.x+S(32);
                Text(new Rect(nx,r.y,right-nx,r.height),Fit("이름",sSmall,right-nx),sSmall);
                if(spellsShowLevel)DrawLiteral(lv,"Lv",SpellsRightSmall,kDim);
                DrawLiteral(stock,Fit("남은 횟수",SpellsRightSmall,stock.width),SpellsRightSmall,kDim);
                if(spellsShowCost)DrawLiteral(cost,Fit("소모",SpellsRightSmall,cost.width),SpellsRightSmall,kDim);
                DrawLiteral(cd,Fit("대기",SpellsRightSmall,cd.width),SpellsRightSmall,kDim);
                return default(Rect);
            }
            Color dim=new Color32(120,120,120,255);
            if(!x.Known) {
                DrawLiteral(stock.width+cd.width>S(80)?new Rect(stock.x,r.y,cd.xMax-stock.x,r.height):stock,Fit("미습득",sRight,cd.xMax-stock.x),sRight,dim);
            } else {
                if(spellsShowLevel)DrawLiteral(lv,x.HasLevel?x.Level.ToString(CultureInfo.InvariantCulture):"-",sRight,kText);
                if(x.Spell)DrawLiteral(stock,x.Stock.ToString(CultureInfo.InvariantCulture),sRight,x.Stock>0?(Color)kBright:(Color)kBad);
                else DrawLiteral(stock,"-",sRight,dim);
                if(x.Cooldown>0)DrawLiteral(cd,FitLiteral(x.Cooldown+KitText.Display("턴"),sRight,cd.width),sRight,kWarn);
            }
            if(spellsShowCost&&!string.IsNullOrEmpty(x.Cost))DrawLiteral(cost,x.Cost,sRight,x.Known?(Color)kText:dim);
            return new Rect(r.x,r.y,right-r.x,r.height);
        }
        GUIStyle spellsRightSmall;
        GUIStyle SpellsRightSmall {
            get {
                if(spellsRightSmall==null||spellsRightSmall.fontSize!=sSmall.fontSize||spellsRightSmall.font!=sSmall.font)
                    spellsRightSmall=new GUIStyle(sSmall){alignment=TextAnchor.MiddleRight};
                return spellsRightSmall;
            }
        }
        void SpellsRow(int i,Rect r) {
            if(i<0||i>=spellsShown.Count)return;
            var x=spellsShown[i];var e=Event.current;
            bool selected=x.Alias==spellsSel;
            if(selected)Fill(r,kSel);else if(Over(r))Fill(r,kHover);else if(i%2==1)Fill(r,new Color32(255,255,255,6));
            var icon=new Rect(r.x+S(5),r.y+S(2),r.height-S(4),r.height-S(4));
            DrawThumb(icon,ThumbFor("ct.acts",x.Alias),x.Known?1f:0.4f);
            var rest=SpellsColumns(r,false,x);
            float nx=icon.xMax+S(6);
            Color ink=selected?Color.white:x.Known?(Color)kBright:new Color32(130,130,130,255);
            if(x.Added&&!x.Spell) {
                DrawName(new Rect(nx,r.y,Mathf.Max(0,rest.xMax-nx-S(16)),r.height),x.Name,sLabel,ink);
                Glyph(new Rect(rest.xMax-S(16),r.y,S(14),r.height),IcAddUser,kAccent);
            } else DrawName(new Rect(nx,r.y,Mathf.Max(0,rest.xMax-nx),r.height),x.Name,sLabel,ink);
            Tip(r,x.Name+"  ["+x.Alias+" · "+x.Row.id+"]\n"+KitText.Display("더블클릭: 시전 · 우클릭: 메뉴"));
            int clicks=e.clickCount;
            if(Pressed(r)){spellsSel=x.Alias;if(clicks==2)SpellsCast(x);}
            else if(Pressed(r,1)){spellsSel=x.Alias;SpellsMenu(x,GUIUtility.GUIToScreenPoint(e.mousePosition));}
        }
        void SpellsEmpty(Rect rows) {
            bool filtered=(spellsQuery??"").Trim().Length>0;
            string text=filtered?"검색 결과가 없습니다.":spellsKind!=0?"이 분류에 해당하는 항목이 없습니다.":"배운 주문이나 전투 기술이 없습니다.";
            var line=new Rect(rows.x+S(10),rows.y+S(10),rows.width-S(20),RH);
            Glyph(new Rect(line.x,line.y,S(18),RH),IcInfo,kDim);
            Text(new Rect(line.x+S(22),line.y,line.width-S(22),RH),Fit(text,sDim,line.width-S(22)),sDim);
            if(!filtered&&!spellsAll) {
                var b=new Rect(line.x+S(22),line.yMax+S(6),Mathf.Min(S(150),line.width-S(22)),RH);
                if(b.yMax<=rows.yMax&&IconTextButton(b,IcEye,"모두 보기","배우지 않은 주문과 기술도 모두 보여 줍니다.")){spellsAll=true;spellsDirty=true;}
            }
        }

        void SpellsDetail(Rect strip) {
            Fill(strip,new Color32(52,52,52,255));Fill(new Rect(strip.x,strip.y,strip.width,1),kLine);
            var x=SpellsSelected();
            if(x==null) {
                Text(new Rect(strip.x+S(8),strip.y+S(8),strip.width-S(16),RH),Fit("목록에서 주문이나 기술을 고르세요.",sDim,strip.width-S(16)),sDim);
                return;
            }
            bool compact=strip.height<S(90);
            float pad=S(6);
            var icon=new Rect(strip.x+pad,strip.y+S(5),S(34),S(34));
            if(compact)icon=new Rect(strip.x+pad,strip.y+S(4),S(22),S(22));
            Fill(icon,new Color32(40,40,40,255));DrawThumb(icon,ThumbFor("ct.acts",x.Alias),x.Known?1f:0.5f);
            float tx=icon.xMax+S(8),tw=strip.xMax-tx-pad;
            string kind=x.Spell?"주문":"전투 기술";
            float badgeW=Mathf.Ceil(TextWidth(kind,sBadge))+S(6);
            float nameW=Mathf.Min(TextWidth(x.Name,sBold)+S(4),tw-badgeW-S(6));
            DrawName(new Rect(tx,strip.y+S(4),nameW,S(18)),x.Name,sBold);
            var badge=new Rect(tx+nameW+S(4),strip.y+S(6),badgeW,S(14));
            if(badge.xMax<=strip.xMax-pad)Badge(badge,kind,x.Spell?new Color32(74,96,150,255):new Color32(120,86,52,255));
            if(!compact) {
                var stats=new List<string>();
                if(!x.Known)stats.Add(KitText.Display("미습득"));
                else {
                    if(x.HasLevel)stats.Add("Lv "+x.Level);
                    if(x.Spell)stats.Add(KitText.Display("남은 횟수")+" "+x.Stock);
                    if(x.Added)stats.Add(KitText.Display("직접 추가됨"));
                }
                if(!string.IsNullOrEmpty(x.Cost))stats.Add(x.Cost);
                stats.Add(KitText.Display("대기")+" "+(x.Cooldown>0?x.Cooldown+KitText.Display("턴"):"-"));
                stats.Add(x.Alias);
                DrawName(new Rect(tx,strip.y+S(22),tw,S(16)),string.Join("  ·  ",stats.ToArray()),sSmall);
            }
            string detail=null;
            try { detail=x.Row.GetDetail(); } catch(Exception) { }
            Tip(new Rect(strip.x,strip.y,strip.width,icon.yMax-strip.y+S(2)),x.Name+(string.IsNullOrEmpty(detail)?"":"\n"+detail));

            float rowY=compact?icon.yMax+S(3):icon.yMax+S(5);
            var row1=new Rect(strip.x+pad,rowY,strip.width-pad*2,RH);
            var row2=new Rect(row1.x,row1.yMax+S(4),row1.width,RH);
            if(compact) {
                // One row: the main action, cast and cooldown.
                SpellsButtons(row1,
                    x.Spell?(IcDownload,x.Known?"보충":"습득",SpellsLearnTip(),sPrimary,true,(Action)(()=>SpellsLearn(x)))
                        :x.Added?(IcMinus,"부여 회수","직접 추가한 능력을 능력 목록에서 제거합니다.",sButton,true,(Action)(()=>SpellsRevoke(x)))
                        :(IcAddUser,"능력 부여","능력 목록에 추가합니다. NPC는 전투 중 이 능력을 사용합니다.",sPrimary,true,(Action)(()=>SpellsGrant(x))),
                    (IcTarget,"시전",SpellsCastTip(),sButton,true,(Action)(()=>SpellsCast(x))),
                    (IcTimer,"대기 해제",x.Cooldown>0?"재사용 대기시간을 0으로 만듭니다.":"재사용 대기 중이 아닙니다.",sButton,x.Cooldown>0,(Action)(()=>SpellsClearCooldown(x))));
                return;
            }
            if(x.Spell) {
                float segW=Mathf.Clamp(row1.width*0.42f,S(132),S(208));
                var seg=new Rect(row1.x,row1.y,segW,RH);
                spellsRefillIndex=Segments(seg,spellsRefillIndex,spellsRefill.Select(v=>v+"%").ToArray(),
                    spellsRefill.Select(v=>KitText.Display("습득·보충할 때 게임 규칙으로 얻는 사용 횟수에 곱하는 배율입니다.")+"  "+v+"%").ToArray());
                SpellsButtons(new Rect(seg.xMax+S(6),row1.y,row1.xMax-seg.xMax-S(6),RH),
                    (IcDownload,x.Known?"보충":"습득",SpellsLearnTip(),sPrimary,true,(Action)(()=>SpellsLearn(x))),
                    (IcBook,"주문서","이 주문의 마법서(독서 3회)를 플레이어 가방에 넣습니다.",sButton,true,(Action)(()=>SpellsBook(x))));
            } else {
                float end=SpellsButtons(row1,
                    (IcAddUser,"능력 부여","능력 목록에 추가합니다. NPC는 전투 중 이 능력을 사용합니다.",x.Added?sButton:sPrimary,!x.Added,(Action)(()=>SpellsGrant(x))),
                    (IcMinus,"부여 회수",x.Added?"직접 추가한 능력을 능력 목록에서 제거합니다.":"직접 추가한 능력만 회수할 수 있습니다.",sButton,x.Added,(Action)(()=>SpellsRevoke(x))));
                float hw=row1.xMax-end-S(6);
                if(hw>S(60)&&!x.Known)Text(new Rect(end+S(6),row1.y,hw,RH),Fit("배우지 않은 기술입니다.",sSmall,hw),sSmall);
            }
            var targetOptions=new[]{"선택 대상","자신"};
            float tW=Mathf.Clamp(SpellsSegmentWidth(targetOptions),S(100),Mathf.Max(S(100),row2.width-S(70)));
            var tseg=new Rect(row2.x,row2.y,tW,RH);
            spellsTargetMode=Segments(tseg,spellsTargetMode,targetOptions,
                new[]{"선택한 인물에게, 인물이 없으면 선택 좌표에 시전합니다.","시전자 자신에게 시전합니다."});
            float after=SpellsButtons(new Rect(tseg.xMax+S(6),row2.y,row2.xMax-tseg.xMax-S(6),RH),
                (IcTarget,"시전",SpellsCastTip(),sButton,true,(Action)(()=>SpellsCast(x))),
                (IcTimer,"대기 해제",x.Cooldown>0?"재사용 대기시간을 0으로 만듭니다.":"재사용 대기 중이 아닙니다.",sButton,x.Cooldown>0,(Action)(()=>SpellsClearCooldown(x))));
            float lw=row2.xMax-after-S(6);
            if(lw>S(50)) {
                var lab=new Rect(after+S(6),row2.y,lw,RH);
                Glyph(new Rect(lab.x,lab.y,S(14),RH),IcRight,kDim);
                DrawName(new Rect(lab.x+S(15),lab.y,lab.width-S(15),RH),SpellsTargetLabel(),sSmall);
            }
        }
        string SpellsLearnTip()=>KitText.Display("게임 규칙으로 주문을 배우거나 사용 횟수를 보충합니다.")+"  "+spellsRefill[spellsRefillIndex]+"%";
        string SpellsCastTip()=>KitText.Display("대상")+": "+SpellsTargetLabel()+"\n"+KitText.Display("더블클릭: 시전 · 우클릭: 메뉴");

        // Buttons from the left edge of the row; labels give way to icons when the row is too narrow.
        // Returns the right edge of the last button.
        float SpellsButtons(Rect row,params (string icon,string label,string tip,GUIStyle style,bool enabled,Action run)[] items) {
            float gap=S(4),x=row.x;
            var widths=items.Select(b=>Mathf.Ceil(TextWidth(b.label,sLabel))+S(hasIcons?32:16)).ToArray();
            bool iconsOnly=hasIcons&&widths.Sum()+gap*(items.Length-1)>row.width;
            if(iconsOnly)for(int i=0;i<widths.Length;i++)widths[i]=Mathf.Min(S(30),(row.width-gap*(items.Length-1))/items.Length);
            else if(!hasIcons&&widths.Sum()+gap*(items.Length-1)>row.width)
                for(int i=0;i<widths.Length;i++)widths[i]=(row.width-gap*(items.Length-1))/items.Length;
            for(int i=0;i<items.Length;i++) {
                var b=items[i];var r=new Rect(x,row.y,widths[i],row.height);
                bool keep=UnityEngine.GUI.enabled;UnityEngine.GUI.enabled=keep&&b.enabled;
                bool hit;
                if(iconsOnly) {
                    Tip(r,b.label+"\n"+KitText.Display(b.tip));
                    hit=UnityEngine.GUI.Button(r,"",b.style);
                    Glyph(r,b.icon,b.enabled?(Color)b.style.normal.textColor:(Color)kDim);
                } else if(!hasIcons) hit=Button(r,Fit(b.label,b.style,r.width),b.style,b.tip);
                else hit=IconTextButton(r,b.icon,b.label,b.tip,b.style,b.enabled?(Color?)null:(Color)kDim);
                UnityEngine.GUI.enabled=keep;
                // Disabled buttons still explain themselves.
                if(!b.enabled)Tip(r,b.tip);
                if(hit&&b.enabled)b.run();
                x=r.xMax+gap;
            }
            return x-gap;
        }

        void SpellsStatus(Rect r) {
            Fill(r,new Color32(42,42,42,255));Fill(new Rect(r.x,r.y,r.width,1),kLine);
            if(string.IsNullOrEmpty(spellsResult)) {
                Text(new Rect(r.x+S(6),r.y,r.width-S(12),r.height),Fit("더블클릭: 시전 · 우클릭: 메뉴",sSmall,r.width-S(12)),sSmall);
                return;
            }
            Color c=spellsResultBad?(Color)kBad:(Color)kGood;
            Glyph(new Rect(r.x+S(4),r.y,S(16),r.height),spellsResultBad?IcError:IcCheck,c);
            float x=r.x+S(hasIcons?22:6),w=r.xMax-x-S(4);
            string shown=KitText.Display(spellsResult);
            DrawLiteral(new Rect(x,r.y,w,r.height),FitLiteral(shown,sSmall,w),sSmall,spellsResultBad?(Color)kBad:(Color)kText);
            Tip(r,spellsResult);
        }
    }
}
