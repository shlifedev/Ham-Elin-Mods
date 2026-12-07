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
        RectTransform window, nav, menu, langButton;
        TextMeshProUGUI crumb, switchLabel, brand, langLabel;
        string menuKind;
        float pageWidth, columnWidth;
        bool hangul;

        // ---- open and close ----

        // Opens the window on a page of the mod's own book. Without a page it opens on the home when
        // there is more than one guide, and else on the page shown last.
        internal static void Show(HamGuideBook book, string page) {
            if (book == null) return;
            if (Instance) {
                if (page == null && Instance.Books.Count > 1) Instance.GoHome();
                else Instance.Go(page != null ? home : Instance.Book, page);
                return;
            }
            if (!CanOpen()) return;
            home = book;
            openHome = string.IsNullOrEmpty(page);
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
                if (openHome && Books.Count > 1) GoHome();
                else Go(Book, lastPage);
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
            if (Books.Count > 1) Switch(window, 12, 12, SideWidth - 24);
            else {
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
            var edge = HamWeb.Box(parent, "Books", HamWeb.Border, 6);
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

        // The menu of guides under the button: the home first, then one row per mod, a check at the
        // one shown, and a badge at each guide the player had not seen yet, which from now on counts
        // as seen.
        internal void OpenMenu() {
            if (Books.Count < 2) { CloseMenu(); return; }
            string fresh = home.Label?.Invoke("new") ?? "New";
            var rows = new List<MenuRow> { new MenuRow { Text = HamMdInline.Literal(HomeTitle), Selected = AtHome, Press = () => { if (!AtHome) GoHome(); } } };
            rows.AddRange(Books.Select(book => new MenuRow {
                Text = HamMdInline.Literal(book.Name),
                Selected = !AtHome && book == Book,
                Rule = book == Books[0],
                Badge = !HamGuideSeen.Has(book.Id) ? fresh : null,
                Press = () => { if (AtHome || book != Book) Go(book, null); },
            }));
            Popup("books", 12, 52, SideWidth - 24, rows);
            HamGuideSeen.Add(Books.Select(b => b.Id));
        }

        // The language menu under its button: the game's language first, then every language this
        // guide has pages in, or on the home any guide has, each by its own name. A pick applies to
        // the guides of every mod.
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
            var codes = Languages();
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

        // The languages of the guide shown, or of every guide on the home: English first.
        List<string> Languages() {
            if (!AtHome) return Book.Pages.Languages();
            var all = Books.SelectMany(b => b.Pages.Languages()).Distinct().Where(c => c != HamGuideLanguage.Base).OrderBy(c => c, StringComparer.Ordinal).ToList();
            all.Insert(0, HamGuideLanguage.Base);
            return all;
        }

        // Shows the guide in a language, or in the game's language for null, on the same page.
        internal void SetLanguage(string code) {
            HamGuideLanguage.Chosen = code;
            if (AtHome) GoHome(); else Go(Book, Page);
        }

        // ---- home ----

        // Whether the home is shown: the first screen when the window holds more than one guide, so
        // the player sees every guide before picking one. The user asked for it, since the one entry
        // in the Esc menu does not say which guide it opens. With one guide the window opens on it.
        internal bool AtHome;
        internal int CardCount;
        static bool openHome;

        // The name of the home, in the sidebar's menu and the first crumb.
        string HomeTitle => home.Label?.Invoke("home") ?? "Ham Guide";

        // A card per guide, two to a row, as GitHub lists repositories: the mod's picture, the
        // guide's name, the first paragraph of its first page and the titles of its pages, each a
        // link. The guides the player has not seen carry a badge, and from now on count as seen.
        internal void GoHome() {
            AtHome = true;
            Page = null;
            Error = null;
            CloseMenu();
            HamHoverCard.HideAll();
            HamWebFonts.Prefer(HamGuideLanguage.Current);
            string title = HomeTitle;
            if (switchLabel) switchLabel.text = HamMdInline.Literal(title);
            if (brand) brand.text = HamMdInline.Literal(title);
            ShowLanguage();
            FillHomeNav();
            foreach (Transform child in Content) Destroy(child.gameObject);
            Content.DetachChildren();
            Crumb(null);
            HamMdInline.Broken = null;
            View = new HamWebView(home.Folder, Open, home.Label);
            View.Draw(Content, new List<HamMdBlock> { new HamMdBlock { Kind = HamMdBlockKind.Heading, Level = 1, Text = HamMdInline.Literal(title) } }, columnWidth);
            Cards(Content);
            HamGuideSeen.Add(Books.Select(b => b.Id));
            LayoutRebuilder.ForceRebuildLayoutImmediate(Content);
            Scroll.verticalNormalizedPosition = 1;
        }

        void FillHomeNav() {
            foreach (Transform child in nav) Destroy(child.gameObject);
            nav.DetachChildren();
            foreach (var book in Books) {
                var to = book;
                NavItem(HamMdInline.Literal(book.Name), false, () => Go(to, null));
            }
        }

        void Cards(Transform into) {
            const float gap = 16;
            float w = Mathf.Floor((columnWidth - gap) / 2);
            string fresh = home.Label?.Invoke("new") ?? "New";
            HorizontalLayoutGroup row = null;
            CardCount = 0;
            PictureCount = 0;
            foreach (var book in Books) {
                if (CardCount % 2 == 0) {
                    // The heading's rule ends the block with no margin of its own, as the last block
                    // of a page does, so the first row keeps GitHub's 16 px from it too.
                    HamWeb.Space(into, gap);
                    row = HamWeb.Row(into, "Cards", null, gap);
                    row.childForceExpandHeight = true;
                }
                Card(row.transform, book, w, HamGuideSeen.Has(book.Id) ? null : fresh);
                CardCount++;
            }
        }

        // A card: the guide's picture with its name and summary beside it, and the titles of its
        // pages under both. The user asked for the picture, which tells the guides apart at a glance.
        void Card(Transform row, HamGuideBook book, float w, string badge) {
            var edge = HamWeb.Column(row, "Card", new RectOffset(1, 1, 1, 1));
            edge.childForceExpandHeight = true;
            var border = HamWeb.Paint(edge.gameObject);
            border.color = HamWeb.Border;
            HamWeb.Round(border, 6);
            HamWeb.Size(edge, width: w, flexWidth: 0);
            var body = HamWeb.Column(edge.transform, "Face", new RectOffset(16, 16, 16, 16), 12);
            var face = HamWeb.Paint(body.gameObject);
            face.color = HamWeb.Page;
            HamWeb.Round(face, 5);
            face.raycastTarget = true;
            var button = body.gameObject.AddComponent<Button>();
            button.targetGraphic = face;
            var colors = button.colors;
            colors.normalColor = Color.white;
            colors.highlightedColor = HamWeb.Subtle;
            colors.pressedColor = HamWeb.Hex("eff2f5");
            colors.selectedColor = Color.white;
            colors.colorMultiplier = 1;
            button.colors = colors;
            var to = book;
            button.onClick.AddListener(() => HamLog.Guard("open guide", () => Go(to, null)));

            var top = HamWeb.Row(body.transform, "Top", null, 16);
            top.childForceExpandHeight = false;
            top.childAlignment = TextAnchor.UpperLeft;
            Picture(top.transform, book);
            var about = HamWeb.Column(top.transform, "About", null, 6);
            HamWeb.Size(about, flexWidth: 1);

            // The name, a link in GitHub's blue, and the badge after it. A long name wraps, since
            // the picture leaves the name little room.
            var head = HamWeb.Row(about.transform, "Head", null, 8);
            head.childForceExpandHeight = false;
            head.childAlignment = TextAnchor.UpperLeft;
            var name = HamWeb.Text(head.transform, HamMdInline.Literal(book.Name), 16, HamWeb.Accent, 1.3f);
            name.fontWeight = FontWeight.SemiBold;
            HamWeb.Size(name, flexWidth: 1);
            if (badge != null) {
                var pill = Badge(head.transform, badge, out float pw);
                HamWeb.Size(pill, width: pw, height: 20, flexWidth: 0);
            }

            string summary = Summary(book);
            if (summary != null) HamWeb.Text(about.transform, summary, 14, HamWeb.Muted, 1.5f);

            // The pages, each a link to itself, between thin dots.
            var links = new List<HamMdLink>();
            var parts = new List<string>();
            foreach (var entry in book.Pages.List()) {
                if (entry.Group) continue;
                links.Add(new HamMdLink { Text = entry.Title, Url = "mod:" + book.Id + "/" + entry.Id });
                parts.Add("<link=\"" + (links.Count - 1) + "\"><color=" + HamWeb.LinkColor + ">" + HamMdInline.Literal(entry.Title) + "</color></link>");
            }
            if (parts.Count > 0) {
                var pages = HamWeb.Text(body.transform, string.Join("<color=#818b98><space=0.5em>·<space=0.5em></color>", parts), 13, HamWeb.Fg, 1.6f);
                pages.raycastTarget = true;
                pages.gameObject.AddComponent<HamLinkClick>().Init(pages, links, Open);
            }
        }

        // The side of the picture of a card.
        const float Thumb = 112;
        // The cards that show a picture, for the test entry.
        internal int PictureCount;

        // The mod's Workshop thumbnail in a rounded frame, or the initials of the guide on gray when
        // its package has no preview.jpg. It takes no clicks, so a click on it opens the guide.
        void Picture(Transform into, HamGuideBook book) {
            var frame = HamWeb.Box(into, "Picture", HamWeb.Border, 6);
            HamWeb.Size(frame, Thumb, Thumb, 0);
            var clip = HamWeb.Box(frame.transform, "Clip", HamWeb.Subtle, 5);
            clip.rectTransform.Fill(1, 1, 1, 1);
            clip.gameObject.AddComponent<Mask>().showMaskGraphic = true;
            Sprite sprite = null;
            string file = book.Preview;
            if (file != null) {
                try { sprite = HamPictures.Load(Path.GetFileName(file), Path.GetDirectoryName(file), true); }
                catch (Exception e) { HamLog.Warn("Guide picture of " + book.Id + ": " + e.Message); }
            }
            if (sprite != null) {
                PictureCount++;
                var image = HamWeb.Paint(HamWeb.Node("Preview", clip.transform).gameObject);
                image.sprite = sprite;
                image.preserveAspect = true;
                image.raycastTarget = false;
                image.rectTransform.Fill();
                return;
            }
            var letters = HamWeb.Text(clip.transform, Initials(book.Name), 32, HamWeb.Muted, 1f);
            letters.fontWeight = FontWeight.SemiBold;
            letters.enableWordWrapping = false;
            letters.alignment = TextAlignmentOptions.Center;
            letters.rectTransform.Fill();
        }

        // The first letters of the first two words of a name: "HG" for Ham Guide.
        static string Initials(string name) {
            var words = (name ?? "").Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries).Where(w => char.IsLetterOrDigit(w[0]));
            string letters = string.Concat(words.Take(2).Select(w => char.ToUpperInvariant(w[0])));
            return letters.Length > 0 ? letters : "?";
        }

        // The first paragraph of a guide's first page, in the shown language: what the guide is about,
        // in the guide's own words. A long one is cut at a word.
        static string Summary(HamGuideBook book) {
            try {
                string path = book.Pages.PathOf(book.Pages.First());
                if (path == null) return null;
                var first = HamMdParser.Parse(File.ReadAllText(path)).FirstOrDefault(b => b.Kind == HamMdBlockKind.Paragraph);
                if (first == null) return null;
                string rich = HamMdInline.Render(first.Text, new List<HamMdLink>(), null);
                string plain = HamMdInline.Plain(rich).Trim();
                if (plain.Length <= 160) return rich;
                int cut = plain.LastIndexOf(' ', 150);
                return HamMdInline.Literal(plain.Substring(0, cut > 80 ? cut : 150).TrimEnd()) + "…";
            } catch (Exception e) {
                HamLog.Warn("Guide summary of " + book.Id + ": " + e.Message);
                return null;
            }
        }

        // The breadcrumb: the home as a link when there is one, then the guide, its group and the
        // page. For the home itself, page is null.
        void Crumb(string rest) {
            var links = new List<HamMdLink>();
            string text;
            if (Books.Count > 1) {
                links.Add(new HamMdLink { Text = HomeTitle, Url = "home:" });
                text = rest == null ? "<color=#1f2328>" + HamMdInline.Literal(HomeTitle) + "</color>"
                    : "<link=\"0\"><color=" + HamWeb.LinkColor + ">" + HamMdInline.Literal(HomeTitle) + "</color></link>" + Separator + rest;
            } else {
                text = rest ?? "";
            }
            crumb.text = text;
            crumb.raycastTarget = links.Count > 0 && rest != null;
            var click = crumb.GetComponent<HamLinkClick>() ?? crumb.gameObject.AddComponent<HamLinkClick>();
            click.Init(crumb, links, Open);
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
                if (r.Badge != null) {
                    var pill = Badge(item.transform, r.Badge, out float pw).rectTransform;
                    pill.anchorMin = pill.anchorMax = pill.pivot = new Vector2(1, .5f);
                    pill.anchoredPosition = new Vector2(-8, 0);
                    pill.sizeDelta = new Vector2(pw, 20);
                    end += pw + 6;
                }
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

        // GitHub's blue label with a thin edge, for a menu row or a card; w is its width.
        static Image Badge(Transform row, string word, out float w) {
            var edge = HamWeb.Box(row, "Badge", HamWeb.Accent, 10);
            var face = HamWeb.Box(edge.transform, "Face", HamWeb.Page, 9);
            face.rectTransform.Fill(1, 1, 1, 1);
            var label = HamWeb.Text(face.transform, HamMdInline.Literal(word), 12, HamWeb.Accent, 1f);
            label.fontWeight = FontWeight.SemiBold;
            label.alignment = TextAlignmentOptions.Center;
            label.enableWordWrapping = false;
            label.rectTransform.Fill();
            w = Mathf.Ceil(label.GetPreferredValues(label.text).x) + 16;
            return edge;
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
            AtHome = false;
            var pages = Book.Pages;
            page = Normalize(page);
            if (string.IsNullOrEmpty(page) || pages.PathOf(page) == null) page = pages.First();
            Page = lastPage = page;
            lastBook = Book.Id;
            Error = null;
            HamGuideSeen.Add(new[] { Book.Id });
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
            Crumb(HamMdInline.Literal(Book.Name) + Separator + (group != null ? HamMdInline.Literal(group) + Separator : "")
                + "<color=#1f2328>" + HamMdInline.Literal(title) + "</color>");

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
        internal string Opened => AtHome ? "home (" + HamGuideLanguage.Current + ") with " + CardCount + " guides" : Book.Id + "/" + Page + " (" + HamGuideLanguage.Current + ") from " + (Book.Pages.PathOf(Page) ?? Book.Pages.Dir);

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
            if (url == "home:") { if (Books.Count > 1) GoHome(); return; }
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
                string id = entry.Id;
                NavItem(HamMdInline.Literal(entry.Title), entry.Id == Page, () => Go(id));
            }
        }

        // A row of the sidebar: a page of the guide, or a guide on the home.
        void NavItem(string rich, bool selected, Action press) {
            var item = HamWeb.Box(nav, "Item", selected ? HamWeb.Selected : HamWeb.Hover, 6);
            item.raycastTarget = true;
            HamWeb.Size(item, height: 32);
            var text = HamWeb.Text(item.transform, rich, 14, HamWeb.Fg, 1.2f);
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
            button.onClick.AddListener(() => HamLog.Guard("open page", press));
        }

        // ---- test entry ----

        // The steps of the QA harness for the window, which a mod's test entry forwards to with its
        // own book: hooks, open, close, state, expect, fonts, books, book, home, menu, seen, doors, lang, lang-menu,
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
                    // expect|<text>: an error unless the state holds the text.
                    case "expect": {
                        string state = State(), want = string.Join("|", p.Skip(1));
                        return state.Contains(want) ? "ok " + state : "ERROR expected " + want + " in: " + state;
                    }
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
                        return "seen [" + HamGuideSeen.List + "]";
                    // The home with a card per guide, which the entry opens when there are several guides.
                    case "home":
                        if (!window) return "ERROR no window";
                        if (window.Books.Count < 2) return "ERROR no home with one guide";
                        window.GoHome();
                        return "opened " + window.Opened;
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
            if (window.AtHome) return "window=open home cards=" + window.CardCount + " pictures=" + window.PictureCount + " lang=" + HamGuideLanguage.Current + " books=" + window.Books.Count + " seen=[" + HamGuideSeen.List + "] crumb=" + HamMdInline.Plain(window.crumb.text) + " height=" + window.Content.rect.height.ToString("0");
            var view = window.View;
            string file = window.Book.Pages.PathOf(window.Page);
            return "window=open book=" + window.Book.Id + " page=" + window.Page + " lang=" + HamGuideLanguage.Current + " file=" + (file != null ? Path.GetFileName(file) : "-") + (window.Error != null ? " error=" + window.Error : "")
                + " books=" + window.Books.Count + " crumb=" + HamMdInline.Plain(window.crumb.text).Replace("\u00a0", " ") + " height=" + window.Content.rect.height.ToString("0")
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
