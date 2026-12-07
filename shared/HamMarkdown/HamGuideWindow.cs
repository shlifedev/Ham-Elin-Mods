using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace HamShared {
    // The guide window: a white page like a documentation site, with the pages of the guide in a
    // sidebar on the left and the page in a scrolling column on the right. It is a game layer, so
    // the game pauses, the map ignores clicks, and Esc or a right-click closes it.
    //
    // Every mod that lists this unit has its own copy of the window, and the copies share nothing
    // at run time. They share files: each mod ships its pages in <package>/Guide, and the window
    // shows the guides of the other installed mods too, in a menu at the top of the sidebar. The
    // copy of the mod whose entry the player clicked draws every guide.
    internal sealed class HamGuideWindow : ELayer {
        internal static HamGuideWindow Instance;
        static HamGuideBook home;
        static string lastBook, lastPage;

        const float SideWidth = 256, TopHeight = 56;

        internal HamGuideBook Book;
        internal List<HamGuideBook> Books = new List<HamGuideBook>();
        internal string Page, Error;
        internal HamWebView View;
        internal ScrollRect Scroll;
        internal RectTransform Content;
        RectTransform window, nav, menu, langButton, pulse;
        TextMeshProUGUI crumb, switchLabel, brand, langLabel;
        Image switchEdge, pulseRing, pulsePing;
        string menuKind;
        float pageWidth, columnWidth;
        bool hangul;

        // ---- open and close ----

        // Opens the window on a page of the mod's own book, or on the page shown last.
        internal static void Show(HamGuideBook book, string page) {
            if (book == null) return;
            if (Instance) {
                Instance.Go(page != null ? home : Instance.Book, page);
                return;
            }
            if (!CanOpen()) return;
            home = book;
            if (!string.IsNullOrEmpty(page)) {
                lastBook = book.Id;
                lastPage = page;
            }
            HamWebFonts.Ensure();
            var go = new GameObject("HamGuideWindow", typeof(RectTransform));
            go.SetActive(false);
            go.layer = EClass.ui.gameObject.layer;
            var layer = go.AddComponent<HamGuideWindow>();
            layer.option = new Option();
            layer.onKill = new UnityEngine.Events.UnityEvent();
            EClass.ui.AddLayer(layer);
        }

        internal static void Hide() {
            if (Instance) Instance.Close();
        }

        const string DoorName = "HamGuideDoor", OptionsDoorName = "HamOptionsDoor";

        // The entry that opens the guide, under Ham in the game's Esc menu. Every mod with a guide
        // calls this in its postfix on UIContextMenuManager.Create, and the first one to reach the
        // menu adds the entry: one entry for all of them, since the window shows the guides of every
        // installed mod. That mod's copy opens the window on its own guide. The entry is found by
        // its object name, which is a contract between released mods like the Guide folder. It
        // stands after the entry of the shared settings window, or first among the entries.
        internal static void Door(UIContextMenu systemMenu, HamGuideBook book, Func<string> caption) {
            var ham = HamMenu.In(systemMenu);
            foreach (var item in ham.GetComponentsInChildren<UIContextMenuItem>(true))
                if (item.name == DoorName) return;
            string text = null;
            try { text = caption?.Invoke(); } catch { }
            var button = ham.AddButton(string.IsNullOrEmpty(text) ? "Ham Guide" : text, () => {
                HamMenu.CloseAll(ham);
                // The window opens on the next frame: it refuses to open while a menu is still up.
                EClass.core.actionsNextFrame.Add(() => HamLog.Guard("open guide", () => Show(book, null)));
            }, false);
            // The menu is not active yet while the game creates it, so the entry is found by walking up.
            UIContextMenuItem entry = null;
            for (var at = button.transform; at && !entry; at = at.parent) entry = at.GetComponent<UIContextMenuItem>();
            if (!entry) return;
            entry.name = DoorName;
            // Among the entries only: a menu keeps children of its own in front of them, such as its
            // background, and an entry moved before the background lies under it, out of the pointer's reach.
            var list = entry.transform.parent;
            int first = -1, after = -1;
            for (int i = 0; i < list.childCount; i++) {
                var child = list.GetChild(i);
                if (child == entry.transform || !child.GetComponent<UIContextMenuItem>()) continue;
                if (first < 0) first = i;
                if (child.name == OptionsDoorName) after = i + 1;
            }
            if (after >= 0) entry.transform.SetSiblingIndex(after);
            else if (first >= 0) entry.transform.SetSiblingIndex(first);
        }

        // Only in a started game with no other window, menu or drag in the way.
        static bool CanOpen() {
            var core = EClass.core;
            if (!core || !core.IsGameStarted || EClass.game == null || EClass.game.isLoading || EClass.pc == null) return false;
            var ui = EClass.ui;
            return ui && ui.layers.Count == 0 && !ui.contextMenu.isActive && !ui.IsDragging && !LayerDrama.Instance;
        }

        public override void OnAfterAddLayer() {
            base.OnAfterAddLayer();
            Instance = this;
            // Korean wraps at spaces, as on the web, while the window is open.
            try {
                hangul = TMP_Settings.useModernHangulLineBreakingRules;
                TMP_Settings.useModernHangulLineBreakingRules = true;
            } catch { }
            HamLog.Guard("build guide window", () => {
                // Another mod's window may have changed the language since this one last opened.
                HamGuideLanguage.Reload();
                HamGuideSeen.Reload();
                Books = Discover(home);
                Book = Find(lastBook) ?? home;
                Build();
                Go(Book, lastPage);
            });
        }

        public override void OnKill() {
            try { TMP_Settings.useModernHangulLineBreakingRules = hangul; } catch { }
            if (Instance == this) Instance = null;
            HamMdInline.Broken = null;
            base.OnKill();
        }

        void Update() {
            // A clicked button stays selected in Unity's event system and would take Enter and the arrows.
            var system = EventSystem.current;
            var held = system ? system.currentSelectedGameObject : null;
            if (held && held.transform.IsChildOf(transform) && !Input.GetMouseButton(0)) system.SetSelectedGameObject(null);
            if (pulse) Animate(Time.unscaledTime);
        }

        // ---- the guides of other mods ----

        // The opening mod's book first, then every other active package with Guide/topics.txt, by title.
        static List<HamGuideBook> Discover(HamGuideBook own) {
            var found = new List<HamGuideBook>();
            string ownDir = OwnDir();
            try {
                var packages = BaseModManager.Instance != null ? BaseModManager.Instance.packages : null;
                if (packages != null) {
                    foreach (var p in packages) {
                        if (p == null || !p.activated || p.dirInfo == null || string.IsNullOrEmpty(p.id)) continue;
                        if (Same(p.id, own.Id) || found.Any(b => Same(b.Id, p.id))) continue;
                        string dir = p.dirInfo.FullName;
                        if (ownDir != null && SamePath(dir, ownDir)) continue;
                        string folder = Path.Combine(dir, "Guide");
                        if (!File.Exists(Path.Combine(folder, "topics.txt")) || SamePath(folder, own.Folder)) continue;
                        string title = string.IsNullOrEmpty(p.title) ? p.id : p.title;
                        var book = new HamGuideBook { Id = p.id, Title = () => title, Folder = folder };
                        if (book.Pages.First() != null) found.Add(book);
                    }
                }
            } catch (Exception e) {
                HamLog.Warn("Guides of other mods: " + e.Message);
            }
            var books = new List<HamGuideBook> { own };
            books.AddRange(found.OrderBy(b => b.Name, StringComparer.OrdinalIgnoreCase));
            return books;
        }

        // The folder of this mod's DLL, which is its package folder.
        static string OwnDir() {
            try {
                string dll = typeof(HamGuideWindow).Assembly.Location;
                return string.IsNullOrEmpty(dll) ? null : Path.GetDirectoryName(dll);
            } catch {
                return null;
            }
        }

        static bool Same(string a, string b) {
            return !string.IsNullOrEmpty(a) && string.Equals(a, b, StringComparison.OrdinalIgnoreCase);
        }

        static bool SamePath(string a, string b) {
            if (string.IsNullOrEmpty(a) || string.IsNullOrEmpty(b)) return false;
            try {
                return string.Equals(Path.GetFullPath(a).TrimEnd('\\', '/'), Path.GetFullPath(b).TrimEnd('\\', '/'), StringComparison.OrdinalIgnoreCase);
            } catch {
                return false;
            }
        }

        HamGuideBook Find(string id) {
            return string.IsNullOrEmpty(id) ? null : Books.FirstOrDefault(b => Same(b.Id, id));
        }

        // mod:<package id> or mod:<package id>/<page>: the book, or null when that mod is not here.
        HamGuideBook ModLink(string url, out string page) {
            page = null;
            string rest = url.Substring(4);
            int slash = rest.IndexOf('/');
            if (slash >= 0) {
                page = rest.Substring(slash + 1);
                rest = rest.Substring(0, slash);
            }
            return Find(rest);
        }

        // ---- frame ----

        void Build() {
            var root = (RectTransform)transform;
            var area = root.rect;
            float width = Mathf.Clamp(area.width - 120, 760, 1240), height = Mathf.Clamp(area.height - 90, 480, 920);

            var shade = HamWeb.Box(root, "Shade", new Color(0, 0, 0, .4f));
            shade.raycastTarget = true;
            shade.rectTransform.Fill();

            var shadow = HamWeb.Box(root, "Shadow", new Color(0, 0, 0, .35f));
            shadow.sprite = HamWeb.Shadow;
            shadow.type = Image.Type.Sliced;
            shadow.rectTransform.anchorMin = shadow.rectTransform.anchorMax = shadow.rectTransform.pivot = new Vector2(.5f, .5f);
            shadow.rectTransform.anchoredPosition = new Vector2(0, -8);
            shadow.rectTransform.sizeDelta = new Vector2(width + 60, height + 60);

            window = HamWeb.Node("Window", root);
            window.anchorMin = window.anchorMax = window.pivot = new Vector2(.5f, .5f);
            window.sizeDelta = new Vector2(width, height);
            var paper = HamWeb.Paint(window.gameObject);
            paper.color = HamWeb.Page;
            HamWeb.Round(paper, 10);
            paper.raycastTarget = true;
            window.gameObject.AddComponent<Mask>().showMaskGraphic = true;

            // Sidebar: the name of the guide, the menu of the other mods' guides, and the pages.
            HamWeb.Box(window, "Side", HamWeb.Subtle).rectTransform.Place(0, 0, SideWidth, height);
            HamWeb.Box(window, "SideLine", HamWeb.Border).rectTransform.Place(SideWidth - 1, 0, 1, height);
            // With the guides of other mods, the menu of guides stands where the name is.
            if (Books.Count > 1) {
                Switch(window, 12, 12, SideWidth - 24);
                if (Books.Any(b => b != Book && !HamGuideSeen.Has(b.Id))) Pulse(window, 12, 12, SideWidth - 24, 36);
            } else {
                brand = HamWeb.Text(window, HamMdInline.Literal(home.Name), 17, HamWeb.Fg, 1.2f);
                brand.fontWeight = FontWeight.SemiBold;
                brand.alignment = TextAlignmentOptions.MidlineLeft;
                brand.rectTransform.Place(24, 14, SideWidth - 48, 34);
            }
            var navArea = HamWeb.Node("Nav", window).Place(12, 60, SideWidth - 24, height - 72);
            nav = Scroller(navArea, out _, new RectOffset(0, 8, 0, 12), 2);

            // Top bar: where the page is, the language menu and the close button.
            pageWidth = width - SideWidth;
            var top = HamWeb.Node("Top", window).Place(SideWidth, 0, pageWidth, TopHeight);
            crumb = HamWeb.Text(top, "", 14, HamWeb.Muted, 1.2f);
            crumb.alignment = TextAlignmentOptions.MidlineLeft;
            crumb.enableWordWrapping = false;
            crumb.overflowMode = TextOverflowModes.Ellipsis;
            crumb.rectTransform.Fill(32, 0, 72, 0);
            HamWeb.Box(window, "TopLine", HamWeb.BorderMuted).rectTransform.Place(SideWidth, TopHeight, pageWidth, 1);
            var close = Button(window, HamWebView.Glyph(HamWebView.Icon.Close, "✕"), 16, HamWeb.Muted, Close);
            ((RectTransform)close.transform).Place(width - 52, 12, 34, 34);
            var language = Button(window, "", 14, HamWeb.Muted, () => { if (menuKind == "language") CloseMenu(); else OpenLanguageMenu(); });
            langButton = (RectTransform)language.transform;
            langLabel = language.GetComponentInChildren<TextMeshProUGUI>();
            langLabel.enableWordWrapping = false;

            // The page: a column of reading width in the middle, as a documentation site has.
            var pageArea = HamWeb.Node("Page", window).Place(SideWidth, TopHeight + 1, pageWidth, height - TopHeight - 1);
            columnWidth = Mathf.Min(pageWidth - 96, 860);
            int side = Mathf.RoundToInt((pageWidth - columnWidth) / 2);
            Content = Scroller(pageArea, out Scroll, new RectOffset(side, side, 32, 64), 0);

            // Tips of pictures and links show over the whole window, on top of everything.
            HamHoverCard.Attach(root);
        }

        // The button that names the guide shown and opens the menu of guides, as GitHub's branch
        // menu does: a white box with a thin border and a chevron.
        void Switch(Transform parent, float x, float y, float w) {
            var edge = switchEdge = HamWeb.Box(parent, "Books", HamWeb.Border, 6);
            edge.rectTransform.Place(x, y, w, 36);
            var face = HamWeb.Box(edge.transform, "Face", HamWeb.Page, 5);
            face.rectTransform.Fill(1, 1, 1, 1);
            face.raycastTarget = true;
            switchLabel = HamWeb.Text(face.transform, "", 15, HamWeb.Fg, 1.2f);
            switchLabel.fontWeight = FontWeight.SemiBold;
            switchLabel.alignment = TextAlignmentOptions.MidlineLeft;
            switchLabel.enableWordWrapping = false;
            switchLabel.overflowMode = TextOverflowModes.Ellipsis;
            switchLabel.rectTransform.Fill(12, 0, 32, 0);
            var chevron = HamWeb.Text(face.transform, HamWebView.Glyph(HamWebView.Icon.Down, "▾"), 11, HamWeb.Muted, 1f);
            chevron.alignment = TextAlignmentOptions.Midline;
            chevron.rectTransform.anchorMin = new Vector2(1, 0);
            chevron.rectTransform.anchorMax = new Vector2(1, 1);
            chevron.rectTransform.pivot = new Vector2(1, .5f);
            chevron.rectTransform.sizeDelta = new Vector2(28, 0);
            chevron.rectTransform.anchoredPosition = new Vector2(-4, 0);
            var button = face.gameObject.AddComponent<Button>();
            button.targetGraphic = face;
            var colors = button.colors;
            colors.normalColor = Color.white;
            colors.highlightedColor = HamWeb.Subtle;
            colors.pressedColor = HamWeb.Hex("eff2f5");
            colors.selectedColor = Color.white;
            colors.colorMultiplier = 1;
            button.colors = colors;
            button.onClick.AddListener(() => HamLog.Guard("guide menu", () => { if (menu) CloseMenu(); else OpenMenu(); }));
        }

        // While the menu holds a guide the player has not seen, the menu button calls for a look, as
        // a web page marks something new: a blue ring breathes around the button, and a blue dot at
        // its corner sends out waves. Opening the menu, or a page of every guide, stops it.
        void Pulse(Transform parent, float x, float y, float w, float h) {
            pulseRing = HamWeb.Box(parent, "PulseRing", HamWeb.Accent, 9);
            pulseRing.rectTransform.Place(x - 3, y - 3, w + 6, h + 6);
            // Behind the button, so only its edge shows around it.
            if (switchEdge) pulseRing.transform.SetSiblingIndex(switchEdge.transform.GetSiblingIndex());
            pulse = HamWeb.Node("Pulse", parent);
            pulse.anchorMin = pulse.anchorMax = new Vector2(0, 1);
            pulse.pivot = new Vector2(.5f, .5f);
            pulse.anchoredPosition = new Vector2(x + w - 5, -(y + 5));
            pulse.sizeDelta = new Vector2(10, 10);
            pulsePing = HamWeb.Box(pulse, "Ping", HamWeb.Accent, 5);
            pulsePing.rectTransform.Fill();
            HamWeb.Box(pulse, "Halo", HamWeb.Page, 7).rectTransform.Fill(-2, -2, -2, -2);
            HamWeb.Box(pulse, "Dot", HamWeb.Accent, 5).rectTransform.Fill();
            Animate(Time.unscaledTime);
        }

        void Animate(float time) {
            const float period = 1.6f;
            float wave = Mathf.Repeat(time, period) / period;
            float breath = .5f - .5f * Mathf.Cos(time * Mathf.PI * 2 / period);
            float spread = 1 - (1 - wave) * (1 - wave);
            pulsePing.rectTransform.localScale = Vector3.one * (1 + 1.8f * spread);
            pulsePing.color = Alpha(HamWeb.Accent, .5f * (1 - wave));
            pulseRing.color = Alpha(HamWeb.Accent, .1f + .25f * breath);
            if (switchEdge) switchEdge.color = Color.Lerp(HamWeb.Border, HamWeb.Accent, .4f + .6f * breath);
        }

        static Color Alpha(Color color, float alpha) {
            color.a = alpha;
            return color;
        }

        void StopPulse() {
            if (pulse) Destroy(pulse.gameObject);
            if (pulseRing) Destroy(pulseRing.gameObject);
            pulse = null;
            pulseRing = pulsePing = null;
            if (switchEdge) switchEdge.color = HamWeb.Border;
        }

        // The menu of guides under the button: one row per mod, a check at the one shown, and a
        // badge at each guide the player had not seen yet, which from now on counts as seen.
        internal void OpenMenu() {
            if (Books.Count < 2) { CloseMenu(); return; }
            string fresh = home.Label?.Invoke("new") ?? "New";
            var rows = Books.Select(book => new MenuRow {
                Text = HamMdInline.Literal(book.Name),
                Selected = book == Book,
                Badge = book != Book && !HamGuideSeen.Has(book.Id) ? fresh : null,
                Press = () => { if (book != Book) Go(book, null); },
            }).ToList();
            Popup("books", 12, 52, SideWidth - 24, rows);
            HamGuideSeen.Add(Books.Select(b => b.Id));
            StopPulse();
        }

        // The language menu under its button: the game's language first, then every language this
        // guide has pages in, each by its own name. A pick applies to the guides of every mod.
        internal void OpenLanguageMenu() {
            string game = home.Label?.Invoke("game-language") ?? "Game language";
            string chosen = HamGuideLanguage.Chosen;
            var rows = new List<MenuRow> {
                new MenuRow {
                    Text = HamMdInline.Literal(game) + " <color=#59636e>(" + HamMdInline.Literal(HamGuideLanguage.Name(HamGuideLanguage.Game)) + ")</color>",
                    Selected = chosen == null,
                    Press = () => SetLanguage(null),
                },
            };
            var codes = Book.Pages.Languages();
            if (chosen != null && !codes.Contains(chosen)) codes.Add(chosen);
            foreach (string code in codes) {
                rows.Add(new MenuRow {
                    Text = HamMdInline.Literal(HamGuideLanguage.Name(code)),
                    Selected = chosen == code,
                    Rule = rows.Count == 1,
                    Press = () => SetLanguage(code),
                });
            }
            var probe = HamWeb.Text(transform, "", 14, HamWeb.Fg, 1.2f);
            probe.fontWeight = FontWeight.SemiBold;
            float w = rows.Max(r => probe.GetPreferredValues(r.Text).x) + 30 + 8 + 12 + 4;
            Destroy(probe.gameObject);
            w = Mathf.Clamp(Mathf.Ceil(w), 180, 360);
            float right = langButton.anchoredPosition.x + langButton.sizeDelta.x;
            Popup("language", right - w, 50, w, rows);
        }

        // Shows the guide in a language, or in the game's language for null, on the same page.
        internal void SetLanguage(string code) {
            HamGuideLanguage.Chosen = code;
            Go(Book, Page);
        }

        struct MenuRow {
            internal string Text, Badge;
            internal bool Selected, Rule;
            internal Action Press;
        }

        // A menu that stands at a place of the window, given from its top left corner: rows with a
        // check at the selected one, and a line over a row with Rule. A click outside closes it.
        void Popup(string kind, float left, float top, float w, List<MenuRow> rows) {
            CloseMenu();
            var root = (RectTransform)transform;
            menu = HamWeb.Node("Menu", root).Fill();
            menuKind = kind;
            var catcher = HamWeb.Box(menu, "Outside", new Color(0, 0, 0, 0));
            catcher.rectTransform.Fill();
            catcher.raycastTarget = true;
            catcher.gameObject.AddComponent<Button>().onClick.AddListener(CloseMenu);

            const float row = 32, pad = 6, rule = 9;
            float h = rows.Count * row + rows.Count(r => r.Rule) * rule + pad * 2;
            var corner = HamWeb.Node("Corner", menu);
            corner.anchorMin = corner.anchorMax = new Vector2(.5f, .5f);
            corner.pivot = new Vector2(0, 1);
            corner.sizeDelta = new Vector2(w, h);
            corner.anchoredPosition = new Vector2(-window.sizeDelta.x / 2 + left, window.sizeDelta.y / 2 - top);

            var shadow = HamWeb.Box(corner, "Shadow", new Color(0, 0, 0, .14f));
            shadow.sprite = HamWeb.Shadow;
            shadow.type = Image.Type.Sliced;
            shadow.pixelsPerUnitMultiplier = 3;
            shadow.rectTransform.Fill(-12, -6, -12, -18);
            var edge = HamWeb.Box(corner, "Edge", HamWeb.Border, 12);
            edge.rectTransform.Fill();
            var face = HamWeb.Box(edge.transform, "Face", HamWeb.Page, 11);
            face.rectTransform.Fill(1, 1, 1, 1);
            face.raycastTarget = true;

            float y = pad - 1;
            foreach (var r in rows) {
                if (r.Rule) {
                    HamWeb.Box(face.transform, "Rule", HamWeb.BorderMuted).rectTransform.Place(0, y + (rule - 1) / 2, w - 2, 1);
                    y += rule;
                }
                var item = HamWeb.Box(face.transform, "Row", HamWeb.Hover, 6);
                item.rectTransform.Place(pad - 1, y, w - pad * 2, row);
                item.raycastTarget = true;
                y += row;
                if (r.Selected) {
                    var check = HamWeb.Text(item.transform, HamWebView.Glyph(HamWebView.Icon.Check, "✓"), 13, HamWeb.Fg, 1f);
                    check.alignment = TextAlignmentOptions.Center;
                    check.rectTransform.Place(4, 0, 24, row);
                }
                float end = 8;
                if (r.Badge != null) end += Badge(item.transform, r.Badge) + 6;
                var text = HamWeb.Text(item.transform, r.Text, 14, HamWeb.Fg, 1.2f);
                if (r.Selected) text.fontWeight = FontWeight.SemiBold;
                text.alignment = TextAlignmentOptions.MidlineLeft;
                text.enableWordWrapping = false;
                text.overflowMode = TextOverflowModes.Ellipsis;
                text.rectTransform.Fill(30, 0, end, 0);
                var button = item.gameObject.AddComponent<Button>();
                button.targetGraphic = item;
                var colors = button.colors;
                colors.normalColor = new Color(1, 1, 1, 0);
                colors.highlightedColor = Color.white;
                colors.pressedColor = Color.white;
                colors.selectedColor = colors.normalColor;
                button.colors = colors;
                var press = r.Press;
                button.onClick.AddListener(() => HamLog.Guard("guide menu", () => {
                    CloseMenu();
                    press();
                }));
            }
            HamHoverCard.HideAll();
        }

        // GitHub's blue label with a thin edge, at the right end of a menu row. Returns its width.
        static float Badge(Transform row, string word) {
            var edge = HamWeb.Box(row, "Badge", HamWeb.Accent, 10);
            var face = HamWeb.Box(edge.transform, "Face", HamWeb.Page, 9);
            face.rectTransform.Fill(1, 1, 1, 1);
            var label = HamWeb.Text(face.transform, HamMdInline.Literal(word), 12, HamWeb.Accent, 1f);
            label.fontWeight = FontWeight.SemiBold;
            label.alignment = TextAlignmentOptions.Center;
            label.enableWordWrapping = false;
            label.rectTransform.Fill();
            float w = Mathf.Ceil(label.GetPreferredValues(label.text).x) + 16;
            var r = edge.rectTransform;
            r.anchorMin = r.anchorMax = r.pivot = new Vector2(1, .5f);
            r.anchoredPosition = new Vector2(-8, 0);
            r.sizeDelta = new Vector2(w, 20);
            return w;
        }

        internal void CloseMenu() {
            if (menu) Destroy(menu.gameObject);
            menu = null;
            menuKind = null;
        }

        internal bool MenuOpen => menu;

        // The language button: a globe, the name of the language shown and a chevron. Its width
        // follows the name, and the breadcrumb ends before it.
        void ShowLanguage() {
            if (!langLabel) return;
            bool icons = HamWebFonts.HasIcons;
            string text = (icons ? HamWebView.Glyph(HamWebView.Icon.Globe, "") + "<space=0.45em>" : "")
                + HamMdInline.Literal(HamGuideLanguage.Name(HamGuideLanguage.Current))
                + "<space=0.4em><size=72%>" + HamWebView.Glyph(HamWebView.Icon.Down, "▾") + "</size>";
            langLabel.text = text;
            float w = Mathf.Ceil(langLabel.GetPreferredValues(text).x) + 22;
            float width = window.sizeDelta.x;
            langButton.Place(width - 52 - 6 - w, 12, w, 34);
            crumb.rectTransform.Fill(32, 0, 58 + w + 12, 0);
        }

        // A scrolling column with a thin scrollbar that shows while the content is longer than the view.
        RectTransform Scroller(RectTransform area, out ScrollRect scroll, RectOffset padding, float spacing) {
            scroll = area.gameObject.AddComponent<ScrollRect>();
            var viewport = HamWeb.Node("Viewport", area).Fill();
            var catcher = viewport.gameObject.AddComponent<Image>();
            catcher.color = new Color(1, 1, 1, 0);
            viewport.gameObject.AddComponent<RectMask2D>();
            var content = HamWeb.Node("Content", viewport);
            content.anchorMin = new Vector2(0, 1);
            content.anchorMax = new Vector2(1, 1);
            content.pivot = new Vector2(.5f, 1);
            content.sizeDelta = Vector2.zero;
            var column = content.gameObject.AddComponent<VerticalLayoutGroup>();
            column.padding = padding;
            column.spacing = spacing;
            column.childControlWidth = true;
            column.childControlHeight = true;
            column.childForceExpandWidth = true;
            column.childForceExpandHeight = false;
            content.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            scroll.viewport = viewport;
            scroll.content = content;
            scroll.horizontal = false;
            scroll.movementType = ScrollRect.MovementType.Clamped;
            scroll.scrollSensitivity = 40;

            var bar = HamWeb.Node("Scrollbar", area);
            bar.anchorMin = new Vector2(1, 0);
            bar.anchorMax = new Vector2(1, 1);
            bar.pivot = new Vector2(1, .5f);
            bar.sizeDelta = new Vector2(10, -8);
            bar.anchoredPosition = new Vector2(-3, 0);
            var slide = HamWeb.Node("Slide", bar).Fill(2, 0, 2, 0);
            var handle = HamWeb.Node("Handle", slide);
            handle.sizeDelta = Vector2.zero;
            var thumb = HamWeb.Paint(handle.gameObject);
            thumb.color = HamWeb.Thumb;
            HamWeb.Round(thumb, 3);
            var scrollbar = bar.gameObject.AddComponent<Scrollbar>();
            scrollbar.handleRect = handle;
            scrollbar.targetGraphic = thumb;
            scrollbar.direction = Scrollbar.Direction.BottomToTop;
            scroll.verticalScrollbar = scrollbar;
            scroll.verticalScrollbarVisibility = ScrollRect.ScrollbarVisibility.AutoHide;
            return content;
        }

        // A flat button that shows a light gray background under the pointer.
        Button Button(Transform parent, string text, float size, Color color, Action press) {
            var back = HamWeb.Box(parent, "Button", HamWeb.Hover, 6);
            back.raycastTarget = true;
            var label = HamWeb.Text(back.transform, text, size, color, 1f);
            label.alignment = TextAlignmentOptions.Center;
            label.rectTransform.Fill();
            var button = back.gameObject.AddComponent<Button>();
            button.targetGraphic = back;
            var colors = button.colors;
            colors.normalColor = new Color(1, 1, 1, 0);
            colors.highlightedColor = Color.white;
            colors.pressedColor = new Color(1, 1, 1, 1.6f);
            colors.selectedColor = new Color(1, 1, 1, 0);
            colors.colorMultiplier = 1;
            button.colors = colors;
            button.onClick.AddListener(() => HamLog.Guard("guide button", press));
            return button;
        }

        // ---- pages ----

        internal void Go(string page) {
            Go(Book, page);
        }

        internal void Go(HamGuideBook book, string page) {
            if (book != null) Book = book;
            var pages = Book.Pages;
            page = Normalize(page);
            if (string.IsNullOrEmpty(page) || pages.PathOf(page) == null) page = pages.First();
            Page = lastPage = page;
            lastBook = Book.Id;
            Error = null;
            HamGuideSeen.Add(new[] { Book.Id });
            if (pulse && Books.All(b => HamGuideSeen.Has(b.Id))) StopPulse();
            CloseMenu();
            HamHoverCard.HideAll();
            HamWebFonts.Prefer(HamGuideLanguage.Current);
            if (switchLabel) switchLabel.text = HamMdInline.Literal(Book.Name);
            if (brand) brand.text = HamMdInline.Literal(home.Name);
            ShowLanguage();
            FillNav();
            foreach (Transform child in Content) Destroy(child.gameObject);
            Content.DetachChildren();

            var entries = pages.List();
            int at = entries.FindIndex(e => !e.Group && e.Id == page);
            string group = at > 0 ? entries.Take(at).LastOrDefault(e => e.Group)?.Title : null;
            string title = page == null ? "" : pages.TitleOf(page);
            crumb.text = HamMdInline.Literal(Book.Name) + Separator + (group != null ? HamMdInline.Literal(group) + Separator : "")
                + "<color=#1f2328>" + HamMdInline.Literal(title) + "</color>";

            string path = pages.PathOf(page);
            if (path == null) {
                Error = "no page " + page + " in " + pages.Dir;
                HamWeb.Text(Content, HamMdInline.Literal(Error), HamWeb.Base, HamWeb.Muted);
                return;
            }
            // A link to the guide of a mod that is not installed is drawn muted, with a tip.
            string missing = home.Label?.Invoke("not-installed") ?? "This mod is not installed";
            HamMdInline.Broken = url => url.StartsWith("mod:") && ModLink(url, out _) == null ? missing : null;
            View = new HamWebView(Path.GetDirectoryName(path), Open, home.Label);
            View.Draw(Content, HamMdParser.Parse(File.ReadAllText(path)), columnWidth);
            LayoutRebuilder.ForceRebuildLayoutImmediate(Content);
            Scroll.verticalNormalizedPosition = 1;
        }

        const string Separator = "<space=0.6em><color=#818b98>/</color><space=0.6em>";

        // The page shown, its language and its file, for the test entry.
        internal string Opened => Book.Id + "/" + Page + " (" + HamGuideLanguage.Current + ") from " + (Book.Pages.PathOf(Page) ?? Book.Pages.Dir);

        static string Normalize(string page) {
            if (string.IsNullOrEmpty(page)) return page;
            page = page.Trim();
            if (page.StartsWith("#")) page = page.Substring(1);
            if (page.StartsWith("./")) page = page.Substring(2);
            if (page.EndsWith(".md", StringComparison.OrdinalIgnoreCase)) page = page.Substring(0, page.Length - 3);
            return page;
        }

        // A clicked link: a page of this guide or of another mod's, a heading of this page, or a web address.
        internal void Open(string url) {
            if (string.IsNullOrEmpty(url)) return;
            if (url.StartsWith("http://") || url.StartsWith("https://")) {
                Application.OpenURL(url);
                return;
            }
            if (url.StartsWith("mod:")) {
                var book = ModLink(url, out string page);
                if (book != null) Go(book, page);
                return;
            }
            string id = Normalize(url);
            if (Book.Pages.PathOf(id) != null) { Go(id); return; }
            if (url.StartsWith("#") && View != null && View.Anchors.TryGetValue(id, out var target)) ScrollTo(target);
        }

        internal void ScrollTo(RectTransform target) {
            Canvas.ForceUpdateCanvases();
            float y = -Content.InverseTransformPoint(target.position).y - target.rect.height * (1 - target.pivot.y);
            float room = Mathf.Max(0, Content.rect.height - Scroll.viewport.rect.height);
            Content.anchoredPosition = new Vector2(Content.anchoredPosition.x, Mathf.Clamp(y - 16, 0, room));
        }

        void FillNav() {
            foreach (Transform child in nav) Destroy(child.gameObject);
            nav.DetachChildren();
            bool first = true;
            foreach (var entry in Book.Pages.List()) {
                if (entry.Group) {
                    if (!first) HamWeb.Space(nav, 14);
                    var label = HamWeb.Text(nav, HamMdInline.Literal(entry.Title), 12.5f, HamWeb.Muted, 1.3f);
                    label.fontWeight = FontWeight.SemiBold;
                    label.margin = new Vector4(12, 4, 8, 4);
                    first = false;
                    continue;
                }
                first = false;
                bool selected = entry.Id == Page;
                string id = entry.Id;
                var item = HamWeb.Box(nav, "Item", selected ? HamWeb.Selected : HamWeb.Hover, 6);
                item.raycastTarget = true;
                HamWeb.Size(item, height: 32);
                var text = HamWeb.Text(item.transform, HamMdInline.Literal(entry.Title), 14, HamWeb.Fg, 1.2f);
                text.alignment = TextAlignmentOptions.MidlineLeft;
                text.enableWordWrapping = false;
                text.overflowMode = TextOverflowModes.Ellipsis;
                text.rectTransform.Fill(14, 0, 8, 0);
                if (selected) {
                    text.fontWeight = FontWeight.SemiBold;
                    var mark = HamWeb.Box(item.transform, "Mark", HamWeb.Accent, 2);
                    var r = mark.rectTransform;
                    r.anchorMin = r.anchorMax = r.pivot = new Vector2(0, .5f);
                    r.anchoredPosition = new Vector2(0, 0);
                    r.sizeDelta = new Vector2(3, 18);
                }
                var button = item.gameObject.AddComponent<Button>();
                button.targetGraphic = item;
                var colors = button.colors;
                colors.normalColor = selected ? Color.white : new Color(1, 1, 1, 0);
                colors.highlightedColor = Color.white;
                colors.pressedColor = Color.white;
                colors.selectedColor = colors.normalColor;
                button.colors = colors;
                button.onClick.AddListener(() => HamLog.Guard("open page", () => Go(id)));
            }
        }

        // ---- test entry ----

        // The steps of the QA harness for the window, which a mod's test entry forwards to with its
        // own book: hooks, open, close, state, fonts, books, book, menu, seen, doors, lang, lang-menu,
        // scroll, clips, fold, copy, link, hover, dump.
        internal static string Automate(HamGuideBook book, string step) {
            var p = step.Split('|');
            try {
                var window = Instance;
                switch (p[0]) {
                    case "hooks": return HamHooks.Failures.Count == 0 ? "no failed hooks" : "ERROR failed hooks: " + string.Join(", ", HamHooks.Failures);
                    case "open":
                        Show(book, p.Length > 1 ? p[1] : null);
                        return Instance ? "opened " + Instance.Opened : "ERROR the window did not open";
                    case "close":
                        if (!window) return "no window";
                        Hide();
                        return "closed";
                    case "state": return State();
                    case "fonts":
                        HamWebFonts.Ensure();
                        return "fonts" + HamWebFonts.Report + " | " + HamWebFonts.IconReport(HamWebView.IconChars);
                    // The guides the window found, and the page of a guide by package id.
                    case "books":
                        if (!window) return "ERROR no window";
                        return "books " + string.Join(", ", window.Books.Select(b => b.Id + "=" + b.Name + (b == window.Book ? "*" : "")));
                    case "book": {
                        if (!window) return "ERROR no window";
                        var to = p.Length > 1 ? window.Find(p[1]) : null;
                        if (to == null) return "ERROR no guide " + (p.Length > 1 ? p[1] : "") + " among " + string.Join(", ", window.Books.Select(b => b.Id));
                        window.Go(to, p.Length > 2 ? p[2] : null);
                        return "opened " + window.Opened;
                    }
                    case "menu":
                        if (!window) return "ERROR no window";
                        if (p.Length > 1 && p[1] == "off") { window.CloseMenu(); return "menu closed"; }
                        window.OpenMenu();
                        return window.MenuOpen ? "menu open with " + window.Books.Count + " guides" : "ERROR no menu with " + window.Books.Count + " guide";
                    // The guides the player has seen (HamGuideSeen); seen|clear forgets them, as for
                    // a player who never opened the window.
                    case "seen":
                        if (p.Length > 1 && p[1] == "clear") HamGuideSeen.Clear();
                        return "seen [" + HamGuideSeen.List + "]" + (window ? " pulse=" + (window.pulse ? "on" : "off") : "");
                    // The entry under Ham in the Esc menu: one per menu, and the entries around it.
                    case "doors": {
                        var doors = Resources.FindObjectsOfTypeAll<UIContextMenuItem>().Where(i => i && i.gameObject.scene.IsValid() && i.name == DoorName).ToList();
                        if (doors.Count == 0) return "ERROR no guide entry";
                        var lists = doors.GroupBy(d => d.transform.parent).ToList();
                        var order = new List<string>();
                        foreach (Transform child in lists[0].Key) {
                            if (!child.GetComponent<UIContextMenuItem>()) continue;
                            var label = child.GetComponentInChildren<Text>(true);
                            order.Add((child.name == DoorName ? "*" : "") + (label ? label.text : child.name));
                        }
                        string text = lists.Count + " menus, entries " + string.Join(" | ", order);
                        return lists.Any(l => l.Count() > 1) ? "ERROR more than one guide entry in a menu: " + text : "one guide entry per menu: " + text;
                    }
                    // The language of the guide: lang reports it, lang|<code> picks one as the
                    // language menu does, and lang|game follows the game again.
                    case "lang": {
                        if (p.Length > 1) {
                            string code = p[1].Equals("game", StringComparison.OrdinalIgnoreCase) ? null : p[1];
                            if (window) window.SetLanguage(code); else HamGuideLanguage.Chosen = code;
                        }
                        string report = "language " + HamGuideLanguage.Current + " (" + HamGuideLanguage.Name(HamGuideLanguage.Current) + ") chosen=" + (HamGuideLanguage.Chosen ?? "game") + " game=" + HamGuideLanguage.Game;
                        return window ? report + " guide has " + string.Join(",", window.Book.Pages.Languages()) + " | " + window.Opened : report;
                    }
                    case "lang-menu":
                        if (!window) return "ERROR no window";
                        if (p.Length > 1 && p[1] == "off") { window.CloseMenu(); return "menu closed"; }
                        window.OpenLanguageMenu();
                        return window.menuKind == "language" ? "language menu open with " + (window.Book.Pages.Languages().Count + 1) + " entries" : "ERROR no language menu";
                    case "scroll": return ScrollStep(p.Length > 1 ? float.Parse(p[1]) : 0);
                    // The clips of the page: ready, size, frame and playing, or the error of each.
                    case "clips": {
                        if (!window || window.View == null) return "ERROR no window";
                        if (window.View.Clips.Count == 0) return "no clips";
                        var parts = window.View.Clips.Select(c => System.IO.Path.GetFileName(c.File) + (c.Error != null ? " ERROR " + c.Error : c.Ready ? " " + c.Width + "x" + c.Height + " frame=" + c.Frame + (c.Playing ? " playing" : " stopped") : " preparing"));
                        string text = string.Join(", ", parts);
                        return window.View.Clips.Any(c => c.Error != null) ? "ERROR " + text : "clips " + text;
                    }
                    case "fold": {
                        int n = p.Length > 1 ? int.Parse(p[1]) : 0;
                        if (!window || window.View == null || n >= window.View.Folds.Count) return "ERROR no foldable callout " + n;
                        window.View.Folds[n]();
                        return "toggled callout " + n;
                    }
                    case "copy": {
                        int n = p.Length > 1 ? int.Parse(p[1]) : 0;
                        if (!window || window.View == null || n >= window.View.Copies.Count) return "ERROR no code block " + n;
                        window.View.CopyButtons[n].SetActive(true);
                        window.View.Copies[n]();
                        string copied = GUIUtility.systemCopyBuffer ?? "";
                        return "copied " + copied.Length + " characters: " + (copied.Length > 40 ? copied.Substring(0, 40) : copied).Replace("\n", "\\n");
                    }
                    // Follows the n-th link of the page, or the link with that address, when it leads
                    // inside the guides.
                    case "link": {
                        if (!window || window.View == null) return "ERROR no window";
                        string which = p.Length > 1 ? string.Join("|", p.Skip(1)) : "0";
                        int n = int.TryParse(which, out int index) ? index : window.View.Links.IndexOf(which);
                        if (n < 0 || n >= window.View.Links.Count) return "ERROR no link " + which + " among " + window.View.Links.Count;
                        string url = window.View.Links[n];
                        if (url.Contains("://")) return "external link " + url + " not opened";
                        window.Open(url);
                        return "followed " + url + " to " + window.Book.Id + "/" + window.Page;
                    }
                    // Shows the tip of the n-th picture or link that has one, as the pointer would.
                    case "hover": {
                        if (!window || window.View == null) return "ERROR no window";
                        if (p.Length < 2 || p[1] == "off") { HamHoverCard.HideAll(); return "tip hidden"; }
                        int n = int.Parse(p[1]);
                        if (n >= window.View.Tips.Count) return "ERROR no tip " + n + " of " + window.View.Tips.Count;
                        var spot = window.View.Tips[n];
                        window.ScrollTo(spot.Target);
                        Canvas.ForceUpdateCanvases();
                        HamHoverCard.ShowAt(spot.Tip, "test", spot.World());
                        string shown = HamHoverCard.Current ? HamHoverCard.Current.Shown : null;
                        return shown == null ? "ERROR tip " + n + " shows nothing" : "tip " + n + " " + shown.Replace("\n", " ");
                    }
                    case "dump": {
                        if (!window) return "ERROR no window";
                        string root = Environment.GetEnvironmentVariable("ELIN_LAB_UISHOTS") ?? Path.GetTempPath();
                        string path = Path.Combine(root, (p.Length > 1 ? p[1] : "dump") + ".txt");
                        var text = new StringBuilder();
                        Dump(window.Content, 0, text, p.Length > 2 ? int.Parse(p[2]) : 12);
                        File.WriteAllText(path, text.ToString());
                        return "dumped to " + path;
                    }
                    default: return "ERROR unknown step " + step;
                }
            } catch (Exception e) {
                return "ERROR " + e;
            }
        }

        static string State() {
            var window = Instance;
            if (!window) return "window=closed";
            var view = window.View;
            string file = window.Book.Pages.PathOf(window.Page);
            return "window=open book=" + window.Book.Id + " page=" + window.Page + " lang=" + HamGuideLanguage.Current + " file=" + (file != null ? Path.GetFileName(file) : "-") + (window.Error != null ? " error=" + window.Error : "")
                + " books=" + window.Books.Count + " pulse=" + (window.pulse ? "on" : "off") + " height=" + window.Content.rect.height.ToString("0")
                + (view != null ? " links=" + view.Links.Count + " folds=" + view.Folds.Count + " code=" + view.Copies.Count + " anchors=" + view.Anchors.Count + " missing-pictures=" + view.Missing + " tips=" + view.Tips.Count + " clips=" + view.Clips.Count : "");
        }

        // Scrolls the page to its n-th screen (0 is the top) and reports how many screens it has.
        static string ScrollStep(float n) {
            var window = Instance;
            if (!window) return "ERROR no window";
            var scroll = window.Scroll;
            Canvas.ForceUpdateCanvases();
            float content = scroll.content.rect.height, view = scroll.viewport.rect.height;
            float range = Mathf.Max(1, content - view);
            float screens = Mathf.Ceil(content / Mathf.Max(1, view));
            scroll.verticalNormalizedPosition = Mathf.Clamp01(1 - n * view * 0.9f / range);
            return "screen " + n + " of " + screens + " (content " + content.ToString("0") + ", view " + view.ToString("0") + ")";
        }

        static void Dump(Transform t, int depth, StringBuilder text, int maxDepth) {
            if (depth > maxDepth) return;
            var rect = t as RectTransform;
            text.Append(' ', depth * 2).Append(t.name).Append(t.gameObject.activeSelf ? "" : " (off)");
            if (rect != null) text.Append("  size=").Append(rect.rect.width.ToString("0")).Append('x').Append(rect.rect.height.ToString("0"));
            foreach (var c in t.GetComponents<Component>()) {
                if (c is Transform) continue;
                text.Append("  ").Append(c.GetType().Name);
                if (c is TMP_Text x) text.Append("[font=").Append(x.font != null ? x.font.name : "-").Append(" size=").Append(x.fontSize).Append(" \"").Append(x.text.Length > 40 ? x.text.Substring(0, 40) : x.text).Append("\"]");
                if (c is LayoutElement e) text.Append("[pw=").Append(e.preferredWidth).Append(" ph=").Append(e.preferredHeight).Append(" fw=").Append(e.flexibleWidth).Append(']');
            }
            text.Append('\n');
            foreach (Transform child in t) Dump(child, depth + 1, text, maxDepth);
        }
    }
}
