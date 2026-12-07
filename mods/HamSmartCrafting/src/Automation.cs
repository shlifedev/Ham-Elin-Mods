using System;
using System.IO;
using System.Linq;
using System.Text;
using UnityEngine;
using UnityEngine.UI;

namespace HamSmartCrafting {
    // Test entry for the QA harness (scripts/qa: `call|HamSmartCrafting.Automation|Run|<step>`).
    // It drives the same code paths as the player's clicks and never runs on its own.
    public static class Automation {
        public static string Run(string step) {
            var p = (step ?? "").Split('|');
            switch (p[0]) {
                case "open": SmartCraft.Open(); return "opened";
                // guide|step: the test entry of the guide window (HamGuideWindow.Automate) with this mod's guide:
                // open[|page], close, state, books, book|id[|page], menu[|off], seen[|clear], doors, lang[|code], clips and more.
                case "guide": return HamShared.HamGuideWindow.Automate(Guide.Book, p.Length < 2 ? "state" : step.Substring(step.IndexOf('|') + 1));
                case "ability": {
                    var element = EClass.pc.elements.GetElement(SmartAbility.ElementId);
                    if (element == null) return "ERROR ability missing";
                    return element.GetType().Name + " " + element.Name + " | " + element.source.GetDetail();
                }
                case "use-ability": {
                    var pc = EClass.pc;
                    var act = pc.elements.GetElement(SmartAbility.Alias)?.act ?? ACT.Create(SmartAbility.Alias);
                    var cost = act.GetCost(pc);
                    string before = act.GetType().Name + " value=" + act.Value + " potential=" + act.vPotential + " cost=" + cost.type + ":" + cost.cost
                        + " cooldown=" + pc.HasCooldown(act.id) + " valid=" + act.ValidatePerform(pc, null, null) + " chance=" + pc.CalcCastingChance(act, 1);
                    bool turn = pc.UseAbility(act);
                    return (SmartCraft.Layer ? "" : "ERROR ") + before + " => turn=" + turn + " window=" + (SmartCraft.Layer ? "open" : "closed");
                }
                case "vanilla": EClass.ui.AddLayer<LayerCraft>().SetFactory(null); return "vanilla quick craft";
                case "vanilla-station": {
                    var thing = EClass._map.things.FirstOrDefault(t => t.id == p[1] && t.IsInstalled);
                    if (thing == null) return "ERROR no installed " + p[1];
                    if (thing.trait is TraitCrafter crafter && !crafter.IsFactory) LayerDragGrid.CreateCraft(crafter);
                    else EClass.ui.AddLayer<LayerCraft>().SetFactory(thing);
                    return "vanilla " + thing.Name;
                }
                case "stations":
                    return string.Join("; ", EClass._map.things.Where(t => t.IsInstalled && t.trait is TraitCrafter)
                        .Select(t => t.id + ":" + t.trait.GetType().Name + "@" + t.pos.x + "," + t.pos.z));
                case "icon": {
                    // Saves the Quick Craft icon and the Smart Craft icon side by side, four times enlarged.
                    var quick = EClass.sources.elements.map[6012].GetSprite();
                    var smart = EClass.sources.elements.map[SmartAbility.ElementId].GetSprite();
                    if (smart == quick || smart.texture == quick.texture) return "ERROR the ability uses the Quick Craft icon";
                    var plain = HamShared.HamAbility.Pixels(quick);
                    var red = smart.texture;
                    int w = red.width, h = red.height;
                    const int Zoom = 4;
                    var sheet = new Texture2D(w * 2 * Zoom, h * Zoom, TextureFormat.RGBA32, false);
                    for (int y = 0; y < h * Zoom; y++)
                        for (int x = 0; x < w * 2 * Zoom; x++) {
                            int sx = x / Zoom, sy = y / Zoom;
                            sheet.SetPixel(x, y, sx < w ? plain.GetPixel(sx, sy) : red.GetPixel(sx - w, sy));
                        }
                    Directory.CreateDirectory(Plugin.DataDir);
                    string file = Path.Combine(Plugin.DataDir, "ability-icon.png");
                    File.WriteAllBytes(file, sheet.EncodeToPNG());
                    return "icon " + w + "x" + h + " saved to " + file;
                }
                case "sheet": {
                    // Draws every sprite of a sprite sheet into one picture, twice enlarged, and lists their names:
                    // sheet|<resource path>|<file name>. Used to choose art for the mod's icons.
                    var sprites = Resources.LoadAll<Sprite>(p[1]);
                    if (sprites.Length == 0) return "ERROR no sprites at " + p[1];
                    int cell = 0;
                    foreach (var s in sprites) cell = Mathf.Max(cell, Mathf.Max((int)s.textureRect.width, (int)s.textureRect.height));
                    const int Scale = 2, Columns = 12;
                    int pitch = (cell + 2) * Scale, rows = (sprites.Length + Columns - 1) / Columns;
                    var board = new Texture2D(Columns * pitch, rows * pitch, TextureFormat.RGBA32, false);
                    var fill = new Color32[board.width * board.height];
                    for (int i = 0; i < fill.Length; i++) fill[i] = new Color32(120, 120, 120, 255);
                    board.SetPixels32(fill);
                    var names = new StringBuilder();
                    for (int i = 0; i < sprites.Length; i++) {
                        var pixels = HamShared.HamAbility.Pixels(sprites[i]);
                        int left = i % Columns * pitch + Scale, top = (rows - 1 - i / Columns) * pitch + Scale;
                        for (int y = 0; y < pixels.height * Scale; y++)
                            for (int x = 0; x < pixels.width * Scale; x++) {
                                Color c = pixels.GetPixel(x / Scale, y / Scale);
                                if (c.a > 0f) board.SetPixel(left + x, top + y, Color.Lerp(new Color(.47f, .47f, .47f, 1f), new Color(c.r, c.g, c.b, 1f), c.a));
                            }
                        names.Append(i).Append(" r").Append(i / Columns).Append(" c").Append(i % Columns).Append("  ").Append(sprites[i].name)
                            .Append("  ").Append(pixels.width).Append('x').Append(pixels.height).Append('\n');
                        UnityEngine.Object.Destroy(pixels);
                    }
                    Directory.CreateDirectory(Plugin.DataDir);
                    File.WriteAllBytes(Path.Combine(Plugin.DataDir, p[2] + ".png"), board.EncodeToPNG());
                    File.WriteAllText(Path.Combine(Plugin.DataDir, p[2] + ".txt"), names.ToString());
                    return "sheet " + sprites.Length + " sprites, cell " + cell + " saved to " + Path.Combine(Plugin.DataDir, p[2] + ".png");
                }
                case "cards": {
                    // Lists card ids that match a pattern: cards|<regex>.
                    var pattern = new System.Text.RegularExpressions.Regex(p[1]);
                    return string.Join("; ", EClass.sources.cards.map.Values.Where(row => pattern.IsMatch(row.id)).Take(120).Select(row => row.id + "=" + row.GetName()));
                }
                case "dump": {
                    Directory.CreateDirectory(Plugin.DataDir);
                    string path = Path.Combine(Plugin.DataDir, p[1] + ".txt");
                    var text = new StringBuilder();
                    foreach (var layer in EClass.ui.layers) Dump(layer.transform, 0, text, p.Length > 2 ? int.Parse(p[2]) : 99);
                    File.WriteAllText(path, text.ToString());
                    return "dumped " + EClass.ui.layers.Count + " layers to " + path;
                }
                default: return HamShared.HamAbilitySlots.Automate(p) ?? SmartCraft.Automate(p);
            }
        }

        static void Dump(Transform t, int depth, StringBuilder text, int maxDepth) {
            text.Append(' ', depth * 2).Append(t.gameObject.activeSelf ? "" : "(off) ").Append(t.name);
            if (t is RectTransform r)
                text.Append("  pos=").Append(r.anchoredPosition).Append(" size=").Append(r.rect.size).Append(" anchor=").Append(r.anchorMin).Append(r.anchorMax).Append(" pivot=").Append(r.pivot);
            foreach (var c in t.GetComponents<Component>()) {
                if (!c || c is Transform || c is CanvasRenderer) continue;
                text.Append("  [").Append(c.GetType().Name);
                if (c is Text label) text.Append(" \"").Append((label.text ?? "").Replace("\n", "\\n")).Append("\" font=").Append(label.font ? label.font.name : "-").Append(" size=").Append(label.fontSize).Append(" color=").Append(ColorUtility.ToHtmlStringRGBA(label.color)).Append(" align=").Append(label.alignment);
                else if (c is Image image) text.Append(" sprite=").Append(image.sprite ? image.sprite.name : "-").Append(" color=").Append(ColorUtility.ToHtmlStringRGBA(image.color)).Append(" type=").Append(image.type);
                else if (c is LayoutGroup group) text.Append(" padding=").Append(group.padding).Append(" align=").Append(group.childAlignment);
                else if (c is LayoutElement element) text.Append(" min=").Append(element.minWidth).Append('x').Append(element.minHeight).Append(" pref=").Append(element.preferredWidth).Append('x').Append(element.preferredHeight).Append(" flex=").Append(element.flexibleWidth).Append('x').Append(element.flexibleHeight);
                text.Append(']');
            }
            text.Append('\n');
            if (depth >= maxDepth) return;
            for (int i = 0; i < t.childCount; i++) Dump(t.GetChild(i), depth + 1, text, maxDepth);
        }
    }
}
