using UnityEngine;
namespace OZGL4.Monsters.Knights.Visual {
public sealed partial class NativeActor {
 static readonly Vector3 barL=new(0,0,-.0964f);
 static readonly Vector3 barR=new(0,.353f,0);
 static readonly Vector3 grip2=new(0,.191f,0);
 readonly Quaternion[] palmFrame=new Quaternion[2];
 public float windL,windR,effL,effR;
 Quaternion rotL,rotR;
 Vector3 origL,origR,wrL,wrR;
 public float primaryGap,secondaryGap,rollR,rollL;
 public Vector3 Hilt=>fit.Sword.TransformPoint(barR);
 public Vector3 Hilt2=>fit.Sword.TransformPoint(grip2);
 public Vector3 LeftFist=>fit.Wrist.TransformPoint(wrL);
 public Vector3 RightFist=>fit.SwordHand.TransformPoint(wrR);
 Quaternion[] bases=new Quaternion[2],foreBases=new Quaternion[2];
 void Calibrate(){
  for(int i=0;i<2;i++){
   Transform a=rig[i==0?21:47],b=rig[i==0?22:48],c=rig[i==0?23:50];
   Vector3 ab=b.position-a.position,bc=c.position-b.position;
   Vector3 n=Vector3.Cross(ab,bc).normalized;
   palmFrame[i]=c.localRotation;
   bases[i]=Quaternion.Inverse(Quaternion.LookRotation(n,ab))*a.rotation;
   foreBases[i]=Quaternion.Inverse(Quaternion.LookRotation(n,bc))*b.rotation;
  }
  origL=fit.Shield.localPosition;rotL=fit.Shield.localRotation;
  origR=fit.Sword.localPosition;rotR=fit.Sword.localRotation;
  wrL=origL+rotL*barL;wrR=origR+rotR*barR;
 }
 void HoldBlade(){
  // The clip rolls the sword helper about its pommel. Keep the same angular inflection,
  // rotating around the actual centre of the grip while the character is holding it.
  if(swordPhase<.999f&&test!=2){
   if(Quaternion.Angle(fit.Sword.localRotation,rotR)<40)
    fit.Sword.localPosition=wrR-fit.Sword.localRotation*barR;
  }
  primaryGap=(Hilt-RightFist).magnitude;secondaryGap=0;
 }
 public static Vector3 Hermite(Vector3 a,Vector3 b,Vector3 c,Vector3 d,float t){
  return b+.5f*t*((c-a)+t*(2*a-5*b+4*c-d+t*(3*(b-c)+d-a)));
 }
 static Vector3 Through(Vector3[] path,float f){
  var i=Mathf.Clamp((int)f,0,path.Length-2);
  return Hermite(path[Mathf.Max(i-1,0)],path[i],path[i+1],path[Mathf.Min(i+2,path.Length-1)],Mathf.Clamp01(f-i));
 }
 // All targets in shoulder-centred avatar units. Both hands wrap one unchanged hilt.
 static Quaternion Wrap(Vector3 localAxis,Vector3 fromWrist,Vector3 shaft,Vector3 wristSide){
  return Quaternion.LookRotation(Vector3.ProjectOnPlane(wristSide,shaft).normalized,shaft)*
   Quaternion.Inverse(Quaternion.LookRotation(Vector3.ProjectOnPlane(fromWrist,localAxis).normalized,localAxis));
 }
 void TwoHands(float f){
  bool power=f>=217;
  // Map both strikes to the contact clock. The loaded beat of the cleave
  // has a longer approach, while its cutting arc takes only a few more frames.
  float t=power?Map(f,220,-51,242,-43,275,-33,307,-20,325,-12,333,-8,340,-5,346,0,353,6,363,13,389,30,414,46,447,62):f-126;
  float enter=Window(t,-44,-14,19,46);
  float weight=Window(t,-54,-22,18,46);
  float fall=Map(t,-54,0,-32,.16f,-14,.06f,-8,0,-4,.43f,1,.94f,5,1,10,.91f,21,.59f,32,.23f,46,0);
  float lift=Window(t,-43,-12,-6,2);
  float pause=Step(t,-19,-6);
  Vector3 up=Face.up;
  // Chest and hips drive the shoulder line before the blade leaves the top.
  var mid=(rig[21].position+rig[47].position)*.5f;
  var across=Vector3.ProjectOnPlane(rig[47].position-rig[21].position,up);
  var heading=Vector3.SignedAngle(Face.right,across,up);
  float yaw=Map(t,-50,3,-31,24,-11,17,-6,12,2,-13,7,-20,13,-16,27,9,44,3);
  var spine=rig[19];
  spine.rotation=Quaternion.AngleAxis(Mathf.Lerp(-heading*.69f,yaw-heading,weight),up)*spine.rotation;
  mid=(rig[21].position+rig[47].position)*.5f;
  Vector3 v=mid-spine.position;
  float lean=Mathf.Atan2(Vector3.Dot(v,Face.forward),Vector3.Dot(v,up))*Mathf.Rad2Deg;
  float desired=(power?30f:26f)*fall-10*lift-3*pause;
  spine.rotation=Quaternion.AngleAxis((desired-lean)*enter,Face.right)*spine.rotation;
  var body=(rig[21].position+rig[47].position)*.5f;
  // One continuous arc with a late tip and a shallow undershoot. The low guard
  // settles past the strike before the wrists bring the blade home.
  float theta=Map(t,-50,44,-37,53,-26,70,-15,98,-11,106,-8,104,-6,92,-4,70,-2,41,-.25f,10,1.45f,-10,5.8f,-22.4f,10,-17,13,-17.2f,24,4,39,33,47,44);
  float side=Map(t,-50,.65f,-36,.87f,-24,.54f,-14,.275f,-7,.251f,-4,.198f,0,-.083f,6,-.211f,11,-.31f,20,-.21f,31,.34f,47,.65f);
  float thetaRad=theta*Mathf.Deg2Rad;
  float swing=Window(t,-45,-21,24,46);
  var carry=new Vector3(.65f,.76f,.48f).normalized;
  var line=new Vector3(side,Mathf.Sin(thetaRad),Mathf.Cos(thetaRad)).normalized;
  var axis=Face.rotation*Vector3.Slerp(carry,line,swing);
  var centre=new Vector3(
   Map(t,-46,.001f,-30,.213f,-19,.176f,-10,.148f,-5,.090f,0,-.022f,6,-.119f,13,-.143f,26,-.055f,38,.033f,48,.001f),
   Map(t,-46,-.316f,-33,-.141f,-23,.11f,-13,.286f,-9,.307f,-6,.263f,-3,.102f,0,-.111f,5,-.297f,10,-.265f,15,-.28f,26,-.37f,43,-.316f),
   Map(t,-46,.412f,-31,.35f,-19,.385f,-11,.397f,-6,.424f,-1,.513f,2,.512f,9,.453f,23,.372f,41,.412f));
  var c=body+Face.rotation*centre*actorScale;
  // Keep both wrist poles outside the cuirass, with the thumbs facing the guard.
  Vector3 r=Face.right,l=-r;
  var palmR=-Face.forward*.55f+r-Face.up*.26f;
  var palmL=-Face.forward*.55f+l-Face.up*.25f;
  Quaternion qR=Wrap(Vector3.up,-(Quaternion.Inverse(rotR)*wrR),axis,palmR);
  Quaternion qL=Wrap(Vector3.down,-(Quaternion.Inverse(rotL)*wrL),axis,palmL);
  // Roll in the forearms, not at the pommel. Keep the line of both grips on the shaft.
  var coupling=13f*lift+16f*Window(t,-9,-2,8,24);
  qR=Quaternion.AngleAxis(coupling,axis)*qR;
  qL=Quaternion.AngleAxis(coupling*.75f,axis)*qL;
  var oldR=rig[50].rotation;var oldL=rig[23].rotation;
  var right=qR*Quaternion.Inverse(rotR);var left=qL*Quaternion.Inverse(rotL);
  var posR=(barR.y-grip2.y)*.5f*actorScale*axis-right*(wrR*actorScale);
  var posL=(grip2.y-barR.y)*.5f*actorScale*axis-left*(wrL*actorScale);
  void Project(ref Vector3 point,int k,Vector3 offset){
   Vector3 shoulder=rig[k].position;
   var max=Vector3.Distance(shoulder,rig[k+1].position)+Vector3.Distance(rig[k+1].position,rig[k==47?50:23].position)-.006f*actorScale;
   var delta=point+offset-shoulder;
   if(delta.sqrMagnitude>max*max)point+=delta.normalized*max-delta;
  }
  for(int n=0;n<30;n++){Project(ref c,47,posR);Project(ref c,21,posL);}
  var rightElbow=Face.rotation*new Vector3(.81f+.17f*lift,-.96f,-.21f);
  var leftElbow=Face.rotation*new Vector3(-.80f-.11f*lift,-.97f,-.22f);
  Arm(47,48,50,c+posR,rightElbow,right);
  Arm(21,22,23,c+posL,leftElbow,left);
  fit.Sword.SetLocalPositionAndRotation(origR,rotR);fit.Shield.SetLocalPositionAndRotation(origL,rotL);
  // The plane normal belongs to the cut. Align it before release instead
  // of applying a fast roll on impact. Fine tune from the measured trajectory.
  float ease=Window(t,-38,-8,9,38);
  var normal=Vector3.ProjectOnPlane(Face.rotation*new Vector3(-1,.18f,-.02f),axis);
  var restRotation=Quaternion.AngleAxis(-58-coupling,axis)*fit.Sword.rotation;
  var release=Quaternion.LookRotation(normal,axis);
  float correction=EdgeCorrection(f,power);
  // The apparent velocity of the steel is measured in presentation frames.
  // Compensate roll only over the contact path, with a lead and a soft release.
  if(Cutting13)correction+=power?
    Map(frame,327,0,331,-2.8f,332,-3.5f,333,-2.46f,334,.26f,336,.3f,337,.2f,339,-.38f,340,.2f,341,.69f,342,0,343,-.47f,344,-.2f,345,-.46f,346,-.29f,347,1.48f,348,.4f,349,-.8f,350,-1.14f,351,-.29f,353,0):
    Map(frame,112,0,116,-2.6f,117,-3.85f,118,-2.99f,119,.75f,120,.1f,121,-.28f,122,.51f,123,0,124,-.23f,125,-.39f,126,.13f,127,1.3f,128,-.48f,129,-1.08f,130,.53f,131,.38f,133,0);
  fit.Sword.rotation=Quaternion.AngleAxis(correction,axis)*Quaternion.Slerp(restRotation,release,ease);
  fit.Sword.position+=RightFist-Hilt;
  rollR=Quaternion.Angle(oldR,right);rollL=Quaternion.Angle(oldL,left);
  primaryGap=(RightFist-Hilt).magnitude;
  secondaryGap=(LeftFist-Hilt2).magnitude;
 }
 static float EdgeCorrection(float f,bool heavy)=>heavy?
   Map(f,306,0,326,-8,333,-18.43f,334,-11.8f,335,-8.9f,337,-6.9f,339,-4.5f,341,-3.3f,343,-6.8f,344,-5.2f,345,-2,346,1.266f,347,1.1f,348,-2.4f,350,-8.36f,351,-16.81f,354,-19,370,0):
   Map(f,92,0,112,-8,117,-10.6f,118,-9.26f,119,-6.91f,121,-4.86f,123,-5.16f,124,-4.56f,125,-2.41f,126,-.461f,127,-2.36f,128,-5.47f,129,-8.62f,130,-12.23f,131,-24.038f,134,-30,149,0);
 static Quaternion SnapAxis(Vector3 a,Vector3 b){
  a.Normalize();b.Normalize();var d=Vector3.Cross(a,b);
  var t=1f+Vector3.Dot(a,b);
  return t<.000001f?Quaternion.FromToRotation(a,b):new Quaternion(d.x,d.y,d.z,t).normalized;
 }
 void Arm(int a,int b,int c,Vector3 desired,Vector3 bend,Quaternion twist){
  var upper=rig[a];var fore=rig[b];var hand=rig[c];
  var axis=(desired-upper.position).normalized;
  float x=Vector3.Distance(upper.position,fore.position),y=Vector3.Distance(fore.position,hand.position);
  float z=Mathf.Clamp((desired-upper.position).magnitude,Mathf.Abs(x-y)+.0001f,x+y-.0008f);
  float cos=(z*z+x*x-y*y)/(2*z);
  // Parallel transport the arm pole from the forward stance, even through a vertical blade.
  var outDir=Vector3.ProjectOnPlane(Quaternion.FromToRotation(Face.forward,axis)*bend,axis).normalized;
  Vector3 goal=axis*cos+Mathf.Sqrt(Mathf.Max(0,x*x-cos*cos))*outDir;
  var bottom=axis*z-goal;
  var n=Vector3.Cross(goal,bottom).normalized;
  int k=a==21?0:1;
  upper.rotation=Quaternion.LookRotation(n,goal)*bases[k];
  upper.rotation=SnapAxis(fore.position-upper.position,goal)*upper.rotation;
  fore.rotation=Quaternion.LookRotation(n,bottom)*foreBases[k];
  fore.rotation=SnapAxis(hand.position-fore.position,bottom)*fore.rotation;
  var spin=(twist*Quaternion.Inverse(palmFrame[k]))*Quaternion.Inverse(fore.rotation);
  var spoke=(hand.position-fore.position).normalized;
  float angle=2*Mathf.Atan2(Vector3.Dot(spoke,new Vector3(spin.x,spin.y,spin.z)),spin.w)*Mathf.Rad2Deg;
  float amount=Mathf.DeltaAngle(0,angle);
  if(k==0){windL=amount;effL=(hand.position-desired).magnitude;}else{windR=amount;effR=(hand.position-desired).magnitude;}
  float settle=Mathf.Clamp(amount*.615f,-84,84);
  fore.rotation=Quaternion.AngleAxis(settle,spoke)*fore.rotation;
  hand.rotation=twist;
 }
}
}
