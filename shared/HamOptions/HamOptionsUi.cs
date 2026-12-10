using System;
using UnityEngine;
using UnityEngine.UI;

namespace HamShared {
    // uGUI builders for the settings window, and the parts it borrows from the prefab of the game's
    // own settings window (LayerConfig), so it looks like that window and follows the game's skin:
    // the parchment, the caption, the close button, the check row, the slider, the buttons and the
    // frame of a group. Each part has a plain fallback, so a game update that moves one still
    // leaves a usable window. The prefab is read, never opened as a layer.
    internal static class HamOptionsUi {
        // The colors of the game's settings window: text, group titles, and a dimmer tone for notes.
        internal static readonly Color Ink = Hex("594A3D"), Heading = Hex("603224"), Dim = Hex("8D7E69"), Tint = Hex("5A3A14");
        // Width kept free at the right of a scrolling list for its bar.
        internal const float BarRoom = 12;

        static bool loaded;
        static LayerConfig config;
        static Window frame;
        static UIButton check, button, bottom;
        static Slider slider;
        static Sprite group;
        static Font font;

        static Color Hex(string rgb) { ColorUtility.TryParseHtmlString("#" + rgb, out var color); return color; }

        internal static void Load() {
            if (loaded) return;
            loaded = true;
            HamLog.Guard("settings prefab", () => {
                foreach (string dir in Layer.searchPath) {
                    config = Resources.Load<LayerConfig>("UI/" + dir + "/LayerConfig");
                    if (!config) config = Resources.Load<LayerConfig>("UI/" + dir + "/LayerConfig/LayerConfig");
                    if (config) break;
                }
                if (!config) return;
                frame = config.GetComponentInChildren<Window>(true);
                check = config.toggleVsync;
                slider = config.sliderMaster;
                button = config.buttonApplyScreenSize;
                // The frame around a group of the settings window is the first image of the group a check row stands in.
                if (check && check.transform.parent) {
                    foreach (Transform child in check.transform.parent) {
                        var image = child.GetComponent<Image>();
                        if (child.name == "BG" && image && image.sprite) { group = image.sprite; break; }
                    }
                }
            });
            HamLog.Guard("bottom button prefab", () => bottom = Resources.Load<UIButton>("UI/Window/Base/Element/ButtonBottom"));
            HamLog.Note("Settings window parts: " + Report());
        }

        internal static string Report() {
            return "config=" + (bool)config + " frame=" + (bool)frame + " paper=" + (bool)PaperSource + " close=" + (bool)CloseSource
                + " caption=" + (bool)CaptionSprite + " check=" + (bool)check + " slider=" + (bool)slider + " button=" + (bool)button
                + " bottom=" + (bool)bottom + " group=" + (bool)group;
        }

        internal static Font Font {
            get {
                try {
                    var source = SkinManager.Instance ? SkinManager.Instance.fontSet?.ui?.source : null;
                    if (source != null && source.font) return source.font;
                } catch (Exception) { }
                if (!font && frame && frame.textCaption) font = frame.textCaption.font;
                if (!font) font = Resources.GetBuiltinResource<Font>("Arial.ttf");
                return font;
            }
        }

        internal static GameObject PaperSource { get { return frame && frame.imageBG ? frame.imageBG.gameObject : null; } }
        internal static Button CloseSource { get { return frame ? frame.buttonClose : null; } }
        internal static Sprite CaptionSprite { get { return frame && frame.bgCaption ? frame.bgCaption.sprite : null; } }
        internal static Sprite CaptionIcon { get { return frame && frame.iconCaption ? frame.iconCaption.sprite : null; } }
        internal static Layer.Option OptionSource { get { return config ? config.option : null; } }
        internal static Sprite GroupSprite { get { return group; } }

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

        internal static Text Label(Transform parent, string text, int size, Color color, TextAnchor anchor = TextAnchor.MiddleLeft, bool wrap = false) {
            var label = Node("Text", parent).gameObject.AddComponent<Text>();
            label.font = Font; label.fontSize = size; label.color = color; label.alignment = anchor;
            label.horizontalOverflow = wrap ? HorizontalWrapMode.Wrap : HorizontalWrapMode.Overflow;
            label.verticalOverflow = VerticalWrapMode.Overflow;
            label.raycastTarget = false; label.supportRichText = false; label.text = text;
            return label;
        }

        // Keeps a one-line label inside its width: a smaller size first, down to min, then a cut with "..".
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

        internal static Image Box(Transform parent, string name, Color color, Sprite sprite = null) {
            var image = Node(name, parent).gameObject.AddComponent<Image>();
            image.sprite = sprite; image.color = color; image.raycastTarget = false;
            if (sprite) image.type = sprite.border.sqrMagnitude > 0 ? Image.Type.Sliced : Image.Type.Simple;
            return image;
        }

        // The frame the game's settings window draws around a group, or a faint box without it.
        internal static Image Frame(Transform parent, string name) {
            return group ? Box(parent, name, Color.white, group) : Box(parent, name, new Color(Tint.r, Tint.g, Tint.b, .08f));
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
            if (onClick != null) hit.onClick.AddListener(() => HamLog.Guard("click", onClick));
            return hit;
        }

        // The check row of the game's settings window: a box that is ticked and a text behind it,
        // clickable over its whole width. label is the text of the row for the caller to fit.
        internal static GameObject Check(Transform parent, string text, out Text label, out Action<bool> mark, Action onClick) {
            if (check) {
                var copy = UnityEngine.Object.Instantiate(check.gameObject, parent, false);
                copy.name = "Check";
                copy.SetActive(true);
                var row = copy.GetComponent<UIButton>();
                // The text of the prefab is 300 wide. Here it runs from the box to the end of the row.
                Text found = row.mainText;
                if (!found) found = copy.GetComponentInChildren<Text>(true);
                if (found) {
                    found.rectTransform.Band(46, 6, 30);
                    found.alignment = TextAnchor.MiddleLeft;
                    found.horizontalOverflow = HorizontalWrapMode.Overflow;
                    found.text = text;
                }
                label = found;
                row.onClick = new Button.ButtonClickedEvent();
                row.onClick.AddListener(() => HamLog.Guard("click", onClick));
                row.navigation = new Navigation { mode = Navigation.Mode.None };
                mark = on => { if (row) row.SetCheck(on); };
                return copy;
            }
            // Without the prefab: a small square that fills when the row is on.
            var plain = Box(parent, "Check", Tint);
            Clickable(plain, onClick);
            var edge = Box(plain.transform, "Box", new Color(Ink.r, Ink.g, Ink.b, .8f));
            edge.rectTransform.anchorMin = edge.rectTransform.anchorMax = new Vector2(0, .5f);
            edge.rectTransform.pivot = new Vector2(0, .5f);
            edge.rectTransform.anchoredPosition = new Vector2(14, 0);
            edge.rectTransform.sizeDelta = new Vector2(18, 18);
            var paper = Box(edge.transform, "Paper", new Color(.93f, .88f, .76f, 1f));
            paper.rectTransform.Stretch(2, 2, 2, 2);
            var fill = Box(edge.transform, "Fill", new Color(.22f, .45f, .72f, 1f));
            fill.rectTransform.Stretch(4, 4, 4, 4);
            label = Label(plain.transform, text, 17, Ink);
            label.rectTransform.Band(46, 6, 30);
            mark = on => { if (fill) fill.gameObject.SetActive(on); };
            return plain.gameObject;
        }

        // The slider of the game's settings window with its text above the bar, over whole numbers.
        // caption is the text above the bar. onChange runs on every step of the handle.
        internal static Slider Slide(Transform parent, int min, int max, int value, out Text caption, Action<int> onChange) {
            Slider made;
            if (slider) {
                var copy = UnityEngine.Object.Instantiate(slider.gameObject, parent, false);
                copy.name = "Slider";
                copy.SetActive(true);
                made = copy.GetComponent<Slider>();
                made.onValueChanged = new Slider.SliderEvent();
                caption = null;
                foreach (var text in copy.GetComponentsInChildren<Text>(true)) { caption = text; break; }
                if (caption) caption.horizontalOverflow = HorizontalWrapMode.Overflow;
            } else {
                var root = Node("Slider", parent);
                var catcher = root.gameObject.AddComponent<Image>();
                catcher.color = new Color(0, 0, 0, 0);
                var track = Box(root, "Track", new Color(Tint.r, Tint.g, Tint.b, .25f)).rectTransform;
                track.Band(0, 0, 6);
                var fillArea = Node("Fill Area", root).Band(0, 0, 6);
                var fill = Box(fillArea, "Fill", new Color(.33f, .52f, .7f, 1f)).rectTransform;
                fill.anchorMin = Vector2.zero; fill.anchorMax = new Vector2(0, 1); fill.sizeDelta = Vector2.zero;
                var handleArea = Node("Handle Area", root).Stretch(8, 0, 8, 0);
                var handle = Box(handleArea, "Handle", Heading);
                handle.rectTransform.anchorMin = Vector2.zero; handle.rectTransform.anchorMax = new Vector2(0, 1);
                handle.rectTransform.pivot = new Vector2(.5f, .5f);
                handle.rectTransform.anchoredPosition = Vector2.zero; handle.rectTransform.sizeDelta = new Vector2(14, 0);
                caption = Label(root, "", 17, Ink, TextAnchor.LowerLeft);
                caption.rectTransform.anchorMin = new Vector2(0, 1); caption.rectTransform.anchorMax = new Vector2(1, 1);
                caption.rectTransform.pivot = new Vector2(0, 0);
                caption.rectTransform.anchoredPosition = new Vector2(0, 2); caption.rectTransform.sizeDelta = new Vector2(0, 22);
                made = root.gameObject.AddComponent<Slider>();
                made.fillRect = fill; made.handleRect = handle.rectTransform; made.targetGraphic = handle;
                made.direction = Slider.Direction.LeftToRight;
            }
            made.wholeNumbers = true; made.minValue = min; made.maxValue = max;
            made.SetValueWithoutNotify(value);
            made.navigation = new Navigation { mode = Navigation.Mode.None };
            made.onValueChanged.AddListener(now => HamLog.Guard("slider", () => onChange(Mathf.RoundToInt(now))));
            return made;
        }

        // A paper button of the game with this text. label is its text component.
        internal static Button PaperButton(Transform parent, string text, Action onClick, out Text label) {
            if (button) {
                var copy = UnityEngine.Object.Instantiate(button.gameObject, parent, false);
                copy.name = "Button";
                copy.SetActive(true);
                var made = copy.GetComponent<Button>();
                made.onClick = new Button.ButtonClickedEvent();
                made.onClick.AddListener(() => HamLog.Guard("click", onClick));
                made.navigation = new Navigation { mode = Navigation.Mode.None };
                label = copy.GetComponentInChildren<Text>(true);
                if (label) {
                    // The prefab sizes its text to the word "Apply"; here the text fills the button.
                    var fitter = label.GetComponent<ContentSizeFitter>();
                    if (fitter) fitter.enabled = false;
                    label.rectTransform.Stretch(6, 0, 6, 0);
                    label.alignment = TextAnchor.MiddleCenter;
                    label.text = text;
                }
                return made;
            }
            var image = Box(parent, "Button", new Color(.86f, .79f, .65f, 1f));
            image.raycastTarget = true;
            var hit = image.gameObject.AddComponent<Button>();
            hit.targetGraphic = image;
            hit.navigation = new Navigation { mode = Navigation.Mode.None };
            hit.onClick.AddListener(() => HamLog.Guard("click", onClick));
            label = Label(image.transform, text, 16, Heading, TextAnchor.MiddleCenter);
            label.rectTransform.Stretch(6, 0, 6, 0);
            return hit;
        }

        // The button that hangs under a window of the game, such as "Reset ... settings".
        internal static Button BottomButton(Transform parent, string text, Action onClick, out Text label) {
            if (bottom) {
                var copy = UnityEngine.Object.Instantiate(bottom.gameObject, parent, false);
                copy.name = "Bottom";
                copy.SetActive(true);
                var made = copy.GetComponent<UIButton>();
                made.onClick = new Button.ButtonClickedEvent();
                made.onClick.AddListener(() => HamLog.Guard("click", onClick));
                made.navigation = new Navigation { mode = Navigation.Mode.None };
                label = made.mainText ? made.mainText : copy.GetComponentInChildren<Text>(true);
                if (label) label.text = text;
                return made;
            }
            return PaperButton(parent, text, onClick, out label);
        }

        // The parchment of the game's windows, stretched over the panel with its own shadow margin.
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

        // A vertical list whose children stack by their layout heights, with a slim scroll bar
        // at the right while the content is taller than the view.
        internal static ScrollRect Scroll(RectTransform viewport, out RectTransform content, float spacing) {
            viewport.gameObject.AddComponent<RectMask2D>();
            var catcher = viewport.gameObject.AddComponent<Image>();
            catcher.color = new Color(0, 0, 0, 0);
            content = Node("Content", viewport);
            content.anchorMin = new Vector2(0, 1); content.anchorMax = new Vector2(1, 1); content.pivot = new Vector2(.5f, 1);
            content.anchoredPosition = Vector2.zero; content.sizeDelta = Vector2.zero;
            var layout = content.gameObject.AddComponent<VerticalLayoutGroup>();
            layout.childControlHeight = true; layout.childControlWidth = true;
            layout.childForceExpandHeight = false; layout.childForceExpandWidth = true;
            layout.spacing = spacing;
            layout.padding = new RectOffset(0, (int)BarRoom, 0, 0);
            content.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            var view = viewport.gameObject.AddComponent<ScrollRect>();
            view.content = content; view.viewport = viewport;
            view.horizontal = false; view.vertical = true;
            view.movementType = ScrollRect.MovementType.Clamped;
            view.scrollSensitivity = 30f;
            var track = Box(viewport, "Bar", new Color(.5f, .45f, .38f, .18f));
            track.raycastTarget = true;
            var rect = track.rectTransform;
            rect.anchorMin = new Vector2(1, 0); rect.anchorMax = new Vector2(1, 1); rect.pivot = new Vector2(1, .5f);
            rect.anchoredPosition = Vector2.zero; rect.sizeDelta = new Vector2(6, 0);
            var handle = Box(track.transform, "Handle", new Color(Dim.r, Dim.g, Dim.b, .9f));
            handle.raycastTarget = true;
            handle.rectTransform.Stretch();
            var bar = track.gameObject.AddComponent<Scrollbar>();
            bar.handleRect = handle.rectTransform;
            bar.targetGraphic = handle;
            bar.direction = Scrollbar.Direction.BottomToTop;
            bar.navigation = new Navigation { mode = Navigation.Mode.None };
            view.verticalScrollbar = bar;
            view.verticalScrollbarVisibility = ScrollRect.ScrollbarVisibility.AutoHide;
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

        // A row of a stacking list with this height.
        internal static RectTransform Fixed(Transform parent, string name, float height) {
            var row = Node(name, parent);
            var element = row.gameObject.AddComponent<LayoutElement>();
            element.minHeight = height; element.preferredHeight = height;
            return row;
        }
    }
}
