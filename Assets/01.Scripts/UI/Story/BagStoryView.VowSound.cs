using UnityEngine;
using static UnityEngine.Mathf;

namespace GameLab.UI
{
    public sealed partial class BagStoryView
    {
        // 툭, 툭은 PlayGesture 한 곳에서만 낸다. 장면이 바뀌어도 해당 반응음의 질감은 바꾸지 않는다.
        void VowSounds(float before)
        {
            if(Gain<=.0001f || !accents)return;
            float t=shotTime;
            bool Pass(float at)=>before<at && t>=at;
            void Hit(float at,string id,float gain){if(Pass(at))Foley(id,gain);}
            if(root.reduceMotion){
                switch(shot){
                    case "vowSew":Hit(.03f,"VowDraw",.223f);break;
                    case "vowKnot":Hit(.04f,"Grip",.23f);break;
                    case "vowTear":Hit(.06f,"BreakStitches",.29f);break;
                    case "vowSorry":Hit(.04f,"VowHush",.27f);break;
                }
                return;
            }
            var feed=session.ui.inventory.feeding;
            switch(shot){
                case "vowDuck":
                    Hit(.069f,"Unspool",.19f);
                    Hit(.312f,"HuntRoot",.36f);
                    if(Pass(.099f))Accent(feed.leather,.19f);
                    break;
                case "vowSew":
                    if(Pass(.315f))Accent(feed.leather,.23f);
                    for(int i=0;i<VowSeam.Count-1;i++){
                        float start=VowCut.StitchStart+i*VowCut.StitchStep;
                        // 바늘이 내려가는 때에 작은 마찰음이 나고, 실을 잡아 뺄 때 길게 들린다.
                        float force=i switch{0=>.243f,1=>.211f,2=>.184f,3=>.207f,4=>.174f,_=>.157f};
                        Hit(start+(i%2==0?.126f:.115f),i is 1 or 4?"VowDraw":i==3?"VowTie":"VowPass",force);
                    }
                    break;
                case "vowKnot":
                    Hit(.104f,"VowTie",.26f);
                    Hit(.564f,"Unspool",.24f);
                    if(Pass(1.19f))Accent(feed.leather,.153f);
                    Hit(1.977f,"SettleShoulder",.22f);
                    break;
                case "vowStrain":
                    Hit(.283f,"HuntStrain",.377f);
                    if(Pass(.579f))Accent(feed.zipper,.136f);
                    Hit(1.038f,"HuntPull",.387f);
                    break;
                case "vowLook":
                    Hit(.087f,"Sword",.425f);
                    break;
                case "vowHold":
                    Hit(.051f,"VowInch",.392f);
                    Hit(.655f,"HuntStrain",.44f);
                    Hit(1.373f,"HuntStrain",.269f);
                    break;
                case "vowBurst":
                    Hit(.019f,"BreakStitches",.346f);
                    if(Pass(.269f))Accent(feed.zipper,.365f);
                    break;
                case "vowRush":
                    // 0.94초의 관통은 일어나지 않는다.
                    Hit(.142f,"LiningBreath",.19f);
                    Hit(.419f,"HuntClose",.373f);
                    break;
                case "vowTurn":
                    Hit(.062f,"HuntTear",.327f);
                    if(Pass(.389f))Accent(feed.leather,.278f);
                    break;
                case "vowShove":
                    Hit(.244f,"HuntCrack",.54f);
                    Hit(.411f,"HuntDepth",.491f);
                    break;
                case "vowFall":
                    Hit(.443f,"HuntChair",.381f);
                    Hit(.56f,"HuntSet",.579f);
                    break;
                case "vowStar":
                    Hit(.506f,"HuntPulse",.51f);
                    Hit(1.053f,"HuntPulse",.349f);
                    break;
                case "vowDrag":
                    Hit(.106f,"VowStone",.364f);
                    Hit(.63f,"HuntStrain",.19f);
                    Hit(1.31f,"HuntSet",.144f);
                    break;
                case "vowSlip":
                    Hit(.112f,"VowInch",.322f);
                    Hit(1.17f,"VowStone",.286f);
                    Hit(1.426f,"HuntPulse",.37f);
                    break;
                case "vowNear":Hit(.141f,"HuntPulse",.473f);break;
                case "vowCatch":
                    Hit(.238f,"VowInch",.27f);
                    Hit(.924f,"HuntStrain",.345f);
                    Hit(1.83f,"HuntPulse",.274f);
                    break;
                case "vowTear":
                    Hit(.178f,"Unspool",.375f);
                    Hit(.554f,"BreakStitches",.46f);
                    Hit(.707f,"HuntDepth",.318f);
                    break;
                case "vowFirst":
                    Hit(.055f,"VowStone",.238f);
                    break;
                case "vowMany":Hit(.64f,"Footfalls",.335f);break;
                case "vowHome":
                    // 발소리가 끊긴 뒤 두 끈이 차례로 돌을 짚는다. 소매에 닿으며 마찰이 잦아든다.
                    Hit(.575f,"VowStone",.231f);
                    Hit(1.936f,"VowInch",.243f);
                    Hit(2.368f,"VowStone",.121f);
                    Hit(3.405f,"VowInch",.184f);
                    break;
                case "vowNest":
                    Hit(.216f,"VowInch",.153f);
                    Hit(1.564f,"VowPass",.119f);
                    Hit(1.73f,"Lined0",.07f);
                    break;
                case "vowSorry":
                    // .198초에 숨의 첫 마디가 입의 떨림과 겹친다. 다음 정적까지 꼬리를 남긴다.
                    Hit(1.219f,"VowHush",.311f);
                    break;
                case "vowFound":
                    Hit(.665f,"VowStone",.172f);
                    Hit(.982f,"HuntSet",.122f);
                    break;
            }
        }
    }
}