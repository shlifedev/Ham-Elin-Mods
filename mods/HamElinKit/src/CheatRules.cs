using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using UnityEngine;

namespace HamElinKit {
    // Rule switches the game itself reads from CoreDebug (EClass.debug). They live on the core
    // object, not in the save, so they would stay on after loading another save. The kit remembers
    // which ones it turned on and turns them off again whenever the game object changes.
    // Fields are looked up by name so a renamed switch disables one row instead of the whole tab.
    public sealed partial class Lab {
        sealed class CheatRule {
            internal readonly string Field, Group, Icon, Label, Detail;
            internal readonly bool Log;
            internal FieldInfo Info;
            internal bool Looked;
            internal CheatRule(string field,string group,string icon,string label,string detail,bool log=false) {
                Field=field;Group=group;Icon=icon;Label=label;Detail=detail;Log=log;
            }
        }
        sealed class CheatPreset {
            internal readonly string Id, Icon, Label, Detail;
            internal readonly string[] Fields;
            internal CheatPreset(string id,string icon,string label,string detail,params string[] fields) {
                Id=id;Icon=icon;Label=label;Detail=detail;Fields=fields;
            }
        }

        static readonly CheatRule[] cheatRules = {
            new CheatRule("godMode","플레이어 규칙",IcShield,"무적","플레이어가 죽지 않고 MP·스태미나가 줄지 않습니다. 주문 시전과 주문서 읽기가 항상 성공하고, 전리품이 모두 떨어지는 등 일부 판정도 바뀝니다."),
            new CheatRule("ignoreWeight","플레이어 규칙",IcBag,"무게 제한 무시","짐이 무거워도 플레이어가 느려지거나 멈추지 않습니다."),
            new CheatRule("godFood","플레이어 규칙",IcHeart,"배불러도 먹기","배가 불러도 계속 먹을 수 있고, 처치한 인물의 시체가 항상 남습니다."),
            new CheatRule("godCraft","제작·건축",IcWrench,"즉시 제작","제작이 한 턴에 끝나고 실패하지 않습니다. 배우지 않은 레시피도 제작 목록에 나옵니다."),
            new CheatRule("allRecipe","제작·건축",IcBook,"모든 레시피 습득","게임이 모든 레시피를 배운 것으로 판정합니다."),
            new CheatRule("autoIdentify","제작·건축",IcEye,"자동 감정","새로 생기거나 제작한 물건이 감정된 상태로 나옵니다."),
            new CheatRule("ignoreBuildRule","제작·건축",IcTiles,"건축 제한 무시","거점 밖이나 지도 가장자리에도 짓고, 원래 옮길 수 없는 설치물도 옮기거나 철거합니다."),
            new CheatRule("returnAnywhere","이동·귀환",IcMap,"어디로든 귀환","귀환과 빠른 이동 목록에 아직 발견하지 않은 지역도 나옵니다."),
            new CheatRule("instaReturn","이동·귀환",IcTimer,"즉시 귀환","귀환 마법이 기다리지 않고 다음 턴에 발동합니다."),
            new CheatRule("ignoreEncounter","이동·귀환",IcWorld,"습격 없음","월드 지도를 이동할 때 무작위 조우가 일어나지 않습니다."),
            new CheatRule("inviteAnytime","관계",IcAddUser,"언제든 영입","호감도와 관계없이 동료로 초대할 수 있습니다."),
            new CheatRule("marryAnytime","관계",IcHeart,"언제든 결혼","호감도와 관계없이 결혼하거나 함께 잘 수 있습니다."),
            new CheatRule("unlimitedInterest","관계",IcSmile,"관심도 무제한","대화해도 상대의 관심도가 줄지 않습니다."),
            new CheatRule("revealMap","지도",IcEye,"지도 전체 공개","켜는 순간 현재 지도를 모두 밝히고, 이후 들어가는 지역도 밝힌 채로 엽니다."),
            new CheatRule("logCombat","판정 기록",IcSwords,"전투 AI 기록","인물의 전투 판단(이동, 능력 선택)을 콘솔에 남깁니다.",true),
            new CheatRule("logDice","판정 기록",IcDice,"판정 주사위 기록","능력 판정의 난이도와 주사위 결과를 콘솔에 남깁니다.",true),
        };
        static readonly CheatPreset[] cheatPresets = {
            new CheatPreset("build",IcBrush,"건축 모드","건축 제한 무시, 무게 제한 무시, 즉시 제작, 자동 감정을 켭니다.","ignoreBuildRule","ignoreWeight","godCraft","autoIdentify"),
            new CheatPreset("explore",IcWorld,"탐험 모드","무적, 무게 제한 무시, 즉시 귀환, 어디로든 귀환, 습격 없음을 켭니다.","godMode","ignoreWeight","instaReturn","returnAnywhere","ignoreEncounter"),
            new CheatPreset("social",IcSmile,"관계 시험","언제든 영입, 언제든 결혼, 관심도 무제한을 켭니다.","inviteAnytime","marryAnytime","unlimitedInterest"),
        };

        readonly HashSet<string> kitRules=new HashSet<string>(StringComparer.Ordinal);
        int activeRuleCount;
        string activeRuleNames="";
        bool forwardGameLog;
        float ruleScanAt;

        static CoreDebug DebugCore => EClass.core ? EClass.core.debug : null;
        static FieldInfo RuleField(CheatRule r) {
            if(!r.Looked) {
                r.Looked=true;
                var f=typeof(CoreDebug).GetField(r.Field,BindingFlags.Public|BindingFlags.Instance);
                r.Info=f!=null&&f.FieldType==typeof(bool)?f:null;
            }
            return r.Info;
        }
        static bool RuleAvailable(CheatRule r)=>RuleField(r)!=null&&DebugCore!=null;
        static bool RuleOn(CheatRule r)=>RuleAvailable(r)&&(bool)r.Info.GetValue(DebugCore);
        static bool PresetOn(CheatPreset p)=>p.Fields.All(f=>{var r=RuleByField(f);return r==null||!RuleAvailable(r)||RuleOn(r);});
        static CheatRule RuleByField(string field)=>cheatRules.FirstOrDefault(x=>x.Field==field);

        static CheatRule FindRule(string field,bool log) {
            var r=cheatRules.FirstOrDefault(x=>x.Field==field&&x.Log==log);
            if(r==null)throw CtError(log?"목록에서 기록 종류를 선택하세요.":"목록에서 스위치를 선택하세요.");
            if(!RuleAvailable(r))throw CtError("지금 게임 버전에는 이 스위치가 없습니다: "+r.Label);
            return r;
        }
        static CheatPreset FindPreset(string id) {
            var p=cheatPresets.FirstOrDefault(x=>x.Id==id);
            if(p==null)throw CtError("목록에서 묶음을 선택하세요.");
            return p;
        }
        void SetRule(CheatRule r,bool on) {
            r.Info.SetValue(DebugCore,on);
            if(on)kitRules.Add(r.Field);else kitRules.Remove(r.Field);
            // The game's own debug menu reveals the current map when this switch is turned on.
            if(on&&r.Field=="revealMap"&&WorldReady&&!EClass._zone.IsRegion)EClass._map.RevealAll();
            ruleScanAt=0;
        }
        static string RuleSummary() {
            var on=cheatRules.Where(r=>!r.Log&&RuleOn(r)).Select(r=>r.Label).ToArray();
            return on.Length==0?"켜진 스위치 없음":"켜짐 "+on.Length+" · "+string.Join(", ",on);
        }

        void RegisterCheatRules() {
            const string page=CheatRulesPage;
            Catalog("cheat.rules",()=>cheatRules.Where(r=>!r.Log&&RuleField(r)!=null).Select(r=>new Choice(r.Field,r.Label,r.Detail)));
            Catalog("cheat.logs",()=>cheatRules.Where(r=>r.Log&&RuleField(r)!=null).Select(r=>new Choice(r.Field,r.Label,r.Detail)));
            Catalog("cheat.presets",()=>cheatPresets.Select(p=>new Choice(p.Id,p.Label,p.Detail)));
            Cmd(page,"cheat.rule.on","규칙 스위치 켜기","게임에 들어 있는 개발용 규칙 스위치를 켭니다. 세이브를 다시 불러오거나 게임을 다시 켜면 꺼집니다.",true,a=>{
                var r=FindRule(a[0],false);SetRule(r,true);
                return r.Label+" 켜짐 · "+RuleSummary();
            },new Arg("스위치","godMode","","cheat.rules"));
            // Turning a switch off only restores the game's own rules, so it does not pass the write gate.
            Cmd(page,"cheat.rule.off","규칙 스위치 끄기","규칙 스위치를 끄고 게임의 원래 규칙으로 돌아갑니다.",false,a=>{
                var r=FindRule(a[0],false);SetRule(r,false);
                return r.Label+" 꺼짐 · "+RuleSummary();
            },new Arg("스위치","godMode","","cheat.rules"));
            Cmd(page,"cheat.rules.preset","스위치 묶음 켜기","목적에 맞는 스위치 여러 개를 한 번에 켭니다. 이미 켜진 다른 스위치는 그대로 둡니다.",true,a=>{
                var p=FindPreset(a[0]);int turned=0;
                foreach(var field in p.Fields) {
                    var r=RuleByField(field);
                    if(r==null||!RuleAvailable(r)||RuleOn(r))continue;
                    SetRule(r,true);turned++;
                }
                return p.Label+" · 새로 켠 스위치 "+turned+" · "+RuleSummary();
            },new Arg("스위치 묶음","build","","cheat.presets"));
            Cmd(page,"cheat.rules.off","스위치 모두 끄기","켜진 규칙 스위치를 모두 끕니다. 묶음을 고르면 그 묶음의 스위치만 끕니다.",false,a=>{
                var targets=string.IsNullOrEmpty(a[0])?cheatRules.Where(r=>!r.Log):FindPreset(a[0]).Fields.Select(RuleByField).Where(r=>r!=null);
                int turned=0;
                foreach(var r in targets.ToList()) {
                    if(!RuleOn(r))continue;
                    SetRule(r,false);turned++;
                }
                return "끈 스위치 "+turned+" · "+RuleSummary();
            },new Arg("스위치 묶음","","비우면 전부","cheat.presets"));
            Cmd(CheatLogsPage,"cheat.log.set","게임 판정 기록","게임이 개발용으로 남기는 전투 AI·판정 기록을 콘솔로 받습니다. 세이브는 바뀌지 않습니다.",false,a=>{
                var r=FindRule(a[0],true);
                bool on=a[1]=="1"||a[1].Equals("true",StringComparison.OrdinalIgnoreCase);
                SetRule(r,on);
                return r.Label+" "+(on?"켜짐":"꺼짐");
            },new Arg("기록 종류","logCombat","","cheat.logs"),new Arg("켜기","1").Bool());
        }

        // Prefix of Game.Kill. Game.Load closes the old world and reads the next one inside one frame,
        // and while it loads the game itself applies allRecipe (CoreDebug.OnLoad), revealMap
        // (Zone.Activate) and autoIdentify to the save being opened. Update sees the new game object
        // a frame too late, so the switches go off the moment a world starts to close.
        static void ResetRulesOnKill() {
            if(!Instance)return;
            try { Instance.ResetKitRules(); }
            catch(Exception ex) { Instance.Logger.LogWarning("Rule switch reset failed: "+ex.GetBaseException().Message); }
        }

        // Called when a world closes, and again from Update when the game object changes (load, title
        // screen, sandbox clone or restore) in case the hook above is missing after a game update.
        void ResetKitRules() {
            var debug=DebugCore;
            int turned=0;
            if(debug!=null) {
                foreach(var field in kitRules) {
                    var r=RuleByField(field);
                    if(r==null||RuleField(r)==null||!(bool)r.Info.GetValue(debug))continue;
                    r.Info.SetValue(debug,false);turned++;
                }
            }
            kitRules.Clear();ruleScanAt=0;
            if(turned>0)Log(string.Format(KitText.Display("세이브가 바뀌어 치트 스위치 {0}개를 껐습니다."),turned),1);
        }

        void CheatTick() {
            if(Time.realtimeSinceStartup>=ruleScanAt) {
                ruleScanAt=Time.realtimeSinceStartup+0.5f;
                int count=0;bool logs=false;var names=new List<string>();
                foreach(var r in cheatRules) {
                    if(!RuleOn(r))continue;
                    if(r.Log)logs=true;else{count++;names.Add(r.Label);}
                }
                activeRuleCount=count;activeRuleNames=string.Join("\n",names);forwardGameLog=logs;
                deadAllyCount=visible&&WorldReady?DeadAllies().Count():0;
                MedalTick();
            }
            MeterTick();
        }

        void DrawCheatRules() {
            if(DebugCore==null){Help("게임의 개발용 설정을 찾지 못했습니다.",IcWarn,(Color)kWarn);return;}
            Hint("게임에 들어 있는 개발용 스위치입니다. 세이브를 다시 불러오거나 게임을 다시 켜면 모두 꺼집니다.");
            var presets=new List<(string icon,string label,string tip,Action run,int style,bool enabled)>();
            foreach(var p in cheatPresets) {
                bool full=PresetOn(p);var id=p.Id;
                presets.Add((p.Icon,p.Label,p.Detail+(full?"\n다시 누르면 이 묶음의 스위치를 끕니다.":""),()=>Do(full?"cheat.rules.off":"cheat.rules.preset",id),full?1:0,true));
            }
            ButtonFlow(cheatWidth,presets.ToArray());
            string group=null;
            foreach(var r in cheatRules) {
                if(r.Log)continue;
                if(r.Group!=group){group=r.Group;SectionLabel(group);}
                if(!RuleAvailable(r)){ReadRow(r.Label,"지금 게임 버전에는 없음",(Color)kDim);continue;}
                bool on=RuleOn(r);
                bool next=CheckRow(r.Label,on,r.Detail);
                if(next!=on)Do(next?"cheat.rule.on":"cheat.rule.off",r.Field);
            }
            ButtonFlow(cheatWidth,(IcClose,"모두 끄기","켜진 규칙 스위치를 모두 끕니다.",()=>Do("cheat.rules.off",""),0,activeRuleCount>0));
        }

        void DrawCheatLogs() {
            Hint("게임이 개발용으로 남기는 기록을 콘솔에 보여 줍니다. 켜 둔 동안에는 게임의 일반 로그도 함께 나옵니다.");
            foreach(var r in cheatRules) {
                if(!r.Log)continue;
                if(!RuleAvailable(r)){ReadRow(r.Label,"지금 게임 버전에는 없음",(Color)kDim);continue;}
                bool on=RuleOn(r);
                bool next=CheckRow(r.Label,on,r.Detail);
                if(next!=on)Do("cheat.log.set",r.Field,next?"1":"0");
            }
            ButtonFlow(cheatWidth,(IcList,"콘솔 열기","아래 도크의 콘솔 탭을 엽니다.",()=>ShowPanel("console"),0,true));
        }
    }
}
