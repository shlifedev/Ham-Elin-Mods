using HamShared;
using UnityEngine;

namespace HamSmartTraining {
    // The ability the player uses to open the Smart Training window.
    public class ActSmartTrain : Ability {
        public override bool Perform() {
            // A failure while the window is built must not reach the game's ability code.
            Plugin.Guard("smart training", SmartTrain.Open);
            return false;
        }
    }

    // The ability as shared/HamAbility needs it: a copy of the game's Quick Craft row, so it has no
    // cost and is used on local maps.
    internal static class TrainAbility {
        internal const int ElementId = 961202;
        internal const string Alias = "ActSmartTrain";
        // The key in Card.mapStr under which a hot bar slot keeps the alias while the game writes a
        // save (HamAbilitySlots). Stored in saves; never change it.
        internal const int OwnAliasKey = 961203;

        internal static readonly HamAbilityDef Def = new HamAbilityDef {
            ElementId = ElementId, Alias = Alias, OwnAliasKey = OwnAliasKey, SortOffset = 2,
            Create = () => new ActSmartTrain(),
            Names = row => {
                row.name_JP = TrainText.In("JP", "똑똑한 훈련");
                row.detail_JP = TrainText.In("JP", "계약한 트레이너에게 어디서나 기술을 배우고 훈련받는다.");
                row.name = TrainText.T("똑똑한 훈련");
                row.detail = TrainText.T("계약한 트레이너에게 어디서나 기술을 배우고 훈련받는다.");
            },
            Icon = quickCraft => TrainIcon.Build(Alias),
        };
    }

    // The picture of the ability, put together from the game's own art at startup: one of its blank
    // ability stones in another color, with the book of the Learning attribute on it.
    internal static class TrainIcon {
        const string ElementSheet = "Media/Graphics/Icon/Element/icon_elements";
        internal const string StoneName = HamAbility.BlankStone, BookName = "ele_LER_m";
        internal const float Hue = .38f;

        // Null when the game no longer has the art.
        internal static Sprite Build(string name, float hue = Hue) {
            return HamAbility.StoneIcon(name, SpriteSheet.Get(ElementSheet, BookName), hue, saturationGain: 1.1f, saturationLift: .2f, valueGain: 1.7f, rim: .42f, fit: false);
        }
    }
}
