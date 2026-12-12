using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using Newtonsoft.Json;

namespace HamSmartStorage {
    internal sealed class SnapshotStore {
        public Dictionary<string, ZoneSnapshot> Zones = new Dictionary<string, ZoneSnapshot>(StringComparer.Ordinal);
    }

    internal sealed class ZoneSnapshot {
        public int ZoneUid;
        public string ZoneName;
        public bool IsTent;
        public string CapturedDate;
        public List<SnapBox> Boxes = new List<SnapBox>();
    }

    internal sealed class SnapBox {
        public int OwnerUid;
        public string Name;
        public int Kind;
        public int Capacity;
        public List<SnapItem> Items = new List<SnapItem>();
    }

    internal sealed class SnapItem {
        public string CardId;
        public int MatId;
        public int RefVal;
        public string Name;
        public string NameSingle;
        public string SearchName;
        public string RootCatId;
        public int Num;
        public int Charges;
        public int UnitPrice;
        public int Weight;
        public int Quality;
        public int EncLv;
        public int Blessed;
        public bool Identified;
        public bool Important;
        public bool Rotting;
        public bool Decayed;
        public int Sockets;
        public bool IsGene;
        public List<int> Elements = new List<int>();
        public List<string> ElementLines = new List<string>();
    }

    // Per-save read-only cache of visited player bases and tents.
    internal static class Snapshots {
        static string loadedGameId;
        static SnapshotStore cache;
        static readonly object saveLock = new object();
        static int saveVersion;

        static string SafeFileName(string id) {
            if (string.IsNullOrEmpty(id)) return "default";
            var sb = new StringBuilder(id.Length);
            foreach (char c in id)
                sb.Append(char.IsLetterOrDigit(c) || c == '-' || c == '_' ? c : '_');
            return sb.ToString();
        }

        static string StorePath() {
            return Path.Combine(Plugin.DataDir, "snapshots-" + SafeFileName(Game.id) + ".json");
        }

        static SnapshotStore Load() {
            string id = Game.id ?? "";
            if (cache != null && loadedGameId == id) return cache;
            loadedGameId = id;
            cache = new SnapshotStore();
            try {
                string path = StorePath();
                lock (saveLock) {
                    if (File.Exists(path)) {
                        var parsed = JsonConvert.DeserializeObject<SnapshotStore>(File.ReadAllText(path, Encoding.UTF8));
                        if (parsed != null && parsed.Zones != null) cache = parsed;
                    }
                }
            } catch (Exception e) {
                Plugin.Warn("Snapshot load failed: " + e.Message);
            }
            return cache;
        }

        static void WriteSnapshotFile(string dir, string path, SnapshotStore payload) {
            Directory.CreateDirectory(dir);
            string tmp = path + ".tmp";
            File.WriteAllText(tmp, JsonConvert.SerializeObject(payload, Formatting.None), Encoding.UTF8);
            if (File.Exists(path)) File.Delete(path);
            File.Move(tmp, path);
        }

        static void Save(SnapshotStore store, bool sync) {
            string dir = Plugin.DataDir;
            string path = StorePath();
            var copy = new SnapshotStore {
                Zones = new Dictionary<string, ZoneSnapshot>(store.Zones, StringComparer.Ordinal)
            };
            int version = Interlocked.Increment(ref saveVersion);
            if (sync) {
                try {
                    lock (saveLock) {
                        WriteSnapshotFile(dir, path, copy);
                    }
                } catch (Exception e) {
                    Plugin.Warn("Snapshot save failed: " + e.Message);
                }
                return;
            }
            ThreadPool.QueueUserWorkItem(_ => {
                try {
                    lock (saveLock) {
                        if (version != Volatile.Read(ref saveVersion)) return;
                        WriteSnapshotFile(dir, path, copy);
                    }
                } catch (Exception e) {
                    Plugin.Warn("Snapshot save failed: " + e.Message);
                }
            });
        }

        internal static void ResetCache() {
            Interlocked.Increment(ref saveVersion);
            lock (saveLock) {
                cache = null;
                loadedGameId = null;
            }
        }

        internal static void CaptureCurrentZone() {
            CaptureCurrentZone(null, false);
        }

        internal static void CaptureCurrentZoneSync() {
            CaptureCurrentZone(null, true);
        }

        internal static void CaptureCurrentZone(List<StorageBox> preScanned, bool sync = false) {
            var p = Plugin.Instance;
            if (!p || !p.SaveSnapshots.Value) return;
            if (!EClass.core || !EClass.core.IsGameStarted || EClass.game == null || EClass.game.isLoading) return;
            if (!StorageData.IsLiveZone()) return;
            var zone = EClass._zone;
            if (zone == null) return;

            var boxes = preScanned ?? StorageData.ScanBoxes(false, false);
            var date = EClass.world != null && EClass.world.date != null
                ? EClass.world.date.year + "/" + EClass.world.date.month + "/" + EClass.world.date.day
                : "";
            var snap = new ZoneSnapshot {
                ZoneUid = zone.uid,
                ZoneName = string.IsNullOrEmpty(zone.Name) ? zone.id : zone.Name,
                IsTent = zone is Zone_Tent,
                CapturedDate = date
            };
            foreach (var box in boxes) {
                // Skip locked chests and global cross-zone chests (shipping/delivery/deposit).
                if (box.State == BoxState.Locked || box.GlobalBacking) continue;
                var sb = new SnapBox {
                    OwnerUid = box.Owner.uid,
                    Name = box.Name,
                    Kind = (int)box.Kind,
                    Capacity = box.Capacity
                };
                foreach (Thing t in box.Backing.things) {
                    if (t == null || t.isDestroyed || t.Num <= 0) continue;
                    var root = t.category != null ? t.category.GetRoot() : null;
                    bool hasDecay = t.trait != null && t.trait.Decay != 0 && t.MaxDecay > 0;
                    var item = new SnapItem {
                        CardId = t.id,
                        MatId = t.material != null ? t.material.id : 0,
                        RefVal = t.refVal,
                        Name = t.Name ?? t.id,
                        NameSingle = t.GetName(NameStyle.Full, 1) ?? (t.Name ?? t.id),
                        SearchName = t.source != null ? (t.source.GetSearchName(false) ?? "") : "",
                        RootCatId = root != null ? root.id : "other",
                        Num = t.Num,
                        Charges = t.c_charges,
                        UnitPrice = t.GetPrice(),
                        Weight = t.ChildrenAndSelfWeight,
                        Quality = (int)t.rarity,
                        EncLv = t.encLV,
                        Blessed = (int)t.blessedState,
                        Identified = t.IsIdentified,
                        Important = t.c_isImportant,
                        Rotting = hasDecay && t.IsRotting,
                        Decayed = hasDecay && t.IsDecayed,
                        Sockets = t.sockets != null ? t.sockets.Count : 0,
                        IsGene = t.trait is TraitGene
                    };
                    StorageData.CollectElements(t, item.Elements, null, item.ElementLines);
                    sb.Items.Add(item);
                }
                snap.Boxes.Add(sb);
            }
            var store = Load();
            store.Zones[zone.uid.ToString()] = snap;
            Save(store, sync);
        }

        internal static List<ZoneSnapshot> ListOtherZones() {
            var p = Plugin.Instance;
            if (!p || !p.SaveSnapshots.Value) return new List<ZoneSnapshot>();
            bool tents = p.IncludeTentSnapshots.Value;
            int currentUid = EClass._zone != null ? EClass._zone.uid : -1;
            return Load().Zones.Values
                .Where(z => z != null && z.ZoneUid != currentUid && (tents || !z.IsTent))
                .OrderBy(z => z.IsTent ? 1 : 0)
                .ThenBy(z => z.ZoneName, StringComparer.CurrentCultureIgnoreCase)
                .ToList();
        }

        internal static void Remove(int zoneUid) {
            var store = Load();
            if (store.Zones.Remove(zoneUid.ToString())) Save(store, false);
        }

        internal static int CountVisibleItems(ZoneSnapshot snap) {
            int total = 0;
            foreach (var box in snap.Boxes) {
                if (!StorageData.KindEnabled((ContainerKind)box.Kind)) continue;
                total += box.Items.Count;
            }
            return total;
        }

        internal static List<StorageEntry> ToEntries(ZoneSnapshot snap) {
            var list = new List<StorageEntry>();
            if (snap == null) return list;
            var cardMap = EClass.sources.cards.map;
            var catMap = EClass.sources.categories.map;

            foreach (var box in snap.Boxes) {
                if (!StorageData.KindEnabled((ContainerKind)box.Kind)) continue;
                foreach (var item in box.Items) {
                    var cardRow = cardMap.TryGetValue(item.CardId);
                    var catRow = catMap.TryGetValue(item.RootCatId);
                    string name = item.Name ?? item.CardId;
                    var entry = new StorageEntry {
                        IsSnapshot = true,
                        Snap = item,
                        Snapshot = snap,
                        CardId = item.CardId,
                        MatId = item.MatId,
                        RefVal = item.RefVal,
                        Name = name,
                        NameSingle = string.IsNullOrEmpty(item.NameSingle) ? name : item.NameSingle,
                        RootCatId = item.RootCatId ?? "other",
                        CatSort = cardRow != null && cardRow.Category != null ? cardRow.Category.sortVal : (catRow != null ? catRow.sortVal : 99999),
                        SourceIndex = cardRow != null ? cardRow._index : 0,
                        Num = item.Num,
                        Charges = item.Charges,
                        UnitPrice = item.UnitPrice,
                        Weight = item.Weight,
                        Quality = item.Quality,
                        EncLv = item.EncLv,
                        Freshness = item.Decayed ? 0f : (item.Rotting ? .2f : 2f),
                        HasDecay = item.Rotting || item.Decayed,
                        IsRotting = item.Rotting,
                        IsDecayed = item.Decayed,
                        IsBlessed = item.Blessed == (int)BlessedState.Blessed,
                        IsCursed = item.Blessed == (int)BlessedState.Cursed || item.Blessed == (int)BlessedState.Doomed,
                        IsIdentified = item.Identified,
                        IsImportant = item.Important,
                        HasSockets = item.Sockets > 0,
                        SocketCount = item.Sockets,
                        IsGene = item.IsGene,
                        ContainerKey = "snapbox:" + snap.ZoneUid + ":" + box.OwnerUid,
                        ContainerName = box.Name ?? "",
                        ZoneName = snap.ZoneName ?? ""
                    };
                    if (item.Elements != null && item.Elements.Count > 0) {
                        entry.SetElementIds(item.Elements);
                    }
                    list.Add(entry);
                }
            }
            return list;
        }
    }
}
