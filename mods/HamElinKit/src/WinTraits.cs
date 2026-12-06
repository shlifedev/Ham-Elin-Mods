using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace HamElinKit {
    // Feats and conditions window (content.states). Shows one character, the selected one or the
    // player, with tabs for feats, attributes, skills and active conditions. Each tab is a searchable
    // list with a stepper, checkbox or slider per row; "show all" adds every entry that can be added.
    // Every change runs the registered command through Do, so the write gate and status line apply.
    public sealed partial class Lab {
        partial void RegisterTraitsWindow() { Window("content.states",460,520,DrawTraitsWindow); }

        const int TraitsFeats=0,TraitsAttributes=1,TraitsSkills=2,TraitsConditions=3;
        static readonly string[] traitsTabNames={"특성","능력치","기술","상태 효과"};
        static readonly string[] traitsTabIcons={IcStarOn,IcPulse,IcWrench,IcHeart};
        static readonly int[] traitsPowers={50,100,200,500};
        sealed class TraitsRow {
            internal string Alias,Name,Tip,Header;
            internal Thumb Thumb;
            // Value is what the command edits (feat level or base value); Shown is the final value.
            internal int Value,Shown,Max,Power,Duration,DurationMax,Index;
            internal bool Owned,Toggle,Timed;
            internal float Y,H;
        }
        readonly List<TraitsRow> traitsRows=new List<TraitsRow>();
        readonly int[] traitsCounts=new int[4];
        List<SourceStat.Row> traitsConditionSource;
        int traitsTab,traitsPower=1,traitsSeenTarget=-1,traitsShownUid=-1,traitsListed;
        bool traitsPinPc,traitsShowAll,traitsDirty=true,traitsActed;
        string traitsQuery="",traitsBuilt;
        float traitsBuiltAt,traitsHeight;
        Vector2 traitsScroll;
        // Slider preview, committed on release.
        string traitsPendKey;
        int traitsPendValue;
        // Value drag on a stepper's number, committed on release.
        string traitsDragKey;
        int traitsDragFrom,traitsDragMin,traitsDragMax,traitsDragValue,traitsDragControl;
        float traitsDragX;
        Action<int> traitsDragCommit;

        // The selected character, unless the player was chosen; a new selection on the map is followed again.
        Chara TraitsChara() {
            var t=TargetCard as Chara;
            int uid=t!=null&&t.IsAliveInCurrentZone?t.uid:-1;
            if(uid!=traitsSeenTarget){traitsSeenTarget=uid;if(uid>=0)traitsPinPc=false;}
            return uid>=0&&!traitsPinPc?t:EClass.pc;
        }
        void TraitsDo(string id,params string[] values) {
            Do(id,values);
            traitsActed=true;traitsDirty=true;
        }
        static bool TraitsIsSkill(SourceElement.Row r)=>r.isSkill&&!r.isAttribute;
        static bool TraitsIsFeat(SourceElement.Row r)=>r.category=="feat";

        void DrawTraitsWindow(Rect body) {
            TraitsDragInput();
            var c=TraitsChara();
            string key=CardKey(c);
            var e=Event.current;
            // The status line belongs to the character it was produced for.
            if(c.uid!=traitsShownUid){traitsShownUid=c.uid;traitsActed=false;traitsPendKey=null;}
            string built=c.uid+"|"+traitsTab+"|"+traitsShowAll+"|"+traitsQuery+"|"+KitText.Code;
            bool stale=traitsDirty||built!=traitsBuilt||Time.realtimeSinceStartup-traitsBuiltAt>0.5f;
            if((e.type==EventType.Layout&&stale&&GUIUtility.hotControl==0)||traitsBuilt==null||(built!=traitsBuilt&&e.type==EventType.Layout))
                TraitsBuild(c,built);

            float pad=S(6);
            var head=new Rect(body.x,body.y,body.width,S(46));
            TraitsHeader(head,c);
            var tabs=new Rect(body.x+pad,head.yMax+S(5),body.width-pad*2,RH+S(2));
            TraitsTabs(tabs);
            var tools=new Rect(body.x+pad,tabs.yMax+S(5),body.width-pad*2,RH);
            TraitsToolbar(tools,c,key);

            var status=new Rect(body.x,body.yMax-RH-S(4),body.width,RH+S(4));
            float bottom=status.y;
            if(traitsTab==TraitsConditions) {
                var power=new Rect(body.x+pad,bottom-RH-S(5),body.width-pad*2,RH);
                TraitsPowerRow(power);
                bottom=power.y-S(4);
            }
            var list=new Rect(body.x,tools.yMax+S(5),body.width,Mathf.Max(0,bottom-tools.yMax-S(5)));
            Fill(new Rect(list.x,list.y-1,list.width,1),kLine);
            Fill(list,new Color32(46,46,46,255));
            TraitsList(list,c,key);
            TraitsStatus(status);
        }

        void TraitsHeader(Rect r,Chara c) {
            Fill(r,new Color32(52,52,52,255));Fill(new Rect(r.x,r.yMax-1,r.width,1),kLine);
            var thumb=new Rect(r.x+S(6),r.y+S(5),S(36),S(36));
            Fill(thumb,new Color32(38,38,38,255));Outline(thumb,new Color32(30,30,30,255));
            DrawThumb(new Rect(thumb.x+S(2),thumb.y+S(2),thumb.width-S(4),thumb.height-S(4)),CardThumb(c));
            Tip(thumb,"인스펙터에서 보기");
            if(Pressed(thumb))SelectCard(c);

            var other=TargetCard as Chara;
            bool canTarget=other!=null&&!other.IsPC&&other.IsAliveInCurrentZone;
            string label=c.IsPC?"선택한 인물":"플레이어";
            float bw=TextWidth(label,sLabel)+S(hasIcons?32:16);
            // Icon only when the name would get less than about 140 pixels.
            bool narrow=r.xMax-thumb.xMax-S(20)-bw<S(140);
            if(narrow)bw=S(hasIcons?24:28);
            var button=new Rect(r.xMax-bw-S(6),r.y+S(5),bw,RH);
            UnityEngine.GUI.enabled=!c.IsPC||canTarget;
            string tip=c.IsPC?(canTarget?"지도에서 선택한 인물을 봅니다.":"지도에서 인물을 선택하면 그 인물을 보여 줍니다."):"플레이어의 특성과 상태를 봅니다.";
            bool hit=narrow?IconButton(button,c.IsPC?IcCursor:IcPerson,c.IsPC?"◎":"P",tip):IconTextButton(button,c.IsPC?IcCursor:IcPerson,label,tip);
            UnityEngine.GUI.enabled=true;
            if(hit){traitsPinPc=!c.IsPC;traitsDirty=true;traitsScroll=Vector2.zero;}

            float x=thumb.xMax+S(8),w=button.x-x-S(6);
            DrawName(new Rect(x,r.y+S(4),w,RH),c.Name,sBold);
            string role=KitText.Display(c.IsPC?"플레이어":c.IsPCParty?"파티 동료":"선택한 인물");
            string sub="Lv."+c.LV+"  ·  "+c.race.GetName()+" "+c.job.GetName()+"  ·  "+role;
            DrawLiteral(new Rect(x,r.y+S(23),w,S(18)),FitLiteral(sub,sSmall,w),sSmall,kDim);
            Tip(new Rect(x,r.y,w,r.height),c.Name+"  #"+c.uid+"  ["+c.id+"]");
        }

        void TraitsTabs(Rect r) {
            // Icons on every tab or on none, so the labels line up.
            float cell=Mathf.Floor(r.width/4)-S(1);
            bool icons=hasIcons;
            for(int i=0;i<4&&icons;i++)icons=cell>TextWidth(KitText.Display(traitsTabNames[i])+" "+traitsCounts[i],sCenter)+S(24);
            for(int i=0;i<4;i++) {
                float x0=Mathf.Round(r.x+r.width*i/4),x1=Mathf.Round(r.x+r.width*(i+1)/4);
                var t=new Rect(x0,r.y,x1-x0-(i<3?S(1):0),r.height);
                bool on=i==traitsTab;
                if(UnityEngine.GUI.Button(t,"",on?sSegOn:sSeg)&&!on){traitsTab=i;traitsScroll=Vector2.zero;traitsDirty=true;traitsPendKey=null;}
                string text=KitText.Display(traitsTabNames[i])+" "+traitsCounts[i];
                float iw=icons?S(18):0;
                float tw=Mathf.Min(sCenter.CalcSize(new GUIContent(text)).x,t.width-iw-S(4));
                float x=Mathf.Round(t.center.x-(iw+tw)*0.5f);
                if(iw>0)Glyph(new Rect(x,t.y,iw,t.height),traitsTabIcons[i],on?Color.white:(Color)new Color32(170,196,222,255));
                DrawLiteral(new Rect(x+iw,t.y,tw+S(2),t.height),FitLiteral(text,sCenter,tw+S(2)),sCenter,on?Color.white:(Color)kText);
                Tip(t,traitsTabNames[i]);
            }
        }

        void TraitsToolbar(Rect r,Chara c,string key) {
            bool canAdd=traitsTab!=TraitsAttributes;
            string allLabel="모두 보기";
            float allW=TextWidth(allLabel,sLabel)+S(hasIcons?30:14),addW=TextWidth("추가",sLabel)+S(hasIcons?30:14);
            bool compact=r.width-allW-(canAdd?addW:0)<S(150);
            if(compact){allW=S(24);addW=S(24);}
            var all=new Rect(r.xMax-allW,r.y,allW,r.height);
            var add=new Rect(all.x-(canAdd?addW+S(3):0),r.y,canAdd?addW:0,r.height);
            var search=new Rect(r.x,r.y,(canAdd?add.x:all.x)-r.x-S(4),r.height);
            string q=SearchField(search,traitsQuery,"이름이나 ID로 검색","traits.search");
            if(q!=traitsQuery){traitsQuery=q;traitsScroll=Vector2.zero;traitsDirty=true;}

            string allTip="가진 항목만 보거나, 추가할 수 있는 항목까지 모두 봅니다.";
            bool toggled;
            if(compact)toggled=IconButton(all,IcList,"≡",allTip,traitsShowAll);
            else {
                toggled=UnityEngine.GUI.Button(all,"",traitsShowAll?sMiniOn:sButton);
                Tip(all,allTip);
                float gx=all.x+S(6);
                if(hasIcons){Glyph(new Rect(gx,all.y,S(16),all.height),traitsShowAll?IcCheck:IcList,traitsShowAll?Color.white:(Color)kText);gx+=S(19);}
                Text(new Rect(gx,all.y,all.xMax-gx-S(2),all.height),Fit(allLabel,sLabel,all.xMax-gx-S(2)),sLabel,traitsShowAll?Color.white:(Color)kBright);
            }
            if(toggled){traitsShowAll=!traitsShowAll;traitsDirty=true;traitsScroll=Vector2.zero;}

            if(!canAdd)return;
            string addTip=traitsTab==TraitsFeats?"추가할 특성":traitsTab==TraitsSkills?"추가할 기술":"추가할 상태 효과";
            bool pick=compact?IconButton(add,IcAdd,"+",addTip):IconTextButton(add,IcAdd,"추가",addTip);
            if(pick)TraitsOpenPicker(add,c,key);
        }

        void TraitsOpenPicker(Rect anchor,Chara c,string key) {
            var screen=ToScreen(anchor);
            if(traitsTab==TraitsConditions) {
                int power=traitsPowers[traitsPower];
                OpenPicker(screen,"ct.stats",null,ch=>TraitsDo("ct.states.apply",key,ch.Id,power.ToString()),"추가할 상태 효과");
                return;
            }
            bool feats=traitsTab==TraitsFeats;
            var have=new HashSet<int>(c.elements.dict.Values.Where(e=>feats?e.Value!=0:(e.vBase!=0||e.Value!=0)).Select(e=>e.id));
            var choices=EClass.sources.elements.rows.Where(row=>(feats?TraitsIsFeat(row):TraitsIsSkill(row))&&!have.Contains(row.id))
                .Select(row=>new Choice(row.alias,row.GetName(),row.group+" · "+row.id)).ToList();
            if(feats)OpenPicker(screen,"ct.feats",null,ch=>TraitsDo("ct.feat.set",key,ch.Id,"1"),"추가할 특성",choices);
            else OpenPicker(screen,"ct.skills",null,ch=>TraitsDo("ct.actor.attribute",key,ch.Id,"1"),"추가할 기술",choices);
        }

        void TraitsPowerRow(Rect r) {
            string label="적용 강도";
            float lw=Mathf.Min(TextWidth(label,sDim)+S(4),r.width*0.4f);
            Text(new Rect(r.x,r.y,lw,r.height),Fit(label,sDim,lw),sDim);
            Tip(new Rect(r.x,r.y,lw,r.height),"추가하거나 ‘적용’을 누를 때 쓰는 강도입니다. 게임의 저항과 중첩 처리를 거칩니다.");
            float sx=r.x+lw+S(4),sw=r.xMax-sx;
            for(int i=0;i<traitsPowers.Length;i++) {
                float x0=Mathf.Round(sx+sw*i/traitsPowers.Length),x1=Mathf.Round(sx+sw*(i+1)/traitsPowers.Length);
                var t=new Rect(x0,r.y,x1-x0-S(1),r.height);
                if(UnityEngine.GUI.Button(t,traitsPowers[i].ToString(),i==traitsPower?sSegOn:sSeg))traitsPower=i;
            }
        }

        void TraitsStatus(Rect r) {
            Fill(r,new Color32(50,50,50,255));Fill(new Rect(r.x,r.y,r.width,1),kLine);
            var line=new Rect(r.x+S(6),r.y+S(2),r.width-S(12),RH);
            bool failed=traitsActed&&statusKind==2;
            string text;
            if(traitsActed)text=status;
            else if(traitsTab==TraitsFeats)text="−/+ 또는 숫자를 좌우로 끌어 레벨을 바꿉니다. 0이면 해제됩니다.";
            else if(traitsTab==TraitsConditions)text="막대를 끌어 남은 지속 값을 정합니다.";
            else text="기본값을 바꿉니다. Shift를 누르고 있으면 10씩 바뀝니다.";
            float gx=line.x;
            if(hasIcons){Glyph(new Rect(gx,line.y,S(16),line.height),failed?IcError:traitsActed?IcCheck:IcInfo,failed?(Color)kBad:traitsActed?(Color)kGood:(Color)kDim);gx+=S(19);}
            var tr=new Rect(gx,line.y,line.xMax-gx,line.height);
            Text(tr,Fit(text,sSmall,tr.width),sSmall,failed?(Color)kBad:traitsActed?(Color)kText:(Color)kDim);
            Tip(tr,text);
        }

        // ── list ──
        void TraitsBuild(Chara c,string built) {
            traitsRows.Clear();traitsBuilt=built;traitsBuiltAt=Time.realtimeSinceStartup;traitsDirty=false;
            string q=traitsQuery.Trim();
            bool Match(string name,string alias)=>q.Length==0||(name??"").IndexOf(q,StringComparison.OrdinalIgnoreCase)>=0||(alias??"").IndexOf(q,StringComparison.OrdinalIgnoreCase)>=0;
            var elements=c.elements.dict.Values.ToList();
            traitsCounts[TraitsFeats]=elements.Count(e=>TraitsIsFeat(e.source)&&e.Value!=0);
            traitsCounts[TraitsAttributes]=elements.Count(e=>e.source.isAttribute);
            traitsCounts[TraitsSkills]=elements.Count(e=>TraitsIsSkill(e.source)&&(e.vBase!=0||e.Value!=0));
            traitsCounts[TraitsConditions]=c.conditions.Count;
            float y=0,line=RH+S(4);
            traitsListed=0;
            void Add(TraitsRow row){row.Y=y;y+=row.H;traitsRows.Add(row);if(row.Header==null)traitsListed++;}
            void Header(string text,int n){if(n>0)Add(new TraitsRow{Header=text,Value=n,H=S(22)});}

            if(traitsTab==TraitsConditions) {
                var have=new HashSet<string>();
                var mine=new List<TraitsRow>();
                int index=0;
                foreach(var con in c.conditions.ToList()) {
                    string alias=con.source.alias;have.Add(alias);
                    string name=con.Name;
                    if(Match(name,alias)) {
                        Thumb icon;
                        try { var s=con.GetSprite();icon=s?new Thumb{Sprite=s,Tint=Color.white}:ThumbFor("stat",alias); } catch(Exception) { icon=ThumbFor("stat",alias); }
                        if(!icon.Any)icon=Icon(IcPulse);
                        int max=con.MaxDuration>0?con.MaxDuration:Mathf.Min(99999,Mathf.Max(100,Mathf.CeilToInt(con.value*1.5f/10f)*10));
                        mine.Add(new TraitsRow{Alias=alias,Name=name,Thumb=icon,Owned=true,Power=con.power,Duration=con.value,DurationMax=max,
                            Timed=con.HasDuration&&!con.isPerfume,Index=index,H=S(44),
                            Tip=name+"  ["+alias+"]\n"+KitText.Display("효과 강도")+" "+con.power+"  ·  "+KitText.Display("남은 지속 값")+" "+con.value+(con.MaxDuration>0?" / "+con.MaxDuration:"")});
                    }
                    index++;
                }
                foreach(var row in mine)Add(row);
                if(traitsShowAll) {
                    if(traitsConditionSource==null)traitsConditionSource=EClass.sources.stats.rows.Where(CtIsCondition).OrderBy(s=>s.id).ToList();
                    var extra=traitsConditionSource.Where(s=>!have.Contains(s.alias)).Select(s=>new{s,name=s.GetName()}).Where(v=>Match(v.name,v.s.alias)).ToList();
                    Header("추가할 수 있는 항목",extra.Count);
                    foreach(var v in extra)
                        Add(new TraitsRow{Alias=v.s.alias,Name=v.name,Thumb=ThumbFor("stat",v.s.alias),H=line,Tip=v.name+"  ["+v.s.alias+"]"});
                }
            } else {
                Func<SourceElement.Row,bool> kind=traitsTab==TraitsFeats?TraitsIsFeat:traitsTab==TraitsAttributes?(Func<SourceElement.Row,bool>)(r=>r.isAttribute):TraitsIsSkill;
                var owned=elements.Where(e=>kind(e.source)&&(traitsTab==TraitsAttributes||(traitsTab==TraitsFeats?e.Value!=0:e.vBase!=0||e.Value!=0)));
                // Main attributes (STR … CHA, speed, luck) first, as in the character sheet.
                owned=traitsTab==TraitsAttributes?owned.OrderBy(e=>e.id>=70&&e.id<=79?0:1).ThenBy(e=>e.id):owned.OrderBy(e=>e.id);
                var have=new HashSet<int>();
                foreach(var el in owned) {
                    have.Add(el.id);
                    string name=el.Name;
                    if(!Match(name,el.source.alias))continue;
                    Add(TraitsElementRow(el.source,name,true,traitsTab==TraitsFeats?el.ValueWithoutLink:el.vBase,el.Value));
                }
                if(traitsShowAll) {
                    var extra=EClass.sources.elements.rows.Where(r=>kind(r)&&!have.Contains(r.id)).Select(r=>new{r,name=r.GetName()}).Where(v=>Match(v.name,v.r.alias)).ToList();
                    Header("추가할 수 있는 항목",extra.Count);
                    foreach(var v in extra)Add(TraitsElementRow(v.r,v.name,false,0,0));
                }
            }
            traitsHeight=y;
        }
        TraitsRow TraitsElementRow(SourceElement.Row src,string name,bool owned,int value,int shown) {
            bool feat=TraitsIsFeat(src);
            int max=feat?(src.max>0?src.max:100):9999;
            string tip=name+"  ["+src.alias+"]";
            if(shown!=value)tip+="\n"+KitText.Display(feat?"최종 레벨":"최종값")+" "+shown;
            tip+="\n"+KitText.Display(feat?(max==1?"체크하면 부여하고 해제하면 없앱니다.":"0으로 내리면 해제됩니다."):"기본값을 바꿉니다. 장비와 종족 보정은 최종값에 더해집니다.");
            return new TraitsRow{Alias=src.alias,Name=name,Thumb=ThumbFor("element",src.alias),Owned=owned,Value=value,Shown=shown,Max=max,Toggle=feat&&max==1,H=RH+S(4),Tip=tip};
        }

        void TraitsList(Rect list,Chara c,string key) {
            if(traitsListed==0) {
                TraitsEmpty(list,c,key);
                return;
            }
            float bar=skin.verticalScrollbar.fixedWidth;
            var view=new Rect(0,0,list.width-(traitsHeight>list.height?bar:0),Mathf.Max(traitsHeight,1));
            traitsScroll=UnityEngine.GUI.BeginScrollView(list,traitsScroll,view,false,false);
            for(int i=0;i<traitsRows.Count;i++) {
                var row=traitsRows[i];
                if(row.Y+row.H<traitsScroll.y||row.Y>traitsScroll.y+list.height)continue;
                var r=new Rect(0,row.Y,view.width,row.H);
                if(row.Header!=null)TraitsHeaderRow(r,row);
                else if(traitsTab==TraitsConditions)TraitsConditionRow(r,row,key);
                else TraitsElementRowDraw(r,row,key);
            }
            UnityEngine.GUI.EndScrollView();
        }
        void TraitsEmpty(Rect list,Chara c,string key) {
            bool searching=traitsQuery.Trim().Length>0;
            string text=searching?"검색 결과가 없습니다.":traitsTab==TraitsFeats?"보유한 특성이 없습니다.":traitsTab==TraitsSkills?"익힌 기술이 없습니다.":
                traitsTab==TraitsConditions?"걸린 상태 효과가 없습니다.":"표시할 능력치가 없습니다.";
            var msg=new Rect(list.x+S(10),list.y+S(14),list.width-S(20),RH);
            if(hasIcons){Glyph(new Rect(msg.x,msg.y,S(18),msg.height),searching?IcSearch:IcInfo,kDim);msg.x+=S(22);msg.width-=S(22);}
            Text(msg,Fit(text,sLabel,msg.width),sLabel,kDim);
            if(searching||traitsShowAll||traitsTab==TraitsAttributes)return;
            string label=traitsTab==TraitsConditions?"상태 효과 추가":"모두 보기";
            var b=new Rect(list.x+S(10),msg.yMax+S(8),Mathf.Min(TextWidth(label,sLabel)+S(hasIcons?34:18),list.width-S(20)),RH);
            if(IconTextButton(b,traitsTab==TraitsConditions?IcAdd:IcList,label,null)) {
                if(traitsTab==TraitsConditions)TraitsOpenPicker(b,c,key);
                else{traitsShowAll=true;traitsDirty=true;}
            }
        }
        void TraitsHeaderRow(Rect r,TraitsRow row) {
            Fill(r,new Color32(52,52,52,255));Fill(new Rect(r.x,r.yMax-1,r.width,1),kLine);
            string text=KitText.Display(row.Header)+"  "+row.Value;
            DrawLiteral(new Rect(r.x+S(8),r.y,r.width-S(16),r.height),FitLiteral(text,sSection,r.width-S(16)),sSection,sSection.normal.textColor);
        }
        void TraitsElementRowDraw(Rect r,TraitsRow row,string key) {
            if(Over(r))Fill(r,kHover);
            Fill(new Rect(r.x+S(6),r.yMax-1,r.width-S(12),1),new Color32(255,255,255,8));
            float ts=S(20);
            DrawThumb(new Rect(r.x+S(5),r.y+Mathf.Round((r.height-ts)*0.5f),ts,ts),row.Thumb,row.Owned?1f:0.55f);
            var ctl=new Rect(r.xMax-S(98),r.y+S(2),S(92),r.height-S(4));
            string alias=row.Alias;
            bool feat=traitsTab==TraitsFeats;
            if(row.Toggle) {
                bool on=row.Value>0;
                var box=new Rect(ctl.xMax-S(36),r.y+Mathf.Round((r.height-checkOn.height)*0.5f),checkOn.width,checkOn.height);
                var hit=new Rect(ctl.x,r.y,ctl.width,r.height);
                Image(box,on?checkOn:checkOff,Color.white);
                Tip(hit,on?"특성 해제":"특성 부여");
                if(Pressed(hit))TraitsDo("ct.feat.set",key,alias,on?"0":"1");
            } else {
                Action<int> commit=feat?(Action<int>)(v=>TraitsDo("ct.feat.set",key,alias,v.ToString())):v=>TraitsDo("ct.actor.attribute",key,alias,v.ToString());
                TraitsStepper(ctl,(feat?"f|":"e|")+alias,row.Value,0,row.Max,commit);
            }
            float right=ctl.x-S(4);
            if(row.Shown!=row.Value&&row.Owned) {
                string fin="("+row.Shown+")";
                float fw=sSmall.CalcSize(new GUIContent(fin)).x+S(2);
                right-=fw;
                DrawLiteral(new Rect(right,r.y,fw,r.height),fin,sSmall,row.Shown>row.Value?(Color)kGood:(Color)kBad);
                right-=S(2);
            }
            float nx=r.x+ts+S(10);
            var name=new Rect(nx,r.y,Mathf.Max(0,right-nx),r.height);
            DrawName(name,row.Name,sLabel,row.Owned?(Color)kText:(Color)kDim);
            Tip(new Rect(r.x,r.y,ctl.x-r.x,r.height),row.Tip);
        }
        void TraitsConditionRow(Rect r,TraitsRow row,string key) {
            if(Over(r))Fill(r,kHover);
            Fill(new Rect(r.x+S(6),r.yMax-1,r.width-S(12),1),new Color32(255,255,255,8));
            string alias=row.Alias;
            if(!row.Owned) {
                float ts=S(20);
                DrawThumb(new Rect(r.x+S(5),r.y+Mathf.Round((r.height-ts)*0.5f),ts,ts),row.Thumb,0.6f);
                string label="적용";
                float bw=TextWidth(label,sLabel)+S(hasIcons?30:14);
                var b=new Rect(r.xMax-bw-S(6),r.y+S(2),bw,r.height-S(4));
                var st=new GUIStyle(sButton){fixedHeight=b.height};
                if(IconTextButton(b,IcAdd,label,KitText.Display("적용 강도")+" "+traitsPowers[traitsPower],st))
                    TraitsDo("ct.states.apply",key,alias,traitsPowers[traitsPower].ToString());
                var label2=new Rect(r.x+ts+S(10),r.y,b.x-r.x-ts-S(14),r.height);
                DrawName(label2,row.Name,sLabel,kDim);
                Tip(label2,row.Tip);
                return;
            }
            var thumb=new Rect(r.x+S(5),r.y+S(6),S(32),S(32));
            Fill(thumb,new Color32(38,38,38,255));
            DrawThumb(new Rect(thumb.x+S(2),thumb.y+S(2),thumb.width-S(4),thumb.height-S(4)),row.Thumb);
            var close=new Rect(r.xMax-S(26),r.y+S(3),S(20),RH-S(2));
            if(IconButton(close,IcClose,"×","이 상태 해제",false,kDim))TraitsDo("ct.states.clear",key,alias);
            float x=thumb.xMax+S(8);
            string power=KitText.Display("효과 강도")+" "+row.Power;
            float pw=sSmall.CalcSize(new GUIContent(power)).x+S(4);
            var pr=new Rect(close.x-pw-S(4),r.y+S(2),pw,RH);
            DrawLiteral(pr,power,sSmall,kDim);
            var name=new Rect(x,r.y+S(2),Mathf.Max(0,pr.x-x-S(4)),RH);
            DrawName(name,row.Name,sBold);
            Tip(new Rect(r.x,r.y,pr.xMax-r.x,RH+S(2)),row.Tip);

            var second=new Rect(x,r.y+S(22),r.xMax-x-S(8),RH);
            if(!row.Timed) {
                Text(second,Fit("지속 시간이 없는 상태입니다.",sSmall,second.width),sSmall,kDim);
                return;
            }
            string id="d|"+alias+"|"+row.Index;
            int shown=traitsPendKey==id?traitsPendValue:row.Duration;
            string read=shown+" / "+row.DurationMax;
            float rw=Mathf.Max(S(64),sSmall.CalcSize(new GUIContent(read)).x+S(6));
            var slider=new Rect(second.x,second.y+Mathf.Round((second.height-S(12))*0.5f),Mathf.Max(S(20),second.width-rw-S(6)),S(12));
            float v=UnityEngine.GUI.HorizontalSlider(slider,shown,1,row.DurationMax);
            int next=Mathf.Clamp(Mathf.RoundToInt(v),1,row.DurationMax);
            if(next!=shown){traitsPendKey=id;traitsPendValue=next;shown=next;read=shown+" / "+row.DurationMax;}
            DrawLiteral(new Rect(slider.xMax+S(6),second.y,rw,second.height),read,sSmall,traitsPendKey==id?(Color)kBright:(Color)kText);
            Tip(new Rect(second.x,second.y,second.width,second.height),"막대를 끌어 남은 지속 값을 정합니다. 상태에 따라 단위와 상한이 다릅니다.");
            if(traitsPendKey==id&&GUIUtility.hotControl==0&&Painting) {
                traitsPendKey=null;
                if(traitsPendValue!=row.Duration)TraitsDo("ct.states.duration",key,alias,traitsPendValue.ToString());
            }
        }

        // −  value  +  with the value draggable left and right; Shift steps by ten.
        void TraitsStepper(Rect r,string id,int value,int min,int max,Action<int> commit) {
            bool dragging=traitsDragKey==id;
            int shown=dragging?traitsDragValue:value;
            float bw=S(20);
            var minus=new Rect(r.x,r.y,bw,r.height);
            var plus=new Rect(r.xMax-bw,r.y,bw,r.height);
            var mid=new Rect(minus.xMax+S(2),r.y,plus.x-minus.xMax-S(4),r.height);
            var seg=new GUIStyle(sSeg){fixedHeight=r.height};
            int step=Event.current.shift?10:1;
            UnityEngine.GUI.enabled=shown>min;
            if(UnityEngine.GUI.Button(minus,"−",seg))commit(Mathf.Max(min,value-step));
            UnityEngine.GUI.enabled=shown<max;
            if(UnityEngine.GUI.Button(plus,"+",seg))commit(Mathf.Min(max,value+step));
            UnityEngine.GUI.enabled=true;
            bool hot=dragging||Over(mid);
            Fill(mid,kField);Outline(mid,dragging?(Color)kAccent:hot?(Color)new Color32(100,100,100,255):(Color)kFieldLine);
            DrawLiteral(mid,shown.ToString(),sCenter,dragging?(Color)kBright:value==0?(Color)kDim:(Color)kBright);
            Tip(mid,"좌우로 끌어 값을 바꿉니다. Shift를 누르고 있으면 10씩 바뀝니다.");
            var e=Event.current;
            if(e.type==EventType.MouseDown&&e.button==0&&Over(mid)) {
                traitsDragKey=id;traitsDragFrom=traitsDragValue=value;traitsDragMin=min;traitsDragMax=max;traitsDragCommit=commit;
                traitsDragX=GUIUtility.GUIToScreenPoint(e.mousePosition).x;
                traitsDragControl=GUIUtility.GetControlID(FocusType.Passive);
                GUIUtility.hotControl=traitsDragControl;GUIUtility.keyboardControl=0;
                e.Use();
            }
        }
        // Runs before anything else in the window, so the drag keeps working when the pointer leaves the row.
        void TraitsDragInput() {
            if(traitsDragKey==null)return;
            var e=Event.current;
            if(e.rawType==EventType.MouseDrag) {
                float dx=GUIUtility.GUIToScreenPoint(e.mousePosition).x-traitsDragX;
                int per=e.shift?10:1;
                traitsDragValue=Mathf.Clamp(traitsDragFrom+Mathf.RoundToInt(dx/S(6))*per,traitsDragMin,traitsDragMax);
                if(e.type==EventType.MouseDrag)e.Use();
            } else if(e.rawType==EventType.MouseUp) {
                var commit=traitsDragCommit;int v=traitsDragValue,from=traitsDragFrom;
                traitsDragKey=null;traitsDragCommit=null;
                if(GUIUtility.hotControl==traitsDragControl)GUIUtility.hotControl=0;
                if(e.type==EventType.MouseUp)e.Use();
                if(v!=from)commit?.Invoke(v);
            }
        }
    }
}
