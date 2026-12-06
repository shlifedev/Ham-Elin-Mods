using System;
using System.Collections.Generic;
using System.Linq;

namespace HamElinKit
{
    public sealed partial class Lab
    {
        private const string WFarm = "world.farm", WFish = "world.fish", WBuild = "world.build",
            WHome = "world.home", WCivic = "world.civic", WTrade = "world.trade", WFaction = "world.faction";

        private static FactionBranch WBranch()
        {
            var b = EClass.Branch;
            if (b == null || !EClass._zone.IsPCFaction) throw new InvalidOperationException("플레이어 소유 거점 안에서 실행하세요.");
            return b;
        }

        private static IEnumerable<BaseHomeResource> WResources()
        {
            return EClass.Branch == null ? Enumerable.Empty<BaseHomeResource>() : EClass.Branch.resources.list.Where(r => r is HomeResource);
        }

        private static IEnumerable<Chara> WShops()
        {
            return EClass._map.charas.Where(c => c.IsAliveInCurrentZone && c.trait.ShopType != ShopType.None);
        }

        private Chara WShop(string id)
        {
            if (string.IsNullOrWhiteSpace(id))
            {
                var selected = TargetCard as Chara;
                if (selected != null && WShops().Contains(selected)) return selected;
                return WFind(WPoint().Charas, c => c.IsAliveInCurrentZone && c.trait.ShopType != ShopType.None, "상인이 있는 좌표 또는 상인 UID");
            }
            return WFind(WShops(), c => c.uid.ToString() == id, "현재 지역 상인");
        }

        private Room WRoom()
        {
            var r = WPoint(true).cell.room;
            if (r == null) throw new InvalidOperationException("게임이 방으로 인식한 내부 칸을 선택하세요.");
            return r;
        }

        private void RegisterWorldLife()
        {
            WWorldCatalog("world.merchants", () => WShops().Select(c => new Choice(c.uid.ToString(), c.Name, c.trait.ShopType + " · " + WPos(c.pos))));
            WWorldCatalog("world.resources", () => WResources().Select(r => new Choice(r.type.ToString(), r.Name, "보유 " + r.value)));
            WWorldCatalog("world.policies", () => EClass.Branch == null ? Enumerable.Empty<Choice>() :
                EClass.Branch.policies.list.Select(p => new Choice(p.id.ToString(), p.Name, (p.active ? "시행" : "중지") + " · AP " + p.Cost)));
            WWorldCatalog("world.plans", () => EClass.Branch == null ? Enumerable.Empty<Choice>() :
                EClass.Branch.researches.plans.Select(p => new Choice(p.id, p.Name, "필요 지식 " + p.source.tech)));
            WWorldCatalog("world.factions", () => EClass.game.factions.dictAll.Values.Select(f => new Choice(f.id, f.Name, f.relation.GetTextRelation())));
            Catalog("world.access", () => Enum.GetValues(typeof(BaseArea.AccessType)).Cast<BaseArea.AccessType>()
                .Select(t => new Choice(t.ToString(), ("access_" + t).lang())));

            Page("생활·거점", WFarm, "농사·식물", "선택한 칸의 밭, 심은 씨앗과 성장 단계를 검사합니다.");
            Cmd(WFarm, "world.farm.inspect", "작물 검사", "식물 종류에 맞는 단계 범위와 수확 가능 여부를 확인합니다.", false, a =>
            {
                var p = WPoint(true); var g = p.growth;
                string status = WPos(p) + " · 밭 " + WFlag(p.IsFarmField) + " · 물 주기 완료 " + WFlag(p.cell.isWatered);
                return g == null ? status + "\n자라는 식물이 없습니다." : status + "\n" + p.sourceObj.GetName() +
                    " · " + g.GetType().Name + "\n단계 " + g.stage.idx + " / " + (g.StageLength - 1) + " · 수확 가능 " + WFlag(g.CanHarvest());
            });
            Cmd(WFarm, "world.farm.till", "밭 갈기", "마른 빈 땅 한 칸을 경작지로 바꿉니다.", true, a =>
            {
                var p = WPoint(true);
                if (p.IsFarmField) return "이미 경작지입니다.";
                if (p.HasBlock || p.HasObj || p.IsWater || p.HasBridge || p.Things.Any(t => t.IsInstalled))
                    throw new InvalidOperationException("벽·물·발판·설치물·오브젝트가 없는 땅을 선택하세요.");
                if (!p.sourceFloor.tag.Contains("soil")) throw new InvalidOperationException("경작 가능한 흙바닥을 선택하세요.");
                p.SetFloor(p.matFloor.id, 4); p.cell.isModified = true; return WPos(p) + " 밭 조성";
            });
            Cmd(WFarm, "world.farm.water", "밭에 물 주기", "물뿌리개 소비 없이 선택한 밭 한 칸을 적십니다.", true, a =>
            {
                var p = WPoint(true);
                if (!p.IsFarmField || p.cell.IsSnowTile || p.IsWater) throw new InvalidOperationException("눈이나 물로 덮이지 않은 경작지를 선택하세요.");
                p.cell.isWatered = true;
                EClass._map.RefreshSingleTile(p.x, p.z); return WPos(p) + " 물 주기 완료";
            });
            Cmd(WFarm, "world.farm.sprout", "심은 씨앗 발아", "성장 환경이 맞는 설치된 씨앗에 발아 처리를 실행합니다.", true, a =>
            {
                var p = WPoint(true);
                if (p.HasObj) throw new InvalidOperationException("다른 지형 오브젝트가 있는 칸입니다.");
                var seed = WFind(p.Things, t => t.IsInstalled && t.trait is TraitSeed, "심은 씨앗이 있는 좌표");
                ((TraitSeed)seed.trait).TrySprout();
                return p.growth == null ? "이 칸에서는 아직 발아할 수 없습니다." : p.cell.GetObjName() + " 발아";
            });
            Cmd(WFarm, "world.farm.stage", "성장 단계 지정", "작물 검사에 표시된 범위 내에서 단계를 지정합니다.", true, a =>
            {
                var p = WPoint(true); var g = p.growth;
                if (g == null) throw new InvalidOperationException("성장하는 식물이 있는 칸을 선택하세요.");
                int stage = WNumber(a[0], "성장 단계", 0, Math.Min(8, g.StageLength - 1));
                g.SetStage(stage); EClass._map.RefreshNeighborTiles(p.x, p.z);
                return p.sourceObj.GetName() + " · 단계 " + stage;
            }, new Arg("성장 단계", "1"));
            Cmd(WFarm, "world.farm.harvest", "작물 수확", "현재 손에 든 도구로 수확 가능한 작물에 수확 작업을 실행합니다.", true, a =>
            {
                var p = WPoint(true);
                if (p.growth == null || !p.cell.CanHarvest()) throw new InvalidOperationException("수확할 수 있는 식물의 칸을 선택하세요.");
                var task = TaskHarvest.TryGetAct(EClass.pc, p);
                if (task == null || !task.IsObj) throw new InvalidOperationException("손이나 적절한 수확 도구를 선택하세요.");
                return WStartTool(task, "수확");
            });

            Page("생활·거점", WFish, "낚시", "선택한 수면에서 플레이어의 낚시 도구와 미끼를 사용합니다.");
            Cmd(WFish, "world.fish.inspect", "낚시터 검사", "동결되지 않은 수면 또는 수중 지역인지 확인합니다.", false, a =>
            {
                var p = WPoint(true); var c = EClass.pc;
                return WPos(p) + " · 낚시 가능 지형 " + WFlag(p.cell.IsTopWaterAndNoSnow || EClass._zone.IsUnderwater) +
                    "\n손에 든 도구 " + (c.held == null ? "없음" : c.held.Name) + " · 장착 미끼 " +
                    (EClass.player.eqBait == null ? "없음" : EClass.player.eqBait.Name) + " · 낚시 기술 " + c.Evalue(245);
            });
            Cmd(WFish, "world.fish.start", "낚시 시작", "낚싯대를 손에 들고 미끼를 소지해야 합니다. 게임이 접근과 반복 낚시를 처리합니다.", true, a =>
            {
                var p = WPoint(true);
                if (!p.cell.IsTopWaterAndNoSnow && !EClass._zone.IsUnderwater) throw new InvalidOperationException("얼지 않은 수면을 선택하세요.");
                if (EClass.pc.held == null || !EClass.pc.held.HasElement(245)) throw new InvalidOperationException("낚싯대를 손에 드세요.");
                EClass.player.TryEquipBait();
                if (EClass.player.eqBait == null) throw new InvalidOperationException("사용할 미끼가 없습니다.");
                EClass.pc.SetAI(new AI_Fish { pos = p.Copy() }); return WPos(p) + " 낚시 시작";
            });

            Page("생활·거점", WBuild, "건축·방", "방의 이름과 출입 설정을 편집하고 선택한 칸에 발판을 설치합니다.");
            Cmd(WBuild, "world.build.rooms", "건물·방 검사", "선택한 칸의 방 정보와 현재 지도의 방 목록입니다.", false, a =>
            {
                var p = WPoint(); var r = p.cell.room;
                return WPos(p) + " · " + (r == null ? "방 밖" : r.Name + " · " + ("access_" + r.data.accessType).lang()) + "\n" +
                    WLines(EClass._map.rooms.listRoom.Select(v => "#" + v.uid + " " + v.Name + " · " + v.points.Count + "칸"));
            });
            Cmd(WBuild, "world.build.roomName", "방 이름 변경", "방 표지판이 설치되어 있으면 표지판의 이름도 갱신합니다.", true, a =>
            {
                var r = WRoom(); string name = a[0].Trim();
                if (name.Length == 0 || name.Length > 80) throw new ArgumentException("방 이름은 1~80자로 입력하세요.");
                r.data.name = name;
                if (r.plate != null) r.plate.areaData.name = name;
                return "방 #" + r.uid + " · " + r.Name;
            }, new Arg("이름"));
            Cmd(WBuild, "world.build.access", "방 출입 권한 설정", "공개·주민·비공개 중 하나를 적용합니다.", true, a =>
            {
                var r = WRoom(); BaseArea.AccessType t;
                if (!Enum.TryParse(a[0], true, out t) || !Enum.IsDefined(typeof(BaseArea.AccessType), t)) throw new ArgumentException("출입 권한을 선택하세요.");
                r.data.accessType = t;
                if (r.plate != null) r.plate.areaData.accessType = t;
                return r.Name + " · " + ("access_" + t).lang();
            }, new Arg("출입 권한", "Public", "", "world.access"));
            Cmd(WBuild, "world.build.platform", "발판 설치", "바닥 위에 별도 발판 레이어를 설치합니다. 높이는 게임 내부 단위입니다.", true, a =>
            {
                var p = WPoint(true);
                var r = WFind(EClass.sources.floors.rows, row => row.id > 0 && row.id.ToString() == a[0], "발판 바닥");
                EClass._map.SetBridge(p.x, p.z, WNumber(a[2], "높이", 0, 255), WMaterial(r, a[1]), r.id, p.cell.floorDir);
                p.cell.isModified = true;
                return WPos(p) + " 발판 · " + p.cell.GetBridgeName();
            }, new Arg("바닥 ID", "", "", "world.floors"), WMatArg(), new Arg("높이", "4"));
            Cmd(WBuild, "world.build.removePlatform", "발판 철거", "기존 바닥을 드러냅니다.", true, a =>
            {
                var p = WPoint(true); if (!p.HasBridge) return "발판이 없습니다.";
                EClass._map.SetBridge(p.x, p.z, dir: p.cell.floorDir); p.cell.isModified = true;
                return WPos(p) + " 발판 철거";
            });

            Page("생활·거점", WHome, "거점·주민", "현재 플레이어 거점의 자원과 구성원을 관리합니다.");
            Cmd(WHome, "world.home.inspect", "거점 현황", "거점 레벨, 주민 수, 당월 실적과 자원을 표시합니다.", false, a =>
            {
                var b = WBranch();
                return b.owner.Name + " · 레벨 " + b.lv + " · 경험치 " + b.exp + " / " + b.GetNextExp() +
                    "\n구성원 " + b.members.Count + " · 인구 한도 " + b.MaxPopulation + " · 운영 효율 " + b.efficiency +
                    "%\n상점 매출 " + b.statistics.shop + " · 출하액 " + b.statistics.ship + "\n" +
                    WLines(b.resources.list.Select(r => r.Name + " " + r.value));
            });
            Cmd(WHome, "world.home.members", "주민 명단", "현재 거점에 등록된 구성원의 UID와 역할입니다.", false, a =>
                WLines(WBranch().members.Select(c => c.Name + " · " + c.memberType + " · UID " + c.uid)));
            Cmd(WHome, "world.home.resource", "보유 자원 증감", "돈·식량·지식의 보유량에 입력값을 더합니다.", true, a =>
            {
                WBranch();
                var r = WFind(WResources(), v => v.type.ToString() == a[0], "보유 자원");
                int n = WNumber(a[1], "증감량", -99999999, 99999999);
                if ((long)r.value + n < 0 || (long)r.value + n > r.Max) throw new ArgumentException("변경 후 보유량이 허용 범위를 벗어납니다.");
                r.Mod(n); return r.Name + " " + r.value;
            }, new Arg("자원", "money", "", "world.resources"), new Arg("증감량", "100"));
            Cmd(WHome, "world.home.exp", "거점 경험치 추가", "거점 정책과 승급 조건이 적용됩니다.", true, a =>
            {
                var b = WBranch();
                if (b.lv >= b.MaxLv) return "이미 최고 레벨입니다.";
                // FactionBranch.ModExp adds nothing while the stop-growth policy (2515) is active.
                if (b.policies.IsActive(2515)) throw new InvalidOperationException("거점 성장을 멈추는 정책이 시행 중이라 경험치가 오르지 않습니다.");
                b.ModExp(WNumber(a[0], "경험치", 1, 100000));
                return "레벨 " + b.lv + " · 경험치 " + b.exp;
            }, new Arg("경험치", "10"));

            Page("생활·거점", WCivic, "정책·연구", "현재 거점에서 해금한 정책과 연구 계획을 선택합니다.");
            Cmd(WCivic, "world.civic.inspect", "행정 현황", "정책 AP와 남은 연구의 지식 비용입니다.", false, a =>
            {
                var b = WBranch();
                return "행정력 " + b.policies.CurrentAP() + " / " + b.MaxAP + "\n" +
                    WLines(b.policies.list.Select(p => (p.active ? "시행 · " : "중지 · ") + p.Name + " · AP " + p.Cost)) +
                    "\n연구\n" + WLines(b.researches.plans.Select(p => p.Name + " · 지식 " + p.source.tech));
            });
            Cmd(WCivic, "world.civic.policy", "정책 시행·중지", "거점에서 해금한 정책에 AP 한도를 적용합니다.", true, a =>
            {
                var b = WBranch(); var p = WFind(b.policies.list, v => v.id.ToString() == a[0], "정책");
                bool on = WNumber(a[1], "시행 여부", 0, 1) == 1;
                if (on && !p.active)
                {
                    if (b.policies.CurrentAP() + p.Cost > b.MaxAP) throw new InvalidOperationException("행정력이 부족합니다.");
                    // The rules of the game's own policy board (ContentPolicy): two pairs that exclude
                    // each other, and tax-free land in at most three bases.
                    int rival = p.id == 2515 ? 2516 : p.id == 2516 ? 2515 : p.id == 2814 ? 2823 : p.id == 2823 ? 2814 : 0;
                    if (rival != 0 && b.policies.IsActive(rival))
                        throw new InvalidOperationException("함께 시행할 수 없는 정책이 시행 중입니다: " + b.policies.list.First(v => v.id == rival && v.active).Name);
                    if (p.id == 2514 && EClass.pc.faction.CountTaxFreeLand() >= 3) throw new InvalidOperationException("이 정책은 거점 세 곳까지만 시행할 수 있습니다.");
                }
                b.policies.SetActive(p.id, on);
                // These five apply to the whole faction; the game switches them in every base at once.
                if (p.id == 2705 || p.id == 2708 || p.id == 2710 || p.id == 2711 || p.id == 2712) EClass.pc.faction.SetGlobalPolicyActive(p.id, on);
                b.policies.RefreshEffects(); return p.Name + (on ? " 시행" : " 중지");
            }, new Arg("정책 ID", "", "", "world.policies"), new Arg("시행 1 / 중지 0", "1"));
            Cmd(WCivic, "world.civic.research", "연구 실행", "거점의 지식을 지불하고 선택한 연구를 한 단계 완료합니다.", true, a =>
            {
                var b = WBranch(); var p = WFind(b.researches.plans, v => v.id == a[0], "연구");
                if (!b.researches.CanCompletePlan(p)) throw new InvalidOperationException("지식이 부족합니다. 필요 " + p.source.tech);
                string name = p.Name;
                b.resources.knowledge.Mod(-p.source.tech); b.researches.CompletePlan(p); return name + " 연구 완료";
            }, new Arg("계획 ID", "", "", "world.plans"));

            Page("생활·거점", WTrade, "경제·상점", "현재 지역의 상점 재고와 투자 상태를 확인하고 지역 경제를 변경합니다.");
            var shopArg = new Arg("상인 UID", "", "비우면 선택한 상인 또는 좌표", "world.merchants");
            Cmd(WTrade, "world.trade.shop", "상점 재고 검사", "이미 생성된 판매함을 읽습니다. 항목마다 수량과 UID를 표시합니다.", false, a =>
            {
                var c = WShop(a[0]); var chest = c.things.Find("chest_merchant");
                return c.Name + " · " + c.trait.ShopType + " · 상점 레벨 " + c.trait.ShopLv + " · 투자 " + c.c_invest +
                    "\n" + (chest == null ? "아직 생성된 재고가 없습니다." : WLines(chest.things.Select(t => t.Name + " × " + t.Num + " · UID " + t.uid)));
            }, shopArg);
            Cmd(WTrade, "world.trade.restock", "판매 재고 갱신", "일반 재입고 상점의 판매함을 비용 없이 다시 채웁니다.", true, a =>
            {
                var c = WShop(a[0]);
                if (c.trait.RestockDay < 0 || c.trait.CostRerollShop <= 0) throw new InvalidOperationException("재고 갱신을 지원하지 않는 상점입니다.");
                c.c_dateStockExpire = 0; c.trait.OnBarter(reroll: true);
                var chest = c.things.Find("chest_merchant"); return c.Name + " · 재고 " + (chest == null ? 0 : chest.things.Count) + "종";
            }, shopArg);
            Cmd(WTrade, "world.trade.invest", "상점에 1회 투자", "일반 투자 비용을 지불하고 상점 레벨과 지역 영향력, 투자 경험치를 반영합니다.", true, a =>
            {
                var c = WShop(a[0]);
                if (!c.trait.CanInvest) throw new InvalidOperationException("투자를 받지 않는 상인입니다.");
                int cost = CalcMoney.InvestShop(EClass.pc, c);
                if (cost < 0 || EClass.pc.GetCurrency() < cost) throw new InvalidOperationException("소지금 부족 · 필요 " + cost);
                EClass.pc.ModCurrency(-cost); c.c_invest++; EClass._zone.ModInfluence(1);
                // Through the element container, not Card.ModExp: the game changed that method's
                // amount from int to float in EA 23.364, and a DLL built for one does not find
                // the other. Card.ModExp only forwards to this call, which is the same in both.
                EClass.pc.elements.ModExp(292, 50 + c.c_invest * 20); Guild.Merchant.AddContribution(5 + c.c_invest);
                return c.Name + " · 지출 " + cost + " · 투자 " + c.c_invest + " · 레벨 " + c.trait.ShopLv;
            }, shopArg);
            Cmd(WTrade, "world.trade.region", "지역 경제 검사", "지역의 영향력과 발전도입니다.", false, a =>
                EClass._zone.Name + " · 영향력 " + EClass._zone.influence + " · 발전도 " + EClass._zone.development);
            Cmd(WTrade, "world.trade.development", "지역 발전도 증감", "현재 마을이나 거점의 발전도를 조정합니다.", true, a =>
            {
                var z = EClass._zone;
                if (!z.IsTown && !z.IsPCFaction) throw new InvalidOperationException("마을이나 거점에서 실행하세요.");
                int n = WNumber(a[0], "발전도 증감량", -100000, 100000);
                if ((long)z.development + n < 0 || (long)z.development + n > int.MaxValue) throw new ArgumentException("범위를 벗어난 발전도입니다.");
                z.ModDevelopment(n); return z.Name + " · 발전도 " + z.development;
            }, new Arg("증감량", "10"));

            Page("생활·거점", WFaction, "세력·길드", "등록된 세력을 선택해 우호도와 길드 기여도를 확인합니다.");
            var factionArg = new Arg("세력 ID", "", "", "world.factions");
            Cmd(WFaction, "world.faction.info", "세력 상세", "관계, 등급, 기여도를 표시합니다.", false, a =>
            {
                var f = WFind(EClass.game.factions.dictAll.Values, v => v.id == a[0], "세력");
                return f.Name + " · " + f.relation.GetTextRelation() + "\n우호도 " + f.relation.affinity + " · 등급 " + f.relation.rank +
                    " · 기여도 " + f.relation.exp + " / " + f.relation.ExpToNext;
            }, factionArg);
            Cmd(WFaction, "world.faction.affinity", "세력 우호도 증감", "선택한 세력의 관계 수치에 입력값을 더합니다.", true, a =>
            {
                var f = WFind(EClass.game.factions.dictAll.Values, v => v.id == a[0], "세력");
                int n = WNumber(a[1], "증감량", -10000, 10000);
                if ((long)f.relation.affinity + n > int.MaxValue || (long)f.relation.affinity + n < int.MinValue)
                    throw new ArgumentException("관계 수치의 범위를 벗어납니다.");
                f.ModRelation(n); return f.Name + " · 우호도 " + f.relation.affinity;
            }, factionArg, new Arg("증감량", "10"));
            Cmd(WFaction, "world.faction.contribution", "길드 기여도 추가", "가입한 길드의 기여도를 올립니다. 승급은 길드 마스터와 대화해야 이루어집니다.", true, a =>
            {
                var f = WFind(EClass.game.factions.dictAll.Values, v => v.id == a[0], "길드");
                if (!(f is Guild) || f.relation.type != FactionRelation.RelationType.Member) throw new InvalidOperationException("가입한 길드를 선택하세요.");
                f.AddContribution(WNumber(a[1], "기여도", 1, 100000));
                return f.Name + " · 등급 " + f.relation.rank + " · 기여도 " + f.relation.exp;
            }, factionArg, new Arg("기여도", "10"));
        }
    }
}
