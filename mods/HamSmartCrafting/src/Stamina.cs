namespace HamSmartCrafting {
    // What a batch of crafts does to the player. The game takes stamina once per craft and, while
    // stamina is below zero, deals the whole negative balance as HP damage on every further craft.
    internal struct Forecast {
        internal int CostEach;   // worst-case stamina per craft
        internal int Safe;       // crafts that keep stamina at zero or above
        internal int HurtAt;     // first craft that deals damage (0 = none)
        internal int DeathAt;    // craft that can bring HP to zero (0 = none)
        internal long Damage;    // total HP damage over the batch
        internal bool Risky => HurtAt > 0;
        internal bool Lethal => DeathAt > 0;
    }

    internal static class Stamina {
        const int FeatRandomCost = 1330;

        // The feat that randomizes stamina use can raise one craft to 130% + 1 of its cost.
        internal static int WorstCost(int cost) {
            if (cost <= 0) return 0;
            return EClass.pc.HasElement(FeatRandomCost) ? cost * 130 / 100 + 1 : cost;
        }

        internal static Forecast Simulate(int cost, int count) {
            var result = new Forecast { CostEach = WorstCost(cost) };
            int stamina = EClass.pc.stamina.value;
            long hp = EClass.pc.hp;
            result.Safe = result.CostEach <= 0 ? int.MaxValue : (stamina < 0 ? 0 : stamina / result.CostEach);
            if (result.CostEach <= 0 || (EClass.debug != null && EClass.debug.godMode)) return result;
            for (int i = 1; i <= count; i++) {
                stamina -= result.CostEach;
                if (stamina >= 0) continue;
                if (result.HurtAt == 0) result.HurtAt = i;
                result.Damage += -stamina;
                hp -= -stamina;
                if (hp <= 0) { result.DeathAt = i; break; }
            }
            return result;
        }
    }
}
