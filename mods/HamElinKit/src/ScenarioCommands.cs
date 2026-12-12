using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using UnityEngine;

namespace HamElinKit {
    public sealed partial class Lab {
        static SourceObj.Row cachedAutoLandCrop;

        // Generic write-gated building blocks shared by JSON test environment presets under DataDir/scenarios/.
        void RegisterScenarioCommands() {
            Cmd("scenarios", "scenario.field.ensure", "평지 실험장 준비", "이미 평지 실험장이면 그대로 두고, 아니면 새 41×41 평지 실험장으로 이동합니다.", true, a => {
                if (InFlatField) {
                    RefreshScenarioAnchor();
                    return "현재 평지 실험장 유지";
                }
                var origin = EClass._zone;
                if (origin.IsInstance || origin.IsRegion || origin.Region == null)
                    throw CtError("월드 지도나 임시 지역을 나와 일반 지역에서 입장하세요.");
                string title = string.IsNullOrWhiteSpace(a[0]) ? KitText.Display("평지 실험장") : a[0].Trim();
                var field = CreateFlatField(FlatFieldId, title);
                BeginZoneTravel(field);
                EClass.pc.MoveZone(field, ZoneTransition.EnterState.Center);
                return "41×41 평지 실험장으로 이동 요청";
            }, new Arg("이름", ""));

            Cmd("scenarios", "scenario.field.clear", "평지 실험장 초기화", "평지 실험장 내부의 지형·물건·외부 인물을 비우고 플레이어를 중앙으로 옮깁니다.", true, a => {
                if (!InFlatField) throw new InvalidOperationException("평지 실험장 안에서만 지도를 초기화할 수 있습니다.");
                var map = EClass._map;
                var floor = ScFloor(string.IsNullOrWhiteSpace(a[0]) ? "40" : a[0]);
                int mat = floor.DefaultMaterial.id;
                if (!string.IsNullOrWhiteSpace(a[2])) {
                    if (!Enum.TryParse(a[2].Trim(), true, out Weather.Condition cond) || !Enum.IsDefined(typeof(Weather.Condition), cond) || cond == Weather.Condition.None)
                        throw new ArgumentException("목록에서 날씨를 선택하세요.");
                    EClass.world.weather.SetCondition(cond);
                    EClass.screen?.RefreshWeather();
                }
                if (!string.IsNullOrWhiteSpace(a[1])) {
                    EClass.world.date.hour = WNumber(a[1].Trim(), "시각", 0, 23);
                }
                for (int i = map.things.Count - 1; i >= 0; i--) map.things[i].Destroy();
                for (int i = map.charas.Count - 1; i >= 0; i--) {
                    var ch = map.charas[i];
                    if (ch != null && !ch.IsPC && !ch.IsPCParty) ch.Destroy();
                }
                map.bounds.ForeachCell(cell => {
                    int x = cell.x, z = cell.z;
                    if (cell.HasBlock) map.SetBlock(x, z);
                    if (cell.HasObj) map.SetObj(x, z, 0);
                    map.RemovePlant(new Point(x, z));
                    map.SetLiquid(x, z, 0, 0);
                    map.SetFloor(x, z, mat, floor.id);
                    cell.isWatered = false;
                    cell.isClearSnow = true;
                    cell.isModified = false;
                    cell.isSeen = true;
                });
                var center = map.bounds.GetCenterPos().Copy();
                EClass.pc.Teleport(center, true, true);
                RefreshScenarioAnchor();
                map.RefreshAllTiles();
                return "평지 초기화 완료";
            }, new Arg("바닥 ID", "40"), new Arg("시각 (0~23)", ""), new Arg("날씨", ""));

            Cmd("scenarios", "scenario.pc.ready", "플레이어 상태 준비", "체력·마나·스태미나를 최대로 채우고 배고픔과 졸림을 맞춥니다.", true, a => {
                var pc = EClass.pc;
                pc.hp = pc.MaxHP;
                pc.mana.value = pc.mana.max;
                pc.stamina.value = pc.stamina.max;
                if (!string.IsNullOrWhiteSpace(a[0])) pc.hunger.value = WNumber(a[0].Trim(), "배고픔", 0, pc.hunger.max);
                if (!string.IsNullOrWhiteSpace(a[1])) pc.sleepiness.value = WNumber(a[1].Trim(), "졸림", 0, pc.sleepiness.max);
                return "플레이어 상태 준비 완료";
            }, new Arg("배고픔", "30"), new Arg("졸림", "0"));

            Cmd("scenarios", "scenario.rect.floor", "사각 바닥 배치", "선택 칸을 시작점으로 지정한 크기에 바닥을 채웁니다.", true, a => {
                int w = WNumber(a[0], "가로", 1, 41), d = WNumber(a[1], "세로", 1, 41);
                var origin = ScRectOrigin(w, d);
                var floor = ScFloor(a[2]);
                int mat = ScMaterial(floor, a[3]);
                bool clear = ScBool(a[4], true);
                var map = EClass._map;
                for (int x = 0; x < w; x++) for (int z = 0; z < d; z++) {
                    int cx = origin.x + x, cz = origin.z + z;
                    var cell = map.cells[cx, cz];
                    if (clear) {
                        if (cell.HasBlock) map.SetBlock(cx, cz);
                        if (cell.HasObj) map.SetObj(cx, cz, 0);
                        map.RemovePlant(new Point(cx, cz));
                        map.SetLiquid(cx, cz, 0, 0);
                        cell.isWatered = false;
                    }
                    map.SetFloor(cx, cz, mat, floor.id);
                    cell.isClearSnow = true;
                    cell.isModified = false;
                }
                return WPos(origin) + " " + w + "×" + d + " " + floor.GetName();
            }, new Arg("가로", "1"), new Arg("세로", "1"), new Arg("바닥 ID", "40"), new Arg("재질", ""), new Arg("초기화 (0/1)", "1"));

            Cmd("scenarios", "scenario.rect.block", "사각 블록 배치", "선택 칸을 시작점으로 지정한 크기에 블록을 채우거나 비웁니다.", true, a => {
                int w = WNumber(a[0], "가로", 1, 41), d = WNumber(a[1], "세로", 1, 41);
                var origin = ScRectOrigin(w, d);
                string spec = (a[2] ?? "").Trim();
                var map = EClass._map;
                bool remove = spec.Length == 0 || spec == "0" || spec.Equals("none", StringComparison.OrdinalIgnoreCase);
                SourceBlock.Row block = remove ? null : ScBlock(spec);
                int mat = remove ? 0 : ScMaterial(block, a[3]);
                for (int x = 0; x < w; x++) for (int z = 0; z < d; z++) {
                    int cx = origin.x + x, cz = origin.z + z;
                    if (remove) map.SetBlock(cx, cz);
                    else map.SetBlock(cx, cz, mat, block.id);
                    map.cells[cx, cz].isModified = false;
                }
                return WPos(origin) + " " + w + "×" + d + " " + (remove ? "없음" : block.GetName());
            }, new Arg("가로", "1"), new Arg("세로", "1"), new Arg("블록", "solid"), new Arg("재질", ""));

            Cmd("scenarios", "scenario.rect.enclose", "주변 8칸 막기", "선택 칸 주변 8칸을 단단한 블록으로 둘러쌉니다.", true, a => {
                var p = WPoint(true);
                var block = ScBlock("solid");
                int mat = ScMaterial(block, a[0]);
                var map = EClass._map;
                for (int dx = -1; dx <= 1; dx++) for (int dz = -1; dz <= 1; dz++) {
                    if (dx == 0 && dz == 0) continue;
                    int cx = p.x + dx, cz = p.z + dz;
                    if (!map.bounds.Contains(cx, cz)) continue;
                    map.SetBlock(cx, cz, mat, block.id);
                    map.cells[cx, cz].isModified = false;
                }
                return WPos(p) + " 주변 8칸 막음";
            }, new Arg("재질", "granite"));

            Cmd("scenarios", "scenario.rect.crop", "사각 작물 배치", "선택 칸을 시작점으로 작물과 밭·물 바닥을 지정한 성장 단계로 배치합니다.", true, a => {
                int w = WNumber(a[0], "가로", 1, 41), d = WNumber(a[1], "세로", 1, 41);
                var origin = ScRectOrigin(w, d);
                var crop = ScCrop(a[2], origin);
                int stage = ScStage(crop.growth, a[3]);
                bool watered = ScBool(a[4], true);
                string floorSpec = string.IsNullOrWhiteSpace(a[5]) ? "field" : a[5].Trim();
                bool keepFloor = floorSpec.Equals("keep", StringComparison.OrdinalIgnoreCase);
                SourceFloor.Row floor = keepFloor ? null : ScFloor(floorSpec);
                int mat = floor != null ? floor.DefaultMaterial.id : 0;
                bool isWater = floor != null && floor.tileType.IsWater;
                var map = EClass._map;
                for (int x = 0; x < w; x++) for (int z = 0; z < d; z++) {
                    int cx = origin.x + x, cz = origin.z + z;
                    var pt = new Point(cx, cz);
                    var cell = map.cells[cx, cz];
                    if (cell.HasBlock) map.SetBlock(cx, cz);
                    if (floor != null) map.SetFloor(cx, cz, mat, floor.id);
                    if (!isWater) map.SetLiquid(cx, cz, 0, 0);
                    map.SetObj(cx, cz, crop.id, 1, 0);
                    // Pass renewHarvest: false and clear isHarvested so ripe crops remain harvestable.
                    cell.growth.SetStage(stage, false);
                    cell.isHarvested = false;
                    if (!isWater) cell.isWatered = watered;
                    cell.isClearSnow = true;
                    cell.isModified = false;
                    map.AddPlant(pt, TraitSeed.MakeSeed(crop));
                }
                return WPos(origin) + " " + w + "×" + d + " " + crop.GetName();
            }, new Arg("가로", "1"), new Arg("세로", "1"), new Arg("작물", "auto:land"), new Arg("단계", "ripe"), new Arg("물주기 (0/1)", "1"), new Arg("바닥 ID", "field"));

            Cmd("scenarios", "scenario.rect.obj", "사각 오브젝트 배치", "선택 칸을 시작점으로 나무나 지형 오브젝트를 배치합니다.", true, a => {
                int w = WNumber(a[0], "가로", 1, 41), d = WNumber(a[1], "세로", 1, 41);
                var origin = ScRectOrigin(w, d);
                string spec = (a[2] ?? "").Trim();
                bool remove = spec.Length == 0 || spec == "0" || spec.Equals("none", StringComparison.OrdinalIgnoreCase);
                SourceObj.Row obj = remove ? null : ScObj(spec, origin);
                int stage = (!remove && obj.growth != null && !string.IsNullOrWhiteSpace(a[3])) ? ScStage(obj.growth, a[3]) : -1;
                var map = EClass._map;
                for (int x = 0; x < w; x++) for (int z = 0; z < d; z++) {
                    int cx = origin.x + x, cz = origin.z + z;
                    var cell = map.cells[cx, cz];
                    if (remove) {
                        map.SetObj(cx, cz, 0);
                        map.RemovePlant(new Point(cx, cz));
                        continue;
                    }
                    if (cell.HasBlock) map.SetBlock(cx, cz);
                    map.SetObj(cx, cz, obj.id, 1, 0);
                    if (stage >= 0 && cell.growth != null) {
                        cell.growth.SetStage(stage, false);
                        cell.isHarvested = false;
                    }
                    cell.isClearSnow = true;
                    cell.isModified = false;
                }
                return WPos(origin) + " " + w + "×" + d + " " + (remove ? "없음" : obj.GetName());
            }, new Arg("가로", "1"), new Arg("세로", "1"), new Arg("오브젝트", "auto:tree"), new Arg("단계", "ripe"));

            Cmd("scenarios", "scenario.thing.place", "물건 배치", "ID 또는 trait: 식으로 물건을 찾아 선택 칸에 놓거나 설치합니다.", true, a => {
                var p = WPoint(true);
                string id = ScRequireThing(a[0], out _);
                int count = string.IsNullOrWhiteSpace(a[1]) ? 1 : WNumber(a[1].Trim(), "수량", 1, 9999);
                bool install = ScBool(a[2], true);
                var thing = ThingGen.Create(id);
                if (thing.trait is TraitContainer) {
                    thing.c_lockLv = 0;
                    thing.things?.DestroyAll();
                }
                if (count > 1) thing.SetNum(count);
                if (!string.IsNullOrWhiteSpace(a[3])) ScApplyCharge(thing, WNumber(a[3].Trim(), "충전", 0, 99999));
                if (!string.IsNullOrWhiteSpace(a[4])) thing.c_altName = a[4];
                var placed = EClass._zone.AddCard(thing, p.Copy());
                if (install) placed.Install();
                return WPos(p) + " · " + thing.Name;
            }, new Arg("대상", ""), new Arg("수량", "1"), new Arg("설치 (0/1)", "1"), new Arg("충전", ""), new Arg("이름", ""));

            Cmd("scenarios", "scenario.sign.place", "표지판 배치", "현재 표시 언어에 맞춰 영문 또는 한국어 문구가 적힌 바닥 표지판을 놓습니다.", true, a => {
                var p = WPoint(true);
                string id = ScRequireThing("trait:Board", out _);
                string en = a[0] ?? "", kr = a[1] ?? "";
                string label = KitText.Code == "KR" ? (kr.Length > 0 ? kr : en) : (en.Length > 0 ? en : kr);
                var sign = ThingGen.Create(id);
                sign.c_altName = label;
                EClass._zone.AddCard(sign, p.Copy()).Install();
                return WPos(p) + " · " + label;
            }, new Arg("영문 문구", ""), new Arg("한국어 문구", ""));

            Cmd("scenarios", "scenario.container.fill", "상자에 물건 넣기", "선택 칸의 마지막 상자에 지정한 아이템을 생성해 넣습니다.", true, a => {
                var p = WPoint(true);
                var box = p.Things.LastOrDefault(t => t != null && !t.isDestroyed && t.trait is TraitContainer)
                    ?? throw new InvalidOperationException("선택 칸에 상자가 없습니다.");
                string id = ScRequireThing(a[0], out _);
                int count = string.IsNullOrWhiteSpace(a[1]) ? 1 : WNumber(a[1].Trim(), "수량", 1, 9999);
                var item = ThingGen.Create(id);
                if (count > 1) item.SetNum(count);
                if (!string.IsNullOrWhiteSpace(a[2])) item.ChangeMaterial(ScMaterialId(a[2].Trim()));
                ScApplyItemFlags(item, a[3]);
                box.AddThing(item, false);
                return box.Name + " ← " + item.Name;
            }, new Arg("대상", ""), new Arg("수량", "1"), new Arg("재질", ""), new Arg("상태", ""));

            Cmd("scenarios", "scenario.item.ensure", "소지품 보충", "가방에 부족한 수량만 채워 넣고 필요하면 충전량·장착·인챈트 정리를 적용합니다.", true, a => {
                string spec = (a[0] ?? "").Trim();
                int minCount = string.IsNullOrWhiteSpace(a[1]) ? 1 : WNumber(a[1].Trim(), "최소 수량", 1, 9999);
                var opts = ParseOptions(a[3]);
                var pc = EClass.pc;
                Thing target;
                bool created = false;
                if (spec.StartsWith("seed:", StringComparison.OrdinalIgnoreCase)) {
                    var crop = ScCrop(spec.Substring(5), ScProbePoint());
                    Func<Thing, bool> isSeed = t => t.trait is TraitSeed && t.refVal == crop.id;
                    int have = ScCountCarried(isSeed);
                    if (have < minCount) {
                        pc.AddThing(TraitSeed.MakeSeed(crop).SetNum(minCount - have));
                        created = true;
                    }
                    target = ScFindCarried(isSeed);
                } else {
                    string id = ScRequireThing(spec, out var match);
                    int have = ScCountCarried(match);
                    if (have < minCount) {
                        var fresh = ThingGen.Create(id);
                        if (minCount - have > 1) fresh.SetNum(minCount - have);
                        if (opts.Contains("clear770")) fresh.elements.SetBase(770, 0);
                        target = pc.AddThing(fresh);
                        created = true;
                    } else {
                        target = ScFindCarried(match);
                    }
                }
                if (target != null) {
                    if (!string.IsNullOrWhiteSpace(a[2])) ScApplyCharge(target, WNumber(a[2].Trim(), "충전", 0, 99999));
                    if (opts.Contains("hold")) EClass.player.SetCurrentHotItem(new HotItemHeld(target));
                    if (opts.Contains("bait")) EClass.player.eqBait = target;
                }
                pc.SetDirtyWeight();
                pc.CalcBurden();
                return (target?.Name ?? spec) + (created ? " +" : "");
            }, new Arg("대상", ""), new Arg("최소 수량", "1"), new Arg("충전", ""), new Arg("옵션", ""));

            Cmd("scenarios", "scenario.chara.spawn", "캐릭터 배치", "선택 칸 주변에 지정한 캐릭터를 배치합니다.", true, a => {
                var p = WPoint(true);
                string id = (a[0] ?? "").Trim();
                if (!EClass.sources.charas.map.ContainsKey(id)) throw new ArgumentException("등록된 캐릭터 ID를 입력하세요: " + id);
                int count = string.IsNullOrWhiteSpace(a[1]) ? 1 : WNumber(a[1].Trim(), "수량", 1, 30);
                bool joinBranch = ScBool(a[2], false);
                if (joinBranch && EClass.Branch == null) throw new InvalidOperationException("소유 거점에서만 거점 소속으로 등록할 수 있습니다.");
                bool setFur = !string.IsNullOrWhiteSpace(a[3]);
                int fur = setFur ? WNumber(a[3].Trim(), "털", 0, 100) : 0;
                var bounds = EClass._map.bounds;
                for (int i = 0; i < count; i++) {
                    int cx = Mathf.Clamp(p.x + i * 2, bounds.x, bounds.maxX);
                    var at = new Point(cx, p.z).GetNearestPoint(false, false) ?? p.Copy();
                    var ch = CharaGen.Create(id);
                    EClass._zone.AddCard(ch, at);
                    if (joinBranch) EClass.Branch.AddMemeber(ch);
                    if (setFur) ch.c_fur = fur;
                }
                return id + " ×" + count;
            }, new Arg("캐릭터 ID", ""), new Arg("수량", "1"), new Arg("거점 소속 (0/1)", "0"), new Arg("털 (0~100)", ""));
        }

        Point ScRectOrigin(int w, int d) {
            var p = WPoint(true);
            var b = EClass._map.bounds;
            if (p.x + w - 1 > b.maxX || p.z + d - 1 > b.maxZ)
                throw new InvalidOperationException("사각 범위가 현재 지도 경계를 벗어납니다.");
            return p;
        }

        static bool ScBool(string text, bool fallback) {
            if (string.IsNullOrWhiteSpace(text)) return fallback;
            switch (text.Trim().ToLowerInvariant()) {
                case "1": case "true": case "yes": return true;
                case "0": case "false": case "no": return false;
                default: throw new ArgumentException("참/거짓 값은 0 또는 1이어야 합니다.");
            }
        }

        static HashSet<string> ParseOptions(string text) {
            var set = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            if (string.IsNullOrWhiteSpace(text)) return set;
            foreach (string raw in text.Split(',')) {
                string part = raw.Trim();
                if (part.Length > 0) set.Add(part);
            }
            return set;
        }

        static SourceFloor.Row ScFloor(string spec) {
            string s = (spec ?? "").Trim();
            if (s.Equals("water", StringComparison.OrdinalIgnoreCase))
                return EClass.sources.floors.rows.First(r => r.id > 0 && r.tileType.IsWater);
            if (s.Equals("field", StringComparison.OrdinalIgnoreCase))
                return EClass.sources.floors.map[4];
            if (int.TryParse(s, NumberStyles.Integer, CultureInfo.InvariantCulture, out int id) && EClass.sources.floors.map.TryGetValue(id, out var byId))
                return byId;
            return EClass.sources.floors.rows.FirstOrDefault(r => r.id > 0 && string.Equals(r.alias, s, StringComparison.OrdinalIgnoreCase))
                ?? throw new ArgumentException("알 수 없는 바닥입니다: " + s);
        }

        static SourceBlock.Row ScBlock(string spec) {
            string s = (spec ?? "").Trim();
            if (s.Equals("solid", StringComparison.OrdinalIgnoreCase))
                return EClass.sources.blocks.rows.First(r => r.id > 0 && r.tileType.IsFullBlock);
            if (int.TryParse(s, NumberStyles.Integer, CultureInfo.InvariantCulture, out int id) && EClass.sources.blocks.map.TryGetValue(id, out var byId))
                return byId;
            return EClass.sources.blocks.rows.FirstOrDefault(r => r.id > 0 && string.Equals(r.alias, s, StringComparison.OrdinalIgnoreCase))
                ?? throw new ArgumentException("알 수 없는 블록입니다: " + s);
        }

        static int ScMaterial(TileRow tile, string spec) {
            return string.IsNullOrWhiteSpace(spec) ? tile.DefaultMaterial.id : ScMaterialId(spec.Trim());
        }

        static int ScMaterialId(string spec) {
            if (int.TryParse(spec, NumberStyles.Integer, CultureInfo.InvariantCulture, out int id)) {
                if (EClass.sources.materials.map.ContainsKey(id)) return id;
                throw new ArgumentException("등록된 재질 ID를 선택하세요.");
            }
            if (EClass.sources.materials.alias.TryGetValue(spec, out var row)) return row.id;
            var ci = EClass.sources.materials.rows.FirstOrDefault(r => string.Equals(r.alias, spec, StringComparison.OrdinalIgnoreCase));
            if (ci != null) return ci.id;
            throw new ArgumentException("등록된 재질 ID를 선택하세요.");
        }

        static Point ScProbePoint() {
            var map = EClass._map;
            var center = map.bounds.GetCenterPos();
            if (!center.cell.HasObj) return center.Copy();
            Point empty = null;
            map.bounds.ForeachCell(c => { if (empty == null && !c.HasObj) empty = new Point(c.x, c.z); });
            return empty ?? EClass.pc.pos.Copy();
        }

        static SourceObj.Row ScFindAutoLandCrop(Point probe) {
            if (cachedAutoLandCrop != null) return cachedAutoLandCrop;
            var map = EClass._map;
            int oldObj = probe.cell.obj;
            int oldVal = probe.cell.objVal;
            bool oldHarvested = probe.cell.isHarvested;
            var candidates = EClass.sources.objs.rows
                .Where(r => r.growth != null && r.growth.HarvestStage > 0
                    && r.growth.StageLength > r.growth.HarvestStage + 1
                    && !r.tag.Contains("flood") && !r.tag.Contains("undersea")
                    && !(r.growth is GrowSystemTree))
                .OrderBy(r => r.alias == "wheat" ? 0 : 1);
            try {
                foreach (var row in candidates) {
                    map.SetObj(probe.x, probe.z, row.id, 1, 0);
                    probe.cell.growth.SetStage(row.growth.HarvestStage, false);
                    probe.cell.isHarvested = false;
                    bool ripeOk = probe.cell.CanHarvest() && probe.cell.CanReapSeed() && !probe.cell.growth.IsWithered();
                    probe.cell.growth.SetStage(row.growth.StageLength - 1, false);
                    probe.cell.isHarvested = false;
                    bool witheredOk = probe.cell.growth.IsWithered();
                    if (ripeOk && witheredOk) return cachedAutoLandCrop = row;
                }
            } finally {
                map.SetObj(probe.x, probe.z, oldObj, oldVal);
                probe.cell.isHarvested = oldHarvested;
            }
            return null;
        }

        static SourceObj.Row ScCrop(string spec, Point probe) {
            string s = (spec ?? "").Trim();
            SourceObj.Row row;
            if (s.Equals("auto:land", StringComparison.OrdinalIgnoreCase)) {
                row = ScFindAutoLandCrop(probe);
            } else if (s.Equals("auto:water", StringComparison.OrdinalIgnoreCase)) {
                row = EClass.sources.objs.rows
                    .Where(r => r.growth != null && r.growth.HarvestStage > 0 && (r.tag.Contains("flood") || r.tag.Contains("undersea")))
                    .OrderBy(r => r.growth is GrowSystemRice ? 0 : 1)
                    .FirstOrDefault();
            } else if (int.TryParse(s, NumberStyles.Integer, CultureInfo.InvariantCulture, out int id) && EClass.sources.objs.map.TryGetValue(id, out var byId)) {
                row = byId;
            } else {
                row = EClass.sources.objs.rows.FirstOrDefault(r => string.Equals(r.alias, s, StringComparison.OrdinalIgnoreCase));
            }
            if (row == null || row.growth == null) throw new ArgumentException("알 수 없는 작물입니다: " + s);
            return row;
        }

        static SourceObj.Row ScObj(string spec, Point probe) {
            string s = (spec ?? "").Trim();
            if (s.Equals("auto:tree", StringComparison.OrdinalIgnoreCase)) {
                return EClass.sources.objs.rows
                    .Where(r => r.growth is GrowSystemTree)
                    .OrderBy(r => (r.alias ?? "").IndexOf("mushroom", StringComparison.OrdinalIgnoreCase) >= 0 ? 1 : 0)
                    .ThenBy(r => r.growth.HarvestStage > 0 ? 0 : 1)
                    .FirstOrDefault()
                    ?? throw new ArgumentException("알 수 없는 오브젝트입니다: " + s);
            }
            if (s.Equals("auto:land", StringComparison.OrdinalIgnoreCase) || s.Equals("auto:water", StringComparison.OrdinalIgnoreCase))
                return ScCrop(s, probe);
            if (int.TryParse(s, NumberStyles.Integer, CultureInfo.InvariantCulture, out int id) && EClass.sources.objs.map.TryGetValue(id, out var byId))
                return byId;
            return EClass.sources.objs.rows.FirstOrDefault(r => string.Equals(r.alias, s, StringComparison.OrdinalIgnoreCase))
                ?? throw new ArgumentException("알 수 없는 오브젝트입니다: " + s);
        }

        static int ScStage(GrowSystem growth, string spec) {
            string s = (spec ?? "").Trim().ToLowerInvariant();
            int max = Math.Max(0, growth.StageLength - 1);
            switch (s) {
                case "seed": return 0;
                case "young": return Math.Min(1, max);
                case "ripe": return Math.Min(growth.HarvestStage, max);
                case "withered": return max;
                default: return WNumber(s, "단계", 0, max);
            }
        }

        static string ScRequireThing(string spec, out Func<Thing, bool> match) {
            string s = (spec ?? "").Trim();
            if (s.Length == 0) throw new ArgumentException("대상 ID 또는 trait: 식을 입력하세요.");
            if (!s.StartsWith("trait:", StringComparison.OrdinalIgnoreCase)) {
                if (!EClass.sources.things.map.ContainsKey(s)) throw new ArgumentException("알 수 없는 물건입니다: " + s);
                match = t => t.id == s;
                return s;
            }
            var parts = s.Substring(6).Split('+');
            string traitName = parts[0].Trim();
            var asm = typeof(Trait).Assembly;
            var want = asm.GetType("Trait" + traitName) ?? throw new ArgumentException("알 수 없는 특성입니다: " + traitName);
            var checks = new List<Func<Thing, bool>> { t => t.trait != null && want.IsAssignableFrom(t.trait.GetType()) };
            for (int i = 1; i < parts.Length; i++) {
                string token = parts[i].Trim();
                if (token.Length == 0) continue;
                if (token.StartsWith("ele:", StringComparison.OrdinalIgnoreCase)) {
                    int ele = WNumber(token.Substring(4), "요소 ID", 0, int.MaxValue);
                    checks.Add(t => t.HasElement(ele));
                } else if (token.Equals("safe", StringComparison.OrdinalIgnoreCase)) {
                    checks.Add(t => !(t.trait is TraitFertilizer f && f.Defertilize));
                } else if (token.Equals("edible", StringComparison.OrdinalIgnoreCase)) {
                    checks.Add(t => EClass.pc.CanEat(t, true));
                } else {
                    throw new ArgumentException("알 수 없는 대상 조건입니다: " + token);
                }
            }
            bool Fits(Thing t) {
                for (int i = 0; i < checks.Count; i++) if (!checks[i](t)) return false;
                return true;
            }
            match = Fits;
            for (int pass = 0; pass < 2; pass++) foreach (var row in EClass.sources.things.rows) {
                if (row.trait == null || row.trait.Length == 0) continue;
                if (pass == 0 ? row.trait[0] != traitName : row.trait[0] == traitName) continue;
                var type = asm.GetType("Trait" + row.trait[0]);
                if (type == null || !want.IsAssignableFrom(type)) continue;
                if (checks.Count == 1) return row.id;
                var sample = ThingGen.Create(row.id);
                bool ok = Fits(sample);
                sample.Destroy();
                if (ok) return row.id;
            }
            throw new ArgumentException("알 수 없는 물건입니다: " + s);
        }

        static void ScApplyCharge(Thing thing, int charge) {
            if (thing.trait is TraitToolWaterCan waterCan) thing.SetCharge(Mathf.Clamp(charge, 0, waterCan.MaxCharge));
            else thing.SetCharge(charge);
        }

        static void ScApplyItemFlags(Thing item, string text) {
            foreach (string token in ParseOptions(text)) {
                string low = token.ToLowerInvariant();
                if (low == "blessed") item.SetBlessedState(BlessedState.Blessed);
                else if (low == "normal") item.SetBlessedState(BlessedState.Normal);
                else if (low == "cursed") item.SetBlessedState(BlessedState.Cursed);
                else if (low == "doomed") item.SetBlessedState(BlessedState.Doomed);
                else if (low == "identified") item.c_IDTState = 0;
                else if (low.StartsWith("enc:", StringComparison.Ordinal)) item.encLV = WNumber(low.Substring(4), "강화", -99, 999);
                else throw new ArgumentException("알 수 없는 대상 조건입니다: " + token);
            }
        }

        static Thing ScFindCarried(Func<Thing, bool> match) {
            Thing found = null;
            EClass.pc.things.Foreach(t => {
                if (found == null && t != null && !t.isDestroyed && match(t)) found = t;
            }, true);
            return found;
        }

        static int ScCountCarried(Func<Thing, bool> match) {
            int total = 0;
            EClass.pc.things.Foreach(t => {
                if (t != null && !t.isDestroyed && match(t)) total += t.Num;
            }, true);
            return total;
        }
    }
}
