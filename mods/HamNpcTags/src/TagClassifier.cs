using System;

namespace HamNpcTags {
    internal enum TagKind {
        None,
        Trainer,
        Merchant,
        Official,
        Unique,
        Guard,
        Party,
        Citizen
    }

    internal enum ZoneScope {
        TownsAndBases = 0,
        TownsOnly = 1,
        Everywhere = 2
    }

    internal enum LabelStyle {
        Smart = 0,
        RoleOnly = 1,
        NameAndRole = 2
    }

    // Decides whether a zone and character receive a tag, assigns a visual role kind,
    // and builds the localized label from Elin's own character data and trainer tables.
    internal static class TagClassifier {
        internal static bool ZoneAllowed(Zone zone, ZoneScope scope) {
            if (zone == null || zone.IsRegion) return false;
            switch (scope) {
                case ZoneScope.TownsAndBases:
                    return zone.IsTown || zone.IsPCFactionOrTent || zone is Zone_Civilized;
                case ZoneScope.TownsOnly:
                    return zone.IsTown || (zone is Zone_Civilized && !zone.IsPCFaction);
                case ZoneScope.Everywhere:
                    return true;
                default:
                    return false;
            }
        }

        internal static bool IsNamedUnique(Chara c) {
            if (c == null || c.trait == null || c.source == null) return false;
            return (c.trait.IsUnique || c.IsUnique) && !c.trait.UseRandomName;
        }

        internal static TagKind Classify(Chara c, Plugin cfg) {
            if (c == null || cfg == null || c.trait == null) return TagKind.None;
            if (c.isDead || c.isDestroyed || !c.ExistsOnMap || c.IsPC || c.host != null) return TagKind.None;
            if (c.IsHostile() || c.isSummon) return TagKind.None;
            if (c.isHidden && EClass.pc != null && !EClass.pc.canSeeInvisible
                && (!EClass.pc.hasTelepathy || !c.visibleWithTelepathy)) return TagKind.None;

            // Active party members following the player stay untagged unless ShowParty is enabled.
            if (c.IsPCParty) {
                return cfg.ShowParty.Value ? TagKind.Party : TagKind.None;
            }

            var trait = c.trait;
            bool isService = false;
            TagKind serviceKind = TagKind.None;

            if (!string.IsNullOrEmpty(trait.IDTrainer)) {
                isService = true;
                serviceKind = TagKind.Trainer;
            } else if (IsOfficial(c, trait)) {
                isService = true;
                serviceKind = TagKind.Official;
            } else if (IsMerchant(trait)) {
                isService = true;
                serviceKind = TagKind.Merchant;
            }

            bool namedUnique = IsNamedUnique(c);

            if (isService && cfg.ShowServices.Value) return serviceKind;
            if (namedUnique && cfg.ShowUnique.Value) return isService ? serviceKind : TagKind.Unique;

            if (trait is TraitGuard) {
                return cfg.ShowGuards.Value ? TagKind.Guard : TagKind.None;
            }

            if (cfg.ShowCitizens.Value && IsCitizenOrResident(c, trait)) {
                return TagKind.Citizen;
            }

            return TagKind.None;
        }

        static bool IsOfficial(Chara c, TraitChara trait) {
            if (c.IsMaid) return true;
            if (trait is TraitMayor || trait is TraitSecretary || trait is TraitNola || trait is TraitExileElder
                || trait is TraitInformer || trait is TraitBanker || trait is TraitHealer || trait is TraitAppraiser
                || trait is TraitBartender || trait is TraitGuildPersonnel || trait is TraitClerk_Casino
                || trait is TraitMaid) {
                return true;
            }
            if (trait.CanHeal || trait.CanRevive || trait.CanIdentify || trait.CanPicklock
                || trait.CanInvestTown || trait.CanSellPlan) {
                return true;
            }
            return c.id == "master_arena";
        }

        static bool IsMerchant(TraitChara trait) {
            if (trait.ShopType != ShopType.None) return true;
            if (trait.CopyShop != Trait.CopyShopType.None) return true;
            if (trait.SlaverType != SlaverType.None) return true;
            if (trait is TraitMerchant || trait is TraitSlaver || trait is TraitInnkeeper || trait is TraitChef) {
                return true;
            }
            return trait.GuidePriotiy > 0;
        }

        static bool IsCitizenOrResident(Chara c, TraitChara trait) {
            if (c.IsPCFaction) {
                return c.memberType != FactionMemberType.Livestock;
            }
            return trait.IsCitizen || trait is TraitAdventurer;
        }

        internal static string FormatLabel(Chara c, TagKind kind, LabelStyle style, bool showTrainerSpecialty) {
            if (c == null || kind == TagKind.None) return "";

            string role = ResolveRole(c, kind, showTrainerSpecialty);
            string name = CleanName(c);

            // Party members are identified primarily by their own name.
            if (kind == TagKind.Party) {
                if (style == LabelStyle.RoleOnly && !string.IsNullOrEmpty(role)) return role;
                if (style == LabelStyle.NameAndRole && !string.IsNullOrEmpty(role) && !SameText(name, role)) {
                    return name + " (" + role + ")";
                }
                return !string.IsNullOrEmpty(name) ? name : role;
            }

            bool namedUnique = IsNamedUnique(c);

            switch (style) {
                case LabelStyle.RoleOnly:
                    return !string.IsNullOrEmpty(role) ? role : name;

                case LabelStyle.NameAndRole:
                    if (string.IsNullOrEmpty(role)) return name;
                    if (string.IsNullOrEmpty(name) || SameText(name, role)) return role;
                    return namedUnique ? (name + " (" + role + ")") : (role + " (" + name + ")");

                case LabelStyle.Smart:
                default:
                    if (namedUnique) {
                        if (string.IsNullOrEmpty(name)) return role;
                        if (string.IsNullOrEmpty(role) || SameText(name, role)) return name;
                        return name + " (" + role + ")";
                    }
                    return !string.IsNullOrEmpty(role) ? role : name;
            }
        }

        static string ResolveRole(Chara c, TagKind kind, bool showTrainerSpecialty) {
            if (kind == TagKind.Trainer && showTrainerSpecialty) {
                string specialized = TrainerRole(c);
                if (!string.IsNullOrEmpty(specialized)) return specialized;
            }

            string aka = CleanRole(c);

            // A base resident promoted to maid via Branch.uidMaid may have a generic citizen aka.
            if (c.IsMaid && !(c.trait is TraitMaid) && c.id != "maid") {
                string maidRole = MaidRole();
                if (!string.IsNullOrEmpty(maidRole)) {
                    if (string.IsNullOrEmpty(aka) || !IsNamedUnique(c)) return maidRole;
                    if (!SameText(aka, maidRole)) return aka + " / " + maidRole;
                }
            }

            return aka;
        }

        static string TrainerRole(Chara c) {
            if (c == null || c.trait == null || string.IsNullOrEmpty(c.trait.IDTrainer)) return null;
            var guild = Guild.GetCurrentGuild();
            if (guild != null) {
                if (ReferenceEquals(guild, Guild.Fighter)) return TagText.T("전사 길드 트레이너");
                if (ReferenceEquals(guild, Guild.Mage)) return TagText.T("마술사 길드 트레이너");
                if (ReferenceEquals(guild, Guild.Thief)) return TagText.T("도적 길드 트레이너");
                if (ReferenceEquals(guild, Guild.Merchant)) return TagText.T("상인 길드 트레이너");
            }
            switch (c.trait.IDTrainer) {
                case "combat": return TagText.T("전투 트레이너");
                case "weapon": return TagText.T("무기 트레이너");
                case "general": return TagText.T("일반 트레이너");
                case "craft": return TagText.T("제작 트레이너");
                case "labor": return TagText.T("노동 트레이너");
                case "mind": return TagText.T("정신 트레이너");
                case "stealth": return TagText.T("은밀 트레이너");
            }
            return null;
        }

        static string MaidRole() {
            if (EClass.sources == null || EClass.sources.charas == null) return null;
            SourceChara.Row row;
            if (!EClass.sources.charas.map.TryGetValue("maid", out row) || row == null) return null;
            return FormatTitle(row.GetText("aka", returnNull: true));
        }

        static string CleanRole(Chara c) {
            if (c == null || c.source == null) return "";
            string raw = c.source.GetText("aka", returnNull: true);
            if (string.IsNullOrEmpty(raw) || raw == "*r") {
                raw = c.Aka;
            }
            if (string.IsNullOrEmpty(raw) || raw == "*r") return "";
            return FormatTitle(raw);
        }

        static string CleanName(Chara c) {
            if (c == null) return "";
            string raw = c.GetName(NameStyle.Simple, 0);
            if (string.IsNullOrEmpty(raw)) return "";
            raw = raw.Trim();
            return raw.Replace('\u00B7', '/');
        }

        static string FormatTitle(string text) {
            if (string.IsNullOrEmpty(text)) return "";
            text = text.Trim();
            if (text.Length == 0 || text == "*r") return "";
            // Elin's UI font lacks middle dot (U+00B7).
            text = text.Replace('\u00B7', '/');
            if (char.IsLower(text[0])) {
                text = text.ToTitleCase(wholeText: true);
            }
            return text;
        }

        static bool SameText(string a, string b) {
            return string.Equals(a, b, StringComparison.OrdinalIgnoreCase);
        }
    }
}
