using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;

namespace HamSmartAbilities {
    // Product panel additions (station line, exhaustion warning), the ingredient jump and the
    // processing windows opened from the sidebar.
    internal static partial class SmartCraft {
        internal static LayerDragGrid Processing;
        internal static Station ProcessingStation;
        static bool confirmed;
        static Thing burning; // the station whose fire the log has named
        static float lastStopNote;
        static string lastWarning = "", lastStationLine = "";

        sealed class JumpTarget {
            internal RecipeSource Source;
            internal Station Processing;
            internal string Name;
        }

        static void Say(string text) {
            Msg.SetColor(Msg.colors.Negative);
            Msg.SayRaw(text);
        }

        // ---- product panel -------------------------------------------------------------------

        const float InfoWidth = 420f, LineHeight = 20f, WarnHeight = 36f, HintHeight = 18f;

        static RectTransform InfoBlock(LayerCraft layer) {
            var host = layer.info1.transform;
            var found = host.Find("HamInfo");
            if (found) return (RectTransform)found;
            if (!Ui.Font) Ui.Capture(layer);
            var block = Ui.Node("HamInfo", host);
            block.sizeDelta = new Vector2(InfoWidth, 0);
            // Sits above the spacer that keeps room for the quantity buttons.
            var options = layer.inputNum ? layer.inputNum.transform.parent : null;
            if (options && options.parent == host) block.SetSiblingIndex(Mathf.Max(0, options.GetSiblingIndex() - 1));

            var station = Ui.Label(block, "", 13, Ui.Ink);
            station.name = "Station";
            station.rectTransform.Place(new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, 1), new Vector2(0, 0), new Vector2(-130, LineHeight));
            var stamina = Ui.Label(block, "", 12, Ui.Dim, TextAnchor.MiddleRight);
            stamina.name = "Stamina";
            stamina.rectTransform.Place(new Vector2(0, 1), new Vector2(1, 1), new Vector2(1, 1), new Vector2(0, 0), new Vector2(-200, LineHeight));
            var warn = Ui.Label(block, "", 13, Ui.Bad, TextAnchor.UpperLeft, wrap: true);
            warn.name = "Warn";
            warn.rectTransform.Place(new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, 1), new Vector2(0, -LineHeight - 2), new Vector2(-118, WarnHeight - 2));
            var safe = Ui.PaperButton(block, "", 12, () => ApplySafeCount(layer), out _);
            safe.name = "Safe";
            ((RectTransform)safe.transform).Place(new Vector2(1, 1), new Vector2(1, 1), new Vector2(1, 1), new Vector2(0, -LineHeight - 2), new Vector2(112, 30));
            var hint = Ui.Label(block, "", 12, Ui.Dim);
            hint.name = "Hint";
            hint.rectTransform.Place(new Vector2(0, 0), new Vector2(1, 0), new Vector2(0, 0), new Vector2(0, 0), new Vector2(0, HintHeight));
            return block;
        }

        static Forecast ForecastOf(LayerCraft layer) {
            int count = Mathf.Max(1, layer.inputNum.Num);
            return Stamina.Simulate(layer.recipe.source.GetSPCost(layer.factory), count);
        }

        internal static void AfterRefreshProduct(LayerCraft layer) {
            if (!layer || layer.recipe == null || layer.recipe.source == null || !layer.info1) return;
            var block = InfoBlock(layer);
            bool smart = layer == Layer;
            var station = smart ? picked : null;
            if (smart) NoteFire(layer.factory, station);
            var stationText = block.Find("Station").GetComponent<Text>();
            string line = "";
            stationText.color = Ui.Ink;
            if (station != null) {
                switch (station.State) {
                    case StationState.Missing: line = SmartText.T("이 맵에 없는 설비: {0}", station.Name); stationText.color = Ui.Bad; break;
                    case StationState.Blocked: line = SmartText.T("길이 막힌 설비: {0}", station.Name); stationText.color = Ui.Bad; break;
                    default:
                        string where = station.IsHand ? "" : " (" + (station.Carried ? SmartText.T("소지품") : SmartText.T("{0}칸", station.Distance)) + ")";
                        line = SmartText.T("제작 설비: {0}", station.Name + where);
                        break;
                }
            }
            stationText.text = lastStationLine = line;
            var pc = EClass.pc;
            block.Find("Stamina").GetComponent<Text>().text = SmartText.T("스태미나 {0}/{1}", pc.stamina.value, pc.stamina.max);

            string warning = "";
            int safeCount = 0;
            bool lethal = false;
            if (layer.inputNum.Num > 0) {
                var forecast = ForecastOf(layer);
                lethal = forecast.Lethal;
                if (forecast.Lethal) warning = SmartText.T("{0}번째 제작에서 과로사할 수 있다. (HP {1})", forecast.DeathAt, pc.hp);
                else if (forecast.Risky) warning = SmartText.T("{0}번째 제작부터 스태미나가 바닥나 HP가 깎인다. (예상 피해 {1} / HP {2})", forecast.HurtAt, forecast.Damage, pc.hp);
                if (forecast.Risky && forecast.Safe >= 1) safeCount = forecast.Safe;
            }
            var warnText = block.Find("Warn").GetComponent<Text>();
            warnText.text = lastWarning = warning;
            warnText.color = lethal ? Ui.Bad : Ui.Warn;
            warnText.gameObject.SetActive(warning.Length > 0);
            var safe = block.Find("Safe");
            safe.gameObject.SetActive(safeCount > 0);
            if (safeCount > 0) safe.GetComponentInChildren<Text>().text = SmartText.T("안전 수량 {0}", safeCount);

            bool jump = smart && DecorateIngredients(layer);
            var hint = block.Find("Hint").GetComponent<Text>();
            hint.text = jump ? SmartText.T("부족한 소재를 누르면 그 제조법으로 이동한다.") : "";
            hint.gameObject.SetActive(jump);

            // The panel's layout reads each child's own size, so the block is resized directly.
            float height = LineHeight + (warning.Length > 0 ? WarnHeight : 0) + (jump ? HintHeight : 0);
            if (!Mathf.Approximately(block.sizeDelta.y, height)) {
                block.sizeDelta = new Vector2(InfoWidth, height);
                block.RebuildLayoutTo<LayerCraft>();
            }
        }

        static void ApplySafeCount(LayerCraft layer) {
            if (!layer || layer.recipe == null) return;
            var forecast = ForecastOf(layer);
            if (forecast.Safe < 1) return;
            SE.Click();
            layer.inputNum.Num = Mathf.Min(forecast.Safe, layer.inputNum.max);
            layer.RefreshProduct();
        }

        // A failed dish can set the tile of its station on fire (RecipeCard.Craft). Beside the station
        // the player sees that; from a distance only a sound tells, so the log names the station once.
        static void NoteFire(Thing thing, Station station) {
            bool fire = thing != null && !thing.isDestroyed && thing.ExistsOnMap && thing.pos.IsValid && thing.pos.cell.HasFire;
            if (!fire) {
                if (ReferenceEquals(burning, thing)) burning = null;
                return;
            }
            if (ReferenceEquals(burning, thing)) return;
            burning = thing;
            if (EClass.pc.pos.Distance(thing.pos) > 1) Say(SmartText.T("불이 붙은 설비: {0}", station != null ? station.Name : thing.Name));
        }

        // True while the window crafts at this station: at nothing for bare hands, at the station's
        // thing otherwise. A station this map lacks has no thing, and one that burned down is gone.
        static bool Holds(LayerCraft layer, Station station) {
            if (station.IsHand) return layer.factory == null;
            return station.Thing != null && !station.Thing.isDestroyed && ReferenceEquals(layer.factory, station.Thing);
        }

        // Runs before the game starts a batch. False cancels the click.
        internal static bool BeforeCraft(LayerCraft layer) {
            if (confirmed) { confirmed = false; craftable.Clear(); return true; }
            if (layer == Layer) {
                // The game crafts at layer.factory, and by hand without one. So the station that came
                // with the picked recipe is checked against it, and a window without a recipe, as
                // after a search that found nothing, crafts nothing.
                var station = picked;
                if (layer.recipe == null || station == null) { SE.Beep(); return false; }
                bool there = Holds(layer, station);
                if (!there || !station.Ready) {
                    SE.Beep();
                    Say(there ? SmartText.T("길이 막힌 설비: {0}", station.Name) : SmartText.T("이 맵에 없는 설비: {0}", station.Name));
                    return false;
                }
            }
            if (layer.recipe == null) return true;
            if (layer.inputNum.Num > 0 && Plugin.Instance.ConfirmLethal.Value) {
                var forecast = ForecastOf(layer);
                if (forecast.Lethal) {
                    Dialog.YesNo(SmartText.T("{0}번째 제작에서 과로사할 수 있다. 정말로 제작할 거야?", forecast.DeathAt), () => {
                        if (!layer) return;
                        confirmed = true;
                        layer.OnClickCraft();
                        confirmed = false;
                    });
                    return false;
                }
            }
            craftable.Clear();
            return true;
        }

        // ---- ingredient jump -----------------------------------------------------------------

        static JumpTarget FindJump(Recipe recipe, Recipe.Ingredient ingredient) {
            var ids = new List<string> { ingredient.id };
            ids.AddRange(ingredient.idOther);
            if (!ingredient.useCat) {
                foreach (string id in ids)
                    if (id != recipe.id && sources.TryGetValue(id, out var source)) return new JumpTarget { Source = source, Name = source.Name };
                foreach (string id in ids)
                    if (processed.TryGetValue(id, out var station)) return new JumpTarget { Processing = station, Name = station.Name };
                return null;
            }
            RecipeSource fallback = null;
            foreach (var source in sources.Values) {
                if (source.id == recipe.id) continue;
                bool match = false;
                try { foreach (string id in ids) if (source.row.Category.IsChildOf(id)) { match = true; break; } } catch (Exception) { }
                if (!match) continue;
                if (best[source.id].Ready) return new JumpTarget { Source = source, Name = source.Name };
                fallback = fallback ?? source;
            }
            return fallback == null ? null : new JumpTarget { Source = fallback, Name = fallback.Name };
        }

        static bool Short(Recipe.Ingredient ingredient) {
            var thing = ingredient.thing;
            return thing == null || thing.isDestroyed || thing.Num < ingredient.req;
        }

        // Marks the slots of missing ingredients that can be made here and makes them lead to that recipe.
        static bool DecorateIngredients(LayerCraft layer) {
            var recipe = layer.recipe;
            var grid = layer.info1.ddList;
            if (!grid || !grid.list) return false;
            bool any = false;
            foreach (var slot in grid.list.GetComponentsInChildren<ButtonGrid>()) {
                var badge = slot.transform.Find("HamJump");
                var ingredient = slot.ing;
                JumpTarget target = null;
                if (ingredient != null && !string.IsNullOrEmpty(ingredient.id) && !ingredient.optional && recipe.ingredients.Contains(ingredient) && Short(ingredient))
                    target = FindJump(recipe, ingredient);
                if (target == null) { if (badge) badge.gameObject.SetActive(false); continue; }
                any = true;
                if (!badge) {
                    var image = Ui.Box(slot.transform, "HamJump", Color.white, Ui.Hammer);
                    if (!Ui.Hammer) image.color = Ui.Warn;
                    image.raycastTarget = true;
                    image.rectTransform.Place(new Vector2(0, 1), new Vector2(0, 1), new Vector2(.5f, .5f), new Vector2(9, -9), new Vector2(28, 28));
                    var button = image.gameObject.AddComponent<Button>();
                    button.targetGraphic = image;
                    button.navigation = new Navigation { mode = Navigation.Mode.None };
                    badge = image.transform;
                }
                badge.gameObject.SetActive(true);
                var jump = target;
                var click = badge.GetComponent<Button>().onClick;
                click.RemoveAllListeners();
                click.AddListener(() => Plugin.Guard("jump", () => Jump(jump)));
                if (ingredient.thing == null) {
                    slot.onClick.RemoveAllListeners();
                    slot.onClick.AddListener(() => Plugin.Guard("jump", () => Jump(jump)));
                }
            }
            return any;
        }

        static void Jump(JumpTarget target) {
            if (!Layer) return;
            if (target.Processing != null) { OpenProcessing(target.Processing); return; }
            SE.Click();
            if (Layer.recipe != null) backStack.Add(Layer.recipe.id);
            Node = "all";
            ClearSearch();
            Rebuild(target.Source.id);
        }

        static void GoBack() {
            if (!Layer || backStack.Count == 0) return;
            SE.Click();
            string id = backStack[backStack.Count - 1];
            backStack.RemoveAt(backStack.Count - 1);
            Node = "all";
            ClearSearch();
            Rebuild(id);
        }

        // ---- processing stations ---------------------------------------------------------------

        // Sawmills, spinners and the like keep the game's own processing window; the sidebar stays beside it.
        internal static void OpenProcessing(Station station) {
            if (station == null || !station.Ready || station.Crafter == null || station.Thing == null || station.Thing.isDestroyed) {
                SE.Beep();
                if (station != null) Say(SmartText.T("길이 막힌 설비: {0}", station.Name));
                return;
            }
            SE.Click();
            Node = "pr:" + station.Key;
            if (Layer) Layer.Close();
            CloseProcessing();
            var grid = LayerDragGrid.CreateCraft(station.Crafter);
            if (!grid) return;
            Processing = grid;
            ProcessingStation = station;
            Window host = grid.info && grid.info.window ? grid.info.window : grid.windows.FirstOrDefault();
            if (host) tree = TreePanel.Attach((RectTransform)host.transform, 520f, false);
        }

        static void CloseProcessing() {
            if (Processing) Processing.Close();
            Processing = null;
            ProcessingStation = null;
        }

        // The processing window repeats until the ingredients run out. Stop before stamina goes below zero.
        internal static bool AllowRepeat(LayerDragGrid grid) {
            if (!Plugin.Instance.StopBeforeExhaustion.Value || EClass.pc == null) return true;
            var ai = EClass.pc.ai as AI_UseCrafter;
            if (ai == null || ai.crafter == null || ai.layer != grid) return true;
            return HasStamina(Stamina.WorstCost(ai.crafter.GetCostSp(ai)));
        }

        // The first round, which the game starts as soon as the slots of the window are filled
        // (InvOwnerCraft.TryStartCraft), follows the same rule. False leaves the things in their slots,
        // as the game does when the station has no fuel.
        internal static bool AllowStart(InvOwnerCraft owner) {
            if (!Plugin.Instance.StopBeforeExhaustion.Value || EClass.pc == null || owner.crafter == null) return true;
            var grid = owner.dragGrid;
            if (!grid) return true;
            var slots = grid.GetTargets();
            if (slots.Contains(null)) return true; // an empty slot: the game does not start either
            // What a round costs depends on what lies in the slots (TraitCrafter.GetSource).
            var round = new AI_UseCrafter { crafter = owner.crafter, layer = grid, ings = slots };
            if (owner.crafter.GetSource(round) == null) return true;
            return HasStamina(Stamina.WorstCost(owner.crafter.GetCostSp(round)));
        }

        // False, with a line in the log, when a round at this cost could bring stamina below zero.
        static bool HasStamina(int cost) {
            int stamina = EClass.pc.stamina.value;
            if (cost <= 0 || stamina >= cost) return true;
            if (Time.unscaledTime - lastStopNote > 1f) {
                lastStopNote = Time.unscaledTime;
                Say(SmartText.T("스태미나가 바닥나 가공을 멈췄다. (스태미나 {0})", stamina));
            }
            return false;
        }

        // ---- test steps (scripts/qa) -------------------------------------------------------------

        internal static string Automate(string[] p) {
            switch (p[0]) {
                case "node":
                    if (p[1].StartsWith("pr:")) { OpenProcessing(NodeStation(p[1])); return Processing ? "processing " + ProcessingStation.Name : "ERROR not opened"; }
                    SelectNode(p[1]);
                    return State();
                case "select": Rebuild(p[1]); return State();
                case "count": Layer.inputNum.Num = int.Parse(p[1]); Layer.RefreshProduct(); return State();
                case "search":
                    if (tree != null && tree.SearchField) tree.SearchField.text = p.Length > 1 ? p[1] : "";
                    else SetSearch(p.Length > 1 ? p[1] : "");
                    return State();
                case "order": ToggleOrder(); return State();
                case "favorites":
                    // The isolated player starts from a copy of the live config, so a scenario sets the list first.
                    TreePanel.SetFavorites(p.Length > 1 ? p[1] : "");
                    if (tree != null) tree.Refresh();
                    return "favorites=" + string.Join(",", TreePanel.Favorites);
                case "star":
                    TreePanel.ToggleFavorite(p[1]);
                    if (tree != null) tree.Refresh();
                    return "favorites=" + string.Join(",", TreePanel.Favorites);
                case "expect-favorites": {
                    string list = string.Join(",", TreePanel.Favorites);
                    string wanted = p.Length > 1 ? p[1] : "";
                    return list == wanted ? "ok favorites=" + list : "ERROR expected favorites [" + wanted + "], have [" + list + "]";
                }
                case "jump": {
                    var recipe = Layer.recipe;
                    var target = FindJump(recipe, recipe.ingredients[int.Parse(p[1])]);
                    if (target == null) return "ERROR no jump target";
                    Jump(target);
                    return target.Processing != null ? "processing " + target.Name : State();
                }
                case "back": GoBack(); return State();
                case "safe": ApplySafeCount(Layer); return State();
                case "craft": Layer.OnClickCraft(); return "craft requested";
                case "state": return State();
                case "expect": {
                    string state = State();
                    return state.Contains(p[1]) ? "ok " + p[1] : "ERROR expected [" + p[1] + "] in " + state;
                }
                case "expect-have": {
                    int have = EClass.pc.things.List(t => t.id == p[1]).Sum(t => t.Num);
                    return have >= int.Parse(p[2]) ? "ok " + p[1] + "=" + have : "ERROR expected " + p[2] + " " + p[1] + ", have " + have;
                }
                case "expect-stamina": {
                    int stamina = EClass.pc.stamina.value;
                    return stamina >= int.Parse(p[1]) ? "ok stamina=" + stamina : "ERROR stamina " + stamina + " below " + p[1];
                }
                case "expect-idle":
                    // After a craft or a processing round that the mod must have refused.
                    return EClass.pc.ai is AI_UseCrafter ? "ERROR the character is crafting" : "ok idle";
                case "craftables":
                    return string.Join(", ", Layer.list.objects.OfType<Recipe>()
                        .Where(r => !ReferenceEquals(r, separator) && r.idSkin == 0 && StationOf(r) != null && StationOf(r).Ready && IsCraftable(r))
                        .Select(r => r.id + "@" + StationOf(r).Key));
                case "jumps": {
                    var recipe = Layer.recipe;
                    return string.Join(", ", recipe.ingredients.Select((ing, i) => {
                        var target = Short(ing) ? FindJump(recipe, ing) : null;
                        return i + ":" + ing.id + (Short(ing) ? "(short)" : "") + "=>" + (target == null ? "-" : target.Processing != null ? "pr:" + target.Processing.Key : target.Source.id);
                    }));
                }
                case "have": return p[1] + "=" + EClass.pc.things.List(t => t.id == p[1]).Sum(t => t.Num) + " stamina=" + EClass.pc.stamina.value
                    + " ai=" + (EClass.pc.ai == null ? "-" : EClass.pc.ai.GetType().Name + "/" + EClass.pc.ai.status);
                case "process": {
                    // Puts the first matching stack of the backpack into the processing window, like a drag.
                    var grid = Processing;
                    if (!grid) return "ERROR no processing window";
                    var thing = EClass.pc.things.List(t => t.id == p[1]).FirstOrDefault();
                    if (thing == null) return "ERROR no " + p[1];
                    grid.buttons[0].SetCardGrid(thing, grid.owner);
                    grid.owner.OnProcess(thing);
                    return "processing " + thing.Name;
                }
                case "tree":
                    return "pc@" + EClass.pc.pos + "; " + string.Join("; ", Categories.Select(c => "cat:" + c.Id + "=" + c.Name + "/" + c.Count)
                        .Concat(All.Select(s => (s.Factory ? "st:" : "pr:") + s.Key + "=" + s.Name + "/" + s.State + "/" + s.Distance + "/" + s.Sources.Count
                            + (s.Thing != null && s.Thing.ExistsOnMap ? "@" + s.Thing.pos : ""))));
                case "hooks": return Plugin.HookFailures.Count == 0 ? "all hooks installed" : "ERROR failed hooks: " + string.Join(", ", Plugin.HookFailures);
                default: return SmartTrain.Automate(p);
            }
        }

        static string State() {
            if (Processing) return "processing " + ProcessingStation.Name;
            if (!Layer) return "closed";
            var recipe = Layer.recipe;
            int rows = Layer.list.objects.Count(o => !ReferenceEquals(o, separator));
            return "node=" + Node + " rows=" + rows + " blocked=" + blockedCount + " recipe=" + (recipe == null ? "-" : recipe.id)
                + " factory=" + (Layer.factory == null ? "-" : Layer.factory.id) + " num=" + Layer.inputNum.Num + "/" + Layer.inputNum.max
                + " back=" + backStack.Count + " line=[" + lastStationLine + "] warn=[" + lastWarning + "]";
        }
    }

    // Harmony entry points. Each one only forwards; a failure inside never breaks the game's own method.
    internal static class Hooks {
        // The name Plugin.HookFailures has for the check before a craft, when its patch failed.
        internal const string CraftCheck = "LayerCraft.OnClickCraft";

        internal static void Install(Plugin plugin) {
            plugin.Hook(typeof(LayerCraft), "RefreshProduct", postfix: nameof(AfterRefreshProduct));
            plugin.Hook(typeof(LayerCraft), "OnClickCraft", prefix: nameof(BeforeCraft));
            plugin.Hook(typeof(LayerCraft), "OnKill", prefix: nameof(BeforeKill));
            plugin.Hook(typeof(LayerDragGrid), "RepeatAI", postfix: nameof(AfterRepeatAI), getter: true);
            plugin.Hook(typeof(InvOwnerCraft), "TryStartCraft", prefix: nameof(BeforeStartCraft));
            plugin.Hook(typeof(UIContextMenuManager), "Create", postfix: nameof(AfterCreateMenu));
            plugin.Hook(typeof(DramaCustomSequence), "Build", postfix: nameof(AfterBuildTalks));
        }

        // The label of the mod's submenu inside the one every Ham mod shares (shared/HamMenu).
        internal const string OwnMenu = "Smart Crafting", TrainMenu = "Smart Training";

        // The menu the game opens with Esc gets Ham > Smart Crafting and Ham > Smart Training, with the mod's switches.
        static void AfterCreateMenu(string menuName, UIContextMenu __result) {
            if (menuName != HamShared.HamMenu.SystemMenu || !__result || !Plugin.Instance) return;
            Plugin.Guard("system menu", () => {
                var plugin = Plugin.Instance;
                var menu = HamShared.HamMenu.Child(HamShared.HamMenu.In(__result), OwnMenu);
                menu.AddToggle(SmartText.T("만들 수 있는 것 먼저"), plugin.CraftableFirst.Value, on => plugin.CraftableFirst.Value = on);
                menu.AddToggle(SmartText.T("과로사할 수 있는 제작은 먼저 묻기"), plugin.ConfirmLethal.Value, on => plugin.ConfirmLethal.Value = on);
                menu.AddToggle(SmartText.T("스태미나가 바닥나기 전에 가공 멈추기"), plugin.StopBeforeExhaustion.Value, on => plugin.StopBeforeExhaustion.Value = on);
                var training = HamShared.HamMenu.Child(HamShared.HamMenu.In(__result), TrainMenu);
                training.AddToggle(SmartText.T("트레이너와 계약해야 사용한다"), plugin.RequireContract.Value, on => plugin.RequireContract.Value = on);
            });
        }

        // A trainer's conversation gets the choice that makes the contract.
        static void AfterBuildTalks(DramaCustomSequence __instance, Chara c) {
            Plugin.Guard("trainer talk", () => TrainPact.Extend(__instance, c));
        }

        static void AfterRefreshProduct(LayerCraft __instance) {
            Plugin.Guard("product panel", () => SmartCraft.AfterRefreshProduct(__instance));
        }

        static bool BeforeCraft(LayerCraft __instance) {
            try { return SmartCraft.BeforeCraft(__instance); }
            catch (Exception e) { Plugin.Warn("craft check failed: " + e); return true; }
        }

        // The game reads recipe.id while closing; a window whose list stayed empty has no recipe.
        static bool BeforeKill(LayerCraft __instance) => __instance.recipe != null;

        // A check that fails lets the game go on: the mod must never be what stops a station from working.
        static void AfterRepeatAI(LayerDragGrid __instance, ref bool __result) {
            if (!__result) return;
            try { __result = SmartCraft.AllowRepeat(__instance); }
            catch (Exception e) { Plugin.Warn("repeat check failed: " + e); }
        }

        static bool BeforeStartCraft(InvOwnerCraft __instance) {
            try { return SmartCraft.AllowStart(__instance); }
            catch (Exception e) { Plugin.Warn("processing check failed: " + e); return true; }
        }
    }
}
