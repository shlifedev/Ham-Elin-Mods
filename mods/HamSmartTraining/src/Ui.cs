using System;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;

namespace HamSmartTraining {
    // Small uGUI builders. The font and the parchment are borrowed from the game's own window,
    // so the additions follow the active skin.
    internal static class Ui {
        internal static readonly Color Ink = Hex("594833"), Heading = Hex("6C3112"), Dim = Hex("8D7E69"),
            Good = Hex("16492B"), Warn = Hex("A85A00"), Tint = Hex("5A3A14");
        internal static Font Font;
        static GameObject paper;

        static Color Hex(string rgb) { ColorUtility.TryParseHtmlString("#" + rgb, out var color); return color; }

        // The font of a game window, and a hidden copy of its background that outlives the window
        // for the sidebar of later ones.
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
