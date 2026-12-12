using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace HamNpcTags {
    // Draws pooled dark-box role tags directly below visible NPCs on screen.
    // Mounted as a sibling behind EClass.ui.rectDynamic so windows, menus, tooltips,
    // HUD widgets and speech balloons always render in front, and so Elin's hourly
    // rectDynamic cleanup and Hide Balloons toggle never interfere with tags.
    internal static class TagOverlay {
        const float PadX = 7f;
        const float PadY = 3f;
        const float FootWorldY = 0.36f;
        const float ScreenMarginX = 120f;
        const float ScreenMarginY = 60f;
        const float LabelRefreshSeconds = 0.25f;

        // Subtle, high-contrast tints over dark translucent boxes.
        static readonly Color ColorDefault  = new Color(0.95f, 0.94f, 0.91f, 1f);
        static readonly Color ColorTrainer  = new Color(0.65f, 0.89f, 0.99f, 1f);
        static readonly Color ColorMerchant = new Color(0.97f, 0.88f, 0.62f, 1f);
        static readonly Color ColorOfficial = new Color(0.74f, 0.94f, 0.77f, 1f);
        static readonly Color ColorUnique   = new Color(0.98f, 0.80f, 0.69f, 1f);
        static readonly Color ColorGuard    = new Color(0.82f, 0.87f, 0.95f, 1f);
        static readonly Color ColorParty    = new Color(0.75f, 0.96f, 0.90f, 1f);
        static readonly Color ColorCitizen  = new Color(0.86f, 0.86f, 0.86f, 1f);

        sealed class TagItem {
            internal GameObject go;
            internal RectTransform rect;
            internal Image bg;
            internal Text label;
            internal string lastText;
            internal int lastFontSize;
            internal Font lastFont;
        }

        struct VisibleEntry {
            internal Chara chara;
            internal TagKind kind;
            internal string text;
            internal float screenX;
            internal float screenY;
        }

        sealed class CachedLabel {
            internal TagKind kind;
            internal string text;
            internal int stamp;
        }

        static RectTransform root;
        static Canvas rootCanvas;
        static Sprite pillSprite;
        static Texture2D pillTexture;
        static readonly List<TagItem> pool = new List<TagItem>();
        static readonly List<VisibleEntry> frameList = new List<VisibleEntry>();
        static readonly Dictionary<int, CachedLabel> labelCache = new Dictionary<int, CachedLabel>();
        static readonly List<int> staleUids = new List<int>();
        static int cacheStamp;
        static float nextCacheRefresh;
        static string lastLang;
        static Zone lastZone;
        static int lastStyle = -1;
        static bool lastTrainerSpec;
        static int lastTargetMask = -1;
        static int lastActiveCount;

        internal static int ActiveCount { get { return lastActiveCount; } }

        internal static void InvalidateCache() {
            cacheStamp++;
            nextCacheRefresh = 0f;
        }

        internal static void Refresh() {
            var cfg = Plugin.Instance;
            if (!cfg || !CanRender(cfg)) {
                HideAll();
                return;
            }

            if (!EnsureRoot()) {
                lastActiveCount = 0;
                return;
            }

            var cam = EClass.scene.cam ? EClass.scene.cam : Camera.main;
            if (!cam) {
                HideAll();
                return;
            }

            CheckCacheInvalidation(cfg);

            var charas = EClass._map.charas;
            if (charas == null || charas.Count == 0) {
                HideAll();
                return;
            }

            float scaleFactor = rootCanvas ? rootCanvas.scaleFactor : 1f;
            if (scaleFactor <= 0.01f) scaleFactor = 1f;
            float downPixels = cfg.OffsetY.Value * scaleFactor;
            float minX = -ScreenMarginX, maxX = Screen.width + ScreenMarginX;
            float minY = -ScreenMarginY, maxY = Screen.height + ScreenMarginY;

            var style = (LabelStyle)Mathf.Clamp(cfg.LabelStyle.Value, 0, 2);
            bool trainerSpec = cfg.ShowTrainerSpecialty.Value;

            frameList.Clear();
            for (int i = 0; i < charas.Count; i++) {
                var c = charas[i];
                if (c == null || c.renderer == null || !c.renderer.isSynced) continue;

                CachedLabel cached;
                if (!labelCache.TryGetValue(c.uid, out cached) || cached.stamp != cacheStamp) {
                    var kind = TagClassifier.Classify(c, cfg);
                    string text = kind != TagKind.None ? TagClassifier.FormatLabel(c, kind, style, trainerSpec) : "";
                    if (cached == null) {
                        cached = new CachedLabel();
                        labelCache[c.uid] = cached;
                    }
                    cached.kind = kind;
                    cached.text = text;
                    cached.stamp = cacheStamp;
                }

                if (cached.kind == TagKind.None || string.IsNullOrEmpty(cached.text)) continue;

                // Re-check live death/hidden/host states immediately even between label cache ticks.
                if (c.isDead || c.isDestroyed || !c.ExistsOnMap || c.host != null || c.IsHostile()) continue;

                Vector3 world = FootAnchor(c);
                Vector3 sp = cam.WorldToScreenPoint(world);
                if (sp.z < 0f) continue;

                float x = Mathf.Round(sp.x);
                float y = Mathf.Round(sp.y - downPixels);
                if (x < minX || x > maxX || y < minY || y > maxY) continue;

                frameList.Add(new VisibleEntry {
                    chara = c,
                    kind = cached.kind,
                    text = cached.text,
                    screenX = x,
                    screenY = y
                });
            }

            if (frameList.Count == 0) {
                HideAll();
                return;
            }

            // Characters lower on screen stand closer to the camera, so draw their tags in front.
            frameList.Sort((a, b) => b.screenY.CompareTo(a.screenY));

            if (!root.gameObject.activeSelf) root.gameObject.SetActive(true);

            Font font = ResolveFont();
            int fontSize = Mathf.Clamp(cfg.FontSize.Value, 9, 20);
            float alpha = Mathf.Clamp(cfg.BackgroundOpacity.Value, 20, 95) * 0.01f;
            Color bgColor = new Color(0.04f, 0.04f, 0.06f, alpha);
            bool colorByRole = cfg.ColorByRole.Value;

            for (int i = 0; i < frameList.Count; i++) {
                var entry = frameList[i];
                var item = Acquire(i);
                if (!item.go.activeSelf) item.go.SetActive(true);

                item.bg.color = bgColor;
                item.label.color = colorByRole ? ColorFor(entry.kind) : ColorDefault;

                if (item.lastText != entry.text || item.lastFontSize != fontSize || !ReferenceEquals(item.lastFont, font)) {
                    item.lastText = entry.text;
                    item.lastFontSize = fontSize;
                    item.lastFont = font;
                    item.label.font = font;
                    item.label.fontSize = fontSize;
                    item.label.text = entry.text;
                    float w = Mathf.Ceil(item.label.preferredWidth);
                    float h = Mathf.Ceil(item.label.preferredHeight);
                    item.rect.sizeDelta = new Vector2(w + PadX * 2f, h + PadY * 2f);
                }

                item.rect.position = new Vector3(entry.screenX, entry.screenY, 0f);
                if (item.rect.GetSiblingIndex() != i) item.rect.SetSiblingIndex(i);
            }

            for (int i = frameList.Count; i < pool.Count; i++) {
                if (pool[i].go && pool[i].go.activeSelf) pool[i].go.SetActive(false);
            }
            lastActiveCount = frameList.Count;
        }

        // Snapshot of currently displayed tags, used by the QA automation entry.
        internal static List<string> DumpVisible() {
            var list = new List<string>(frameList.Count);
            for (int i = 0; i < frameList.Count; i++) {
                var e = frameList[i];
                list.Add(e.kind + "|" + (e.chara != null ? e.chara.id : "") + "|" + e.text + "@" + (int)e.screenX + "," + (int)e.screenY);
            }
            return list;
        }

        static bool CanRender(Plugin cfg) {
            if (!cfg.Enabled.Value) return false;
            if (EClass.core == null || !EClass.core.IsGameStarted) return false;
            if (EClass.scene == null || EClass.scene.mode != Scene.Mode.Zone) return false;
            if (EClass._zone == null || EClass._map == null || EClass.pc == null || EClass.ui == null) return false;
            if (!TagClassifier.ZoneAllowed(EClass._zone, (ZoneScope)Mathf.Clamp(cfg.ZoneScope.Value, 0, 2))) return false;
            if (EClass.ui.GetLayer<LayerDrama>() != null || EClass.ui.GetLayer<LayerTitle>() != null) return false;
            return true;
        }

        static void CheckCacheInvalidation(Plugin cfg) {
            int mask = (cfg.ShowServices.Value ? 1 : 0)
                | (cfg.ShowUnique.Value ? 2 : 0)
                | (cfg.ShowGuards.Value ? 4 : 0)
                | (cfg.ShowParty.Value ? 8 : 0)
                | (cfg.ShowCitizens.Value ? 16 : 0);

            bool zoneChanged = !ReferenceEquals(lastZone, EClass._zone);
            if (zoneChanged) {
                lastZone = EClass._zone;
                labelCache.Clear();
                cacheStamp++;
                nextCacheRefresh = Time.unscaledTime + LabelRefreshSeconds;
            }

            if (lastLang != Lang.langCode || lastStyle != cfg.LabelStyle.Value
                || lastTrainerSpec != cfg.ShowTrainerSpecialty.Value || lastTargetMask != mask) {
                lastLang = Lang.langCode;
                lastStyle = cfg.LabelStyle.Value;
                lastTrainerSpec = cfg.ShowTrainerSpecialty.Value;
                lastTargetMask = mask;
                cacheStamp++;
                nextCacheRefresh = Time.unscaledTime + LabelRefreshSeconds;
            } else if (Time.unscaledTime >= nextCacheRefresh) {
                cacheStamp++;
                nextCacheRefresh = Time.unscaledTime + LabelRefreshSeconds;
                PruneCache();
            }
        }

        static void PruneCache() {
            if (labelCache.Count < 128) return;
            staleUids.Clear();
            foreach (var kv in labelCache) {
                if (cacheStamp - kv.Value.stamp > 4) staleUids.Add(kv.Key);
            }
            for (int i = 0; i < staleUids.Count; i++) labelCache.Remove(staleUids[i]);
        }

        static void HideAll() {
            frameList.Clear();
            lastActiveCount = 0;
            if (root && root.gameObject.activeSelf) root.gameObject.SetActive(false);
        }

        static bool EnsureRoot() {
            if (root) return true;
            var ui = EClass.ui;
            if (!ui) return false;
            Transform parent = ui.canvas ? ui.canvas.transform : (ui.rectDynamic ? ui.rectDynamic.parent : null);
            if (!parent) return false;

            var go = new GameObject("HamNpcTagsLayer", typeof(RectTransform), typeof(Canvas), typeof(CanvasGroup));
            go.layer = parent.gameObject.layer;
            root = (RectTransform)go.transform;
            root.SetParent(parent, false);
            root.anchorMin = Vector2.zero;
            root.anchorMax = Vector2.one;
            root.pivot = new Vector2(0.5f, 0.5f);
            root.offsetMin = Vector2.zero;
            root.offsetMax = Vector2.zero;
            // Stand behind every built-in widget (order 0), floating bag (0), window (0),
            // mini-game (-1), speech balloon Dynamic (-2), tooltip (100) and menu (1000).
            root.SetAsFirstSibling();

            var subCanvas = go.GetComponent<Canvas>();
            subCanvas.overrideSorting = true;
            subCanvas.sortingOrder = -10;

            var cg = go.GetComponent<CanvasGroup>();
            cg.interactable = false;
            cg.blocksRaycasts = false;

            rootCanvas = ui.canvas ? ui.canvas : root.GetComponentInParent<Canvas>();
            pool.Clear();
            return true;
        }

        static TagItem Acquire(int index) {
            while (pool.Count <= index) {
                pool.Add(CreateItem(pool.Count));
            }
            var item = pool[index];
            if (!item.go) {
                pool[index] = item = CreateItem(index);
            }
            return item;
        }

        static TagItem CreateItem(int index) {
            EnsureSprite();

            var go = new GameObject("NpcTag_" + index, typeof(RectTransform), typeof(Image));
            go.layer = root.gameObject.layer;
            var rect = (RectTransform)go.transform;
            rect.SetParent(root, false);
            rect.anchorMin = new Vector2(0.5f, 0.5f);
            rect.anchorMax = new Vector2(0.5f, 0.5f);
            // Top-center pivot so the pill hangs neatly beneath the NPC's feet.
            rect.pivot = new Vector2(0.5f, 1f);
            rect.sizeDelta = new Vector2(40f, 18f);

            var bg = go.GetComponent<Image>();
            bg.sprite = pillSprite;
            bg.type = Image.Type.Sliced;
            bg.raycastTarget = false;

            var textGo = new GameObject("Label", typeof(RectTransform), typeof(Text), typeof(Shadow));
            textGo.layer = go.layer;
            var textRect = (RectTransform)textGo.transform;
            textRect.SetParent(rect, false);
            textRect.anchorMin = Vector2.zero;
            textRect.anchorMax = Vector2.one;
            textRect.pivot = new Vector2(0.5f, 0.5f);
            textRect.offsetMin = new Vector2(PadX, PadY);
            textRect.offsetMax = new Vector2(-PadX, -PadY);

            var label = textGo.GetComponent<Text>();
            label.alignment = TextAnchor.MiddleCenter;
            label.horizontalOverflow = HorizontalWrapMode.Overflow;
            label.verticalOverflow = VerticalWrapMode.Overflow;
            label.supportRichText = false;
            label.raycastTarget = false;

            var shadow = textGo.GetComponent<Shadow>();
            shadow.effectColor = new Color(0f, 0f, 0f, 0.85f);
            shadow.effectDistance = new Vector2(1f, -1f);
            shadow.useGraphicAlpha = true;

            go.SetActive(false);
            return new TagItem {
                go = go,
                rect = rect,
                bg = bg,
                label = label
            };
        }

        static void EnsureSprite() {
            if (pillSprite) return;
            const int size = 24;
            const float radius = 4f;
            pillTexture = new Texture2D(size, size, TextureFormat.RGBA32, false);
            pillTexture.name = "HamNpcTagsPill";
            pillTexture.wrapMode = TextureWrapMode.Clamp;
            pillTexture.filterMode = FilterMode.Bilinear;

            var pixels = new Color32[size * size];
            for (int y = 0; y < size; y++) {
                for (int x = 0; x < size; x++) {
                    float px = x + 0.5f;
                    float py = y + 0.5f;
                    float cx = Mathf.Clamp(px, radius, size - radius);
                    float cy = Mathf.Clamp(py, radius, size - radius);
                    float dist = Vector2.Distance(new Vector2(px, py), new Vector2(cx, cy));
                    float a = Mathf.Clamp01(radius - dist + 0.5f);
                    pixels[y * size + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(a * 255f));
                }
            }
            pillTexture.SetPixels32(pixels);
            pillTexture.Apply(false, true);
            pillSprite = Sprite.Create(
                pillTexture,
                new Rect(0, 0, size, size),
                new Vector2(0.5f, 0.5f),
                100f,
                0,
                SpriteMeshType.FullRect,
                new Vector4(6f, 6f, 6f, 6f)
            );
            pillSprite.name = "HamNpcTagsPillSprite";
        }

        static Font ResolveFont() {
            try {
                var source = SkinManager.Instance ? SkinManager.Instance.fontSet?.ui?.source : null;
                if (source != null && source.font) return source.font;
            } catch (Exception) { }
            try {
                var hud = EClass.ui != null ? EClass.ui.hud : null;
                if (hud != null && hud.textRight != null && hud.textRight.font != null) return hud.textRight.font;
            } catch (Exception) { }
            return Resources.GetBuiltinResource<Font>("Arial.ttf");
        }

        static Vector3 FootAnchor(Chara c) {
            var r = c.renderer;
            if (r.hasActor && r.actor != null) {
                if (r.actor.sr != null && r.actor.sr.sprite != null) {
                    var b = r.actor.sr.bounds;
                    return new Vector3(b.center.x, b.min.y, r.position.z);
                }
                var ap = r.actor.transform.position;
                return new Vector3(ap.x, ap.y, r.position.z);
            }
            Vector3 pos = r.position;
            float dx = (r.data != null) ? (r.data.size.x + r.data.offset.x * 0.5f) : 0.64f;
            if (dx < 0.01f) dx = 0.64f;
            return new Vector3(pos.x + dx, pos.y + FootWorldY, pos.z);
        }

        static Color ColorFor(TagKind kind) {
            switch (kind) {
                case TagKind.Trainer:  return ColorTrainer;
                case TagKind.Merchant: return ColorMerchant;
                case TagKind.Official: return ColorOfficial;
                case TagKind.Unique:   return ColorUnique;
                case TagKind.Guard:    return ColorGuard;
                case TagKind.Party:    return ColorParty;
                case TagKind.Citizen:  return ColorCitizen;
                default:               return ColorDefault;
            }
        }
    }
}
