using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;

namespace HamSmartStorage {
    internal enum ContainerKind {
        Normal = 0,
        Cooler = 1,
        Shared = 2,
        Shop = 3,
        Shipping = 4,
        Delivery = 5,
        Salary = 6,
        Deposit = 7,
        Processor = 8,
        Mannequin = 9
    }

    internal enum BoxState { Ready, Locked, Blocked }

    internal enum StatusFilter {
        All,
        Blessed,
        Cursed,
        Unidentified,
        Rotting,
        Important,
        Socketed,
        Gene
    }

    internal enum SortKind {
        Category,
        Name,
        Count,
        Value,
        Weight,
        Quality,
        Freshness,
        Container
    }

    internal sealed class StorageBox {
        internal string Key;
        internal Thing Owner;
        internal Thing Backing;
        internal ContainerKind Kind;
        internal BoxState State;
        internal string Name;
        internal int Used;
        internal int Capacity;
        internal int Distance;
        internal int Priority;
        internal bool Ready => State == BoxState.Ready;
        internal bool GlobalBacking => Kind == ContainerKind.Shipping || Kind == ContainerKind.Delivery || Kind == ContainerKind.Deposit;
        internal bool AllowAutoDeposit => Kind == ContainerKind.Normal || Kind == ContainerKind.Cooler || Kind == ContainerKind.Shared;
    }

    internal sealed class StorageCategory {
        internal string Id;
        internal string Name;
        internal int SortVal;
        internal int Count;
        internal Thing SampleThing;
        internal RenderRow SampleRow;
        internal int SampleTint;
    }

    internal sealed class StorageEntry {
        internal bool IsSnapshot;
        internal StorageBox Box;
        internal Thing Thing;
        internal SnapItem Snap;
        internal ZoneSnapshot Snapshot;
        internal string CardId;
        internal int MatId;
        internal string Name;
        internal string NameSingle;
        internal string SearchBlob;
        internal string RootCatId;
        internal string RootCatName;
        internal int CatSort;
        internal int SourceIndex;
        internal int Num;
        internal int Charges;
        internal int UnitPrice;
        internal long TotalValue;
        internal int Weight;
        internal int Quality;
        internal int EncLv;
        internal float Freshness;
        internal bool HasDecay;
        internal bool IsRotting;
        internal bool IsDecayed;
        internal bool IsBlessed;
        internal bool IsCursed;
        internal bool IsIdentified;
        internal bool IsImportant;
        internal bool HasSockets;
        internal int SocketCount;
        internal bool IsGene;
        internal string ContainerKey;
        internal string ContainerName;
        internal string ZoneName;
        internal string GroupKey;
        internal readonly List<int> ElementIds = new List<int>();
    }

    internal sealed class StorageGroup {
        internal string Key;
        internal StorageEntry Lead;
        internal readonly List<StorageEntry> Entries = new List<StorageEntry>();
        internal int TotalNum;
        internal int TotalCharges;
        internal bool HasMultiple => Entries.Count > 1;
    }

    internal enum EffectGroup {
        Attribute = 0,
        Combat = 1,
        Resist = 2,
        Skill = 3,
        Food = 4,
        Enchant = 5,
        Other = 6
    }

    internal sealed class EffectOption {
        internal int Id;
        internal string Name;
        internal int Count;
        internal EffectGroup Group;
    }

    internal static class StorageData {
        internal static bool IsLiveZone() {
            return EClass._zone != null && EClass._map != null && EClass._zone.IsPCFactionOrTent && !EClass._zone.IsRegion;
        }

        internal static bool KindEnabled(ContainerKind kind) {
            var p = Plugin.Instance;
            if (!p) return kind == ContainerKind.Normal || kind == ContainerKind.Cooler;
            switch (kind) {
                case ContainerKind.Cooler: return p.IncludeCoolers.Value;
                case ContainerKind.Shared: return p.IncludeShared.Value;
                case ContainerKind.Shop: return p.IncludeShop.Value;
                case ContainerKind.Shipping: return p.IncludeShipping.Value;
                case ContainerKind.Delivery: return p.IncludeDelivery.Value;
                case ContainerKind.Salary: return p.IncludeSalary.Value;
                case ContainerKind.Deposit: return p.IncludeDeposit.Value;
                case ContainerKind.Processor: return p.IncludeProcessors.Value;
                case ContainerKind.Mannequin: return p.IncludeMannequins.Value;
                default: return true;
            }
        }

        internal static bool TryClassify(Thing owner, out ContainerKind kind, out Thing backing) {
            kind = ContainerKind.Normal;
            backing = owner;
            if (owner == null || owner.isDestroyed || !owner.IsInstalled || owner.isNPCProperty) return false;
            var trait = owner.trait;
            if (trait == null || !trait.IsContainer) return false;
            // Skip enemy/shop/practice/non-storage containers and unopened creature crates.
            if (trait is TraitChestMerchant || trait is TraitChestPractice || trait is TraitCoffin
                || trait is TraitToolBelt || trait is TraitMixedFood) return false;
            if (trait is TraitBaseContainer bc && bc.HasChara) return false;

            if (trait is TraitShippingChest) {
                kind = ContainerKind.Shipping;
                backing = EClass.game.cards.container_shipping ?? owner;
            } else if (trait is TraitDeliveryChest) {
                kind = ContainerKind.Delivery;
                backing = EClass.game.cards.container_deliver ?? owner;
            } else if (trait is TraitDeposit) {
                kind = ContainerKind.Deposit;
                backing = EClass.game.cards.container_deposit ?? owner;
            } else if (trait is TraitSalaryChest) {
                kind = ContainerKind.Salary;
            } else if (trait is TraitMannequin) {
                kind = ContainerKind.Mannequin;
            } else if (trait is TraitBrewery || trait is TraitBeekeep) {
                kind = ContainerKind.Processor;
            } else if (trait is TraitContainerShop || owner.isSale) {
                kind = ContainerKind.Shop;
            } else if (trait is TraitContainerShared || owner.IsSharedContainer) {
                kind = ContainerKind.Shared;
            } else if (trait is TraitFridge || trait is TraitCoolerBox || trait.IsFridge) {
                kind = ContainerKind.Cooler;
            }
            if (backing == null || backing.things == null) return false;
            return true;
        }

        internal static List<StorageBox> ScanBoxes(bool applyConfigFilter) {
            var result = new List<StorageBox>();
            if (!IsLiveZone() || EClass.pc == null) return result;
            var byBacking = new Dictionary<Thing, StorageBox>();

            foreach (Thing thing in EClass._map.things) {
                if (!TryClassify(thing, out var kind, out var backing)) continue;
                if (applyConfigFilter && !KindEnabled(kind)) continue;
                var box = MakeBox(thing, backing, kind);
                if (byBacking.TryGetValue(backing, out var existing)) {
                    // Shared backing (shipping, delivery, deposit): keep the nearest usable copy so items never double.
                    if ((int)box.State < (int)existing.State || (box.State == existing.State && box.Distance < existing.Distance)) {
                        int idx = result.IndexOf(existing);
                        result[idx] = box;
                        byBacking[backing] = box;
                    }
                    continue;
                }
                byBacking[backing] = box;
                result.Add(box);
            }

            result.Sort((a, b) => {
                int c = ((int)a.State).CompareTo((int)b.State);
                if (c != 0) return c;
                c = b.Priority.CompareTo(a.Priority);
                if (c != 0) return c;
                c = a.Distance.CompareTo(b.Distance);
                if (c != 0) return c;
                return StringComparer.CurrentCultureIgnoreCase.Compare(a.Name, b.Name);
            });
            return result;
        }

        static StorageBox MakeBox(Thing owner, Thing backing, ContainerKind kind) {
            BoxState state;
            int dist = EClass.pc.pos.Distance(owner.pos);
            if (owner.c_lockLv > 0) {
                state = BoxState.Locked;
            } else if (owner.trait is TraitMagicChest && !EClass._zone.IsPCFaction) {
                state = BoxState.Blocked;
            } else {
                int steps = StepsTo(owner);
                if (steps < 0) state = BoxState.Blocked;
                else { state = BoxState.Ready; dist = steps; }
            }
            var data = backing.GetWindowSaveData();
            return new StorageBox {
                Key = "box:" + owner.uid,
                Owner = owner,
                Backing = backing,
                Kind = kind,
                State = state,
                Name = CleanBoxName(owner),
                Used = backing.things.Count,
                Capacity = backing.things.MaxCapacity,
                Distance = dist,
                Priority = data != null ? data.priority : 0
            };
        }

        internal static string CleanBoxName(Thing owner) {
            if (!string.IsNullOrEmpty(owner.c_altName)) return owner.c_altName.Trim();
            // The name without the article and the count: "wooden box", not "a wooden box".
            string name = owner.GetName(NameStyle.FullNoArticle, 1);
            if (string.IsNullOrEmpty(name)) name = owner.sourceCard.GetName();
            return (name ?? owner.id).Trim();
        }

        internal static int StepsTo(Thing thing) {
            var pc = EClass.pc;
            if (pc == null || thing == null || !thing.pos.IsValid) return -1;
            int direct = pc.pos.Distance(thing.pos);
            if (direct <= 1) return direct;
            var path = PathManager.Instance.RequestPathImmediate(pc.pos, thing.pos, pc);
            return path.HasPath ? path.nodes.Count : -1;
        }

        internal static List<StorageEntry> CollectLiveEntries(List<StorageBox> boxes, StorageBox onlyBox = null) {
            var list = new List<StorageEntry>();
            string zoneName = EClass._zone != null ? EClass._zone.Name : "";
            var blob = new StringBuilder(128);
            foreach (var box in boxes) {
                if (onlyBox != null && box != onlyBox) continue;
                if (box.State == BoxState.Locked) continue;
                foreach (Thing t in box.Backing.things) {
                    if (t == null || t.isDestroyed || t.Num <= 0) continue;
                    list.Add(FromThing(t, box, zoneName, blob));
                }
            }
            return list;
        }

        internal static StorageEntry FromThing(Thing t, StorageBox box, string zoneName, StringBuilder sharedBlob = null) {
            var root = t.category != null ? t.category.GetRoot() : null;
            string rootId = root != null ? root.id : "other";
            string rootName = root != null ? root.GetName() : rootId;
            string name = t.Name ?? t.id;
            string nameSingle = t.GetName(NameStyle.Full, 1) ?? name;
            string matName = t.material != null ? (t.material.GetName() ?? "") : "";
            int maxDecay = t.MaxDecay;
            bool hasDecay = t.trait != null && t.trait.Decay != 0 && maxDecay > 0;
            float freshness = hasDecay ? (1f - (float)t.decay / maxDecay) : 2f;
            int unitPrice = t.GetPrice();
            var entry = new StorageEntry {
                IsSnapshot = false,
                Box = box,
                Thing = t,
                CardId = t.id,
                MatId = t.material != null ? t.material.id : 0,
                Name = name,
                NameSingle = nameSingle,
                RootCatId = rootId,
                RootCatName = rootName,
                CatSort = t.category != null ? t.category.sortVal : 99999,
                SourceIndex = t.sourceCard != null ? t.sourceCard._index : 0,
                Num = t.Num,
                Charges = t.c_charges,
                UnitPrice = unitPrice,
                TotalValue = (long)unitPrice * t.Num,
                Weight = t.ChildrenAndSelfWeight,
                Quality = (int)t.rarity,
                EncLv = t.encLV,
                Freshness = freshness,
                HasDecay = hasDecay,
                IsRotting = hasDecay && t.IsRotting,
                IsDecayed = hasDecay && t.IsDecayed,
                IsBlessed = t.blessedState == BlessedState.Blessed,
                IsCursed = t.blessedState == BlessedState.Cursed || t.blessedState == BlessedState.Doomed,
                IsIdentified = t.IsIdentified,
                IsImportant = t.c_isImportant,
                HasSockets = t.sockets != null && t.sockets.Count > 0,
                SocketCount = t.sockets != null ? t.sockets.Count : 0,
                IsGene = t.trait is TraitGene,
                ContainerKey = box.Key,
                ContainerName = box.Name,
                ZoneName = zoneName
            };
            entry.GroupKey = entry.CardId + ":" + entry.MatId + ":" + t.refVal + ":" + (entry.IsIdentified ? "1" : "0");

            var blob = sharedBlob ?? new StringBuilder(96);
            blob.Clear();
            AppendLower(blob, name);
            if (t.source != null) AppendLower(blob, t.source.GetSearchName(false));
            AppendLower(blob, matName);
            AppendLower(blob, box.Name);
            CollectElements(t, entry.ElementIds, blob);
            entry.SearchBlob = blob.ToString();
            return entry;
        }

        internal static void AppendLower(StringBuilder blob, string text) {
            if (string.IsNullOrEmpty(text)) return;
            blob.Append(text.ToLowerInvariant()).Append(' ');
        }

        internal static void CollectElements(Thing t, List<int> ids, StringBuilder blob, List<string> lines = null) {
            var map = EClass.sources ? EClass.sources.elements.map : null;
            if (map == null) return;
            if (t.trait is TraitGene) {
                var dna = t.c_DNA;
                if (dna == null || dna.vals == null) return;
                for (int i = 0; i + 1 < dna.vals.Count; i += 2) {
                    int id = dna.vals[i];
                    int val = dna.vals[i + 1];
                    if (!map.TryGetValue(id, out var row)) continue;
                    string label = row.GetName();
                    if (!ids.Contains(id)) ids.Add(id);
                    if (blob != null) {
                        AppendLower(blob, row.name);
                        AppendLower(blob, label);
                    }
                    if (lines != null && !string.IsNullOrEmpty(label)) lines.Add(label + (val != 0 ? " " + (val > 0 ? "+" : "") + val : ""));
                }
                return;
            }
            if (!t.IsIdentified || t.elements == null || t.elements.dict == null) return;
            foreach (Element ele in t.elements.dict.Values) {
                if (ele == null || ele.Value == 0 || ele.source == null) continue;
                int id = ele.id;
                string label = ele.source.GetName();
                ids.Add(id);
                if (blob != null) {
                    AppendLower(blob, ele.source.name);
                    AppendLower(blob, label);
                }
                if (lines != null && !string.IsNullOrEmpty(label) && lines.Count < 8)
                    lines.Add(label + (ele.ShowEncNumber ? " " + (ele.Value > 0 ? "+" : "") + ele.Value : ""));
            }
        }

        internal static List<StorageCategory> BuildCategories(List<StorageEntry> entries) {
            var map = new Dictionary<string, StorageCategory>(StringComparer.Ordinal);
            foreach (var e in entries) {
                if (!map.TryGetValue(e.RootCatId, out var cat)) {
                    var row = EClass.sources.categories.map.TryGetValue(e.RootCatId);
                    cat = new StorageCategory {
                        Id = e.RootCatId,
                        Name = row != null ? row.GetName() : e.RootCatName,
                        SortVal = row != null ? row.sortVal : 99999
                    };
                    map[e.RootCatId] = cat;
                }
                cat.Count++;
                if (cat.SampleRow == null) {
                    if (e.Thing != null) {
                        cat.SampleThing = e.Thing;
                        cat.SampleRow = e.Thing.sourceRenderCard;
                        cat.SampleTint = e.Thing.colorInt;
                    } else if (EClass.sources.cards.map.TryGetValue(e.CardId, out var cardRow)) {
                        cat.SampleRow = cardRow;
                        var mat = EClass.sources.materials.map.TryGetValue(e.MatId) ?? cardRow.DefaultMaterial;
                        cat.SampleTint = cardRow.GetColorInt(mat);
                    }
                }
            }
            return map.Values.OrderBy(c => c.SortVal).ThenBy(c => c.Name, StringComparer.CurrentCultureIgnoreCase).ToList();
        }

        internal static EffectGroup ClassifyEffect(SourceElement.Row row) {
            if (row == null) return EffectGroup.Other;
            if (row.category == "food" || row.group == "FOOD" || row.alias == "nutrition") return EffectGroup.Food;
            switch (row.category) {
                case "attribute":
                    return row.tag != null && row.tag.Contains("primary") ? EffectGroup.Attribute : EffectGroup.Combat;
                case "resist":
                    return EffectGroup.Resist;
                case "skill":
                    return EffectGroup.Skill;
                case "enchant":
                    return EffectGroup.Enchant;
                default:
                    return EffectGroup.Other;
            }
        }

        internal static List<EffectOption> BuildEffects(List<StorageEntry> entries) {
            var counts = new Dictionary<int, int>();
            foreach (var e in entries) {
                foreach (int id in e.ElementIds) {
                    counts[id] = counts.TryGetValue(id, out int n) ? n + 1 : 1;
                }
            }
            var map = EClass.sources.elements.map;
            var result = new List<EffectOption>();
            foreach (var pair in counts) {
                if (!map.TryGetValue(pair.Key, out var row)) continue;
                string name = row.GetName();
                if (string.IsNullOrEmpty(name)) continue;
                result.Add(new EffectOption {
                    Id = pair.Key,
                    Name = name,
                    Count = pair.Value,
                    Group = ClassifyEffect(row)
                });
            }
            result.Sort((a, b) => {
                int c = b.Count.CompareTo(a.Count);
                return c != 0 ? c : StringComparer.CurrentCultureIgnoreCase.Compare(a.Name, b.Name);
            });
            return result;
        }

        internal static bool MatchesStatus(StorageEntry e, StatusFilter filter) {
            switch (filter) {
                case StatusFilter.Blessed: return e.IsBlessed;
                case StatusFilter.Cursed: return e.IsCursed;
                case StatusFilter.Unidentified: return !e.IsIdentified;
                case StatusFilter.Rotting: return e.IsRotting || e.IsDecayed;
                case StatusFilter.Important: return e.IsImportant;
                case StatusFilter.Socketed: return e.HasSockets;
                case StatusFilter.Gene: return e.IsGene;
                default: return true;
            }
        }

        internal static bool MatchesStatuses(StorageEntry e, HashSet<StatusFilter> filters, bool matchAll) {
            if (filters == null || filters.Count == 0) return true;
            if (matchAll) {
                foreach (var f in filters) {
                    if (!MatchesStatus(e, f)) return false;
                }
                return true;
            }
            foreach (var f in filters) {
                if (MatchesStatus(e, f)) return true;
            }
            return false;
        }

        internal static bool MatchesEffects(StorageEntry e, HashSet<int> effectIds, bool matchAll) {
            if (effectIds == null || effectIds.Count == 0) return true;
            if (e.ElementIds == null || e.ElementIds.Count == 0) return false;
            if (matchAll) {
                foreach (int id in effectIds) {
                    if (!e.ElementIds.Contains(id)) return false;
                }
                return true;
            }
            foreach (int id in effectIds) {
                if (e.ElementIds.Contains(id)) return true;
            }
            return false;
        }

        internal static int CountStatus(List<StorageEntry> entries, StatusFilter filter) {
            int count = 0;
            foreach (var e in entries) {
                if (MatchesStatus(e, filter)) count++;
            }
            return count;
        }

        static readonly char[] SearchSplit = { ' ' };

        static void ParseSearchTerms(string query, out string[] terms, out bool[] negates) {
            if (string.IsNullOrWhiteSpace(query)) {
                terms = null;
                negates = null;
                return;
            }
            var raw = query.Trim().ToLowerInvariant().Split(SearchSplit, StringSplitOptions.RemoveEmptyEntries);
            terms = new string[raw.Length];
            negates = new bool[raw.Length];
            for (int i = 0; i < raw.Length; i++) {
                string term = raw[i];
                if (term.Length > 1 && term[0] == '-') {
                    negates[i] = true;
                    terms[i] = term.Substring(1);
                } else {
                    terms[i] = term;
                }
            }
        }

        static bool MatchesParsedSearch(StorageEntry e, string[] terms, bool[] negates) {
            if (terms == null) return true;
            string blob = e.SearchBlob;
            for (int i = 0; i < terms.Length; i++) {
                bool hit = blob.IndexOf(terms[i], StringComparison.Ordinal) >= 0;
                if (negates[i] == hit) return false;
            }
            return true;
        }

        internal static bool MatchesSearch(StorageEntry e, string query) {
            ParseSearchTerms(query, out var terms, out var negates);
            return MatchesParsedSearch(e, terms, negates);
        }

        internal static List<StorageEntry> FilterAndSort(List<StorageEntry> source, HashSet<string> catIds, string query, HashSet<StatusFilter> statuses, bool matchAllStatuses, HashSet<int> effectIds, bool matchAllEffects, SortKind sort, bool descending) {
            var list = new List<StorageEntry>(source.Count);
            bool hasCats = catIds != null && catIds.Count > 0;
            bool hasStatuses = statuses != null && statuses.Count > 0;
            bool hasEffects = effectIds != null && effectIds.Count > 0;
            ParseSearchTerms(query, out var searchTerms, out var searchNegates);
            for (int i = 0; i < source.Count; i++) {
                var e = source[i];
                if (hasCats && !catIds.Contains(e.RootCatId)) continue;
                if (hasStatuses && !MatchesStatuses(e, statuses, matchAllStatuses)) continue;
                if (hasEffects && !MatchesEffects(e, effectIds, matchAllEffects)) continue;
                if (searchTerms != null && !MatchesParsedSearch(e, searchTerms, searchNegates)) continue;
                list.Add(e);
            }
            list.Sort((a, b) => {
                int cmp = CompareEntries(a, b, sort);
                if (descending) cmp = -cmp;
                if (cmp != 0) return cmp;
                cmp = a.SourceIndex.CompareTo(b.SourceIndex);
                if (cmp != 0) return cmp;
                cmp = StringComparer.CurrentCultureIgnoreCase.Compare(a.Name, b.Name);
                if (cmp != 0) return cmp;
                cmp = b.Num.CompareTo(a.Num);
                if (cmp != 0) return cmp;
                return b.Charges.CompareTo(a.Charges);
            });
            return list;
        }

        static int CompareEntries(StorageEntry a, StorageEntry b, SortKind sort) {
            switch (sort) {
                case SortKind.Name: return StringComparer.CurrentCultureIgnoreCase.Compare(a.Name, b.Name);
                case SortKind.Count: return b.Num.CompareTo(a.Num);
                case SortKind.Value: return b.TotalValue.CompareTo(a.TotalValue);
                case SortKind.Weight: return b.Weight.CompareTo(a.Weight);
                case SortKind.Quality: {
                    int q = b.Quality.CompareTo(a.Quality);
                    return q != 0 ? q : b.EncLv.CompareTo(a.EncLv);
                }
                case SortKind.Freshness: {
                    if (a.HasDecay != b.HasDecay) return a.HasDecay ? -1 : 1;
                    return a.Freshness.CompareTo(b.Freshness);
                }
                case SortKind.Container: return StringComparer.CurrentCultureIgnoreCase.Compare(a.ContainerName, b.ContainerName);
                default: return a.CatSort.CompareTo(b.CatSort);
            }
        }

        internal static List<StorageGroup> GroupEntries(List<StorageEntry> entries, bool collapse) {
            var groups = new List<StorageGroup>(entries.Count);
            if (!collapse) {
                foreach (var e in entries) {
                    groups.Add(new StorageGroup {
                        Key = e.GroupKey,
                        Lead = e,
                        Entries = { e },
                        TotalNum = e.Num,
                        TotalCharges = e.Charges > 0 ? e.Charges * e.Num : 0
                    });
                }
                return groups;
            }
            var byKey = new Dictionary<string, StorageGroup>(StringComparer.Ordinal);
            foreach (var e in entries) {
                if (!byKey.TryGetValue(e.GroupKey, out var g)) {
                    g = new StorageGroup { Key = e.GroupKey, Lead = e };
                    byKey[e.GroupKey] = g;
                    groups.Add(g);
                }
                g.Entries.Add(e);
                g.TotalNum += e.Num;
                if (e.Charges > 0) g.TotalCharges += e.Charges * e.Num;
            }
            return groups;
        }
    }

    internal static class StorageTransfer {
        internal static bool CanMoveFromBag(Thing t, bool allowHotItem = false) {
            if (t == null || t.isDestroyed || t.Num <= 0) return false;
            if (t.isEquipped || (t.parent != null && t == EClass.pc.held)) return false;
            if (t.trait == null || t.trait.CanOnlyCarry || !t.trait.CanBeDropped) return false;
            if ((!allowHotItem && t.IsHotItem) || t.trait is TraitToolBelt || t.trait is TraitAbility) return false;
            if (t.IsContainer && t.things != null && t.things.Count > 0) return false;
            if (t.parent is Card parent && parent.trait is TraitChestMerchant) return false;
            return true;
        }

        internal static List<Thing> ListBagItems() {
            var items = new List<Thing>();
            var pc = EClass.pc;
            if (pc == null || pc.things == null) return items;
            pc.things.Foreach(t => {
                if (CanMoveFromBag(t)) items.Add(t);
            }, onlyAccessible: true);
            return items;
        }

        internal static int SplitAmount(int total, bool half, bool single) {
            if (single) return 1;
            if (half) return Math.Max(1, total / 2);
            return total;
        }

        internal static bool Withdraw(StorageBox box, Thing thing, int amount, out string message) {
            message = "";
            if (!StorageData.IsLiveZone() || box == null || !box.Ready || thing == null || thing.isDestroyed || thing.Num <= 0) {
                message = StorageText.T("꺼낼 수 없다.");
                return false;
            }
            if (!ReferenceEquals(thing.parent, box.Backing)) {
                message = StorageText.T("물건 위치가 바뀌었다.");
                return false;
            }
            int take = Math.Max(1, Math.Min(amount, thing.Num));
            var pc = EClass.pc;
            if (!pc.things.GetDest(thing, true).IsValid) {
                SE.Beep();
                message = StorageText.T("가방에 빈 칸이 없다.");
                return false;
            }
            string label = thing.GetName(NameStyle.Full, 1);
            Thing moved = take < thing.Num ? thing.Split(take) : thing;
            // Pick puts the item where GetDest found room, also in a bag. AddThing would put it in the main
            // inventory, which has no free cell then, and the item would be carried but not shown.
            pc.Pick(moved, false);
            MarkDirty(box.Backing);
            SE.PopInventory();
            message = StorageText.T("{0} x{1} 꺼냄", label, take);
            return true;
        }

        internal static bool CanBoxHold(StorageBox box, Thing thing) {
            if (box == null || !box.Ready || box.Backing == null || box.Backing.things == null) return false;
            if (ReferenceEquals(box.Backing, thing) || ReferenceEquals(box.Owner, thing)) return false;
            if (box.Kind == ContainerKind.Shipping && !thing.trait.CanBeShipped) return false;
            // IsFull also counts a magic fridge that is switched off as full, as the game's own transfers do.
            return !box.Backing.things.IsFull(thing, false);
        }

        static bool BlockedByRules(StorageBox box, Thing t, out Window.SaveData.FilterResult filterResult) {
            filterResult = Window.SaveData.FilterResult.Pass;
            var data = box.Backing.GetWindowSaveData();
            if (data == null) return false;
            if (data.noRotten && t.IsDecayed) return true;
            if (data.onlyRottable && t.trait.Decay == 0) return true;
            if (data.userFilter) {
                filterResult = data.IsFilterPass(t.GetName(NameStyle.Full, 1));
                if (filterResult == Window.SaveData.FilterResult.Block) return true;
            }
            return false;
        }

        static bool MatchesDistribution(StorageBox box, Thing t, out bool explicitRule) {
            explicitRule = false;
            var data = box.Backing.GetWindowSaveData();
            if (data == null) return false;
            if (BlockedByRules(box, t, out var filterResult)) return false;
            if (filterResult == Window.SaveData.FilterResult.PassWithoutFurtherTest) {
                explicitRule = true;
                return true;
            }
            if (data.advDistribution) {
                explicitRule = true;
                return data.cats != null && t.category != null && data.cats.Contains(t.category.uid);
            }
            ContainerFlag flag = ResolveRootFlag(t);
            if ((data.flag & flag) != flag) {
                explicitRule = data.flag != ContainerFlag.none || data.userFilter || data.onlyRottable || data.noRotten;
                return true;
            }
            return false;
        }

        internal static bool AcceptsByDistribution(StorageBox box, Thing t) {
            if (box == null || box.Backing == null || t == null) return false;
            var data = box.Backing.GetWindowSaveData();
            if (data == null) return true;
            if (BlockedByRules(box, t, out var filterResult)) return false;
            if (filterResult == Window.SaveData.FilterResult.PassWithoutFurtherTest) return true;
            if (data.advDistribution) {
                return data.cats != null && t.category != null && data.cats.Contains(t.category.uid);
            }
            ContainerFlag flag = ResolveRootFlag(t);
            return (data.flag & flag) != flag;
        }

        internal static bool HasCustomDistribution(StorageBox box) {
            var data = box != null && box.Backing != null ? box.Backing.GetWindowSaveData() : null;
            if (data == null) return false;
            return data.noRotten || data.onlyRottable || data.userFilter || data.advDistribution || data.flag != ContainerFlag.none;
        }

        static readonly Dictionary<string, ContainerFlag> rootFlagCache = new Dictionary<string, ContainerFlag>(StringComparer.Ordinal);

        static ContainerFlag ResolveRootFlag(Thing t) {
            if (t.category == null) return ContainerFlag.other;
            string id = t.category.GetRoot().id;
            if (string.IsNullOrEmpty(id)) return ContainerFlag.other;
            if (!rootFlagCache.TryGetValue(id, out var flag)) {
                flag = id.ToEnum<ContainerFlag>();
                if (flag == ContainerFlag.none) flag = ContainerFlag.other;
                rootFlagCache[id] = flag;
            }
            return flag;
        }

        static void EvaluateRules(Window.SaveData data, Thing t, ref bool hasFullName, ref string fullName, ref bool hasRootFlag, ref ContainerFlag rootFlag, out bool blocked, out bool accepts, out bool explicitRule) {
            if (data == null) {
                blocked = false;
                accepts = true;
                explicitRule = false;
                return;
            }
            if ((data.noRotten && t.IsDecayed) || (data.onlyRottable && t.trait.Decay == 0)) {
                blocked = true;
                accepts = false;
                explicitRule = false;
                return;
            }
            var filterResult = Window.SaveData.FilterResult.Pass;
            if (data.userFilter) {
                if (!hasFullName) {
                    fullName = t.GetName(NameStyle.Full, 1);
                    hasFullName = true;
                }
                filterResult = data.IsFilterPass(fullName);
                if (filterResult == Window.SaveData.FilterResult.Block) {
                    blocked = true;
                    accepts = false;
                    explicitRule = false;
                    return;
                }
            }
            blocked = false;
            if (filterResult == Window.SaveData.FilterResult.PassWithoutFurtherTest) {
                accepts = true;
                explicitRule = true;
                return;
            }
            if (data.advDistribution) {
                accepts = data.cats != null && t.category != null && data.cats.Contains(t.category.uid);
                explicitRule = accepts;
                return;
            }
            if (!hasRootFlag) {
                rootFlag = ResolveRootFlag(t);
                hasRootFlag = true;
            }
            if ((data.flag & rootFlag) != rootFlag) {
                accepts = true;
                explicitRule = data.flag != ContainerFlag.none || data.userFilter || data.onlyRottable || data.noRotten;
                return;
            }
            accepts = false;
            explicitRule = false;
        }

        static bool IsOrderedForDeposit(List<StorageBox> boxes) {
            bool hasPrev = false;
            int prevPriority = 0, prevDistance = 0;
            for (int i = 0; i < boxes.Count; i++) {
                var b = boxes[i];
                if (b == null || !b.AllowAutoDeposit || !b.Ready) continue;
                if (hasPrev && (b.Priority > prevPriority || (b.Priority == prevPriority && b.Distance < prevDistance))) return false;
                prevPriority = b.Priority;
                prevDistance = b.Distance;
                hasPrev = true;
            }
            return true;
        }

        internal static StorageBox PickDepositTarget(Thing thing, List<StorageBox> boxes, bool requireDistribution = false) {
            if (thing == null || boxes == null || boxes.Count == 0) return null;
            var ordered = IsOrderedForDeposit(boxes)
                ? boxes
                : boxes.Where(b => b != null && b.AllowAutoDeposit && b.Ready).OrderByDescending(b => b.Priority).ThenBy(b => b.Distance).ToList();

            bool hasFullName = false, hasRootFlag = false;
            string fullName = null;
            ContainerFlag rootFlag = ContainerFlag.other;
            StorageBox tierExplicit = null, tierSameCat = null, tierAccept = null, tierUnblocked = null;

            for (int i = 0; i < ordered.Count; i++) {
                var b = ordered[i];
                if (b == null || !b.AllowAutoDeposit || !b.Ready || b.Backing == null || b.Backing.things == null) continue;
                if (ReferenceEquals(b.Backing, thing) || ReferenceEquals(b.Owner, thing)) continue;
                if (b.Kind == ContainerKind.Shipping && !thing.trait.CanBeShipped) continue;

                var things = b.Backing.things;
                bool checkedStack = false, canStack = false;
                if (things.IsFull()) {
                    checkedStack = true;
                    canStack = things.CanStack(thing) != thing;
                    if (!canStack) continue;
                }

                EvaluateRules(b.Backing.GetWindowSaveData(), thing, ref hasFullName, ref fullName, ref hasRootFlag, ref rootFlag, out bool blocked, out bool accepts, out bool explicitRule);
                if (requireDistribution && !accepts) continue;

                if (accepts) {
                    // 1. Existing stackable pile allowed by container rules.
                    if (!checkedStack) canStack = things.CanStack(thing) != thing;
                    if (canStack) return b;
                    // 2. Explicit vanilla container distribution filter match.
                    if (tierExplicit == null && explicitRule) tierExplicit = b;
                    // 3. Container already holding the same category.
                    if (tierExplicit == null && tierSameCat == null) {
                        for (int j = 0; j < things.Count; j++) {
                            if (things[j].category == thing.category) {
                                tierSameCat = b;
                                break;
                            }
                        }
                    }
                    // 4. General vanilla distribution pass.
                    if (tierAccept == null) tierAccept = b;
                } else if (!requireDistribution && !blocked && tierUnblocked == null) {
                    // 5. Any unblocked free slot when not strict.
                    tierUnblocked = b;
                }
            }
            return tierExplicit ?? tierSameCat ?? tierAccept ?? tierUnblocked;
        }

        internal static bool Deposit(Thing thing, int amount, StorageBox explicitTarget, List<StorageBox> allBoxes, out string message, out StorageBox depositedBox, bool allowImportant = false, bool allowHotItem = false, bool requireDistribution = false) {
            message = "";
            depositedBox = null;
            if (!StorageData.IsLiveZone() || !CanMoveFromBag(thing, allowHotItem)) {
                message = StorageText.T("넣을 수 없다.");
                return false;
            }
            if (!allowImportant && thing.c_isImportant) {
                SE.Beep();
                message = StorageText.T("중요 표시된 물건이다.");
                return false;
            }
            if (explicitTarget != null && requireDistribution && !AcceptsByDistribution(explicitTarget, thing)) {
                return false;
            }
            StorageBox dest = explicitTarget ?? PickDepositTarget(thing, allBoxes, requireDistribution);
            if (dest == null || !CanBoxHold(dest, thing)) {
                SE.Beep();
                message = explicitTarget != null && explicitTarget.Kind == ContainerKind.Shipping && !thing.trait.CanBeShipped
                    ? StorageText.T("출하할 수 없는 물건이다.")
                    : StorageText.T("상자에 빈 칸이 없다.");
                return false;
            }
            int put = Math.Max(1, Math.Min(amount, thing.Num));
            string label = thing.GetName(NameStyle.Full, 1);
            Thing moved = put < thing.Num ? thing.Split(put) : thing;
            moved.invY = 0;
            if (dest.Kind == ContainerKind.Shipping && EClass._zone != null)
                EClass.player.uidLastShippedZone = EClass._zone.uid;
            if (dest.Kind == ContainerKind.Delivery && EClass._zone != null)
                moved.SetInt(102, EClass._zone.uid);
            else
                moved.SetInt(102);
            dest.Backing.AddThing(moved, true);
            MarkDirty(dest.Backing);
            SE.PopInventory();
            depositedBox = dest;
            message = StorageText.T("{0} x{1} -> {2}", label, put, dest.Name);
            return true;
        }

        static bool EligibleForDump(Thing t) {
            if (!CanMoveFromBag(t) || t.c_isImportant) return false;
            if (t.parent is Card parent) {
                var data = parent.GetWindowSaveData();
                if (data != null && data.excludeDump) return false;
            }
            return true;
        }

        static bool MatchesAutodump(StorageBox box, Thing t) {
            var data = box.Backing.GetWindowSaveData();
            if (data == null || data.autodump == AutodumpFlag.none) return false;
            if (BlockedByRules(box, t, out var filterResult)) return false;
            switch (data.autodump) {
                case AutodumpFlag.distribution:
                    return MatchesDistribution(box, t, out _);
                case AutodumpFlag.existing:
                    foreach (Thing ct in box.Backing.things)
                        if (t.CanStackTo(ct)) return true;
                    return false;
                case AutodumpFlag.sameCategory:
                    if (box.Backing.things.Count == 0) return false;
                    if (filterResult == Window.SaveData.FilterResult.PassWithoutFurtherTest) return true;
                    foreach (Thing ct in box.Backing.things)
                        if (ct.category == t.category) return true;
                    return false;
                default:
                    return false;
            }
        }

        internal static void BulkDump(List<StorageBox> allBoxes, bool alsoMatchExisting, out int stacks, out int totalCount) {
            stacks = 0;
            totalCount = 0;
            if (!StorageData.IsLiveZone() || allBoxes == null || allBoxes.Count == 0) return;
            List<StorageBox> targets;
            if (IsOrderedForDeposit(allBoxes)) {
                targets = new List<StorageBox>(allBoxes.Count);
                for (int i = 0; i < allBoxes.Count; i++) {
                    var b = allBoxes[i];
                    if (b != null && b.Ready && b.AllowAutoDeposit) targets.Add(b);
                }
            } else {
                targets = allBoxes.Where(b => b != null && b.Ready && b.AllowAutoDeposit)
                    .OrderByDescending(b => b.Priority).ThenBy(b => b.Distance).ToList();
            }
            if (targets.Count == 0) return;

            var bag = ListBagItems();
            var dirty = new HashSet<Thing>();
            for (int bi = 0; bi < bag.Count; bi++) {
                Thing t = bag[bi];
                if (t.isDestroyed || t.Num <= 0 || !EligibleForDump(t)) continue;
                StorageBox chosen = null;
                for (int i = 0; i < targets.Count; i++) {
                    var box = targets[i];
                    if (CanBoxHold(box, t) && MatchesAutodump(box, t)) { chosen = box; break; }
                }
                if (chosen == null && alsoMatchExisting) {
                    for (int i = 0; i < targets.Count; i++) {
                        var box = targets[i];
                        if (CanBoxHold(box, t) && !BlockedByRules(box, t, out _) && box.Backing.things.CanStack(t) != t) {
                            chosen = box;
                            break;
                        }
                    }
                }
                if (chosen == null) continue;
                int num = t.Num;
                chosen.Backing.AddThing(t, true);
                dirty.Add(chosen.Backing);
                stacks++;
                totalCount += num;
            }
            foreach (Thing b in dirty) LayerInventory.SetDirty(b);
            if (stacks > 0) {
                LayerInventory.SetDirtyAll();
                WidgetCurrentTool.dirty = true;
                SE.PopInventory();
            } else {
                SE.BeepSmall();
            }
        }

        internal static void MarkDirty(Thing backing) {
            if (backing != null) LayerInventory.SetDirty(backing);
            LayerInventory.SetDirtyAll();
            WidgetCurrentTool.dirty = true;
        }
    }
}
