using System;
using System.Linq;
using UnityEngine;

namespace HamElinKit {
    public sealed partial class Lab {
        const string FlatFieldId = "local.elin.devtools.flat";
        Vector2 cheatScroll;
        float cheatWidth=200;

        static bool InFlatField => EClass._zone.idUser == FlatFieldId && EClass._zone.IsInstance;

        // Each category is a child page of "치트" in the tool tree. The parent page and the cheats
        // dock tab show every category as a fold; a child page shows its own category only.
        // Fold keys are the ones the dock used before the split, so saved fold states still apply.
        const string CheatPage = "editor.cheats";
        sealed class CheatCategory {
            internal string Page, Fold, Title, Icon;
            internal Func<string> Badge;
            internal Color? BadgeColor;
            internal Action<bool> Draw;
        }
        readonly System.Collections.Generic.List<CheatCategory> cheatCategories = new System.Collections.Generic.List<CheatCategory>();

        void AddCheatCategory(string page, string fold, string title, string icon, string description, Action<bool> draw, Func<string> badge = null, Color? badgeColor = null) {
            var category = new CheatCategory { Page = page, Fold = fold, Title = title, Icon = icon, Draw = draw, Badge = badge, BadgeColor = badgeColor };
            cheatCategories.Add(category);
            SubPage(CheatPage, page, title, description, icon, () => DrawCheatPage(category)).FoldForms = true;
        }

        void RegisterCheats() {
            Page("작업 공간", CheatPage, "치트", "모든 치트를 분류별로 모아 보여 줍니다. 아래 분류를 누르면 그 분류만 봅니다.", () => DrawCheatPage(null));
            AddCheatCategory(CheatRulesPage, "cheat.rules", "규칙 스위치", IcSliders, "게임에 들어 있는 개발용 규칙 스위치를 켜고 끕니다. 세이브를 다시 불러오면 모두 꺼집니다.",
                l => DrawCheatRules(), () => activeRuleCount > 0 ? string.Format(KitText.Display("{0}개 켜짐"), activeRuleCount) : null, new Color32(150, 104, 28, 255));
            AddCheatCategory(CheatPlayerPage, "cheat.player", "플레이어", IcPerson, "회복, 생존 수치, 에테르 병, 카르마, 명성, 특성 포인트를 바꿉니다.", l => DrawCheatPlayer());
            AddCheatCategory(CheatPartyPage, "cheat.party", "동료", IcPeople, "함께 다니는 동료를 회복하거나 쓰러진 동료를 되살립니다.", l => DrawCheatParty(),
                () => deadAllyCount > 0 ? string.Format(KitText.Display("쓰러짐 {0}"), deadAllyCount) : null);
            AddCheatCategory(CheatCombatPage, "cheat.combat", "전투", IcSwords, "현재 지도의 인물을 처치하고, 허수아비나 고른 인물이 받는 피해를 잽니다.", DrawCheatCombat,
                () => meterTarget != null ? "측정 중" : null);
            AddCheatCategory(CheatWorldPage, "cheat.world", "지도·시간", IcMap, "주변을 밝히고 시간·날씨·턴을 넘기며, 평지 실험장을 오갑니다.", DrawCheatWorld);
            AddCheatCategory(MedalPage, "cheat.medals", "메달", IcSearch, "지역마다 숨겨진 메달을 줍고, 메달이 남은 지역을 목록으로 봅니다.", DrawCheatMedals,
                () => medalsHere > 0 ? string.Format(KitText.Display("여기 {0}"), medalsHere) : null);
            AddCheatCategory(CheatLogsPage, "cheat.logs", "판정 기록", IcBug, "게임이 개발용으로 남기는 전투 AI·판정 기록을 콘솔로 받습니다.", l => DrawCheatLogs(),
                () => forwardGameLog ? "켜짐" : null);
            Cmd(CheatCombatPage, "cheat.kill.others", "나 외 전원 처치", "현재 지도에 살아 있는 동료·주민·적에게 게임의 사망 처리를 적용합니다.", true, a => KillMapActors(false));
            Cmd(CheatCombatPage, "cheat.kill.hostiles", "적만 처치", "현재 지도에서 플레이어에게 적대적인 인물을 처치합니다.", true, a => KillMapActors(true));
            Cmd(CheatWorldPage, "cheat.field.enter", "평지 실험장으로", "새 41×41 흙바닥 실험장 중앙으로 이동합니다. 입장할 때마다 새로 만듭니다.", true, a => EnterFlatField());
            Cmd(CheatWorldPage, "cheat.field.return", "출발지로 복귀", "평지 실험장을 떠나 입장 직전 지역과 위치로 돌아갑니다.", true, a => {
                if (!InFlatField || EClass._zone.instance.ReturnZone == null) throw CtError("돌아갈 출발지가 있는 평지 실험장에서 사용하세요.");
                var back = EClass._zone.instance.ReturnZone;
                BeginZoneTravel(back);
                EClass.pc.MoveZone(back);
                return "출발지로 이동 요청";
            });
            RegisterCheatRules(); RegisterCheatPlayer(); RegisterCheatMeter(); RegisterCheatMedals();
        }
        const string CheatRulesPage = "editor.cheats.rules", CheatPlayerPage = "editor.cheats.player", CheatPartyPage = "editor.cheats.party",
            CheatCombatPage = "editor.cheats.combat", CheatWorldPage = "editor.cheats.world", CheatLogsPage = "editor.cheats.logs";

        static Zone CreateFlatField(string userId, string displayName) {
            var floor = EClass.sources.floors.map[40];
            int material = floor.DefaultMaterial.id;
            var map = new Map();
            // Build off-screen. The active map owns the game's static tile references until travel.
            map.CreateNew(64, setReference: false);
            map.SetBounds(20);
            map.config.idBiome = "Plain";
            map.ForeachCell(cell => {
                cell._floor = floor.id;
                cell._floorMat = material;
                cell.isSeen = true;
            });
            var field = SpatialGen.CreateInstance("field", new ZoneInstance());
            field.idUser = userId;
            // The name is stored in the save and shown by the game, so it is written in the game's language.
            field.name = displayName;
            field.idPrefix = 0;
            field.map = map;
            field.bounds = map.bounds;
            field.isGenerated = true;
            return field;
        }

        static string EnterFlatField() {
            var origin = EClass._zone;
            if (origin.IsInstance || origin.IsRegion || origin.Region == null)
                throw CtError("월드 지도나 임시 지역을 나와 일반 지역에서 입장하세요.");
            var field = CreateFlatField(FlatFieldId, KitText.Display("평지 실험장"));
            BeginZoneTravel(field);
            EClass.pc.MoveZone(field, ZoneTransition.EnterState.Center);
            return "41×41 평지 실험장으로 이동 요청";
        }

        static string KillMapActors(bool hostilesOnly) {
            if (EClass._zone.IsRegion) throw CtError("지역 지도에서 사용하세요.");
            var pc = EClass.pc;
            var victims = EClass._map.charas.Where(c => c != null && c != pc && !c.IsPC && c.IsAliveInCurrentZone &&
                (!hostilesOnly || c.IsHostile(pc))).ToArray();
            int dead = 0, skipped = 0, errors = 0;
            foreach (var c in victims) {
                if (c.isDead || c.isDestroyed) { dead++; continue; }
                if (!c.IsAliveInCurrentZone) { skipped++; continue; }
                try {
                    c.Die();
                    if (c.isDead || c.isDestroyed) dead++;
                } catch (Exception ex) {
                    Instance.Logger.LogWarning("처치 실패 #" + c.uid + " " + ex.GetBaseException().Message);
                    errors++;
                }
            }
            return "대상 " + victims.Length + " · 사망 " + dead + " · 생존 " + (victims.Length-dead-skipped-errors) +
                (skipped>0 ? " · 지역 이탈 "+skipped : "") + (errors>0 ? " · 실패 "+errors : "");
        }

        void ConfirmMapKill(System.Action execute) {
            var zone = EClass._zone;
            int count = EClass._map.charas.Count(c => c != null && !c.IsPC && c.IsAliveInCurrentZone);
            OpenDialog("나 외 전원 처치", string.Format(KitText.Display("{0}의 생존 인물 {1}명이 대상입니다. 동료와 주민도 사망하며 전리품과 퀘스트에 영향을 줄 수 있습니다."),zone.Name,count),
                new MenuItem(IcSkull, "전원 처치", () => { if (WorldReady && EClass._zone == zone) execute(); }),
                new MenuItem(null, "취소", null));
        }

        // The cheats dock tab: every category as a fold.
        void DrawCheats(Rect body) {
            GUILayout.BeginArea(body);
            cheatWidth=body.width-S(16);
            cheatScroll = GUILayout.BeginScrollView(cheatScroll);
            try {
                if (!WorldReady) { Help("세이브를 불러오면 치트를 사용할 수 있습니다.", IcInfo); return; }
                DrawCheatCategories();
            } finally { GUILayout.EndScrollView(); GUILayout.EndArea(); }
        }

        // Inspector rendering of the "치트" page (all categories) and of one category page.
        void DrawCheatPage(CheatCategory only) {
            cheatWidth=inspectorWidth-S(16);
            if (only == null) DrawCheatCategories();
            else only.Draw(!EClass._zone.IsRegion);
        }

        void DrawCheatCategories() {
            bool local = !EClass._zone.IsRegion;
            foreach (var c in cheatCategories)
                if (Fold(c.Fold, c.Title, c.Icon, true, null, c.Badge?.Invoke(), c.BadgeColor)) c.Draw(local);
        }

        void DrawCheatCombat(bool local) {
            ButtonFlow(cheatWidth,(IcSkull,"나 외 전원 처치…","동료와 주민을 포함합니다.",()=>ConfirmMapKill(()=>Do("cheat.kill.others")),2,local),
                (IcSwords,"적만 처치","플레이어에게 적대적인 인물만 처치합니다.",()=>Do("cheat.kill.hostiles"),0,local));
            SectionLabel("피해 측정");
            DrawCheatMeter(local);
        }

        void DrawCheatWorld(bool local) {
            ButtonFlow(cheatWidth,(IcEye,"주변 밝히기","선택 칸 주변 16칸을 탐색합니다.",()=>Do("world.map.reveal","16"),0,local),
                (IcClock,"1시간 경과","지역 시뮬레이션을 60분 진행합니다.",()=>Do("world.time.advance","60"),0,true));
            ButtonFlow(cheatWidth,(IcSun,"맑은 날씨","날씨를 12시간 동안 맑게 합니다.",()=>Do("world.weather.set","Fine","12"),0,true),
                (IcMap,"지도 요약","현재 지역의 크기와 개체 수를 콘솔에 표시합니다.",()=>{Do("world.map.info");ShowPanel("console");},0,true));
            ButtonFlow(cheatWidth,(IcTimer,"10턴 넘기기","플레이어가 제자리에서 10턴 기다립니다. 적이 보이면 게임이 멈출 수 있습니다.",()=>Do("cheat.turns.wait","10"),0,local),
                (IcTimer,"100턴 넘기기","플레이어가 제자리에서 100턴 기다립니다. 적이 보이면 게임이 멈출 수 있습니다.",()=>Do("cheat.turns.wait","100"),0,local));
            SectionLabel("평지 실험장");
            ButtonFlow(cheatWidth,(IcTiles,"평지 실험장으로","새 41×41 흙바닥 지도에서 시작합니다.",()=>Do("cheat.field.enter"),1,local && !EClass._zone.IsInstance),
                (IcUndo,"출발지로 복귀","실험장 입장 위치로 돌아갑니다.",()=>Do("cheat.field.return"),0,InFlatField));
        }
    }
}
