using System;
using System.IO;
using System.Reflection;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace HamElinKit {
    // Console, source-table browser and the settings page.
    public sealed partial class Lab {
        string tableId="",rowFilter="",consoleFilter="";
        FieldInfo[] tables;
        List<DataEntry> dataRows=new List<DataEntry>(),dataHits=new List<DataEntry>();
        List<KeyValuePair<string,string>> detailFields=new List<KeyValuePair<string,string>>();
        DataEntry detailEntry;
        Vector2 tableScroll,rowScroll,fieldScroll,consoleScroll;
        bool consoleFollow=true,showInfo=true,showWarn=true,showError=true;
        LogLine consolePick;
        class DataEntry {internal string Id,Label,Alias; internal SourceData.BaseRow Row;}

        void ClearCatalog(){ClosePopup();tableId="";dataRows.Clear();dataHits.Clear();detailEntry=null;detailFields.Clear();}
        void RegisterDiagnostics() {
            Page("데이터·진단","tables","게임 데이터","실제 로드된 소스 테이블에서 표시명, ID와 원시 필드를 검사합니다.");
            Page("데이터·진단","mods","설정·모드","단축키와 화면 배율을 바꾸고 활성 패키지를 확인합니다.",DrawMods);
            Cmd("mods","lab.selftest","자가 진단","게임 버전, 게임 코드 연결, 목록과 그림 로딩을 점검합니다. 게임이 업데이트된 뒤 가장 먼저 실행하세요.",false,a=>SelfTest());
            commands["lab.selftest"].Hidden=true; // shown through its own panel in DrawMods
        }
        // Run-time counterpart of scripts/ApiCheck.ps1: checks what only a running game can show.
        // Keep the "문제 N건" summary line; the QA harness and scripts/docs/game-update.md rely on it.
        string SelfTest() {
            var lines=new List<string>();int problems=0;
            void Bad(string text){problems++;lines.Add("[문제] "+text);}
            void Ok(string text){lines.Add("[정상] "+text);}
            if(HamShared.HamMod.BuiltForRunningGame)Ok("게임 빌드 일치 · "+BuildInfo.GameVersionText+" · 도구 빌드 "+BuildInfo.BuiltAt);
            else Bad("게임 빌드 불일치 · 도구는 "+BuildInfo.GameVersionText+" 기준, 지금 게임은 "+EClass.core.version.GetText());
            if(patchProblems.Count==0)Ok("입력 연결 "+patchCount+"곳");
            else foreach(string p in patchProblems)Bad("입력 연결 실패 · "+p);
            if(SandboxGuard.InstallError==null)Ok("세이브 격리 연결");else Bad("세이브 격리 연결 실패 · "+SandboxGuard.InstallError);
            int listed=0;
            foreach(var pair in catalogs) {
                try { listed+=pair.Value().Count(); }
                catch(Exception ex) { Bad("목록 "+pair.Key+" · "+ex.GetBaseException().Message); }
            }
            Ok("검색 목록 "+catalogs.Count+"개 · 항목 "+listed+"개");
            foreach(var kind in assetKinds) {
                if(!LoadKind(kind)){Bad("에셋 "+kind.Title+" 목록을 만들지 못했습니다");continue;}
                if(kind.All.Count==0){Bad("에셋 "+kind.Title+" 0개");continue;}
                if(kind.Id=="effect"||kind.Id=="sound"){Ok("에셋 "+kind.Title+" "+kind.All.Count+"개");continue;}
                int sample=Math.Min(40,kind.All.Count),pictures=0;
                for(int i=0;i<sample;i++){var t=BuildThumb(kind.Id,kind.All[i*kind.All.Count/sample].Id);if(t.Sprite)pictures++;}
                if(pictures==0)Bad("에셋 "+kind.Title+" 그림을 하나도 불러오지 못했습니다 ("+sample+"개 표본)");
                else Ok("에셋 "+kind.Title+" "+kind.All.Count+"개 · 그림 "+pictures+"/"+sample);
            }
            try {
                var elements=EClass.sources.elements.map;
                int main=Enumerable.Range(70,10).Count(id=>elements.ContainsKey(id)&&elements[id].isAttribute);
                if(main==10)Ok("주요 능력치 ID 70~79");else Bad("주요 능력치 ID 70~79 가운데 "+main+"개만 능력치입니다 (인스펙터 능력치 구분)");
                if(elements.ContainsKey(SKILL.eleFire)&&elements.ContainsKey(SKILL.eleCat))Ok("피해 속성 범위 "+SKILL.eleFire+"~"+SKILL.eleCat);else Bad("피해 속성 ID 범위가 바뀌었습니다");
            } catch(Exception ex) { Bad("능력 데이터 · "+ex.Message); }
            try {
                int profiles=Resources.LoadAll<SceneProfile>("Scene/Profile").Length,lights=Resources.LoadAll<SceneLightProfile>("Scene/Profile/Light").Length;
                if(profiles>0&&lights>0)Ok("장면 프로필 "+profiles+"개 · 조명 "+lights+"개");else Bad("장면 프로필 경로(Scene/Profile)에서 자산을 찾지 못했습니다");
            } catch(Exception ex) { Bad("장면 프로필 · "+ex.Message); }
            try {
                int step=Math.Max(1,RenderSoundPaths.Length/20),found=0,tried=0;
                for(int i=0;i<RenderSoundPaths.Length;i+=step){tried++;if(Resources.Load<SoundData>("Media/Sound/"+RenderSoundPaths[i]))found++;}
                if(found==tried)Ok("소리 경로 표본 "+found+"/"+tried);else Bad("소리 경로 표본 "+found+"/"+tried+" · src/RenderIndex.cs의 목록이 게임과 어긋났습니다");
            } catch(Exception ex) { Bad("소리 경로 · "+ex.Message); }
            try {
                var screen=EClass.screen;
                if(screen!=null&&screen.guide&&screen.guide.passGuideFloor!=null&&!guideBroken)Ok("칸 강조 표시");else Bad("칸 강조 표시(ScreenGuide.passGuideFloor)를 쓸 수 없습니다");
                var grading=EClass.scene.camSupport.grading;
                if(grading&&grading.material&&grading.material.HasProperty("_Brightness")&&grading.material.HasProperty("_Saturation"))Ok("후처리 재질 속성");
                else Bad("후처리 재질에 _Brightness/_Saturation 속성이 없습니다 (장면 미리보기)");
            } catch(Exception ex) { Bad("화면 연결 · "+ex.Message); }
            lines.Insert(0,problems==0?"문제 없음":"문제 "+problems+"건");
            return string.Join("\n",lines);
        }
        string[] ActiveModules()=>EClass.core.mods.packages.Where(p=>p.activated).Select(p=>p.id+"  "+p.version).ToArray();
        void DrawMods() {
            if(Fold("set.key","단축키와 화면",IcGear)) {
                ReadRow("열고 닫기",menuKey==KeyCode.BackQuote?"백틱 (`)  ·  Esc 아래 키":menuKey==KeyCode.None?"메뉴 버튼만":menuKey.ToString());
                ButtonRow((IcSwap,"키 직접 지정","게임 설정과 다른 모드에서 사용하지 않는 키를 누르세요.",()=>PickBinding(),0,true));
                var scales=new[]{0f,1f,1.25f,1.5f,1.75f,2f};
                int at=Mathf.Max(0,Array.IndexOf(scales,prefs.Scale));
                int next=DropRow("화면 배율",at,scales.Select(v=>v==0?"자동 ("+Mathf.RoundToInt(AutoScale()*100)+"%)":Mathf.RoundToInt(v*100)+"%").ToArray());
                if(next!=at){prefs.Scale=scales[next];MarkPrefs();}
                ButtonRow((IcRefresh,"도크 배치 초기화","분리된 탭을 원래 위치로 보내고 왼쪽 인스펙터 배치를 복원합니다.",ResetDockLayout,0,true));
            }
            if(Fold("set.diag","게임 버전과 자가 진단",IcBug)) {
                ReadRow("빌드 기준",BuildInfo.GameVersionText+"   ·   "+BuildInfo.BuiltAt,buildWarning!=null?(Color)kWarn:(Color)kText,"이 도구를 컴파일할 때 설치돼 있던 게임 버전과 빌드 시각입니다.");
                ReadRow("지금 게임",EClass.core.version.GetText(),buildWarning!=null?(Color)kWarn:(Color)kGood);
                var test=commands["lab.selftest"];
                ButtonRow((IcPlay,"자가 진단 실행","게임 코드 연결, 목록, 그림 로딩을 점검합니다. 게임이 업데이트된 뒤 가장 먼저 눌러 보세요.",()=>Submit(test),1,WorldReady));
                if(!string.IsNullOrEmpty(test.Result)) {
                    bool clean=test.Result.StartsWith("문제 없음",StringComparison.Ordinal);
                    Help(test.Result,clean?IcCheck:IcWarn,clean?(Color)kGood:(Color)kWarn);
                } else if(!WorldReady)Hint("세이브를 불러온 뒤 실행할 수 있습니다.");
            }
            if(Fold("set.mods","활성 패키지",IcPuzzle,false)) foreach(string m in ActiveModules())ReadRow(m.Split(' ')[0],m.Substring(m.IndexOf(' ')).Trim());
        }

        // ── console ──
        void DrawConsole(Rect body) {
            bool narrow=body.width<S(440);
            var tb=new Rect(body.x,body.y,body.width,S(narrow?51:26));
            Fill(tb,new Color32(52,52,52,255));Fill(new Rect(tb.x,tb.yMax-1,tb.width,1),new Color32(38,38,38,255));
            float x=tb.x+S(5),y=tb.y+S(3);
            if(Button(new Rect(x,y,S(52),RH),"지우기")){console.Clear();consolePick=null;}
            x+=S(58);
            int info=0,warn=0,err=0;
            foreach(var l in console){if(l.Kind==1)warn++;else if(l.Kind==2)err++;else info++;}
            showInfo=FilterToggle(ref x,y,IcInfo,narrow?"기록":"기록 "+info,showInfo,kText);
            showWarn=FilterToggle(ref x,y,IcWarn,narrow?"경고":"경고 "+warn,showWarn,kWarn);
            showError=FilterToggle(ref x,y,IcError,narrow?"오류":"오류 "+err,showError,kBad);
            if(narrow){x=tb.x;y+=S(25);}
            consoleFilter=SearchField(new Rect(x+S(6),y,Mathf.Max(S(80),tb.xMax-x-S(12)),RH),consoleFilter,"기록 검색","lab.console.search");
            string f=consoleFilter.Trim();
            var lines=console.Where(l=>(l.Kind==1?showWarn:l.Kind==2?showError:showInfo)&&(f.Length==0||Matches(l.Text,f))).ToList();
            float detailH=consolePick!=null?Mathf.Min(S(84),body.height*0.4f):0;
            var list=new Rect(body.x,tb.yMax,body.width,body.height-tb.height-detailH);
            float rh=S(19);
            if(consoleFollow&&Event.current.type==EventType.Repaint){consoleScroll.y=Mathf.Max(0,lines.Count*rh-list.height);consoleFollow=false;}
            consoleScroll=VirtualList(list,consoleScroll,lines.Count,rh,(i,r)=>{
                var l=lines[i];
                if(ReferenceEquals(l,consolePick))Fill(r,kSel);else if(Over(r))Fill(r,kHover);else if(i%2==1)Fill(r,new Color32(53,53,53,255));
                Glyph(new Rect(r.x+S(3),r.y,S(18),r.height),l.Kind==1?IcWarn:l.Kind==2?IcError:IcInfo,l.Kind==1?(Color)kWarn:l.Kind==2?(Color)kBad:(Color)new Color32(140,150,160,255));
                float tx=r.x+S(hasIcons?22:4);
                Text(new Rect(tx,r.y,S(54),r.height),l.Time,sSmall);
                float cw=l.Count>1?TextWidth(l.Count.ToString(),sBadge)+S(4):0;
                Text(new Rect(tx+S(54),r.y,r.xMax-tx-S(60)-cw,r.height),Fit(Short(l.Text,500),sLabel,r.xMax-tx-S(60)-cw),sLabel,l.Kind==2?(Color)new Color32(255,170,160,255):(Color)kText);
                if(l.Count>1)Badge(new Rect(r.xMax-cw-S(6),r.y+S(3),cw,r.height-S(6)),l.Count.ToString(),new Color32(96,96,96,255));
                if(Pressed(r))consolePick=ReferenceEquals(consolePick,l)?null:l;
            });
            if(consolePick==null)return;
            var detail=new Rect(body.x,list.yMax,body.width,detailH);
            Fill(detail,new Color32(46,46,46,255));Fill(new Rect(detail.x,detail.y,detail.width,1),kLine);
            string full=KitText.Display(consolePick.Text)+(string.IsNullOrEmpty(consolePick.Trace)?"":"\n"+consolePick.Trace);
            var st=new GUIStyle(sWrap){fontSize=Mathf.Max(9,F-1)};
            var copy=new Rect(detail.xMax-S(60),detail.y+S(4),S(52),RH);
            float h=st.CalcHeight(new GUIContent(full),detail.width-S(84));
            fieldScroll=UnityEngine.GUI.BeginScrollView(new Rect(detail.x,detail.y+1,detail.width-S(66),detail.height-1),fieldScroll,new Rect(0,0,detail.width-S(84),h+S(8)));
            UnityEngine.GUI.Label(new Rect(S(6),S(4),detail.width-S(84),h),full,st);
            UnityEngine.GUI.EndScrollView();
            if(Button(copy,"복사")){GUIUtility.systemCopyBuffer=full;Note("기록을 복사했습니다.");}
        }
        bool FilterToggle(ref float x,float y,string icon,string text,bool on,Color tint) {
            float w=TextWidth(text,sLabel)+S(hasIcons?24:10);
            var r=new Rect(x,y,w,RH);
            if(UnityEngine.GUI.Button(r,"",on?sMiniOn:sMini))on=!on;
            Glyph(new Rect(r.x+S(2),r.y,S(18),RH),icon,tint);
            Text(new Rect(r.x+S(hasIcons?20:5),r.y,w,RH),text,sLabel,on?Color.white:(Color)kDim);
            x+=w+S(3);
            return on;
        }

        // ── source tables ──
        void SelectTable(FieldInfo f) {
            var t=f.GetValue(EClass.sources); var rows=t?.GetType().GetField("rows")?.GetValue(t) as IEnumerable;
            dataRows=new List<DataEntry>(); rowFilter="";detailEntry=null;detailFields.Clear();tableId=f.Name;rowScroll=Vector2.zero;
            if(rows!=null)foreach(var raw in rows) {
                var row=raw as SourceData.BaseRow;if(row==null)continue;
                var fields=row.GetRowFields();
                string Key(string k)=>fields.TryGetValue(k,out var field)?Convert.ToString(field.GetValue(row)):"";
                string label;
                try { label=row.GetText(); } catch(Exception) { label=""; }
                dataRows.Add(new DataEntry{Id=Key("id"),Alias=Key("alias"),Label=label,Row=row});
            }
            dataHits=dataRows;
        }
        void SelectRow(DataEntry entry) {
            detailEntry=entry;detailFields.Clear();fieldScroll=Vector2.zero;
            foreach(var pair in entry.Row.GetRowFields().OrderBy(x=>x.Key)) {
                var v=pair.Value.GetValue(entry.Row);if(v==null)continue;
                var a=v as Array;string val=a!=null?string.Join(", ",a.Cast<object>().Select(Convert.ToString).Take(60)):Convert.ToString(v);
                if(!string.IsNullOrEmpty(val))detailFields.Add(new KeyValuePair<string,string>(pair.Key,val));
            }
        }
        void DrawTables(Rect body) {
            if(!EClass.core.sources||!EClass.sources.initialized){Text(new Rect(body.x+S(10),body.y+S(8),body.width,RH),"데이터를 불러오는 중입니다.",sDim);return;}
            if(tables==null) tables=typeof(SourceManager).GetFields(BindingFlags.Instance|BindingFlags.Public)
                .Where(f=>typeof(SourceData).IsAssignableFrom(f.FieldType) && f.FieldType.GetField("rows")!=null).OrderBy(f=>f.Name).ToArray();
            if(tableId.Length==0&&tables.Length>0)SelectTable(tables.FirstOrDefault(t=>t.Name=="things")??tables[0]);
            float tw=Mathf.Min(S(128),body.width*.28f),rh=S(19);
            var col=new Rect(body.x,body.y,tw,body.height);
            Fill(col,new Color32(49,49,49,255));Fill(new Rect(col.xMax-1,col.y,1,col.height),kLine);
            tableScroll=VirtualList(new Rect(col.x,col.y+S(2),tw-1,col.height-S(2)),tableScroll,tables.Length,rh,(i,r)=>{
                var f=tables[i];bool on=f.Name==tableId;
                if(on)Fill(r,kSel);else if(Over(r))Fill(r,kHover);
                Glyph(new Rect(r.x+S(3),r.y,S(16),r.height),IcTable,on?Color.white:(Color)kDim);
                Text(new Rect(r.x+S(hasIcons?21:5),r.y,r.width-S(24),r.height),Fit(f.Name,sLabel,r.width-S(24)),sLabel,on?Color.white:(Color)kText);
                if(Pressed(r)&&!on)SelectTable(f);
            });
            float dw=detailEntry!=null?Mathf.Min(S(360),(body.width-tw)*0.46f):0;
            var mid=new Rect(col.xMax,body.y,body.width-tw-dw,body.height);
            var tb=new Rect(mid.x,mid.y,mid.width,S(26));
            Fill(tb,new Color32(52,52,52,255));Fill(new Rect(tb.x,tb.yMax-1,tb.width,1),new Color32(38,38,38,255));
            string count=dataHits.Count+"행";float cw=TextWidth(count,sSmall)+S(8);
            Text(new Rect(tb.xMax-cw,tb.y+S(3),cw,RH),count,sSmall);
            string q=SearchField(new Rect(tb.x+S(5),tb.y+S(3),tb.width-cw-S(12),RH),rowFilter,tableId+" 검색  ·  ID, 이름, 별칭","lab.table.search");
            if(q!=rowFilter){rowFilter=q;rowScroll=Vector2.zero;string f=q.Trim();dataHits=f.Length==0?dataRows:dataRows.Where(r=>Matches(r.Id,f)||Matches(r.Label,f)||Matches(r.Alias,f)).ToList();}
            rowScroll=VirtualList(new Rect(mid.x,tb.yMax,mid.width,mid.height-tb.height),rowScroll,dataHits.Count,rh,(i,r)=>{
                var v=dataHits[i];bool on=ReferenceEquals(v,detailEntry);
                if(on)Fill(r,kSel);else if(Over(r))Fill(r,kHover);else if(i%2==1)Fill(r,new Color32(53,53,53,255));
                float x=r.x+S(6),w=r.width-S(12);
                if(v.Row is RenderRow render){DrawThumb(new Rect(x,r.y+1,rh-2,rh-2),RowThumb(render));x+=rh+S(3);w-=rh+S(3);}
                Text(new Rect(x,r.y,w*0.3f,rh),Fit(v.Id,sSmall,w*0.3f),sSmall,on?Color.white:(Color)new Color32(170,170,170,255));
                Text(new Rect(x+w*0.3f,r.y,w*0.45f,rh),Fit(v.Label,sLabel,w*0.45f),sLabel,on?Color.white:(Color)kText);
                Text(new Rect(x+w*0.75f,r.y,w*0.25f,rh),Fit(v.Alias,sSmall,w*0.25f),sSmall);
                if(Pressed(r)){if(on){detailEntry=null;}else SelectRow(v);}
            });
            if(detailEntry==null)return;
            var det=new Rect(mid.xMax,body.y,dw,body.height);
            Fill(det,new Color32(49,49,49,255));Fill(new Rect(det.x,det.y,1,det.height),kLine);
            var head=new Rect(det.x+1,det.y,det.width-1,S(26));
            Fill(head,new Color32(60,60,60,255));
            Text(new Rect(head.x+S(6),head.y,head.width-S(34),head.height),Fit(detailEntry.Label+"   "+detailEntry.Id,sBold,head.width-S(34)),sBold);
            if(IconButton(new Rect(head.xMax-S(26),head.y+S(2),S(24),head.height-S(4)),IcClose,"×","닫기")){detailEntry=null;return;}
            fieldScroll=VirtualList(new Rect(det.x+1,head.yMax,det.width-1,det.height-head.height),fieldScroll,detailFields.Count,rh,(i,r)=>{
                var pair=detailFields[i];
                if(Over(r))Fill(r,kHover);
                float kw=Mathf.Min(S(110),r.width*0.36f);
                Text(new Rect(r.x+S(6),r.y,kw,rh),Fit(pair.Key,sDim,kw),sDim);
                Text(new Rect(r.x+S(8)+kw,r.y,r.width-kw-S(12),rh),Fit(pair.Value,sLabel,r.width-kw-S(12)),sLabel);
                Tip(r,pair.Key+"\n"+Short(pair.Value,600)+"\n클릭: 값 복사");
                if(Pressed(r)){GUIUtility.systemCopyBuffer=pair.Value;Note("복사  "+pair.Key);}
            });
        }
    }
}
