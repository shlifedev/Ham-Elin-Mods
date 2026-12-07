using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using UnityEngine;

namespace HamElinKit {
    // Quest journal window of the world.quest page. Three views share one master-detail layout:
    // the running quests, the requests offered on the board of the current zone, and the game's
    // quest table. The lists are read from the game for display only; every change runs one of the
    // page's registered commands through Do(), so the write gate and the console keep working.
    public sealed partial class Lab {
        sealed class QuestWinRow {
            public Quest Q;
            public Chara Client;
            public int Uid,Kind,Phase;
            public string Title,ClientName,Zone,Deadline,Reward,Stars,Id,Type,Tail,Search,Detail;
            public bool Timed,Urgent,CanNext,CanComplete;
        }
        sealed class QuestWinSource {
            public SourceQuest.Row Row;
            public string Id,Name,Search,Tail,StateText,Detail;
            // State: 0 not started, 1 running, 2 completed, 3 waiting in the global list.
            public int State,Phase,Offers,RunningUid,OfferUid;
        }
        const int QuestViewJournal=0,QuestViewBoard=1,QuestViewSources=2;
        static readonly string[] questViewTips={"진행 중인 퀘스트와 의뢰입니다.","이 지역 게시판에서 받을 수 있는 의뢰입니다.","게임의 퀘스트 원본 표입니다."};
        static readonly string[] questKindNames={"메인","서브","의뢰"};
        static readonly string[] questFilterNames={"모두","메인","서브","의뢰"};
        static readonly string[] questSourceFilterNames={"모두","진행","완료됨","게시판"};
        static readonly Color32[] questKindInk={new Color32(255,193,7,255),new Color32(76,146,214,255),new Color32(118,204,124,255)};
        static readonly Color32[] questKindBadge={new Color32(150,108,28,255),new Color32(52,98,146,255),new Color32(58,116,66,255)};
        static readonly Color32 questListBack=new Color32(49,49,49,255),questSelInk=new Color32(205,222,240,255);

        readonly List<QuestWinRow> questRows=new List<QuestWinRow>(),questShown=new List<QuestWinRow>(),
            questOffers=new List<QuestWinRow>(),questOfferShown=new List<QuestWinRow>();
        readonly List<QuestWinSource> questSources=new List<QuestWinSource>(),questSourceShown=new List<QuestWinSource>();
        readonly Dictionary<string,QuestWinSource> questSourceById=new Dictionary<string,QuestWinSource>();
        readonly List<(string label,string value,Color tint)> questProps=new List<(string,string,Color)>();
        readonly string[] questViewLabels={"","",""};
        int questView,questFilter,questSourceFilter,questSel=-1,questOfferSel=-1,questRandom;
        string questSearch="",questSourceSearch="",questSourceSel,questLang,questSourceKey,questSummary="",questQuota="",questNote,questDescText;
        bool questBoardHere,questNoteBad,questHeadCompact;
        float questAt,questDescWidth,questDescHeight;
        Vector2 questScroll,questOfferScroll,questSourceScroll,questDetailScroll;
        GUIStyle questWrap,questSmallRight,questStyleBase;

        partial void RegisterQuestWindow() { Window(WQuest,700,440,DrawQuestWindow); }

        // ── reading the game state ──
        static T QuestSafe<T>(Func<T> get,T fallback) {
            try { return get(); } catch(Exception) { return fallback; }
        }
        static string QuestT(string key,params object[] args)=>string.Format(KitText.Display(key),args);
        // Game texts carry colour and style tags for the game's own text component.
        static string QuestPlain(string s) {
            if(string.IsNullOrEmpty(s))return "";
            s=s.Replace("\r\n","\n").Replace('\r','\n');
            if(s.IndexOf('<')<0)return s.Trim();
            var sb=new StringBuilder(s.Length);
            for(int i=0;i<s.Length;i++) {
                if(s[i]=='<'&&i+1<s.Length&&(char.IsLetter(s[i+1])||s[i+1]=='/'||s[i+1]=='#')) {
                    int end=s.IndexOf('>',i+1);
                    if(end>i&&end-i<48){i=end;continue;}
                }
                sb.Append(s[i]);
            }
            return sb.ToString().Trim();
        }
        // Quest.GetTitle and GetDetail run inside Rand.UseSeed, which replaces the game's random generator
        // when it returns. Read them once per quest, phase and language instead of on every refresh.
        static readonly Dictionary<string,string> questTextCache=new Dictionary<string,string>();
        static string QuestCachedText(Quest q,string part,Func<string> read) {
            string key=Lang.langCode+"|"+q.uid+"|"+q.phase+"|"+part;
            if(questTextCache.TryGetValue(key,out var hit))return hit;
            if(questTextCache.Count>2000)questTextCache.Clear();
            return questTextCache[key]=QuestPlain(QuestSafe(read,""));
        }
        static QuestWinRow QuestRead(Quest q,bool running) {
            var r=new QuestWinRow{Q=q,Uid=q.uid,Phase=q.phase,Id=q.id??"",Type=q.GetType().Name};
            bool random=QuestSafe(()=>q.IsRandomQuest,false);
            r.Kind=q is QuestMain?0:random?2:1;
            r.Title=QuestCachedText(q,"title",()=>q.GetTitle());
            if(r.Title.Length==0)r.Title=r.Id;
            r.Client=QuestSafe<Chara>(()=>q.person?.chara,null);
            r.ClientName=QuestPlain(QuestSafe(()=>q.person?.Name,""));
            // A quest without a client reports "-" and falls back to the start zone; show neither.
            if(r.ClientName=="-"||string.Equals(r.ClientName,"null",StringComparison.OrdinalIgnoreCase))r.ClientName="";
            r.Zone=r.ClientName.Length==0?"":QuestPlain(QuestSafe(()=>q.ClientZone?.Name,""));
            r.Timed=q.deadline!=0;
            r.Urgent=r.Timed&&QuestSafe(()=>q.Hours,99)<24;
            r.Deadline=r.Timed?QuestPlain(QuestSafe(()=>q.TextDeadline,"")):"";
            if(r.Deadline=="-")r.Deadline="";
            r.Reward=QuestPlain(QuestSafe(()=>q.GetRewardText(),""));
            if(r.Reward=="-")r.Reward="";
            r.Stars=random&&q.difficulty>0?new string('★',Mathf.Min(q.difficulty,7)):"";
            r.Tail=running?QuestT("단계 {0}",q.phase):r.Stars;
            // The same conditions as world.quest.next and world.quest.complete, to explain a disabled button.
            r.CanNext=running&&QuestSafe(()=>q is QuestSequence&&!q.isComplete&&q.phase<Quest.PhaseComplete-1&&q.CanAutoAdvance&&
                EClass.sources.quests.map.ContainsKey(q.id+(q.phase+1)),false);
            r.CanComplete=running&&QuestSafe(()=>random&&!q.UseInstanceZone&&!q.isComplete&&q.chara!=null&&q.chara.IsAliveInCurrentZone,false);
            r.Search=(r.Title+" "+r.ClientName+" "+r.Zone+" "+r.Id).ToLowerInvariant();
            return r;
        }
        static void QuestLoadDetail(QuestWinRow r,bool journal) {
            var q=r.Q;
            string text=QuestCachedText(q,journal?"journal":"detail",()=>q.GetDetail(journal));
            string a=QuestPlain(QuestSafe(()=>q.TextExtra,"")),b=QuestPlain(QuestSafe(()=>q.TextExtra2,""));
            string extra=a.Length>0&&b.Length>0?a+"\n"+b:a+b;
            r.Detail=extra.Length==0?text:text.Length==0?extra:extra+"\n\n"+text;
        }
        void QuestRefresh() {
            var m=EClass.game.quests;
            questRows.Clear();
            foreach(var row in m.list.Where(x=>x!=null).Select(x=>QuestRead(x,true)).OrderBy(x=>x.Kind))questRows.Add(row);
            questOffers.Clear();
            foreach(var q in QuestSafe(()=>WOffers().ToList(),new List<Quest>()))questOffers.Add(QuestRead(q,false));
            questRandom=m.CountRandomQuest();
            var z=EClass._zone;
            questBoardHere=z.IsPCFaction||(z is Zone_Town&&z.lv==0);

            var rows=EClass.sources.quests.rows;
            string key=Lang.langCode+"|"+rows.Count;
            if(key!=questSourceKey) {
                questSourceKey=key;questSources.Clear();questSourceById.Clear();
                foreach(var row in rows) {
                    string name=QuestPlain(QuestSafe(()=>row.GetName(),""));
                    // Some rows hold several alternative names, one per line; the list shows the first.
                    int cut=name.IndexOf('\n');
                    var s=new QuestWinSource{Row=row,Id=row.id??"",Name=cut>0?name.Substring(0,cut).Trim():name.Length>0?name:row.id??""};
                    s.Search=(name+" "+s.Id+" "+row.type+" "+row.group).ToLowerInvariant();
                    questSources.Add(s);questSourceById[s.Id]=s;
                }
            }
            foreach(var s in questSources){s.State=m.completedIDs.Contains(s.Id)?2:0;s.Phase=0;s.Offers=0;s.RunningUid=s.OfferUid=-1;}
            foreach(var q in m.globalList)
                if(q!=null&&q.id!=null&&questSourceById.TryGetValue(q.id,out var s)&&s.State==0)s.State=3;
            foreach(var q in m.list) {
                if(q==null||q.id==null)continue;
                // A sequence quest reads the row of its current phase; mark that row as well as the base row.
                string phaseId=QuestSafe(()=>q.idSource,q.id);
                foreach(string id in phaseId==q.id?new[]{q.id}:new[]{q.id,phaseId})
                    if(questSourceById.TryGetValue(id,out var s)){s.State=1;s.Phase=q.phase;s.RunningUid=q.uid;}
            }
            foreach(var o in questOffers)
                if(questSourceById.TryGetValue(o.Id,out var s)){s.Offers++;if(s.OfferUid<0)s.OfferUid=o.Uid;}
            foreach(var s in questSources) {
                s.StateText=s.State==1?KitText.Display("진행"):s.State==2?KitText.Display("완료됨"):s.State==3?KitText.Display("대기"):KitText.Display("시작 전");
                s.Tail=s.Offers>0?QuestT("게시판 {0}",s.Offers):s.State==0?"":s.State==1?QuestT("단계 {0}",s.Phase):s.StateText;
            }
            questViewLabels[0]=QuestT("진행 {0}",questRows.Count);
            questViewLabels[1]=QuestT("게시판 {0}",questOffers.Count);
            questViewLabels[2]=QuestT("원본 {0}",questSources.Count);
            questQuota=QuestT("의뢰 {0}/{1}",questRandom,QuestManager.MaxRandomQuest);
            questSummary=questQuota+"  ·  "+QuestT("완료 {0}",m.completedIDs.Count);
            QuestApplyFilter();
        }
        void QuestApplyFilter() {
            string f=(questSearch??"").Trim().ToLowerInvariant();
            questShown.Clear();questOfferShown.Clear();questSourceShown.Clear();
            foreach(var r in questRows)if((questFilter==0||r.Kind==questFilter-1)&&(f.Length==0||r.Search.Contains(f)))questShown.Add(r);
            foreach(var r in questOffers)if(f.Length==0||r.Search.Contains(f))questOfferShown.Add(r);
            string g=(questSourceSearch??"").Trim().ToLowerInvariant();
            foreach(var s in questSources) {
                bool keep=questSourceFilter==0||(questSourceFilter==1&&s.State==1)||(questSourceFilter==2&&s.State==2)||(questSourceFilter==3&&s.Offers>0);
                if(keep&&(g.Length==0||s.Search.Contains(g)))questSourceShown.Add(s);
            }
        }
        // Runs a page command and keeps its result line for the strip at the bottom of the window.
        void QuestRun(string command,string arg=null) {
            string before=status;
            bool ok=arg==null?Do(command):Do(command,arg);
            if(ok||!ReferenceEquals(before,status)){questNote=(status??"").Replace("\r","").Replace("\n","  ·  ");questNoteBad=!ok;}
            questAt=0;
        }
        void QuestShowInJournal(int uid) {
            questView=QuestViewJournal;questSel=uid;questFilter=0;questSearch="";questDetailScroll=Vector2.zero;
            GUIUtility.keyboardControl=0;QuestApplyFilter();
        }

        // ── drawing ──
        void QuestStyles() {
            if(questStyleBase==sSmall&&questWrap!=null)return;
            questStyleBase=sSmall;questDescText=null;
            questWrap=new GUIStyle(sWrap){richText=false};
            questSmallRight=new GUIStyle(sSmall){alignment=TextAnchor.MiddleRight};
        }
        Thumb QuestThumb(QuestWinRow r) {
            if(r.Client!=null&&!r.Client.isDestroyed)return CardThumb(r.Client);
            return Icon(r.Kind==0?IcStarOn:r.Kind==2?IcDoc:IcBook,(Color)questKindInk[r.Kind]);
        }
        bool QuestButton(Rect r,string icon,string label,string tip,bool enabled,GUIStyle style=null) {
            UnityEngine.GUI.enabled=enabled;
            var plain=style==sPrimary||style==sDanger?sBold:sLabel;
            bool hit=IconTextButton(r,icon,Fit(label,plain,r.width-S(hasIcons?24:8)),tip,style);
            UnityEngine.GUI.enabled=true;
            return hit&&enabled;
        }
        void DrawQuestWindow(Rect body) {
            QuestStyles();
            // Labels and game texts are read in the current language, so a language switch refreshes at once.
            string lang=KitText.Code+"|"+Lang.langCode;
            if(Event.current.type==EventType.Layout&&(Time.realtimeSinceStartup>=questAt||lang!=questLang)) {
                questAt=Time.realtimeSinceStartup+0.5f;questLang=lang;QuestRefresh();
            }
            var top=new Rect(body.x,body.y,body.width,RH+S(8));
            Fill(top,new Color32(52,52,52,255));Fill(new Rect(top.x,top.yMax-1,top.width,1),kLine);
            float segW=Mathf.Min(top.width-S(8),S(330));
            int view=Segments(new Rect(top.x+S(4),top.y+S(4),segW,RH),questView,questViewLabels,questViewTips);
            if(view!=questView){questView=view;questDetailScroll=Vector2.zero;GUIUtility.keyboardControl=0;}
            float room=top.xMax-(top.x+S(4)+segW)-S(14);
            if(room>=S(70)) {
                var sum=new Rect(top.xMax-S(6)-room,top.y+S(4),room,RH);
                DrawName(sum,questSummary,questSmallRight,questRandom>=QuestManager.MaxRandomQuest?(Color)kWarn:(Color)kDim);
                Tip(sum,"동시에 진행할 수 있는 의뢰 수와 지금까지 완료한 퀘스트 수입니다.");
            }
            float noteH=questNote!=null?S(20):0;
            var area=new Rect(body.x,top.yMax,body.width,body.yMax-top.yMax-noteH);
            if(questView==QuestViewSources)DrawQuestSources(area);else DrawQuestJournal(area,questView==QuestViewBoard);
            if(noteH>0)DrawQuestNote(new Rect(body.x,body.yMax-noteH,body.width,noteH));
        }
        // Side by side when the window is wide, list above the detail when it is narrow.
        bool QuestSplit(Rect area,out Rect list,out Rect detail) {
            bool wide=area.width>=S(470);
            if(wide) {
                float lw=Mathf.Clamp(Mathf.Round(area.width*0.42f),S(210),S(320));
                list=new Rect(area.x,area.y,lw,area.height);
                detail=new Rect(list.xMax+1,area.y,area.xMax-list.xMax-1,area.height);
                Fill(new Rect(list.xMax,area.y,1,area.height),kLine);
            } else {
                float lh=Mathf.Clamp(Mathf.Round(area.height*0.44f),S(72),S(200));
                list=new Rect(area.x,area.y,area.width,lh);
                detail=new Rect(area.x,list.yMax+1,area.width,area.yMax-list.yMax-1);
                Fill(new Rect(area.x,list.yMax,area.width,1),kLine);
            }
            Fill(list,questListBack);
            return wide;
        }
        // The filter row and the search row above a list; one shared row in the narrow layout.
        Rect QuestToolRows(Rect list,bool wide,out Rect first,out Rect search) {
            float y=list.y+S(4);
            if(wide) {
                first=new Rect(list.x+S(4),y,list.width-S(8),RH);y+=RH+S(4);
                search=new Rect(list.x+S(4),y,list.width-S(8),RH);
            } else {
                float fw=Mathf.Round((list.width-S(12))*0.56f);
                first=new Rect(list.x+S(4),y,fw,RH);
                search=new Rect(first.xMax+S(4),y,list.xMax-first.xMax-S(8),RH);
            }
            y+=RH+S(4);
            Fill(new Rect(list.x,y-1,list.width,1),new Color32(38,38,38,255));
            return new Rect(list.x,y,list.width,Mathf.Max(0,list.yMax-y));
        }
        // Returns the height it used, so a button can follow the text.
        float DrawQuestHint(Rect r,string icon,string text) {
            float x=r.x+S(hasIcons?28:8),w=Mathf.Max(S(40),r.xMax-x-S(8));
            float h=Mathf.Min(sDimWrap.CalcHeight(new GUIContent(KitText.Display(text)),w),Mathf.Max(0,r.height-S(10)));
            Glyph(new Rect(r.x+S(6),r.y+S(6),S(18),S(18)),icon,kDim);
            Text(new Rect(x,r.y+S(7),w,h),text,sDimWrap);
            return S(7)+h;
        }
        void DrawQuestJournal(Rect area,bool board) {
            var shown=board?questOfferShown:questShown;
            bool wide=QuestSplit(area,out var list,out var detail);
            var rowsRect=QuestToolRows(list,wide,out var first,out var searchRect);
            if(board) {
                string tip=questBoardHere?"아직 받지 않은 의뢰를 지우고 새 의뢰를 만듭니다.":"마을 지상층이나 거점에서만 쓸 수 있습니다.";
                if(QuestButton(first,IcRefresh,"의뢰 새로 받기",tip,questBoardHere))QuestRun("world.quest.board");
            } else {
                int f=Segments(first,questFilter,questFilterNames);
                if(f!=questFilter){questFilter=f;questScroll=Vector2.zero;QuestApplyFilter();}
            }
            string q=SearchField(searchRect,questSearch,"제목, 의뢰인 검색","lab.quest.search");
            if(q!=questSearch){questSearch=q;questScroll=questOfferScroll=Vector2.zero;QuestApplyFilter();}

            int selUid=board?questOfferSel:questSel;
            QuestWinRow picked=null;
            foreach(var r in shown)if(r.Uid==selUid){picked=r;break;}
            if(picked==null&&shown.Count>0){picked=shown[0];if(board)questOfferSel=picked.Uid;else questSel=picked.Uid;}
            if(picked!=null&&picked.Detail==null)QuestLoadDetail(picked,!board);

            if(shown.Count==0) {
                bool none=(board?questOffers.Count:questRows.Count)==0;
                string msg=!none?"검색 조건에 맞는 것이 없습니다.":!board?"진행 중인 퀘스트가 없습니다.":
                    questBoardHere?"지금 받을 수 있는 의뢰가 없습니다. 의뢰를 새로 받아 보세요.":"마을 지상층이나 거점에 있을 때만 게시판 의뢰를 받을 수 있습니다.";
                float used=DrawQuestHint(rowsRect,none?IcInfo:IcSearch,msg);
                var go=new Rect(rowsRect.x+S(hasIcons?28:8),rowsRect.y+used+S(6),Mathf.Min(S(130),rowsRect.width-S(36)),RH);
                if(none&&!board&&go.yMax<=rowsRect.yMax&&QuestButton(go,IcDoc,"게시판 보기","이 지역 게시판의 의뢰를 봅니다.",true)){questView=QuestViewBoard;questDetailScroll=Vector2.zero;}
            } else {
                bool compact=!wide;
                var scroll=VirtualList(rowsRect,board?questOfferScroll:questScroll,shown.Count,S(compact?22:36),(i,r)=>{
                    if(i>=shown.Count)return;
                    var row=shown[i];
                    if(!DrawQuestRow(row,r,board,compact,row==picked))return;
                    if(board)questOfferSel=row.Uid;else questSel=row.Uid;
                    questDetailScroll=Vector2.zero;
                });
                if(board)questOfferScroll=scroll;else questScroll=scroll;
            }
            DrawQuestDetail(detail,picked,board);
        }
        // Returns true when the row was clicked.
        bool DrawQuestRow(QuestWinRow q,Rect r,bool board,bool compact,bool selected) {
            if(selected)Fill(r,kSel);else if(Over(r))Fill(r,kHover);
            Fill(new Rect(r.x,r.y+1,S(2),r.height-2),questKindInk[q.Kind]);
            if(!selected)Fill(new Rect(r.x+S(6),r.yMax-1,r.width-S(12),1),new Color32(255,255,255,9));
            float right=r.xMax-S(4);
            if(board&&r.width>=S(200)) {
                var add=new Rect(right-S(20),r.y+Mathf.Round((r.height-RH)*0.5f),S(20),RH);
                bool can=questRandom<QuestManager.MaxRandomQuest;
                UnityEngine.GUI.enabled=can;
                bool hit=IconButton(add,IcAdd,"+",can?"의뢰 수락":"동시에 진행할 수 있는 의뢰 한도에 도달했습니다.");
                UnityEngine.GUI.enabled=true;
                if(hit&&can){questSel=q.Uid;QuestRun("world.quest.accept",q.Uid.ToString());}
                right=add.x-S(2);
            }
            float th=S(compact?18:30);
            var thumb=new Rect(r.x+S(5),r.y+Mathf.Round((r.height-th)*0.5f),th,th);
            DrawThumb(thumb,QuestThumb(q));
            float tx=thumb.xMax+S(4),rw=Mathf.Min(S(compact?60:70),Mathf.Max(0,(right-tx)*0.42f));
            Color ink=selected?Color.white:(Color)kBright,dim=selected?(Color)questSelInk:(Color)kDim;
            string when=q.Timed?q.Deadline:"";
            if(compact) {
                string tail=when.Length>0?when:q.Tail;
                DrawName(new Rect(tx,r.y,right-tx-rw,r.height),q.Title,sLabel,ink);
                DrawName(new Rect(right-rw,r.y,rw,r.height),tail,questSmallRight,q.Urgent&&when.Length>0?(Color)kWarn:dim);
            } else {
                string sub=q.ClientName.Length>0&&q.Zone.Length>0?q.ClientName+"  ·  "+q.Zone:q.ClientName+q.Zone;
                // A story quest has no client; name its kind so the second line is not empty.
                if(sub.Length==0)sub=KitText.Display(questKindNames[q.Kind]);
                DrawName(new Rect(tx,r.y+S(2),right-tx-rw,S(17)),q.Title,sBold,ink);
                DrawName(new Rect(right-rw,r.y+S(2),rw,S(17)),when,questSmallRight,q.Urgent?(Color)kWarn:dim);
                DrawName(new Rect(tx,r.y+S(18),right-tx-rw,S(16)),sub,sSmall,dim);
                DrawName(new Rect(right-rw,r.y+S(18),rw,S(16)),q.Tail,questSmallRight,board?(Color)kWarn:dim);
            }
            return Pressed(r);
        }
        float QuestHeadH=>questHeadCompact?S(26):S(46);
        // A short detail area gets a one-line header: thumbnail, title and the badge at the right.
        float DrawQuestHead(float w,Thumb thumb,string title,string badge,Color badgeColor,string sub) {
            if(questHeadCompact) {
                DrawThumb(new Rect(S(6),S(3),S(20),S(20)),thumb);
                float bx=w-S(6);
                if(badge!=null) {
                    float bw2=Mathf.Min(TextWidth(badge,sBadge)+S(4),S(70));
                    bx-=bw2;Badge(new Rect(bx,S(6),bw2,S(14)),badge,badgeColor);bx-=S(4);
                }
                var tr=new Rect(S(30),S(3),Mathf.Max(0,bx-S(30)),S(20));
                DrawName(tr,title,sTitle);Tip(tr,sub);
                return QuestHeadH;
            }
            DrawThumb(new Rect(S(6),S(5),S(34),S(34)),thumb);
            float tx=S(46),bw=0;
            DrawName(new Rect(tx,S(3),w-tx-S(4),S(20)),title,sTitle);
            if(badge!=null) {
                bw=Mathf.Min(TextWidth(badge,sBadge)+S(4),w-tx-S(8));
                Badge(new Rect(tx+S(2),S(26),bw,S(14)),badge,badgeColor);bw+=S(6);
            }
            DrawName(new Rect(tx+bw,S(24),w-tx-bw-S(4),S(18)),sub,sSmall);
            return QuestHeadH;
        }
        float QuestPropsHeight(float w)=>Mathf.Ceil(questProps.Count/(w>=S(330)?2f:1f))*S(18);
        void DrawQuestProps(float y,float w) {
            int cols=w>=S(330)?2:1;
            float cw=(w-S(12))/cols,rh=S(18),lw=0;
            foreach(var p in questProps)lw=Mathf.Max(lw,TextWidth(p.label,sDim));
            lw=Mathf.Min(lw+S(4),cw*0.5f);
            for(int i=0;i<questProps.Count;i++) {
                var p=questProps[i];
                var cell=new Rect(S(6)+(i%cols)*cw,y+(i/cols)*rh,cw,rh);
                Text(new Rect(cell.x,cell.y,lw,rh),Fit(p.label,sDim,lw),sDim);
                var value=new Rect(cell.x+lw,cell.y,cw-lw-S(4),rh);
                DrawName(value,p.value,sLabel,p.tint);
                if(sLabel.CalcSize(new GUIContent(p.value)).x>value.width)Tip(cell,p.value);
            }
        }
        // Header, properties and description scroll together; the action strip below stays in place.
        Rect QuestDetailBody(Rect area,string text,Action<float> head) {
            float strip=RH+S(8);
            var view=new Rect(area.x,area.y,area.width,Mathf.Max(0,area.height-strip));
            questHeadCompact=view.height<S(120);
            float w=view.width-skin.verticalScrollbar.fixedWidth,dw=Mathf.Max(S(40),w-S(22));
            if(text!=questDescText||dw!=questDescWidth) {
                questDescText=text;questDescWidth=dw;
                questDescHeight=string.IsNullOrEmpty(text)?0:Mathf.Ceil(questWrap.CalcHeight(new GUIContent(text),dw));
            }
            float propsH=QuestPropsHeight(w),descH=questDescHeight>0?questDescHeight+S(12):0;
            float total=QuestHeadH+propsH+S(6)+descH+S(6);
            questDetailScroll=UnityEngine.GUI.BeginScrollView(view,questDetailScroll,new Rect(0,0,w,total),false,false);
            head(w);
            DrawQuestProps(QuestHeadH,w);
            if(descH>0) {
                float y=QuestHeadH+propsH+S(6);
                Fill(new Rect(S(6),y,w-S(12),descH),new Color32(46,46,46,255));
                Outline(new Rect(S(6),y,w-S(12),descH),new Color32(38,38,38,255));
                DrawLiteral(new Rect(S(11),y+S(6),dw,questDescHeight),text,questWrap,kText);
            }
            UnityEngine.GUI.EndScrollView();
            var act=new Rect(area.x,view.yMax,area.width,strip);
            Fill(act,new Color32(52,52,52,255));Fill(new Rect(act.x,act.y,act.width,1),kLine);
            return new Rect(act.x+S(4),act.y+S(4),act.width-S(8),RH);
        }
        void DrawQuestDetail(Rect area,QuestWinRow q,bool board) {
            if(q==null){DrawQuestHint(area,IcBook,board?"게시판의 의뢰를 고르면 내용과 보상이 여기에 표시됩니다.":"퀘스트를 고르면 내용과 진행 단계가 여기에 표시됩니다.");return;}
            questProps.Clear();
            Color text=kText;
            questProps.Add(("의뢰인",q.ClientName.Length>0?q.ClientName:"—",text));
            questProps.Add(("지역",q.Zone.Length>0?q.Zone:"—",text));
            questProps.Add(("기한",q.Deadline.Length>0?q.Deadline:"—",q.Urgent?(Color)kWarn:text));
            if(!board)questProps.Add(("단계",q.Phase.ToString(),text));
            questProps.Add(("보상",q.Reward.Length>0?q.Reward:"—",text));
            if(q.Stars.Length>0)questProps.Add(("난이도",q.Stars,(Color)kWarn));
            var act=QuestDetailBody(area,q.Detail,w=>DrawQuestHead(w,QuestThumb(q),q.Title,questKindNames[q.Kind],questKindBadge[q.Kind],q.Id+"  ·  "+q.Type+"  ·  #"+q.Uid));
            float gap=S(4);
            if(board) {
                bool can=questRandom<QuestManager.MaxRandomQuest;
                float bw=Mathf.Min(S(140),act.width);
                if(QuestButton(new Rect(act.x,act.y,bw,RH),IcAdd,"의뢰 수락",can?"이 의뢰를 받아 일지에 추가합니다.":"동시에 진행할 수 있는 의뢰 한도에 도달했습니다.",can,can?sPrimary:null)) {
                    questSel=q.Uid;QuestRun("world.quest.accept",q.Uid.ToString());
                }
                float room=act.xMax-(act.x+bw)-S(6);
                if(room>=S(50))DrawName(new Rect(act.xMax-room,act.y,room,RH),questQuota,questSmallRight,can?(Color)kDim:(Color)kWarn);
            } else {
                float bw=Mathf.Min(S(140),(act.width-gap)*0.5f);
                if(QuestButton(new Rect(act.x,act.y,bw,RH),IcRight,"다음 단계",q.CanNext?"이야기 퀘스트의 다음 단계를 실행합니다. 분기와 보상이 바뀔 수 있습니다.":
                    "다음 단계 데이터가 있는 순차 진행형 이야기 퀘스트만 진행할 수 있습니다.",q.CanNext))QuestRun("world.quest.next",q.Uid.ToString());
                if(QuestButton(new Rect(act.x+bw+gap,act.y,bw,RH),IcCheck,"완료 처리",q.CanComplete?"의뢰를 완료하고 원래의 보상과 후속 처리를 실행합니다.":
                    "의뢰인이 현재 지역에 있는 일반 의뢰만 완료 처리할 수 있습니다.",q.CanComplete,q.CanComplete?sPrimary:null))QuestRun("world.quest.complete",q.Uid.ToString());
            }
        }
        void DrawQuestSources(Rect area) {
            bool wide=QuestSplit(area,out var list,out var detail);
            var rowsRect=QuestToolRows(list,wide,out var first,out var searchRect);
            int f=Segments(first,questSourceFilter,questSourceFilterNames);
            if(f!=questSourceFilter){questSourceFilter=f;questSourceScroll=Vector2.zero;QuestApplyFilter();}
            string q=SearchField(searchRect,questSourceSearch,"이름, ID 검색","lab.quest.source.search");
            if(q!=questSourceSearch){questSourceSearch=q;questSourceScroll=Vector2.zero;QuestApplyFilter();}

            QuestWinSource picked=null;
            foreach(var s in questSourceShown)if(s.Id==questSourceSel){picked=s;break;}
            if(picked==null&&questSourceShown.Count>0){picked=questSourceShown[0];questSourceSel=picked.Id;}
            if(picked!=null&&picked.Detail==null)picked.Detail=QuestPlain(QuestSafe(()=>picked.Row.GetText("detail",true),""));

            if(questSourceShown.Count==0)DrawQuestHint(rowsRect,IcSearch,"검색 조건에 맞는 것이 없습니다.");
            else questSourceScroll=VirtualList(rowsRect,questSourceScroll,questSourceShown.Count,S(22),(i,r)=>{
                if(i>=questSourceShown.Count)return;
                var row=questSourceShown[i];
                bool selected=row==picked;
                if(selected)Fill(r,kSel);else if(Over(r))Fill(r,kHover);
                Color ink=selected?Color.white:(Color)kText,dim=selected?(Color)questSelInk:(Color)kDim;
                Color state=row.Offers>0?(Color)kGood:row.State==1?(Color)kAccent:row.State==2?(Color)kGood:row.State==3?(Color)kWarn:dim;
                Glyph(new Rect(r.x+S(3),r.y,S(18),r.height),row.State==2?IcCheck:row.State==1?IcPlay:row.State==3?IcClock:IcBook,selected?Color.white:row.State==0?(Color)kDim:state);
                float tx=r.x+S(hasIcons?23:6),right=r.xMax-S(4);
                float tw=row.Tail.Length>0?Mathf.Min(S(70),(right-tx)*0.4f):0;
                float iw=Mathf.Min(S(96),(right-tw-tx)*0.36f);
                DrawName(new Rect(tx,r.y,right-tw-iw-tx,r.height),row.Name,sLabel,ink);
                DrawName(new Rect(right-tw-iw,r.y,iw,r.height),row.Id,questSmallRight,dim);
                if(tw>0)DrawName(new Rect(right-tw,r.y,tw,r.height),row.Tail,questSmallRight,selected?Color.white:state);
                if(Pressed(r)){questSourceSel=row.Id;questDetailScroll=Vector2.zero;}
            });
            DrawQuestSourceDetail(detail,picked);
        }
        void DrawQuestSourceDetail(Rect area,QuestWinSource s) {
            if(s==null){DrawQuestHint(area,IcBook,"원본을 고르면 종류와 기본 보상, 지금 상태가 여기에 표시됩니다.");return;}
            var row=s.Row;
            questProps.Clear();
            Color text=kText;
            questProps.Add(("현재 상태",s.StateText,s.State==1?(Color)kAccent:s.State==2?(Color)kGood:s.State==3?(Color)kWarn:(Color)kDim));
            if(s.State==1)questProps.Add(("단계",s.Phase.ToString(),text));
            questProps.Add(("그룹",string.IsNullOrEmpty(row.group)?"—":row.group,text));
            questProps.Add(("기본 보상",row.money.ToString(),text));
            questProps.Add(("최소 명성",row.minFame.ToString(),text));
            questProps.Add(("등장 확률",row.chance.ToString(),text));
            questProps.Add(("지역",string.IsNullOrEmpty(row.idZone)?"—":row.idZone,text));
            if(row.drama!=null&&row.drama.Length>0)questProps.Add(("드라마",string.Join(", ",row.drama),text));
            if(row.tags!=null&&row.tags.Length>0)questProps.Add(("태그",string.Join(", ",row.tags),text));
            bool random=row.group=="random";
            var act=QuestDetailBody(area,s.Detail,w=>DrawQuestHead(w,Icon(random?IcDoc:IcBook,random?(Color)questKindInk[2]:(Color)questKindInk[1]),s.Name,
                random?"의뢰":null,questKindBadge[2],s.Id+"  ·  "+(string.IsNullOrEmpty(row.type)?"Quest":row.type)));
            float gap=S(4),x=act.x,bw=Mathf.Min(S(140),(act.width-gap)*0.5f);
            if(s.Offers>0) {
                bool can=questRandom<QuestManager.MaxRandomQuest;
                if(QuestButton(new Rect(x,act.y,bw,RH),IcAdd,"의뢰 수락",can?QuestT("이 지역 게시판에 올라온 이 종류의 의뢰 {0}건 가운데 하나를 받습니다.",s.Offers):
                    "동시에 진행할 수 있는 의뢰 한도에 도달했습니다.",can,can?sPrimary:null)) {
                    questSel=s.OfferUid;QuestRun("world.quest.accept",s.OfferUid.ToString());
                }
                x+=bw+gap;
            }
            if(s.RunningUid>=0) {
                if(QuestButton(new Rect(x,act.y,bw,RH),IcBook,"일지에서 보기","진행 탭에서 이 퀘스트를 엽니다.",true))QuestShowInJournal(s.RunningUid);
                x+=bw+gap;
            } else if(s.Offers==0&&random) {
                if(QuestButton(new Rect(x,act.y,bw,RH),IcRefresh,"의뢰 새로 받기",questBoardHere?"아직 받지 않은 의뢰를 지우고 새 의뢰를 만듭니다.":"마을 지상층이나 거점에서만 쓸 수 있습니다.",questBoardHere))
                    QuestRun("world.quest.board");
                x+=bw+gap;
            }
            if(x==act.x) {
                const string hint="게시판에 올라온 의뢰만 여기서 받을 수 있습니다.";
                Text(act,Fit(hint,sDim,act.width),sDim);
                Tip(act,"원본에서 퀘스트를 바로 시작하는 작업은 아직 없습니다. 이 지역 게시판에 올라온 의뢰는 게시판 탭이나 이 화면에서 받을 수 있습니다.");
            }
        }
        void DrawQuestNote(Rect r) {
            Fill(r,new Color32(46,46,46,255));Fill(new Rect(r.x,r.y,r.width,1),kLine);
            Glyph(new Rect(r.x+S(2),r.y+1,S(18),r.height-1),questNoteBad?IcError:IcCheck,questNoteBad?(Color)kBad:(Color)kGood);
            var x=new Rect(r.xMax-S(19),r.y+S(2),S(16),r.height-S(3));
            float tx=r.x+S(hasIcons?21:6),tw=Mathf.Max(0,x.x-tx-S(2));
            var line=new Rect(tx,r.y+1,tw,r.height-1);
            Text(line,Fit(questNote,sSmall,tw),sSmall,questNoteBad?(Color)kBad:(Color)kText);
            Tip(line,questNote);
            Glyph(x,IcClose,Over(x)?(Color)kBright:(Color)kDim);
            if(!hasIcons)Text(x,"×",sCenter);
            if(Pressed(x))questNote=null;
        }
    }
}
