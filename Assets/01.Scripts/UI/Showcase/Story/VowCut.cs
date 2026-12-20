using static UnityEngine.Mathf;

namespace GameLab.UI
{
    internal static class VowCut
    {
        internal const float StitchStart=.68f;
        internal const float StitchStep=.66f;
        internal const float StitchWait=StitchStart+StitchStep*(VowSeam.Count-1)+.21f;

        internal static bool Is(string s)=>s?.StartsWith("vow",System.StringComparison.Ordinal)==true;
        internal static bool Pair(string s)=>s is "vowThorn" or "vowPair" or "vowWarn";
        internal static bool Bakery(string s)=>s is "loafAlone" or "twoEndsLeft";
        internal static bool Soft(string s)=>Is(s) || s is "bandage" or "loafAlone" or "twoEndsLeft" or "wrongStitch";
        internal static bool AtSleeve(string s)=>s is "vowStill" or "vowStar" or "vowDrag" or "vowSlip" or "vowNear"
            or "vowCatch" or "vowTear" or "vowHome" or "vowNest" or "vowSorry" or "vowRest" or "vowFound";

        internal static bool Actor(string s)=>s is "loafAlone" or "vowPair" or "vowKnot" or "vowRush";

        internal static string Plate(string s)=>s switch{
            "vowThorn" or "vowDuck"=>"predRoots",
            "vowPair" or "vowSew" or "vowKnot"=>"arch",
            "vowStrain" or "vowWarn" or "vowLook" or "vowHold" or "vowBurst" or "vowRush" or
            "vowTurn" or "vowShove" or "vowFall" or "vowDark"=>"lastLight",
            "vowCatch" or "vowTear"=>"openedWay",
            _ when AtSleeve(s)=>"vowPath",
            "vowOpen"=>"openedWay",
            "vowFirst"=>"passage",
            "vowMany"=>"vowAfter",
            "vowCarry"=>"vowDescent",
            "bandage"=>"vowBed",
            "vowMend"=>"vowRepaired",
            "vowBread"=>"vowCrumbs",
            "vowSpring" or "vowThumb" or "vowCrooked" or "vowNo" or "vowKeep"=>"wrongStitch",
            "loafAlone"=>"vowCounter",
            "twoEndsLeft"=>"vowCrumbs",
            _=>null
        };

        // 설명 없는 컷은 다음 동작까지 이어서 보여 준다. 나머지는 읽을 시간을 독자가 정한다.
        internal static float Hold(string s,bool reduced)
        {
            if(reduced)return s switch{
                "vowBurst" or "vowRush" or "vowNear" or "vowTear"=>.54f,
                "vowDark"=>.56f,"vowRest"=>1.65f,"vowHome" or "vowNest" or "vowStill"=>.89f,
                _ when Pair(s)=>.81f,_=>0
            };
            return s switch{
                "vowThorn"=>.78f,"vowDuck"=>.93f,"vowPair"=>1.03f,
                "vowKnot"=>3.26f,
                "vowStrain"=>2.18f,"vowWarn"=>.88f,"vowLook"=>1.26f,"vowHold"=>1.91f,
                "vowBurst"=>.91f,"vowRush"=>.874f,"vowTurn"=>1.24f,"vowShove"=>.93f,
                "vowFall"=>1.76f,"vowDark"=>.83f,"vowStill"=>2.26f,
                "vowStar"=>1.53f,"vowDrag"=>1.96f,"vowSlip"=>2.16f,"vowNear"=>.93f,
                "vowCatch"=>2.12f,"vowTear"=>1.91f,"vowOpen"=>1.59f,
                "vowFirst"=>1.95f,"vowMany"=>2.38f,
                "vowHome"=>4.84f,"vowNest"=>2.94f,"vowSorry"=>3.28f,"vowRest"=>4.37f,
                "vowFound"=>1.97f,"vowCarry"=>2.34f,_=>0
            };
        }

        internal static float Music(string s,float t,float previous)=>s switch{
            "vowThorn" or "vowPair"=>.14f,"vowSew"=>.26f,"vowKnot"=>.21f,
            "vowStrain"=>.24f,"vowWarn"=>0,"vowLook"=>.08f,"vowHold"=>.063f,
            "vowBurst" or "vowRush" or "vowTurn" or "vowShove" or "vowFall" or "vowDark" or
            "vowStill" or "vowStar" or "vowNear" or "vowCatch" or "vowTear"=>0,
            "vowDrag"=>.086f*SmoothStep(0,1,t/1.33f),
            "vowSlip"=>.086f*(1-SmoothStep(0,1,t/2.16f)),
            "vowOpen"=>.211f*SmoothStep(0,1,t/1.58f),
            "vowFirst"=>.211f+.181f*SmoothStep(0,1,t/1.84f),
            "vowMany"=>.392f*(1-SmoothStep(0,1,t/2.36f)),
            "vowHome"=>.24f*SmoothStep(0,1,t/2.56f),
            "vowNest"=>.232f*(1-SmoothStep(0,1,t/3)),
            "vowSorry" or "vowRest" or "vowFound" or "vowMend" or "vowBread" or
            "vowSpring" or "vowThumb" or "vowCrooked" or "vowNo" or "vowKeep"=>0,
            "vowCarry"=>.246f*SmoothStep(0,1,t/1.14f)*(1-SmoothStep(0,1,(t-1.14f)/1.19f)),
            _=>previous
        };
    }
}
