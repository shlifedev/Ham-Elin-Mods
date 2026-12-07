using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace HamShared {
    // What the pointer shows over a picture or a link. A title in quotes after the address, as in
    // ![text](file "title") or [text](url "title"), shows in a small dark tooltip, as GitHub shows
    // one. A game icon, icon:<id>, shows a white card with the picture, name, kind and description
    // the game has for that item or character, as GitHub's hovercards show a user; a title then
    // shows at the bottom of the card. A web link without a title shows its address.
    internal sealed class HamTip {
        internal string Text, CardId;

        internal string Key => CardId + "\n" + Text;

        internal static HamTip ForPicture(HamMdPicture p) {
            string title = Clean(p.Title);
            if (p.Source != null && p.Source.StartsWith("icon:")) return new HamTip { CardId = p.Source.Substring(5), Text = title };
            return title == null ? null : new HamTip { Text = title };
        }

        internal static HamTip ForLink(HamMdLink l) {
            string title = Clean(l.Title);
            if (l.Url.StartsWith("icon:")) return new HamTip { CardId = l.Url.Substring(5), Text = title };
            if (title != null) return new HamTip { Text = title };
            return l.Url.Contains("://") ? new HamTip { Text = l.Url } : null;
        }

        static string Clean(string s) { return string.IsNullOrWhiteSpace(s) ? null : s.Trim(); }
    }

    // A place on the page that has a tip, for the test entry: the tip and where to point.
    internal sealed class HamTipSpot {
        internal HamTip Tip;
        internal RectTransform Target;
        internal System.Func<Vector3> World;
    }

    // The name, kind and description the game shows for a card id.
    internal static class HamCardInfo {
        internal static bool Read(string id, out string name, out string kind, out string detail) {
            name = kind = detail = null;
            var map = EClass.sources?.cards?.map;
            if (map == null || string.IsNullOrEmpty(id) || !map.TryGetValue(id, out var row)) return false;
            name = row.GetName();
            detail = row.GetDetail();
            if (row is SourceChara.Row chara) {
                var parts = new List<string>();
                if (chara.LV > 0) parts.Add("Lv " + chara.LV);
                if (!string.IsNullOrEmpty(chara.race) && EClass.sources.races.map.TryGetValue(chara.race, out var race)) parts.Add(race.GetName());
                if (!string.IsNullOrEmpty(chara.job) && EClass.sources.jobs.map.TryGetValue(chara.job, out var job)) parts.Add(job.GetName());
                kind = string.Join(" · ", parts);
            } else if (!string.IsNullOrEmpty(row.category) && EClass.sources.categories.map.TryGetValue(row.category, out var category)) {
                kind = category.GetName();
            }
            return true;
        }
    }

    // Shows a tip near the pointer after a short wait, over everything in the window, and takes it
    // away when the pointer leaves what it belongs to. It never takes a click or the wheel.
    internal sealed class HamHoverCard : MonoBehaviour {
        internal static HamHoverCard Current;
        const float Delay = .2f, Edge = 8, CardWidth = 320, BubbleWidth = 300;
        static readonly Color BubbleBack = HamWeb.Hex("25292e");

        RectTransform root, shown;
        object owner;
        HamTip tip, waiting;
        float showAt;
        Vector2 screen;

        // What is showing, for the test entry.
        internal string Shown { get; private set; }

        internal static void Attach(RectTransform root) {
            var card = root.gameObject.AddComponent<HamHoverCard>();
            card.root = root;
            Current = card;
        }

        internal static void Show(HamTip tip, object owner) {
            if (!Current) return;
            if (tip == null) { Hide(owner); return; }
            Current.Begin(tip, owner, Input.mousePosition, Delay);
        }

        // At once, at a point on the screen, for the test entry.
        internal static void ShowAt(HamTip tip, object owner, Vector3 world) {
            if (Current && tip != null) Current.Begin(tip, owner, RectTransformUtility.WorldToScreenPoint(Current.EventCamera(), world), 0);
        }

        internal static void Hide(object owner) {
            if (Current && owner != null && Current.owner == owner) Current.Clear();
        }

        internal static void HideAll() {
            if (Current) Current.Clear();
        }

        void Begin(HamTip t, object o, Vector2 at, float delay) {
            if (o == owner && tip != null && t.Key == tip.Key) return;
            Clear();
            owner = o;
            tip = t;
            screen = at;
            if (delay <= 0) HamLog.Guard("hover card", Build);
            else {
                waiting = t;
                showAt = Time.unscaledTime + delay;
            }
        }

        void Clear() {
            if (shown) Destroy(shown.gameObject);
            shown = null;
            owner = null;
            tip = waiting = null;
            Shown = null;
        }

        void Update() {
            if (waiting == null || Time.unscaledTime < showAt) return;
            waiting = null;
            screen = Input.mousePosition;
            HamLog.Guard("hover card", Build);
        }

        void OnDestroy() {
            if (Current == this) Current = null;
        }

        void Build() {
            var holder = HamWeb.Node("Hover", root);
            holder.anchorMin = holder.anchorMax = root.pivot;
            holder.pivot = new Vector2(0, 1);
            var group = holder.gameObject.AddComponent<CanvasGroup>();
            group.blocksRaycasts = false;
            group.interactable = false;
            shown = holder;
            RectTransform body = null;
            if (tip.CardId != null) body = Card(holder, tip);
            if (body == null && tip.Text != null) body = Bubble(holder, tip.Text);
            if (body == null) {
                Clear();
                return;
            }
            LayoutRebuilder.ForceRebuildLayoutImmediate(body);
            holder.sizeDelta = body.rect.size;
            Place(holder);
        }

        // Keeps the tip inside the window's screen: below and right of the pointer, or above and
        // left of it where there is no room.
        void Place(RectTransform holder) {
            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(root, screen, EventCamera(), out var p)) return;
            Vector2 size = holder.sizeDelta;
            Rect area = root.rect;
            float x = p.x + 14, y = p.y - 22;
            if (x + size.x > area.xMax - Edge) x = p.x - 14 - size.x;
            if (y - size.y < area.yMin + Edge) y = p.y + 12 + size.y;
            x = Mathf.Clamp(x, area.xMin + Edge, Mathf.Max(area.xMin + Edge, area.xMax - Edge - size.x));
            y = Mathf.Clamp(y, Mathf.Min(area.yMax - Edge, area.yMin + Edge + size.y), area.yMax - Edge);
            holder.anchoredPosition = new Vector2(Mathf.Round(x), Mathf.Round(y));
        }

        internal Camera EventCamera() {
            var canvas = root ? root.GetComponentInParent<Canvas>() : null;
            if (canvas) canvas = canvas.rootCanvas;
            return canvas && canvas.renderMode != RenderMode.ScreenSpaceOverlay ? canvas.worldCamera : null;
        }

        static void Pin(RectTransform rect) {
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0, 1);
            rect.anchoredPosition = Vector2.zero;
        }

        static void Fit(Component c) {
            var fit = c.gameObject.AddComponent<ContentSizeFitter>();
            fit.horizontalFit = fit.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
        }

        // GitHub's tooltip: white text on a dark rounded box, as narrow as its text.
        RectTransform Bubble(RectTransform holder, string text) {
            var box = HamWeb.Column(holder, "Tooltip", new RectOffset(10, 10, 6, 7));
            var rect = (RectTransform)box.transform;
            Pin(rect);
            var back = HamWeb.Paint(box.gameObject);
            back.color = BubbleBack;
            back.raycastTarget = false;
            HamWeb.Round(back, 6);
            var t = HamWeb.Text(rect, HamMdInline.Literal(text), 13, Color.white, 1.4f);
            HamWeb.Size(t, width: Mathf.Min(t.GetPreferredValues(t.text).x + 2, BubbleWidth));
            Fit(box);
            Shown = "tooltip: " + text;
            return rect;
        }

        // GitHub's hovercard: a white card with a border and a soft shadow. The picture of the card
        // stands on a light square on the left of its name and kind; the description follows.
        RectTransform Card(RectTransform holder, HamTip t) {
            if (!HamCardInfo.Read(t.CardId, out string name, out string kind, out string detail)) return null;
            var shadow = HamWeb.Box(holder, "Shadow", new Color(0, 0, 0, .12f));
            shadow.sprite = HamWeb.Shadow;
            shadow.type = Image.Type.Sliced;
            shadow.pixelsPerUnitMultiplier = 3;
            shadow.rectTransform.Fill(-14, -8, -14, -20);

            var box = HamWeb.Column(holder, "Card", new RectOffset(16, 16, 14, 16), 10);
            var rect = (RectTransform)box.transform;
            Pin(rect);
            var line = HamWeb.Paint(box.gameObject);
            line.color = HamWeb.Border;
            line.raycastTarget = false;
            HamWeb.Round(line, 12);
            var fill = HamWeb.Box(rect, "Fill", HamWeb.Page, 11);
            fill.gameObject.AddComponent<LayoutElement>().ignoreLayout = true;
            fill.rectTransform.Fill(1, 1, 1, 1);
            HamWeb.Size(box, width: CardWidth);

            var head = HamWeb.Row(rect, "Head", null, 12);
            head.childForceExpandHeight = false;
            head.childAlignment = TextAnchor.MiddleLeft;
            var sprite = HamPictures.GameIcon(t.CardId)?.Sprite;
            if (sprite != null) {
                var square = HamWeb.Box(head.transform, "IconBack", HamWeb.Subtle, 8);
                HamWeb.Size(square, 56, 56);
                var image = HamWeb.Paint(HamWeb.Node("Icon", square.transform).gameObject);
                image.sprite = sprite;
                image.preserveAspect = true;
                image.raycastTarget = false;
                Vector2 native = sprite.rect.size;
                float scale = Mathf.Min(48 / native.x, 48 / native.y);
                if (scale >= 1) scale = Mathf.Floor(scale);
                var r = image.rectTransform;
                r.anchorMin = r.anchorMax = r.pivot = new Vector2(.5f, .5f);
                r.anchoredPosition = Vector2.zero;
                r.sizeDelta = native * scale;
            }
            var names = HamWeb.Column(head.transform, "Names", null, 2);
            HamWeb.Size(names, flexWidth: 1);
            var title = HamWeb.Text(names.transform, HamMdInline.Literal(name ?? t.CardId), 15.5f, HamWeb.Fg, 1.3f);
            title.fontWeight = FontWeight.SemiBold;
            if (!string.IsNullOrEmpty(kind)) HamWeb.Text(names.transform, HamMdInline.Literal(kind), 12.5f, HamWeb.Muted, 1.35f);

            if (!string.IsNullOrWhiteSpace(detail)) HamWeb.Text(rect, HamMdInline.Literal(detail.Trim()), 13.5f, HamWeb.Fg, 1.5f);
            if (t.Text != null) {
                HamWeb.Size(HamWeb.Box(rect, "Line", HamWeb.BorderMuted), height: 1);
                HamWeb.Text(rect, HamMdInline.Literal(t.Text), 13, HamWeb.Muted, 1.45f);
            }
            Fit(box);
            Shown = "card " + t.CardId + ": " + name + (string.IsNullOrEmpty(kind) ? "" : " | " + kind) + (string.IsNullOrWhiteSpace(detail) ? "" : " | " + detail.Trim()) + (t.Text != null ? " | " + t.Text : "");
            return rect;
        }
    }

    // A picture that shows its tip while the pointer is over it.
    internal sealed class HamHoverTip : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler {
        internal HamTip Tip;
        public void OnPointerEnter(PointerEventData e) { HamHoverCard.Show(Tip, this); }
        public void OnPointerExit(PointerEventData e) { HamHoverCard.Hide(this); }
        void OnDisable() { HamHoverCard.Hide(this); }
    }
}
