using UnityEngine;
using System;
using System.Linq;
using OZGL4.Monsters;

namespace OZGL4.Monsters.Knights.Visual {
public sealed partial class NativeActor {
 public float guardWeight,poseWeight,light,skillForce;
 Vector3[] idlePoints=new Vector3[2];
 Quaternion[] idleRot=new Quaternion[2];
 public float anchorSlip,totalSlip;
 float clipSeconds;
 const float End=447;
 internal Transform destination;
 public int test;
 public static float Ease(float f,float a,float b){float u=Mathf.Clamp01((f-a)/(b-a));return u*u*(3-2*u);}
 public static float Window(float f,float a,float b,float c,float d)=>Ease(f,a,b)*(1-Ease(f,c,d));
 static float Map(float u,params float[] t){
  // Cubic Hermite interpolation with monotone secants. No duplicate holds at the keys.
  float M(int i){
   float Sec(int k)=>(t[k+3]-t[k+1])/(t[k+2]-t[k]);
   if(i<=0)return Sec(0);
   if(i>=t.Length-2)return Sec(t.Length-4);
   float l=Sec(i-2),r=Sec(i);return l*r<=0?0:2*l*r/(l+r);
  }
  if(u<t[0])return t[1];
  for(int i=0;i<t.Length-2;i+=2){
   if(u>t[i+2])continue;
   float h=t[i+2]-t[i],s=(u-t[i])/h,q=1-s;
   return q*q*(1+2*s)*t[i+1]+s*s*(1+2*q)*t[i+3]+s*q*h*(q*M(i)-s*M(i+2));
  }
  return t[t.Length-1];
 }
 void PrepareMotion(){
  var idle=data.Clip("Idle");clipSeconds=idle.length*60;
  Clip(idle,60);Calibrate();ReferenceFeet();MeasureStance();Clip(idle,60);
  for(int i=0;i<2;i++){var ankle=rig[3+4*i];idleToe[i]=rig[4+4*i].localRotation;idlePoints[i]=Face.InverseTransformPoint(ankle.position);idleRot[i]=Quaternion.Inverse(Face.rotation)*ankle.rotation;}
 }
 void Remember(){for(int i=0;i<rig.Length;i++){saveP[i]=rig[i].localPosition;saveQ[i]=rig[i].localRotation;}}
 void Mix(float t){
  if(t>=1)return;
  for(int i=0;i<rig.Length;i++)rig[i].SetLocalPositionAndRotation(Vector3.Lerp(saveP[i],rig[i].localPosition,t),Quaternion.Slerp(saveQ[i],rig[i].localRotation,t));
 }
 void Clip(AnimationClip clip,float frame){clip.SampleAnimation(model,Mathf.Clamp(frame/60,0,clip.length));}
 // 새 기사도 기존 피격 곡선과 장비의 골반, 발, 망토 반동을 사용한다.
 AnimationClip hitClip;
 AnimationCurve hitCurve;
 float hitStart,hitHold,hitBlend,hitRelease;
 Quaternion[] hitFrom;
 bool reacting;

 internal void StartHit(){
  if(!hitClip){
   hitClip=data.Clip("GotHit");
   hitCurve=MonsterHitTiming.For(view,hero.GetComponent<KnightVeil>(),hitClip);
   hitFrom=new Quaternion[rig.Length];
  }
  wardrobe.CaptureStance(reacting);
  for(int i=0;i<rig.Length;i++)hitFrom[i]=rig[i].localRotation;
  hitBlend=reacting ? .095f : .08f;
  hitStart=Time.time;
  hitHold=0;
  hitRelease=hitClip.length;
  reacting=true;
 }
 internal void HoldHit(float seconds){
  if(reacting)hitHold=Mathf.Max(hitHold,seconds);
 }
 internal void ReleaseHit(){
  if(reacting)hitRelease=Mathf.Min(hitRelease,Time.time-hitStart);
 }
 internal void EndHit(){
  if(reacting)wardrobe.Recoil(-1,0);
  reacting=false;
 }
 void SampleHit(){
  float elapsed=Time.time-hitStart;
  float release=Ease(elapsed,hitRelease,hitRelease+.16f);
  if(release>=1){EndHit();return;}
  float clock=PlayerHitStop.PoseTime(elapsed,hitHold,.05f);
  float source=Mathf.Min(hitCurve?.Evaluate(clock)??clock,hitClip.length-.0001f);
  float blend=Ease(clock,0,hitBlend);
  Remember();
  Clip(hitClip,source*60f);
  for(int i=0;i<rig.Length;i++){
   var joint=rig[i];
   var rotation=Quaternion.Slerp(hitFrom[i],joint.localRotation,blend);
   joint.SetLocalPositionAndRotation(saveP[i],Quaternion.Slerp(rotation,saveQ[i],release));
  }
  RestoreSpans();
  wardrobe.Recoil(source/hitClip.length,blend);
 }

 void EvaluatePose(float f){
  fade=swordPhase=skillForce=anchorSlip=totalSlip=poseWeight=light=0;
  attackSample=skillSample=-1;
  float idleFrame=Mathf.Repeat(60+f*(clipSeconds*2/End),clipSeconds);
  Clip(data.Clip("Idle"),idleFrame);
  if(test>0){
   string name=test==1?"GotHit":"Death";
   Clip(data.Clip(name),f);
   guardWeight=test==1?.4f:1-Ease(f,0,18);
   if(!original)fit.Pose(P,Face,guardWeight);
   return;
  }
  float attack=Window(f,54,67,196,212);
  float skill=Window(f,230,252,387,420);
  guardWeight=1;
  if(Recovered(f))return;
  if(attack>0){
   Remember();
   var t=Mathf.Clamp(f-64,0,veil.Last);
   var path=veil;
   if(id==4&&!original)t=Map(t,0,0,24,24,38,39,47,51,52,56,56,59,62,62,66,66,80,80,140,140);
   if(id==6&&!original)t=Map(t,0,0,34,34,48,49,55,56.9f,62,62,68,67,76,76,140,140);
   attackSample=t;
   var state=path.Evaluate(t,rig,Face,veilScale,1);
   CarryMomentum(path,t);
   fade=state.fade;light=state.light;
   // Track the teleport's destination without altering the skill's local displacement.
   var off=state.offset-path.arrival*state.travel;
   Face.position+=Face.rotation*off*veilScale*attack;
   if(sceneTravel){
    // Use the previous comparison stage's short measured step. Preserve original fade samples.
    var step=id==3?new Vector3(.50f,0,-1.245f):id==6?new Vector3(.526f,0,-1.114f):new Vector3(.586f,0,-1.609f);
    float stride=(id==7?.84f:id==2?.88f:id==1||id==4?.946f:1);
    var delta=destination ? Vector3.ProjectOnPlane(destination.position-baseHere,Vector3.up) : Vector3.zero;
    var travel=destination ? delta.normalized*Mathf.Max(0,delta.magnitude-1.45f*stride) : step*stride;
    Face.position+=travel*state.travel*attack;
   }
   Mix(attack);
   guardWeight*=1-Window(t,7,23,108,129);
  }else if(skill>0){
   var s=f-240;
   Remember();
   AnimationClip clip;
   float t;
   if(id==1||id==4){
    clip=data.Clip("Block");t=Map(s,0,0,12,3,24,10,34,18,50,31,75,46,105,64,136,97,159,114);
    guardWeight=1-Window(s,2,31,112,157);
    skillForce=Window(s,25,43,86,119);
   }else if(id==2){
    clip=data.Clip("cast1");t=Map(s,0,0,19,12,43,41,70,70,88,95,100,116,120,133,155,154);
    skillForce=Window(s,28,58,95,122);
   }else if(id==3){
    clip=data.Performance("KnightHeal").clip;t=Map(s,0,0,24,14,50,28,74,47,109,63,133,80,159,94);
    skillForce=Window(s,25,59,88,118);
   }else if(id==5){
    clip=data.Performance("KnightHeavy").clip;t=Map(s,0,0,22,13,44,39,72,65,84,77.6f,94,81.65f,106,93,118,104,141,127,165,155);
    skillForce=Window(s,38,84,105,129);
   }else if(id==6){
    clip=data.Performance("KnightCharge").clip;t=Map(s,0,0,20,13,48,28,68,43,82,52,101,61,133,73,160,84);
    skillForce=Window(s,24,55,87,112);
   }else{
    clip=data.Clip("Attack2");t=Map(s,0,0,22,12,47,27,60,34,76,47,86,57,113,84,132,98,154,120);
    skillForce=Window(s,51,69,81,99);
   }
   skillSample=t;
   if(id==5&&!original){
    // KnightHeavy carries a battlefield run. Pair the original upper-body release
    // with the same rig's stationary charge for an in-place heavy swing.
    Clip(clip,t);
    var chest=rig[19].localRotation;
    var charge=data.Performance("KnightCharge").clip;
    Clip(charge,Map(s,0,0,56,26,92,44,106,63,164,84));
    rig[19].localRotation=Quaternion.Slerp(rig[19].localRotation,chest,.42f);
   }else {Clip(clip,t);OrderArm13(clip,f);}
   Mix(skill);
  }
  poseWeight=Mathf.Max(attack,skill);
  if(!original){
   RestoreSpans();
   if(id==6&&attack>0)SupportStep(f);
   Plant(f,skill);
   Brace13(frame);
   if(reacting)SampleHit();
   fit.Pose(P,Face,guardWeight,Window(attackSample,105,117,124,139));
   if(id==6&&skill>0){
    // Aim the order over the advancing rank. Carry the wrist with the two rigid arm segments.
    float cue=Window(f,254,303,325,363);
    var axis=Vector3.Cross(fit.Sword.up,Face.forward);
    if(axis.sqrMagnitude>.0001f){
     axis.Normalize();
     rig[47].rotation=Quaternion.AngleAxis(cue*16.0f,axis)*rig[47].rotation;
     rig[48].rotation=Quaternion.AngleAxis(cue*16.4f,axis)*rig[48].rotation;
    }
   }
   if(id==6&&f>75&&f<126){
    // Keep the inner quillon below the breastplate on the cross-body windup.
    var reach=Window(f,76,84,112,126);var torsion=Window(f,81,91,108,125)+.32f*Window(f,85,90,92,100);
    var upper=rig[47];var lower=rig[48];var wrist=rig[50];
    var outwards=Vector3.ProjectOnPlane(wrist.position-rig[0].position,Face.up).normalized;
    var goal=wrist.position+(outwards*.127f+Face.up*.103f+Face.forward*.038f)*reach;
    goal+=(Face.forward*.062f+Face.up*.042f)*Window(f,83,88,91,99);
    var handTurn=Quaternion.AngleAxis(38f*torsion,fit.Sword.up)*wrist.rotation;
    var delta=goal-upper.position;
    var length=(upper.position-lower.position).magnitude+(lower.position-wrist.position).magnitude;
    goal-=delta.normalized*ReachSoft(delta.magnitude-length+.009f,.019f)*reach;
    KnightFit.Bend(upper,lower,wrist,goal,Vector3.zero);
    wrist.rotation=handTurn;
    RollForearm(1,.5f*torsion,39);
   }
   // Carry the lower quillon around the knee before folding the wrist back.
   // This follow-through begins after the hit. It never retimes the strike.
   if((id==1||id==2||id==4)&&f>127&&f<156){
    float take=id==4?Window(f,127,135,144,155):Window(f,128,137,142,153);
    var arm=rig[47];var lower=rig[48];var hand=rig[50];
    var desired=hand.position+Face.rotation*new Vector3(.055f*Ease(f,137,145),.073f,.145f)*actorScale*take;
    var oldQ=hand.rotation;
    KnightFit.Bend(arm,lower,hand,desired,Face.right*(.074f*take));
    hand.rotation=oldQ;
   }
   if(id==4&&skill>0){
    // Present the weapon in the open lane just beyond the shield. The gold
    // gathers against the visible guard while the wrist keeps its grip.
    float reach=Window(f,301,337,350,384);
    float tug=Window(f,332,345,349,366);
    if(reach>0){
     var hand=rig[50];var shoulder=rig[47];var fore=rig[48];
     var aim=Face.rotation*new Vector3(.54f,-.29f+.103f*tug,.82f).normalized;
     Quaternion grip=Quaternion.Slerp(hand.rotation,Quaternion.FromToRotation(fit.Sword.up,aim)*hand.rotation,reach*.73f);
     var target=hand.position+Face.rotation*new Vector3(.224f*reach+.097f*Window(f,309,326,332,350),.154f*reach+.021f*tug,.34f*reach-.074f*tug);
     KnightFit.Bend(shoulder,fore,hand,target,Face.right*(.4f*reach));
     hand.rotation=grip;RollForearm(1,.5f*reach,32f);
    }
   }
   HoldBlade();if(id==5)TwoHands(f);
  }
 }

}
}
