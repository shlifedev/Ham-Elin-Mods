using System;
using UnityEngine;
using UnityEngine.UI;

namespace HamAbilityWindow {
    // uGUI builders and the palette. The window borrows parts of the game's own prefabs so it follows
    // the game's skin: the parchment, caption and close button of the crafting window and the note of
    // the examine window. Each part has a plain fallback, so a game update that moves one still
    // leaves a usable window. The prefabs are read, never opened as layers.
    internal static class Ui {
        // On paper: Ink for text, Heading for titles, Dim for labels, Bad and Good for messages, Tint for brown fills.
        internal static readonly Color Ink = Hex("594833"), Heading = Hex("6C3112"), Dim = Hex("8D7E69"), Bad = Hex("B3261E"),
            Good = Hex("2A5A44"), Tint = Hex("5A3A14"), ManaInk = Hex("1F5FA8"), StaminaInk = Hex("9A5B00"), Star = Hex("E39A1B");
        // On the dark panel: the cards and their text. Mana is blue and stamina amber, as on the game's bars.
        internal static readonly Color Slate = Hex("221C16"), SlateEdge = Hex("655D59"), Band = Hex("3A3129"),
            Card = Hex("302A23"), CardHover = Hex("3F372D"), CardOn = Hex("57472E"), CardEdge = Hex("4A4037"),
            Name = Hex("EADFC6"), Bright = Hex("FFF2C8"), Gold = Hex("F1DFA9"), Soft = Hex("A89B84"), Empty = Hex("E07A6A"),
            Mana = Hex("86BDF5"), Stamina = Hex("EBB552"), SpellMark = Hex("5E9BD8"), SkillMark = Hex("D9963A");
        // Width kept free at the right of a scrolling list for its bar.
        internal const float BarRoom = 10;

        static bool loaded;
        static LayerCraft craft;
        static LayerInfo info;
        static Sprite button;
        static Font font;

        static Color Hex(string rgb) { ColorUtility.TryParseHtmlString("#" + rgb, out var color); return color; }

        static T Prefab<T>() where T : Layer {
            string name = typeof(T).Name;
            foreach (string dir in Layer.searchPath) {
                var found = Resources.Load<T>("UI/" + dir + "/" + name);
                if (!found) found = Resources.Load<T>("UI/" + dir + "/" + name + "/" + name);
                if (found) return found;
            }
            return null;
        }

        internal static void Load() {
            if (loaded) return;
            loaded = true;
            Plugin.Guard("prefab LayerCraft", () => craft = Prefab<LayerCraft>());
            Plugin.Guard("prefab LayerInfo", () => info = Prefab<LayerInfo>());
            Plugin.Guard("button sprite", () => {
                if (!craft) return;
                foreach (var image in craft.GetComponentsInChildren<Image>(true))
                    if (image.sprite && image.sprite.name == "buttonBig") { button = image.sprite; break; }
            });
            Plugin.Note("Borrowed parts: " + Report());
        }

        internal static string Report() =>
            "craft=" + (bool)craft + " paper=" + (bool)PaperSource + " close=" + (bool)CloseSource + " caption=" + (bool)CaptionSprite
            + " info=" + (bool)info + " note=" + (bool)NoteSource + " button=" + (bool)button;

        internal static Font Font {
            get {
                try {
                    var source = SkinManager.Instance ? SkinManager.Instance.fontSet?.ui?.source : null;
                    if (source != null && source.font) return source.font;
                } catch (Exception) { }
                if (!font && craft && craft.windowList && craft.windowList.textCaption) font = craft.windowList.textCaption.font;
                if (!font) font = Resources.GetBuiltinResource<Font>("Arial.ttf");
                return font;
            }
        }

        internal static GameObject PaperSource => craft && craft.windowList && craft.windowList.imageBG ? craft.windowList.imageBG.gameObject : null;
        internal static Button CloseSource => craft && craft.windowList ? craft.windowList.buttonClose : null;
        internal static Sprite CaptionSprite => craft && craft.windowList && craft.windowList.bgCaption ? craft.windowList.bgCaption.sprite : null;
        internal static Sprite CaptionIcon => craft && craft.windowList && craft.windowList.iconCaption ? craft.windowList.iconCaption.sprite : null;
        internal static UINote NoteSource => info && info.info ? info.info.note : null;
        internal static Layer.Option OptionSource => craft ? craft.option : null;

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

        internal static Text Label(Transform parent, string text, int size, Color color, TextAnchor anchor = TextAnchor.MiddleLeft, bool wrap = false) {
            var label = Node("Text", parent).gameObject.AddComponent<Text>();
            label.font = Font; label.fontSize = size; label.color = color; label.alignment = anchor;
            label.horizontalOverflow = wrap ? HorizontalWrapMode.Wrap : HorizontalWrapMode.Overflow;
            label.verticalOverflow = VerticalWrapMode.Overflow;
            label.raycastTarget = false; label.supportRichText = false; label.text = text;
            return label;
        }

        // A label that clips to its box instead of spilling over its neighbors.
        internal static Text Cell(Transform parent, string text, int size, Color color, TextAnchor anchor = TextAnchor.MiddleLeft) {
            var label = Label(parent, text, size, color, anchor, true);
            label.verticalOverflow = VerticalWrapMode.Truncate;
            return label;
        }

        // Keeps a one-line label inside its width: a smaller size first, down to min, then a cut with "..".
        internal static void Fit(Text label, float width, int min) {
            label.horizontalOverflow = HorizontalWrapMode.Overflow;
            while (label.fontSize > min && label.preferredWidth > width) label.fontSize--;
            string text = label.text;
            while (text.Length > 1 && label.preferredWidth > width) {
                text = text.Substring(0, text.Length - 1);
                label.text = text.TrimEnd() + "..";
            }
        }

        internal static Image Box(Transform parent, string name, Color color, Sprite sprite = null) {
            var image = Node(name, parent).gameObject.AddComponent<Image>();
            image.sprite = sprite; image.color = color; image.raycastTarget = false;
            if (sprite) image.type = sprite.border.sqrMagnitude > 0 ? Image.Type.Sliced : Image.Type.Simple;
            return image;
        }

        internal static void Shadow(Graphic graphic, float size = 1f) {
            var outline = graphic.gameObject.AddComponent<Outline>();
            outline.effectColor = new Color(0, 0, 0, .9f);
            outline.effectDistance = new Vector2(size, -size);
        }

        // A transparent hit area with the brown hover tint of the game's list rows.
        internal static Button Clickable(Image target, Action onClick, bool selected = false) {
            target.color = Tint; target.raycastTarget = true;
            var hit = target.gameObject.AddComponent<Button>();
            hit.targetGraphic = target;
            var colors = hit.colors;
            colors.normalColor = new Color(1, 1, 1, selected ? .2f : 0f);
            colors.highlightedColor = new Color(1, 1, 1, selected ? .26f : .1f);
            colors.pressedColor = new Color(1, 1, 1, .32f);
            colors.selectedColor = colors.normalColor;
            colors.disabledColor = new Color(1, 1, 1, 0f);
            colors.fadeDuration = .05f;
            hit.colors = colors;
            hit.navigation = new Navigation { mode = Navigation.Mode.None };
            if (onClick != null) hit.onClick.AddListener(() => Plugin.Guard("click", onClick));
            return hit;
        }

        // A paper button like the game's Min/Max buttons.
        internal static Button PaperButton(Transform parent, string text, int size, Action onClick, out Text label) {
            var image = Box(parent, "Button", Color.white, button);
            if (!button) image.color = new Color(.93f, .88f, .76f, 1f);
            image.raycastTarget = true;
            var hit = image.gameObject.AddComponent<Button>();
            hit.targetGraphic = image;
            hit.navigation = new Navigation { mode = Navigation.Mode.None };
            if (onClick != null) hit.onClick.AddListener(() => Plugin.Guard("click", onClick));
            label = Label(image.transform, text, size, Heading, TextAnchor.MiddleCenter);
            label.rectTransform.Stretch();
            return hit;
        }

        // The one button that acts: dark with a gold rim and bright bold text, so it stands out on the paper.
        internal static Button Primary(Transform parent, string text, int size, Action onClick) {
            var rim = Box(parent, "Primary", Gold);
            rim.raycastTarget = true;
            var fill = Box(rim.transform, "Fill", Hex("7A3F18"));
            fill.rectTransform.Stretch(2, 2, 2, 2);
            var hit = rim.gameObject.AddComponent<Button>();
            hit.targetGraphic = fill;
            // The fill is tinted down at rest, so hovering can brighten it.
            var colors = hit.colors;
            colors.normalColor = new Color(.74f, .74f, .74f, 1f);
            colors.selectedColor = colors.normalColor;
            colors.highlightedColor = Color.white;
            colors.pressedColor = new Color(.6f, .6f, .6f, 1f);
            colors.fadeDuration = .05f;
            hit.colors = colors;
            hit.navigation = new Navigation { mode = Navigation.Mode.None };
            if (onClick != null) hit.onClick.AddListener(() => Plugin.Guard("click", onClick));
            var label = Label(rim.transform, text, size, Bright, TextAnchor.MiddleCenter);
            label.fontStyle = FontStyle.Bold;
            label.rectTransform.Stretch();
            return hit;
        }

        // A horizontal slider over whole numbers: a thin track that fills up to a square handle.
        internal static Slider Slide(Transform parent, int min, int max, int value, Action<int> onChange) {
            var root = Node("Slider", parent);
            // The whole box takes the pointer, so the thin track is easy to hit.
            var catcher = root.gameObject.AddComponent<Image>();
            catcher.color = new Color(0, 0, 0, 0);
            var track = Box(root, "Track", new Color(Tint.r, Tint.g, Tint.b, .25f)).rectTransform;
            track.anchorMin = new Vector2(0, .5f); track.anchorMax = new Vector2(1, .5f); track.pivot = new Vector2(.5f, .5f);
            track.anchoredPosition = Vector2.zero; track.sizeDelta = new Vector2(0, 4);
            var fillArea = Node("Fill Area", root);
            fillArea.anchorMin = new Vector2(0, .5f); fillArea.anchorMax = new Vector2(1, .5f); fillArea.pivot = new Vector2(.5f, .5f);
            fillArea.anchoredPosition = Vector2.zero; fillArea.sizeDelta = new Vector2(0, 4);
            var fill = Box(fillArea, "Fill", new Color(Tint.r, Tint.g, Tint.b, .8f)).rectTransform;
            fill.anchorMin = Vector2.zero; fill.anchorMax = new Vector2(0, 1); fill.sizeDelta = Vector2.zero;
            // The handle travels inside an area half its width narrower on each side.
            var handleArea = Node("Handle Area", root).Stretch(6, 0, 6, 0);
            var handle = Box(handleArea, "Handle", Heading);
            handle.rectTransform.anchorMin = Vector2.zero; handle.rectTransform.anchorMax = new Vector2(0, 1);
            handle.rectTransform.pivot = new Vector2(.5f, .5f);
            handle.rectTransform.anchoredPosition = Vector2.zero; handle.rectTransform.sizeDelta = new Vector2(12, -4);
            var slider = root.gameObject.AddComponent<Slider>();
            slider.fillRect = fill; slider.handleRect = handle.rectTransform; slider.targetGraphic = handle;
            slider.direction = Slider.Direction.LeftToRight;
            slider.wholeNumbers = true; slider.minValue = min; slider.maxValue = max; slider.value = value;
            slider.navigation = new Navigation { mode = Navigation.Mode.None };
            slider.onValueChanged.AddListener(now => Plugin.Guard("slider", () => onChange(Mathf.RoundToInt(now))));
            return slider;
        }

        // The crafting window's parchment, stretched over the panel with its own shadow margin.
        internal static void Paper(RectTransform panel) {
            var source = PaperSource;
            if (source) {
                var copy = UnityEngine.Object.Instantiate(source, panel, false);
                copy.name = "BG";
                copy.SetActive(true);
                copy.transform.SetAsFirstSibling();
                foreach (var graphic in copy.GetComponentsInChildren<Graphic>(true)) graphic.raycastTarget = false;
            } else {
                var plain = Box(panel, "BG", new Color(.93f, .87f, .75f, .98f));
                plain.rectTransform.Stretch();
                plain.transform.SetAsFirstSibling();
            }
            // Clicks on the paper stop here instead of reaching the shade behind the window.
            var blocker = Box(panel, "Blocker", new Color(0, 0, 0, 0));
            blocker.raycastTarget = true;
            blocker.rectTransform.Stretch();
            blocker.transform.SetSiblingIndex(1);
        }

        // A copied button keeps the listeners of its prefab; replace them with ours.
        internal static void Rewire(Button target, Action onClick) {
            target.onClick = new Button.ButtonClickedEvent();
            if (onClick != null) target.onClick.AddListener(() => Plugin.Guard("click", onClick));
        }

        // A vertical list. With bar, a slim scroll bar shows at the right while the content is taller than the view.
        // With manual, the caller places the children and sets the height of the content itself,
        // and keeps BarRoom free at the right; otherwise the children stack by their layout heights.
        internal static ScrollRect Scroll(RectTransform viewport, out RectTransform content, float spacing = 0, bool bar = false, bool manual = false) {
            viewport.gameObject.AddComponent<RectMask2D>();
            var catcher = viewport.gameObject.AddComponent<Image>();
            catcher.color = new Color(0, 0, 0, 0);
            content = Node("Content", viewport);
            content.anchorMin = new Vector2(0, 1); content.anchorMax = new Vector2(1, 1); content.pivot = new Vector2(.5f, 1);
            content.anchoredPosition = Vector2.zero; content.sizeDelta = Vector2.zero;
            VerticalLayoutGroup layout = null;
            if (!manual) {
                layout = content.gameObject.AddComponent<VerticalLayoutGroup>();
                layout.childControlHeight = true; layout.childControlWidth = true;
                layout.childForceExpandHeight = false; layout.childForceExpandWidth = true;
                layout.spacing = spacing;
                content.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            }
            var view = viewport.gameObject.AddComponent<ScrollRect>();
            view.content = content; view.viewport = viewport;
            view.horizontal = false; view.vertical = true;
            view.movementType = ScrollRect.MovementType.Clamped;
            view.scrollSensitivity = 30f;
            if (bar) {
                if (layout) layout.padding = new RectOffset(0, (int)BarRoom, 0, 0);
                var track = Box(viewport, "Bar", new Color(.5f, .45f, .38f, .18f));
                track.raycastTarget = true;
                var rect = track.rectTransform;
                rect.anchorMin = new Vector2(1, 0); rect.anchorMax = new Vector2(1, 1); rect.pivot = new Vector2(1, .5f);
                rect.anchoredPosition = Vector2.zero; rect.sizeDelta = new Vector2(6, 0);
                // A mid tone that shows on the dark panel and on the paper alike.
                var handle = Box(track.transform, "Handle", new Color(Dim.r, Dim.g, Dim.b, .9f));
                handle.raycastTarget = true;
                handle.rectTransform.Stretch();
                var slider = track.gameObject.AddComponent<Scrollbar>();
                slider.handleRect = handle.rectTransform;
                slider.targetGraphic = handle;
                slider.direction = Scrollbar.Direction.BottomToTop;
                slider.navigation = new Navigation { mode = Navigation.Mode.None };
                view.verticalScrollbar = slider;
                view.verticalScrollbarVisibility = ScrollRect.ScrollbarVisibility.AutoHide;
            }
            return view;
        }

        internal static void Clear(Transform parent) {
            for (int i = parent.childCount - 1; i >= 0; i--) {
                // Destroy takes effect at the end of the frame; detach now so old rows leave the layout.
                var old = parent.GetChild(i);
                old.SetParent(null, false);
                UnityEngine.Object.Destroy(old.gameObject);
            }
        }

        internal static RectTransform Fixed(Transform parent, string name, float height) {
            var row = Node(name, parent);
            var element = row.gameObject.AddComponent<LayoutElement>();
            element.minHeight = height; element.preferredHeight = height;
            return row;
        }
    }
}
