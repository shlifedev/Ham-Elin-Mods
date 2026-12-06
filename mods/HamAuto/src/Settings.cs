using System.Text;
using BepInEx.Configuration;
using HamShared;
using UnityEngine;

namespace HamAuto {
    // The one place to change the mod: a submenu of the menu the game opens with Esc.
    // Every entry writes the same config file that BepInEx reads at start.
    internal static class Settings {
        static string T(string korean) { return AutoText.T(korean); }
        static string T(string korean, params object[] args) { return AutoText.T(korean, args); }

        // The label of our submenu inside the one every Ham mod shares.
        internal const string OwnMenu = "Auto Explore & Work";

        // Harmony postfix on UIContextMenuManager.Create: the settings stand in the menu the game
        // opens with Esc, under Ham > Auto Explore & Work. The mod has no key for them.
        static void SystemMenu(string menuName, UIContextMenu __result) {
            try {
                if (menuName != HamMenu.SystemMenu || !__result || !Plugin.Instance) return;
                shown = __result;
                shownFrame = Time.frameCount;
                Fill(HamMenu.Child(HamMenu.In(__result), OwnMenu));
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

        static void Fill(UIContextMenu menu) {
            var plugin = Plugin.Instance;
            menu.AddButton(T("단축키 안내"), () => { HamMenu.CloseAll(menu); ShowKeys(); });

            var explore = menu.AddChild(T("탐험"));
            Toggle(explore, "아이템 줍기", plugin.ExplorePickUp);
            Toggle(explore, "내 땅에서도 줍기", plugin.ExploreAtHome);
            Toggle(explore, "적과 싸우기", plugin.ExploreFight);
            Toggle(explore, "상자 열기", plugin.ExploreChests);
            Toggle(explore, "함정 해제", plugin.ExploreTraps);
            Toggle(explore, "제단 사용", plugin.ExploreShrines);
            Toggle(explore, "채집하며 탐험", plugin.ExploreGather);
            Toggle(explore, "광맥을 캐며 탐험", plugin.ExploreMine);
            Toggle(explore, "배고프면 식사", plugin.ExploreEat);
            Toggle(explore, "다 보면 아래층으로", plugin.ExploreDescend);
            Slider(explore, "쉬기 시작하는 체력 %", plugin.ExploreRestHpPercent, 0, 100);
            Slider(explore, "쉬기 시작하는 마나 %", plugin.ExploreRestManaPercent, 0, 100);
            Slider(explore, "탐험을 멈추는 체력 %", plugin.ExploreStopHpPercent, 0, 90);
            Toggle(explore, "들면 너무 무거워지는 것은 두고 가기", plugin.SkipOverload);
            Toggle(explore, "가방의 아이템 메뉴에 '줍지 않기' 넣기", plugin.IgnoreMenu);
            var notable = explore.AddChild(T("발견하면 한 번 멈추기"));
            Toggle(notable, "강한 적", plugin.StopAtStrongEnemy);
            Toggle(notable, "줍지 않는 희귀한 아이템", plugin.StopAtRareItem);
            Toggle(notable, "선택이 필요한 제단", plugin.StopAtChoiceShrine);
            Toggle(notable, "열 수 없는 자물쇠", plugin.StopAtHardLock);
            var ignored = explore.AddChild(T("줍지 않는 것"));
            var entries = Ignore.Entries();
            if (entries.Count == 0) ignored.AddButton(T("비어 있다. 가방의 아이템 메뉴에서 넣는다"), () => { });
            foreach (string entry in entries) {
                string id = entry, name = Ignore.Name(entry);
                ignored.AddButton(T("{0} (누르면 지운다)", name), () => {
                    Ignore.Set(id, false);
                    Indicator.Flash(T("탐험 중 다시 줍는다: {0}", name), Speech.Tone.Good);
                });
            }

            var repeat = menu.AddChild(T("반복과 영역"));
            repeat.AddButton(() => T("반복 방식") + ": " + T(TriggerName(plugin.Trigger.Value)), () => {
                plugin.Trigger.Value = (RepeatTrigger)(((int)plugin.Trigger.Value + 1) % 3);
            });
            Toggle(repeat, "비슷한 대상도 함께 (나무는 나무끼리)", plugin.SimilarTargets);
            Toggle(repeat, "아직 보지 못한 곳의 대상도 포함", plugin.UnseenTargets);
            Slider(repeat, "반복 범위 (칸)", plugin.Range, 1, 100);
            Slider(repeat, "영역 한 변의 최대 길이 (칸)", plugin.AreaMaxSide, 2, 60);
            Toggle(repeat, "손에 든 것을 다 쓰면 같은 묶음 꺼내기", plugin.NextStack);

            var safety = menu.AddChild(T("안전과 보호"));
            Toggle(safety, "내가 만든 것 보호", plugin.ProtectOwned);
            Toggle(safety, "덤비는 적과 싸우고 계속하기", plugin.FightBack);
            Toggle(safety, "다치거나 적이 오면 멈추기", plugin.StopOnDanger);
            Toggle(safety, "독·출혈·화상 피해로는 멈추지 않기", plugin.IgnoreDamageOverTime);
            Toggle(safety, "동료가 위급하거나 쓰러지면 멈추기", plugin.StopForAllies);
            Toggle(safety, "짐이 너무 무거우면 멈추기", plugin.StopWhenOverweight);
            Toggle(safety, "집에서는 짐을 정리하고 계속하기", plugin.DumpWhenOverweight);
            Slider(safety, "작업을 멈추는 스태미나 %", plugin.StopStaminaPercent, 0, 90);
            Toggle(safety, "낚시·물주기·청소·연주도 스태미나로 멈추기", plugin.GuardGameActs);
            Slider(safety, "적을 살피는 거리 (칸)", plugin.EnemyRange, 2, 12);
            Slider(safety, "이 레벨 비율보다 약한 적은 덤빌 때까지 두기 %", plugin.IgnoreWeakPercent, 0, 100);

            var animals = menu.AddChild(T("낚시와 동물"));
            Toggle(animals, "식사나 정리 뒤 다시 낚시하기", plugin.FishingContinue);
            Toggle(animals, "낚시 중 배고프면 식사", plugin.FishingEat);
            Toggle(animals, "털 깎기 반복", plugin.AnimalShear);
            Toggle(animals, "빗질 반복 (내 동물만)", plugin.AnimalBrush);

            var farming = menu.AddChild(T("농사"));
            Toggle(farming, "성장 단계와 수확까지 남은 날 표시", plugin.GrowthInfo);
            Toggle(farming, "조사 키로 심은 씨앗 보기", plugin.ExamineCrop);
            Toggle(farming, "비료로 과일나무 다시 열매 맺기", plugin.RegrowFruitTrees);

            var keys = menu.AddChild(T("단축키"));
            Key(keys, "탐험 시작·중지", plugin.ExploreKey);
            Key(keys, "탐험 중 채집·채굴 전환", plugin.ExploreModeKey);
            Key(keys, "아이템 줍기 켬·끔", plugin.PickUpKey);
            Key(keys, "내려가는 계단으로 이동", plugin.StairsDownKey);
            Key(keys, "올라가는 계단으로 이동", plugin.StairsUpKey);
            Key(keys, "영역 지정", plugin.AreaKey);
            Key(keys, "같은 대상 반복", plugin.HoldKey);
            Key(keys, "작업 중지 (추가 키)", plugin.StopKey);

            Toggle(menu, "상태 표시줄", plugin.ShowStatus);
        }

        static string TriggerName(RepeatTrigger trigger) {
            switch (trigger) {
                case RepeatTrigger.Always: return "항상";
                case RepeatTrigger.Off: return "끔";
            }
            return "키를 누르고 있을 때";
        }

        static void Toggle(UIContextMenu menu, string label, ConfigEntry<bool> entry) {
            menu.AddToggle(T(label), entry.Value, on => entry.Value = on);
        }

        static void Slider(UIContextMenu menu, string label, ConfigEntry<int> entry, int min, int max) {
            menu.AddSlider(T(label), value => ((int)value).ToString(), entry.Value, value => entry.Value = (int)value, min, max, true, false);
        }

        // A hotkey: one key, or a key with Shift, Ctrl and Alt. The whole system menu closes for the
        // key dialog, which has a button to clear the key and one to cancel.
        static void Key(UIContextMenu menu, string label, ConfigEntry<KeyboardShortcut> entry) {
            string name = T(label);
            menu.AddButton(name + ": " + Keys.Name(entry.Value), () => {
                HamMenu.CloseAll(menu);
                Keys.Ask(name, false, picked => {
                    entry.Value = picked;
                    Indicator.Flash(name + ": " + Keys.Name(picked));
                });
            });
        }

        // A key that is held, such as the repeat key: one key and no combination.
        static void Key(UIContextMenu menu, string label, ConfigEntry<KeyCode> entry) {
            string name = T(label);
            menu.AddButton(name + ": " + Keys.Name(entry.Value), () => {
                HamMenu.CloseAll(menu);
                Keys.Ask(name, true, picked => {
                    entry.Value = picked.MainKey;
                    Indicator.Flash(name + ": " + Keys.Name(picked.MainKey));
                });
            });
        }

        internal static string KeyHelp() {
            var plugin = Plugin.Instance;
            var text = new StringBuilder();
            text.Append(Keys.Name(plugin.ExploreKey.Value)).Append("  ").AppendLine(T("탐험 시작·중지"));
            text.Append(Keys.Name(plugin.ExploreModeKey.Value)).Append("  ").AppendLine(T("탐험 중 채집·채굴 전환"));
            text.Append(Keys.Name(plugin.PickUpKey.Value)).Append("  ").AppendLine(T("아이템 줍기 켬·끔"));
            text.Append(Keys.Name(plugin.StairsDownKey.Value)).Append("  ").AppendLine(T("내려가는 계단으로 이동"));
            text.Append(Keys.Name(plugin.StairsUpKey.Value)).Append("  ").AppendLine(T("올라가는 계단으로 이동"));
            text.Append(Keys.Name(plugin.HoldKey.Value)).Append(" + ").Append(T("채굴·수확")).Append("  ").AppendLine(T("같은 대상 반복"));
            text.Append(Keys.Name(plugin.HoldKey.Value)).Append(" + ").Append(T("털 깎기·빗질")).Append("  ").AppendLine(T("동물 차례로 돌기"));
            text.Append(Keys.Name(plugin.AreaKey.Value)).Append(" + ").Append(T("좌클릭")).Append("  ").AppendLine(T("영역 지정"));
            text.Append("Esc > ").Append(HamMenu.Label).Append(" > ").Append(OwnMenu).Append("  ").AppendLine(T("설정"));
            text.Append(T("지도 클릭, 이동, Esc로 멈춘다"));
            return text.ToString();
        }

        static void ShowKeys() { Dialog.Ok(KeyHelp()); }
    }
}
