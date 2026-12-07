using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using Ionic.Zip;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using UnityEngine;

namespace HamElinKit {
    // Hidden medals. Template maps place "medal" things with the hidden flag; waiting next to one
    // (ActWait.SearchMedal) reveals it. When a template map is rebuilt the game keeps a medal only
    // if the old map still had it, so the hidden medals left in a map are the ones still to find.
    //
    // Only the active map is a live object. Every other visited zone keeps its map in the save
    // folder after each save (Zone._OnBeforeSave), and loading another Map object would replace
    // the game's static map references, so those maps are read and edited as JSON files instead.
    // Zones never visited have no map yet. Their template is read to list the medals, but they
    // are not collected: the game builds the map from the template on the first visit.
    public sealed partial class Lab {
        const string MedalPage="editor.cheats.medals";
        const string MedalId="medal";
        const int HiddenFlag=1<<9; // Card.isHidden is bit 9 of _bits1 (Card "A"[0], SerializedCards.Data ints[13])
        sealed class MedalSite { internal Zone Zone; internal string Name; internal int Count; internal bool Visited; }
        sealed class MedalEdit { internal Zone Zone; internal string Path, Text; internal bool Compressed; internal int Count; }
        readonly List<MedalSite> medalSites=new List<MedalSite>();
        readonly Dictionary<string,(DateTime stamp,int count)> templateMedals=new Dictionary<string,(DateTime,int)>(StringComparer.OrdinalIgnoreCase);
        Game medalGame;
        bool medalScanned;
        int medalsHere,medalSkipped;
        string medalScanTime;

        void RegisterCheatMedals() {
            Cmd(MedalPage,"cheat.medal.here","이 지역 메달 줍기","현재 지도에 숨겨진 메달을 모두 찾아 가방에 넣습니다. 메달 옆에서 기다려 찾는 것과 같은 메달입니다.",true,a=>{
                if(EClass._zone.IsRegion)throw CtError("지역 지도에서 사용하세요.");
                if(EClass._zone.IsUserZone)throw CtError("사용자 지도에는 숨겨진 메달이 없습니다.");
                int got=PickMedals(HiddenMedals(EClass._map.things),out int dropped);
                RefreshMedalList();
                if(got==0)return EClass._zone.NameWithLevel+" · 남은 숨겨진 메달 없음";
                return EClass._zone.NameWithLevel+" · 메달 획득 "+got+(dropped>0?" · 가방이 가득 차 발밑에 둠 "+dropped:"");
            });
            Cmd(MedalPage,"cheat.medal.all","모든 지역 메달 줍기","게임을 저장한 뒤 현재 지도와 방문한 모든 지역에 숨겨진 메달을 가방에 넣고 다시 저장합니다. 방문하지 않은 지역은 목록에만 나옵니다.",true,a=>CollectAllMedals());
            Cmd(MedalPage,"cheat.medal.list","메달이 남은 지역","숨겨진 메달이 남은 지역과 개수를 찾아 메달 분류에 목록으로 보여 줍니다. 세이브는 바뀌지 않습니다.",false,a=>{
                ScanMedals();
                return MedalListSummary();
            });
        }

        static List<Thing> HiddenMedals(IEnumerable<Thing> things)=>things.Where(t=>t!=null&&t.id==MedalId&&t.isHidden&&!t.isDestroyed).ToList();
        static int MedalNum(int num)=>num>0?num:1;

        // Moves medals lying on the active map into the player's inventory, as a pickup would.
        static int PickMedals(List<Thing> medals,out int dropped) {
            int got=0;dropped=0;
            foreach(var t in medals) {
                int n=MedalNum(t.Num);
                t.SetHidden(false);
                var kept=EClass.pc.Pick(t,false);
                if(kept!=null&&kept.parent==EClass._zone)dropped+=n;
                got+=n;
            }
            if(got>0)EClass.pc.PlaySound(MedalId);
            return got;
        }

        string CollectAllMedals() {
            CheckSwitchState(EClass.game,false);
            // The save writes every other loaded map to its file and unloads it, so after this
            // point the files hold the current state of every zone except the active one.
            if(!EClass.game.Save(false,true))throw new IOException("게임 저장에 실패해 메달을 줍지 않았습니다.");
            var edits=new List<MedalEdit>();
            int unreadable=0;
            foreach(var z in MedalZones()) {
                if(z==EClass._zone||!z.isGenerated)continue;
                if(z.map!=null){unreadable++;continue;}
                try{var e=PlanMedalEdit(z);if(e!=null)edits.Add(e);}
                catch(Exception ex){unreadable++;Logger.LogWarning("메달 지도 읽기 실패 "+z.NameWithLevel+" · "+ex.GetBaseException().Message);}
            }
            int here=EClass._zone.IsUserZone?0:PickMedals(HiddenMedals(EClass._map.things),out _);
            int away=edits.Sum(e=>e.Count);
            if(away>0)EClass.pc.Pick(ThingGen.Create(MedalId).SetNum(away),false);
            // Save the inventory before the map files lose their medals. If anything stops in
            // between, the player keeps both copies instead of losing them.
            if(!EClass.game.Save(false,true))throw new IOException("메달을 넣은 뒤 저장하지 못했습니다. 다른 지역의 지도 파일은 바꾸지 않았습니다.");
            int written=0,failed=0;
            foreach(var e in edits) {
                try{WriteMedalEdit(e);written++;}
                catch(Exception ex){failed++;Logger.LogWarning("메달 지도 쓰기 실패 "+e.Zone.NameWithLevel+" · "+ex.GetBaseException().Message);}
            }
            RefreshMedalList(true);
            int unvisited=medalSites.Where(s=>!s.Visited).Sum(s=>s.Count);
            var line=new StringBuilder("메달 획득 "+(here+away)+" · 이 지역 "+here+" · 방문한 다른 지역 "+away);
            if(failed>0)line.Append(" · 지도 파일 쓰기 실패 "+failed);
            if(unreadable>0)line.Append(" · 읽지 못한 지역 "+unreadable);
            if(unvisited>0)line.Append("\n방문하지 않은 지역의 메달 "+unvisited+" · 처음 방문하면 지도에 놓입니다.");
            return line.ToString();
        }

        IEnumerable<Zone> MedalZones()=>EClass.game.spatials.Zones.Where(z=>z!=null&&!z.destryoed&&!z.IsRegion&&!z.IsUserZone&&!z.IsInstance);

        // Reads a zone's saved map and prepares the same file without its hidden medals.
        static MedalEdit PlanMedalEdit(Zone z) {
            string path=z.pathSave+"map";
            if(!File.Exists(path))return null;
            bool compressed=IO.IsCompressed(path);
            string text=compressed?IO.Decompress(path):File.ReadAllText(path);
            if(text.IndexOf("\""+MedalId+"\"",StringComparison.Ordinal)<0)return null;
            var root=ParseJson(text);
            var things=root["things"] as JArray;
            if(things==null)return null;
            var medals=things.OfType<JObject>().Where(IsHiddenMedalCard).ToList();
            if(medals.Count==0)return null;
            // The map file keeps object references. If anything else points into a medal, leave the map alone.
            var ids=new HashSet<string>(medals.SelectMany(m=>m.DescendantsAndSelf().OfType<JObject>()).Select(o=>(string)o["$id"]).Where(id=>id!=null));
            if(ids.Count>0&&root.Descendants().OfType<JProperty>().Any(p=>p.Name=="$ref"&&ids.Contains((string)p.Value)))
                throw new InvalidDataException("다른 데이터가 메달을 참조합니다.");
            int count=medals.Sum(m=>MedalNum(IntAt(m["A"] as JArray,6)));
            foreach(var m in medals)m.Remove();
            return new MedalEdit{Zone=z,Path=path,Compressed=compressed,Count=count,Text=root.ToString(Formatting.Indented)};
        }

        static void WriteMedalEdit(MedalEdit e) {
            string temp=e.Path+".kit";
            if(e.Compressed)IO.Compress(temp,e.Text);else File.WriteAllText(temp,e.Text);
            File.Copy(temp,e.Path,true);
            File.Delete(temp);
        }

        static JObject ParseJson(string text) {
            using(var reader=new JsonTextReader(new StringReader(text)){DateParseHandling=DateParseHandling.None})
                return JObject.Load(reader);
        }
        static int IntAt(JArray a,int i)=>a!=null&&a.Count>i&&a[i].Type==JTokenType.Integer?(int)a[i]:0;
        static bool IsHiddenMedalCard(JObject o)=>(string)o["B"]==MedalId&&(IntAt(o["A"] as JArray,0)&HiddenFlag)!=0;

        int SavedMedals(Zone z) {
            var e=PlanMedalEdit(z);
            return e?.Count??0;
        }

        // The template the game would use the first time it builds this zone (Zone.Activate).
        static string MedalTemplate(Zone z) {
            string id=z.idExport;
            bool named=!string.IsNullOrEmpty(id);
            if(named&&File.Exists(z.pathExport))return z.pathExport;
            if(!named&&!(z.source?.tag?.Contains("addMap")??false))return null;
            foreach(string rel in new[]{"Maps/"+id+".z","Maps/"+z.ZoneFullName+".z","Map/"+id+".z","Map/"+z.ZoneFullName+".z"}) {
                var file=PackageIterator.GetFiles(rel).LastOrDefault();
                if(file!=null)return file.FullName;
            }
            return null;
        }

        int TemplateMedals(string path) {
            var stamp=File.GetLastWriteTimeUtc(path);
            if(templateMedals.TryGetValue(path,out var hit)&&hit.stamp==stamp)return hit.count;
            int count=0;
            using(var zip=ZipFile.Read(path)) {
                var entry=zip["export"];
                if(entry!=null) {
                    byte[] bytes;
                    using(var ms=new MemoryStream()){entry.Extract(ms);bytes=ms.ToArray();}
                    var cards=ParseJson(DecodeExport(bytes))["serializedCards"]?["cards"] as JArray;
                    if(cards!=null)foreach(var c in cards.OfType<JObject>()) {
                        var strs=c["strs"] as JArray;
                        if(strs!=null&&strs.Count>0&&(string)strs[0]==MedalId&&(IntAt(c["ints"] as JArray,13)&HiddenFlag)!=0)count++;
                    }
                }
            }
            templateMedals[path]=(stamp,count);
            return count;
        }

        // IO.Compress writes LZ4; uncompressed exports start with JSON text (see IO.IsCompressed).
        static string DecodeExport(byte[] bytes) {
            foreach(byte b in bytes) {
                if(b==9||b==10||b==13||b==32||b==0xEF||b==0xBB||b==0xBF)continue;
                if(b=='{'||b=='[')return Encoding.UTF8.GetString(bytes);
                break;
            }
            using(var lz=new LZ4.LZ4Stream(new MemoryStream(bytes),LZ4.LZ4StreamMode.Decompress))
            using(var reader=new StreamReader(lz))return reader.ReadToEnd();
        }

        void ScanMedals() {
            medalSites.Clear();medalSkipped=0;
            foreach(var z in MedalZones()) {
                int count;bool visited=z.isGenerated;
                try {
                    if(z==EClass._zone||z.map!=null)count=HiddenMedals(z.map.things).Sum(t=>MedalNum(t.Num));
                    else if(visited)count=SavedMedals(z);
                    else{string template=MedalTemplate(z);count=template==null?0:TemplateMedals(template);}
                } catch(Exception ex) {
                    medalSkipped++;Logger.LogWarning("메달 지역 확인 실패 "+z.NameWithLevel+" · "+ex.GetBaseException().Message);continue;
                }
                if(count>0)medalSites.Add(new MedalSite{Zone=z,Name=z.NameWithLevel,Count=count,Visited=visited});
            }
            medalSites.Sort((a,b)=>a.Visited!=b.Visited?(a.Visited?-1:1):b.Count!=a.Count?b.Count-a.Count:string.CompareOrdinal(a.Name,b.Name));
            medalScanned=true;medalGame=EClass.game;medalScanTime=DateTime.Now.ToString("HH:mm");
        }
        void RefreshMedalList(bool always=false){if(always||medalScanned)ScanMedals();}

        string MedalListSummary() {
            if(medalSites.Count==0)return "숨겨진 메달이 남은 지역 없음"+(medalSkipped>0?" · 확인하지 못한 지역 "+medalSkipped:"");
            var line=new StringBuilder("메달이 남은 지역 "+medalSites.Count+" · 메달 "+medalSites.Sum(s=>s.Count)+" · 방문한 지역 "+medalSites.Count(s=>s.Visited));
            if(medalSkipped>0)line.Append(" · 확인하지 못한 지역 "+medalSkipped);
            var top=medalSites.Take(8).Select(s=>s.Name+" "+s.Count).ToArray();
            line.Append("\n"+string.Join(", ",top)+(medalSites.Count>top.Length?" …":""));
            return line.ToString();
        }

        void MedalTick() {
            if(medalGame!=null&&!ReferenceEquals(medalGame,EClass.game)){medalSites.Clear();medalScanned=false;medalGame=null;}
            medalsHere=visible&&WorldReady&&!EClass._zone.IsRegion&&!EClass._zone.IsUserZone?HiddenMedals(EClass._map.things).Sum(t=>MedalNum(t.Num)):0;
        }

        void ConfirmAllMedals() {
            OpenDialog("모든 지역 메달 줍기","게임을 저장한 뒤 현재 지도와 방문한 지역의 지도 파일에서 숨겨진 메달을 꺼내 가방에 넣고, 다시 저장합니다.\n방문하지 않은 지역은 아직 지도가 없어 목록에만 표시합니다.",
                new MenuItem(IcSearch,"저장하고 줍기",()=>{if(WorldReady)Do("cheat.medal.all");}){Checked=true},
                new MenuItem(null,"취소",null));
        }

        void DrawCheatMedals(bool local) {
            Hint("지역마다 숨겨진 메달이 있습니다. 게임에서는 메달이 있는 칸에서 기다리면 찾습니다.");
            ReadRow("현재 지역",EClass._zone.IsUserZone?"사용자 지도 · 메달 없음":medalsHere>0?string.Format(KitText.Display("숨겨진 메달 {0}개"),medalsHere):"남은 메달 없음",
                medalsHere>0?(Color?)(Color)kWarn:null);
            ButtonFlow(cheatWidth,(IcSearch,medalsHere>0?string.Format(KitText.Display("이 지역 메달 줍기 ({0})"),medalsHere):"이 지역 메달 줍기",
                    "현재 지도에 숨겨진 메달을 가방에 넣습니다.",()=>Do("cheat.medal.here"),medalsHere>0?1:0,local&&medalsHere>0),
                (IcWorld,"모든 지역 메달 줍기…","게임을 저장한 뒤 방문한 모든 지역의 숨겨진 메달을 가방에 넣습니다.",ConfirmAllMedals,0,true));
            ButtonFlow(cheatWidth,(IcRefresh,medalScanned?"목록 새로 고침":"남은 지역 찾기","숨겨진 메달이 남은 지역을 찾습니다. 지역이 많으면 몇 초 걸립니다.",()=>Do("cheat.medal.list"),0,true));
            if(!medalScanned)return;
            int total=medalSites.Sum(s=>s.Count);
            SectionLabel(medalSites.Count==0?"메달이 남은 지역 없음":string.Format(KitText.Display("메달이 남은 지역 {0}곳 · {1}개"),medalSites.Count,total));
            if(medalScanTime!=null)Hint(string.Format(KitText.Display("{0}에 확인함. 방문하지 않은 지역은 흐리게 표시합니다."),medalScanTime));
            foreach(var s in medalSites)MedalRow(s);
        }

        void MedalRow(MedalSite s) {
            var row=RowRect(RH);
            if(Over(row))Fill(row,kHover);
            var z=s.Zone;
            bool here=z==EClass._zone;
            bool travel=!here&&!z.destryoed&&z.id!="somewhere"&&!z.IsClosed&&!z.IsInstance;
            float bw=S(46);
            var go=new Rect(row.xMax-bw-S(4),row.y+1,bw,RH);
            var count=new Rect(go.x-S(40),row.y+1,S(36),RH);
            Color tint=s.Visited?(Color)kText:(Color)kDim;
            Glyph(new Rect(row.x+S(4),row.y+1,S(16),RH),here?IcPin:s.Visited?IcMap:IcEye,here?(Color)kAccent:tint);
            var name=new Rect(row.x+S(hasIcons?22:6),row.y+1,count.x-row.x-S(hasIcons?24:8),RH);
            // Zone names follow the game language, which may have changed since the scan.
            string label=z.NameWithLevel;
            DrawName(name,label,sLabel,tint);
            Text(count,s.Count.ToString(),sRight,s.Visited?(Color)kWarn:(Color)kDim);
            Tip(new Rect(row.x,row.y,go.x-row.x,row.height),label+"\n"+(here?KitText.Display("지금 있는 지역입니다."):s.Visited?KitText.Display("방문한 지역입니다. 그 지역에서 기다리거나 모든 지역 메달 줍기로 주울 수 있습니다."):
                KitText.Display("아직 방문하지 않았습니다. 처음 방문할 때 지도가 만들어지며 메달도 함께 놓입니다.")));
            UnityEngine.GUI.enabled=travel&&WorldReady&&!running;
            if(IconTextButton(go,IcRight,"가기",travel?"이 지역으로 이동합니다. 게임의 지역 전환 규칙이 적용됩니다.":"이 지역으로는 바로 이동할 수 없습니다.",sMini))Do("world.zone.travel",z.uid.ToString());
            UnityEngine.GUI.enabled=true;
        }
    }
}
