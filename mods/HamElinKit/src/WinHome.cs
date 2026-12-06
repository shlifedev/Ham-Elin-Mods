using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using UnityEngine;

namespace HamElinKit {
    // Base management window for the page world.home, with the world.civic content behind its own tab.
    // The header names the base the party is in and has steppers for its experience and the three
    // stockpiles; the tabs show an overview, the residents, and the policies with the research plans.
    // The game state is read for display only: every change runs a registered command through Do(),
    // so the write gate and the result line stay in force.
    public sealed partial class Lab {
        sealed class HomeBaseRow { internal string Uid,Name,Info; internal bool Blocked; }
        sealed class HomeStock { internal string Type,Name; internal long Value,Max; internal Sprite Icon; }
        sealed class HomeMember { internal Chara Chara; internal string Name,Work; internal int Lv,Affinity,Role,State; }
        sealed class HomePolicy { internal string Id,Name,Detail; internal int Cost,Days; internal bool Active; internal Sprite Icon; }
        sealed class HomePlan { internal string Id,Name,Detail; internal int Cost,Rank,MaxRank; internal bool Done; }
        sealed class HomeFact { internal string Label,Value,Glyph; internal bool GameLabel,Bad; internal Sprite Icon; }

        const int HomeTabOverview=0,HomeTabMembers=1,HomeTabCivic=2;
        // Indexed by FactionMemberType and by HomeMember.State.
        static readonly string[] homeRoles={"주민","가축","노예","귀족","손님"};
        static readonly string[] homeStates={"","파티 동행","외출 중","사망함"};
        static readonly int[] homeSteps={10,100,1000,10000};
        static readonly string[] homeStepLabels={"10","100","1k","10k"};
        static readonly Color32 homeInk=new Color32(170,196,222,255),homePanel=new Color32(46,46,46,255),homeEdge=new Color32(34,34,34,255);
        static readonly Color32 homeBlue=new Color32(58,114,176,255),homeStripe=new Color32(255,255,255,7);

        readonly List<HomeBaseRow> homeBases=new List<HomeBaseRow>();
        readonly List<HomeStock> homeStocks=new List<HomeStock>();
        readonly List<HomeMember> homeMembers=new List<HomeMember>();
        readonly List<HomePolicy> homePolicies=new List<HomePolicy>();
        readonly List<HomePlan> homePlans=new List<HomePlan>();
        readonly List<HomeFact> homeFacts=new List<HomeFact>();
        readonly Dictionary<int,Sprite> homePolicyIcons=new Dictionary<int,Sprite>();
        Vector2 homeMemberScroll,homePolicyScroll,homePlanScroll,homeFactScroll,homeBaseScroll;
        Game homeGame;
        Zone homeZone;
        FactionBranch homeBranch;
        float homeAt,homeRankAt;
        int homeTab=HomeTabOverview,homeStep=1,homeSort=-1;
        bool homeSortDown,homeMaxed,homeShowStatus;
        string homeName,homeZoneName,homeInfo,homeRank,homeExpText,homeApText,homeSeenStatus;
        string[] homeTabs;
        int homeExp,homeNextExp,homeAp,homeMaxAp,homeActive,homeOpenPlans;
        long homeKnowledge;
        GUIStyle sHomeValue,sHomeWrap,sHomeTag,homeStyleBase;

        partial void RegisterHomeWindow() { Window(WHome,560,440,DrawHomeWindow); }

        void HomeStyles() {
            if(homeStyleBase==sSmall&&sHomeValue!=null)return;
            homeStyleBase=sSmall;
            sHomeValue=new GUIStyle(sBold){alignment=TextAnchor.MiddleRight};
            sHomeWrap=new GUIStyle(sDimWrap){clipping=TextClipping.Clip};
            sHomeTag=new GUIStyle(sSmall){alignment=TextAnchor.MiddleRight};
        }
        static string HomeF(string format,params object[] values)=>string.Format(CultureInfo.InvariantCulture,KitText.Display(format),values);
        static string HomeN(long value)=>value.ToString("N0",CultureInfo.InvariantCulture);
        static string HomeI(long value)=>value.ToString(CultureInfo.InvariantCulture);

        // Runs a registered command. A write can wait for the save gate, so the footer follows the
        // editor's status line instead of the value Do() returns.
        void HomeRun(string id,params string[] values) {
            homeShowStatus=true;
            Do(id,values);
            homeAt=0;
        }

        // ── snapshot ──
        void HomeRefresh() {
            float now=Time.realtimeSinceStartup;
            homeAt=now+0.5f;
            homeGame=EClass.game;homeZone=EClass._zone;
            homeBases.Clear();homeStocks.Clear();homeMembers.Clear();homePolicies.Clear();homePlans.Clear();homeFacts.Clear();
            var here=EClass._zone;
            homeZoneName=here.Name;
            homeBranch=here.IsPCFaction?here.branch:null;
            foreach(var spatial in EClass.game.spatials.map.Values) {
                var z=spatial as Zone;
                if(z==null||z==here||z.branch==null||!z.IsPCFaction)continue;
                homeBases.Add(new HomeBaseRow{Uid=HomeI(z.uid),Name=z.Name,
                    Info=HomeF("레벨 {0}",z.branch.lv)+"  ·  "+HomeF("주민 {0}",z.branch.members.Count),
                    Blocked=z.id=="somewhere"||z.IsClosed||z.IsInstance});
            }
            homeBases.Sort((a,b)=>string.CompareOrdinal(a.Name,b.Name));
            var br=homeBranch;
            if(br==null){homeTabs=null;return;}

            homeName=here.Name;
            homeExp=br.exp;homeNextExp=br.GetNextExp();homeMaxed=br.lv>=br.MaxLv;
            int residents=br.CountMembers(FactionMemberType.Default),room=br.MaxPopulation;
            // The ranking walks every zone of the world, so it is refreshed less often.
            if(homeRank==null||now>=homeRankAt) {
                homeRankAt=now+3f;homeRank="";
                try { homeRank=EClass.game.spatials.ranks.GetRankText(here)??""; } catch(Exception) { }
            }
            homeInfo=HomeF("레벨 {0}",br.lv)+(homeRank.Length>0?"  ·  "+HomeF("랭킹 {0}",homeRank):"")+"  ·  "+HomeF("주민 {0}",residents+"/"+room);
            homeExpText=homeMaxed?KitText.Display("최고 레벨"):HomeF("경험치 {0} / {1}",HomeN(homeExp),HomeN(homeNextExp));

            foreach(var r in br.resources.list) {
                if(!(r is HomeResource))continue;
                homeStocks.Add(new HomeStock{Type=r.type.ToString(),Name=r.Name,Value=r.value,Max=r.Max,Icon=r.Sprite});
            }
            homeKnowledge=br.resources.knowledge.value;

            foreach(var c in br.members) {
                if(c==null||c.isDestroyed)continue;
                var m=new HomeMember{Chara=c,Name=c.Name,Lv=c.LV,Affinity=c._affinity,Role=Mathf.Clamp((int)c.memberType,0,homeRoles.Length-1),
                    State=c.isDead?3:c.IsPCParty?1:c.ExistsOnMap?0:2,Work=""};
                // The stored work list is read as it is: asking the game for it would roll one for a resident who has none yet.
                if(c.memberType!=FactionMemberType.Livestock&&c._works!=null) {
                    var names=new List<string>();
                    foreach(int id in c._works)if(EClass.sources.hobbies.map.TryGetValue(id,out var work))names.Add(work.GetName());
                    m.Work=string.Join(", ",names);
                }
                homeMembers.Add(m);
            }
            HomeSortMembers();

            homeAp=br.policies.CurrentAP();homeMaxAp=br.MaxAP;homeActive=0;
            foreach(var p in br.policies.list) {
                try {
                    if(!homePolicyIcons.TryGetValue(p.id,out var icon))homePolicyIcons[p.id]=icon=p.Sprite;
                    homePolicies.Add(new HomePolicy{Id=HomeI(p.id),Name=p.Name,Detail=p.source.GetDetail(),Cost=p.Cost,Days=p.days,Active=p.active,Icon=icon});
                    if(p.active)homeActive++;
                } catch(Exception) { }
            }
            homeApText=HomeF("행정력 {0} / {1}",homeAp,homeMaxAp);

            foreach(var p in br.researches.plans)HomeAddPlan(p,false);
            homeOpenPlans=homePlans.Count;
            foreach(var p in br.researches.finished)HomeAddPlan(p,true);

            HomeFactRow("주민 수",residents+" / "+room,IcPeople,residents>room);
            int livestock=br.CountMembers(FactionMemberType.Livestock);
            if(livestock>0)HomeFactRow("가축",HomeN(livestock),IcCat);
            HomeFactRow("운영 효율",br.efficiency+"%",IcPulse,br.efficiency<100);
            if(br.happiness.list.Count>0)HomeFactRow("주민 행복도",br.happiness.residents.value+"%",IcSmile);
            HomeFactRow("행정력",homeAp+" / "+homeMaxAp,IcDoc,homeAp>homeMaxAp);
            HomeFactRow("연구 계획",HomeN(homeOpenPlans),IcBulb);
            if(br.faith!=null)homeFacts.Add(new HomeFact{Label=KitText.Display("거점의 신앙"),Value=br.faith.Name,Glyph=IcSun});
            HomeFactRow("이번 달 상점 매출",HomeN(br.statistics.shop),IcCart);
            HomeFactRow("이번 달 출하액",HomeN(br.statistics.ship),IcBox);
            HomeFactRow("이번 달 방문객",HomeN(br.statistics.visitor),IcPerson);
            foreach(var r in br.resources.list) {
                if(r is HomeResource)continue;
                homeFacts.Add(new HomeFact{Label=r.Name,GameLabel=true,Value=HomeN(r.value),Icon=r.Sprite,Glyph=IcChart});
            }

            homeTabs=new[]{KitText.Display("개요"),HomeF("주민 {0}",homeMembers.Count),KitText.Display("정책·연구")};
        }
        void HomeAddPlan(ResearchPlan p,bool done) {
            try {
                var row=p.source;
                homePlans.Add(new HomePlan{Id=p.id,Name=p.Name,Detail=row.GetDetail(),Cost=row.tech,Rank=p.rank,MaxRank=row.maxLv,Done=done});
            } catch(Exception) { }
        }
        void HomeFactRow(string label,string value,string glyph,bool bad=false) {
            homeFacts.Add(new HomeFact{Label=label,Value=value,Glyph=glyph,Bad=bad});
        }
        void HomeSortMembers() {
            if(homeSort<0)return;
            Comparison<HomeMember> order;
            switch(homeSort) {
                case 0: order=(a,b)=>string.Compare(a.Name,b.Name,StringComparison.CurrentCulture);break;
                case 1: order=(a,b)=>a.Role!=b.Role?a.Role-b.Role:a.State-b.State;break;
                case 2: order=(a,b)=>a.Lv.CompareTo(b.Lv);break;
                default: order=(a,b)=>a.Affinity.CompareTo(b.Affinity);break;
            }
            // Insertion sort keeps the game's order between equal rows; a base has at most a few dozen members.
            for(int i=1;i<homeMembers.Count;i++) {
                var m=homeMembers[i];int j=i-1;
                while(j>=0&&(homeSortDown?order(homeMembers[j],m)<0:order(homeMembers[j],m)>0)){homeMembers[j+1]=homeMembers[j];j--;}
                homeMembers[j+1]=m;
            }
        }

        // ── window ──
        void DrawHomeWindow(Rect body) {
            HomeStyles();
            bool moved=!ReferenceEquals(homeGame,EClass.game)||!ReferenceEquals(homeZone,EClass._zone);
            if(moved){homeShowStatus=false;homeRank=null;}
            // A deferred write finishes later: refresh as soon as the status line changes.
            if(!ReferenceEquals(homeSeenStatus,status)){homeSeenStatus=status;homeAt=0;}
            if(moved||(Event.current.type==EventType.Layout&&Time.realtimeSinceStartup>=homeAt))HomeRefresh();
            var area=new Rect(body.x+S(6),body.y+S(4),body.width-S(12),body.height-S(4));
            if(homeShowStatus&&!string.IsNullOrEmpty(status)) {
                var foot=new Rect(body.x,body.yMax-S(18),body.width,S(18));
                area.yMax=foot.y-S(2);
                HomeDrawStatus(foot);
            }
            if(homeBranch==null||homeTabs==null){HomeDrawAway(area);return;}
            float y=HomeDrawHeader(area);
            var tabs=new Rect(area.x,y,area.width,RH+S(2));
            homeTab=Mathf.Clamp(Segments(tabs,homeTab,homeTabs),0,homeTabs.Length-1);
            var content=new Rect(area.x,tabs.yMax+S(4),area.width,area.yMax-tabs.yMax-S(4));
            if(content.height<S(20))return;
            switch(homeTab) {
                case HomeTabMembers: HomeDrawMembers(content);break;
                case HomeTabCivic: HomeDrawCivic(content);break;
                default: HomeDrawFacts(content);break;
            }
        }
        void HomeDrawStatus(Rect r) {
            bool bad=statusKind==2;
            Fill(new Rect(r.x,r.y,r.width,1),kLine);
            Glyph(new Rect(r.x+S(4),r.y+1,S(16),r.height-1),bad?IcWarn:IcCheck,bad?(Color)kBad:(Color)kGood);
            float x=r.x+S(hasIcons?22:6),w=r.xMax-x-S(6);
            string line=KitText.Display(status).Replace("\r","").Replace("\n","  ");
            DrawLiteral(new Rect(x,r.y+1,w,r.height-1),FitLiteral(line,sSmall,w),sSmall,bad?(Color)kBad:(Color)kText);
            Tip(r,line);
        }
        void HomeIcon(Rect r,Sprite sprite,string glyph,Color tint) {
            if(sprite)DrawThumb(r,new Thumb{Sprite=sprite,Tint=Color.white});
            else Glyph(r,glyph,tint);
        }

        // Shown wherever the party is outside a base of its own: the reason, and a way to get there.
        void HomeDrawAway(Rect a) {
            float y=a.y+S(6),tx=a.x+S(hasIcons?38:0),tw=a.xMax-tx;
            Glyph(new Rect(a.x,y,S(32),S(34)),IcFlag,kDim,true);
            Text(new Rect(tx,y-S(1),tw,RH),Fit("지금 있는 곳은 플레이어 거점이 아닙니다.",sBold,tw),sBold);
            DrawName(new Rect(tx,y+S(17),tw,RH),HomeF("현재 위치: {0}",homeZoneName),sDim);
            y+=S(44);
            string hint=FitLines(homeBases.Count>0?"거점으로 이동하면 주민, 자원, 정책과 연구를 이 창에서 바로 관리할 수 있습니다.":
                "아직 소유한 거점이 없습니다. 땅을 얻어 거점을 세우면 주민, 자원, 정책과 연구를 이 창에서 관리할 수 있습니다.",sHomeWrap,a.width,3);
            float hh=Mathf.Ceil(sHomeWrap.CalcHeight(new GUIContent(hint),a.width));
            DrawLiteral(new Rect(a.x,y,a.width,hh+1),hint,sHomeWrap,kDim);
            y+=hh+S(8);
            if(homeBases.Count==0||a.yMax-y<S(44))return;
            Text(new Rect(a.x,y,a.width,RH),Fit("내 거점",sSection,a.width),sSection);
            y+=RH+S(1);
            var list=new Rect(a.x,y,a.width,Mathf.Min(a.yMax-y,homeBases.Count*S(26)+2));
            Fill(list,homePanel);Outline(list,homeEdge);
            list=new Rect(list.x+1,list.y+1,list.width-2,list.height-2);
            homeBaseScroll=VirtualList(list,homeBaseScroll,homeBases.Count,S(26),(i,r)=>{
                if(i>=homeBases.Count)return;
                var b=homeBases[i];
                if(Over(r))Fill(r,kHover);
                Glyph(new Rect(r.x+S(3),r.y,S(18),r.height),IcFlag,homeInk);
                float bw=Mathf.Min(S(64),r.width*0.3f);
                var go=new Rect(r.xMax-bw-S(4),Mathf.Round(r.center.y-RH*0.5f),bw,RH);
                float x=r.x+S(hasIcons?24:6),iw=Mathf.Min(S(150),(go.x-x)*0.45f);
                DrawName(new Rect(x,r.y,go.x-x-iw-S(6),r.height),b.Name,sLabel,kBright);
                DrawLiteral(new Rect(go.x-iw-S(6),r.y,iw,r.height),FitLiteral(b.Info,sRight,iw),sRight,kDim);
                UnityEngine.GUI.enabled=!b.Blocked&&!running;
                if(IconTextButton(go,IcRight,"가기",b.Blocked?"이 지역으로는 바로 이동할 수 없습니다.":"이 거점으로 이동합니다. 게임의 지역 전환 규칙이 적용됩니다."))HomeRun("world.zone.travel",b.Uid);
                UnityEngine.GUI.enabled=true;
            });
        }

        // Base name, level, ranking and residents; the experience bar; the three stockpiles with steppers.
        float HomeDrawHeader(Rect a) {
            float y=a.y;
            var line=new Rect(a.x,y,a.width,S(22));
            Glyph(new Rect(line.x,line.y,S(18),line.height),IcFlag,homeInk);
            float nx=line.x+S(hasIcons?21:0),swap=homeBases.Count>0?S(24):0;
            float infoWidth=Mathf.Min(sRight.CalcSize(new GUIContent(homeInfo)).x+S(2),Mathf.Max(0,line.xMax-nx-swap-S(96)));
            float nameRoom=line.xMax-nx-infoWidth-swap-S(6);
            float nameWidth=Mathf.Min(sTitle.CalcSize(new GUIContent(homeName)).x+S(2),nameRoom);
            DrawName(new Rect(nx,line.y,nameWidth,line.height),homeName,sTitle);
            Tip(new Rect(nx,line.y,nameWidth,line.height),homeName);
            if(swap>0) {
                var pick=new Rect(nx+nameWidth+S(2),line.y+S(1),S(22),RH);
                if(IconButton(pick,IcSwap,"⇄","다른 거점으로 이동")) {
                    var at=GUIUtility.GUIToScreenPoint(new Vector2(pick.x,pick.yMax));
                    OpenMenu(at,homeBases.Select(b=>{var uid=b.Uid;return new MenuItem(IcFlag,b.Name,()=>HomeRun("world.zone.travel",uid),b.Blocked||running,b.Info);}).ToArray());
                }
            }
            if(infoWidth>S(30))DrawLiteral(new Rect(line.xMax-infoWidth,line.y,infoWidth,line.height),FitLiteral(homeInfo,sRight,infoWidth),sRight,kText);
            Tip(new Rect(line.xMax-infoWidth,line.y,infoWidth,line.height),homeInfo);
            y=line.yMax+S(2);

            int step=homeSteps[homeStep];
            float segWidth=Mathf.Min(S(136),a.width*0.4f);
            var seg=new Rect(a.xMax-segWidth,y,segWidth,RH);
            homeStep=Mathf.Clamp(Segments(seg,homeStep,homeStepLabels),0,homeSteps.Length-1);
            Tip(seg,"+와 − 버튼을 한 번 누를 때 바뀌는 양입니다.");
            float left=seg.x-S(6);
            if(a.width>=S(450)) {
                float cw=Mathf.Min(TextWidth("증감 단위",sSmall)+S(2),S(110));
                Text(new Rect(left-cw,y,cw,RH),Fit("증감 단위",sHomeTag,cw),sHomeTag);
                left-=cw+S(6);
            }
            var plus=new Rect(left-S(22),y,S(22),RH);
            UnityEngine.GUI.enabled=!homeMaxed&&!running;
            Tip(plus,homeMaxed?KitText.Display("거점이 이미 최고 레벨입니다."):HomeF("거점 경험치를 {0} 더합니다. 가득 차면 레벨이 오릅니다.",HomeN(step)));
            if(UnityEngine.GUI.Button(plus,"+",sSeg))HomeRun("world.home.exp",HomeI(step));
            UnityEngine.GUI.enabled=true;
            var bar=new Rect(a.x,y+S(2),plus.x-S(4)-a.x,RH-S(4));
            Meter(bar,homeMaxed?1:homeExp,homeMaxed?1:homeNextExp,homeBlue,FitLiteral(homeExpText,sCenter,bar.width));
            Tip(bar,homeExpText);
            y+=RH+S(4);

            int n=homeStocks.Count;
            float gap=S(4),each=n>0?(a.width-gap*(n-1))/n:0;
            for(int i=0;i<n;i++) {
                var s=homeStocks[i];
                float x0=Mathf.Round(a.x+i*(each+gap)),x1=Mathf.Round(a.x+i*(each+gap)+each);
                var tile=new Rect(x0,y,x1-x0,S(24));
                Fill(tile,homePanel);Outline(tile,homeEdge);
                HomeIcon(new Rect(tile.x+S(3),tile.y+S(3),S(18),S(18)),s.Icon,IcBag,kWarn);
                var add=new Rect(tile.xMax-S(21),tile.y+S(2),S(19),S(20));
                var sub=new Rect(add.x-S(19),add.y,S(19),S(20));
                long up=Math.Max(0,Math.Min(step,s.Max-s.Value)),down=Math.Max(0,Math.Min(step,s.Value));
                float tx=tile.x+S(24),tw=sub.x-S(4)-tx;
                string value=HomeN(s.Value);
                float vw=Mathf.Min(tw,sHomeValue.CalcSize(new GUIContent(value)).x);
                // The name only when it fits whole; the icon and the tooltip identify a narrow tile.
                if(tw-vw-S(4)>=sDim.CalcSize(new GUIContent(s.Name)).x)DrawLiteral(new Rect(tx,tile.y,tw-vw-S(2),tile.height),s.Name,sDim,kDim);
                DrawLiteral(new Rect(tx+tw-vw,tile.y,vw,tile.height),FitLiteral(value,sHomeValue,vw),sHomeValue,s.Value<0?(Color)kBad:(Color)kBright);
                Tip(new Rect(tile.x,tile.y,sub.x-tile.x,tile.height),s.Name+"  "+value);
                UnityEngine.GUI.enabled=down>0&&!running;
                Tip(sub,down>0?s.Name+"  −"+HomeN(down):KitText.Display("더 줄일 수 없습니다."));
                if(UnityEngine.GUI.Button(sub,"−",sSeg))HomeRun("world.home.resource",s.Type,HomeI(-down));
                UnityEngine.GUI.enabled=up>0&&!running;
                Tip(add,up>0?s.Name+"  +"+HomeN(up):KitText.Display("더 늘릴 수 없습니다."));
                if(UnityEngine.GUI.Button(add,"+",sSeg))HomeRun("world.home.resource",s.Type,HomeI(up));
                UnityEngine.GUI.enabled=true;
            }
            return y+S(24)+S(6);
        }

        void HomeEmptyNote(Rect r,string text) {
            Fill(r,homePanel);Outline(r,homeEdge);
            string shown=FitLines(text,sHomeWrap,r.width-S(12),3);
            DrawLiteral(new Rect(r.x+S(6),r.y+S(4),r.width-S(12),r.height-S(6)),shown,sHomeWrap,kDim);
        }
        // Table frame shared by the list tabs. Returns the area for the rows.
        Rect HomeTable(Rect r,float head,out Rect header) {
            Fill(r,homePanel);Outline(r,homeEdge);
            header=new Rect(r.x+1,r.y+1,r.width-2,head);
            if(head>0){Fill(header,new Color32(52,52,52,255));Fill(new Rect(header.x,header.yMax,header.width,1),homeEdge);}
            float top=head>0?header.yMax+1:r.y+1;
            return new Rect(r.x+1,top,r.width-2,r.yMax-1-top);
        }

        // ── overview ──
        void HomeDrawFacts(Rect r) {
            var list=HomeTable(r,0,out _);
            int columns=Mathf.Clamp(Mathf.FloorToInt(list.width/S(190)),1,3);
            int rows=(homeFacts.Count+columns-1)/columns;
            float rh=S(22),bar=rows*rh>list.height?skin.verticalScrollbar.fixedWidth:0,each=(list.width-bar)/columns;
            homeFactScroll=VirtualList(list,homeFactScroll,rows,rh,(i,row)=>{
                if(i%2==1)Fill(row,homeStripe);
                for(int k=0;k<columns;k++) {
                    int index=k*rows+i;
                    if(index>=homeFacts.Count)continue;
                    var f=homeFacts[index];
                    var cell=new Rect(Mathf.Round(row.x+k*each),row.y,Mathf.Round(each),row.height);
                    if(k>0)Fill(new Rect(cell.x,cell.y,1,cell.height),homeEdge);
                    HomeIcon(new Rect(cell.x+S(4),cell.y+S(2),S(18),S(18)),f.Icon,f.Glyph,homeInk);
                    float x=cell.x+S(26),w=cell.xMax-x-S(6);
                    float vw=Mathf.Min(w*0.6f,sHomeValue.CalcSize(new GUIContent(f.Value)).x);
                    if(f.GameLabel)DrawName(new Rect(x,cell.y,w-vw-S(4),cell.height),f.Label,sLabel,kText);
                    else Text(new Rect(x,cell.y,w-vw-S(4),cell.height),Fit(f.Label,sLabel,w-vw-S(4)),sLabel,kText);
                    DrawLiteral(new Rect(x+w-vw,cell.y,vw,cell.height),FitLiteral(f.Value,sHomeValue,vw),sHomeValue,f.Bad?(Color)kBad:(Color)kBright);
                    if(Painting&&Over(cell))Tip(cell,KitText.Display(f.Label)+"  "+f.Value);
                }
            });
        }

        // ── residents ──
        void HomeDrawMembers(Rect r) {
            if(homeMembers.Count==0){HomeEmptyNote(r,"이 거점에 등록된 주민이 없습니다.");return;}
            float rh=S(24);
            var list=HomeTable(r,S(20),out var head);
            float width=list.width-(homeMembers.Count*rh>list.height?skin.verticalScrollbar.fixedWidth:0);
            // Columns from the right: affinity, level, work, role; the name takes what is left.
            float cAff=S(40),cLv=S(36),cRole=Mathf.Clamp(width*0.16f,S(52),S(84)),cWork=width>=S(430)?Mathf.Clamp(width*0.27f,S(96),S(190)):0;
            float xAff=width-cAff-S(4),xLv=xAff-cLv,xWork=xLv-cWork-(cWork>0?S(6):0),xRole=xWork-cRole,xName=S(30);
            HomeSortHead(new Rect(head.x+xName,head.y,xRole-xName,head.height),"이름",0,false,null);
            HomeSortHead(new Rect(head.x+xRole,head.y,cRole,head.height),"역할",1,false,null);
            if(cWork>0)Text(new Rect(head.x+xWork,head.y,cWork,head.height),Fit("맡은 일",sSmall,cWork),sSmall,kDim);
            HomeSortHead(new Rect(head.x+xLv,head.y,cLv,head.height),"Lv",2,true,"레벨");
            HomeSortHead(new Rect(head.x+xAff,head.y,cAff,head.height),hasIcons?null:"♥",3,true,"플레이어에 대한 호감도");
            homeMemberScroll=VirtualList(list,homeMemberScroll,homeMembers.Count,rh,(i,row)=>{
                if(i>=homeMembers.Count)return;
                var m=homeMembers[i];var c=m.Chara;
                if(c==null||c.isDestroyed)return;
                bool selected=sel.Kind==SelKind.Card&&sel.Card==c,faded=m.State>=2;
                if(selected)Fill(row,kSel);else if(Over(row))Fill(row,kHover);else if(i%2==1)Fill(row,homeStripe);
                DrawThumb(new Rect(row.x+S(4),row.y+1,rh-2,rh-2),CardThumb(c),faded?0.45f:1f);
                Color ink=selected?Color.white:m.State==3?(Color)kBad:faded?(Color)kDim:(Color)kBright,sub=selected?(Color)new Color32(205,222,240,255):(Color)kDim;
                float nameWidth=xRole-xName-S(4),tagWidth=0;
                if(m.State>0&&Painting) {
                    string tag=KitText.Display(homeStates[m.State]);
                    tagWidth=Mathf.Min(sHomeTag.CalcSize(new GUIContent(tag)).x,nameWidth*0.5f);
                    DrawLiteral(new Rect(row.x+xName+nameWidth-tagWidth,row.y,tagWidth,row.height),FitLiteral(tag,sHomeTag,tagWidth),sHomeTag,
                        selected?Color.white:m.State==3?(Color)kBad:m.State==1?(Color)kAccent:(Color)kDim);
                }
                DrawName(new Rect(row.x+xName,row.y,nameWidth-tagWidth-(tagWidth>0?S(4):0),row.height),m.Name,sLabel,ink);
                Text(new Rect(row.x+xRole,row.y,cRole,row.height),Fit(homeRoles[m.Role],sLabel,cRole),sLabel,selected?Color.white:m.Role==0?(Color)kText:(Color)homeInk);
                if(cWork>0)DrawName(new Rect(row.x+xWork,row.y,cWork,row.height),m.Work.Length>0?m.Work:"—",sSmall,sub);
                DrawLiteral(new Rect(row.x+xLv,row.y,cLv,row.height),HomeI(m.Lv),sRight,selected?Color.white:(Color)kText);
                DrawLiteral(new Rect(row.x+xAff,row.y,cAff,row.height),HomeI(m.Affinity),sRight,selected?Color.white:m.Affinity<0?(Color)kBad:(Color)kDim);
                if(Painting&&Over(row))Tip(row,m.Name+"\n"+c.id+"  #"+c.uid+(m.Work.Length>0?"\n"+m.Work:"")+"\n"+KitText.Display("클릭: 인스펙터에서 선택  ·  더블클릭: 화면 이동"));
                var e=Event.current;
                if(e.type==EventType.MouseDown&&e.button==0&&Over(row)) {
                    e.Use();GUIUtility.keyboardControl=0;SelectCard(c);
                    if(e.clickCount>=2&&c.ExistsOnMap)FocusSelection();
                }
            });
        }
        // Column title that sorts the resident table; clicks cycle ascending, descending and the game's order.
        void HomeSortHead(Rect r,string label,int column,bool right,string tip) {
            bool on=homeSort==column;
            Color ink=on?(Color)kBright:(Color)kDim;
            string mark=on?(homeSortDown?" ▾":" ▴"):"";
            if(label==null) {
                Glyph(new Rect(r.xMax-S(18)-(on?S(8):0),r.y,S(18),r.height),IcHeart,on?(Color)kBright:(Color)new Color32(214,120,130,255));
                if(on)DrawLiteral(new Rect(r.xMax-S(12),r.y,S(12),r.height),mark.Trim(),sHomeTag,ink);
            } else if(right)DrawLiteral(r,FitLiteral(KitText.Display(label)+mark,sHomeTag,r.width),sHomeTag,ink);
            else DrawLiteral(r,FitLiteral(KitText.Display(label)+mark,sSmall,r.width),sSmall,ink);
            if(Painting&&Over(r))Tip(r,KitText.Display(tip??label)+"\n"+KitText.Display("눌러서 정렬합니다."));
            if(!Pressed(r))return;
            if(on&&homeSortDown){homeSort=-1;homeSortDown=false;}
            else if(on)homeSortDown=true;
            else{homeSort=column;homeSortDown=false;}
            homeAt=0;
        }

        // ── policies and research ──
        // Policies above, research plans below. Each part takes what it needs while the other keeps at least half.
        void HomeDrawCivic(Rect r) {
            float rh=S(24),head=RH+S(3),gap=S(8),avail=r.height-gap;
            float polNeed=head+(homePolicies.Count>0?homePolicies.Count*rh+2:S(44));
            float planNeed=head+(homePlans.Count>0?homePlans.Count*rh+2:S(44));
            float polH=Mathf.Min(polNeed,avail-Mathf.Min(planNeed,avail*0.5f));
            HomeDrawPolicies(new Rect(r.x,r.y,r.width,polH));
            HomeDrawPlans(new Rect(r.x,r.y+polH+gap,r.width,avail-polH));
        }
        void HomeDrawPolicies(Rect r) {
            var top=new Rect(r.x,r.y,r.width,RH);
            float lw=Mathf.Min(TextWidth("정책 목록",sBold)+S(4),top.width*0.3f);
            Text(new Rect(top.x,top.y,lw,RH),Fit("정책 목록",sBold,lw),sBold,kBright);
            float mw=Mathf.Min(top.width-lw-S(6),S(200)),mx=top.x+lw+S(6);
            Meter(new Rect(mx,top.y+S(2),mw,RH-S(4)),homeAp,Mathf.Max(1,homeMaxAp),homeAp>homeMaxAp?(Color)new Color32(170,76,70,255):(Color)homeBlue,FitLiteral(homeApText,sCenter,mw));
            Tip(new Rect(mx,top.y,mw,RH),KitText.Display("시행 중인 정책이 쓰는 행정력과 한도입니다."));
            float hx=mx+mw+S(8),hw=top.xMax-hx;
            if(hw>=S(110))Text(new Rect(hx,top.y,hw,RH),Fit("행을 눌러 정책을 시행하거나 중지합니다.",sHomeTag,hw),sHomeTag,kDim);
            var box=new Rect(r.x,top.yMax+S(3),r.width,r.yMax-top.yMax-S(3));
            if(box.height<S(16))return;
            if(homePolicies.Count==0){HomeEmptyNote(box,"이 거점에서 해금한 정책이 없습니다. 연구를 마치면 정책이 추가됩니다.");return;}
            float rh=S(24);
            var list=HomeTable(box,0,out _);
            homePolicyScroll=VirtualList(list,homePolicyScroll,homePolicies.Count,rh,(i,row)=>{
                if(i>=homePolicies.Count)return;
                var p=homePolicies[i];
                bool lacking=!p.Active&&homeAp+p.Cost>homeMaxAp;
                if(Over(row))Fill(row,kHover);else if(p.Active)Fill(row,new Color32(58,114,176,34));else if(i%2==1)Fill(row,homeStripe);
                float n=checkOff?checkOff.width:S(14);
                Image(new Rect(row.x+S(5),Mathf.Round(row.center.y-n*0.5f),n,n),p.Active?checkOn:checkOff,lacking?new Color(1,1,1,0.4f):Color.white);
                HomeIcon(new Rect(row.x+S(24),row.y+S(2),S(20),S(20)),p.Icon,IcDoc,homeInk);
                float cw=S(50),dw=p.Active&&row.width>=S(330)?S(84):0;
                float x=row.x+S(48),xCost=row.xMax-cw-S(4);
                DrawName(new Rect(x,row.y,xCost-dw-x-S(4),row.height),p.Name,sLabel,p.Active?(Color)kBright:lacking?(Color)kDim:(Color)kText);
                if(dw>0&&Painting)DrawLiteral(new Rect(xCost-dw,row.y,dw,row.height),FitLiteral(HomeF("{0}일째",p.Days),sHomeTag,dw),sHomeTag,kDim);
                DrawLiteral(new Rect(xCost,row.y,cw,row.height),"AP "+p.Cost,sRight,lacking?(Color)kBad:p.Active?(Color)kBright:(Color)kText);
                if(Painting&&Over(row))Tip(row,p.Name+"\n"+(string.IsNullOrEmpty(p.Detail)?"":p.Detail+"\n")+
                    (lacking?KitText.Display("행정력이 모자랍니다."):KitText.Display(p.Active?"클릭: 정책 중지":"클릭: 정책 시행")));
                if(Pressed(row)&&!running)HomeRun("world.civic.policy",p.Id,p.Active?"0":"1");
            });
        }
        void HomeDrawPlans(Rect r) {
            var top=new Rect(r.x,r.y,r.width,RH);
            var stock=homeStocks.FirstOrDefault(s=>s.Type=="knowledge");
            float lw=Mathf.Min(TextWidth("연구 계획",sBold)+S(4),top.width*0.3f);
            Text(new Rect(top.x,top.y,lw,RH),Fit("연구 계획",sBold,lw),sBold,kBright);
            float kx=top.x+lw+S(6);
            HomeIcon(new Rect(kx,top.y+S(1),S(18),S(18)),stock?.Icon,IcBook,homeInk);
            string have=(stock!=null?stock.Name+"  ":"")+HomeN(homeKnowledge);
            float kw=Mathf.Min(top.xMax-kx-S(22),sLabel.CalcSize(new GUIContent(have)).x+S(2));
            DrawLiteral(new Rect(kx+S(21),top.y,kw,RH),FitLiteral(have,sLabel,kw),sLabel,kBright);
            float hx=kx+S(21)+kw+S(8),hw=top.xMax-hx;
            if(hw>=S(110))Text(new Rect(hx,top.y,hw,RH),Fit("지식을 지불하고 한 단계씩 완료합니다.",sHomeTag,hw),sHomeTag,kDim);
            var box=new Rect(r.x,top.yMax+S(3),r.width,r.yMax-top.yMax-S(3));
            if(box.height<S(16))return;
            if(homePlans.Count==0){HomeEmptyNote(box,"진행할 수 있는 연구 계획이 없습니다.");return;}
            float rh=S(24);
            var list=HomeTable(box,0,out _);
            homePlanScroll=VirtualList(list,homePlanScroll,homePlans.Count,rh,(i,row)=>{
                if(i>=homePlans.Count)return;
                var p=homePlans[i];
                bool can=!p.Done&&homeKnowledge>=p.Cost;
                if(Over(row))Fill(row,kHover);else if(i%2==1)Fill(row,homeStripe);
                Glyph(new Rect(row.x+S(3),row.y,S(20),row.height),p.Done?IcCheck:IcBulb,p.Done?(Color)kGood:can?(Color)kWarn:(Color)kDim);
                float bw=Mathf.Clamp(TextWidth("단계 완료",sButton)+S(26),S(56),Mathf.Max(S(56),row.width*0.26f)),x=row.x+S(hasIcons?26:6);
                var go=new Rect(row.xMax-bw-S(4),Mathf.Round(row.center.y-RH*0.5f),bw,RH);
                if(Painting&&Over(row))Tip(row,p.Name+(string.IsNullOrEmpty(p.Detail)?"":"\n"+p.Detail));
                if(p.Done) {
                    DrawName(new Rect(x,row.y,go.x-x-S(4),row.height),p.Name,sLabel,kDim);
                    Text(new Rect(go.x,row.y,bw,row.height),Fit("연구 마침",sHomeTag,bw),sHomeTag,kGood);
                    return;
                }
                float cw=S(64),sw=p.MaxRank>1&&row.width>=S(340)?S(72):0;
                float xCost=go.x-cw-S(6);
                DrawName(new Rect(x,row.y,xCost-sw-x-S(4),row.height),p.Name,sLabel,kBright);
                if(sw>0&&Painting)DrawLiteral(new Rect(xCost-sw,row.y,sw,row.height),FitLiteral(HomeF("단계 {0}/{1}",p.Rank,p.MaxRank),sHomeTag,sw),sHomeTag,kDim);
                HomeIcon(new Rect(xCost+S(2),row.y+S(4),S(16),S(16)),stock?.Icon,IcBook,homeInk);
                DrawLiteral(new Rect(xCost+S(18),row.y,cw-S(18),row.height),FitLiteral(HomeN(p.Cost),sRight,cw-S(18)),sRight,can?(Color)kText:(Color)kBad);
                UnityEngine.GUI.enabled=can&&!running;
                Tip(go,can?HomeF("지식 {0}을 지불하고 한 단계를 완료합니다.",HomeN(p.Cost)):HomeF("지식이 부족합니다. 필요 {0}",HomeN(p.Cost)));
                if(IconTextButton(go,IcCheck,"단계 완료",null,can?sPrimary:sButton))HomeRun("world.civic.research",p.Id);
                UnityEngine.GUI.enabled=true;
            });
        }
    }
}
