using System;
using UnityEngine;

namespace HamElinKit {
    // Damage meter. Polls the target once per frame: whatever HP is missing since the last frame is
    // counted as damage, then HP is refilled. The target is kept invulnerable so a single hit cannot
    // kill it between two polls; a hit larger than the remaining HP is clipped to it. Several hits in
    // one frame are counted as one record. No Harmony hook is involved.
    public sealed partial class Lab {
        const int DummyHp=1000000;
        Chara meterTarget;
        Game meterGame;
        long meterTotal;
        int meterHits,meterMax,meterLast,meterStartTurn,meterBase;
        bool meterAddedShield,meterDummy;

        void RegisterCheatMeter() {
            const string page=CheatCombatPage;
            Cmd(page,"cheat.dummy.spawn","허수아비 소환","선택한 칸 근처에 움직이지도 행동하지도 않는 적대 인물을 세우고 바로 피해 측정을 시작합니다.",true,a=>{
                if(!EClass.sources.charas.map.ContainsKey(a[0]))throw CtError("인물 원본을 선택하세요.");
                int lv=CtInt(a[1],"생성 레벨",1,1000);
                if(EClass._zone.IsRegion)throw CtError("지역 지도에서 사용하세요.");
                Point p=TargetPoint.GetNearestPoint(false,false,false);
                if(p==null||!p.IsInBounds||p.IsBlocked||p.HasChara)throw CtError("배치 가능한 빈 칸이 없습니다.");
                var c=CharaGen.Create(a[0],lv);EClass._zone.AddCard(c,p);
                c.SetHostility(Hostility.Enemy);
                c.noMove=true;
                // The suspension the gene machine uses: the character keeps consuming its turns.
                c.AddCondition<ConSuspend>(100,true);
                // Scale the life multiplier (element 60) so hits are rarely clipped by the HP pool.
                int life=Mathf.Max(1,c.Evalue(60)),hp=Mathf.Max(1,c.MaxHP);
                if(hp<DummyHp)c.elements.ModBase(60,(int)Math.Min(int.MaxValue/4,(long)life*(DummyHp/hp))-life);
                StartMeter(c,true);
                return CtLabel(c)+" · 허수아비 · HP "+c.MaxHP.ToString("#,0")+" · "+CtPosition(c.pos);
            },new Arg("인물 원본","putty","","ct.charas"),new Arg("생성 레벨","1").Int(1,1000));
            Cmd(page,"cheat.meter.start","피해 측정 시작","선택한 인물이 받는 피해를 매 프레임 합산합니다. 측정하는 동안 대상은 죽지 않고 HP가 다시 찹니다.",true,a=>{
                var c=CtActor(a[0]);
                if(c.IsPC)throw CtError("플레이어가 아닌 인물을 선택하세요.");
                StartMeter(c,false);
                return CtLabel(c)+" · 측정 시작 · HP "+c.MaxHP.ToString("#,0");
            },CtActorArg("측정 대상","target"));
            Cmd(page,"cheat.meter.reset","측정값 초기화","같은 대상을 계속 측정하면서 합계와 턴을 0부터 다시 셉니다.",false,a=>{
                if(meterTarget==null)throw CtError("측정 중인 대상이 없습니다.");
                ClearMeter();
                return CtLabel(meterTarget)+" · 측정값 초기화";
            });
            Cmd(page,"cheat.meter.report","측정 결과","누적 피해, 경과 턴, 턴당 평균, 최대 피해를 보여 줍니다.",false,a=>{
                if(meterTarget==null)throw CtError("측정 중인 대상이 없습니다.");
                return MeterReport();
            });
            Cmd(page,"cheat.meter.stop","피해 측정 끝","측정을 멈추고 결과를 남깁니다. 측정하려고 붙인 무적 상태도 거둡니다.",false,a=>{
                if(meterTarget==null)throw CtError("측정 중인 대상이 없습니다.");
                string report=MeterReport();
                StopMeter();
                return report;
            });
        }

        void StartMeter(Chara c,bool dummy) {
            if(meterTarget!=null&&meterTarget!=c)StopMeter();
            meterTarget=c;meterGame=EClass.game;meterDummy=dummy;
            meterAddedShield=!c.HasCondition<ConInvulnerable>();
            c.hp=meterBase=c.MaxHP;
            ClearMeter();
        }
        void ClearMeter() {
            meterTotal=0;meterHits=meterMax=meterLast=0;
            meterStartTurn=EClass.player.stats.turns;
        }
        void StopMeter() {
            var c=meterTarget;
            meterTarget=null;meterGame=null;
            if(c!=null&&meterAddedShield&&!c.isDestroyed&&c.HasCondition<ConInvulnerable>())c.RemoveCondition<ConInvulnerable>();
        }
        int MeterTurns=>meterTarget==null?0:Mathf.Max(0,EClass.player.stats.turns-meterStartTurn);
        string MeterAverage=>MeterTurns>0?(meterTotal/(double)MeterTurns).ToString("#,0.0"):"-";
        string MeterReport() {
            return CtLabel(meterTarget)+(meterDummy?" · 허수아비":"")+
                "\n누적 피해 "+meterTotal.ToString("#,0")+" · 경과 턴 "+MeterTurns+" · 턴당 평균 "+MeterAverage+
                "\n최대 피해 "+meterMax.ToString("#,0")+" · 마지막 피해 "+meterLast.ToString("#,0")+" · 피해 기록 횟수 "+meterHits;
        }

        void MeterTick() {
            var c=meterTarget;
            if(c==null)return;
            if(!WorldReady||!ReferenceEquals(meterGame,EClass.game)||c.isDestroyed||c.isDead||c.currentZone!=EClass._zone) {
                meterTarget=null;meterGame=null;
                Log("피해 측정을 멈췄습니다. 대상이 지도를 떠났거나 사라졌습니다.",1);
                return;
            }
            if(!c.HasCondition<ConInvulnerable>())c.AddCondition<ConInvulnerable>(100,true);
            // Measure against the HP we refilled to last time. If max HP moved since (level, buff, gear),
            // the lower of the two is the baseline, so the change itself is not counted as damage.
            int max=c.MaxHP,baseline=Mathf.Min(meterBase,max);
            if(c.hp<baseline) {
                int dealt=baseline-Mathf.Max(0,c.hp);
                meterTotal+=dealt;meterHits++;meterLast=dealt;
                if(dealt>meterMax)meterMax=dealt;
            }
            if(c.hp!=max)c.hp=max;
            meterBase=max;
        }

        void DrawCheatMeter(bool local) {
            if(meterTarget!=null) {
                ReadRow("대상",CtLabel(meterTarget)+(meterDummy?" · 허수아비":""));
                ReadRow("누적 피해",meterTotal.ToString("#,0"),(Color)kWarn);
                ReadRow("경과 턴",MeterTurns.ToString(),null,"측정을 시작한 뒤 플레이어가 보낸 턴입니다.");
                ReadRow("턴당 평균",MeterAverage);
                ReadRow("최대 피해",meterMax.ToString("#,0"));
                ReadRow("마지막 피해",meterLast.ToString("#,0"));
                ReadRow("피해 기록 횟수",meterHits.ToString(),null,"한 프레임에 들어온 여러 타격은 한 번으로 셉니다.");
            } else Hint("허수아비를 세우거나 지도에서 인물을 고른 뒤 측정을 시작하세요. 측정하는 동안 대상은 죽지 않습니다.");
            var picked=TargetCard as Chara;
            ButtonFlow(cheatWidth,(IcAdd,"허수아비 소환","선택한 칸 근처에 움직이지 않는 적대 푸티를 세웁니다. 동료도 함께 공격합니다.",()=>Do("cheat.dummy.spawn","putty","1"),1,local),
                (IcTarget,"선택 인물 측정","지도에서 고른 인물이 받는 피해를 잽니다.",()=>Do("cheat.meter.start","target"),0,picked!=null&&!picked.IsPC));
            ButtonFlow(cheatWidth,(IcRefresh,"초기화","합계와 턴을 0부터 다시 셉니다.",()=>Do("cheat.meter.reset"),0,meterTarget!=null),
                (IcStop,"측정 끝","결과를 콘솔에 남기고 측정을 멈춥니다.",()=>{if(Do("cheat.meter.stop"))ShowPanel("console");},0,meterTarget!=null));
        }
    }
}
