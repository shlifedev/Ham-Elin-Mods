using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using HamShared;
using UnityEngine;
using UnityEngine.UI;

namespace HamSmartTraining {
    // The Smart Training window: the game's own training list (LayerList with its training rows),
    // a header that says how to reach the selected trainer, and a sidebar of every trainer.
    internal static class SmartTrain {
        const string RowPrefab = "UI/Element/Button/ButtonElementTrain";
        const float Width = 470f, Height = 520f;
        internal static LayerList Layer;
        static string selected;
        static TrainSidebar sidebar;
        static RectTransform header;
        static UIButton goButton;
        static Dictionary<TrainerKind, Chara> onMapSnapshot;
        static Zone snapshotZone;
        static int rowCacheFrame = -1;
        static int cachedPlat;
        static bool cachedOpen;

        internal static TrainerKind Kind => Trainers.Find(selected) ?? Trainers.All[0];

        static void RefreshSnapshot() {
            onMapSnapshot = Trainers.SnapshotOnMap();
            snapshotZone = EClass._zone;
            rowCacheFrame = -1;
        }

        internal static Chara OnMapOf(TrainerKind kind) {
            if (onMapSnapshot == null || !ReferenceEquals(snapshotZone, EClass._zone)) return Trainers.OnMap(kind);
            return onMapSnapshot.TryGetValue(kind, out var chara) ? chara : null;
        }

        internal static TrainState StateOf(TrainerKind kind) {
            if (onMapSnapshot == null || !ReferenceEquals(snapshotZone, EClass._zone)) return Trainers.State(kind);
            return Trainers.State(kind, onMapSnapshot);
        }

        internal static void Open() {
            if (Layer || EClass.pc == null || EClass._zone == null) return;
            RefreshSnapshot();
            if (Trainers.Find(selected) == null) selected = FirstChoice().Id;
            sidebar = null; header = null; goButton = null;
            var layer = Layer = EClass.ui.AddLayer<LayerList>();
            layer.ManualList((list, l) => {
                list.moldItem = Resources.Load<ButtonElement>(RowPrefab).transform;
                list.callbacks = new UIList.Callback<Element, ButtonElement> {
                    onClick = (a, b) => Plugin.Guard("training", () => Click(a)),
                    onRedraw = (a, b, i) => Plugin.Guard("training row", () => Redraw(a, b)),
                    onInstantiate = (a, b) => { },
                    onList = mode => { foreach (var row in Trainers.Skills(Kind)) list.Add(Element.Create(row.id)); }
                };
            });
            layer.SetSize(Width, Height);
            var window = layer.windows[0];
            Ui.Capture(window);
            Plugin.Guard("training header", () => BuildHeader(window));
            Plugin.Guard("training sidebar", () => {
                sidebar = TrainSidebar.Attach(window.Rect());
                // The game hangs the purse on the left of a window, where the sidebar is. It moves to the sidebar's left.
                Util.Instantiate<UICurrency>("UI/Util/UICurrency", sidebar.Root).Build(new UICurrency.Options { plat = true, money = true });
            });
            Refresh(false, false);
        }

        // The trainer to show first: one that stands on this map, then one that already teaches.
        static TrainerKind FirstChoice() {
            return Trainers.All.FirstOrDefault(k => StateOf(k) == TrainState.Here)
                ?? Trainers.All.FirstOrDefault(k => StateOf(k) == TrainState.Open)
                ?? Trainers.All[0];
        }

        internal static void Select(string id) {
            if (Trainers.Find(id) == null || !Layer) return;
            selected = id;
            Refresh(true);
        }

        static void Refresh(bool relist, bool rescan = true) {
            if (!Layer) return;
            if (rescan) RefreshSnapshot();
            else rowCacheFrame = -1;
            if (relist) Layer.list.List();
            Plugin.Guard("training header", RefreshHeader);
            if (sidebar != null) Plugin.Guard("training sidebar", sidebar.Refresh);
        }

        // ---- the list -----------------------------------------------------------------------------

        static void Click(Element a) {
            var kind = Kind;
            var state = Trainers.State(kind);
            if (state != TrainState.Open) {
                SE.Beep();
                Msg.SayRaw(state == TrainState.GuildOnly ? TrainText.T("{0}의 길드원만 훈련받을 수 있다.", kind.GuildName) : TrainText.T("아직 계약하지 않은 트레이너다."));
                return;
            }
            var pc = EClass.pc;
            int cost = Trainers.Cost(a, kind);
            if (cost == 0) { SE.Beep(); return; }
            if (!pc.TryPay(cost, "plat")) return;
            // The same two calls as the game's own training list.
            if (pc.elements.HasBase(a.id)) pc.elements.Train(a.id);
            else pc.elements.Learn(a.id);
            rowCacheFrame = -1;
            Layer.list.Redraw();
            UIButton.TryShowTip();
        }

        // One row, as the game draws it; a trainer who does not teach yet shows the rows faded.
        static void Redraw(Element a, ButtonElement b) {
            var pc = EClass.pc;
            var kind = Kind;
            if (rowCacheFrame != Time.frameCount) {
                rowCacheFrame = Time.frameCount;
                cachedPlat = pc.GetCurrency("plat");
                cachedOpen = StateOf(kind) == TrainState.Open;
            }
            bool known = pc.elements.HasBase(a.id);
            b.imagePotential.enabled = known;
            b.SetElement(pc.elements.GetElement(a.id) ?? a, pc.elements);
            int plat = cachedPlat;
            int cost = Trainers.Cost(a, kind);
            b.mainText.text = b.mainText.text + " " + (known ? "" : "notLearned".lang() + " ");
            b.subText2.text = (cost == 0 ? "-" : cost.ToString()).TagColor(() => plat >= cost && cost != 0);
            var fade = b.GetComponent<CanvasGroup>();
            if (!fade) fade = b.gameObject.AddComponent<CanvasGroup>();
            fade.alpha = cachedOpen ? 1f : .5f;
            b.RebuildLayout();
        }

        // ---- the header above the list ------------------------------------------------------------

        // The window's caption lies over the top of its content, so the note starts below it.
        const float CaptionClearance = 34f, NoteMargin = 18f, ListMargin = 22f;
        static Text headNote;
        static LayoutElement headSize;

        static void BuildHeader(Window window) {
            header = Ui.Node("HamTrainHeader", window.transform);
            headSize = header.gameObject.AddComponent<LayoutElement>();
            headSize.flexibleHeight = 0;
            // Between the caption and the list, inside the window's own vertical layout.
            var content = window.transform.Find("Content View");
            if (content) header.SetSiblingIndex(content.GetSiblingIndex());
            headNote = Ui.Label(header, "", 13, Ui.Ink, TextAnchor.UpperLeft, true);
            headNote.rectTransform.Stretch(NoteMargin, 0, NoteMargin, CaptionClearance);
            headNote.lineSpacing = 1.05f;
        }

        static void RefreshHeader() {
            if (!header) return;
            var kind = Kind;
            var state = StateOf(kind);
            var here = state == TrainState.Here ? OnMapOf(kind) : null;
            var home = state == TrainState.Far ? Trainers.Home(kind) : null;
            var window = Layer.windows[0];
            // The caption names the trainer; the sidebar carries the name of the ability.
            window.SetCaption(kind.Name);
            headNote.color = state == TrainState.Open ? Ui.Ink : Ui.Warn;
            headNote.text = Note(kind, state, home);
            // As tall as the note needs: one line for a trainer who teaches, more for directions.
            float width = Width - 20f - NoteMargin * 2f;
            float lines = headNote.cachedTextGeneratorForLayout.GetPreferredHeight(headNote.text, headNote.GetGenerationSettings(new Vector2(width, 0))) / headNote.pixelsPerUnit;
            // The list below starts with an empty margin of its own, so the note may reach into it.
            headSize.minHeight = headSize.preferredHeight = CaptionClearance + Mathf.Ceil(lines) - ListMargin;
            LayoutRebuilder.MarkLayoutForRebuild(window.Rect());
            if (goButton) { UnityEngine.Object.Destroy(goButton.gameObject); goButton = null; }
            if (state == TrainState.Here && here != null) {
                goButton = Layer.windows[0].AddBottomButton("back", () => Plugin.Guard("go to trainer", () => GoTo(Trainers.OnMap(Kind))));
                goButton.mainText.text = TrainText.T("트레이너에게 간다");
                goButton.RebuildLayout(true);
            }
        }

        // What the player has to do before this trainer teaches.
        internal static string Note(TrainerKind kind, TrainState state, Zone home) {
            string terms = TrainText.T("만나서 계약하면 어디서나 훈련받을 수 있다. (플래티넘 코인 {0}개 또는 {1} 오렌)", Trainers.ContractPlat, Trainers.ContractMoney.ToString("#,0"));
            switch (state) {
                case TrainState.Open: return TrainText.T("어디서나 훈련받을 수 있다.");
                case TrainState.GuildOnly: return TrainText.T("{0}의 길드원만 훈련받을 수 있다.", kind.GuildName);
                case TrainState.Here: return TrainText.T("이 맵에 {0}가 있다.", kind.Name) + "\n" + terms;
            }
            return (home != null ? TrainText.T("{0}에 가서 {1}를 찾자.", home.Name, kind.Name) : TrainText.T("{0}를 찾아 계약하자.", kind.Name)) + "\n" + terms;
        }

        // Walks to the trainer like the game's guide does. Unlike the guide it never moves the trainer.
        static void GoTo(Chara trainer) {
            if (trainer == null || !trainer.ExistsOnMap) return;
            var pc = EClass.pc;
            if (!PathManager.Instance.RequestPathImmediate(pc.pos, trainer.pos, pc).HasPath) {
                SE.Beep();
                Msg.SayRaw(TrainText.T("트레이너에게 가는 길이 막혀 있다."));
                return;
            }
            if (Layer) Layer.Close();
            pc.SetAIImmediate(new AI_Goto(trainer, 1));
            EInput.Consume(false, 20);
        }

        // ---- test steps (scripts/qa) -------------------------------------------------------------

        internal static string Automate(string[] p) {
            switch (p[0]) {
                case "train-open": Open(); return Layer ? State() : "ERROR not opened";
                case "train-use": {
                    var pc = EClass.pc;
                    var act = pc.elements.GetElement(TrainAbility.Alias)?.act ?? ACT.Create(TrainAbility.Alias);
                    if (Layer) Layer.Close();
                    bool turn = pc.UseAbility(act);
                    return (Layer ? "" : "ERROR ") + act.GetType().Name + " " + act.Name + " turn=" + turn + " window=" + (Layer ? "open" : "closed");
                }
                case "train-ability": {
                    var element = EClass.pc.elements.GetElement(TrainAbility.ElementId);
                    if (element == null) return "ERROR ability missing";
                    return element.GetType().Name + " " + element.Name + " | " + element.source.GetDetail();
                }
                case "train-kind": Select(p[1]); return State();
                case "train-state": return State();
                case "train-kinds":
                    return string.Join("; ", Trainers.All.Select(k => k.Id + "=" + k.Name + "/" + Trainers.State(k) + "/" + Trainers.Skills(k).Count
                        + "/" + (Trainers.Home(k)?.Name ?? "-") + (Trainers.OnMap(k) != null ? "/here:" + Trainers.OnMap(k).Name : "")));
                case "train-expect": {
                    string state = State();
                    return state.Contains(p[1]) ? state : "ERROR expected " + p[1] + " in: " + state;
                }
                case "train-contract": {
                    // train-contract|<kind>|on or off: sets the contract without the conversation.
                    var kind = Trainers.Find(p[1]);
                    if (kind == null) return "ERROR unknown kind " + p[1];
                    Trainers.SetUnlocked(kind, p[2] == "on");
                    Refresh(true);
                    return kind.Id + " contract=" + Trainers.Unlocked(kind);
                }
                case "train-require": {
                    Plugin.Instance.RequireContract.Value = p[1] == "on";
                    Refresh(true);
                    return "require-contract=" + Trainers.RequireContract;
                }
                case "train-click": {
                    // train-click|<skill alias or id>: the same handler as a click on the row.
                    if (!Layer) return "ERROR window closed";
                    var element = Layer.list.items.OfType<Element>().FirstOrDefault(e => e.source.alias == p[1] || e.id.ToString() == p[1]);
                    if (element == null) return "ERROR no row " + p[1];
                    var pc = EClass.pc;
                    int plat = pc.GetCurrency("plat");
                    string before = Describe(element);
                    Click(element);
                    int paid = plat - pc.GetCurrency("plat");
                    // A third argument states what must happen: paid or free.
                    bool wrong = p.Length > 2 && (p[2] == "paid") != (paid > 0);
                    return (wrong ? "ERROR expected " + p[2] + ": " : "") + before + " => " + Describe(element) + " paid=" + paid;
                }
                case "train-go": {
                    var trainer = Trainers.OnMap(Kind);
                    if (trainer == null) return "ERROR no trainer of kind " + Kind.Id + " on this map";
                    GoTo(trainer);
                    return "going to " + trainer.Name + " ai=" + EClass.pc.ai.GetType().Name + " window=" + (Layer ? "open" : "closed");
                }
                case "train-give": EClass.pc.ModCurrency(int.Parse(p[2]), p[1]); return p[1] + "=" + EClass.pc.GetCurrency(p[1]);
                case "train-talk": {
                    // Starts the game's conversation with the trainer of the selected kind on this map.
                    var trainer = Trainers.OnMap(Kind);
                    if (trainer == null) return "ERROR no trainer of kind " + Kind.Id + " on this map";
                    if (Layer) Layer.Close();
                    trainer.ShowDialog();
                    return "talking to " + trainer.Name;
                }
                case "train-name": {
                    // train-name|<name>: names the trainer of the selected kind on this map. A save keeps the
                    // names of the language it was made in, and a capture in another language wants its own.
                    var trainer = Trainers.OnMap(Kind);
                    if (trainer == null) return "ERROR no trainer of kind " + Kind.Id + " on this map";
                    trainer.c_altName = p[1];
                    return "named " + trainer.Name;
                }
                case "train-talk-state": return Talk();
                case "train-say": {
                    // train-say|pact, plat, money, cancel or train: presses that choice of the conversation.
                    if (!LayerDrama.Instance || !LayerDrama.Instance.drama) return "ERROR no conversation";
                    string text = p[1] == "pact" ? TrainText.T("어디서나 가르침을 받고 싶어")
                        : p[1] == "plat" ? TrainText.T("플래티넘 코인 {0}개를 낸다", Trainers.ContractPlat)
                        : p[1] == "money" ? TrainText.T("{0} 오렌을 낸다", Trainers.ContractMoney.ToString("#,0"))
                        : p[1] == "cancel" ? TrainText.T("그만둔다") : "daTrain".lang();
                    foreach (var button in LayerDrama.Instance.drama.dialog.transChoices.GetComponentsInChildren<UIButton>())
                        if (button.mainText && button.mainText.text == text) { button.onClick.Invoke(); return "said: " + text; }
                    return "ERROR no choice \"" + text + "\" in: " + Talk();
                }
                case "train-talk-expect": {
                    string talk = Talk();
                    bool wanted = p[1] != "no";
                    string text = p[2] == "pact" ? TrainText.T("어디서나 가르침을 받고 싶어") : p[2];
                    return talk.Contains(text) == wanted ? talk : "ERROR " + (wanted ? "expected" : "did not expect") + " \"" + text + "\" in: " + talk;
                }
                case "train-talk-end": {
                    if (!LayerDrama.IsActive() || LayerDrama.Instance.drama == null || LayerDrama.Instance.drama.sequence == null) return "no conversation";
                    LayerDrama.Instance.drama.sequence.Exit();
                    LayerDrama.Instance.Close();
                    return "conversation ended";
                }
                case "train-maps": return CheckMaps();
                case "train-icon": return IconSheet(p.Skip(1).ToArray());
                default: return "ERROR unknown step " + p[0];
            }
        }

        static string Talk() {
            if (!LayerDrama.Instance || !LayerDrama.Instance.drama || !LayerDrama.Instance.drama.dialog) return "no conversation";
            var dialog = LayerDrama.Instance.drama.dialog;
            return "\"" + (dialog.textMain ? dialog.textMain.text : "").Replace("\n", " ") + "\" choices: "
                + string.Join(" | ", dialog.transChoices.GetComponentsInChildren<UIButton>().Select(b => b.mainText ? b.mainText.text : "?"));
        }

        // Reads the prebuilt maps of the towns in Trainers.All again and fails when a town no longer
        // has the trainer the table names. Run after a game update.
        static string CheckMaps() {
            var report = new List<string>();
            var errors = new List<string>();
            foreach (string home in Trainers.All.Where(k => !k.IsGuild).SelectMany(k => k.Homes).Distinct()) {
                var zone = EClass.game.spatials.Find<Zone>(z => z.id == home && z.lv == 0);
                if (zone == null) { errors.Add(home + ": no such zone"); continue; }
                string export = zone.idExport;
                string file = CorePath.ZoneSave + export + ".z";
                if (!File.Exists(file)) file = new[] { "Maps/", "Map/" }.Select(folder => PackageIterator.GetFiles(folder + export + ".z").LastOrDefault()).FirstOrDefault(f => f != null)?.FullName;
                if (file == null) { errors.Add(home + ": no map file " + export); continue; }
                string folder2 = Path.Combine(Plugin.DataDir, "map-check");
                Directory.CreateDirectory(folder2);
                string copy = Path.Combine(folder2, "export");
                using (var zip = Ionic.Zip.ZipFile.Read(file)) {
                    var entry = zip["export"];
                    if (entry == null) { errors.Add(home + ": map without cards"); continue; }
                    using (var stream = File.Create(copy)) entry.Extract(stream);
                }
                var data = IO.LoadFile<ZoneExportData>(copy);
                var kinds = data.serializedCards.cards.Where(card => card.id == "trainer").Select(card => (card.traitVals ?? "").Split(',')[0]).ToList();
                report.Add(home + "=" + string.Join(",", kinds));
                foreach (var kind in Trainers.All.Where(k => !k.IsGuild && k.Homes.Contains(home)))
                    if (!kinds.Contains(kind.Id)) errors.Add(home + ": no " + kind.Id + " trainer");
            }
            return (errors.Count > 0 ? "ERROR " + string.Join("; ", errors) + " | " : "") + string.Join("; ", report);
        }

        static string Describe(Element shown) {
            var pc = EClass.pc;
            var own = pc.elements.GetElement(shown.id);
            return shown.source.alias + (pc.elements.HasBase(shown.id) ? " base=" + own.ValueWithoutLink + " potential=" + own.vTempPotential : " unknown") + " cost=" + Trainers.Cost(shown, Kind);
        }

        static string State() {
            if (!Layer) return "closed";
            var kind = Kind;
            var state = Trainers.State(kind);
            return "kind=" + kind.Id + " state=" + state + " rows=" + Layer.list.items.Count + " button=" + (goButton ? "go" : "none")
                + " note=" + Note(kind, state, Trainers.Home(kind)).Replace("\n", " / ");
        }

        // Saves the Quick Craft and Smart Training icons side by side, four times enlarged.
        // Extra arguments are other stone hues (0..1) to compare.
        static string IconSheet(string[] hues) {
            var sprites = new List<Sprite> {
                EClass.sources.elements.map[HamAbility.QuickCraftId].GetSprite(),
                EClass.sources.elements.map[TrainAbility.ElementId].GetSprite()
            };
            if (!sprites[1] || sprites[1] == sprites[0] || sprites[1].texture == sprites[0].texture) return "ERROR the ability uses the Quick Craft icon";
            foreach (string hue in hues) sprites.Add(TrainIcon.Build(null, "variant", float.Parse(hue, System.Globalization.CultureInfo.InvariantCulture)));
            const int Zoom = 4, Cell = 44;
            var sheet = new Texture2D(sprites.Count * Cell * Zoom, Cell * Zoom, TextureFormat.RGBA32, false);
            var fill = new Color32[sheet.width * sheet.height];
            for (int i = 0; i < fill.Length; i++) fill[i] = new Color32(38, 30, 24, 255);
            sheet.SetPixels32(fill);
            for (int n = 0; n < sprites.Count; n++) {
                if (!sprites[n]) continue;
                var pixels = sprites[n].texture.isReadable ? sprites[n].texture : HamAbility.Pixels(sprites[n]);
                int left = n * Cell + (Cell - pixels.width) / 2, bottom = (Cell - pixels.height) / 2;
                for (int y = 0; y < pixels.height * Zoom; y++)
                    for (int x = 0; x < pixels.width * Zoom; x++) {
                        Color c = pixels.GetPixel(x / Zoom, y / Zoom);
                        if (c.a > 0f) sheet.SetPixel(left * Zoom + x, bottom * Zoom + y, Color.Lerp(new Color(.15f, .12f, .09f, 1f), new Color(c.r, c.g, c.b, 1f), c.a));
                    }
            }
            Directory.CreateDirectory(Plugin.DataDir);
            string file = Path.Combine(Plugin.DataDir, "train-icon.png");
            File.WriteAllBytes(file, sheet.EncodeToPNG());
            return "icons " + sprites.Count + " saved to " + file;
        }
    }

    // The sidebar on the left of the training window: every trainer, the ones that teach first.
    internal sealed class TrainSidebar {
        // Gap: the space between the sidebar and the window, as beside the game's own side windows.
        const float RowHeight = 28f, IconSize = 24f, PanelWidth = 250f, Gap = 13f;
        static float scrollY;
        internal RectTransform Root;
        RectTransform content;

        internal static TrainSidebar Attach(RectTransform window) {
            var panel = new TrainSidebar();
            var root = panel.Root = Ui.Node("HamTrainers", window);
            root.gameObject.AddComponent<LayoutElement>().ignoreLayout = true;
            root.Place(new Vector2(0, 0), new Vector2(0, 1), new Vector2(1, .5f), new Vector2(-Gap, 0), new Vector2(PanelWidth, 0));
            Ui.Paper(root);

            var title = Ui.Label(root, TrainText.T("똑똑한 훈련"), 14, Ui.Heading);
            title.rectTransform.Place(new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, 1), new Vector2(24, -16), new Vector2(-40, 22));
            var place = Ui.Label(root, EClass._zone.Name, 11, Ui.Dim, TextAnchor.MiddleRight);
            place.rectTransform.Place(new Vector2(0, 1), new Vector2(1, 1), new Vector2(1, 1), new Vector2(-22, -17), new Vector2(-120, 22));
            var rule = Ui.Box(root, "Rule", new Color(Ui.Tint.r, Ui.Tint.g, Ui.Tint.b, .28f));
            rule.raycastTarget = false;
            rule.rectTransform.Place(new Vector2(0, 1), new Vector2(1, 1), new Vector2(.5f, 1), new Vector2(0, -41), new Vector2(-40, 1));

            var scroll = Ui.Node("Scroll", root);
            scroll.Stretch(14, 20, 12, 50);
            scroll.gameObject.AddComponent<RectMask2D>();
            var catcher = scroll.gameObject.AddComponent<Image>();
            catcher.color = new Color(0, 0, 0, 0);
            var content = panel.content = Ui.Node("Content", scroll);
            content.Place(new Vector2(0, 1), new Vector2(1, 1), new Vector2(.5f, 1), Vector2.zero, Vector2.zero);
            var layout = content.gameObject.AddComponent<VerticalLayoutGroup>();
            layout.childControlHeight = true; layout.childControlWidth = true;
            layout.childForceExpandHeight = false; layout.childForceExpandWidth = true;
            layout.spacing = 0;
            content.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            var view = scroll.gameObject.AddComponent<ScrollRect>();
            view.content = content; view.viewport = scroll;
            view.horizontal = false; view.vertical = true;
            view.movementType = ScrollRect.MovementType.Clamped;
            view.scrollSensitivity = 30f;
            view.onValueChanged.AddListener(_ => { if (content) scrollY = content.anchoredPosition.y; });
            return panel;
        }

        internal void Refresh() {
            if (!content) return;
            for (int i = content.childCount - 1; i >= 0; i--) {
                var old = content.GetChild(i);
                old.SetParent(null, false);
                UnityEngine.Object.Destroy(old.gameObject);
            }
            var states = new Dictionary<TrainerKind, TrainState>(Trainers.All.Length);
            var open = new List<TrainerKind>();
            var closed = new List<TrainerKind>();
            foreach (var kind in Trainers.All) {
                var state = SmartTrain.StateOf(kind);
                states[kind] = state;
                (state == TrainState.Open ? open : closed).Add(kind);
            }
            // A trainer on this map comes first among those the player still has to meet.
            closed = closed.OrderBy(kind => states[kind] == TrainState.Here ? 0 : states[kind] == TrainState.Far ? 1 : 2).ToList();
            if (Trainers.RequireContract) {
                Section(TrainText.T("계약한 트레이너"), open, states);
                Section(TrainText.T("계약하지 않은 트레이너"), closed, states);
            } else {
                // Without the contract rule only the guild trainers can still be closed.
                Section(TrainText.T("트레이너"), open, states);
                Section(TrainText.T("길드원 전용"), closed, states);
            }
            LayoutRebuilder.ForceRebuildLayoutImmediate(content);
            float limit = Mathf.Max(0, content.rect.height - ((RectTransform)content.parent).rect.height);
            content.anchoredPosition = new Vector2(0, Mathf.Clamp(scrollY, 0, limit));
        }

        void Section(string title, List<TrainerKind> kinds, Dictionary<TrainerKind, TrainState> states) {
            if (kinds.Count == 0) return;
            var head = Row(RowHeight + 2);
            var label = Ui.Label(head, title, 12, Ui.Heading, TextAnchor.LowerLeft);
            label.rectTransform.Stretch(4, 4, 4, 0);
            var line = Ui.Box(head, "Line", new Color(Ui.Tint.r, Ui.Tint.g, Ui.Tint.b, .22f));
            line.raycastTarget = false;
            line.rectTransform.Place(new Vector2(0, 0), new Vector2(1, 0), new Vector2(.5f, 0), new Vector2(0, 1), new Vector2(-4, 1));
            foreach (var kind in kinds) Item(kind, states[kind]);
        }

        void Item(TrainerKind kind, TrainState state) {
            bool chosen = ReferenceEquals(SmartTrain.Kind, kind);
            var row = Row(RowHeight);
            row.name = kind.Id;
            var hit = row.gameObject.AddComponent<Image>();
            string id = kind.Id;
            Ui.Clickable(hit, () => { SE.Click(); SmartTrain.Select(id); }, chosen);

            string right = "";
            Color rightColor = Ui.Dim;
            if (state == TrainState.Here) { right = TrainText.T("이 맵"); rightColor = Ui.Good; }
            else if (state == TrainState.Far) { var home = Trainers.Home(kind); right = home != null ? home.Name : ""; }
            else if (state == TrainState.GuildOnly) right = TrainText.T("길드원 전용");
            var value = Ui.Label(row, right, 11, rightColor, TextAnchor.MiddleRight);
            value.rectTransform.Stretch(4, 0, 6, 0);
            Color ink = state == TrainState.Open || state == TrainState.Here ? Ui.Ink : Ui.Dim;
            var label = Ui.Label(row, kind.ShortName, 13, chosen ? Ui.Heading : ink);
            label.rectTransform.Stretch(8 + IconSize + 5, 0, 6 + (right.Length > 0 ? value.preferredWidth + 6 : 0), 0);
            label.horizontalOverflow = HorizontalWrapMode.Wrap;
            label.verticalOverflow = VerticalWrapMode.Truncate;

            Plugin.Guard("trainer icon", () => {
                var icon = Ui.Box(row, "Icon", Color.white);
                icon.raycastTarget = false;
                icon.preserveAspect = true;
                icon.rectTransform.Place(new Vector2(0, .5f), new Vector2(0, .5f), new Vector2(.5f, .5f), new Vector2(6 + IconSize / 2f, 0), new Vector2(IconSize, IconSize));
                KindIcon(kind, icon);
                if (state != TrainState.Open && state != TrainState.Here) icon.color = new Color(1, 1, 1, .55f);
            });
        }

        // The picture of a kind: a thing of the game, drawn by the game in its own material.
        internal static void KindIcon(TrainerKind kind, Image icon) {
            if (!icon) return;
            foreach (string id in kind.Icons) {
                if (!EClass.sources.cards.map.TryGetValue(id, out var card)) continue;
                card.SetImage(icon, null, card.GetColorInt(card.DefaultMaterial), false, 0, 0, null);
                icon.material = EClass.core.refs.matUIObj;
                icon.type = Image.Type.Simple;
                icon.preserveAspect = true;
                icon.enabled = true;
                return;
            }
            icon.enabled = false;
        }

        RectTransform Row(float height) {
            var row = Ui.Node("Row", content);
            var element = row.gameObject.AddComponent<LayoutElement>();
            element.minHeight = height; element.preferredHeight = height;
            return row;
        }
    }
}
