using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace HamSmartCrafting {
    // The sidebar on the left of the crafting windows: every category and every station of this map.
    // Stations that cannot be used stay listed in red. Starred rows repeat in a group at the top.
    internal sealed class TreePanel {
        internal const float Width = 236f, Gap = 13f;
        const float IconSize = 26f;
        const float RowHeight = 25f;
        static readonly Color StarOn = new Color(.78f, .53f, .08f, 1f);
        static List<string> favorites;
        static float scrollY; // shared by the recipe window and the processing windows

        sealed class RowSpec {
            internal string Key, Name, Right;
            // The picture left of the name: a plain sprite, or a thing drawn by the game with its material tint.
            internal Sprite Icon;
            internal RenderRow IconRow;
            internal Card IconCard;
            internal int IconTint;
            internal Color Color;
            internal Action OnClick;
        }

        // Sidebar keys ("st:workbench", "pr:sawmill", "cat:meal") in the order they were starred.
        internal static List<string> Favorites {
            get {
                if (favorites == null)
                    favorites = new List<string>((Plugin.Instance.Favorites.Value ?? "").Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries));
                return favorites;
            }
        }

        internal static void ToggleFavorite(string key) {
            if (!Favorites.Remove(key)) Favorites.Add(key);
            Plugin.Instance.Favorites.Value = string.Join(",", Favorites);
        }

        internal static void SetFavorites(string list) {
            Plugin.Instance.Favorites.Value = list;
            favorites = null;
        }
        internal RectTransform Root;
        internal InputField SearchField;
        RectTransform content;

        // window: the game window the panel hangs on. height 0 follows the window's own height.
        internal static TreePanel Attach(RectTransform window, float height, bool withSearch) {
            var panel = new TreePanel();
            var root = panel.Root = Ui.Node("HamTree", window);
            root.gameObject.AddComponent<LayoutElement>().ignoreLayout = true;
            if (height > 0) root.Place(new Vector2(0, 1), new Vector2(0, 1), new Vector2(1, 1), new Vector2(-Gap, 0), new Vector2(Width, height));
            else root.Place(new Vector2(0, 0), new Vector2(0, 1), new Vector2(1, .5f), new Vector2(-Gap, 0), new Vector2(Width, 0));
            Ui.Paper(root);

            var title = Ui.Label(root, SmartText.T("똑똑한 제작"), 14, Ui.Heading);
            title.rectTransform.Place(new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, 1), new Vector2(24, -16), new Vector2(-40, 22));
            var place = Ui.Label(root, EClass._zone.Name, 11, Ui.Dim, TextAnchor.MiddleRight);
            place.rectTransform.Place(new Vector2(0, 1), new Vector2(1, 1), new Vector2(1, 1), new Vector2(-22, -17), new Vector2(-120, 22));
            var rule = Ui.Box(root, "Rule", new Color(Ui.Tint.r, Ui.Tint.g, Ui.Tint.b, .28f));
            rule.raycastTarget = false;
            rule.rectTransform.Place(new Vector2(0, 1), new Vector2(1, 1), new Vector2(.5f, 1), new Vector2(0, -41), new Vector2(-40, 1));

            float top = 50f;
            if (withSearch) { panel.BuildSearch(root); top = 82f; }

            var scroll = Ui.Node("Scroll", root);
            scroll.Stretch(14, 20, 12, top);
            scroll.gameObject.AddComponent<RectMask2D>();
            var catcher = scroll.gameObject.AddComponent<Image>();
            catcher.color = new Color(0, 0, 0, 0);
            var content = panel.content = Ui.Node("Content", scroll);
            content.Place(new Vector2(0, 1), new Vector2(1, 1), new Vector2(.5f, 1), Vector2.zero, Vector2.zero);
            var layout = content.gameObject.AddComponent<VerticalLayoutGroup>();
            layout.childControlHeight = true; layout.childControlWidth = true;
            layout.childForceExpandHeight = false; layout.childForceExpandWidth = true;
            layout.spacing = 0;
            content.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            var view = scroll.gameObject.AddComponent<ScrollRect>();
            view.content = content; view.viewport = scroll;
            view.horizontal = false; view.vertical = true;
            view.movementType = ScrollRect.MovementType.Clamped;
            view.scrollSensitivity = 30f;
            view.onValueChanged.AddListener(_ => { if (content) scrollY = content.anchoredPosition.y; });
            panel.Refresh();
            return panel;
        }

        void BuildSearch(RectTransform root) {
            var box = Ui.Box(root, "Search", new Color(Ui.Tint.r, Ui.Tint.g, Ui.Tint.b, .1f));
            box.raycastTarget = true;
            box.rectTransform.Place(new Vector2(0, 1), new Vector2(1, 1), new Vector2(.5f, 1), new Vector2(0, -49), new Vector2(-40, 26));
            var text = Ui.Label(box.transform, "", 13, Ui.Ink);
            text.rectTransform.Stretch(8, 2, 8, 2);
            text.supportRichText = false;
            var hint = Ui.Label(box.transform, SmartText.T("이름이나 소재로 검색"), 12, Ui.Dim);
            hint.rectTransform.Stretch(8, 2, 8, 2);
            var field = SearchField = box.gameObject.AddComponent<InputField>();
            field.textComponent = text; field.placeholder = hint; field.targetGraphic = box;
            field.lineType = InputField.LineType.SingleLine;
            field.caretColor = Ui.Ink; field.customCaretColor = true;
            field.selectionColor = new Color(Ui.Tint.r, Ui.Tint.g, Ui.Tint.b, .3f);
            field.text = SmartCraft.Search;
            field.onValueChanged.AddListener(value => Plugin.Guard("search", () => SmartCraft.SetSearch(value)));
        }

        internal void Refresh() {
            if (!content) return;
            for (int i = content.childCount - 1; i >= 0; i--) {
                // Destroy takes effect at the end of the frame; detach now so the old rows leave the layout.
                var old = content.GetChild(i);
                old.SetParent(null, false);
                UnityEngine.Object.Destroy(old.gameObject);
            }
            var crafters = new List<RowSpec>();
            var processors = new List<RowSpec>();
            var categories = new List<RowSpec>();
            foreach (var station in SmartCraft.All) {
                var target = station;
                string key = (station.Factory ? "st:" : "pr:") + station.Key;
                var spec = new RowSpec { Key = key, Name = station.Name, Right = Status(station), Color = station.Ready ? Ui.Ink : Ui.Bad };
                StationIcon(station, spec);
                if (station.Factory) spec.OnClick = () => SmartCraft.SelectNode(key);
                else spec.OnClick = () => SmartCraft.OpenProcessing(target);
                (station.Factory ? crafters : processors).Add(spec);
            }
            foreach (var category in SmartCraft.Categories) {
                string key = "cat:" + category.Id;
                var spec = new RowSpec { Key = key, Name = category.Name, Right = category.Count.ToString(), Color = Ui.Ink, OnClick = () => SmartCraft.SelectNode(key) };
                if (category.Sample != null) RowIcon(category.Sample.row, spec);
                categories.Add(spec);
            }
            // Starred rows of this map, in the order they were starred. A starred station that this
            // map does not have keeps its star for the maps that do.
            var starred = new List<RowSpec>();
            foreach (string key in Favorites)
                foreach (var list in new[] { crafters, processors, categories }) {
                    var found = list.Find(spec => spec.Key == key);
                    if (found != null) { starred.Add(found); break; }
                }

            Item(new RowSpec { Key = "all", Name = SmartText.T("모두"), Right = SmartCraft.TotalCount.ToString(), Color = Ui.Ink, OnClick = () => SmartCraft.SelectNode("all") }, false);
            // Stations come before categories: they are few and the reason to open this window.
            Section(SmartText.T("즐겨찾기"), starred);
            Section(SmartText.T("제작 설비"), crafters);
            Section(SmartText.T("가공 설비"), processors);
            Section(SmartText.T("분류"), categories);

            // Rebuilding the rows must not move the list under the pointer.
            LayoutRebuilder.ForceRebuildLayoutImmediate(content);
            float limit = Mathf.Max(0, content.rect.height - ((RectTransform)content.parent).rect.height);
            content.anchoredPosition = new Vector2(0, Mathf.Clamp(scrollY, 0, limit));
        }

        // A station shows itself: the installed or carried thing in its own material, the game's picture
        // of a station this map lacks, and the Quick Craft hammer for bare hands.
        static void StationIcon(Station station, RowSpec spec) {
            try {
                if (station.IsHand) { spec.Icon = Ui.Hammer; return; }
                if (station.Thing != null) {
                    spec.IconRow = station.Thing.sourceRenderCard;
                    spec.IconCard = station.Thing;
                    spec.Icon = station.Thing.GetSprite();
                    spec.IconTint = station.Thing.colorInt;
                } else if (EClass.sources.cards.map.TryGetValue(station.Key, out var card)) RowIcon(card, spec);
            } catch (Exception e) { Plugin.Warn("Sidebar icon " + station.Key + ": " + e.Message); }
        }

        static void RowIcon(RenderRow row, RowSpec spec) {
            try {
                spec.IconRow = row;
                spec.IconTint = row.GetColorInt(row.DefaultMaterial);
            } catch (Exception e) { Plugin.Warn("Sidebar icon " + spec.Key + ": " + e.Message); }
        }

        static string Status(Station station) {
            switch (station.State) {
                case StationState.Missing: return SmartText.T("없음");
                case StationState.Blocked: return SmartText.T("길 막힘");
            }
            if (station.IsHand) return station.Sources.Count.ToString();
            if (station.Carried) return SmartText.T("소지품");
            return SmartText.T("{0}칸", station.Distance);
        }

        void Section(string title, List<RowSpec> rows) {
            if (rows.Count == 0) return;
            var header = Row(RowHeight + 5);
            var label = Ui.Label(header, title, 12, Ui.Heading, TextAnchor.LowerLeft);
            label.rectTransform.Stretch(4, 4, 4, 0);
            var line = Ui.Box(header, "Line", new Color(Ui.Tint.r, Ui.Tint.g, Ui.Tint.b, .22f));
            line.raycastTarget = false;
            line.rectTransform.Place(new Vector2(0, 0), new Vector2(1, 0), new Vector2(.5f, 0), new Vector2(0, 1), new Vector2(-4, 1));
            foreach (var spec in rows) Item(spec, true);
        }

        void Item(RowSpec spec, bool star) {
            bool selected = SmartCraft.Node == spec.Key;
            var row = Row(RowHeight);
            row.name = spec.Key;
            var hit = row.gameObject.AddComponent<Image>();
            Ui.Clickable(hit, spec.OnClick, selected);
            var value = Ui.Label(row, spec.Right, 11, spec.Color == Ui.Bad ? Ui.Bad : Ui.Dim, TextAnchor.MiddleRight);
            value.rectTransform.Stretch(4, 0, 6, 0);
            var label = Ui.Label(row, spec.Name, 13, selected && spec.Color != Ui.Bad ? Ui.Heading : spec.Color);
            label.rectTransform.Stretch(star ? 24 + IconSize + 3 : 8, 0, 6 + value.preferredWidth + 6, 0);
            label.horizontalOverflow = HorizontalWrapMode.Wrap;
            label.verticalOverflow = VerticalWrapMode.Truncate;
            if (!star) return;

            if (spec.IconRow != null || spec.Icon) Plugin.Guard("sidebar icon", () => {
                var icon = Ui.Box(row, "Icon", Color.white, spec.Icon);
                if (spec.IconRow != null) {
                    // The game draws a thing with its own tint and material; only the size is ours.
                    spec.IconRow.SetImage(icon, spec.Icon, spec.IconTint, false, 0, 0, spec.IconCard);
                    icon.material = EClass.core.refs.matUIObj;
                }
                icon.type = Image.Type.Simple;
                icon.preserveAspect = true;
                icon.raycastTarget = false;
                icon.rectTransform.Place(new Vector2(0, .5f), new Vector2(0, .5f), new Vector2(.5f, .5f), new Vector2(23 + IconSize / 2f, 0), new Vector2(IconSize, IconSize));
            });

            // The star sits over the row's own button, so a click on it only toggles the favorite.
            string key = spec.Key;
            bool on = Favorites.Contains(key);
            var mark = Ui.Label(row, "★", 13, on ? StarOn : new Color(Ui.Tint.r, Ui.Tint.g, Ui.Tint.b, .7f), TextAnchor.MiddleCenter);
            mark.name = "Star";
            mark.raycastTarget = true;
            mark.rectTransform.Place(new Vector2(0, 0), new Vector2(0, 1), new Vector2(0, .5f), new Vector2(3, 0), new Vector2(20, 0));
            var button = mark.gameObject.AddComponent<Button>();
            button.targetGraphic = mark;
            button.navigation = new Navigation { mode = Navigation.Mode.None };
            var colors = button.colors;
            // An empty star stays faint until the pointer is over it.
            colors.normalColor = new Color(1, 1, 1, on ? 1f : .3f);
            colors.selectedColor = colors.normalColor;
            colors.highlightedColor = Color.white;
            colors.pressedColor = Color.white;
            colors.fadeDuration = .05f;
            button.colors = colors;
            button.onClick.AddListener(() => Plugin.Guard("favorite", () => { SE.Click(); ToggleFavorite(key); Refresh(); }));
        }

        RectTransform Row(float height) {
            var row = Ui.Node("Row", content);
            var element = row.gameObject.AddComponent<LayoutElement>();
            element.minHeight = height; element.preferredHeight = height;
            return row;
        }
    }
}
