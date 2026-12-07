using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using UnityEngine;

namespace HamElinKit {
    // Purpose-built windows for two small world pages: "Factions and guilds" (world.faction) shows every
    // faction in one table with relation and guild contribution controls for the selected row, and
    // "Faith" (world.faith) shows one card per god with the player's faith in a header. Every change goes
    // through the pages' registered commands; the game state is read directly only for display.
    public sealed partial class Lab {
        partial void RegisterFactionWindow() {
            Window(WFaction,560,400,DrawFactionWindow);
            Window(WFaith,620,490,DrawFactionFaithWindow);
        }

        // ── shared ──
        static readonly Regex factionTags=new Regex("<[^>]*>",RegexOptions.Compiled);
        static string FactionPlain(string text)=>string.IsNullOrEmpty(text)?"":factionTags.Replace(text,"").Trim();
        static string FactionFmt(string format,params object[] args)=>string.Format(KitText.Display(format),args);
        static readonly Color32 factionFriend=new Color32(74,148,86,255),factionEnemy=new Color32(176,66,60,255),factionNeutral=new Color32(112,112,112,255);
        GUIStyle factionStepStyle,factionStepBase,factionCellStyle,factionCellCenter,factionCellRight;
        void FactionStyles() {
            if(ReferenceEquals(factionStepBase,sButton)&&factionStepStyle!=null)return;
            factionStepBase=sButton;
            factionStepStyle=new GUIStyle(sButton){padding=Pad(1,1,2,3),margin=new RectOffset(0,0,0,0)};
            factionCellStyle=new GUIStyle(sSmall){alignment=TextAnchor.MiddleLeft};
            factionCellCenter=new GUIStyle(sSmall){alignment=TextAnchor.MiddleCenter,padding=new RectOffset(0,0,0,0)};
            factionCellCenter.normal.textColor=Color.white;
            factionCellRight=new GUIStyle(sSmall){alignment=TextAnchor.MiddleRight};
        }
        // A compact button whose label is a number or a translated word. Disabled buttons keep their tooltip.
        bool FactionStep(Rect r,string label,string tip,bool enabled=true) {
            var old=UnityEngine.GUI.enabled;UnityEngine.GUI.enabled=old&&enabled;
            bool hit=UnityEngine.GUI.Button(r,KitText.Display(label),factionStepStyle);
            UnityEngine.GUI.enabled=old;Tip(r,tip);
            return hit&&enabled;
        }
        // The result line of this window's own commands, or a hint while there is none.
        void FactionFooter(Rect r,string[] labels,string hint) {
            Fill(r,new Color32(46,46,46,255));Fill(new Rect(r.x,r.y,r.width,1),kLine);
            bool ours=labels.Any(l=>status.StartsWith(l,StringComparison.Ordinal)||status.StartsWith("실패 · "+l,StringComparison.Ordinal));
            string text=ours?status:hint;
            Color tint=!ours?(Color)kDim:statusKind==2?(Color)kBad:(Color)kText;
            var t=new Rect(r.x+S(6),r.y,r.width-S(12),r.height);
            Text(t,Fit(text,sSmall,t.width),sSmall,tint);
            Tip(r,ours?KitText.Display(status):null);
        }

        // ── factions ──
        sealed class FactionRow {
            internal string Id,Name,Type,Relation,Title,Hostility,Tip;
            internal bool Guild,Member,Owner;
            internal int Affinity,Rank,MaxRank,Exp,Next;
            internal Thumb Pic;
        }
        readonly List<FactionRow> factionRows=new List<FactionRow>();
        readonly Dictionary<string,Thumb> factionPics=new Dictionary<string,Thumb>();
        object factionGame;
        float factionAt=-10f;
        bool factionDirty;
        string factionSel,factionLang,factionSeenStatus,factionFaithSeenStatus;
        int factionRange=300,factionGuilds,factionPend;
        bool factionDragging;
        Vector2 factionScroll;
        static readonly string[] factionCommands={"세력 우호도 증감","길드 기여도 추가"};

        void FactionRefresh() {
            bool changed=!ReferenceEquals(factionGame,EClass.game)||factionLang!=Lang.langCode;
            if(Event.current.type!=EventType.Layout&&!(changed&&factionRows.Count==0))return;
            // Any command result (this window, the Inspector forms or a scenario) can change what is shown.
            bool ran=!ReferenceEquals(factionSeenStatus,status);
            if(!changed&&!ran&&!factionDirty&&Time.realtimeSinceStartup-factionAt<0.5f)return;
            if(changed)factionPics.Clear();
            factionGame=EClass.game;factionLang=Lang.langCode;factionAt=Time.realtimeSinceStartup;factionDirty=false;factionSeenStatus=status;
            factionRows.Clear();
            int widest=0;factionGuilds=0;
            foreach(var f in EClass.game.factions.dictAll.Values) {
                if(f==null)continue;
                var rel=f.relation;
                var row=new FactionRow{Id=f.id,Name=f.Name,Guild=f is Guild,Member=rel.type==FactionRelation.RelationType.Member,
                    Owner=rel.type==FactionRelation.RelationType.Owner,Affinity=rel.affinity,Rank=rel.rank,MaxRank=rel.MaxRank,Exp=rel.exp,Next=rel.ExpToNext};
                try { row.Type=f.TextType; } catch(Exception) { row.Type=""; }
                try { row.Relation=rel.GetTextRelation(); } catch(Exception) { row.Relation=rel.type.ToString(); }
                try { row.Title=row.Member?rel.TextTitle:""; } catch(Exception) { row.Title=""; }
                // Same thresholds as the game's own hostility label.
                row.Hostility=(rel.IsMember()||rel.affinity>100?"reFriend":rel.affinity< -100?"reEnemy":"reNeutral").lang();
                string detail="";
                try { detail=FactionPlain(f.source.GetDetail()); } catch(Exception) { }
                row.Tip=row.Name+"  ["+row.Id+"]\n"+row.Type+" · "+row.Relation+" · "+row.Hostility+(detail.Length>0?"\n\n"+detail:"");
                if(!factionPics.TryGetValue(f.id,out row.Pic)) {
                    Sprite s=null;
                    try { s=f.GetSprite(); } catch(Exception) { }
                    row.Pic=s&&s.texture?new Thumb{Sprite=s,Tint=Color.white}:Icon(row.Owner?IcHome:row.Guild?IcShield:IcFlag,row.Owner?(Color)kAccent:(Color)new Color32(170,196,222,255));
                    factionPics[f.id]=row.Pic;
                }
                if(row.Guild&&row.Member)factionGuilds++;
                // The player's own faction sits far above the others; it would flatten every other bar.
                if(!row.Owner)widest=Mathf.Max(widest,Mathf.Abs(row.Affinity));
                factionRows.Add(row);
            }
            factionRows.Sort((a,b)=>{
                int ka=a.Owner?0:a.Guild?1:2,kb=b.Owner?0:b.Guild?1:2;
                return ka!=kb?ka.CompareTo(kb):string.Compare(a.Name,b.Name,StringComparison.CurrentCulture);
            });
            factionRange=Mathf.Clamp(Mathf.CeilToInt(widest/100f)*100,300,5000);
            if(factionSel==null||factionRows.All(r=>r.Id!=factionSel))
                factionSel=(factionRows.FirstOrDefault(r=>r.Guild&&r.Member)??factionRows.FirstOrDefault(r=>!r.Owner)??factionRows.FirstOrDefault())?.Id;
        }

        static Color FactionTone(int affinity,bool member)=>member||affinity>100?(Color)factionFriend:affinity< -100?(Color)factionEnemy:(Color)factionNeutral;

        // Relation bar centred on zero, with ticks at the game's hostility thresholds. The number is drawn beside it.
        void FactionBar(Rect r,int value,int range,bool member) {
            Fill(r,new Color32(26,26,26,255));
            float X(int v)=>Mathf.Round(r.x+1+(r.width-2)*Mathf.InverseLerp(-range,range,v));
            float zx=X(0),vx=X(Mathf.Clamp(value,-range,range));
            Fill(new Rect(Mathf.Min(zx,vx),r.y+1,Mathf.Max(1,Mathf.Abs(vx-zx)),r.height-2),FactionTone(value,member));
            foreach(int t in new[]{-100,100,200})Fill(new Rect(X(t),r.y+1,1,r.height-2),new Color(1,1,1,0.18f));
            Fill(new Rect(zx,r.y,1,r.height),new Color(1,1,1,0.55f));
        }
        static string FactionSigned(int v)=>v>0?"+"+v.ToString("#,0"):v.ToString("#,0");

        struct FactionCols { public float Pic,Name,Type,Bar,Member,Contrib; public bool ShowType,ShowMember,ShowContrib; }
        FactionCols FactionLayout(float w) {
            var c=new FactionCols{Pic=S(24),ShowType=w>=S(500),ShowMember=w>=S(390),ShowContrib=w>=S(450)};
            c.Type=c.ShowType?S(58):0;c.Member=c.ShowMember?S(110):0;c.Contrib=c.ShowContrib?S(90):0;
            c.Bar=w>=S(470)?S(150):S(116);
            c.Name=Mathf.Max(S(60),w-c.Pic-c.Type-c.Bar-c.Member-c.Contrib-S(10));
            return c;
        }

        void DrawFactionWindow(Rect body) {
            FactionStyles();FactionRefresh();
            var head=new Rect(body.x,body.y,body.width,S(24));
            Fill(head,new Color32(52,52,52,255));Fill(new Rect(head.x,head.yMax-1,head.width,1),kLine);
            Glyph(new Rect(head.x+S(4),head.y,S(18),head.height),IcFlag,new Color32(170,196,222,255));
            var ht=new Rect(head.x+S(hasIcons?24:6),head.y,head.width-S(hasIcons?30:12),head.height);
            DrawLiteral(ht,FitLiteral(FactionFmt("세력 {0}개 · 가입한 길드 {1}개",factionRows.Count,factionGuilds),sBold,ht.width),sBold,kBright);
            var foot=new Rect(body.x,body.yMax-S(20),body.width,S(20));
            FactionFooter(foot,factionCommands,"행을 선택하고 아래에서 우호도와 기여도를 바꿉니다.");
            if(factionRows.Count==0) {
                Text(new Rect(body.x+S(10),head.yMax+S(10),body.width-S(20),RH),Fit("등록된 세력이 없습니다.",sLabel,body.width-S(20)),sLabel,kDim);
                return;
            }
            float detailH=S(4)+RH*3+S(10);
            var detail=new Rect(body.x,foot.y-detailH,body.width,detailH);
            var table=new Rect(body.x,head.yMax,body.width,detail.y-head.yMax);
            FactionTable(table);
            FactionDetail(detail);
        }

        void FactionTable(Rect area) {
            if(area.height<S(30))return;
            float bar=skin.verticalScrollbar.fixedWidth,rowH=RH+S(2);
            var cap=new Rect(area.x,area.y,area.width,S(18));
            Fill(cap,new Color32(46,46,46,255));
            var list=new Rect(area.x,cap.yMax,area.width,area.height-cap.height);
            bool scrolls=factionRows.Count*rowH>list.height;
            var cols=FactionLayout(area.width-(scrolls?bar:0));
            float x=cap.x+cols.Pic;
            void Head(float w,string label){if(w<=0)return;var r=new Rect(x,cap.y,w,cap.height);Text(r,Fit(label,factionCellStyle,w),factionCellStyle,kDim);x+=w;}
            Head(cols.Name,"이름");Head(cols.Type,"종류");Head(cols.Bar,"우호도");Head(cols.Member,"소속·등급");Head(cols.Contrib,"길드 기여도");
            Fill(new Rect(cap.x,cap.yMax-1,cap.width,1),kLine);
            factionScroll=VirtualList(list,factionScroll,factionRows.Count,rowH,(i,r)=>FactionRowDraw(factionRows[i],r,cols,i));
        }

        void FactionRowDraw(FactionRow row,Rect r,FactionCols cols,int index) {
            bool selected=row.Id==factionSel;
            if(selected)Fill(r,kSel);else if(Over(r))Fill(r,kHover);else if(index%2==1)Fill(r,new Color32(60,60,60,255));
            DrawThumb(new Rect(r.x+S(3),r.y+S(1),cols.Pic-S(6),r.height-S(2)),row.Pic);
            float x=r.x+cols.Pic;
            DrawName(new Rect(x,r.y,cols.Name,r.height),row.Name,sLabel,selected?Color.white:(Color)kBright);x+=cols.Name;
            if(cols.ShowType){DrawName(new Rect(x,r.y,cols.Type,r.height),row.Type,factionCellStyle,selected?(Color)kText:(Color)kDim);x+=cols.Type;}
            float numW=S(48);
            FactionBar(new Rect(x+S(2),r.y+S(5),cols.Bar-numW-S(4),r.height-S(10)),row.Affinity,factionRange,row.Member||row.Owner);
            DrawLiteral(new Rect(x+cols.Bar-numW-S(2),r.y,numW,r.height),FitLiteral(FactionSigned(row.Affinity),factionCellRight,numW),factionCellRight,selected?Color.white:(Color)kText);
            var barCell=new Rect(x,r.y,cols.Bar,r.height);
            x+=cols.Bar;
            if(cols.ShowMember) {
                var m=new Rect(x+S(2),r.y,cols.Member-S(4),r.height);
                if(row.Guild&&row.Member) {
                    string rank=row.Rank+"/"+row.MaxRank;float rw=S(30);
                    DrawName(new Rect(m.x,m.y,m.width-rw,m.height),row.Title,sLabel,kGood);
                    DrawLiteral(new Rect(m.xMax-rw,m.y,rw,m.height),rank,factionCellRight,kDim);
                } else DrawName(m,row.Relation,factionCellStyle,row.Owner?(Color)kAccent:row.Member?(Color)kGood:(Color)kDim);
                x+=cols.Member;
            }
            if(cols.ShowContrib) {
                var c=new Rect(x+S(2),r.y+S(4),cols.Contrib-S(8),r.height-S(8));
                if(row.Guild&&row.Member) {
                    float t=row.Next<=0?0:Mathf.Clamp01(row.Exp/(float)row.Next);
                    Fill(c,new Color32(26,26,26,255));Fill(new Rect(c.x+1,c.y+1,Mathf.Round((c.width-2)*t),c.height-2),new Color32(150,128,48,255));
                    string v=row.Exp.ToString("#,0")+"/"+row.Next.ToString("#,0");
                    DrawLiteral(c,FitLiteral(v,factionCellCenter,c.width),factionCellCenter,Color.white);
                } else DrawLiteral(c,"—",factionCellCenter,kDim);
            }
            Tip(r,row.Tip);
            Tip(barCell,row.Hostility+"  "+FactionSigned(row.Affinity));
            if(Pressed(r))factionSel=row.Id;
        }

        void FactionDetail(Rect d) {
            Fill(d,new Color32(48,48,48,255));Fill(new Rect(d.x,d.y,d.width,1),kLine);
            var row=factionRows.FirstOrDefault(r=>r.Id==factionSel);
            if(row==null) {
                Text(new Rect(d.x+S(8),d.y+S(6),d.width-S(16),RH),Fit("세력을 선택하세요.",sLabel,d.width-S(16)),sLabel,kDim);
                return;
            }
            float y=d.y+S(4),lw=Mathf.Clamp(Mathf.Max(TextWidth("우호도",sDim),TextWidth("길드 기여도",sDim))+S(6),S(56),Mathf.Max(S(56),d.width*0.26f));
            // Line 1: picture, name, type and relation.
            var l1=new Rect(d.x+S(6),y,d.width-S(12),RH);
            DrawThumb(new Rect(l1.x,l1.y,S(20),RH),row.Pic);
            float nw=Mathf.Min(sBold.CalcSize(new GUIContent(row.Name)).x+S(4),l1.width*0.55f);
            DrawName(new Rect(l1.x+S(24),l1.y,nw,RH),row.Name,sBold,kBright);
            string meta=row.Type+" · "+row.Relation+(row.Guild&&row.Member?" · "+row.Title+" "+row.Rank+"/"+row.MaxRank:"")+" · "+row.Hostility;
            var mr=new Rect(l1.x+S(28)+nw,l1.y,l1.xMax-l1.x-S(28)-nw,RH);
            DrawName(mr,meta,sDim,kDim);
            y+=RH+S(3);
            // Line 2: relation, draggable bar and steppers.
            var l2=new Rect(d.x+S(6),y,d.width-S(12),RH);
            Text(new Rect(l2.x,l2.y,lw,RH),Fit("우호도",sDim,lw),sDim);
            float sw=S(38),gap=S(2);int[] steps=l2.width>=S(420)?new[]{-100,-10,10,100}:new[]{-10,10};
            float bx=l2.x+lw,bw=l2.xMax-bx-steps.Length*(sw+gap)-S(4);
            FactionAffinityBar(new Rect(bx,l2.y+S(2),bw,RH-S(4)),row);
            float sx=l2.xMax-steps.Length*(sw+gap)+gap;
            foreach(int n in steps) {
                if(FactionStep(new Rect(sx,l2.y,sw,RH),FactionSigned(n),FactionFmt("우호도 증감 {0}",FactionSigned(n)))){Do("world.faction.affinity",row.Id,n.ToString());factionDirty=true;}
                sx+=sw+gap;
            }
            y+=RH+S(3);
            // Line 3: guild contribution, only for a guild the player has joined.
            var l3=new Rect(d.x+S(6),y,d.width-S(12),RH);
            Text(new Rect(l3.x,l3.y,lw,RH),Fit("길드 기여도",sDim,lw),sDim);
            bool can=row.Guild&&row.Member;
            int[] adds=l3.width>=S(420)?new[]{10,100,1000}:new[]{10,100};
            float cx=l3.x+lw,cw=l3.xMax-cx-adds.Length*(sw+gap)-S(4);
            var cb=new Rect(cx,l3.y+S(2),cw,RH-S(4));
            if(can) {
                float t=row.Next<=0?0:Mathf.Clamp01(row.Exp/(float)row.Next);
                Fill(cb,new Color32(26,26,26,255));Fill(new Rect(cb.x+1,cb.y+1,Mathf.Round((cb.width-2)*t),cb.height-2),new Color32(150,128,48,255));
                string v=row.Exp.ToString("#,0")+" / "+row.Next.ToString("#,0")+"  ·  "+FactionFmt("등급 {0} / {1}",row.Rank,row.MaxRank);
                DrawLiteral(cb,FitLiteral(v,factionCellCenter,cb.width),factionCellCenter,Color.white);
                Tip(cb,"기여도가 다음 등급 기준에 닿으면 길드 마스터와 대화해 승급할 수 있습니다.");
            } else {
                string why=row.Guild?"가입한 길드만 기여도를 쌓을 수 있습니다.":"길드가 아닌 세력에는 기여도가 없습니다.";
                Text(new Rect(cb.x,l3.y,cb.width,RH),Fit(why,sSmall,cb.width),sSmall,kDim);
            }
            float ax=l3.xMax-adds.Length*(sw+gap)+gap;
            foreach(int n in adds) {
                string tip=can?FactionFmt("길드 기여도 {0} 추가",n.ToString("#,0")):"가입한 길드를 선택하세요.";
                if(FactionStep(new Rect(ax,l3.y,sw,RH),"+"+n,tip,can)){Do("world.faction.contribution",row.Id,n.ToString());factionDirty=true;}
                ax+=sw+gap;
            }
        }

        // Drag to choose a relation value; releasing commits the difference once through the command.
        void FactionAffinityBar(Rect r,FactionRow row) {
            int id=GUIUtility.GetControlID(FocusType.Passive);var e=Event.current;
            int range=row.Owner?Mathf.Max(factionRange,Mathf.CeilToInt(Mathf.Abs(row.Affinity)/100f)*100):factionRange;
            var hit=new Rect(r.x,r.y,r.width-S(60),r.height);
            int At(float mx)=>Mathf.RoundToInt(Mathf.Lerp(-range,range,Mathf.InverseLerp(hit.x+1,hit.xMax-1,mx))/10f)*10;
            switch(e.GetTypeForControl(id)) {
                case EventType.MouseDown:
                    if(e.button==0&&Over(hit)){GUIUtility.hotControl=id;factionDragging=true;factionPend=At(e.mousePosition.x);e.Use();}
                    break;
                case EventType.MouseDrag:
                    if(GUIUtility.hotControl==id){factionPend=At(e.mousePosition.x);e.Use();}
                    break;
                case EventType.MouseUp:
                    if(GUIUtility.hotControl==id) {
                        GUIUtility.hotControl=0;e.Use();factionDragging=false;
                        int delta=Mathf.Clamp(factionPend-row.Affinity,-10000,10000);
                        if(delta!=0){Do("world.faction.affinity",row.Id,delta.ToString());factionDirty=true;}
                    }
                    break;
            }
            bool live=factionDragging&&GUIUtility.hotControl==id;
            int shown=live?factionPend:row.Affinity;
            float numW=S(56);
            var bar=new Rect(r.x,r.y+S(2),r.width-numW-S(4),r.height-S(4));
            FactionBar(bar,shown,range,row.Member||row.Owner);
            string num=live?FactionSigned(shown)+" ("+FactionSigned(shown-row.Affinity)+")":FactionSigned(shown);
            DrawLiteral(new Rect(r.xMax-numW,r.y,numW,r.height),FitLiteral(num,factionCellRight,numW),factionCellRight,live?(Color)kAccent:(Color)kBright);
            Tip(r,"끌어서 우호도를 정하고 놓으면 적용합니다. −100 이하는 적대, 100을 넘으면 우호입니다.");
        }

        // ── faith ──
        sealed class FactionGod {
            internal string Id,Name,Domain,Mood,Tip;
            internal int MoodValue,Relation;
            internal bool CanJoin,Current,Eyth;
            internal Thumb Pic;
        }
        readonly List<FactionGod> factionGods=new List<FactionGod>();
        readonly Dictionary<string,Thumb> factionGodPics=new Dictionary<string,Thumb>();
        object factionFaithGame;
        float factionFaithAt=-10f;
        bool factionFaithDirty;
        string factionFaithLang;
        Vector2 factionFaithScroll;
        // Player summary.
        FactionGod factionMine;
        string factionFaithStats,factionGiftText,factionGiftTip;
        bool factionPrayed,factionGiftReady;
        static readonly string[] factionFaithCommands={"플레이어 개종","기도하기"};

        void FactionFaithRefresh() {
            bool changed=!ReferenceEquals(factionFaithGame,EClass.game)||factionFaithLang!=Lang.langCode;
            if(Event.current.type!=EventType.Layout&&!(changed&&factionGods.Count==0))return;
            bool ran=!ReferenceEquals(factionFaithSeenStatus,status);
            if(!changed&&!ran&&!factionFaithDirty&&Time.realtimeSinceStartup-factionFaithAt<0.5f)return;
            if(changed)factionGodPics.Clear();
            factionFaithGame=EClass.game;factionFaithLang=Lang.langCode;factionFaithAt=Time.realtimeSinceStartup;factionFaithDirty=false;factionFaithSeenStatus=status;
            factionGods.Clear();factionMine=null;
            var pc=EClass.pc;var faith=pc.faith;
            foreach(var r in EClass.game.religions.list) {
                if(r==null)continue;
                var g=new FactionGod{Id=r.id,Name=r.Name,MoodValue=r.mood,Relation=r.relation,Current=r==faith,Eyth=r.IsEyth};
                try { g.CanJoin=r.CanJoin; } catch(Exception) { g.CanJoin=false; }
                try { g.Domain=r.NameDomain; } catch(Exception) { g.Domain=""; }
                try { g.Mood=FactionPlain(r.TextMood); } catch(Exception) { g.Mood=""; }
                string kind="",gender="",detail="",benefit="";
                // A missing game string comes back as its key; leave it out.
                try { kind=r.TextType; if(kind.StartsWith("sub_",StringComparison.Ordinal))kind=""; } catch(Exception) { }
                try { gender=FactionPlain(r.TextGodGender); } catch(Exception) { }
                try { detail=FactionPlain(r.source.GetDetail()); } catch(Exception) { }
                try { benefit=FactionPlain(r.GetTextBenefit()); } catch(Exception) { }
                g.Tip=g.Name+"  ["+g.Id+"]\n"+string.Join(" · ",new[]{g.Domain,kind,gender}.Where(s=>!string.IsNullOrEmpty(s)))+
                    (detail.Length>0?"\n\n"+detail:"")+(benefit.Length>0?"\n\n"+benefit:"");
                if(!factionGodPics.TryGetValue(r.id,out g.Pic)) {
                    Sprite s=null;
                    try { s=r.GetSprite(); } catch(Exception) { }
                    g.Pic=s&&s.texture?new Thumb{Sprite=s,Tint=Color.white}:Icon(IcSun,kWarn);
                    factionGodPics[r.id]=g.Pic;
                }
                if(g.Current)factionMine=g;
                factionGods.Add(g);
            }
            if(factionMine==null&&faith!=null)
                factionMine=new FactionGod{Id=faith.id,Name=faith.Name,Current=true,Eyth=faith.IsEyth,Pic=Icon(IcSun,kWarn),Domain="",Mood=""};
            string Elem(int id){try{return EClass.sources.elements.map[id].GetName();}catch(Exception){return id.ToString();}}
            int piety=pc.Evalue(85);
            factionFaithStats=Elem(306)+" "+pc.Evalue(306)+"  ·  "+Elem(85)+" "+piety+"  ·  "+FactionFmt("신앙 기간 {0}일",pc.c_daysWithGod);
            factionPrayed=EClass.player.prayed;
            factionGiftReady=false;factionGiftTip=null;
            if(faith==null||faith.IsEyth||faith.source.rewards==null||faith.source.rewards.Length==0)factionGiftText=KitText.Display("받을 선물이 없는 신입니다.");
            else {
                int total=faith.source.rewards.Length;
                string got=FactionFmt("선물 {0}/{1}",Mathf.Min(faith.giftRank,total),total);
                if(faith.giftRank>=total)factionGiftText=got+"  ·  "+KitText.Display("모든 선물을 받았습니다.");
                else if(faith.GetGiftRank(pc)!=-1){factionGiftReady=true;factionGiftText=got+"  ·  "+KitText.Display("기도하면 선물을 받습니다.");}
                else factionGiftText=got+"  ·  "+FactionFmt("다음 선물 · {0} {1} 필요",Elem(85),faith.giftRank==0?15:30);
                factionGiftTip=FactionFmt("{0}이(가) 15 이상이면 첫 선물, 30 이상이면 두 번째 선물을 기도로 받습니다.",Elem(85));
            }
        }

        void DrawFactionFaithWindow(Rect body) {
            FactionStyles();FactionFaithRefresh();
            var foot=new Rect(body.x,body.yMax-S(20),body.width,S(20));
            FactionFooter(foot,factionFaithCommands,"카드의 개종 버튼으로 신을 바꾸고, 위의 기도 버튼으로 기도합니다.");
            var head=new Rect(body.x,body.y,body.width,S(62));
            FactionFaithHeader(head);
            var grid=new Rect(body.x,head.yMax,body.width,foot.y-head.yMax);
            if(factionGods.Count==0){Text(new Rect(grid.x+S(10),grid.y+S(10),grid.width-S(20),RH),Fit("신의 목록이 비어 있습니다.",sLabel,grid.width-S(20)),sLabel,kDim);return;}
            FactionFaithGrid(grid);
        }

        void FactionFaithHeader(Rect h) {
            Fill(h,new Color32(48,48,48,255));Fill(new Rect(h.x,h.yMax-1,h.width,1),kLine);
            var mine=factionMine;
            var pic=new Rect(h.x+S(6),h.y+S(5),S(52),S(52));
            Fill(pic,new Color32(36,36,36,255));Outline(pic,new Color32(30,30,30,255));
            if(mine!=null)DrawThumb(new Rect(pic.x+S(2),pic.y+S(2),pic.width-S(4),pic.height-S(4)),mine.Pic);
            float tx=pic.xMax+S(8),bw=S(92);
            var pray=new Rect(h.xMax-bw-S(6),h.y+S(6),bw,RH);
            string prayTip=factionPrayed?"오늘 이미 기도했습니다. 다시 기도해도 신이 응답하지 않을 수 있습니다.":"게임의 기도 처리를 실행합니다. 응답과 보상은 현재 신앙 상태에 따릅니다.";
            if(IconTextButton(pray,IcHeart,"기도",prayTip,factionGiftReady?sPrimary:sButton)){Do("world.faith.pray");factionFaithDirty=true;}
            // The prayed state sits under the button.
            var chip=new Rect(pray.x,pray.yMax+S(4),pray.width,S(16));
            Fill(chip,factionPrayed?new Color32(70,62,40,255):new Color32(44,70,50,255));
            Text(chip,Fit(factionPrayed?"오늘 기도함":"기도할 수 있음",factionCellCenter,chip.width),factionCellCenter,factionPrayed?(Color)kWarn:(Color)kGood);
            float tw=pray.x-tx-S(8);
            var l1=new Rect(tx,h.y+S(4),tw,RH);
            string name=mine?.Name??"";
            float nw=Mathf.Min(sTitle.CalcSize(new GUIContent(name)).x+S(4),tw);
            DrawName(new Rect(l1.x,l1.y,nw,RH),name,sTitle,kBright);
            if(mine!=null&&!string.IsNullOrEmpty(mine.Domain)&&tw-nw>S(30))DrawName(new Rect(l1.x+nw+S(6),l1.y,tw-nw-S(6),RH),mine.Domain,sDim,kDim);
            var l2=new Rect(tx,h.y+S(22),tw,RH);
            DrawLiteral(l2,FitLiteral(factionFaithStats??"",sSmall,tw),sSmall,kText);
            Tip(l2,factionFaithStats);
            var l3=new Rect(tx,h.y+S(40),tw,RH);
            DrawLiteral(l3,FitLiteral(factionGiftText??"",sSmall,tw),sSmall,factionGiftReady?(Color)kGood:(Color)kDim);
            Tip(l3,factionGiftTip==null?factionGiftText:factionGiftText+"\n"+factionGiftTip);
            if(mine!=null)Tip(new Rect(pic.x,pic.y,pic.width,pic.height),mine.Tip);
        }

        void FactionFaithGrid(Rect area) {
            float bar=skin.verticalScrollbar.fixedWidth,gap=S(6),cardH=S(66),minW=S(184);
            float inner=area.width-gap*2;
            int cols=Mathf.Max(1,Mathf.FloorToInt((inner+gap)/(minW+gap)));
            int rows=Mathf.CeilToInt(factionGods.Count/(float)cols);
            float total=gap+rows*(cardH+gap);
            bool scrolls=total>area.height;
            if(scrolls){inner-=bar;cols=Mathf.Max(1,Mathf.FloorToInt((inner+gap)/(minW+gap)));rows=Mathf.CeilToInt(factionGods.Count/(float)cols);total=gap+rows*(cardH+gap);}
            float cw=Mathf.Floor((inner-(cols-1)*gap)/cols);
            var view=new Rect(0,0,area.width-(scrolls?bar:0),Mathf.Max(total,1));
            factionFaithScroll=UnityEngine.GUI.BeginScrollView(area,factionFaithScroll,view,false,false);
            for(int i=0;i<factionGods.Count;i++) {
                var r=new Rect(gap+(i%cols)*(cw+gap),gap+(i/cols)*(cardH+gap),cw,cardH);
                if(r.yMax<factionFaithScroll.y||r.y>factionFaithScroll.y+area.height)continue;
                FactionGodCard(factionGods[i],r);
            }
            UnityEngine.GUI.EndScrollView();
        }

        void FactionGodCard(FactionGod g,Rect r) {
            bool hover=Over(r);
            Fill(r,g.Current?new Color32(40,66,92,255):hover?new Color32(62,62,62,255):new Color32(52,52,52,255));
            Outline(r,g.Current?(Color)kAccent:(Color)new Color32(34,34,34,255),g.Current?S(2):1);
            var pic=new Rect(r.x+S(6),r.y+S(9),S(48),S(48));
            DrawThumb(pic,g.Pic);
            float tx=pic.xMax+S(6),tw=r.xMax-tx-S(6);
            DrawName(new Rect(tx,r.y+S(4),tw,RH),g.Name,sBold,kBright);
            DrawName(new Rect(tx,r.y+S(22),tw,S(18)),g.Domain,sSmall,kDim);
            float bw=S(60);
            bool canConvert=!g.Current&&g.CanJoin;
            var btn=new Rect(r.xMax-bw-S(6),r.yMax-RH-S(5),bw,RH);
            float mw=tw-bw-S(4);
            Color moodTint=g.Eyth?(Color)kDim:g.MoodValue<=-45?(Color)kBad:g.MoodValue>=45?(Color)kGood:(Color)kText;
            DrawName(new Rect(tx,r.yMax-RH-S(5),mw,RH),g.Mood,sSmall,moodTint);
            Tip(r,g.Tip);
            if(g.Current) {
                // The current god shows a badge where the other cards have their button.
                Badge(new Rect(btn.x,btn.y+S(2),btn.width,btn.height-S(4)),Fit("현재 신앙",sBadge,btn.width),new Color32(58,114,176,255));
            } else {
                string tip=g.CanJoin?FactionFmt("{0}에게 개종합니다. 지금 신을 떠날 때의 벌과 신앙 변화가 적용될 수 있습니다.",g.Name):"이 신에게는 개종할 수 없습니다.";
                if(FactionStep(btn,"개종",tip,canConvert))FactionConfirmJoin(g);
            }
        }

        void FactionConfirmJoin(FactionGod g) {
            string id=g.Id;var game=EClass.game;
            OpenDialog("개종 확인",FactionFmt("{0}에게 개종합니다. 지금 신을 떠날 때의 벌과 신앙 변화가 적용될 수 있습니다.",g.Name),
                new MenuItem(IcSun,"개종",()=>{if(WorldReady&&ReferenceEquals(game,EClass.game)){Do("world.faith.join",id);factionFaithDirty=true;}}){Tint=kWarn},
                new MenuItem(null,"취소",null));
        }
    }
}
