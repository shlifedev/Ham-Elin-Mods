using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace HamSmartTraining {
    internal enum TrainState {
        Open,      // trains from anywhere
        Here,      // not contracted yet, and a trainer of this kind is on the current map
        Far,       // not contracted yet, and the trainer is on another map
        GuildOnly  // a guild trainer, and the character is not a member of that guild
    }

    // One kind of trainer: the seven skill groups the game hands out (TraitTrainer.ids) and the four guild trainers.
    internal sealed class TrainerKind {
        internal string Id, Korean;
        // The tag on the skills a guild trainer teaches (fighter, mage, thief, merchant). Null for the seven common kinds.
        internal string GuildTag;
        // Zones whose prebuilt map has this trainer, the nearest to the start of the game first.
        internal string[] Homes;
        // Things that picture the kind in the sidebar. The first one the game knows is drawn.
        internal string[] Icons;

        internal bool IsGuild => GuildTag != null;
        internal string Name => TrainText.T(Korean);
        // The name in the sidebar, which is narrow: a guild trainer goes by the game's name of the guild.
        internal string ShortName => IsGuild && GuildName.Length > 0 ? GuildName : Name;

        // The guild's name in the current language. A faction keeps the name it had when the save was made.
        internal string GuildName {
            get {
                var guild = Faction;
                if (guild == null) return "";
                string name = guild.source != null ? guild.source.GetText() : null;
                return !string.IsNullOrEmpty(name) ? name : guild.Name ?? "";
            }
        }
        internal string Flag => "ham_train_" + Id;

        internal Guild Faction {
            get {
                switch (GuildTag) {
                    case "fighter": return Guild.Fighter;
                    case "mage": return Guild.Mage;
                    case "thief": return Guild.Thief;
                    case "merchant": return Guild.Merchant;
                }
                return null;
            }
        }
    }

    // Which trainers exist, where they live, what they teach and what the character has arranged with them.
    internal static class Trainers {
        internal const int ContractPlat = 20, ContractMoney = 10000;

        // Homes mirrors the trainers placed in the game's prebuilt town maps. A trainer placed there has its
        // kind written in the map; only the guild trainers have none. The `train-maps` test step reads the
        // maps again and reports a town that no longer matches this table.
        internal static readonly TrainerKind[] All = {
            new TrainerKind { Id = "combat", Korean = "전투 트레이너", Homes = new[] { "kapul" }, Icons = new[] { "shield_knight", "shield" } },
            new TrainerKind { Id = "weapon", Korean = "무기 트레이너", Homes = new[] { "mysilia" }, Icons = new[] { "sword", "sword_katana" } },
            new TrainerKind { Id = "general", Korean = "일반 트레이너", Homes = new[] { "noyel", "tinkerCamp" }, Icons = new[] { "backpack", "book" } },
            new TrainerKind { Id = "craft", Korean = "제작 트레이너", Homes = new[] { "palmia", "olvina" }, Icons = new[] { "hammer", "tool_carving" } },
            new TrainerKind { Id = "labor", Korean = "노동 트레이너", Homes = new[] { "yowyn" }, Icons = new[] { "pickaxe", "axe" } },
            new TrainerKind { Id = "mind", Korean = "정신 트레이너", Homes = new[] { "lumiest", "lothria" }, Icons = new[] { "book_ancient", "book" } },
            new TrainerKind { Id = "stealth", Korean = "은밀 트레이너", Homes = new[] { "derphy" }, Icons = new[] { "lockpick", "dagger" } },
            new TrainerKind { Id = "guild_fighter", Korean = "전사 길드 트레이너", GuildTag = "fighter", Homes = new[] { "kapul" }, Icons = new[] { "sword_claymore", "sword" } },
            new TrainerKind { Id = "guild_mage", Korean = "마술사 길드 트레이너", GuildTag = "mage", Homes = new[] { "lumiest" }, Icons = new[] { "staff" } },
            new TrainerKind { Id = "guild_thief", Korean = "도적 길드 트레이너", GuildTag = "thief", Homes = new[] { "derphy" }, Icons = new[] { "dagger", "lockpick" } },
            new TrainerKind { Id = "guild_merchant", Korean = "상인 길드 트레이너", GuildTag = "merchant", Homes = new[] { "guild_merchant" }, Icons = new[] { "money" } },
        };

        internal static TrainerKind Find(string id) {
            foreach (var kind in All) if (kind.Id == id) return kind;
            return null;
        }

        // What this character teaches on the current map. Inside a guild hall every trainer teaches
        // that guild's skills, whatever kind the character itself has, as in the game's own list.
        internal static TrainerKind KindOf(Chara c) {
            if (c == null || c.trait == null || string.IsNullOrEmpty(c.trait.IDTrainer)) return null;
            return KindOf(c, Guild.GetCurrentGuild());
        }

        static TrainerKind KindOf(Chara c, Guild guild) {
            string id = c.trait.IDTrainer;
            if (guild == null) return Find(id);
            foreach (var kind in All) if (kind.IsGuild && ReferenceEquals(kind.Faction, guild)) return kind;
            return null;
        }

        // The rows the game's training list shows for this kind.
        internal static List<SourceElement.Row> Skills(TrainerKind kind) {
            var rows = new List<SourceElement.Row>();
            foreach (var row in EClass.sources.elements.rows) {
                if (row.tag.Contains("unused")) continue;
                bool guild = row.tag.Contains("guild");
                if (kind.IsGuild ? guild && row.tag.Contains(kind.GuildTag) : !guild && row.category == "skill" && row.categorySub == kind.Id)
                    rows.Add(row);
            }
            return rows;
        }

        // The contract is a flag among the game's dialog flags, which a save without this mod ignores.
        internal static bool Unlocked(TrainerKind kind) {
            var flags = EClass.player != null ? EClass.player.dialogFlags : null;
            return flags != null && flags.TryGetValue(kind.Flag, out int value) && value > 0;
        }

        internal static void SetUnlocked(TrainerKind kind, bool on) {
            if (on) EClass.player.dialogFlags[kind.Flag] = 1;
            else EClass.player.dialogFlags.Remove(kind.Flag);
        }

        // The nearest trainer of this kind on the current map. A player-made map has none: the game
        // offers no training there.
        // Nearest trainer of each kind on the current map in a single scan.
        internal static Dictionary<TrainerKind, Chara> SnapshotOnMap() {
            var found = new Dictionary<TrainerKind, Chara>();
            if (EClass._map == null || EClass._zone == null || EClass._zone.IsUserZone || EClass.pc == null) return found;
            var distances = new Dictionary<TrainerKind, int>();
            bool checkedGuild = false;
            Guild guild = null;
            foreach (var chara in EClass._map.charas) {
                if (chara == null || chara.isDead || chara.IsPC || chara.pos == null) continue;
                if (chara.trait == null || string.IsNullOrEmpty(chara.trait.IDTrainer)) continue;
                if (!checkedGuild) {
                    guild = Guild.GetCurrentGuild();
                    checkedGuild = true;
                }
                var kind = KindOf(chara, guild);
                if (kind == null) continue;
                int distance = EClass.pc.pos.Distance(chara.pos);
                if (!distances.TryGetValue(kind, out int bestDistance) || distance < bestDistance) {
                    distances[kind] = distance;
                    found[kind] = chara;
                }
            }
            return found;
        }

        internal static Chara OnMap(TrainerKind kind) {
            if (EClass._map == null || EClass._zone == null || EClass._zone.IsUserZone || EClass.pc == null) return null;
            Chara best = null;
            int bestDistance = int.MaxValue;
            foreach (var chara in EClass._map.charas) {
                if (chara == null || chara.isDead || chara.IsPC || chara.pos == null) continue;
                if (!ReferenceEquals(KindOf(chara), kind)) continue;
                int distance = EClass.pc.pos.Distance(chara.pos);
                if (distance < bestDistance) { best = chara; bestDistance = distance; }
            }
            return best;
        }

        // The town to send the player to. Null when this world has none of the known towns.
        internal static Zone Home(TrainerKind kind) {
            if (EClass.game == null || EClass.game.spatials == null) return null;
            foreach (string id in kind.Homes) {
                var zone = EClass.game.spatials.Find<Zone>(z => z.id == id && z.lv == 0);
                if (zone != null) return zone;
            }
            return null;
        }

        internal static bool RequireContract => Plugin.Instance.RequireContract.Value;

        internal static TrainState State(TrainerKind kind) {
            return State(kind, null);
        }

        internal static TrainState State(TrainerKind kind, Dictionary<TrainerKind, Chara> onMap) {
            if (kind.IsGuild && !kind.Faction.IsMember) return TrainState.GuildOnly;
            if (!RequireContract || Unlocked(kind)) return TrainState.Open;
            bool here = onMap != null ? onMap.ContainsKey(kind) : OnMap(kind) != null;
            return here ? TrainState.Here : TrainState.Far;
        }

        // The price of one lesson in platinum coins, 0 when the skill cannot be trained further.
        // Mirrors CalcPlat.Learn and CalcPlat.Train, which read the guild from the current map and
        // cannot be asked from another map. Compare after a game update.
        internal static int Cost(Element shown, TrainerKind kind) {
            var pc = EClass.pc;
            bool known = pc.elements.HasBase(shown.id);
            Element element = known ? pc.elements.GetElement(shown.id) : shown;
            if (known && element.vTempPotential >= 1000) return 0;
            int cost = Mathf.Max(1, (known ? element.CostTrain : element.CostLearn) * (pc.HasElement(1202) ? 80 : 100) / 100);
            if (kind.IsGuild && element.source.tag.Contains("guild") && kind.Faction.relation.rank < 2) cost *= 2;
            return cost;
        }
    }
}
