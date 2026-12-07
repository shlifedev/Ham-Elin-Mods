using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace HamImproveAbilityWindow {
    // Builds and draws the window. Left: search, category tabs with counts, and the abilities as cards
    // on a dark panel (or as rows on paper in the list view). Right: a header with the icon, name and
    // source, three figures (level, cost, stock), the game's own description and Use. A card or row
    // can be dragged onto the game's own slots (AbilityDrag.cs).
    // Sizes and colors are chosen so the name, cost and hot bar key of every ability read at a glance.
    internal sealed partial class AbilityWindow {
        // Wide enough for six cards in a row beside the detail column.
        const float PrefWidth = 1070, PrefHeight = 660, Margin = 28, Top = 52, ViewButton = 76, TabHeight = 32, TailHeight = 24;
        // The game's note lays its lines out 320 wide with 6 of padding on each side.
        const float NoteWidth = 332, HeadIcon = 72, ChipHeight = 46;
        const float RowHeight = 38, SizerWidth = 140;
        // The icon size of the cards, set with the slider beside the search box. The card grows with it.
        internal const int IconMin = 36, IconMax = 96, IconStep = 4;

        float width, height, leftWidth, rightX, rightWidth, listTop, listHeight;
        float iconSize = 60, cellWidth = 104, cellHeight = 112;
        int columns = 1, nameSize = 13;
        RectTransform window, listArea, listContent, listHead, tabBar, noteContent, chips, searchBox, sizer;

        // One horizontal strip of the list: a section band, a row of cards, a list row or the empty note.
        // Only the strips in view exist as objects, so a character with hundreds of abilities stays
        // light: the list is laid out as numbers first and drawn as the player scrolls.
        sealed class Line {
            internal float Y, Height;
            internal int First, Count;
            internal Action<RectTransform> Draw;
            internal RectTransform Built;
        }
        readonly List<Line> lines = new List<Line>();
        readonly Dictionary<string, Line> where = new Dictionary<string, Line>();
        float layY;
        ScrollRect listScroll, noteScroll;
        Graphic panel, panelEdge, tabRule;
        InputField search;
        Slider iconSlider;
        Text counts, vitals, status, hints, gridLabel, listLabel, favLabel, noteFallback, title, kind, originLabel, originTagText;
        Image headIcon, originTag;
        UINote note;
        readonly Dictionary<string, Action<bool>> marks = new Dictionary<string, Action<bool>>();

        static Color Brown(float alpha) => new Color(Ui.Tint.r, Ui.Tint.g, Ui.Tint.b, alpha);

        void Build() {
            var root = (RectTransform)transform;
            var area = root.rect;
            width = Mathf.Clamp(area.width - 40, 680, PrefWidth);
            height = Mathf.Clamp(area.height - 150, 460, PrefHeight);
            rightWidth = Mathf.Clamp(width * .36f, 260, NoteWidth + 8);
            leftWidth = width - 2 * Margin - 24 - rightWidth;
            rightX = Margin + leftWidth + 24;
            listTop = Top + 38 + TabHeight;
            listHeight = height - listTop - (16 + TailHeight + 8);

            // A light shade over the map; it also takes the clicks that miss the window.
            shade = Ui.Box(root, "Shade", new Color(0, 0, 0, .3f));
            shade.raycastTarget = true;
            shade.rectTransform.Stretch();

            window = Ui.Node("Window", root);
            window.anchorMin = window.anchorMax = window.pivot = new Vector2(.5f, .5f);
            // Keep the bottom bar of slots in view, where abilities are dragged to.
            window.anchoredPosition = new Vector2(0, Mathf.Max(0, 130 - (area.height - height) / 2));
            window.sizeDelta = new Vector2(width, height);
            // Fades the window and lets the pointer through while an ability is dragged out of it.
            windowFade = window.gameObject.AddComponent<CanvasGroup>();
            Ui.Paper(window);

            BuildCaption();
            BuildSearch();

            tabBar = Ui.Node("Tabs", window).At(Margin, Top + 38, leftWidth, TabHeight);
            tabRule = Ui.Box(window, "TabRule", Brown(.75f));
            ((RectTransform)tabRule.transform).At(Margin, listTop - 2, leftWidth, 2);
            // The dark panel the cards sit on; the selected tab has its color and joins it.
            panelEdge = Ui.Box(window, "PanelEdge", Ui.SlateEdge);
            ((RectTransform)panelEdge.transform).At(Margin - 1, listTop - 1, leftWidth + 2, listHeight + 2);
            panel = Ui.Box(window, "Panel", Ui.Slate);
            ((RectTransform)panel.transform).At(Margin, listTop, leftWidth, listHeight);
            listArea = Ui.Node("List", window).At(Margin + 6, listTop + 6, leftWidth - 12, listHeight - 12);
            listScroll = Ui.Scroll(listArea, out listContent, 0, true, true);
            listScroll.onValueChanged.AddListener(position => Plugin.Guard("scroll", ShowLines));
            // The column titles of the List view stay put above the scrolling rows.
            listHead = Ui.Node("ListHead", window).At(Margin + 6, listTop + 6, leftWidth - 12 - Ui.BarRoom, 26);

            var line = Ui.Box(window, "Divider", Brown(.25f));
            ((RectTransform)line.transform).At(rightX - 12, Top, 1, height - Top - 16 - TailHeight - 6);
            BuildDetail();

            float split = Mathf.Round(width * .42f);
            status = Ui.Cell(window, "", 13, Ui.Good);
            status.rectTransform.At(Margin, height - 16 - TailHeight, split - Margin, TailHeight);
            // The game font has no middle dot or tilde; the hints are spaced instead.
            hints = Ui.Cell(window, Tr.T("Enter 사용   끌어서 배치   1-9 단축바   F 즐겨찾기   {0} 닫기", HamShared.HamKeys.Name(Plugin.Instance.ToggleKey.Value)), 12, Ui.Dim, TextAnchor.MiddleRight);
            hints.rectTransform.At(split, height - 16 - TailHeight, width - split - Margin, TailHeight);
        }

        void BuildCaption() {
            var sprite = Ui.CaptionSprite;
            var caption = Ui.Box(window, "Caption", sprite ? Color.white : new Color(.63f, .53f, .38f, .42f), sprite);
            var name = Ui.Label(caption.transform, Tr.T("어빌리티"), 16, Ui.Heading);
            float captionWidth = name.preferredWidth + 52;
            caption.rectTransform.At(Margin - 10, 13, captionWidth, 30);
            name.rectTransform.Stretch(30, 0, 12, 0);
            var icon = Ui.CaptionIcon;
            if (icon) {
                var gem = Ui.Box(caption.transform, "Icon", Color.white, icon);
                gem.type = Image.Type.Simple;
                gem.preserveAspect = true;
                gem.rectTransform.At(9, 6, 16, 18);
            }
            counts = Ui.Label(window, "", 12, Ui.Dim);
            counts.rectTransform.At(Margin - 10 + captionWidth + 12, 13, 300, 30);
            // The character's mana and stamina, to weigh against the costs below.
            vitals = Ui.Label(window, "", 14, Ui.Ink, TextAnchor.MiddleRight);
            vitals.supportRichText = true;
            vitals.rectTransform.At(width - 64 - 280, 13, 280, 30);

            var source = Ui.CloseSource;
            if (source) {
                var copy = UnityEngine.Object.Instantiate(source.gameObject, window, false).GetComponent<Button>();
                copy.name = "Close";
                copy.gameObject.SetActive(true);
                Ui.Rewire(copy, Close);
                var rect = (RectTransform)copy.transform;
                // The crafting window anchors its close button to the top-right corner; keep that.
                if (rect.anchorMin != new Vector2(1, 1)) rect.At(width - 44, 10, 30, 30);
            } else {
                var cross = Ui.Label(window, "×", 28, Ui.Bad, TextAnchor.MiddleCenter);
                cross.raycastTarget = true;
                cross.rectTransform.At(width - 46, 8, 32, 32);
                var hit = cross.gameObject.AddComponent<Button>();
                hit.targetGraphic = cross;
                Ui.Rewire(hit, Close);
            }
        }

        void BuildSearch() {
            var box = Ui.Box(window, "Search", Brown(.14f));
            box.raycastTarget = true;
            searchBox = box.rectTransform.At(Margin, Top, leftWidth - 2 * ViewButton - 12, 30);
            var text = Ui.Label(box.transform, "", 14, Ui.Ink);
            text.rectTransform.Stretch(10, 2, 10, 2);
            var hint = Ui.Label(box.transform, Tr.T("이름이나 모드로 찾기"), 13, Ui.Dim);
            hint.rectTransform.Stretch(10, 2, 10, 2);
            search = box.gameObject.AddComponent<InputField>();
            search.textComponent = text; search.placeholder = hint; search.targetGraphic = box;
            search.lineType = InputField.LineType.SingleLine;
            search.caretColor = Ui.Ink; search.customCaretColor = true;
            search.selectionColor = Brown(.3f);
            search.onValueChanged.AddListener(value => Plugin.Guard("search", () => SearchChanged(value)));
            search.onEndEdit.AddListener(value => Plugin.Guard("search end", SearchEnded));

            var grid = Ui.PaperButton(window, Tr.T("아이콘"), 13, () => SetView(false), out gridLabel);
            ((RectTransform)grid.transform).At(Margin + leftWidth - 2 * ViewButton - 4, Top, ViewButton, 30);
            var list = Ui.PaperButton(window, Tr.T("목록"), 13, () => SetView(true), out listLabel);
            ((RectTransform)list.transform).At(Margin + leftWidth - ViewButton, Top, ViewButton, 30);

            // The icon size slider of the Icons view, between a small and a large square. The search
            // box gives it room; in the List view it is hidden and the box takes the room back.
            sizer = Ui.Node("IconSize", window).At(Margin + leftWidth - 2 * ViewButton - 12 - SizerWidth, Top, SizerWidth, 30);
            var small = Ui.Box(sizer, "Small", Brown(.5f));
            small.rectTransform.At(0, 11, 8, 8);
            var large = Ui.Box(sizer, "Large", Brown(.5f));
            large.rectTransform.At(SizerWidth - 15, 8, 14, 14);
            iconSlider = Ui.Slide(sizer, IconMin / IconStep, IconMax / IconStep, Mathf.RoundToInt(iconSize / IconStep), step => SetIconSize(step * IconStep));
            ((RectTransform)iconSlider.transform).At(14, 5, SizerWidth - 36, 20);
        }

        // The card follows the icon: room for the name and the cost under it, and larger text for large icons.
        void SizeCards(int size) {
            iconSize = Mathf.Clamp(size / IconStep * IconStep, IconMin, IconMax);
            nameSize = iconSize >= 80 ? 15 : iconSize >= 52 ? 13 : 12;
            cellWidth = iconSize + 44;
            cellHeight = iconSize + 2 * nameSize + 26;
        }

        internal int IconSize => (int)iconSize;

        internal void SetIconSize(int size) {
            float before = iconSize;
            SizeCards(size);
            if (iconSlider) iconSlider.SetValueWithoutNotify(iconSize / IconStep);
            if (iconSize == before) return;
            // Kept in the config entry when the window closes (OnKill): BepInEx writes the file on
            // every change of an entry, and the slider changes the size many times in one drag.
            sizeChanged = true;
            if (!rowsView) Redraw(false);
        }

        void BuildDetail() {
            float bottom = height - 16 - TailHeight;
            float useY = bottom - 8 - 44;
            var use = Ui.Primary(window, Tr.T("사용"), 18, () => Use(selected));
            ((RectTransform)use.transform).At(rightX, useY, rightWidth - 52, 44);
            var fav = Ui.PaperButton(window, "☆", 20, ToggleFavorite, out favLabel);
            ((RectTransform)fav.transform).At(rightX + rightWidth - 44, useY, 44, 44);

            var rule = Ui.Box(window, "Rule", Brown(.25f));
            ((RectTransform)rule.transform).At(rightX, useY - 10, rightWidth, 1);

            // Header: the icon on a dark well like the cards, the name, the kind and the source.
            var edge = Ui.Box(window, "HeadEdge", Ui.SlateEdge);
            ((RectTransform)edge.transform).At(rightX - 1, Top - 1, HeadIcon + 2, HeadIcon + 2);
            var well = Ui.Box(window, "HeadWell", Ui.Card);
            ((RectTransform)well.transform).At(rightX, Top, HeadIcon, HeadIcon);
            headIcon = Ui.Box(window, "HeadIcon", Color.white);
            headIcon.rectTransform.At(rightX + 6, Top + 6, HeadIcon - 12, HeadIcon - 12);
            float textX = rightX + HeadIcon + 12, textWidth = rightWidth - HeadIcon - 12;
            title = Ui.Cell(window, "", 20, Ui.Heading);
            title.fontStyle = FontStyle.Bold;
            title.rectTransform.At(textX, Top - 2, textWidth, 30);
            kind = Ui.Cell(window, "", 13, Ui.Dim);
            kind.rectTransform.At(textX, Top + 28, textWidth, 20);
            originTag = Ui.Box(window, "OriginTag", Color.clear);
            originTag.rectTransform.At(textX, Top + 52, 36, 16);
            originTagText = Ui.Label(originTag.transform, "", 10, Color.white, TextAnchor.MiddleCenter);
            originTagText.rectTransform.Stretch();
            originLabel = Ui.Cell(window, "", 13, Ui.Dim);
            originLabel.rectTransform.At(textX, Top + 49, textWidth, 22);

            chips = Ui.Node("Chips", window).At(rightX, Top + HeadIcon + 8, rightWidth, ChipHeight);

            float noteTop = Top + HeadIcon + 8 + ChipHeight + 6;
            var area = Ui.Node("Note", window).At(rightX, noteTop, rightWidth, useY - 18 - noteTop);
            noteScroll = Ui.Scroll(area, out noteContent, 0, true);
            var source = Ui.NoteSource;
            if (source) {
                var copy = UnityEngine.Object.Instantiate(source.gameObject, noteContent, false);
                copy.name = "GameNote";
                copy.SetActive(true);
                note = copy.GetComponent<UINote>();
                // The scroll content sizes the note; its own fitter would fight that.
                var fitter = copy.GetComponent<ContentSizeFitter>();
                if (fitter) fitter.enabled = false;
                if (note) {
                    // The examine window may aim the note at a part outside the copied object.
                    if (!note.target || !note.target.IsChildOf(copy.transform)) note.target = (RectTransform)copy.transform;
                    note.cur = note.target;
                }
            }
            if (!note) {
                noteFallback = Ui.Label(noteContent, "", 14, Ui.Ink, TextAnchor.UpperLeft, true);
                noteFallback.gameObject.AddComponent<LayoutElement>();
            }
        }

        // Rebuilds the tabs, the list and the detail. resetScroll moves the list back to the top.
        internal void Redraw(bool resetScroll) {
            float scroll = listContent ? listContent.anchoredPosition.y : 0;
            Filter();
            stepColumn = -1;
            DrawCounts();
            DrawTabs();
            gridLabel.color = rowsView ? Ui.Dim : Ui.Heading;
            listLabel.color = rowsView ? Ui.Heading : Ui.Dim;
            gridLabel.fontStyle = rowsView ? FontStyle.Normal : FontStyle.Bold;
            listLabel.fontStyle = rowsView ? FontStyle.Bold : FontStyle.Normal;
            panel.gameObject.SetActive(!rowsView);
            panelEdge.gameObject.SetActive(!rowsView);
            tabRule.gameObject.SetActive(rowsView);
            sizer.gameObject.SetActive(!rowsView);
            searchBox.At(Margin, Top, leftWidth - 2 * ViewButton - 12 - (rowsView ? 0 : SizerWidth + 10), 30);
            float head = rowsView ? 28 : 0;
            listHead.gameObject.SetActive(rowsView);
            listArea.At(Margin + 6, listTop + 6 + head, leftWidth - 12, listHeight - 12 - head);
            marks.Clear();
            where.Clear();
            lines.Clear();
            Ui.Clear(listContent);
            Ui.Clear(listHead);
            layY = 0;
            if (rowsView) LayRows(); else LayGrid();
            listContent.sizeDelta = new Vector2(0, layY);
            float limit = Mathf.Max(0, layY - listArea.rect.height);
            listContent.anchoredPosition = new Vector2(0, resetScroll ? 0 : Mathf.Clamp(scroll, 0, limit));
            // The selection stays in view after a change of view, sort or hot bar slot.
            Reveal(selected);
            ShowLines();
            // After the list: the detail panel runs the ability's own description code, and a
            // failure there must not leave the list empty.
            ShowDetail();
        }

        void AddLine(float lineHeight, int first, int count, Action<RectTransform> draw) {
            var line = new Line { Y = layY, Height = lineHeight, First = first, Count = count, Draw = draw };
            lines.Add(line);
            for (int i = first; i < first + count; i++) where[shown[i].Alias] = line;
            layY += lineHeight;
        }

        // Draws the strips that scrolled into view and drops the ones that left it.
        void ShowLines() {
            if (!listContent) return;
            float top = listContent.anchoredPosition.y - 80, bottom = top + listArea.rect.height + 160;
            foreach (var line in lines) {
                bool want = line.Y + line.Height >= top && line.Y <= bottom;
                if (want == (bool)line.Built) continue;
                if (want) {
                    var row = Ui.Node("Line", listContent);
                    row.anchorMin = new Vector2(0, 1); row.anchorMax = new Vector2(1, 1); row.pivot = new Vector2(0, 1);
                    row.anchoredPosition = new Vector2(0, -line.Y);
                    row.sizeDelta = new Vector2(-Ui.BarRoom, line.Height);
                    line.Built = row;
                    line.Draw(row);
                    for (int i = line.First; i < line.First + line.Count; i++)
                        if (marks.TryGetValue(shown[i].Alias, out var mark)) mark(shown[i].Alias == selected);
                } else {
                    for (int i = line.First; i < line.First + line.Count; i++) marks.Remove(shown[i].Alias);
                    line.Built.gameObject.SetActive(false);
                    UnityEngine.Object.Destroy(line.Built.gameObject);
                    line.Built = null;
                }
            }
        }

        void DrawCounts() {
            int spells = 0, others = 0, mods = 0;
            foreach (var entry in entries) {
                if (!entry.Origin.Vanilla) mods++;
                else if (entry.IsSpell) spells++;
                else others++;
            }
            string text = Tr.T("주문 {0} / 능력 {1}", spells, others);
            if (mods > 0) text += " / " + Tr.T("모드 {0}", mods);
            counts.text = text;
            var pc = EClass.pc;
            vitals.text = "<color=#" + ColorUtility.ToHtmlStringRGB(Ui.ManaInk) + ">MP " + pc.mana.value + "/" + pc.mana.max + "</color>"
                + "    <color=#" + ColorUtility.ToHtmlStringRGB(Ui.StaminaInk) + ">SP " + pc.stamina.value + "/" + pc.stamina.max + "</color>";
        }

        // Category tabs above the list, each with the number of abilities in it. The selected tab is
        // taller and takes the color of what lies under it: the dark panel, or the rule of the list.
        void DrawTabs() {
            Ui.Clear(tabBar);
            float x = 0;
            foreach (string id in TabIds()) {
                string target = id;
                bool on = id == tab;
                int count = 0;
                foreach (var entry in entries) if (Abilities.InTab(entry, id)) count++;
                var box = Ui.Box(tabBar, "Tab " + id, on ? (rowsView ? Brown(.9f) : Ui.Slate) : Brown(.14f));
                box.raycastTarget = true;
                var hit = box.gameObject.AddComponent<Button>();
                hit.targetGraphic = box;
                hit.navigation = new Navigation { mode = Navigation.Mode.None };
                if (!on) {
                    var colors = hit.colors;
                    colors.highlightedColor = new Color(.72f, .72f, .72f, 1f);
                    colors.pressedColor = new Color(.55f, .55f, .55f, 1f);
                    colors.fadeDuration = .05f;
                    hit.colors = colors;
                }
                Ui.Rewire(hit, () => SetTab(target));
                var label = Ui.Label(box.transform, "", on ? 14 : 13, on ? Ui.Bright : count > 0 ? Ui.Ink : Ui.Dim, TextAnchor.MiddleCenter);
                label.supportRichText = true;
                label.fontStyle = on ? FontStyle.Bold : FontStyle.Normal;
                label.text = Abilities.TabName(id) + "  <size=11>" + count + "</size>";
                float tabWidth = Mathf.Max(60, label.preferredWidth + 26);
                box.rectTransform.At(x, on ? 0 : 5, tabWidth, on ? TabHeight : TabHeight - 5);
                label.rectTransform.Stretch();
                if (on) {
                    var accent = Ui.Box(box.transform, "Accent", Ui.Gold);
                    ((RectTransform)accent.transform).At(0, 0, tabWidth, 3);
                }
                x += tabWidth + 4;
            }
        }

        static string CostText(Entry entry) {
            if (entry.Cost.cost <= 0 || entry.Cost.type == Act.CostType.None) return "";
            return (entry.Cost.type == Act.CostType.MP ? "MP " : "SP ") + entry.Cost.cost;
        }

        // Mana in blue and stamina in amber, as on the game's bars; red when the character is short.
        static Color CostColor(Entry entry, bool onDark) {
            if (entry.Short) return onDark ? Ui.Empty : Ui.Bad;
            if (entry.Cost.type == Act.CostType.MP) return onDark ? Ui.Mana : Ui.ManaInk;
            return onDark ? Ui.Stamina : Ui.StaminaInk;
        }

        // ---- Grid view: a card for each ability on the dark panel ----

        void LayGrid() {
            float room = leftWidth - 12 - Ui.BarRoom;
            columns = Mathf.Max(1, Mathf.FloorToInt(room / cellWidth));
            float pad = Mathf.Max(0, Mathf.Floor((room - columns * cellWidth) / 2));
            if (shown.Count == 0) { AddLine(90, 0, 0, row => Empty(row, Ui.Soft)); return; }
            int i = 0;
            while (i < shown.Count) {
                var first = shown[i];
                int group = Group(first), j = i;
                while (j < shown.Count && Group(shown[j]) == group && (group != 2 || shown[j].Origin.Key == first.Origin.Key)) j++;
                int count = j - i;
                var mod = group == 2 ? first.Origin : null;
                string name = group == 2 ? first.Origin.Title : group == 0 ? Tr.T("주문") : Tr.T("능력");
                var accent = group == 2 ? first.Origin.Color : group == 0 ? Ui.SpellMark : Ui.SkillMark;
                AddLine(30, 0, 0, row => Section(row, name, count, accent, mod));
                layY += 4;
                for (int k = i; k < j; k += columns) {
                    int start = k, cards = Math.Min(columns, j - k);
                    AddLine(cellHeight, start, cards, row => {
                        for (int c = 0; c < cards; c++) Cell(row, shown[start + c], pad + c * cellWidth);
                    });
                }
                layY += 10;
                i = j;
            }
        }

        // A band across the panel: a colored bar, the group's name and how many abilities it holds.
        void Section(RectTransform row, string name, int count, Color accent, Origin modOrigin) {
            row.name = "Section";
            var band = Ui.Box(row, "Band", Ui.Band);
            band.rectTransform.Stretch(0, 2, 0, 2);
            var bar = Ui.Box(row, "Accent", accent);
            ((RectTransform)bar.transform).At(0, 2, 4, 26);
            float x = 14;
            if (modOrigin != null) {
                var tag = Ui.Box(row, "Mod", modOrigin.Color);
                ((RectTransform)tag.transform).At(x, 8, 36, 15);
                var mark = Ui.Label(tag.transform, Tr.T("모드"), 10, Color.white, TextAnchor.MiddleCenter);
                mark.rectTransform.Stretch();
                x += 43;
            }
            var label = Ui.Cell(row, name, 14, Ui.Bright);
            label.fontStyle = FontStyle.Bold;
            label.rectTransform.Stretch(x, 2, 44, 2);
            var number = Ui.Label(row, count.ToString(), 12, Ui.Soft, TextAnchor.MiddleRight);
            number.rectTransform.Stretch(0, 2, 12, 2);
        }

        void Cell(RectTransform row, Entry entry, float x) {
            string alias = entry.Alias;
            var cell = Ui.Node(alias, row).At(x, 0, cellWidth, cellHeight);
            // A two-pixel frame around the card: dim normally, gold when selected.
            var frame = Ui.Box(cell, "Frame", Ui.CardEdge);
            frame.rectTransform.Stretch(3, 3, 3, 3);
            var card = Ui.Box(cell, "Card", Ui.Card);
            card.rectTransform.Stretch(5, 5, 5, 5);
            bool on = false, over = false;
            Action paint = () => {
                frame.color = on ? Ui.Gold : over ? Ui.Soft : Ui.CardEdge;
                card.color = on ? Ui.CardOn : over ? Ui.CardHover : Ui.Card;
            };
            var clicks = Clicks.On(card, alias, this, hover => { over = hover; paint(); });

            // The game's icon for the ability, tinted like the element of a spell, as on the hot bar.
            float left = (cellWidth - iconSize) / 2f;
            var icon = Ui.Box(cell, "Icon", Color.white);
            Plugin.Guard("icon " + alias, () => entry.Act.SetImage(icon));
            icon.type = Image.Type.Simple;
            icon.preserveAspect = true;
            icon.rectTransform.At(left, 10, iconSize, iconSize);
            clicks.Icon = icon;
            bool empty = entry.IsSpell && entry.Stock <= 0;
            if (empty) icon.color = new Color(icon.color.r * .45f, icon.color.g * .45f, icon.color.b * .45f, 1f);
            if (entry.IsSpell) {
                var stock = Ui.Label(cell, entry.Stock.ToString(), nameSize + 1, empty ? Ui.Empty : Color.white, TextAnchor.LowerRight);
                stock.fontStyle = FontStyle.Bold;
                Ui.Shadow(stock);
                stock.rectTransform.At(left, 10, iconSize + 10, iconSize + 2);
            }

            // The hot bar key on a gold chip, so abilities already on the bar stand out.
            int slot = Belt.SlotOf(alias);
            if (slot >= 0) {
                var chip = Ui.Box(cell, "Key", Ui.Gold);
                ((RectTransform)chip.transform).At(9, 9, 18, 18);
                var key = Ui.Label(chip.transform, ((slot + 1) % 10).ToString(), 13, Ui.Heading, TextAnchor.MiddleCenter);
                key.fontStyle = FontStyle.Bold;
                key.rectTransform.Stretch();
            }
            if (EClass.player.favAbility.Contains(entry.Element.id)) {
                var star = Ui.Label(cell, "★", 14, Ui.Star, TextAnchor.UpperRight);
                Ui.Shadow(star);
                star.rectTransform.At(cellWidth - 30, 7, 20, 20);
            }
            if (!entry.Origin.Vanilla) {
                var tag = Ui.Box(cell, "Mod", entry.Origin.Color);
                ((RectTransform)tag.transform).At(9, 10 + iconSize - 15, 26, 15);
                var letters = Ui.Label(tag.transform, entry.Origin.Mark, 10, Color.white, TextAnchor.MiddleCenter);
                letters.rectTransform.Stretch();
            }
            var name = Ui.Cell(cell, entry.Name, nameSize, Ui.Name, TextAnchor.MiddleCenter);
            name.rectTransform.At(7, 10 + iconSize + 2, cellWidth - 14, nameSize + 6);
            // Measured in bold, the style of the selected card.
            name.fontStyle = FontStyle.Bold;
            Ui.Fit(name, cellWidth - 14, 10);
            name.fontStyle = FontStyle.Normal;
            string cost = CostText(entry);
            if (cost.Length > 0) {
                var costLabel = Ui.Cell(cell, cost, nameSize - 1, CostColor(entry, true), TextAnchor.MiddleCenter);
                costLabel.rectTransform.At(7, 10 + iconSize + nameSize + 7, cellWidth - 14, nameSize + 3);
            }
            marks[alias] = selectedNow => {
                on = selectedNow;
                paint();
                name.color = on ? Ui.Bright : Ui.Name;
                name.fontStyle = on ? FontStyle.Bold : FontStyle.Normal;
            };
        }

        void Empty(RectTransform row, Color color) {
            row.name = "Empty";
            var label = Ui.Label(row, query.Length > 0 ? Tr.T("찾는 어빌리티가 없다.") : Tr.T("이 분류에는 어빌리티가 없다."), 14, color, TextAnchor.MiddleCenter);
            label.rectTransform.Stretch();
        }

        // ---- List view: rows on paper like the crafting window's recipe list ----

        // Columns of the list: 0 icon, 1 name, 2 Lv, 3 cost, 4 stock, 5 source, 6 hot bar key.
        // The numbers sit right-aligned in their columns, with a wider gap before the source.
        void RowColumns(out float[] x, out float[] w) {
            float full = leftWidth - 12 - Ui.BarRoom;
            w = new[] { 32f, 0f, 30f, 62f, 66f, 124f, 40f };
            x = new float[7];
            x[6] = full - w[6];
            x[5] = x[6] - 8 - w[5];
            x[4] = x[5] - 20 - w[4];
            x[3] = x[4] - 8 - w[3];
            x[2] = x[3] - 8 - w[2];
            x[0] = 4;
            x[1] = 44;
            w[1] = x[2] - 8 - x[1];
        }

        void LayRows() {
            columns = 1;
            RowColumns(out var x, out var w);
            var head = listHead;
            Header(head, "name", Tr.T("이름"), x[1], w[1], TextAnchor.MiddleLeft);
            Header(head, "lv", "Lv", x[2], w[2], TextAnchor.MiddleRight);
            Header(head, "cost", Tr.T("소모"), x[3], w[3], TextAnchor.MiddleRight);
            Header(head, "stock", Tr.T("남은 횟수"), x[4] - 14, w[4] + 14, TextAnchor.MiddleRight);
            Header(head, "source", Tr.T("출처"), x[5], w[5], TextAnchor.MiddleLeft);
            var keyHead = Ui.Cell(head, Tr.T("단축키"), 12, Ui.Dim, TextAnchor.MiddleCenter);
            keyHead.rectTransform.At(x[6] - 8, 0, w[6] + 16, 24);
            if (shown.Count == 0) { AddLine(90, 0, 0, row => Empty(row, Ui.Dim)); return; }
            for (int i = 0; i < shown.Count; i++) {
                int index = i;
                AddLine(RowHeight, index, 1, row => Row(row, shown[index], x, w, index % 2 == 1));
                layY += 4;
            }
        }

        void Header(RectTransform head, string key, string text, float x, float w, TextAnchor anchor) {
            string arrow = sortKey == key ? (sortDir > 0 ? " ▲" : " ▼") : "";
            var label = Ui.Cell(head, text + arrow, 13, sortKey == key ? Ui.Heading : Ui.Ink, anchor);
            label.fontStyle = sortKey == key ? FontStyle.Bold : FontStyle.Normal;
            label.rectTransform.At(x, 0, w, 24);
            label.raycastTarget = true;
            var hit = label.gameObject.AddComponent<Button>();
            hit.targetGraphic = label;
            hit.navigation = new Navigation { mode = Navigation.Mode.None };
            Ui.Rewire(hit, () => SetSort(key));
        }

        void Row(RectTransform row, Entry entry, float[] x, float[] w, bool striped) {
            string alias = entry.Alias;
            row.name = alias;
            var hit = row.gameObject.AddComponent<Image>();
            var button = Ui.Clickable(hit, null);
            var clicks = Clicks.On(hit, alias, this);
            // Every other row is shaded, so the eye keeps its line across the columns.
            if (striped) {
                var stripe = Ui.Box(row, "Stripe", Brown(.06f));
                stripe.rectTransform.Stretch();
            }

            var icon = Ui.Box(row, "Icon", Color.white);
            Plugin.Guard("row icon", () => entry.Act.SetImage(icon));
            icon.type = Image.Type.Simple;
            icon.preserveAspect = true;
            icon.rectTransform.At(x[0], 3, 32, 32);
            clicks.Icon = icon;
            if (!entry.Origin.Vanilla) {
                var tag = Ui.Box(row, "Mod", entry.Origin.Color);
                ((RectTransform)tag.transform).At(x[0] - 2, 22, 18, 13);
                var letters = Ui.Label(tag.transform, entry.Origin.Mark, 9, Color.white, TextAnchor.MiddleCenter);
                letters.rectTransform.Stretch();
            }
            var name = Ui.Cell(row, (EClass.player.favAbility.Contains(entry.Element.id) ? "★ " : "") + entry.Name, 15, Ui.Good);
            name.rectTransform.At(x[1], 0, w[1], RowHeight);
            name.fontStyle = FontStyle.Bold;
            Ui.Fit(name, w[1], 11);
            name.fontStyle = FontStyle.Normal;
            var lv =Ui.Cell(row, entry.Element.Value.ToString(), 14, Ui.Ink, TextAnchor.MiddleRight);
            lv.rectTransform.At(x[2], 0, w[2], RowHeight);
            string cost = CostText(entry);
            var costLabel = Ui.Cell(row, cost.Length > 0 ? cost : "-", 14, cost.Length > 0 ? CostColor(entry, false) : Ui.Dim, TextAnchor.MiddleRight);
            costLabel.rectTransform.At(x[3], 0, w[3], RowHeight);
            var stock = Ui.Cell(row, entry.IsSpell ? entry.Stock.ToString() : "-", 14, !entry.IsSpell ? Ui.Dim : entry.Stock <= 3 ? Ui.Bad : Ui.Ink, TextAnchor.MiddleRight);
            stock.rectTransform.At(x[4], 0, w[4], RowHeight);
            var source = Ui.Cell(row, entry.Origin.Vanilla ? "Elin" : entry.Origin.Title, 13, entry.Origin.Vanilla ? Ui.Dim : entry.Origin.Color);
            source.rectTransform.At(x[5], 0, w[5], RowHeight);
            Ui.Fit(source, w[5], 10);
            int slot = Belt.SlotOf(alias);
            if (slot >= 0) {
                var chip = Ui.Box(row, "Key", Ui.Tint);
                ((RectTransform)chip.transform).At(x[6] + (w[6] - 20) / 2, (RowHeight - 20) / 2, 20, 20);
                var key = Ui.Label(chip.transform, ((slot + 1) % 10).ToString(), 13, Ui.Bright, TextAnchor.MiddleCenter);
                key.fontStyle = FontStyle.Bold;
                key.rectTransform.Stretch();
            }
            marks[alias] = on => {
                var colors = button.colors;
                colors.normalColor = new Color(1, 1, 1, on ? .26f : 0f);
                colors.highlightedColor = new Color(1, 1, 1, on ? .32f : .12f);
                colors.selectedColor = colors.normalColor;
                button.colors = colors;
                name.color = on ? Ui.Heading : Ui.Good;
                name.fontStyle = on ? FontStyle.Bold : FontStyle.Normal;
            };
        }

        // ---- Selection and detail ----

        void Mark() {
            foreach (var pair in marks) pair.Value(pair.Key == selected);
        }

        // Scrolls the list so the row or card of the ability is in view.
        void Reveal(string alias) {
            if (alias == null || !listContent || !where.TryGetValue(alias, out var line)) return;
            float top = line.Y, bottom = line.Y + line.Height;
            // The first cards of a group come into view together with the band above them.
            int at = lines.IndexOf(line);
            if (at > 0 && lines[at - 1].Count == 0) top = lines[at - 1].Y;
            float view = listArea.rect.height, y = listContent.anchoredPosition.y;
            if (top < y) y = top;
            else if (bottom > y + view) y = bottom - view;
            listContent.anchoredPosition = new Vector2(0, Mathf.Clamp(y, 0, Mathf.Max(0, layY - view)));
            ShowLines();
        }

        void ShowDetail() {
            var entry = Find(selected);
            Ui.Clear(chips);
            if (note) {
                if (entry == null) { note.Clear(); note.Build(); }
                else WriteNote(entry);
            } else if (noteFallback) {
                noteFallback.text = entry == null ? "" : entry.Row.GetDetail();
            }
            noteContent.anchoredPosition = Vector2.zero;

            headIcon.enabled = entry != null;
            if (entry == null) {
                title.text = ""; kind.text = ""; originLabel.text = ""; originTagText.text = "";
                originTag.color = Color.clear;
                favLabel.text = "☆";
                return;
            }
            Plugin.Guard("head icon", () => entry.Act.SetImage(headIcon));
            headIcon.type = Image.Type.Simple;
            headIcon.preserveAspect = true;
            // The game resizes and re-pivots the image for its own buttons; put it back in the well.
            headIcon.rectTransform.At(rightX + 6, Top + 6, HeadIcon - 12, HeadIcon - 12);
            float textX = rightX + HeadIcon + 12, textWidth = rightWidth - HeadIcon - 12;
            title.text = entry.Name;
            title.fontSize = 20;
            Ui.Fit(title, textWidth, 14);
            // "Spell / Attack"; the game's last category is itself called Ability, so it is not repeated.
            string category = entry.Row.categorySub;
            bool named = Array.IndexOf(Abilities.Groups, category) >= 0 && (entry.IsSpell || category != "ability");
            kind.text = (entry.IsSpell ? Tr.T("주문") : Tr.T("능력")) + (named ? " / " + Abilities.TabName(category) : "");
            originLabel.fontSize = 13;
            if (entry.Origin.Vanilla) {
                originTag.color = Color.clear;
                originTagText.text = "";
                originLabel.text = "Elin";
                originLabel.color = Ui.Dim;
                originLabel.rectTransform.At(textX, Top + 49, textWidth, 22);
            } else {
                originTag.color = entry.Origin.Color;
                originTagText.text = Tr.T("모드");
                originLabel.text = entry.Origin.Title;
                originLabel.color = entry.Origin.Color;
                originLabel.rectTransform.At(textX + 42, Top + 49, textWidth - 42, 22);
                Ui.Fit(originLabel, textWidth - 42, 10);
            }

            string cost = CostText(entry);
            Chip(0, "Lv", entry.Element.Value.ToString(), Ui.Ink);
            Chip(1, Tr.T("소모"), cost.Length > 0 ? cost : "-", cost.Length > 0 ? CostColor(entry, false) : Ui.Dim);
            Chip(2, Tr.T("남은 횟수"), entry.IsSpell ? entry.Stock.ToString() : "-", !entry.IsSpell ? Ui.Dim : entry.Stock <= 3 ? Ui.Bad : Ui.Ink);

            bool favorite = EClass.player.favAbility.Contains(entry.Element.id);
            favLabel.text = favorite ? "★" : "☆";
            favLabel.color = favorite ? Ui.Star : Ui.Heading;
        }

        // The game's description of the ability, as its examine window writes it. The writer runs
        // code of the ability, which may be a mod's. When it throws, the note shows the plain
        // description text and the rest of the window is drawn as usual.
        void WriteNote(Entry entry) {
            var pc = EClass.pc;
            // UINote.Clear swaps the skin for the note and Build puts it back; a throw in between skips Build.
            var skin = SkinManager.tempSkin;
            try {
                entry.Element.WriteNote(note, pc.elements, n => entry.Element._WriteNote(n, pc, entry.Act));
            } catch (Exception e) {
                SkinManager.tempSkin = skin;
                Plugin.Warn("Description of " + entry.Alias + " failed: " + e);
                Plugin.Guard("plain description", () => {
                    string detail = entry.Row.GetDetail();
                    note.Clear();
                    if (!string.IsNullOrEmpty(detail)) note.AddText("NoteText_flavor_element", detail);
                    note.Build();
                });
                return;
            }
            // The header above already shows the icon and name; drop the note's own copy and the gap under it.
            var lines = note.target ? note.target : (RectTransform)note.transform;
            var header = lines.Find("HeaderAbility(Clone)");
            if (header) {
                int next = header.GetSiblingIndex() + 1;
                if (next < lines.childCount && lines.GetChild(next).name == "Space(Clone)") lines.GetChild(next).gameObject.SetActive(false);
                header.gameObject.SetActive(false);
            }
        }

        // One of three figures under the header: a small label over a large value.
        void Chip(int index, string label, string value, Color color) {
            const float gap = 6;
            float w = (rightWidth - 2 * gap) / 3;
            var tile = Ui.Box(chips, "Chip", Brown(.1f));
            tile.rectTransform.At(index * (w + gap), 0, w, ChipHeight);
            var top = Ui.Cell(tile.transform, label, 11, Ui.Dim, TextAnchor.MiddleCenter);
            top.rectTransform.At(0, 3, w, 16);
            var figure = Ui.Cell(tile.transform, value, 17, color, TextAnchor.MiddleCenter);
            figure.fontStyle = FontStyle.Bold;
            figure.rectTransform.At(0, 18, w, 26);
        }

        internal string StatusText => status ? status.text : "";
        internal InputField SearchField => search;
        internal void RevealSelected() { if (selected != null) Reveal(selected); }
        // The number of rows that hold abilities: rows of cards, or rows of the list.
        internal int RowCount { get { int rows = 0; foreach (var line in lines) if (line.Count > 0) rows++; return rows; } }

        void Say(string text, bool bad) {
            if (!status) return;
            status.text = text;
            status.color = bad ? Ui.Bad : Ui.Good;
        }

        // Left click selects, a double click uses and a drag carries the ability to one of the game's
        // slots. Hover is reported to the caller. A right click comes through the window's
        // OnRightClick, which asks Under() what the pointer is on.
        sealed class Clicks : MonoBehaviour, IPointerClickHandler, IPointerEnterHandler, IPointerExitHandler, IBeginDragHandler, IDragHandler {
            static readonly List<RaycastResult> hits = new List<RaycastResult>();
            string alias;
            AbilityWindow owner;
            Action<bool> hover;
            // The picture that follows the pointer during a drag.
            internal Image Icon;

            // The ability whose card or row is the topmost thing under the pointer, or null.
            internal static string Under() {
                var system = EventSystem.current;
                if (!system) return null;
                hits.Clear();
                system.RaycastAll(new PointerEventData(system) { position = Input.mousePosition }, hits);
                if (hits.Count == 0) return null;
                var clicks = hits[0].gameObject.GetComponentInParent<Clicks>();
                return clicks ? clicks.alias : null;
            }

            internal static Clicks On(Graphic target, string alias, AbilityWindow owner, Action<bool> hover = null) {
                target.raycastTarget = true;
                var clicks = target.gameObject.AddComponent<Clicks>();
                clicks.alias = alias;
                clicks.owner = owner;
                clicks.hover = hover;
                return clicks;
            }

            // Taking the drag here also keeps the list from scrolling under a dragged card. The window
            // follows the pointer itself from then on, so the drag outlives this card.
            public void OnBeginDrag(PointerEventData data) {
                Plugin.Guard("drag", () => {
                    if (owner && data.button == PointerEventData.InputButton.Left) owner.BeginDrag(alias, Icon);
                });
            }

            public void OnDrag(PointerEventData data) { }

            public void OnPointerEnter(PointerEventData data) => hover?.Invoke(true);
            public void OnPointerExit(PointerEventData data) => hover?.Invoke(false);

            public void OnPointerClick(PointerEventData data) {
                Plugin.Guard("click", () => {
                    // The release that ends a drag is not a click.
                    if (!owner || data.button != PointerEventData.InputButton.Left || data.dragging || owner.DragJustEnded) return;
                    if (data.clickCount >= 2) owner.Use(alias);
                    else owner.Select(alias);
                });
            }
        }
    }
}
