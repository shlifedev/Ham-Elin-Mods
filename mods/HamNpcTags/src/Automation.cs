using System;
using System.Collections.Generic;
using HamShared;

namespace HamNpcTags {
    // Test entry called by the QA harness (call|HamNpcTags.Automation|Run|<step>).
    public static class Automation {
        public static string Run(string step) {
            try {
                if (string.IsNullOrEmpty(step)) return "ERROR empty step";
                var parts = step.Split('|');
                var cfg = Plugin.Instance;
                if (!cfg) return "ERROR plugin not loaded";

                switch (parts[0]) {
                    case "hooks":
                        return Plugin.HookFailures.Count == 0
                            ? "OK hooks=0"
                            : "ERROR failed hooks: " + string.Join(", ", Plugin.HookFailures);

                    case "count":
                        TagOverlay.Refresh();
                        return "OK count=" + TagOverlay.ActiveCount;

                    case "dump":
                        TagOverlay.Refresh();
                        var rows = TagOverlay.DumpVisible();
                        return "OK count=" + rows.Count + (rows.Count > 0 ? " :: " + string.Join(" ; ", rows) : "");

                    case "set":
                        return SetConfig(cfg, parts);

                    case "options":
                        if (parts.Length >= 2 && parts[1] == "open") {
                            HamOptions.Open(Plugin.OptionsId);
                            return "OK options open";
                        }
                        if (parts.Length >= 2 && parts[1] == "close") {
                            HamOptions.Close();
                            return "OK options close";
                        }
                        return HamOptions.Automate(step.Substring("options|".Length));

                    case "lang":
                        if (parts.Length < 2) return "ERROR usage lang|<code>";
                        EClass.core.SetLang(parts[1]);
                        TagOverlay.InvalidateCache();
                        TagOverlay.Refresh();
                        return "OK lang=" + Lang.langCode;

                    case "move-cluster":
                        return MoveToCluster(cfg);

                    case "metrics":
                        return DumpMetrics(cfg);

                    case "ui-tree":
                        return DumpUiTree();

                    case "zoom":
                        if (parts.Length < 2) return "ERROR usage zoom|<percent>";
                        int pct = int.Parse(parts[1]);
                        EClass.game.config.defaultZoom = pct;
                        EClass.screen.SetZoom(pct * 0.01f);
                        TagOverlay.Refresh();
                        return "OK zoom=" + EClass.screen.Zoom.ToString("F2") + " ortho=" + EClass.scene.cam.orthographicSize.ToString("F2");

                    case "goto-id":
                        if (parts.Length < 2) return "ERROR usage goto-id|<charaId>";
                        return MoveToCharaId(parts[1]);

                    case "move-xy":
                        if (parts.Length < 3) return "ERROR usage move-xy|<x>|<z>";
                        return MoveToXY(int.Parse(parts[1]), int.Parse(parts[2]));

                    case "hour":
                        if (parts.Length < 2) return "ERROR usage hour|<0-23>";
                        EClass.world.date.hour = int.Parse(parts[1]);
                        EClass.scene.OnChangeHour();
                        return "OK hour=" + EClass.world.date.hour;

                    case "list-tagged":
                        return ListAllTagged(cfg);

                    case "reset":
                        cfg.Enabled.Value = (bool)cfg.Enabled.DefaultValue;
                        cfg.ZoneScope.Value = (int)cfg.ZoneScope.DefaultValue;
                        cfg.LabelStyle.Value = (int)cfg.LabelStyle.DefaultValue;
                        cfg.ShowTrainerSpecialty.Value = (bool)cfg.ShowTrainerSpecialty.DefaultValue;
                        cfg.ShowServices.Value = (bool)cfg.ShowServices.DefaultValue;
                        cfg.ShowUnique.Value = (bool)cfg.ShowUnique.DefaultValue;
                        cfg.ShowGuards.Value = (bool)cfg.ShowGuards.DefaultValue;
                        cfg.ShowParty.Value = (bool)cfg.ShowParty.DefaultValue;
                        cfg.ShowCitizens.Value = (bool)cfg.ShowCitizens.DefaultValue;
                        cfg.FontSize.Value = (int)cfg.FontSize.DefaultValue;
                        cfg.BackgroundOpacity.Value = (int)cfg.BackgroundOpacity.DefaultValue;
                        cfg.OffsetY.Value = (int)cfg.OffsetY.DefaultValue;
                        cfg.ColorByRole.Value = (bool)cfg.ColorByRole.DefaultValue;
                        TagOverlay.InvalidateCache();
                        TagOverlay.Refresh();
                        return "OK reset";

                    default:
                        return "ERROR unknown step: " + step;
                }
            } catch (Exception e) {
                return "ERROR " + e.GetType().Name + ": " + e.Message;
            }
        }

        static string SetConfig(Plugin cfg, string[] parts) {
            if (parts.Length < 3) return "ERROR usage set|<key>|<value>";
            string key = parts[1], val = parts[2];
            switch (key) {
                case "enabled": cfg.Enabled.Value = bool.Parse(val); break;
                case "scope": cfg.ZoneScope.Value = int.Parse(val); break;
                case "style": cfg.LabelStyle.Value = int.Parse(val); break;
                case "trainerSpec": cfg.ShowTrainerSpecialty.Value = bool.Parse(val); break;
                case "services": cfg.ShowServices.Value = bool.Parse(val); break;
                case "unique": cfg.ShowUnique.Value = bool.Parse(val); break;
                case "guards": cfg.ShowGuards.Value = bool.Parse(val); break;
                case "party": cfg.ShowParty.Value = bool.Parse(val); break;
                case "citizens": cfg.ShowCitizens.Value = bool.Parse(val); break;
                case "fontSize": cfg.FontSize.Value = int.Parse(val); break;
                case "opacity": cfg.BackgroundOpacity.Value = int.Parse(val); break;
                case "offsetY": cfg.OffsetY.Value = int.Parse(val); break;
                case "colorByRole": cfg.ColorByRole.Value = bool.Parse(val); break;
                default: return "ERROR unknown key: " + key;
            }
            TagOverlay.InvalidateCache();
            TagOverlay.Refresh();
            return "OK set " + key + "=" + val + " count=" + TagOverlay.ActiveCount;
        }

        static string MoveToCluster(Plugin cfg) {
            if (EClass._map == null || EClass.pc == null) return "ERROR no map";
            var tagged = new List<Chara>();
            foreach (var c in EClass._map.charas) {
                if (TagClassifier.Classify(c, cfg) != TagKind.None) tagged.Add(c);
            }
            if (tagged.Count == 0) return "ERROR no tagged npcs in zone " + (EClass._zone != null ? EClass._zone.id : "?");
            Chara best = tagged[0];
            int bestScore = -1;
            for (int i = 0; i < tagged.Count; i++) {
                bool outdoor = !tagged[i].Cell.HasRoof;
                int score = outdoor ? 5 : 0;
                for (int j = 0; j < tagged.Count; j++) {
                    if (tagged[i].pos.Distance(tagged[j].pos) <= 12 && !tagged[j].Cell.HasRoof) score++;
                }
                if (score > bestScore) { bestScore = score; best = tagged[i]; }
            }
            var dest = best.pos.GetNearestPoint(allowBlock: false, allowChara: false);
            if (dest != null && dest.IsValid) {
                EClass.pc.MoveImmediate(dest, focus: true, cancelAI: true);
            }
            return "OK cluster=" + best.id + " score=" + bestScore + " total=" + tagged.Count;
        }

        static string MoveToCharaId(string id) {
            if (EClass._map == null || EClass.pc == null) return "ERROR no map";
            foreach (var c in EClass._map.charas) {
                if (c != null && c.id == id && c.ExistsOnMap && !c.isDead) {
                    var dest = c.pos.GetNearestPoint(allowBlock: false, allowChara: false);
                    if (dest != null && dest.IsValid) {
                        EClass.pc.MoveImmediate(dest, focus: true, cancelAI: true);
                    }
                    return "OK goto=" + c.id + " pcc=" + c.IsPCC + " pos=" + c.pos;
                }
            }
            return "ERROR not found: " + id;
        }

        static string MoveToXY(int x, int z) {
            if (EClass._map == null || EClass.pc == null) return "ERROR no map";
            var pt = new Point(x, z);
            if (!pt.IsValid) return "ERROR invalid point";
            var dest = pt.GetNearestPoint(allowBlock: false, allowChara: false);
            if (dest != null && dest.IsValid) {
                EClass.pc.MoveImmediate(dest, focus: true, cancelAI: true);
            }
            return "OK pos=" + EClass.pc.pos;
        }

        static string ListAllTagged(Plugin cfg) {
            if (EClass._map == null) return "ERROR no map";
            var items = new List<string>();
            foreach (var c in EClass._map.charas) {
                var kind = TagClassifier.Classify(c, cfg);
                if (kind == TagKind.None) continue;
                items.Add(c.id + "(" + kind + "," + (c.Cell.HasRoof ? "in" : "out") + "," + c.pos.x + "," + c.pos.z + ")");
            }
            return "OK total=" + items.Count + " :: " + string.Join(" ; ", items);
        }

        static string DumpMetrics(Plugin cfg) {
            if (EClass._map == null) return "ERROR no map";
            var lines = new List<string>();
            var cam = EClass.scene.cam ? EClass.scene.cam : UnityEngine.Camera.main;
            // Include PC (always PCC) plus visible tagged NPCs to compare PCC vs pass metrics.
            var sample = new List<Chara>();
            if (EClass.pc != null && EClass.pc.renderer != null && EClass.pc.renderer.isSynced) sample.Add(EClass.pc);
            foreach (var c in EClass._map.charas) {
                if (c == null || c.IsPC || c.renderer == null || !c.renderer.isSynced) continue;
                if (TagClassifier.Classify(c, cfg) == TagKind.None && !c.IsPCC) continue;
                sample.Add(c);
                if (sample.Count >= 6) break;
            }
            foreach (var c in sample) {
                var r = c.renderer;
                var d = r.data;
                string actorInfo = r.hasActor && r.actor != null
                    ? string.Format("actor={0:F2},{1:F2} srCenter={2:F2},{3:F2} srMinY={4:F2}",
                        r.actor.transform.position.x, r.actor.transform.position.y,
                        r.actor.sr ? r.actor.sr.bounds.center.x : 0f,
                        r.actor.sr ? r.actor.sr.bounds.center.y : 0f,
                        r.actor.sr ? r.actor.sr.bounds.min.y : 0f)
                    : "noActor";
                string orbitInfo = "";
                var oc = r.orbit as TCOrbitChara;
                if (oc != null && oc.goIcon != null) {
                    orbitInfo = string.Format(" iconLocal={0:F2},{1:F2}",
                        oc.goIcon.transform.localPosition.x, oc.goIcon.transform.localPosition.y);
                }
                lines.Add(string.Format("{0}(pcc={1},pass={2}): pos={3:F2},{4:F2} off={5:F2},{6:F2} size={7:F2},{8:F2} {9}{10}",
                    c.id, c.IsPCC, r.usePass,
                    r.position.x, r.position.y,
                    d != null ? d.offset.x : 0f, d != null ? d.offset.y : 0f,
                    d != null ? d.size.x : 0f, d != null ? d.size.y : 0f,
                    actorInfo, orbitInfo));
            }
            return "OK zoom=" + EClass.screen.Zoom.ToString("F2") + " uiScale=" + EClass.core.uiScale.ToString("F2") + " :: " + string.Join(" || ", lines);
        }

        static string DumpUiTree() {
            var ui = EClass.ui;
            if (!ui || !ui.canvas) return "ERROR no canvas";
            var ct = ui.canvas.transform;
            var items = new List<string>();
            for (int i = 0; i < ct.childCount; i++) {
                var ch = ct.GetChild(i);
                var c = ch.GetComponent<UnityEngine.Canvas>();
                string extra = c ? ("(Canvas order=" + c.sortingOrder + ")") : "";
                items.Add(i + ":" + ch.name + (ch.gameObject.activeSelf ? "" : "[off]") + extra);
            }
            string rdParent = ui.rectDynamic && ui.rectDynamic.parent ? ui.rectDynamic.parent.name : "?";
            string wParent = ui.widgets && ui.widgets.transform.parent ? ui.widgets.transform.parent.name : "?";
            string lfParent = ui.layerFloat && ui.layerFloat.transform.parent ? ui.layerFloat.transform.parent.name : "?";
            return "OK canvas=" + ct.name + "(order=" + ui.canvas.sortingOrder + ") rdParent=" + rdParent + " wParent=" + wParent + " lfParent=" + lfParent + " :: " + string.Join(" | ", items);
        }
    }
}
