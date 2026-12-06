using System;

namespace HamSmartAbilities {
    // The contract with a trainer, made in the game's own conversation: a choice beside "Train me"
    // leads to a step where the player pays platinum coins or orens once. After that the Smart Training
    // window teaches that kind of skill from any map.
    internal static class TrainPact {
        const string TrainStep = "_train", PactStep = "_hamTrainPact";

        // Runs after the game has built the conversation of a character (DramaCustomSequence.Build).
        // Events added here are registered with the rest of the conversation.
        internal static void Extend(DramaCustomSequence talks, Chara c) {
            if (talks == null || talks.events == null || talks.manager == null || !Trainers.RequireContract) return;
            var kind = Trainers.KindOf(c);
            if (kind == null) return;
            // The game leaves the training choice out where it does not allow training: a player-made map,
            // or a guild hall when the character is not a member. The contract follows it.
            DramaEventTalk menu = null;
            int at = -1;
            foreach (var e in talks.events) {
                if (!(e is DramaEventTalk talk)) continue;
                at = talk.choices.FindIndex(choice => choice.idJump == TrainStep);
                if (at >= 0) { menu = talk; break; }
            }
            if (menu == null) return;

            var ask = new DramaChoice(SmartText.T("어디서나 가르침을 받고 싶어"), PactStep);
            ask.SetCondition(() => Trainers.RequireContract && !Trainers.Unlocked(kind));
            menu.choices.Insert(at + 1, ask);
            talks.manager._choices.Add(ask);

            talks.Step(PactStep);
            talks.Method(() => Plugin.Guard("trainer contract", () => {
                talks._TempTalk("tg", SmartText.T("한 번 계약하면 어디에 있든 가르쳐 줄 수 있다. 플래티넘 코인 {0}개나 {1} 오렌을 내면 된다.", Trainers.ContractPlat, Amount(Trainers.ContractMoney)));
                var offer = talks.manager.lastTalk;
                offer.AddChoice(new DramaChoice(SmartText.T("플래티넘 코인 {0}개를 낸다", Trainers.ContractPlat), null) { onJump = () => Pay(talks, c, kind, "plat", Trainers.ContractPlat) });
                offer.AddChoice(new DramaChoice(SmartText.T("{0} 오렌을 낸다", Amount(Trainers.ContractMoney)), null) { onJump = () => Pay(talks, c, kind, "money", Trainers.ContractMoney) });
                offer.AddChoice(new DramaChoice(SmartText.T("그만둔다"), talks.StepDefault));
                talks.EnableCancel(talks.StepDefault);
            }));
            talks.Goto(talks.StepDefault);
        }

        static string Amount(int value) { return value.ToString("#,0"); }

        static void Pay(DramaCustomSequence talks, Chara c, TrainerKind kind, string currency, int amount) {
            try {
                if (EClass.pc.GetCurrency(currency) < amount) {
                    SE.Beep();
                    talks._TempTalk("tg", talks.GetTopic(c, "nomoney"), talks.StepDefault);
                    return;
                }
                SE.Pay();
                EClass.pc.ModCurrency(-amount, currency);
                Trainers.SetUnlocked(kind, true);
                talks._TempTalk("tg", SmartText.T("계약이 성립했다. 이제 어디서나 「똑똑한 훈련」으로 가르침을 받을 수 있다."), talks.StepDefault);
            } catch (Exception e) {
                // A conversation must never stop in the middle: go back to the first step.
                Plugin.Warn("trainer contract failed: " + e);
                talks.sequence.Play(talks.StepDefault);
            }
        }
    }
}
