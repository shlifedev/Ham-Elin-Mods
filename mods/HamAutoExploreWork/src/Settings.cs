using System;
using System.Collections.Generic;
using System.Text;
using BepInEx.Configuration;
using HamShared;
using UnityEngine;

namespace HamAutoExploreWork {
    // The one place to change the mod: its pages in the settings window every Ham mod shares
    // (shared/HamOptions), which the game's Esc menu opens under Ham. Every row writes the same
    // config file that BepInEx reads at start.
    internal static class Settings {
        // The game's interface font has no middle dot (U+00B7) and leaves a gap for it. The settings
        // window draws a slash instead, and so do the key dialog and the key guide, which get their
        // texts from here.
        static string T(string korean) { return AutoText.T(korean).Replace('·', '/'); }
        static string T(string korean, params object[] args) { return AutoText.T(korean, args); }
        // A text that follows the language the game runs in when the window is drawn.
        static Func<string> L(string korean) { return () => AutoText.T(korean); }

        // The mod's name in the tree of the settings window, and its id there.
        internal const string OwnMenu = "Auto Explore & Work";
        internal const string OptionsId = "ham.auto";

        // Harmony postfix on UIContextMenuManager.Create: the menu the game opens with Esc gets the
        // entry that opens the settings window, under Ham. The mod has no key for it.
        static void SystemMenu(string menuName, UIContextMenu __result) {
            try {
                if (menuName != HamMenu.SystemMenu || !__result || !Plugin.Instance) return;
                shown = __result;
                shownFrame = Time.frameCount;
                HamOptions.Door(__result);
                Guide.Door(__result);
                // Esc that stopped a job earlier in this frame has reached the game as well. Its menu goes again.
                if (Time.frameCount == Safety.EscFrame) {
                    var menu = __result;
                    EClass.core.actionsNextFrame.Add(() => { if (menu) HamMenu.CloseAll(menu); });
                }
            } catch (System.Exception e) {
                Plugin.Warn("System menu entry failed: " + e);
            }
        }

        static UIContextMenu shown;
        static int shownFrame = -10;

        // Closes the system menu the game opened in this frame, before the mod read the same Esc as a stop.
        internal static void CloseFresh() {
            if (shown && shownFrame == Time.frameCount) HamMenu.CloseAll(shown);
            shown = null;
        }

        // Keep Hold at 0 and Always at 1 so existing QA scenarios selecting by index stay valid.
        static readonly RepeatTrigger[] Triggers = { RepeatTrigger.Hold, RepeatTrigger.Always, RepeatTrigger.Toggle, RepeatTrigger.Off };

        // The pages of the mod in the settings window. A page is one subject, and a framed group
        // on it is one section of the config file.
        internal static void Register() {
            var plugin = Plugin.Instance;
            var mod = HamOptions.Mod(OptionsId, () => OwnMenu);

            mod.Page("general", L("일반"))
                .Toggle(L("상태 표시줄"), plugin.ShowStatus)
                .Hint(L("포인터 옆의 안내와 캐릭터의 말풍선으로 모드가 하는 일을 알린다"))
                .Button(L("단축키 안내"), ShowKeys);

            mod.Page("explore", L("탐험"))
                .Header(L("탐험하며 하는 일"))
                .Toggle(L("적과 싸우기"), plugin.ExploreFight)
                .Toggle(L("상자 열기"), plugin.ExploreChests)
                .Toggle(L("함정 해제"), plugin.ExploreTraps)
                .Toggle(L("제단 사용"), plugin.ExploreShrines)
                .Toggle(L("채집하며 탐험"), plugin.ExploreGather)
                .Toggle(L("광맥을 캐며 탐험"), plugin.ExploreMine)
                .Toggle(L("배고프면 식사"), plugin.ExploreEat)
                .Toggle(L("다 보면 아래층으로"), plugin.ExploreDescend)
                .Header(L("아이템"))
                .Toggle(L("아이템 줍기"), plugin.ExplorePickUp)
                .Toggle(L("내 땅에서도 줍기"), plugin.ExploreAtHome).When(() => plugin.ExplorePickUp.Value)
                .Toggle(L("들면 너무 무거워지는 것은 두고 가기"), plugin.SkipOverload).When(() => plugin.ExplorePickUp.Value)
                .Toggle(L("가방의 아이템 메뉴에 '줍지 않기' 넣기"), plugin.IgnoreMenu)
                .Header(L("쉬기와 멈추기"))
                .Slider(L("쉬기 시작하는 체력 %"), plugin.ExploreRestHpPercent, 0, 100)
                .Slider(L("쉬기 시작하는 마나 %"), plugin.ExploreRestManaPercent, 0, 100)
                .Slider(L("탐험을 멈추는 체력 %"), plugin.ExploreStopHpPercent, 0, 90)
                .Hint(ManaBodyHint)
                .Slider(L("탐험을 멈추는 마나 %"), plugin.ExploreStopManaPercent, 0, 90)
                .Note(L("0으로 두면 그 규칙을 끈다"))
                .Header(L("발견하면 한 번 멈추기"))
                .Toggle(L("강한 적"), plugin.StopAtStrongEnemy)
                .Toggle(L("줍지 않는 희귀한 아이템"), plugin.StopAtRareItem)
                .Toggle(L("선택이 필요한 제단"), plugin.StopAtChoiceShrine)
                .Toggle(L("열 수 없는 자물쇠"), plugin.StopAtHardLock)
                .Header(L("줍지 않는 것"))
                .List(IgnoreRows);

            mod.Page("repeat", L("반복과 영역"))
                .Header(L("같은 대상 반복"))
                .Choice(L("반복 방식"), () => new[] { T("키를 누르고 있을 때"), T("항상"), T("키로 켜고 끄기"), T("끔") },
                    () => Array.IndexOf(Triggers, plugin.Trigger.Value),
                    index => {
                        plugin.Trigger.Value = Triggers[index];
                        if (plugin.Trigger.Value != RepeatTrigger.Toggle) Repeat.ResetToggle();
                    },
                    () => {
                        plugin.Trigger.Value = (RepeatTrigger)plugin.Trigger.DefaultValue;
                        Repeat.ResetToggle();
                    })
                .Toggle(L("비슷한 대상도 함께 (나무는 나무끼리)"), plugin.SimilarTargets)
                .Toggle(L("연결된 같은 밭·논에서만 반복"), plugin.SameFarmField)
                .Hint(L("밭이나 물에서 시작한 반복 수확이 연결된 구역 밖으로 나가지 않는다"))
                .Slider(L("낫 채종 시 목표 씨앗 수"), plugin.SeedReapLimit, 0, 100)
                .Note(L("0으로 두면 그 규칙을 끈다"))
                .Toggle(L("아직 보지 못한 곳의 대상도 포함"), plugin.UnseenTargets)
                .Slider(L("반복 범위 (칸)"), plugin.Range, 1, 100)
                .Header(L("영역 지정"))
                .Slider(L("영역 한 변의 최대 길이 (칸)"), plugin.AreaMaxSide, 2, 60)
                .Toggle(L("손에 든 것을 다 쓰면 같은 묶음 꺼내기"), plugin.NextStack);

            mod.Page("safety", L("안전과 보호"))
                .Toggle(L("내가 만든 것 보호"), plugin.ProtectOwned)
                .Hint(L("내가 지은 벽과 바닥, 내가 심어 아직 다 자라지 않은 작물은 건드리지 않는다"))
                .Header(L("적과 피해"))
                .Toggle(L("덤비는 적과 싸우고 계속하기"), plugin.FightBack)
                .Toggle(L("다치거나 적이 오면 멈추기"), plugin.StopOnDanger)
                .Toggle(L("독·출혈·화상 피해로는 멈추지 않기"), plugin.IgnoreDamageOverTime)
                .Toggle(L("동료가 위급하거나 쓰러지면 멈추기"), plugin.StopForAllies)
                .Slider(L("적을 살피는 거리 (칸)"), plugin.EnemyRange, 2, 12)
                .Slider(L("이 레벨 비율보다 약한 적은 덤빌 때까지 두기 %"), plugin.IgnoreWeakPercent, 0, 100)
                .Header(L("짐과 스태미나"))
                .Toggle(L("짐이 너무 무거우면 멈추기"), plugin.StopWhenOverweight)
                .Toggle(L("집에서는 짐을 정리하고 계속하기"), plugin.DumpWhenOverweight)
                .Slider(L("작업을 멈추는 스태미나 %"), plugin.StopStaminaPercent, 0, 90)
                .Toggle(L("낚시·물주기·청소·연주도 스태미나로 멈추기"), plugin.GuardGameActs);

            mod.Page("farming", L("농사"))
                .Toggle(L("물뿌리개가 비면 채우고 이어서 물 주기"), plugin.WaterRefill)
                .Toggle(L("성장 단계와 수확까지 남은 날 표시"), plugin.GrowthInfo)
                .Toggle(L("조사 키로 심은 씨앗 보기"), plugin.ExamineCrop)
                .Toggle(L("비료로 과일나무 다시 열매 맺기"), plugin.RegrowFruitTrees)
                .Hint(L("게임의 규칙을 바꾸는 설정이다"));

            mod.Page("animals", L("낚시와 동물"))
                .Header(L("낚시"))
                .Toggle(L("식사나 정리 뒤 다시 낚시하기"), plugin.FishingContinue)
                .Toggle(L("낚시 중 배고프면 식사"), plugin.FishingEat)
                .Header(L("동물"))
                .Toggle(L("털 깎기 반복"), plugin.AnimalShear)
                .Toggle(L("빗질 반복 (내 동물만)"), plugin.AnimalBrush);

            var keys = mod.Page("keys", L("단축키"))
                .Note(L("버튼을 누른 뒤 쓸 키를 누른다"))
                .Header(L("탐험"));
            Key(keys, "탐험 시작·중지", plugin.ExploreKey);
            Key(keys, "탐험 중 채집·채굴 전환", plugin.ExploreModeKey);
            Key(keys, "아이템 줍기 켬·끔", plugin.PickUpKey);
            Key(keys, "내려가는 계단으로 이동", plugin.StairsDownKey);
            Key(keys, "올라가는 계단으로 이동", plugin.StairsUpKey);
            keys.Header(L("반복과 영역"));
            Key(keys, "같은 대상 반복", plugin.HoldKey);
            Key(keys, "영역 지정", plugin.AreaKey);
            Key(keys, "작업 중지 (추가 키)", plugin.StopKey);
        }

        // Under the health stop line, only for a character with Mana Body, whose line counts mana as
        // well. The feat is named as the game names it.
        static string ManaBodyHint() {
            if (!EClass.core.IsGameStarted || EClass.pc == null || !Safety.ManaBody()) return "";
            SourceElement.Row feat;
            string name = EClass.sources.elements.map.TryGetValue(1421, out feat) ? feat.GetName() : "";
            return T("{0}: 체력과 마나를 합쳐서 잰다", name);
        }

        // What exploring never picks up, each with a button that takes it off the list.
        static List<Dictionary<string, object>> IgnoreRows() {
            var rows = new List<Dictionary<string, object>>();
            var entries = Ignore.Entries();
            if (entries.Count == 0) rows.Add(HamOptionsPage.Line(T("비어 있다. 가방의 아이템 메뉴에서 넣는다")));
            foreach (string entry in entries) {
                string id = entry;
                rows.Add(HamOptionsPage.Row(Ignore.Name(entry), T("지우기"), () => Ignore.Set(id, false)));
            }
            return rows;
        }

        // A hotkey: one key, or a key with Shift, Ctrl and Alt. The key dialog has a button to
        // clear the key and one to cancel; the row shows the key that was chosen.
        static void Key(HamOptionsPage page, string label, ConfigEntry<KeyboardShortcut> entry) {
            page.Key(() => T(label), () => Keys.Name(entry.Value),
                () => Keys.Ask(T(label), false, picked => entry.Value = picked),
                () => entry.Value = (KeyboardShortcut)entry.DefaultValue);
        }

        // A key that is held, such as the repeat key: one key and no combination.
        static void Key(HamOptionsPage page, string label, ConfigEntry<KeyCode> entry) {
            page.Key(() => T(label), () => Keys.Name(entry.Value),
                () => Keys.Ask(T(label), true, picked => entry.Value = picked.MainKey),
                () => entry.Value = (KeyCode)entry.DefaultValue);
        }

        internal static string KeyHelp() {
            var plugin = Plugin.Instance;
            var text = new StringBuilder();
            text.Append(Keys.Name(plugin.ExploreKey.Value)).Append("  ").AppendLine(T("탐험 시작·중지"));
            text.Append(Keys.Name(plugin.ExploreModeKey.Value)).Append("  ").AppendLine(T("탐험 중 채집·채굴 전환"));
            text.Append(Keys.Name(plugin.PickUpKey.Value)).Append("  ").AppendLine(T("아이템 줍기 켬·끔"));
            text.Append(Keys.Name(plugin.StairsDownKey.Value)).Append("  ").AppendLine(T("내려가는 계단으로 이동"));
            text.Append(Keys.Name(plugin.StairsUpKey.Value)).Append("  ").AppendLine(T("올라가는 계단으로 이동"));
            if (plugin.Trigger.Value == RepeatTrigger.Toggle)
                text.Append(Keys.Name(plugin.HoldKey.Value)).Append("  ").AppendLine(T("반복 켬·끔"));
            text.Append(Keys.Name(plugin.HoldKey.Value)).Append(" + ").Append(T("채굴·수확")).Append("  ").AppendLine(T("같은 대상 반복"));
            text.Append(Keys.Name(plugin.HoldKey.Value)).Append(" + ").Append(T("털 깎기·빗질")).Append("  ").AppendLine(T("동물 차례로 돌기"));
            text.Append(Keys.Name(plugin.AreaKey.Value)).Append(" + ").Append(T("좌클릭")).Append("  ").AppendLine(T("영역 지정"));
            text.Append("Esc > ").Append(HamMenu.Label).Append("  ").AppendLine(HamOptions.Caption());
            text.Append(T("지도 클릭, 이동, Esc로 멈춘다"));
            return text.ToString();
        }

        static void ShowKeys() { Dialog.Ok(KeyHelp()); }
    }
}
