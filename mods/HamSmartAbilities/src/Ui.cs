using System;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;

namespace HamSmartAbilities {
    // Small uGUI builders. Fonts and sprites are borrowed from the game's own crafting window,
    // so the additions follow the active skin.
    internal static class Ui {
        internal static readonly Color Ink = Hex("594833"), Heading = Hex("6C3112"), Dim = Hex("8D7E69"),
            Good = Hex("16492B"), Bad = Hex("B3261E"), Warn = Hex("A85A00"), Tint = Hex("5A3A14");
        internal static Font Font;
        internal static Sprite Button, Hammer;
        static GameObject paper;

        static Color Hex(string rgb) { ColorUtility.TryParseHtmlString("#" + rgb, out var color); return color; }

        internal static void Capture(LayerCraft layer) {
            var caption = layer.windowList ? layer.windowList.textCaption : null;
            if (caption && caption.font) Font = caption.font;
            if (!Font) Font = layer.GetComponentsInChildren<Text>(true).Select(t => t.font).FirstOrDefault(f => f);
            foreach (var image in layer.GetComponentsInChildren<Image>(true))
                if (image.sprite && image.sprite.name == "buttonBig") { Button = image.sprite; break; }
            Hammer = SpriteSheet.Get("Media/Graphics/Icon/Element/icon_ability", "ActQuickCraft");
            if (!paper && layer.windowList && layer.windowList.imageBG) {
                // A hidden copy of the window background outlives the crafting window for later panels.
                paper = UnityEngine.Object.Instantiate(layer.windowList.imageBG.gameObject, Plugin.Instance.transform, false);
                paper.name = "HamPaper";
                paper.SetActive(false);
            }
        }

        // The same from any other game window: the font, and a copy of its background when none is kept yet.
        internal static void Capture(Window window) {
            if (!window) return;
            if (!Font && window.textCaption && window.textCaption.font) Font = window.textCaption.font;
            if (!Font) Font = window.GetComponentsInChildren<Text>(true).Select(t => t.font).FirstOrDefault(f => f);
            if (!paper && window.imageBG) {
                paper = UnityEngine.Object.Instantiate(window.imageBG.gameObject, Plugin.Instance.transform, false);
                paper.name = "HamPaper";
                paper.SetActive(false);
            }
        }

        internal static RectTransform Node(string name, Transform parent) {
            var go = new GameObject(name, typeof(RectTransform));
            go.layer = parent.gameObject.layer;
            var rect = (RectTransform)go.transform;
            rect.SetParent(parent, false);
            return rect;
        }

        internal static RectTransform Place(this RectTransform rect, Vector2 anchorMin, Vector2 anchorMax, Vector2 pivot, Vector2 position, Vector2 size) {
            rect.anchorMin = anchorMin; rect.anchorMax = anchorMax; rect.pivot = pivot;
            rect.anchoredPosition = position; rect.sizeDelta = size;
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
            label.raycastTarget = false; label.supportRichText = true; label.text = text;
            return label;
        }

        internal static Image Box(Transform parent, string name, Color color, Sprite sprite = null) {
            var image = Node(name, parent).gameObject.AddComponent<Image>();
            image.sprite = sprite; image.color = color;
            if (sprite) image.type = sprite.border.sqrMagnitude > 0 ? Image.Type.Sliced : Image.Type.Simple;
            return image;
        }

        // Makes a graphic clickable with a brown hover tint, the look of a row in the game's lists.
        internal static Button Clickable(Image target, Action onClick, bool selected = false) {
            target.color = Tint; target.raycastTarget = true;
            var button = target.gameObject.AddComponent<Button>();
            button.targetGraphic = target;
            var colors = button.colors;
            colors.normalColor = new Color(1, 1, 1, selected ? .2f : 0f);
            colors.highlightedColor = new Color(1, 1, 1, selected ? .26f : .1f);
            colors.pressedColor = new Color(1, 1, 1, .32f);
            colors.selectedColor = colors.normalColor;
            colors.disabledColor = new Color(1, 1, 1, 0f);
            colors.fadeDuration = .05f;
            button.colors = colors;
            button.navigation = new Navigation { mode = Navigation.Mode.None };
            if (onClick != null) button.onClick.AddListener(() => Plugin.Guard("click", onClick));
            return button;
        }

        // A paper button like the game's Min/Max buttons.
        internal static Button PaperButton(Transform parent, string text, int size, Action onClick, out Text label) {
            var image = Box(parent, "Button", Color.white, Button);
            if (!Button) image.color = new Color(.93f, .88f, .76f, 1f);
            image.raycastTarget = true;
            var button = image.gameObject.AddComponent<Button>();
            button.targetGraphic = image;
            button.navigation = new Navigation { mode = Navigation.Mode.None };
            if (onClick != null) button.onClick.AddListener(() => Plugin.Guard("click", onClick));
            label = Label(image.transform, text, size, Heading, TextAnchor.MiddleCenter);
            label.rectTransform.Stretch();
            return button;
        }

        // The parchment of the game's windows, stretched over the given panel with the same shadow margin.
        internal static void Paper(RectTransform panel) {
            if (paper) {
                var copy = UnityEngine.Object.Instantiate(paper, panel, false);
                copy.name = "BG";
                copy.SetActive(true);
                copy.transform.SetAsFirstSibling();
                foreach (var graphic in copy.GetComponentsInChildren<Graphic>(true)) graphic.raycastTarget = false;
                var blocker = Box(panel, "Blocker", new Color(0, 0, 0, 0));
                blocker.raycastTarget = true;
                blocker.rectTransform.Stretch();
                blocker.transform.SetSiblingIndex(1);
                return;
            }
            var plain = Box(panel, "BG", new Color(.93f, .87f, .75f, .97f));
            plain.raycastTarget = true;
            plain.rectTransform.Stretch();
            plain.transform.SetAsFirstSibling();
        }
    }
}
