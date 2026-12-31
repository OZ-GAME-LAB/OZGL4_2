using UnityEngine;
using OZGL4.Monsters;
namespace OZGL4.Monsters.Knights.Visual {
public sealed partial class NativeActor {
 // A compact, zero-delay rotation filter only on the attacker's torso and arm
 // channels. The tape, contact clock, planted legs and dissolve are never filtered.
 void CarryMomentum(KnightVeilMotion path,float t){
  float gate=Window(t,28,36,91,103);
  if(gate<=0||original||id==5||id==7)return;
  for(int k=19;k<67;k++){
   if((k>=24&&k<=38)||(k>=51&&k<=65))continue;
   var joint=rig[k];
   Quaternion At(float v){
    int a=Mathf.FloorToInt(v)*rig.Length+k;
    return Quaternion.Slerp(path.rotations[a],path.rotations[a+rig.Length],v-Mathf.Floor(v));
   }
   Quaternion Pair(float radius)=>Quaternion.Slerp(At(t-radius),At(t+radius),.5f);
   var q=Quaternion.Slerp(Pair(1),Pair(2),.29f);
   q=Quaternion.Slerp(q,Pair(3),.063f);
   float amount=id==4?.816f:id==3?.639f:id==6?.656f:.737f;
   float release=Window(t,55,60,63,69);
   if(k==19||k==42||k==43)amount*=.81f;
   joint.localRotation=Quaternion.Slerp(joint.localRotation,q,gate*amount*(1-.09f*release));
  }
 }
}
}
