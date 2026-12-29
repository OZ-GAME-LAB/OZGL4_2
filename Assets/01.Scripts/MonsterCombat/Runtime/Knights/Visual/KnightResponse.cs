using UnityEngine;
namespace OZGL4.Monsters.Knights.Visual {
public sealed partial class NativeActor {
 // The simulation clock and the 60Hz timeline are fixed. Change pose phase only,
 // inside the opaque part of the clip. No backwards samples or repeated keys.
 float StrikeClock(float f){
  if(original||test>0||soulFrame>=0)return f;
  bool heavy=id==5&&f>210;
  bool point=id==7&&f>210;
  if(id==7&&!point)return f; // keep both recovered cuts
  if(f>210&&!heavy&&!point)return f;
  float contact=heavy?346:point?316:126;
  float x=f-contact;
  if(x<=-20||x>=26)return f;
  if(id==5){
   // Keep the loaded crest. Aim speed into the last few frames, then give
   // the descending weight time to pass the hands before the first rebound.
   float v=heavy?
    Map(x,-20,-20,-16,-16,-10,-10.54f,-6,-6.97f,-3,-3.79f,-1,-1.06f,0,0,1,.46f,2,.88f,4,2.45f,7,5.74f,12,11.51f,18,18,26,26):
    Map(x,-20,-20,-15,-15,-8,-8.48f,-5,-5.56f,-2,-2.36f,-1,-1.01f,0,0,1,.6f,2,1.22f,5,4.21f,10,9.65f,17,17,26,26);
   return contact+v;
  }
  if(point)return contact+Map(x,-20,-20,-16,-16,-10,-11.43f,-6,-7.72f,-3,-4.2f,0,0,2,1.09f,6,4.84f,12,11.25f,21,21,26,26);
  if(id==3)return contact+Map(x,-20,-20,-14,-14,-8,-9.55f,-5,-6.67f,-2,-2.99f,0,0,2,1.28f,5,4.25f,10,9.76f,17,17,26,26);
  float load=id==4?2.86f:id==1?1.82f:id==2?1.60f:1.25f;
  float stop=id==4?.39f:id==1?.58f:id==2?.67f:.51f;
  float y=Map(x,-20,-20,-17,-17,-11,-11-load*.63f,-6,-6-load,-3,-3-load*.64f,-1,-1-.31f*load,0,0,
    1,stop,2,2.02f*stop,4,2.02f*stop+1.76f,8,7.05f+stop*.46f,14,13.83f,20,20,26,26);
  return contact+y;
 }

 // Carry force over the stance, keeping the contact sockets fixed. Rotations are
 // relative to the incoming pose. A release follows the compression without a loop.
 static float Pulse13(float f,float a,float b,float c)=>Ease(f,a,b)*(1-Ease(f,b,c));
 void Brace13(float f){
  if(original||test>0||soulFrame>=0)return;
  var chest=rig[19];
  float fall=0,twist=0;
  if(f>105&&f<156&&id!=7){
   float load=Pulse13(f,106,115,125);
   float sink=Pulse13(f,125,131,141);
   float settle=Pulse13(f,132,140,154);
   float scale=id==4?1.25f:id==6?1.13f:id==3?.55f:.92f;
   if(id!=5){
    fall=scale*(-1.55f*load+2.75f*sink-.85f*settle);
    twist=scale*(1.85f*load-2.3f*sink+.85f*settle);
   }
  }
  if(f>=245){
   if(id==1||id==4){
    // The guarding shoulder sinks with each block and comes off the shield.
    float wall=Pulse13(f,292,297,306)-.31f*Pulse13(f,298,307,320);
    if(id==4)wall+=Pulse13(f,272,277,288)-.30f*Pulse13(f,278,286,295);
    fall=-2.55f*wall;twist=2.2f*wall;
    if(id==4)fall+=1.45f*Pulse13(f,330,344,350)-1.77f*Pulse13(f,344,352,369);
   }else if(id==6){
    fall=1.82f*Pulse13(f,277,306,317)-1.55f*Pulse13(f,308,317,339);
    twist=-2.1f*Pulse13(f,289,309,327)+.82f*Pulse13(f,315,328,346);
   }else if(id==7){
    fall=-1.45f*Pulse13(f,272,302,311)+2.95f*Pulse13(f,304,316,325)-1.42f*Pulse13(f,318,328,348);
    twist=-1.85f*Pulse13(f,302,316,328);
   }
  }
  if(fall==0&&twist==0)return;
  chest.rotation=Quaternion.AngleAxis(twist,Face.up)*Quaternion.AngleAxis(fall,Face.right)*chest.rotation;
 }

 // A small counter-compression for the spell launch. Keep the sword visible in
 // the other hand. Palm tracking and the magic origin use the final animated pose.
 void CastWeight13(float f){
  float pulse=id==2?Pulse13(f,314,328,339)-.71f*Pulse13(f,330,339,353):
   Pulse13(f,286,313,324)-.61f*Pulse13(f,314,326,352);
  rig[19].rotation=Quaternion.AngleAxis((id==2?2.55f:-1.84f)*pulse,Face.right)*rig[19].rotation;
 }
 // Retain the authored hook of the command. Slow the short entry into the
 // wrist turn and its reversal at the end, without changing the signal frame.
 void OrderArm13(AnimationClip clip,float f){
  if(id!=6||original)return;
  var w=Window(f,243,250,261,269)+Window(f,366,373,386,397);
  if(w<=0)return;
  float Sample(float k)=>Map(k-240,0,0,20,13,48,28,68,43,82,52,101,61,133,73,160,84);
  for(int i=0;i<7;i++){
   float s=f+(i-3)*1.41f;
   Clip(clip,Sample(s));
   for(int b=0;b<3;b++)orderAngles[i*3+b]=rig[b==0?47:b==1?48:50].localRotation;
  }
  Clip(clip,Sample(f));
  for(int b=0;b<3;b++){
   var joint=rig[b==0?47:b==1?48:50];
   Quaternion Pair(int k)=>Quaternion.Slerp(orderAngles[(3-k)*3+b],orderAngles[(3+k)*3+b],.5f);
   var q=Quaternion.Slerp(Pair(1),Pair(2),.425f);
   joint.localRotation=Quaternion.Slerp(joint.localRotation,Quaternion.Slerp(q,Pair(3),.195f),w*.77f);
  }
 }
 readonly Quaternion[] orderAngles=new Quaternion[21];
}
}
