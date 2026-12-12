using System;
using System.Collections.Generic;
using HamShared;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace HamSmartStorage {
    // Luminous warm stone-slate uGUI primitives and procedural anti-aliased sprites kept crisp
    // against both bright daylight maps and dark night/dungeon terrain, paired with Elin's native
    // ButtonGrid mold so item art, rarity borders, pixel attachments, stack text and notes remain authentic.
    internal static class Ui {
        // Natural muted walnut-ironstone game inventory palette (clear against night maps, low-chroma bronze accents)
        internal static readonly Color WindowBg = HexA("38322B", .985f);
        internal static readonly Color WindowRim = HexA("92826C", 1f);
        internal static readonly Color WindowOuterInk = HexA("120F0C", .92f);
        internal static readonly Color WindowSnapRim = HexA("6E8FA9", 1f);
        internal static readonly Color WindowInnerGlow = new Color(1f, .96f, .88f, .13f);
        internal static readonly Color HeaderBg = HexA("453E35", 1f);
        internal static readonly Color HeaderSnapBg = HexA("33414D", 1f);
        internal static readonly Color SidebarBg = HexA("2D2822", 1f);
        internal static readonly Color WellBg = HexA("201C18", 1f);
        internal static readonly Color WellRim = HexA("52483E", 1f);
        internal static readonly Color WellSnapRim = HexA("4E6D86", 1f);
        internal static readonly Color WellShiftRim = HexA("DFB35C", 1f);
        internal static readonly Color WellShiftGlow = HexA("DFB35C", .24f);
        internal static readonly Color GrooveDark = HexA("1A1612", .96f);
        internal static readonly Color GrooveLight = new Color(1f, .96f, .88f, .075f);
        internal static readonly Color Hairline = HexA("4B4238", 1f);
        internal static readonly Color SnapHairline = HexA("4A6780", 1f);
        internal static readonly Color InputBg = HexA("1C1915", 1f);
        internal static readonly Color InputRim = HexA("5A5045", 1f);
        internal static readonly Color SectionHeadBg = new Color(0f, 0f, 0f, 0f);
        internal static readonly Color SectionHeadHover = new Color(1f, .96f, .88f, .05f);
        internal static readonly Color SectionHeadRule = HexA("544A3E", .88f);
        internal static readonly Color SectionDropBg = HexA("523F21", .82f);
        internal static readonly Color SectionDropRim = HexA("E2B45A", .98f);
        internal static readonly Color GaugeTrack = HexA("4E453B", .95f);
        internal static readonly Color GaugeRim = HexA("231F1A", .95f);
        internal static readonly Color GaugeWarn = Hex("D88E46");
        internal static readonly Color ToastBg = HexA("231F1A", .96f);
        internal static readonly Color StripBg = HexA("362E24", .99f);
        internal static readonly Color StripRim = HexA("B98F47", .96f);

        // Flat, disciplined filter/sort sheet (no nested card stacks)
        internal static readonly Color PopoverBg = HexA("312C26", .99f);
        internal static readonly Color PopoverRim = HexA("857662", 1f);
        internal static readonly Color PopoverHeaderBg = HexA("2B2620", 1f);
        internal static readonly Color PopoverRule = HexA("473F35", .92f);
        internal static readonly Color PopoverRowHover = HexA("433C33", 1f);
        internal static readonly Color PopoverRowChecked = HexA("4A3D29", 1f);
        internal static readonly Color PopoverRowCheckedHover = HexA("564730", 1f);
        internal static readonly Color CheckOffBg = HexA("1E1B17", 1f);
        internal static readonly Color CheckOffRim = HexA("6B6052", 1f);
        internal static readonly Color CheckOnBg = HexA("C99B49", 1f);
        internal static readonly Color CheckOnRim = HexA("E8C882", 1f);
        internal static readonly Color CheckMark = HexA("1B150B", 1f);

        // Raised stone-bronze controls (multiplied with subtle vertical BtnFill gradient)
        internal static readonly Color BtnIdle = HexA("453E35", 1f);
        internal static readonly Color BtnHover = HexA("544B40", 1f);
        internal static readonly Color BtnPress = HexA("332E27", 1f);
        internal static readonly Color BtnRim = HexA("685D4F", 1f);
        internal static readonly Color BtnAccentIdle = HexA("5B4728", 1f);
        internal static readonly Color BtnAccentHover = HexA("6C5530", 1f);
        internal static readonly Color BtnAccentPress = HexA("47371F", 1f);
        internal static readonly Color BtnAccentRim = HexA("D3A452", 1f);
        internal static readonly Color TitleHoverBg = HexA("4E463B", .88f);
        internal static readonly Color CloseHover = HexA("75322E", 1f);
        internal static readonly Color ClosePress = HexA("8C3B36", 1f);

        // Recessed inventory grid cells (multiplied with subtle inset SlotFill bevel)
        internal static readonly Color SlotEmptyBg = HexA("27231E", 1f);
        internal static readonly Color SlotEmptyRim = HexA("383129", 1f);
        internal static readonly Color SlotBg = HexA("3A342C", 1f);
        internal static readonly Color SlotHover = HexA("4C443A", 1f);
        internal static readonly Color SlotPress = HexA("2D2822", 1f);
        internal static readonly Color SlotRim = HexA("584F43", 1f);
        internal static readonly Color SlotSnapBg = HexA("2C3843", 1f);
        internal static readonly Color SlotSnapHover = HexA("384654", 1f);
        internal static readonly Color SlotSnapRim = HexA("4D6A83", 1f);
        internal static readonly Color SlotBlockedBg = HexA("412C2B", 1f);
        internal static readonly Color SlotBlockedRim = HexA("8A504D", 1f);
        internal static readonly Color SlotSelectedBg = HexA("594526", 1f);
        internal static readonly Color SlotSelectedRim = HexA("E2B45A", 1f);

        // Restrained rarity borders with low-saturation wash
        internal static readonly Color RaritySuperiorBg = HexA("2D3D31", 1f);
        internal static readonly Color RaritySuperiorRim = HexA("66B27E", .95f);
        internal static readonly Color RarityLegendaryBg = HexA("2A3947", 1f);
        internal static readonly Color RarityLegendaryRim = HexA("69A3D6", .95f);
        internal static readonly Color RarityMythicalBg = HexA("382E46", 1f);
        internal static readonly Color RarityMythicalRim = HexA("A986D6", .95f);
        internal static readonly Color RarityArtifactBg = HexA("473923", 1f);
        internal static readonly Color RarityArtifactRim = HexA("DFB158", 1f);

        // Muted status text accents (no bullet dots)
        internal static readonly Color DotBlessed = Hex("98C9EC");
        internal static readonly Color DotCursed = Hex("DF94A9");
        internal static readonly Color DotUnidentified = Hex("E2BE74");
        internal static readonly Color DotRotting = Hex("C0B46B");
        internal static readonly Color DotImportant = Hex("E3A36B");
        internal static readonly Color DotSocketed = Hex("88C7A0");
        internal static readonly Color DotGene = Hex("BEA2E2");

        // Sidebar rows (beveled selection wash, no vertical accent strip)
        internal static readonly Color SideHover = new Color(1f, .96f, .88f, .055f);
        internal static readonly Color SideSelected = HexA("463E34", 1f);
        internal static readonly Color SideSelectedTop = HexA("6D6152", .78f);
        internal static readonly Color SideSnapSelected = HexA("314251", 1f);
        internal static readonly Color SideSnapTop = HexA("5A7C99", .78f);
        internal static readonly Color SideDropBg = HexA("5A4422", .96f);
        internal static readonly Color SideDropRim = HexA("E2B45A", 1f);

        // Warm parchment-ivory typography
        internal static readonly Color TextPrimary = Hex("F2ECE0");
        internal static readonly Color TextBody = Hex("E4DCCE");
        internal static readonly Color TextMuted = Hex("BFB4A2");
        internal static readonly Color TextSubtle = Hex("998E7E");
        internal static readonly Color Accent = Hex("D5A654");
        internal static readonly Color AccentText = Hex("F7E5BE");
        internal static readonly Color Good = Hex("86CF9B");
        internal static readonly Color Bad = Hex("DF8C86");
        internal static readonly Color Info = Hex("95C0E0");
        internal static readonly Color StarOn = Hex("DDB059");

        static bool loaded;
        static ButtonGrid gridMold;

        internal static Sprite Rect8;
        internal static Sprite Border8;
        internal static Sprite Rect6;
        internal static Sprite Border6;
        internal static Sprite Rect4;
        internal static Sprite Border4;
        internal static Sprite Border2;
        internal static Sprite PanelGrad;
        internal static Sprite BtnFill;
        internal static Sprite SlotFill;
        internal static Sprite SoftShadow;
        internal static Sprite SearchIcon;
        internal static Sprite CheckIcon;
        internal static Sprite ChevronIcon;
        internal static Sprite PencilIcon;
        internal static Sprite GearIcon;
        internal static Sprite ResizeGripIcon;

        static readonly List<UnityEngine.Object> ownedAssets = new List<UnityEngine.Object>();

        static Color Hex(string rgb) {
            ColorUtility.TryParseHtmlString("#" + rgb, out var color);
            return color;
        }

        static Color HexA(string rgb, float alpha) {
            var color = Hex(rgb);
            color.a = alpha;
            return color;
        }

        internal static void Load() {
            HamOptionsUi.Load();
            EnsureSprites();
            if (loaded) return;
            loaded = true;

            Plugin.Guard("inventory ButtonGrid mold", () => {
                string[] paths = {
                    "UI/Layer/LayerInventory/LayerInventoryGrid",
                    "UI/Layer/LayerInventoryGrid",
                    "UI/Layer/LayerInventory/LayerInventory",
                    "UI/Layer/LayerInventory"
                };
                foreach (string path in paths) {
                    var layer = Resources.Load<LayerInventory>(path);
                    if (!layer) continue;
                    var inv = layer.GetComponentInChildren<UIInventory>(true);
                    if (inv && inv.moldButtonGrid) { gridMold = inv.moldButtonGrid; break; }
                    var any = layer.GetComponentInChildren<ButtonGrid>(true);
                    if (any) { gridMold = any; break; }
                }
                if (!gridMold) gridMold = Resources.Load<ButtonGrid>("UI/Element/Grid/ButtonGrid");
            });

            RecordMoldFontSize();
            Plugin.Note("Storage UI ready: gridMold=" + (bool)gridMold);
        }

        static void EnsureSprites() {
            if (Rect8) return;
            // Tight, near-square silhouettes instead of bubbly rounded web cards/pills.
            Rect8 = MakeRoundedSprite("HamSS_R8", 2.2f, 0f);
            Border8 = MakeRoundedSprite("HamSS_B8", 2.2f, 1f);
            Rect6 = MakeRoundedSprite("HamSS_R6", 1.4f, 0f);
            Border6 = MakeRoundedSprite("HamSS_B6", 1.4f, 1f);
            Border2 = MakeRoundedSprite("HamSS_B6_2", 1.4f, 1.7f);
            Rect4 = MakeRoundedSprite("HamSS_R4", .8f, 0f);
            Border4 = MakeRoundedSprite("HamSS_B4", .8f, 1f);
            PanelGrad = MakeVerticalGradSprite("HamSS_Grad", 32, 255, 224, 0, 0);
            BtnFill = MakeVerticalGradSprite("HamSS_Btn", 20, 255, 226, 255, 206);
            SlotFill = MakeVerticalGradSprite("HamSS_Slot", 20, 228, 252, 198, 255);
            SoftShadow = MakeSoftShadowSprite("HamSS_Shadow", 14);
            SearchIcon = MakeSearchSprite("HamSS_Search", 16);
            CheckIcon = MakeCheckSprite("HamSS_Check", 14);
            ChevronIcon = MakeChevronSprite("HamSS_Chevron", 12);
            PencilIcon = MakePencilSprite("HamSS_Pencil", 14);
            GearIcon = MakeGearSprite("HamSS_Gear", 32);
            ResizeGripIcon = MakeResizeGripSprite("HamSS_Grip", 14);
        }

        static Sprite MakeVerticalGradSprite(string name, int height, byte topVal, byte botVal, byte topEdge, byte botEdge) {
            var tex = new Texture2D(4, height, TextureFormat.RGBA32, false);
            var pixels = new Color32[4 * height];
            for (int y = 0; y < height; y++) {
                float t = height > 1 ? (float)y / (height - 1) : 0f;
                byte v = (byte)Mathf.RoundToInt(Mathf.Lerp(botVal, topVal, t));
                if (y == 0 && botEdge > 0) v = botEdge;
                else if (y == height - 1 && topEdge > 0) v = topEdge;
                var c = new Color32(v, v, v, 255);
                for (int x = 0; x < 4; x++) pixels[y * 4 + x] = c;
            }
            tex.SetPixels32(pixels);
            return WrapSprite(tex, name, Vector4.zero);
        }

        static Sprite MakeSoftShadowSprite(string name, int blur) {
            int size = blur * 2 + 8;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            float half = size * .5f;
            float core = half - blur;
            var pixels = new Color32[size * size];
            for (int y = 0; y < size; y++) {
                float dy = Mathf.Max(Mathf.Abs((y + .5f) - half) - core, 0f);
                for (int x = 0; x < size; x++) {
                    float dx = Mathf.Max(Mathf.Abs((x + .5f) - half) - core, 0f);
                    float d = Mathf.Sqrt(dx * dx + dy * dy) / blur;
                    float fall = Mathf.Clamp01(1f - d);
                    float a = fall * fall * (3f - 2f * fall);
                    pixels[y * size + x] = new Color32(0, 0, 0, (byte)Mathf.RoundToInt(a * 170f));
                }
            }
            tex.SetPixels32(pixels);
            return WrapSprite(tex, name, new Vector4(blur + 2, blur + 2, blur + 2, blur + 2));
        }

        static Sprite WrapSprite(Texture2D tex, string name, Vector4 border) {
            tex.name = name;
            tex.filterMode = FilterMode.Bilinear;
            tex.wrapMode = TextureWrapMode.Clamp;
            tex.hideFlags = HideFlags.HideAndDontSave;
            tex.Apply(false, true);
            var sprite = border.sqrMagnitude > 0f
                ? Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(.5f, .5f), 100f, 0, SpriteMeshType.FullRect, border)
                : Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(.5f, .5f), 100f);
            sprite.name = name;
            sprite.hideFlags = HideFlags.HideAndDontSave;
            ownedAssets.Add(tex);
            ownedAssets.Add(sprite);
            return sprite;
        }

        static float SegDist(Vector2 p, Vector2 a, Vector2 b) {
            var ab = b - a;
            float lenSq = ab.sqrMagnitude;
            float t = lenSq > 1e-6f ? Mathf.Clamp01(Vector2.Dot(p - a, ab) / lenSq) : 0f;
            return Vector2.Distance(p, a + ab * t);
        }

        static Sprite MakeRoundedSprite(string name, float radius, float borderThickness) {
            int pad = Mathf.CeilToInt(Mathf.Max(radius, borderThickness)) + 2;
            int size = pad * 2 + 4;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            float half = size * .5f;
            float innerHalf = half - radius;
            var pixels = new Color32[size * size];
            for (int y = 0; y < size; y++) {
                float dy = Mathf.Abs((y + .5f) - half) - innerHalf;
                float cdy = Mathf.Max(dy, 0f);
                for (int x = 0; x < size; x++) {
                    float dx = Mathf.Abs((x + .5f) - half) - innerHalf;
                    float cdx = Mathf.Max(dx, 0f);
                    float dist = Mathf.Sqrt(cdx * cdx + cdy * cdy) + Mathf.Min(Mathf.Max(dx, dy), 0f) - radius;
                    float outer = Mathf.Clamp01(.5f - dist);
                    float a = borderThickness > 0f
                        ? Mathf.Clamp01(outer - Mathf.Clamp01(.5f - (dist + borderThickness)))
                        : outer;
                    pixels[y * size + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(a * 255f));
                }
            }
            tex.SetPixels32(pixels);
            return WrapSprite(tex, name, new Vector4(pad, pad, pad, pad));
        }

        static Sprite MakeSearchSprite(string name, int size) {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            var center = new Vector2(size * .42f, size * .58f);
            float radius = size * .26f;
            var hStart = new Vector2(size * .61f, size * .39f);
            var hEnd = new Vector2(size * .85f, size * .15f);
            var pixels = new Color32[size * size];
            for (int y = 0; y < size; y++) {
                for (int x = 0; x < size; x++) {
                    var p = new Vector2(x + .5f, y + .5f);
                    float d = Mathf.Min(Mathf.Abs(Vector2.Distance(p, center) - radius) - .70f, SegDist(p, hStart, hEnd) - .80f);
                    pixels[y * size + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(Mathf.Clamp01(.5f - d) * 255f));
                }
            }
            tex.SetPixels32(pixels);
            return WrapSprite(tex, name, Vector4.zero);
        }

        static Sprite MakeCheckSprite(string name, int size) {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            var p0 = new Vector2(size * .20f, size * .50f);
            var p1 = new Vector2(size * .42f, size * .26f);
            var p2 = new Vector2(size * .82f, size * .74f);
            var pixels = new Color32[size * size];
            for (int y = 0; y < size; y++) {
                for (int x = 0; x < size; x++) {
                    var p = new Vector2(x + .5f, y + .5f);
                    float d = Mathf.Min(SegDist(p, p0, p1), SegDist(p, p1, p2)) - .98f;
                    pixels[y * size + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(Mathf.Clamp01(.5f - d) * 255f));
                }
            }
            tex.SetPixels32(pixels);
            return WrapSprite(tex, name, Vector4.zero);
        }

        static Sprite MakeChevronSprite(string name, int size) {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            var p0 = new Vector2(size * .22f, size * .64f);
            var p1 = new Vector2(size * .50f, size * .34f);
            var p2 = new Vector2(size * .78f, size * .64f);
            var pixels = new Color32[size * size];
            for (int y = 0; y < size; y++) {
                for (int x = 0; x < size; x++) {
                    var p = new Vector2(x + .5f, y + .5f);
                    float d = Mathf.Min(SegDist(p, p0, p1), SegDist(p, p1, p2)) - .72f;
                    pixels[y * size + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(Mathf.Clamp01(.5f - d) * 255f));
                }
            }
            tex.SetPixels32(pixels);
            return WrapSprite(tex, name, Vector4.zero);
        }

        static Sprite MakePencilSprite(string name, int size) {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            var tip = new Vector2(size * .18f, size * .18f);
            var neck = new Vector2(size * .34f, size * .34f);
            var tail = new Vector2(size * .78f, size * .78f);
            var underL = new Vector2(size * .16f, size * .12f);
            var underR = new Vector2(size * .84f, size * .12f);
            var pixels = new Color32[size * size];
            for (int y = 0; y < size; y++) {
                for (int x = 0; x < size; x++) {
                    var p = new Vector2(x + .5f, y + .5f);
                    float shaft = SegDist(p, neck, tail) - 1.35f;
                    float point = SegDist(p, tip, neck) - Mathf.Lerp(.45f, 1.25f, Mathf.Clamp01(Vector2.Distance(p, tip) / Vector2.Distance(tip, neck)));
                    float baseLine = SegDist(p, underL, underR) - .48f;
                    float d = Mathf.Min(Mathf.Min(shaft, point), baseLine);
                    pixels[y * size + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(Mathf.Clamp01(.5f - d) * 255f));
                }
            }
            tex.SetPixels32(pixels);
            return WrapSprite(tex, name, Vector4.zero);
        }

        static Sprite MakeGearSprite(string name, int size) {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            var center = new Vector2(size * .5f, size * .5f);
            float baseR = size * .31f;
            float toothAmp = size * .115f;
            float holeR = size * .15f;
            float aa = Mathf.Max(.65f, size / 36f);
            var pixels = new Color32[size * size];
            for (int y = 0; y < size; y++) {
                for (int x = 0; x < size; x++) {
                    var p = new Vector2(x + .5f, y + .5f) - center;
                    float r = p.magnitude;
                    float ang = Mathf.Atan2(p.y, p.x);
                    float wave = Mathf.Clamp(Mathf.Cos(ang * 8f) * 2.2f, -1f, 1f) * .5f + .5f;
                    float outerR = baseR + wave * toothAmp;
                    float outerA = Mathf.Clamp01(.5f + (outerR - r) / aa);
                    float innerA = Mathf.Clamp01(.5f + (r - holeR) / aa);
                    float a = Mathf.Clamp01(outerA * innerA);
                    pixels[y * size + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(a * 255f));
                }
            }
            tex.SetPixels32(pixels);
            return WrapSprite(tex, name, Vector4.zero);
        }

        static Sprite MakeResizeGripSprite(string name, int size) {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            var pixels = new Color32[size * size];
            for (int y = 0; y < size; y++) {
                for (int x = 0; x < size; x++) {
                    var p = new Vector2(x + .5f, y + .5f);
                    float d1 = SegDist(p, new Vector2(size * .22f, size * .16f), new Vector2(size * .84f, size * .78f)) - .62f;
                    float d2 = SegDist(p, new Vector2(size * .54f, size * .16f), new Vector2(size * .84f, size * .46f)) - .62f;
                    float d = Mathf.Min(d1, d2);
                    pixels[y * size + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(Mathf.Clamp01(.5f - d) * 255f));
                }
            }
            tex.SetPixels32(pixels);
            return WrapSprite(tex, name, Vector4.zero);
        }

        static int moldMainFontSize = 11;

        internal static ButtonGrid GridMold => gridMold;
        internal static int MoldMainFontSize => moldMainFontSize;

        internal static void RecordMoldFontSize() {
            if (gridMold && gridMold.mainText && gridMold.mainText.fontSize > 0) {
                moldMainFontSize = gridMold.mainText.fontSize;
            }
        }

        internal static float ConfiguredSlotSize() {
            int preset = Plugin.Instance ? Mathf.Clamp(Plugin.Instance.SlotSize.Value, 0, 2) : 1;
            if (preset == 0) return 36f;
            if (preset == 2) return 44f;
            return 40f;
        }

        internal static Button IconButton(Transform parent, string name, float size, Sprite iconSprite, float iconSize, Color iconIdle, Color iconHover, Action onClick, bool framed = true) {
            var img = Box(parent, name, Color.white, framed ? BtnFill : Rect6);
            img.raycastTarget = true;
            img.rectTransform.sizeDelta = new Vector2(size, size);
            if (framed) Rim(img.transform, "Rim", BtnRim, Border6);
            var btn = img.gameObject.AddComponent<Button>();
            btn.targetGraphic = img;
            btn.transition = Selectable.Transition.ColorTint;
            btn.navigation = new Navigation { mode = Navigation.Mode.None };
            ApplyButtonColors(btn, framed ? BtnIdle : new Color(0f, 0f, 0f, 0f), BtnHover, BtnPress);
            if (onClick != null) btn.onClick.AddListener(() => Plugin.Guard("button " + name, onClick));
            var icon = Box(img.transform, "Icon", iconIdle, iconSprite);
            Pin(icon.rectTransform, new Vector2(.5f, .5f), new Vector2(.5f, .5f), new Vector2(.5f, .5f), Vector2.zero, new Vector2(iconSize, iconSize));
            var tint = img.gameObject.AddComponent<HoverTint>();
            tint.Graphic = icon;
            tint.Normal = iconIdle;
            tint.Hover = iconHover;
            return btn;
        }

        internal static Color CapacityBarColor(float ratio) {
            if (ratio >= .95f) return Bad;
            if (ratio >= .75f) return GaugeWarn;
            return Accent;
        }

        internal static RectTransform Node(string name, Transform parent) {
            return HamOptionsUi.Node(name, parent);
        }

        internal static void Pin(RectTransform rect, Vector2 anchorMin, Vector2 anchorMax, Vector2 pivot, Vector2 pos, Vector2 size) {
            rect.anchorMin = anchorMin;
            rect.anchorMax = anchorMax;
            rect.pivot = pivot;
            rect.anchoredPosition = pos;
            rect.sizeDelta = size;
        }

        internal static void TopLeft(RectTransform rect, float x, float y, float w, float h) {
            Pin(rect, new Vector2(0, 1), new Vector2(0, 1), new Vector2(0, 1), new Vector2(x, -y), new Vector2(w, h));
        }

        internal static void Inset(RectTransform rect, float left, float bottom, float right, float top) {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.pivot = new Vector2(.5f, .5f);
            rect.offsetMin = new Vector2(left, bottom);
            rect.offsetMax = new Vector2(-right, -top);
        }

        internal static Text Label(Transform parent, string text, int size, Color color, TextAnchor anchor = TextAnchor.MiddleLeft, bool wrap = false) {
            var label = Node("Text", parent).gameObject.AddComponent<Text>();
            label.font = HamOptionsUi.Font;
            label.fontSize = size;
            label.color = color;
            label.alignment = anchor;
            label.horizontalOverflow = wrap ? HorizontalWrapMode.Wrap : HorizontalWrapMode.Overflow;
            label.verticalOverflow = VerticalWrapMode.Overflow;
            label.raycastTarget = false;
            label.supportRichText = false;
            label.text = (text ?? "").Replace('·', '/');
            return label;
        }

        internal static Image Box(Transform parent, string name, Color color, Sprite sprite = null, bool fillCenter = true) {
            var image = Node(name, parent).gameObject.AddComponent<Image>();
            image.sprite = sprite;
            image.color = color;
            image.raycastTarget = false;
            if (sprite) {
                image.type = sprite.border.sqrMagnitude > 0 ? Image.Type.Sliced : Image.Type.Simple;
                image.fillCenter = fillCenter;
            }
            return image;
        }

        internal static Image Rim(Transform parent, string name, Color color, Sprite borderSprite) {
            var rim = Box(parent, name, color, borderSprite, false);
            Inset(rim.rectTransform, 0, 0, 0, 0);
            return rim;
        }

        internal static Image Panel(Transform parent, string name, Color fill, Color border, Sprite fillSprite, Sprite borderSprite, out Image rimOut) {
            var img = Box(parent, name, fill, fillSprite);
            rimOut = Rim(img.transform, "Rim", border, borderSprite);
            return img;
        }

        internal static void AddGrooveH(Transform parent, string name, float left, float right, float yFromTop) {
            var dark = Box(parent, name + "D", GrooveDark);
            dark.rectTransform.anchorMin = new Vector2(0, 1);
            dark.rectTransform.anchorMax = new Vector2(1, 1);
            dark.rectTransform.pivot = new Vector2(.5f, 1);
            dark.rectTransform.offsetMin = new Vector2(left, -(yFromTop + 1f));
            dark.rectTransform.offsetMax = new Vector2(-right, -yFromTop);

            var light = Box(parent, name + "L", GrooveLight);
            light.rectTransform.anchorMin = new Vector2(0, 1);
            light.rectTransform.anchorMax = new Vector2(1, 1);
            light.rectTransform.pivot = new Vector2(.5f, 1);
            light.rectTransform.offsetMin = new Vector2(left, -(yFromTop + 2f));
            light.rectTransform.offsetMax = new Vector2(-right, -(yFromTop + 1f));
        }

        internal static void AddGrooveV(Transform parent, string name, float xFromLeft, float top, float bottom) {
            var dark = Box(parent, name + "D", GrooveDark);
            dark.rectTransform.anchorMin = new Vector2(0, 0);
            dark.rectTransform.anchorMax = new Vector2(0, 1);
            dark.rectTransform.pivot = new Vector2(0, .5f);
            dark.rectTransform.offsetMin = new Vector2(xFromLeft, bottom);
            dark.rectTransform.offsetMax = new Vector2(xFromLeft + 1f, -top);

            var light = Box(parent, name + "L", GrooveLight);
            light.rectTransform.anchorMin = new Vector2(0, 0);
            light.rectTransform.anchorMax = new Vector2(0, 1);
            light.rectTransform.pivot = new Vector2(0, .5f);
            light.rectTransform.offsetMin = new Vector2(xFromLeft + 1f, bottom);
            light.rectTransform.offsetMax = new Vector2(xFromLeft + 2f, -top);
        }

        internal static void AddWindowShell(RectTransform panel, out Image rimOut, out Image innerGlowOut) {
            var shadow = Box(panel, "Shadow", Color.white, SoftShadow);
            Inset(shadow.rectTransform, -15f, -18f, -15f, -11f);
            shadow.transform.SetAsFirstSibling();

            var outer = Box(panel, "OuterInk", WindowOuterInk, Rect8);
            Inset(outer.rectTransform, -1f, -1f, -1f, -1f);
            outer.transform.SetSiblingIndex(1);

            var body = Box(panel, "Body", WindowBg, PanelGrad);
            body.raycastTarget = true;
            Inset(body.rectTransform, 0, 0, 0, 0);
            body.transform.SetSiblingIndex(2);

            innerGlowOut = Rim(panel, "InnerGlow", WindowInnerGlow, Border8);
            Inset(innerGlowOut.rectTransform, 1f, 1f, 1f, 1f);
            rimOut = Rim(panel, "WindowRim", WindowRim, Border8);
        }

        internal static Button ChipButton(Transform parent, string name, string text, float width, float height, bool active, Action onClick, out Text label, out Image rim, bool fixedWidth = false) {
            var img = Box(parent, name, Color.white, BtnFill);
            img.raycastTarget = true;
            img.rectTransform.sizeDelta = new Vector2(width, height);
            rim = Rim(img.transform, "Rim", active ? BtnAccentRim : BtnRim, Border6);

            var btn = img.gameObject.AddComponent<Button>();
            btn.targetGraphic = img;
            btn.transition = Selectable.Transition.ColorTint;
            btn.navigation = new Navigation { mode = Navigation.Mode.None };
            ApplyButtonColors(btn, active ? BtnAccentIdle : BtnIdle, active ? BtnAccentHover : BtnHover, active ? BtnAccentPress : BtnPress);
            if (onClick != null) btn.onClick.AddListener(() => Plugin.Guard("button " + name, onClick));

            label = Label(img.transform, text, 11, active ? AccentText : TextBody, TextAnchor.MiddleCenter);
            label.fontStyle = active ? FontStyle.Bold : FontStyle.Normal;
            Inset(label.rectTransform, 6f, 0f, 6f, 0f);
            if (fixedWidth) HamOptionsUi.Fit(label, width - 12f, 9);
            else SizeChip(img.rectTransform, label, width);
            return btn;
        }

        internal static float WidthOf(Component c) {
            return ((RectTransform)c.transform).sizeDelta.x;
        }

        // A button is as wide as its word. The width a caller passes is the least it may be: a fixed
        // width fits the Korean word and cut "Gruppieren" down to "Grupp..".
        const float ChipMaxWidth = 132f;

        static void SizeChip(RectTransform rect, Text label, float minWidth) {
            float w = Mathf.Clamp(Mathf.Ceil(label.preferredWidth) + 18f, minWidth, Mathf.Max(minWidth, ChipMaxWidth));
            rect.sizeDelta = new Vector2(w, rect.sizeDelta.y);
            HamOptionsUi.Fit(label, w - 12f, 9);
        }

        internal static Button DropdownButton(Transform parent, string name, string text, float width, float height, Action onClick, out Text label, out Image rim, out Image chevron) {
            var img = Box(parent, name, Color.white, BtnFill);
            img.raycastTarget = true;
            img.rectTransform.sizeDelta = new Vector2(width, height);
            rim = Rim(img.transform, "Rim", BtnRim, Border6);

            var btn = img.gameObject.AddComponent<Button>();
            btn.targetGraphic = img;
            btn.transition = Selectable.Transition.ColorTint;
            btn.navigation = new Navigation { mode = Navigation.Mode.None };
            ApplyButtonColors(btn, BtnIdle, BtnHover, BtnPress);
            if (onClick != null) btn.onClick.AddListener(() => Plugin.Guard("dropdown " + name, onClick));

            label = Label(img.transform, text, 11, TextBody, TextAnchor.MiddleLeft);
            Inset(label.rectTransform, 8f, 0f, 18f, 0f);

            chevron = Box(img.transform, "Chevron", TextMuted, ChevronIcon);
            Pin(chevron.rectTransform, new Vector2(1, .5f), new Vector2(1, .5f), new Vector2(.5f, .5f), new Vector2(-10f, 0f), new Vector2(9f, 9f));
            return btn;
        }

        internal static void RestyleChip(Button btn, Text label, Image rim, string text, bool active) {
            if (!btn || !label) return;
            ApplyButtonColors(btn, active ? BtnAccentIdle : BtnIdle, active ? BtnAccentHover : BtnHover, active ? BtnAccentPress : BtnPress);
            if (rim) rim.color = active ? BtnAccentRim : BtnRim;
            label.fontSize = 11;
            label.fontStyle = active ? FontStyle.Bold : FontStyle.Normal;
            label.color = active ? AccentText : TextBody;
            label.text = (text ?? "").Replace('·', '/');
            // Bold text is wider, so the width is measured with the bold style whichever state the
            // button is in: a button that grew when it was switched on pushed its neighbours aside.
            label.fontStyle = FontStyle.Bold;
            float w = Mathf.Clamp(Mathf.Ceil(label.preferredWidth) + 18f, 40f, ChipMaxWidth);
            label.fontStyle = active ? FontStyle.Bold : FontStyle.Normal;
            var rt = (RectTransform)btn.transform;
            rt.sizeDelta = new Vector2(w, rt.sizeDelta.y);
            HamOptionsUi.Fit(label, Mathf.Max(20f, w - 12f), 9);
        }

        internal static float RestyleDropdown(Button btn, Text label, Image rim, Image chevron, string text, bool active, bool open, float minW, float maxW) {
            if (!btn || !label) return minW;
            bool lit = active || open;
            ApplyButtonColors(btn, active ? BtnAccentIdle : (open ? BtnHover : BtnIdle), active ? BtnAccentHover : BtnHover, active ? BtnAccentPress : BtnPress);
            if (rim) rim.color = lit ? BtnAccentRim : BtnRim;
            label.fontSize = 11;
            label.fontStyle = active ? FontStyle.Bold : FontStyle.Normal;
            label.color = active ? AccentText : TextBody;
            label.text = (text ?? "").Replace('·', '/');
            float w = Mathf.Clamp(Mathf.Ceil(label.preferredWidth) + 26f, minW, maxW);
            var rt = (RectTransform)btn.transform;
            rt.sizeDelta = new Vector2(w, rt.sizeDelta.y);
            HamOptionsUi.Fit(label, Mathf.Max(20f, w - 24f), 9);
            if (chevron) {
                chevron.color = lit ? AccentText : TextMuted;
                chevron.rectTransform.localScale = new Vector3(1f, open ? -1f : 1f, 1f);
            }
            return w;
        }

        internal static Button CloseButton(Transform parent, float size, Action onClick) {
            var img = Box(parent, "Close", Color.white, BtnFill);
            img.raycastTarget = true;
            img.rectTransform.sizeDelta = new Vector2(size, size);
            Rim(img.transform, "Rim", BtnRim, Border6);
            var btn = img.gameObject.AddComponent<Button>();
            btn.targetGraphic = img;
            btn.transition = Selectable.Transition.ColorTint;
            btn.navigation = new Navigation { mode = Navigation.Mode.None };
            ApplyButtonColors(btn, BtnIdle, CloseHover, ClosePress);
            if (onClick != null) btn.onClick.AddListener(() => Plugin.Guard("close", onClick));

            var label = Label(img.transform, "×", 16, TextBody, TextAnchor.MiddleCenter);
            Inset(label.rectTransform, 0f, 1f, 0f, 0f);
            var ev = img.gameObject.AddComponent<HoverTint>();
            ev.Graphic = label;
            ev.Normal = TextBody;
            ev.Hover = Color.white;
            return btn;
        }

        internal static void ApplyButtonColors(Selectable selectable, Color normal, Color hover, Color press, bool keepDisabledAlpha = false) {
            var colors = selectable.colors;
            colors.normalColor = normal;
            colors.highlightedColor = hover;
            colors.pressedColor = press;
            colors.selectedColor = normal;
            colors.disabledColor = keepDisabledAlpha ? normal : new Color(normal.r, normal.g, normal.b, normal.a * .55f);
            colors.colorMultiplier = 1f;
            colors.fadeDuration = .04f;
            selectable.colors = colors;
        }

        internal static void GetSlotPalette(StorageEntry entry, bool expandedLead, out Color bg, out Color hover, out Color rim) {
            if (expandedLead) {
                bg = SlotSelectedBg;
                hover = BtnAccentHover;
                rim = SlotSelectedRim;
                return;
            }
            if (entry != null && !entry.IsSnapshot && entry.Box != null && !entry.Box.Ready) {
                bg = SlotBlockedBg;
                hover = HexA("573B3A", 1f);
                rim = SlotBlockedRim;
                return;
            }
            bool showRarity = entry != null && entry.IsIdentified && entry.Quality >= (int)Rarity.Superior
                && (entry.IsSnapshot || (entry.Thing != null && entry.Thing.IsEquipmentOrRangedOrAmmo));
            if (showRarity) {
                if (entry.Quality >= (int)Rarity.Artifact) { bg = RarityArtifactBg; hover = Lift(bg, .09f); rim = RarityArtifactRim; return; }
                if (entry.Quality >= (int)Rarity.Mythical) { bg = RarityMythicalBg; hover = Lift(bg, .09f); rim = RarityMythicalRim; return; }
                if (entry.Quality >= (int)Rarity.Legendary) { bg = RarityLegendaryBg; hover = Lift(bg, .09f); rim = RarityLegendaryRim; return; }
                bg = RaritySuperiorBg; hover = Lift(bg, .09f); rim = RaritySuperiorRim; return;
            }
            if (entry != null && entry.IsSnapshot) {
                bg = SlotSnapBg;
                hover = SlotSnapHover;
                rim = SlotSnapRim;
                return;
            }
            bg = SlotBg;
            hover = SlotHover;
            rim = SlotRim;
        }

        internal static Color StatusDotColor(StatusFilter status) {
            switch (status) {
                case StatusFilter.Blessed: return DotBlessed;
                case StatusFilter.Cursed: return DotCursed;
                case StatusFilter.Unidentified: return DotUnidentified;
                case StatusFilter.Rotting: return DotRotting;
                case StatusFilter.Important: return DotImportant;
                case StatusFilter.Socketed: return DotSocketed;
                case StatusFilter.Gene: return DotGene;
                default: return TextMuted;
            }
        }

        internal static Color EffectGroupColor(EffectGroup group) {
            switch (group) {
                case EffectGroup.Attribute: return Accent;
                case EffectGroup.Combat: return Bad;
                case EffectGroup.Resist: return DotBlessed;
                case EffectGroup.Skill: return DotSocketed;
                case EffectGroup.Food: return DotImportant;
                case EffectGroup.Enchant: return DotGene;
                default: return TextMuted;
            }
        }

        static Color Lift(Color c, float amount) {
            return new Color(Mathf.Clamp01(c.r + amount), Mathf.Clamp01(c.g + amount), Mathf.Clamp01(c.b + amount), c.a);
        }

        internal static ScrollRect MakeScroll(Transform parent, string name, bool vertical, bool horizontal, float barGap, out RectTransform viewport, out RectTransform content) {
            var root = Node(name, parent);
            Inset(root, 0, 0, 0, 0);

            viewport = Node("Viewport", root);
            Inset(viewport, 0, horizontal ? barGap : 0, vertical ? barGap : 0, 0);
            viewport.gameObject.AddComponent<RectMask2D>();
            var catcher = viewport.gameObject.AddComponent<Image>();
            catcher.color = new Color(0, 0, 0, 0);
            catcher.raycastTarget = true;

            content = Node("Content", viewport);
            if (vertical && !horizontal) {
                Pin(content, new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, 1), Vector2.zero, Vector2.zero);
            } else {
                Pin(content, new Vector2(0, 0), new Vector2(0, 1), new Vector2(0, .5f), Vector2.zero, Vector2.zero);
            }

            var scroll = root.gameObject.AddComponent<WheelScrollRect>();
            scroll.viewport = viewport;
            scroll.content = content;
            scroll.vertical = vertical;
            scroll.horizontal = horizontal;
            scroll.movementType = ScrollRect.MovementType.Clamped;
            scroll.inertia = false;
            scroll.scrollSensitivity = 42f;

            if (vertical && barGap > 0f) {
                float w = Mathf.Max(4f, barGap - 2f);
                var track = Box(root, "VBar", new Color(1f, 1f, 1f, .07f), Rect4);
                track.raycastTarget = true;
                Pin(track.rectTransform, new Vector2(1, 0), new Vector2(1, 1), new Vector2(1, .5f), Vector2.zero, new Vector2(w, 0));
                var area = Node("Area", track.transform);
                Inset(area, 0, 1, 0, 1);
                var handle = Box(area, "Handle", new Color(.84f, .78f, .70f, .42f), Rect4);
                handle.raycastTarget = true;
                Inset(handle.rectTransform, 0, 0, 0, 0);
                var bar = track.gameObject.AddComponent<Scrollbar>();
                bar.direction = Scrollbar.Direction.BottomToTop;
                bar.handleRect = handle.rectTransform;
                bar.targetGraphic = handle;
                ApplyButtonColors(bar, new Color(.84f, .78f, .70f, .42f), new Color(.92f, .86f, .77f, .62f), new Color(.94f, .76f, .44f, .82f));
                scroll.verticalScrollbar = bar;
                scroll.verticalScrollbarVisibility = ScrollRect.ScrollbarVisibility.AutoHide;
            }
            if (horizontal && barGap > 0f) {
                float h = Mathf.Max(4f, barGap - 2f);
                var track = Box(root, "HBar", new Color(1f, 1f, 1f, .07f), Rect4);
                track.raycastTarget = true;
                Pin(track.rectTransform, new Vector2(0, 0), new Vector2(1, 0), new Vector2(.5f, 0), Vector2.zero, new Vector2(0, h));
                var area = Node("Area", track.transform);
                Inset(area, 1, 0, 1, 0);
                var handle = Box(area, "Handle", new Color(.84f, .78f, .70f, .42f), Rect4);
                handle.raycastTarget = true;
                Inset(handle.rectTransform, 0, 0, 0, 0);
                var bar = track.gameObject.AddComponent<Scrollbar>();
                bar.direction = Scrollbar.Direction.LeftToRight;
                bar.handleRect = handle.rectTransform;
                bar.targetGraphic = handle;
                ApplyButtonColors(bar, new Color(.84f, .78f, .70f, .42f), new Color(.92f, .86f, .77f, .62f), new Color(.94f, .76f, .44f, .82f));
                scroll.horizontalScrollbar = bar;
                scroll.horizontalScrollbarVisibility = ScrollRect.ScrollbarVisibility.AutoHide;
            }
            return scroll;
        }

        // RenderRow.SetImage moves the pivot of the image to the pivot of the sprite on the map, which
        // slid every icon drawn after it was placed away from its spot. An icon placed with PinIcon is
        // laid out again after each draw, and any other image gets its pivot back.
        internal static void DrawThingIcon(Image icon, Thing thing) {
            if (!icon || thing == null) return;
            Vector2 pivot = icon.rectTransform.pivot;
            DrawThingIconRaw(icon, thing);
            Settle(icon, pivot);
        }

        internal static void DrawRenderRowIcon(Image icon, RenderRow row, int tint) {
            if (!icon || row == null) return;
            Vector2 pivot = icon.rectTransform.pivot;
            DrawRenderRowIconRaw(icon, row, tint);
            Settle(icon, pivot);
        }

        internal static void DrawCardRowIcon(Image icon, string cardId, int matId = -1) {
            if (!icon || string.IsNullOrEmpty(cardId)) return;
            Vector2 pivot = icon.rectTransform.pivot;
            DrawCardRowIconRaw(icon, cardId, matId);
            Settle(icon, pivot);
        }

        static void Settle(Image icon, Vector2 pivot) {
            var spot = icon.GetComponent<IconSpot>();
            if (spot) ApplyIconSpot(icon, spot);
            else icon.rectTransform.pivot = pivot;
        }

        // Puts an icon of the game in a square of the given size around center. The sprites of the game
        // are whole map tiles with the object in a part of them: a chest fills a quarter of its tile, so
        // a tile scaled into a row left a speck. The icon is laid out by the part that is drawn instead.
        internal static void PinIcon(Image icon, Vector2 anchor, Vector2 center, float size) {
            var spot = icon.GetComponent<IconSpot>();
            if (!spot) spot = icon.gameObject.AddComponent<IconSpot>();
            spot.Center = center;
            spot.Size = size;
            var rect = icon.rectTransform;
            rect.anchorMin = anchor;
            rect.anchorMax = anchor;
            ApplyIconSpot(icon, spot);
        }

        static void ApplyIconSpot(Image icon, IconSpot spot) {
            var rect = icon.rectTransform;
            var sprite = icon.sprite;
            if (!sprite) {
                rect.pivot = new Vector2(.5f, .5f);
                rect.sizeDelta = new Vector2(spot.Size, spot.Size);
                rect.anchoredPosition = spot.Center;
                return;
            }
            Rect drawn = DrawnPart(sprite);
            Vector2 px = sprite.rect.size;
            float longest = Mathf.Max(1f, Mathf.Max(drawn.width * px.x, drawn.height * px.y));
            // Never much larger than the game draws it: a small item blown up to the square is a blur.
            float scale = Mathf.Min(1.25f, spot.Size / longest);
            icon.preserveAspect = false;
            rect.pivot = drawn.center;
            rect.sizeDelta = px * scale;
            rect.anchoredPosition = spot.Center;
        }

        static readonly Dictionary<int, Rect> drawnParts = new Dictionary<int, Rect>();

        // The part of a sprite that has pixels, as fractions of its rectangle. The textures of the game
        // cannot be read, so the rectangle is copied through a render texture once per sprite.
        static Rect DrawnPart(Sprite sprite) {
            int id = sprite.GetInstanceID();
            if (drawnParts.TryGetValue(id, out var known)) return known;
            var part = new Rect(0f, 0f, 1f, 1f);
            RenderTexture target = null;
            Texture2D copy = null;
            var active = RenderTexture.active;
            try {
                var tex = sprite.texture;
                Rect r = sprite.textureRect;
                int w = Mathf.RoundToInt(r.width), h = Mathf.RoundToInt(r.height);
                if (tex && w > 0 && h > 0 && w <= 512 && h <= 512) {
                    target = RenderTexture.GetTemporary(w, h, 0, RenderTextureFormat.ARGB32);
                    Graphics.Blit(tex, target, new Vector2(r.width / tex.width, r.height / tex.height), new Vector2(r.x / tex.width, r.y / tex.height));
                    RenderTexture.active = target;
                    copy = new Texture2D(w, h, TextureFormat.RGBA32, false);
                    copy.ReadPixels(new Rect(0, 0, w, h), 0, 0);
                    var pixels = copy.GetPixels32();
                    int minX = w, minY = h, maxX = -1, maxY = -1;
                    for (int y = 0; y < h; y++) {
                        int line = y * w;
                        for (int x = 0; x < w; x++) {
                            if (pixels[line + x].a < 32) continue;
                            if (x < minX) minX = x;
                            if (x > maxX) maxX = x;
                            if (y < minY) minY = y;
                            if (y > maxY) maxY = y;
                        }
                    }
                    if (maxX >= minX && maxY >= minY) {
                        part = new Rect(minX / (float)w, minY / (float)h, (maxX - minX + 1) / (float)w, (maxY - minY + 1) / (float)h);
                    }
                }
            } catch (Exception e) {
                Plugin.Warn("Icon bounds: " + e.Message);
            } finally {
                RenderTexture.active = active;
                if (target) RenderTexture.ReleaseTemporary(target);
                if (copy) UnityEngine.Object.Destroy(copy);
            }
            if (drawnParts.Count > 4096) drawnParts.Clear();
            drawnParts[id] = part;
            return part;
        }

        static void DrawThingIconRaw(Image icon, Thing thing) {
            Plugin.Guard("thing icon", () => {
                var row = thing.sourceRenderCard;
                if (row != null) {
                    row.SetImage(icon, thing.GetSprite(), thing.colorInt, false, 0, 0, thing);
                    icon.material = EClass.core.refs.matUIObj;
                } else {
                    icon.sprite = thing.GetSprite();
                    icon.color = Color.white;
                }
                icon.type = Image.Type.Simple;
                icon.preserveAspect = true;
            });
        }

        static void DrawRenderRowIconRaw(Image icon, RenderRow row, int tint) {
            Plugin.Guard("row icon", () => {
                row.SetImage(icon, null, tint, false, 0, 0, null);
                icon.material = EClass.core.refs.matUIObj;
                icon.type = Image.Type.Simple;
                icon.preserveAspect = true;
            });
        }

        static void DrawCardRowIconRaw(Image icon, string cardId, int matId = -1) {
            Plugin.Guard("card icon", () => {
                if (!EClass.sources.cards.map.TryGetValue(cardId, out var row)) return;
                var mat = matId >= 0 ? (EClass.sources.materials.map.TryGetValue(matId) ?? row.DefaultMaterial) : row.DefaultMaterial;
                row.SetImage(icon, null, row.GetColorInt(mat), false, 0, 0, null);
                icon.material = EClass.core.refs.matUIObj;
                icon.type = Image.Type.Simple;
                icon.preserveAspect = true;
            });
        }

        internal static void WriteSnapshotNote(UINote n, StorageEntry entry, int bundleCount) {
            n.Clear();
            n.AddHeader(entry.Name);
            n.AddText("NoteText_topic", StorageText.T("위치: {0} / {1}", entry.ZoneName, entry.ContainerName));
            if (bundleCount > 1)
                n.AddText("NoteText_small", StorageText.T("{0}묶음 (클릭해서 펼치기)", bundleCount));
            string meta = StorageText.T("수량: {0}", entry.Num);
            if (entry.Charges > 0) meta += " / " + StorageText.T("충전: {0}", entry.Charges);
            if (entry.UnitPrice > 0) meta += " / " + StorageText.T("가치: {0}", entry.UnitPrice);
            n.AddText("NoteText_small", meta);
            if (entry.Snap != null && entry.Snap.ElementLines != null && entry.Snap.ElementLines.Count > 0) {
                n.Space(4);
                foreach (string line in entry.Snap.ElementLines) n.AddText("NoteText_small", line);
            }
            n.Space(4);
            n.AddText("NoteText_small", StorageText.T("다른 거점의 기록이다. 여기서는 볼 수만 있다."));
            n.Build();
        }

        internal static void HideTooltip() {
            if (TooltipManager.Instance) TooltipManager.Instance.HideTooltips(true);
        }
    }

    // Satisfies DragItemCard.DragInfo.list so vanilla InvOwner equip/unequip paths never hit null.
    internal sealed class StorageSlotList : BaseList {
        public override void Redraw() {
            StorageWindow.ScheduleRefresh();
        }
    }

    // InvOwner wrapper giving live Smart Storage slots authentic vanilla container Shift-hover focus,
    // Shift+click / Shift+drag-sweep (and right-drag-sweep), Ctrl+click split menu and Alt+click drop.
    internal sealed class StorageBoxInvOwner : InvOwner {
        internal readonly StorageBox Box;

        internal StorageBoxInvOwner(StorageBox box) : base(box.Owner, box.Backing) {
            Box = box;
            Init();
        }

        internal InvOwner FindShiftDest(Thing thing) {
            if (thing == null || thing.isDestroyed) return null;
            return LayerInventory.GetTopLayer(thing, true, this)?.Inv;
        }

        public override bool CanShiftClick(ButtonGrid b, bool rightMouse = false) {
            if (!EInput.isShiftDown && !rightMouse) return false;
            var win = StorageWindow.Instance;
            if (!win || !win.IsLiveDirect || Box == null || !Box.Ready || win.HasOpenPopover) return false;
            if (EClass.pc == null || !EClass.pc.HasNoGoal || Container == null || Container.isNPCProperty) return false;
            var thing = b && b.card != null ? b.card.Thing : null;
            if (thing == null || thing.isDestroyed || thing.Num <= 0 || !ReferenceEquals(thing.parent, Box.Backing)) return false;
            if (thing.trait.IsContainer && thing.things != null && thing.things.Count > 0) return false;
            if (!AllowHold(thing)) return false;
            if (rightMouse) return EClass.pc.things.GetDest(thing, true).IsValid;
            var dest = FindShiftDest(thing);
            if (dest != null) {
                if (EInput.isShiftDown) LayerInventory.highlightInv = dest;
                return true;
            }
            return EClass.pc.things.GetDest(thing, true).IsValid;
        }

        public override void OnShiftClick(ButtonGrid b, bool rightMouse = false) {
            if (StorageWindow.Instance) {
                Plugin.Guard("shift withdraw", () => StorageWindow.Instance.HandleShiftWithdrawSlot(Box, b, rightMouse));
            }
        }

        public override bool CanCtrlClick(ButtonGrid b) {
            var win = StorageWindow.Instance;
            if (!EInput.isCtrlDown || !win || !win.IsLiveDirect || Box == null || !Box.Ready || win.HasOpenPopover) return false;
            return EClass.pc != null && EClass.pc.HasNoGoal && Container != null && !Container.isNPCProperty && b && b.card != null && b.card.Num > 1;
        }

        public override void OnCtrlClick(ButtonGrid button) {
            if (button && button.card != null && button.card.Thing != null && button.card.Num > 1) {
                button.card.Thing.ShowSplitMenu(button);
            }
        }

        public override bool CanAltClick(ButtonGrid b) {
            var win = StorageWindow.Instance;
            if (!EInput.isAltDown || !win || !win.IsLiveDirect || Box == null || !Box.Ready || win.HasOpenPopover) return false;
            if (EClass.pc == null || !EClass.pc.HasNoGoal || Container == null || Container.isNPCProperty) return false;
            var thing = b && b.card != null ? b.card.Thing : null;
            return thing != null && !thing.isDestroyed && !thing.c_isImportant && AllowDrop(thing);
        }

        public override void OnAltClick(ButtonGrid button) {
            var thing = button && button.card != null ? button.card.Thing : null;
            if (thing == null || thing.isDestroyed || thing.c_isImportant) return;
            EClass.pc.DropThing(thing);
            StorageTransfer.MarkDirty(Box.Backing);
            StorageWindow.ScheduleRefresh();
        }
    }

    // Repositions the window by dragging the empty header surface.
    internal sealed class WindowDragHandle : MonoBehaviour, IBeginDragHandler, IDragHandler {
        internal RectTransform Target;
        Vector2 startTargetPos;
        Vector2 startPointerLocal;

        public void OnBeginDrag(PointerEventData eventData) {
            if (eventData.button != PointerEventData.InputButton.Left || !Target) return;
            var parent = Target.parent as RectTransform;
            if (!parent) return;
            startTargetPos = Target.anchoredPosition;
            RectTransformUtility.ScreenPointToLocalPointInRectangle(parent, eventData.position, eventData.pressEventCamera, out startPointerLocal);
        }

        public void OnDrag(PointerEventData eventData) {
            if (eventData.button != PointerEventData.InputButton.Left || !Target) return;
            var parent = Target.parent as RectTransform;
            if (!parent) return;
            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(parent, eventData.position, eventData.pressEventCamera, out var current)) return;
            Vector2 next = startTargetPos + (current - startPointerLocal);
            float maxX = Mathf.Max(0f, (parent.rect.width - Target.sizeDelta.x) * .5f - 8f);
            float maxY = Mathf.Max(0f, (parent.rect.height - Target.sizeDelta.y) * .5f - 8f);
            Target.anchoredPosition = new Vector2(Mathf.Clamp(next.x, -maxX, maxX), Mathf.Clamp(next.y, -maxY, maxY));
        }
    }

    // Resizes the window smoothly from any corner or edge while anchoring the opposite side in place.
    internal sealed class WindowResizeHandle : MonoBehaviour, IBeginDragHandler, IDragHandler, IEndDragHandler, IPointerEnterHandler, IPointerExitHandler {
        internal RectTransform Target;
        internal int DirX;
        internal int DirY;
        internal Func<Vector2> GetMinSize;
        internal Action<float, float> OnResized;
        internal Action OnFinished;
        internal Graphic GripVisual;
        Vector2 startPos;
        Vector2 startSize;
        Vector2 startPointer;
        bool dragging;

        public void OnBeginDrag(PointerEventData eventData) {
            if (eventData.button != PointerEventData.InputButton.Left || !Target) return;
            var parent = Target.parent as RectTransform;
            if (!parent) return;
            dragging = true;
            startPos = Target.anchoredPosition;
            startSize = Target.sizeDelta;
            RectTransformUtility.ScreenPointToLocalPointInRectangle(parent, eventData.position, eventData.pressEventCamera, out startPointer);
            if (GripVisual) GripVisual.color = Ui.Accent;
        }

        public void OnDrag(PointerEventData eventData) {
            if (!dragging || !Target) return;
            var parent = Target.parent as RectTransform;
            if (!parent) return;
            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(parent, eventData.position, eventData.pressEventCamera, out var current)) return;

            Vector2 delta = current - startPointer;
            Vector2 min = GetMinSize != null ? GetMinSize() : new Vector2(520f, 340f);
            float halfW = parent.rect.width * .5f - 10f;
            float halfH = parent.rect.height * .5f - 10f;

            float newW = startSize.x;
            float newH = startSize.y;
            if (DirX != 0) {
                float fixedEdge = startPos.x - DirX * startSize.x * .5f;
                float maxW = DirX > 0 ? (halfW - fixedEdge) : (fixedEdge + halfW);
                newW = Mathf.Round(Mathf.Clamp(startSize.x + delta.x * DirX, min.x, Mathf.Max(min.x, maxW)));
            }
            if (DirY != 0) {
                float fixedEdge = startPos.y - DirY * startSize.y * .5f;
                float maxH = DirY > 0 ? (halfH - fixedEdge) : (fixedEdge + halfH);
                newH = Mathf.Round(Mathf.Clamp(startSize.y + delta.y * DirY, min.y, Mathf.Max(min.y, maxH)));
            }

            float posX = startPos.x + (newW - startSize.x) * DirX * .5f;
            float posY = startPos.y + (newH - startSize.y) * DirY * .5f;
            Target.anchoredPosition = new Vector2(posX, posY);
            Target.sizeDelta = new Vector2(newW, newH);
            if (OnResized != null) Plugin.Guard("resize window", () => OnResized(newW, newH));
        }

        public void OnEndDrag(PointerEventData eventData) {
            if (!dragging) return;
            dragging = false;
            if (GripVisual) GripVisual.color = Ui.TextSubtle;
            if (OnFinished != null) Plugin.Guard("finish resize", OnFinished);
        }

        public void OnPointerEnter(PointerEventData eventData) {
            if (GripVisual) GripVisual.color = Ui.Accent;
        }

        public void OnPointerExit(PointerEventData eventData) {
            if (!dragging && GripVisual) GripVisual.color = Ui.TextSubtle;
        }
    }

    internal sealed class HoverTint : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler {
        internal Graphic Graphic;
        internal Color Normal;
        internal Color Hover;
        public void OnPointerEnter(PointerEventData eventData) { if (Graphic) Graphic.color = Hover; }
        public void OnPointerExit(PointerEventData eventData) { if (Graphic) Graphic.color = Normal; }
    }

    // Hover affordance and click trigger for inline-renaming the active container title.
    internal sealed class TitleClickTrigger : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler, IPointerClickHandler {
        internal Image PillBg;
        internal Image Pencil;
        internal bool Editable;
        internal Action OnEdit;

        internal void ApplyIdle() {
            if (PillBg) PillBg.color = new Color(0f, 0f, 0f, 0f);
            if (Pencil) Pencil.color = Ui.TextMuted;
        }

        public void OnPointerEnter(PointerEventData eventData) {
            if (!Editable) return;
            if (PillBg) PillBg.color = Ui.TitleHoverBg;
            if (Pencil) Pencil.color = Ui.Accent;
        }

        public void OnPointerExit(PointerEventData eventData) {
            ApplyIdle();
        }

        public void OnPointerClick(PointerEventData eventData) {
            if (!Editable || eventData.button != PointerEventData.InputButton.Left || OnEdit == null) return;
            Plugin.Guard("start rename", OnEdit);
        }
    }

    // Interactive row inside custom filter and sort dropdown popovers.
    internal sealed class PopoverRowEvents : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler, IPointerClickHandler, IScrollHandler {
        internal Image Background;
        internal Color NormalColor;
        internal Color HoverColor;
        internal Action OnClick;
        ScrollRect parentScroll;

        public void OnPointerEnter(PointerEventData eventData) {
            if (Background) Background.color = HoverColor;
        }

        public void OnPointerExit(PointerEventData eventData) {
            if (Background) Background.color = NormalColor;
        }

        public void OnPointerClick(PointerEventData eventData) {
            if (eventData.button == PointerEventData.InputButton.Left && OnClick != null) {
                Plugin.Guard("popover click", OnClick);
            }
        }

        public void OnScroll(PointerEventData eventData) {
            if (!parentScroll) parentScroll = GetComponentInParent<ScrollRect>();
            if (parentScroll) parentScroll.OnScroll(eventData);
        }
    }

    // A list that scrolls with the wheel and its bar only. Unity's ScrollRect also pans when the
    // pointer is pressed and moved, as a finger does on a phone: a press on a container heading or on
    // the gap between two slots that then moves, as at the start of a Shift sweep, pulled the whole
    // list along.
    // The square an icon of the game is kept in. See Ui.PinIcon.
    internal sealed class IconSpot : MonoBehaviour {
        internal Vector2 Center;
        internal float Size;
    }

    internal sealed class WheelScrollRect : ScrollRect {
        public override void OnInitializePotentialDrag(PointerEventData eventData) { }
        public override void OnBeginDrag(PointerEventData eventData) { }
        public override void OnDrag(PointerEventData eventData) { }
        public override void OnEndDrag(PointerEventData eventData) { }
    }

    // Forwards scroll wheel input from ButtonGrid cells up to the parent ScrollRect.
    internal sealed class ScrollRelay : MonoBehaviour, IScrollHandler {
        ScrollRect target;

        public void OnScroll(PointerEventData eventData) {
            if (!target) target = GetComponentInParent<ScrollRect>();
            if (target) target.OnScroll(eventData);
        }
    }

    // Sidebar row hover, favorite star reveal, drag-drop highlight and left/right click handler.
    internal sealed class RowEvents : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler, IPointerClickHandler, IScrollHandler {
        internal Image Background;
        internal Image DropRim;
        internal Graphic HoverReveal;
        internal float RevealIdleAlpha;
        internal GameObject HoverShowObj;
        internal GameObject HoverHideObj;
        internal Color NormalColor;
        internal Color HoverColor;
        internal Color DropColor;
        internal StorageBox DropTargetBox;
        internal Action OnLeftClick;
        internal Action OnRightClick;
        internal Action<StorageBox, RowEvents> OnDragHover;
        internal Action<bool> OnHoverSwap;   // told when the hover buttons show or hide
        ScrollRect parentScroll;
        bool hovering;
        bool dropHighlighted;
        bool swapShown;

        void UpdateHoverSwap(bool showAction) {
            if (HoverShowObj && HoverShowObj.activeSelf != showAction) HoverShowObj.SetActive(showAction);
            if (HoverHideObj && HoverHideObj.activeSelf == showAction) HoverHideObj.SetActive(!showAction);
            if (swapShown != showAction) {
                swapShown = showAction;
                if (OnHoverSwap != null) Plugin.Guard("row hover", () => OnHoverSwap(showAction));
            }
        }

        internal void ApplyIdle() {
            dropHighlighted = false;
            bool dragging = EClass.ui && EClass.ui.IsDragging;
            if (Background) Background.color = hovering ? HoverColor : NormalColor;
            if (DropRim) DropRim.enabled = false;
            if (HoverReveal) {
                var c = HoverReveal.color;
                HoverReveal.color = new Color(c.r, c.g, c.b, hovering && !dragging && RevealIdleAlpha < .95f ? .78f : RevealIdleAlpha);
            }
            UpdateHoverSwap(hovering && !dragging);
        }

        internal void SetDropHighlight(bool on) {
            dropHighlighted = on;
            if (Background) Background.color = on ? DropColor : (hovering ? HoverColor : NormalColor);
            if (DropRim) DropRim.enabled = on;
            if (on) UpdateHoverSwap(false);
        }

        public void OnPointerEnter(PointerEventData eventData) {
            hovering = true;
            if (EClass.ui && EClass.ui.IsDragging && DropTargetBox != null && OnDragHover != null) {
                UpdateHoverSwap(false);
                OnDragHover(DropTargetBox, this);
                return;
            }
            bool dragging = EClass.ui && EClass.ui.IsDragging;
            if (!dropHighlighted && Background) Background.color = HoverColor;
            if (HoverReveal && !dragging && RevealIdleAlpha < .95f) {
                var c = HoverReveal.color;
                HoverReveal.color = new Color(c.r, c.g, c.b, .78f);
            }
            UpdateHoverSwap(!dragging);
        }

        public void OnPointerExit(PointerEventData eventData) {
            hovering = false;
            if (dropHighlighted && OnDragHover != null) OnDragHover(null, this);
            ApplyIdle();
        }

        public void OnPointerClick(PointerEventData eventData) {
            if (EClass.ui && EClass.ui.IsDragging) return;
            if (eventData.button == PointerEventData.InputButton.Left && OnLeftClick != null) {
                Ui.HideTooltip();
                Plugin.Guard("row click", OnLeftClick);
            } else if (eventData.button == PointerEventData.InputButton.Right && OnRightClick != null) {
                StorageWindow.ConsumeRightClick();
                Ui.HideTooltip();
                Plugin.Guard("row right click", OnRightClick);
            }
        }

        public void OnScroll(PointerEventData eventData) {
            if (!parentScroll) parentScroll = GetComponentInParent<ScrollRect>();
            if (parentScroll) parentScroll.OnScroll(eventData);
        }
    }

    // UnityEngine.UI.InputField adds compositionString.Length to caretPositionInternal and
    // caretSelectPositionInternal getters, which throws ArgumentOutOfRangeException in Append/Delete
    // whenever Korean, Japanese, or Chinese IME composes or commits over a text selection (such as
    // the SelectAll triggered on clicking a non-empty field), and fails to clamp m_CaretSelectPosition
    // when text shrinks. This subclass guards those indices and collapses selection on IME input.
    internal sealed class ImeSafeInputField : InputField {
        internal int RawCaretPosition => Mathf.Clamp(m_CaretPosition, 0, m_Text != null ? m_Text.Length : 0);

        internal void SetTextSafe(string value) {
            text = value ?? "";
            int len = m_Text != null ? m_Text.Length : 0;
            m_CaretPosition = Mathf.Clamp(m_CaretPosition, 0, len);
            m_CaretSelectPosition = Mathf.Clamp(m_CaretSelectPosition, 0, len);
        }

        internal void ClampCaretBounds() {
            int len = m_Text != null ? m_Text.Length : 0;
            if (m_CaretPosition < 0 || m_CaretPosition > len) m_CaretPosition = Mathf.Clamp(m_CaretPosition, 0, len);
            if (m_CaretSelectPosition < 0 || m_CaretSelectPosition > len) m_CaretSelectPosition = Mathf.Clamp(m_CaretSelectPosition, 0, len);
        }

        void CollapseSelectionSafely(bool notify) {
            if (m_Text == null) m_Text = "";
            int len = m_Text.Length;
            int a = Mathf.Clamp(m_CaretPosition, 0, len);
            int b = Mathf.Clamp(m_CaretSelectPosition, 0, len);
            if (a == b) {
                m_CaretPosition = a;
                m_CaretSelectPosition = a;
                return;
            }
            int start = Math.Min(a, b);
            int end = Math.Max(a, b);
            m_Text = m_Text.Substring(0, start) + m_Text.Substring(end);
            m_CaretPosition = start;
            m_CaretSelectPosition = start;
            UpdateLabel();
            if (notify && onValueChanged != null) onValueChanged.Invoke(m_Text);
        }

        void PrepareForIme() {
            ClampCaretBounds();
            if (isFocused && !readOnly && !string.IsNullOrEmpty(Input.compositionString) && m_CaretPosition != m_CaretSelectPosition) {
                CollapseSelectionSafely(true);
            }
        }

        public override void OnUpdateSelected(BaseEventData eventData) {
            PrepareForIme();
            base.OnUpdateSelected(eventData);
        }

        protected override void LateUpdate() {
            PrepareForIme();
            base.LateUpdate();
        }

        protected override void Append(char input) {
            if (char.IsSurrogate(input) || readOnly) return;
            ClampCaretBounds();
            // Collapse any active selection using raw m_Text indices before base.Append runs,
            // so base.Append/Delete never call Substring with caretPositionInternal > m_Text.Length.
            if (m_CaretPosition != m_CaretSelectPosition) {
                CollapseSelectionSafely(false);
            }
            int beforeLen = m_Text != null ? m_Text.Length : 0;
            int beforeCaret = m_CaretPosition;
            base.Append(input);
            int afterLen = m_Text != null ? m_Text.Length : 0;
            if (afterLen > beforeLen && !string.IsNullOrEmpty(Input.compositionString)) {
                // base.Insert updates caretPositionInternal += 1, which adds compositionString.Length
                // into m_CaretPosition; restore the exact post-insert index for mid-string CJK edits.
                int expected = Mathf.Clamp(beforeCaret + (afterLen - beforeLen), 0, afterLen);
                m_CaretPosition = expected;
                m_CaretSelectPosition = expected;
                UpdateLabel();
            }
        }

        // QA helper to reproduce the Unity InputField stale-selection Append crash and confirm it is guarded.
        internal string TestSelectionAppendSafety() {
            SetTextSafe("abcd");
            m_CaretPosition = 0;
            m_CaretSelectPosition = 4;
            m_Text = "ab";
            // Previously m_CaretSelectPosition (4) > m_Text.Length (2) threw ArgumentOutOfRangeException on Append.
            Append('x');
            return m_Text == "x" && m_CaretPosition == 1 && m_CaretSelectPosition == 1
                ? "ok text=" + m_Text
                : "ERROR text=" + m_Text + " caret=" + m_CaretPosition + "," + m_CaretSelectPosition;
        }
    }
}
