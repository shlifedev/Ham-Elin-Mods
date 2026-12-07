using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;

namespace HamSmartAbilities {
    internal sealed class CategoryNode {
        internal string Id, Name;
        internal RecipeSource Sample; // the lowest-level recipe of the category; its product is the sidebar icon
        internal int Count;
    }

    // Drives the game's own crafting window (LayerCraft) as one list over every station of the map.
    // The window keeps its vanilla parts; this class feeds the list, switches the station per recipe
    // and adds the sidebar, the order toggle and the ingredient jump.
    internal static partial class SmartCraft {
        internal static LayerCraft Layer;
        internal static List<Station> All = new List<Station>();
        internal static readonly List<CategoryNode> Categories = new List<CategoryNode>();
        internal static int TotalCount;
        internal static string Node = "all";
        internal static string Search = "";

        static readonly Dictionary<string, Station> best = new Dictionary<string, Station>(StringComparer.Ordinal);
        static readonly Dictionary<string, RecipeSource> sources = new Dictionary<string, RecipeSource>(StringComparer.Ordinal);
        static readonly Dictionary<Recipe, Station> stationOf = new Dictionary<Recipe, Station>();
        static readonly Dictionary<string, bool> craftable = new Dictionary<string, bool>(StringComparer.Ordinal);
        static readonly Dictionary<string, string> haystacks = new Dictionary<string, string>(StringComparer.Ordinal);
        static readonly List<string> backStack = new List<string>();
        static Dictionary<string, Station> processed = new Dictionary<string, Station>(StringComparer.Ordinal);
        static readonly Recipe separator = new Recipe();
        // The station that came with the picked recipe: the one behind layer.factory. It is kept,
        // because the list can be refilled without that recipe, and the sidebar would then give it another.
        static Station picked;
        static int blockedCount;
        static string lastRecipe;
        static TreePanel tree;
        static Graphic orderMark;
        static Button backButton;
        static Text backLabel;

        internal static bool CraftableFirst {
            get => Plugin.Instance.CraftableFirst.Value;
            set => Plugin.Instance.CraftableFirst.Value = value;
        }

        internal static void Open() {
            if (EClass.pc == null || EClass._map == null) return;
            CloseProcessing();
            if (Layer) Layer.Close();
            Scan();
            if (Node.StartsWith("pr:") || NodeStation(Node) == null && Node.StartsWith("st:")) Node = "all";
            var layer = EClass.ui.AddLayer<LayerCraft>();
            Layer = layer;
            picked = null;
            burning = null;
            layer.factory = null;
            layer.transFuel.SetActive(false);
            layer.list.captureScreen = false;
            Plugin.Guard("decorate", () => Decorate(layer));
            layer.list.callbacks = new UIList.Callback<Recipe, ButtonGrid> {
                onClick = (recipe, button) => { if (!ReferenceEquals(recipe, separator)) Pick(recipe, button, true); },
                onRedraw = (recipe, button, index) => DrawRow(recipe, button),
                onList = mode => FillList()
            };
            layer.list.sortMode = UIList.SortMode.ByLevel;
            Rebuild(lastRecipe);
            // A search or a sidebar row kept from the last time can leave the list empty, and the
            // game's window has nothing to show without a recipe. It opens on everything instead.
            if (layer.recipe == null && (Node != "all" || Search.Length > 0)) {
                Node = "all";
                ClearSearch();
                Rebuild(lastRecipe);
            }
        }

        static void ClearSearch() {
            Search = "";
            if (tree != null && tree.SearchField) tree.SearchField.SetTextWithoutNotify("");
        }

        static void Scan() {
            All = Stations.Scan();
            // The check before a craft is what refuses a station that cannot be used. Without it
            // such stations are left out, so their recipes cannot be crafted by hand or through walls.
            if (Plugin.HookFailures.Contains(Hooks.CraftCheck)) All.RemoveAll(s => !s.Ready);
            processed = Stations.ProcessedProducts(All);
            best.Clear(); sources.Clear(); craftable.Clear(); haystacks.Clear(); Categories.Clear();
            // The list is sorted ready stations first, so the first owner of a recipe is its nearest
            // ready station. A later one takes its place only when the first has run out of fuel and
            // the later one has some.
            foreach (var station in All) {
                if (!station.Factory) continue;
                foreach (var source in station.Sources) {
                    if (best.TryGetValue(source.id, out var known) && (known.Fuelled || !station.Ready || !station.Fuelled)) continue;
                    best[source.id] = station;
                    sources[source.id] = source;
                }
            }
            TotalCount = sources.Count;
            var counts = new Dictionary<string, CategoryNode>(StringComparer.Ordinal);
            foreach (var source in sources.Values) {
                string id = CategoryOf(source);
                if (id == null) continue;
                if (!counts.TryGetValue(id, out var node)) {
                    counts[id] = node = new CategoryNode { Id = id, Name = EClass.sources.categories.map[id].GetName() };
                    Categories.Add(node);
                }
                node.Count++;
                if (node.Sample == null || source.row.LV < node.Sample.row.LV) node.Sample = source;
            }
        }

        // The same grouping as the tabs of the game's crafting window.
        static string CategoryOf(RecipeSource source) {
            try {
                var row = source.row.Category.GetSecondRoot();
                if (row.id != "lightsource" && row.IsChildOf("armor")) return "armor";
                return row.id;
            } catch (Exception) { return null; }
        }

        internal static Station NodeStation(string node) {
            if (node == null || node.Length < 4 || node[2] != ':') return null;
            string kind = node.Substring(0, 2), key = node.Substring(3);
            if (kind != "st" && kind != "pr") return null;
            return All.FirstOrDefault(s => s.Key == key && s.Factory == (kind == "st"));
        }

        static Station StationFor(RecipeSource source) {
            var chosen = Node.StartsWith("st:") ? NodeStation(Node) : null;
            if (chosen != null && chosen.SourceIds.Contains(source.id)) return chosen;
            return best.TryGetValue(source.id, out var station) ? station : null;
        }

        internal static Station StationOf(Recipe recipe) {
            if (recipe == null) return null;
            if (stationOf.TryGetValue(recipe, out var station)) return station;
            return recipe.source != null ? StationFor(recipe.source) : null;
        }

        sealed class Entry {
            internal Recipe Recipe;
            internal bool Ok;
            internal int Sort;
        }

        static void FillList() {
            var layer = Layer;
            stationOf.Clear();
            var only = Node.StartsWith("st:") ? NodeStation(Node) : null;
            string category = Node.StartsWith("cat:") ? Node.Substring(4) : null;
            string needle = (Search ?? "").Trim().ToLowerInvariant();
            bool group = CraftableFirst;
            var entries = new List<Entry>();
            foreach (var source in only != null ? (IEnumerable<RecipeSource>)only.Sources : sources.Values) {
                if (category != null && CategoryOf(source) != category) continue;
                // Text that is known already is searched before the recipe is made, so typing only
                // builds the recipes it lists.
                if (needle.Length > 0 && haystacks.TryGetValue(source.id, out var text) && !text.Contains(needle)) continue;
                var station = only ?? best[source.id];
                var recipe = Recipe.Create(source);
                recipe.BuildIngredientList();
                if (needle.Length > 0 && !Haystack(recipe).Contains(needle)) continue;
                // Whether a recipe can be made right now only decides the grouping.
                bool ok = !group || station.Ready && IsCraftable(recipe);
                int sort = recipe.GetSortVal();
                entries.Add(new Entry { Recipe = recipe, Ok = ok, Sort = sort });
                stationOf[recipe] = station;
                var skins = source.row.skins;
                if (skins != null && skins.Length != 0 && !source.row.HasTag(CTAG.noSkinRecipe)) {
                    for (int i = 0; i < skins.Length; i++) {
                        var skin = Recipe.Create(source);
                        skin.BuildIngredientList();
                        skin.idSkin = i + 1;
                        entries.Add(new Entry { Recipe = skin, Ok = ok, Sort = sort });
                        stationOf[skin] = station;
                    }
                }
            }
            var ordered = entries.OrderBy(e => group && !e.Ok ? 1 : 0).ThenByDescending(e => e.Sort).ToList();
            blockedCount = ordered.Count(e => !e.Ok);
            bool divided = false;
            foreach (var entry in ordered) {
                if (group && !entry.Ok && !divided) {
                    divided = true;
                    if (blockedCount < ordered.Count) layer.list.Add(separator);
                }
                layer.list.Add(entry.Recipe);
            }
        }

        static bool IsCraftable(Recipe recipe) {
            if (craftable.TryGetValue(recipe.id, out bool known)) return known;
            bool result;
            try { result = recipe.IsCraftable(); } catch (Exception) { result = false; }
            return craftable[recipe.id] = result;
        }

        // Product name plus ingredient names, for the search box.
        static string Haystack(Recipe recipe) {
            if (haystacks.TryGetValue(recipe.id, out var text)) return text;
            var parts = new List<string>();
            try { parts.Add(recipe.GetName()); } catch (Exception) { }
            foreach (var ingredient in recipe.ingredients)
                try { parts.Add(ingredient.GetName()); } catch (Exception) { }
            return haystacks[recipe.id] = string.Join("\n", parts).ToLowerInvariant();
        }

        static void DrawRow(Recipe recipe, ButtonGrid button) {
            bool divider = ReferenceEquals(recipe, separator);
            foreach (Transform child in button.transform)
                if (child.name == "icon (1)" || child.name == "mask") child.gameObject.SetActive(!divider);
            var stationLabel = RowStation(button);
            if (divider) {
                button.Reset();
                button.recipe = null;
                button.mainText.SetText("······ " + SmartText.T("만들 수 없음 ({0})", blockedCount) + " ······", FontColor.Bad);
                button.subText.text = "";
                button.subText2.text = "";
                stationLabel.text = "";
                button.SetTooltip(null, enable: false);
                return;
            }
            if (recipe.ingredients.Count == 0) recipe.BuildIngredientList();
            button.SetCraftRecipe(recipe, ButtonGrid.Mode.Recipe);
            if (!EClass.player.recipes.hoveredRecipes.Contains(recipe.id)) button.Attach("recipe_new", rightAttach: false);
            if (recipe.HasFirstTimeBonus()) button.Attach("recipe_firstTime", rightAttach: false).GetComponent<Image>().SetAlpha(recipe.idSkin == 0 ? 1f : .5f);
            var station = StationOf(recipe);
            bool ready = station == null || station.Ready;
            if (!ready) button.mainText.SetText(button.mainText.text, FontColor.Bad);
            stationLabel.text = station == null ? "" : station.Name;
            stationLabel.color = ready ? Ui.Dim : Ui.Bad;
        }

        static Text RowStation(ButtonGrid button) {
            var found = button.transform.Find("HamStation");
            if (found) return found.GetComponent<Text>();
            var label = Ui.Label(button.transform, "", 12, Ui.Dim, TextAnchor.MiddleRight);
            label.name = "HamStation";
            label.rectTransform.Place(new Vector2(1, 0), new Vector2(1, 1), new Vector2(1, .5f), new Vector2(-186, 0), new Vector2(150, 0));
            return label;
        }

        static void Pick(Recipe recipe, ButtonGrid button, bool sound) {
            var layer = Layer;
            if (layer.recipe != null && layer.recipe.source != null) layer.recipe.SaveLastIngredients();
            layer.recipe = recipe;
            picked = StationOf(recipe);
            ApplyStation(layer, picked);
            if (sound) SE.Play("click_recipe");
            layer.RefreshRecipe(first: true);
            EClass.player.recipes.hoveredRecipes.Add(recipe.id);
            if (button) button.Dettach("recipe_new");
            layer.list.Select(recipe);
            lastRecipe = recipe.id;
        }

        // The game's window crafts at layer.factory. Each recipe brings its own station.
        static void ApplyStation(LayerCraft layer, Station station) {
            var thing = station != null && station.State != StationState.Missing ? station.Thing : null;
            layer.factory = thing;
            bool fuel = thing != null && thing.trait.IsRequireFuel;
            layer.transFuel.SetActive(fuel);
            if (!fuel) return;
            layer.buttonRefuel.SetOnClick(() => {
                foreach (Window window in layer.windows) window.SetInteractable(enable: false, 0f);
                LayerDragGrid.Create(new InvOwnerRefuel(thing)).SetOnKill(() => { if (layer) layer.OnEndCraft(); });
            });
            layer.buttonAutoRefuel.SetOnClick(() => {
                SE.Click();
                thing.autoRefuel = !thing.autoRefuel;
                layer.RefreshProduct();
            });
        }

        // sidebar: false when nothing the sidebar shows has changed, as after typing in the search box.
        static void Rebuild(string selectId, bool sidebar = true) {
            var layer = Layer;
            if (!layer) return;
            layer.list.List();
            if (sidebar && tree != null) tree.Refresh();
            RefreshHeader();
            Recipe pick = null, first = null;
            foreach (object o in layer.list.objects) {
                if (!(o is Recipe recipe) || ReferenceEquals(recipe, separator)) continue;
                if (first == null) first = recipe;
                if (selectId != null && recipe.id == selectId && recipe.idSkin == 0) { pick = recipe; break; }
            }
            pick = pick ?? first;
            if (pick == null) return;
            layer.list.Scroll(pick);
            Pick(pick, layer.list.GetComp<ButtonGrid>(pick), false);
        }

        internal static void SelectNode(string node) {
            SE.Click();
            backStack.Clear();
            Node = node;
            if (!Layer) { Open(); return; }
            Rebuild(Layer.recipe != null ? Layer.recipe.id : null);
        }

        internal static void SetSearch(string text) {
            Search = text ?? "";
            if (Layer) Rebuild(Layer.recipe != null ? Layer.recipe.id : null, false);
        }

        static void ToggleOrder() {
            SE.Click();
            CraftableFirst = !CraftableFirst;
            Rebuild(Layer && Layer.recipe != null ? Layer.recipe.id : null);
        }

        static void RefreshHeader() {
            if (orderMark) orderMark.enabled = CraftableFirst;
            if (backButton) {
                string target = backStack.Count > 0 ? backStack[backStack.Count - 1] : null;
                backButton.gameObject.SetActive(target != null && sources.ContainsKey(target));
                if (target != null && sources.TryGetValue(target, out var source)) backLabel.text = SmartText.T("◀ 돌아가기: {0}", source.Name.ToTitleCase());
            }
        }

        static void Decorate(LayerCraft layer) {
            Ui.Capture(layer);
            var window = layer.windowList;
            var listRect = (RectTransform)window.transform;
            window.SetCaption(SmartText.T("제조법"));
            tree = TreePanel.Attach(listRect, 0, true);

            // "Craftable first" check box in the caption row of the list window.
            var toggle = Ui.Node("HamOrder", listRect);
            toggle.gameObject.AddComponent<LayoutElement>().ignoreLayout = true;
            toggle.Place(new Vector2(1, 1), new Vector2(1, 1), new Vector2(1, 1), new Vector2(-16, -9), new Vector2(210, 24));
            var hit = toggle.gameObject.AddComponent<Image>();
            Ui.Clickable(hit, ToggleOrder);
            var label = Ui.Label(toggle, SmartText.T("만들 수 있는 것 먼저"), 13, Ui.Ink, TextAnchor.MiddleRight);
            label.rectTransform.Stretch(0, 0, 6, 0);
            // A drawn check box: frame, paper inside, filled square when on. It reads the same on every skin.
            float boxX = -(label.preferredWidth + 13);
            var box = Ui.Box(toggle, "Box", new Color(Ui.Tint.r, Ui.Tint.g, Ui.Tint.b, .75f));
            box.raycastTarget = false;
            box.rectTransform.Place(new Vector2(1, .5f), new Vector2(1, .5f), new Vector2(1, .5f), new Vector2(boxX, 0), new Vector2(15, 15));
            var inside = Ui.Box(box.transform, "Paper", new Color(.96f, .92f, .82f, 1f));
            inside.raycastTarget = false;
            inside.rectTransform.Stretch(1.5f, 1.5f, 1.5f, 1.5f);
            var mark = Ui.Box(box.transform, "Mark", Ui.Heading);
            mark.raycastTarget = false;
            mark.rectTransform.Stretch(3.5f, 3.5f, 3.5f, 3.5f);
            orderMark = mark;

            // "Back" button over the product window, shown after jumping to an ingredient's recipe.
            var product = layer.windows.FirstOrDefault(w => w != window);
            if (product) {
                backButton = Ui.PaperButton(product.transform, "", 12, GoBack, out backLabel);
                backButton.gameObject.AddComponent<LayoutElement>().ignoreLayout = true;
                ((RectTransform)backButton.transform).Place(new Vector2(1, 1), new Vector2(1, 1), new Vector2(1, 1), new Vector2(-62, -10), new Vector2(210, 28));
                backButton.gameObject.SetActive(false);
            }
            FitToScreen(layer);
        }

        // The sidebar widens the layout to the left. Slide both windows right when it would leave the screen.
        static void FitToScreen(LayerCraft layer) {
            var canvas = (RectTransform)layer.transform;
            var listRect = (RectTransform)layer.windowList.transform;
            float half = canvas.rect.width / 2f;
            float left = listRect.anchoredPosition.x - listRect.rect.width * listRect.pivot.x - TreePanel.Gap - TreePanel.Width - 10f;
            float shift = -half - left;
            if (shift <= 0) return;
            float right = float.MinValue;
            foreach (Window window in layer.windows) {
                var rect = (RectTransform)window.transform;
                right = Mathf.Max(right, rect.anchoredPosition.x + rect.rect.width * (1f - rect.pivot.x));
            }
            shift = Mathf.Min(shift, Mathf.Max(0, half - right - 6f));
            foreach (Window window in layer.windows) {
                var rect = (RectTransform)window.transform;
                rect.anchoredPosition += new Vector2(shift, 0);
            }
        }

        internal static void Tick() {
            if (Layer == null && Processing == null) return;
            if (!Layer && !ReferenceEquals(Layer, null)) { Layer = null; if (!Processing) tree = null; }
            if (!Processing && !ReferenceEquals(Processing, null)) { Processing = null; ProcessingStation = null; }
        }
    }
}
