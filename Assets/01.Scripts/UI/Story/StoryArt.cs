using System.Collections.Generic;
using UnityEngine;

namespace GameLab.UI
{
    internal static class StoryArt
    {
        internal enum Hero { Female, Male }
        internal const Hero Default = Hero.Female;
        const string Root = "GameLab/Story/";

        // 두 버전이 있는 그림만 분기한다. 공통 그림과 다음 컷의 비동기 로드에도 같은 경로 규칙을 쓴다.
        static readonly HashSet<string> Variants = new()
        {
            "earlyReply", "ledger", "longPinch", "missedGrip", "pinchHand", "predBarkBlade", "predBarkPalm",
            "predBlockedTip", "predBoot", "predClench", "predCover", "predFinger", "predFist", "predFreeTip",
            "predGlove", "predHelp", "predLastHold", "predLeftNib", "predLeftStrike", "predNeck", "predOffer",
            "predOne", "predPen", "predPierced", "predPlain", "predPluck", "predPointing", "predRemnant",
            "predRootGrip", "predShoulderRip", "predShudder", "predThree", "predTornTip", "predTwo", "props",
            "puncture", "replyCels", "steadySword", "sword", "wrist",

            "Backdrops/bothEnds", "Backdrops/firstCrust", "Backdrops/gloveReturn", "Backdrops/holdOpen",
            "Backdrops/mendNight", "Backdrops/passage", "Backdrops/predBrace", "Backdrops/predBraceBlade",
            "Backdrops/predBreakNib", "Backdrops/predCarry", "Backdrops/predCatchWrist",
            "Backdrops/predChain", "Backdrops/predCheck", "Backdrops/predClutch", "Backdrops/predCompass",
            "Backdrops/predCompassDown", "Backdrops/predDrawnEdge", "Backdrops/predEngraving",
            "Backdrops/predFingerFree", "Backdrops/predFold", "Backdrops/predFoldStart",
            "Backdrops/predGripSteel", "Backdrops/predReachSteel", "Backdrops/predRecognition",
            "Backdrops/predTapping", "Backdrops/predTouch", "Backdrops/predUnclosed", "Backdrops/predWard",
            "Backdrops/rollCall", "Backdrops/sorryBack", "Backdrops/split", "Backdrops/threadFinger",
            "Backdrops/tornThumb", "Backdrops/vowAfter", "Backdrops/vowCradle", "Backdrops/vowFlinch",
            "Backdrops/vowPath", "Backdrops/vowPivot", "Backdrops/vowTrace", "Backdrops/vowTrust",
            "Backdrops/watchNeedle", "Backdrops/wrongStitch",
        };

        internal static string Path(string key, Hero hero = Default)
        {
            if (!Variants.Contains(key)) return Root + key;
            return (hero == Hero.Female ? Root + "Female/" : Root + "Male/") + key;
        }

        internal static Texture2D Load(string key) => Resources.Load<Texture2D>(Path(key));
    }
}
