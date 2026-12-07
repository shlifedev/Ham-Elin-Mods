using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace HamShared {
    // The look of a Markdown page on the web: the colors and sizes of GitHub's light theme, and the
    // few uGUI builders the window and the page are made of.
    internal static class HamWeb {
        internal static readonly Color Page = Hex("ffffff"), Fg = Hex("1f2328"), Muted = Hex("59636e"), Accent = Hex("0969da"),
            Border = Hex("d1d9e0"), BorderMuted = Hex("d1d9e0b3"), Subtle = Hex("f6f8fa"), Hover = Hex("818b981a"), Selected = Hex("818b9829"),
            Thumb = Hex("818b9880"), Success = Hex("1a7f37");
        internal const string LinkColor = "#0969da", MutedColor = "#59636e", CodeBack = "#818b981f", MarkBack = "#fff8c5";

        // The size of body text. Margins and the sizes of headings follow it, as em do on the web.
        internal const float Base = 15f;
        internal static float Em(float em) { return Base * em; }

        internal static Color Hex(string hex) {
            ColorUtility.TryParseHtmlString("#" + hex, out var color);
            return color;
        }

        // ---- sprites ----

        static Sprite round, shadow;

        // A white rounded rectangle, drawn at twice the size and sliced, so corners stay smooth.
        internal static Sprite RoundSprite => round ?? (round = MakeRound(32, 12));
        // A soft dark edge for the shadow under the window.
        internal static Sprite Shadow => shadow ?? (shadow = MakeShadow(96, 30, 12));

        static Sprite MakeRound(int size, float radius) {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
            var px = new Color32[size * size];
            float half = size / 2f;
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++) {
                    float dx = Mathf.Max(Mathf.Abs(x + .5f - half) - (half - radius), 0), dy = Mathf.Max(Mathf.Abs(y + .5f - half) - (half - radius), 0);
                    float d = Mathf.Sqrt(dx * dx + dy * dy) - radius;
                    px[y * size + x] = new Color32(255, 255, 255, (byte)(Mathf.Clamp01(.5f - d) * 255));
                }
            tex.SetPixels32(px);
            tex.Apply(false, true);
            float b = radius + 2;
            return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(.5f, .5f), 100, 0, SpriteMeshType.FullRect, new Vector4(b, b, b, b));
        }

        static Sprite MakeShadow(int size, float blur, float radius) {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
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

        // The game's UI shader brightens every image by the player's UI brightness and contrast,
        // and TextMeshPro's shader does not, so a light gray box would turn white behind gray
        // text. The boxes of the window use TextMeshPro's sprite shader, and keep their colors.
        static Material flat;
        static bool flatTried;

        internal static Material Flat {
            get {
                if (flat != null || flatTried) return flat;
                flatTried = true;
                var shader = Shader.Find("TextMeshPro/Sprite");
                if (shader == null) {
                    try { shader = TMP_Settings.defaultSpriteAsset?.material?.shader; } catch { }
                }
                if (shader != null) flat = new Material(shader) { name = HamWebFonts.Prefix + "flat" };
                return flat;
            }
        }

        internal static Image Paint(GameObject go) {
            var image = go.AddComponent<Image>();
            if (Flat != null) image.material = Flat;
            return image;
        }

        // ---- builders ----

        internal static RectTransform Node(string name, Transform parent) {
            var go = new GameObject(name, typeof(RectTransform));
            go.layer = parent.gameObject.layer;
            go.transform.SetParent(parent, false);
            return (RectTransform)go.transform;
        }

        internal static RectTransform Fill(this RectTransform rect, float left = 0, float top = 0, float right = 0, float bottom = 0) {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.pivot = new Vector2(.5f, .5f);
            rect.offsetMin = new Vector2(left, bottom);
            rect.offsetMax = new Vector2(-right, -top);
            return rect;
        }

        // A rectangle from the top left corner of its parent.
        internal static RectTransform Place(this RectTransform rect, float x, float y, float width, float height) {
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0, 1);
            rect.anchoredPosition = new Vector2(x, -y);
            rect.sizeDelta = new Vector2(width, height);
            return rect;
        }

        // A filled box; rounded when radius is above zero.
        internal static Image Box(Transform parent, string name, Color color, float radius = 0) {
            var image = Paint(Node(name, parent).gameObject);
            image.color = color;
            image.raycastTarget = false;
            if (radius > 0) Round(image, radius);
            return image;
        }

        internal static void Round(Image image, float radius) {
            image.sprite = RoundSprite;
            image.type = Image.Type.Sliced;
            // The sprite's corner is 12 pixels; a multiplier of 2 shows it as 6.
            image.pixelsPerUnitMultiplier = 12f / radius;
        }

        internal static VerticalLayoutGroup Column(Transform parent, string name, RectOffset padding = null, float spacing = 0) {
            var group = Node(name, parent).gameObject.AddComponent<VerticalLayoutGroup>();
            group.padding = padding ?? new RectOffset();
            group.spacing = spacing;
            group.childControlWidth = true;
            group.childControlHeight = true;
            group.childForceExpandWidth = true;
            group.childForceExpandHeight = false;
            return group;
        }

        internal static HorizontalLayoutGroup Row(Transform parent, string name, RectOffset padding = null, float spacing = 0) {
            var group = Node(name, parent).gameObject.AddComponent<HorizontalLayoutGroup>();
            group.padding = padding ?? new RectOffset();
            group.spacing = spacing;
            group.childControlWidth = true;
            group.childControlHeight = true;
            group.childForceExpandWidth = false;
            group.childForceExpandHeight = true;
            return group;
        }

        internal static LayoutElement Size(Component c, float width = -1, float height = -1, float flexWidth = -1, float flexHeight = -1) {
            var e = c.GetComponent<LayoutElement>() ?? c.gameObject.AddComponent<LayoutElement>();
            if (width >= 0) e.minWidth = e.preferredWidth = width;
            if (height >= 0) e.minHeight = e.preferredHeight = height;
            if (flexWidth >= 0) e.flexibleWidth = flexWidth;
            if (flexHeight >= 0) e.flexibleHeight = flexHeight;
            return e;
        }

        internal static void Space(Transform parent, float height) {
            Size(Node("Space", parent), height: height);
        }

        // Text in the page font. lineHeight is the height of a line as a multiple of the size,
        // like line-height on the web.
        internal static TextMeshProUGUI Text(Transform parent, string rich, float size, Color color, float lineHeight = 1.5f, TMP_FontAsset font = null) {
            var t = Node("Text", parent).gameObject.AddComponent<TextMeshProUGUI>();
            t.font = font ?? HamWebFonts.Sans;
            t.fontSize = size;
            t.color = color;
            t.richText = true;
            t.enableWordWrapping = true;
            t.overflowMode = TextOverflowModes.Overflow;
            t.raycastTarget = false;
            t.margin = Vector4.zero;
            t.lineSpacing = LineSpacing(t.font, lineHeight);
            t.text = rich;
            return t;
        }

        // TextMeshPro adds lineSpacing in hundredths of an em to the natural line height of the font.
        internal static float LineSpacing(TMP_FontAsset font, float lineHeight) {
            if (font == null || font.faceInfo.pointSize <= 0) return 0;
            float natural = font.faceInfo.lineHeight / font.faceInfo.pointSize;
            return (lineHeight - natural) * 100;
        }
    }
}
