using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace HamShared {
    // uGUI builders for the settings window, which has the look of the guide window in
    // shared/HamMarkdown: GitHub's light theme, with a white rounded window, a gray sidebar, thin
    // borders and the system fonts of a browser on Windows. The two units do not know each other,
    // because a mod can list this one without the guide, so the colors, the sizes and the few
    // drawing techniques are written out here again. Keep them equal to HamWeb when either changes.
    //
    // Nothing is borrowed from a prefab of the game any more except the sounds a window of the
    // game opens and closes with (OptionSource). Text is uGUI Text in a font Unity makes from the
    // installed system fonts, so this unit needs no Harmony patch and shares nothing with the
    // copies of other mods; where those fonts are missing, the game's own font stands in.
    internal static class HamOptionsUi {
        internal static readonly Color Page = Hex("ffffff"), Fg = Hex("1f2328"), Muted = Hex("59636e"), Faint = Hex("818b98"), Accent = Hex("0969da"),
            Border = Hex("d1d9e0"), BorderMuted = Hex("d1d9e0b3"), Subtle = Hex("f6f8fa"), Hover = Hex("818b981a"), Selected = Hex("818b9829"),
            Thumb = Hex("818b9880"), Pressed = Hex("eff2f5"), Sunk = Hex("e6eaef");
        // The code points of the Segoe icon font the guide draws the same signs with.
        internal const char IconCheck = (char)0xE73E, IconRight = (char)0xE76C, IconDown = (char)0xE70D, IconClose = (char)0xE711;

        // Every object this copy names for Unity starts with this, as the guide's do with "HamMd.".
        const string Prefix = "HamOptions." + HamBuild.ResourcePrefix + ".";

        // The side of one pixel of the screen in the units of the game's canvas, which the player's
        // UI scale stretches: 1 at 100 %, less above it. A line of the window is one pixel thick
        // (two from a scale of 1.5), and the heights of its rows are whole pixels, so no line lands
        // between two pixels, where it would show blurred or doubled.
        internal static float Pixel = 1, Hair = 1;

        internal static void Grid(float scale) {
            if (scale <= 0) scale = 1;
            Pixel = 1 / scale;
            Hair = Mathf.Max(1, Mathf.Round(scale)) / scale;
        }

        // The nearest length that is a whole number of pixels, and the next one up.
        internal static float Snap(float units) { return Mathf.Round(units / Pixel) * Pixel; }
        internal static float SnapUp(float units) { return Mathf.Ceil(units / Pixel - .01f) * Pixel; }

        static bool loaded;
        static LayerConfig config;
        static Font font, face, strong, icons;
        static string faceName = "game", strongName = "game", iconName = "none", faceLanguage;

        internal static Color Hex(string hex) { ColorUtility.TryParseHtmlString("#" + hex, out var color); return color; }

        internal static void Load() {
            if (!loaded) {
                loaded = true;
                HamLog.Guard("settings sounds", () => {
                    foreach (string dir in Layer.searchPath) {
                        config = Resources.Load<LayerConfig>("UI/" + dir + "/LayerConfig");
                        if (!config) config = Resources.Load<LayerConfig>("UI/" + dir + "/LayerConfig/LayerConfig");
                        if (config) break;
                    }
                });
            }
            HamLog.Guard("settings fonts", Faces);
        }

        // What the window takes from the game and the system, for the test entry and the log.
        internal static string Report() {
            return "sounds=" + (OptionSource != null) + " face=[" + faceName + "] strong=[" + strongName + "] icons=[" + iconName + "] shader="
                + (Flat ? Flat.shader.name : "default");
        }

        // The sounds of the game's own settings window, for a window that opens as a layer.
        internal static Layer.Option OptionSource { get { return config ? config.option : null; } }

        // The game's interface font. The window draws with it only where the system fonts are missing.
        internal static Font Font {
            get {
                try {
                    var source = SkinManager.Instance ? SkinManager.Instance.fontSet?.ui?.source : null;
                    if (source != null && source.font) return source.font;
                } catch (Exception) { }
                if (!font && config) {
                    var frame = config.GetComponentInChildren<Window>(true);
                    if (frame && frame.textCaption) font = frame.textCaption.font;
                }
                if (!font) font = Resources.GetBuiltinResource<Font>("Arial.ttf");
                return font;
            }
        }

        // ---- fonts ----

        // The faces of the guide window: Segoe UI with the CJK face of the game's language first
        // among the fallbacks, so Han characters take the shapes of that language, and the bold
        // faces of the same fonts for headings. Unity lists the regular, bold and italic face of
        // an installed family and no other weight, and a Font made from a font file draws nothing
        // in uGUI Text (tried with seguisb.ttf), so Latin headings are bold where the guide, which
        // loads the file into TextMeshPro through a Harmony patch, has Segoe UI Semibold. The CJK
        // fonts have no semibold, so those headings are the same in both windows.
        // The faces are made again when the game's language changes.
        static void Faces() {
            string language = HamText.Code(Lang.langCode);
            if (language == faceLanguage) return;
            faceLanguage = language;
            if (face) UnityEngine.Object.Destroy(face);
            if (strong) UnityEngine.Object.Destroy(strong);
            face = strong = null;
            faceName = strongName = "game";
            var installed = new HashSet<string>(Font.GetOSInstalledFontNames() ?? new string[0], StringComparer.OrdinalIgnoreCase);
            if (!icons) {
                string icon = First(installed, "Segoe Fluent Icons", "Segoe MDL2 Assets");
                if (icon != null) {
                    icons = Font.CreateDynamicFontFromOSFont(icon, 16);
                    icons.name = Prefix + "icons";
                    iconName = icon;
                }
            }
            if (!installed.Contains("Segoe UI")) return;
            var cjk = new List<KeyValuePair<string, string[]>> {
                new KeyValuePair<string, string[]>("KR", new[] { "Malgun Gothic", "Malgun Gothic Bold" }),
                new KeyValuePair<string, string[]>("JP", new[] { First(installed, "Yu Gothic", "Yu Gothic Regular", "Yu Gothic UI", "Meiryo", "MS Gothic"), First(installed, "Yu Gothic Bold", "Yu Gothic UI Bold", "Meiryo Bold") }),
                new KeyValuePair<string, string[]>("CN", new[] { First(installed, "Microsoft YaHei", "Microsoft YaHei UI", "SimSun"), First(installed, "Microsoft YaHei Bold", "Microsoft YaHei UI Bold") }),
                new KeyValuePair<string, string[]>("ZHTW", new[] { First(installed, "Microsoft JhengHei", "Microsoft JhengHei UI", "MingLiU"), First(installed, "Microsoft JhengHei Bold", "Microsoft JhengHei UI Bold") }),
            };
            cjk.Sort((a, b) => (a.Key == language ? 0 : 1).CompareTo(b.Key == language ? 0 : 1));
            var plain = new List<string> { "Segoe UI" };
            var heavy = new List<string> { First(installed, "Segoe UI Bold") ?? "Segoe UI" };
            foreach (var pair in cjk) {
                string regular = pair.Value[0], bold = pair.Value[1];
                if (regular != null && installed.Contains(regular)) plain.Add(regular);
                if (bold != null && installed.Contains(bold)) heavy.Add(bold);
                else if (regular != null && installed.Contains(regular)) heavy.Add(regular);
            }
            if (installed.Contains("Segoe UI Symbol")) { plain.Add("Segoe UI Symbol"); heavy.Add("Segoe UI Symbol"); }
            face = Font.CreateDynamicFontFromOSFont(plain.ToArray(), 16);
            face.name = Prefix + "face";
            strong = Font.CreateDynamicFontFromOSFont(heavy.ToArray(), 16);
            strong.name = Prefix + "strong";
            faceName = string.Join(", ", plain);
            strongName = string.Join(", ", heavy);
            HamLog.Note("Settings window: " + Report());
        }

        static string First(HashSet<string> installed, params string[] names) {
            foreach (string name in names) if (installed.Contains(name)) return name;
            return null;
        }

        // ---- sprites and the material ----

        static Sprite round, shadow, disc;

        // A white rounded rectangle, drawn larger than it shows and sliced, so corners stay smooth.
        static Sprite RoundSprite { get { return round ? round : (round = MakeRound(32, 12, true)); } }
        // A soft dark edge for the shadow under the window.
        internal static Sprite ShadowSprite { get { return shadow ? shadow : (shadow = MakeShadow(96, 30, 12)); } }
        // A white circle, for the knob of a slider and the mark of a choice.
        static Sprite DiscSprite { get { return disc ? disc : (disc = MakeRound(64, 32, false)); } }

        static Sprite MakeRound(int size, float radius, bool sliced) {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, !sliced) { wrapMode = TextureWrapMode.Clamp, filterMode = sliced ? FilterMode.Bilinear : FilterMode.Trilinear, name = Prefix + "round" };
            var px = new Color32[size * size];
            float half = size / 2f;
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++) {
                    float dx = Mathf.Max(Mathf.Abs(x + .5f - half) - (half - radius), 0), dy = Mathf.Max(Mathf.Abs(y + .5f - half) - (half - radius), 0);
                    float d = Mathf.Sqrt(dx * dx + dy * dy) - radius;
                    px[y * size + x] = new Color32(255, 255, 255, (byte)(Mathf.Clamp01(.5f - d) * 255));
                }
            tex.SetPixels32(px);
            tex.Apply(!sliced, true);
            float b = sliced ? radius + 2 : 0;
            return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(.5f, .5f), 100, 0, SpriteMeshType.FullRect, new Vector4(b, b, b, b));
        }

        static Sprite MakeShadow(int size, float blur, float radius) {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear, name = Prefix + "shadow" };
            var px = new Color32[size * size];
            float half = size / 2f, inner = half - blur;
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++) {
                    float dx = Mathf.Max(Mathf.Abs(x + .5f - half) - (inner - radius), 0), dy = Mathf.Max(Mathf.Abs(y + .5f - half) - (inner - radius), 0);
                    float d = Mathf.Sqrt(dx * dx + dy * dy) - radius;
                    float a = d <= 0 ? 1 : Mathf.Exp(-d * d / (2 * (blur / 2.6f) * (blur / 2.6f)));
                    px[y * size + x] = new Color32(0, 0, 0, (byte)(a * 255));
                }
            tex.SetPixels32(px);
            tex.Apply(false, true);
            float b = blur + radius;
            return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(.5f, .5f), 100, 0, SpriteMeshType.FullRect, new Vector4(b, b, b, b));
        }

        // The game's UI shader brightens every image and text by the player's UI brightness and
        // contrast. The window keeps its colors, as the guide does, by drawing with TextMeshPro's
        // sprite shader, which is the plain UI shader. Without it the game's shader stands in.
        static Material flat;
        static bool flatTried;

        internal static Material Flat {
            get {
                if (flat || flatTried) return flat;
                flatTried = true;
                var shader = Shader.Find("TextMeshPro/Sprite");
                if (shader) flat = new Material(shader) { name = Prefix + "flat" };
                return flat;
            }
        }

        // ---- layout ----

        internal static RectTransform Node(string name, Transform parent) {
            var go = new GameObject(name, typeof(RectTransform));
            go.layer = parent.gameObject.layer;
            var rect = (RectTransform)go.transform;
            rect.SetParent(parent, false);
            return rect;
        }

        // Anchored to the top-left corner of the parent: x to the right, y downwards.
        internal static RectTransform At(this RectTransform rect, float x, float y, float width, float height) {
            rect.anchorMin = rect.anchorMax = new Vector2(0, 1);
            rect.pivot = new Vector2(0, 1);
            rect.anchoredPosition = new Vector2(x, -y);
            rect.sizeDelta = new Vector2(width, height);
            return rect;
        }

        internal static RectTransform Stretch(this RectTransform rect, float left = 0, float bottom = 0, float right = 0, float top = 0) {
            rect.anchorMin = Vector2.zero; rect.anchorMax = Vector2.one; rect.pivot = new Vector2(.5f, .5f);
            rect.offsetMin = new Vector2(left, bottom); rect.offsetMax = new Vector2(-right, -top);
            return rect;
        }

        // Across the parent at its vertical middle, with this height.
        internal static RectTransform Band(this RectTransform rect, float left, float right, float height) {
            rect.anchorMin = new Vector2(0, .5f); rect.anchorMax = new Vector2(1, .5f); rect.pivot = new Vector2(.5f, .5f);
            rect.offsetMin = new Vector2(left, -height / 2); rect.offsetMax = new Vector2(-right, height / 2);
            return rect;
        }

        // Children side by side, each as wide and as high as it asks.
        internal static HorizontalLayoutGroup Across(GameObject on, int left, int right, int top, int bottom, float spacing, TextAnchor align) {
            var group = on.AddComponent<HorizontalLayoutGroup>();
            group.padding = new RectOffset(left, right, top, bottom);
            group.spacing = spacing; group.childAlignment = align;
            group.childControlWidth = true; group.childControlHeight = true;
            group.childForceExpandWidth = false; group.childForceExpandHeight = false;
            return group;
        }

        // Children under each other over the whole width, each as high as it asks.
        internal static VerticalLayoutGroup Down(GameObject on, int left, int right, int top, int bottom, float spacing) {
            var group = on.AddComponent<VerticalLayoutGroup>();
            group.padding = new RectOffset(left, right, top, bottom);
            group.spacing = spacing;
            group.childControlWidth = true; group.childControlHeight = true;
            group.childForceExpandWidth = true; group.childForceExpandHeight = false;
            return group;
        }

        // The size a child asks of its layout group. A value below zero leaves that side alone.
        internal static LayoutElement Size(Component of, float width = -1, float height = -1, float flexWidth = -1) {
            var element = of.GetComponent<LayoutElement>();
            if (!element) element = of.gameObject.AddComponent<LayoutElement>();
            if (width >= 0) element.minWidth = element.preferredWidth = width;
            if (height >= 0) element.minHeight = element.preferredHeight = Snap(height);
            if (flexWidth >= 0) element.flexibleWidth = flexWidth;
            return element;
        }

        // A child its layout group leaves where it is put.
        internal static T Free<T>(T of) where T : Component {
            Size(of).ignoreLayout = true;
            return of;
        }

        internal static void Space(Transform parent, float height) {
            Size(Node("Space", parent), height: height);
        }

        // A line one pixel thick across a column.
        internal static Image Rule(Transform parent, Color color) {
            var rule = Box(parent, "Rule", color);
            var element = Size(rule);
            element.minHeight = element.preferredHeight = Hair;
            return rule;
        }

        internal static void Clear(Transform parent) {
            for (int i = parent.childCount - 1; i >= 0; i--) {
                // Destroy takes effect at the end of the frame; detach now so old rows leave the layout.
                var old = parent.GetChild(i);
                old.SetParent(null, false);
                UnityEngine.Object.Destroy(old.gameObject);
            }
        }

        // ---- text ----

        // Text in the face of the window. bold is the semibold face of headings and selected rows.
        internal static Text Label(Transform parent, string text, int size, Color color, bool bold = false, TextAnchor anchor = TextAnchor.MiddleLeft, bool wrap = false) {
            var label = Node("Text", parent).gameObject.AddComponent<HamOptionsLabel>();
            if (face) label.font = bold ? strong : face;
            else { label.font = Font; if (bold) label.fontStyle = FontStyle.Bold; }
            if (Flat) label.material = Flat;
            label.fontSize = size; label.color = color; label.alignment = anchor;
            label.horizontalOverflow = wrap ? HorizontalWrapMode.Wrap : HorizontalWrapMode.Overflow;
            label.verticalOverflow = VerticalWrapMode.Overflow;
            label.raycastTarget = false; label.supportRichText = false; label.text = text;
            return label;
        }

        // A sign of the icon font, or the character that stands in for it without that font.
        internal static Text Glyph(Transform parent, char icon, string fallback, int size, Color color) {
            bool found = icons && icons.HasCharacter(icon);
            var label = Label(parent, found ? icon.ToString() : fallback, size, color, false, TextAnchor.MiddleCenter);
            if (found) label.font = icons;
            return label;
        }

        // Keeps a one-line label inside its width: a smaller size first, down to min, then a cut with "..".
        // The settings window wraps its texts instead; a mod's own window may still call this.
        internal static void Fit(Text label, float width, int min) {
            if (!label || width <= 0) return;
            label.horizontalOverflow = HorizontalWrapMode.Overflow;
            while (label.fontSize > min && label.preferredWidth > width) label.fontSize--;
            string text = label.text;
            while (text.Length > 1 && label.preferredWidth > width) {
                text = text.Substring(0, text.Length - 1);
                label.text = text.TrimEnd() + "..";
            }
        }

        // ---- boxes and controls ----

        // A filled box; rounded when radius is above zero.
        internal static Image Box(Transform parent, string name, Color color, float radius = 0) {
            var image = Node(name, parent).gameObject.AddComponent<Image>();
            if (Flat) image.material = Flat;
            image.color = color; image.raycastTarget = false;
            if (radius > 0) {
                image.sprite = RoundSprite;
                image.type = Image.Type.Sliced;
                // The corner of the sprite is 12 pixels; a multiplier of 2 shows it as 6.
                image.pixelsPerUnitMultiplier = 12f / radius;
            }
            return image;
        }

        internal static Image Disc(Transform parent, string name, Color color) {
            var image = Box(parent, name, color);
            image.sprite = DiscSprite;
            return image;
        }

        // A box with a border one pixel wide: the border, and the face that lies in it.
        internal static Image Framed(Transform parent, string name, Color border, Color fill, float radius, out Image face) {
            var edge = Box(parent, name, border, radius);
            face = Box(edge.transform, "Face", fill, radius - 1);
            face.rectTransform.Stretch(Hair, Hair, Hair, Hair);
            return edge;
        }

        // Makes an object a button whose tint lies on target: a light gray under the pointer,
        // a little more while pressed. The tint starts clear, or shown for a selected row.
        internal static Button Press(GameObject on, Graphic target, Action onClick, bool selected = false) {
            var button = on.AddComponent<Button>();
            button.targetGraphic = target;
            var colors = button.colors;
            colors.normalColor = selected ? Color.white : new Color(1, 1, 1, 0);
            colors.highlightedColor = Color.white;
            colors.pressedColor = new Color(1, 1, 1, 1.6f);
            colors.selectedColor = colors.normalColor;
            colors.disabledColor = new Color(1, 1, 1, 0);
            colors.colorMultiplier = 1;
            button.colors = colors;
            button.navigation = new Navigation { mode = Navigation.Mode.None };
            if (onClick != null) button.onClick.AddListener(() => HamLog.Guard("click", onClick));
            return button;
        }

        // GitHub's button: a light gray face in a thin border. label is its text for the caller to size by.
        internal static Button PushButton(Transform parent, string text, int size, Action onClick, out Text label) {
            var edge = Framed(parent, "Button", Border, Color.white, 6, out var fill);
            edge.raycastTarget = true;
            var button = edge.gameObject.AddComponent<Button>();
            button.targetGraphic = fill;
            var colors = button.colors;
            colors.normalColor = Subtle; colors.highlightedColor = Pressed; colors.pressedColor = Sunk;
            colors.selectedColor = Subtle; colors.disabledColor = Subtle;
            colors.colorMultiplier = 1;
            button.colors = colors;
            button.navigation = new Navigation { mode = Navigation.Mode.None };
            button.onClick.AddListener(() => HamLog.Guard("click", onClick));
            // GitHub's caption is medium, a weight these fonts do not have; regular is nearer to it than bold.
            label = Label(edge.transform, text, size, Fg, false, TextAnchor.MiddleCenter);
            // A line of text stands a little under the middle of its box, as its descenders ask. One unit up evens that out.
            label.rectTransform.Stretch(8, 2, 8, 0);
            return button;
        }

        // GitHub's check box, or with round its radio button, 16 by 16: an empty box with a gray
        // border, and blue when on. mark switches it.
        internal static RectTransform Check(Transform parent, bool round, out Action<bool> mark) {
            var holder = Node("Check", parent);
            GameObject on;
            if (round) {
                Disc(holder, "Edge", Faint).rectTransform.Stretch();
                Disc(holder, "Paper", Page).rectTransform.Stretch(Hair, Hair, Hair, Hair);
                var ring = Disc(holder, "On", Accent);
                ring.rectTransform.Stretch();
                Disc(ring.transform, "Dot", Page).rectTransform.Stretch(4, 4, 4, 4);
                on = ring.gameObject;
            } else {
                Framed(holder, "Edge", Faint, Page, 3, out _).rectTransform.Stretch();
                var fill = Box(holder, "On", Accent, 3);
                fill.rectTransform.Stretch();
                Glyph(fill.transform, IconCheck, "✓", 12, Page).rectTransform.Stretch();
                on = fill.gameObject;
            }
            mark = shown => { if (on) on.SetActive(shown); };
            return holder;
        }

        // A slider over whole numbers: a thin track, blue up to the knob. onChange runs on every step of the knob.
        internal static Slider Slide(Transform parent, int min, int max, int value, Action<int> onChange) {
            var root = Node("Slider", parent);
            // The whole height takes the pointer, not only the track.
            var catcher = root.gameObject.AddComponent<Image>();
            catcher.color = new Color(0, 0, 0, 0);
            Box(root, "Track", Border, 2).rectTransform.Band(0, 0, 4);
            // The fill ends under the middle of the knob at both ends of the track.
            var fillArea = Node("Fill Area", root).Band(0, 8, 4);
            var fill = Box(fillArea, "Fill", Accent, 2).rectTransform;
            fill.anchorMin = Vector2.zero; fill.anchorMax = new Vector2(0, 1); fill.sizeDelta = Vector2.zero;
            var handleArea = Node("Handle Area", root).Band(8, 8, 16);
            var handle = Disc(handleArea, "Handle", Faint);
            handle.raycastTarget = true;
            handle.rectTransform.sizeDelta = new Vector2(16, 0);
            var knob = Disc(handle.transform, "Knob", Color.white);
            knob.rectTransform.Stretch(Hair, Hair, Hair, Hair);
            var made = root.gameObject.AddComponent<Slider>();
            made.fillRect = fill; made.handleRect = handle.rectTransform; made.targetGraphic = knob;
            var colors = made.colors;
            colors.normalColor = Color.white; colors.highlightedColor = Subtle; colors.pressedColor = Sunk; colors.selectedColor = Color.white;
            colors.colorMultiplier = 1;
            made.colors = colors;
            made.direction = Slider.Direction.LeftToRight;
            made.wholeNumbers = true; made.minValue = min; made.maxValue = max;
            made.SetValueWithoutNotify(value);
            made.navigation = new Navigation { mode = Navigation.Mode.None };
            made.onValueChanged.AddListener(now => HamLog.Guard("slider", () => onChange(Mathf.RoundToInt(now))));
            return made;
        }

        // A column that scrolls, with the thin bar of the guide window at the right while the
        // content is longer than the view. The padding of the column keeps the bar clear of it.
        internal static RectTransform Scroll(RectTransform area, RectOffset padding, float spacing) {
            var view = area.gameObject.AddComponent<ScrollRect>();
            var viewport = Node("Viewport", area).Stretch();
            var catcher = viewport.gameObject.AddComponent<Image>();
            catcher.color = new Color(1, 1, 1, 0);
            viewport.gameObject.AddComponent<RectMask2D>();
            var content = Node("Content", viewport);
            content.anchorMin = new Vector2(0, 1); content.anchorMax = new Vector2(1, 1); content.pivot = new Vector2(.5f, 1);
            content.anchoredPosition = Vector2.zero; content.sizeDelta = Vector2.zero;
            Down(content.gameObject, padding.left, padding.right, padding.top, padding.bottom, spacing);
            content.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            view.viewport = viewport; view.content = content;
            view.horizontal = false; view.vertical = true;
            view.movementType = ScrollRect.MovementType.Clamped;
            view.scrollSensitivity = 40;

            var bar = Node("Scrollbar", area);
            bar.anchorMin = new Vector2(1, 0); bar.anchorMax = new Vector2(1, 1); bar.pivot = new Vector2(1, .5f);
            bar.sizeDelta = new Vector2(10, -8); bar.anchoredPosition = new Vector2(-3, 0);
            // The whole bar takes the pointer, so a click beside the thumb turns a screen.
            var track = bar.gameObject.AddComponent<Image>();
            track.color = new Color(1, 1, 1, 0);
            var slide = Node("Slide", bar).Stretch(2, 0, 2, 0);
            var thumb = Box(slide, "Handle", Thumb, 3);
            thumb.raycastTarget = true;
            thumb.rectTransform.sizeDelta = Vector2.zero;
            var scrollbar = bar.gameObject.AddComponent<Scrollbar>();
            scrollbar.handleRect = thumb.rectTransform;
            scrollbar.targetGraphic = thumb;
            scrollbar.direction = Scrollbar.Direction.BottomToTop;
            scrollbar.navigation = new Navigation { mode = Navigation.Mode.None };
            view.verticalScrollbar = scrollbar;
            view.verticalScrollbarVisibility = ScrollRect.ScrollbarVisibility.AutoHide;
            return content;
        }
    }

    // Text that asks its layout for whole pixels, so the rows under a wrapped text and the lines
    // between rows do not land between two pixels.
    internal sealed class HamOptionsLabel : Text {
        public override float preferredWidth { get { return HamOptionsUi.SnapUp(base.preferredWidth); } }
        public override float preferredHeight { get { return HamOptionsUi.SnapUp(base.preferredHeight); } }
    }
}
