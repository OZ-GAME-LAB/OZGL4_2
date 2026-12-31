using System;
using System.IO;
using UnityEngine;
namespace OZGL4.Monsters.Knights.Visual {
public sealed partial class NativeActor {
 // A sample contains local rotations, fixed-length segment directions, contact
 // targets and dissolve/travel. No vertex, bind, scale or object-visibility data.
 sealed class PriorTake {
  public readonly int first,count,width;
  public readonly float[] values;
  public PriorTake(TextAsset file,int id,Transform[] joints){
   using var stream=new BinaryReader(new MemoryStream(file.bytes,false));
   if(stream.ReadInt32()!=0x544b3131||stream.ReadInt32()!=joints.Length)
    throw new InvalidDataException("Unexpected motion bank");
   int n=stream.ReadInt32();
   for(int i=0;i<joints.Length;i++){
    string bone=stream.ReadString();int parent=stream.ReadInt32();
    if(bone!=joints[i].name||(parent>=0&&joints[i].parent!=joints[parent]))
     throw new InvalidDataException("Take binding mismatch "+bone);
   }
   width=6+joints.Length*4+offsets.Length*3+12;
   for(int j=0;j<n;j++){
    int key=stream.ReadInt32(),start=stream.ReadInt32(),length=stream.ReadInt32();
    if(key!=id){stream.BaseStream.Seek(width*length*4,SeekOrigin.Current);continue;}
    first=start;count=length;
    values=new float[count*width];
    var bytes=stream.ReadBytes(4*values.Length);
    Buffer.BlockCopy(bytes,0,values,0,values.Length*4);return;
   }
   throw new InvalidDataException("Missing motion "+id);
  }
 }
 static readonly int[] offsets={1,5,20,21,45,47};
 PriorTake old;
 static float SoftEdge(float t,float lo,float hi){
  var x=Mathf.Clamp01((t-lo)/(hi-lo));
  return x*x*x*(10+x*(6*x-15));
 }
 public Vector3 CastingPalm {
  get{
   Vector3 knuckles=(rig[24].position+rig[27].position+rig[30].position+rig[33].position)*.25f;
   return Vector3.Lerp(rig[23].position,knuckles,.78f);
  }
 }
 public Vector3 SpellPoint {
  get{
   float forward=Window(frame,309,329,341,366);
   var normal=-rig[23].up;
   var away=Vector3.up*(id==3?.61f:.66f)+normal*.49f;
   if(id==2)away+=Face.forward*(.13f+.35f*forward);
   return CastingPalm+away.normalized*(id==2?.156f:.14f)*actorScale;
  }
 }
 // Share forearm pronation between elbow and wrist, preserving the palm transform.
 void RollForearm(int k,float ratio,float limit){
  var hand=rig[k==0?23:50];var fore=hand.parent;var turn=hand.rotation;
  var delta=(turn*Quaternion.Inverse(palmFrame[k]))*Quaternion.Inverse(fore.rotation);
  var axis=(hand.position-fore.position).normalized;
  var twist=2*Mathf.Atan2(Vector3.Dot(axis,new Vector3(delta.x,delta.y,delta.z)),delta.w)*Mathf.Rad2Deg;
  var amount=Mathf.Clamp(Mathf.DeltaAngle(0,twist)*ratio,-limit,limit);
  // The commander crosses 180 degrees while the right hand is raised.
  // Follow the continuous winding branch instead of flipping the elbow by 78 degrees.
  if(id==6&&k==1)amount=limit*Mathf.SmoothStep(0,1,Mathf.Clamp01(ratio*2f));
  fore.rotation=Quaternion.AngleAxis(amount,axis)*fore.rotation;
  hand.rotation=turn;
 }
 static float ReachSoft(float value,float width){
  if(value<=-width)return 0;
  if(value>=width)return value;
  return (value+width)*(value+width)/(4f*width);
 }
 // Ease the scapula forward by rotating the clavicle when the old hand sample
 // exceeds the current 2-bone reach. Never lengthen the rig or change grips.
 void FollowShoulder(int a,int k,Vector3 goal,float weight){
  var joint=rig[a];var collar=joint.parent;
  float reach=Vector3.Distance(joint.position,rig[a+1].position)+Vector3.Distance(rig[a+1].position,rig[k].position);
  var arm=goal-joint.position;
  var chest=joint.position-collar.position;
  float extend=ReachSoft(arm.magnitude-reach+.004f,.017f)*weight;
  if(extend<.00001f)return;
  var v=Vector3.ProjectOnPlane(arm.normalized,chest);
  var push=v*Mathf.Min(extend/Mathf.Max(v.sqrMagnitude,.06f),.034f);
  var keep=joint.rotation;
  collar.rotation=Quaternion.FromToRotation(chest,chest+push)*collar.rotation;
  joint.rotation=keep;
  // In a straight follow-through the humerus can become nearly collinear
  // with the clavicle. Glide the shoulder on the chest arc, never stretch a bone.
  if(id!=7)return;
  var excess=goal-joint.position;
  float amount=ReachSoft(excess.magnitude-reach+.0036f,.012f)*weight;
  var rad=collar.position-collar.parent.position;
  var onChest=Vector3.ProjectOnPlane(excess.normalized,rad);
  var slide=onChest*Mathf.Min(.032f,amount/Mathf.Max(.05f,onChest.sqrMagnitude));
  collar.position=collar.parent.position+(rad+slide).normalized*rad.magnitude;
 }
 void CarrySword(float f,float mix,Vector3 target){

  var lift=Window(f,245,282,295,325);var push=Window(f,292,324,342,383);
  var side=Face.right;
  var shoulder=rig[47].position;
  Vector3 local=Quaternion.Inverse(room.heading)*(target-baseHere);
  target=local;
  // A low counterweight. Open a lane between the edge and the hip when the torso turns.
  float close=.489f+.102f*lift-.014f*push;
  target.x=close+ReachSoft(local.x*.84f+.105f-close,.08f);
  target.y-=.033f*lift+.006f*push;
  target.z+=.025f*lift+.054f*push;
  target=baseHere+room.heading*target;
  float w=Window(f,237,262,372,406)*mix;
  Vector3 aim=room.heading*new Vector3(.56f+.13f*push,-(id==3?.425f:.255f)-.095f*lift-.059f*push,.81f-.20f*push).normalized;
  var start=rig[50].rotation;
  var orient=Quaternion.FromToRotation(fit.Sword.up,aim)*start;
  var elbow=rig[48].position;var wrist=rig[50].position;
  var reach=Vector3.Distance(shoulder,elbow)+Vector3.Distance(elbow,wrist);
  target=Vector3.Lerp(wrist,target,w);
  var dir=target-shoulder;
  target-=dir.normalized*ReachSoft(dir.magnitude-reach+.032f,.063f)*w;
  KnightFit.Bend(rig[47],rig[48],rig[50],target,side*.19f*w);
  rig[50].rotation=Quaternion.Slerp(start,orient,w);
  RollForearm(1,.55f*w,48);
 }
 // Keep the sword take and chest unchanged. Lead the counterweight with the
 // elbow, trail the relaxed hand and bring the hand above the returning edge.
 void CounterArm(float f){
  float w=Window(f,85,102,149,164);
  if(w<=0)return;
  var shoulder=rig[21];var elbow=rig[22];var wrist=rig[23];
  Vector3 restElbow=elbow.position,restHand=wrist.position;
  Quaternion pose=wrist.localRotation;
  float sweep=Window(f,96,116,127,149);
  float brace=Window(f,108,124,134,148);
  float follow=Window(f,129,144,147,166);
  Vector3 track=new Vector3(
    Map(f,84,.052f,98,.081f,105,-.04f,115,-.198f,124,-.18f,131,-.158f,140,-.048f,147,.058f,161,.043f),
    Map(f,84,-.33f,98,-.20f,112,-.345f,116,-.31f,125,-.14f,132,-.128f,139,-.205f,151,-.273f,163,-.224f),
    Map(f,84,.31f,98,.373f,109,.155f,117,-.013f,123,.085f,130,.205f,137,.278f,145,.294f,161,.326f));
  Vector3 target=Vector3.Lerp(restHand,shoulder.position+room.heading*track*actorScale,w);
  // A line from the shoulder behind the elbow avoids lifting the upper arm
  // into a wing when the torso reverses direction.
  var axis=(target-shoulder.position).normalized;
  var reference=Vector3.ProjectOnPlane(restElbow-shoulder.position,restHand-shoulder.position).normalized;
  var pole=room.heading*new Vector3(-.39f-.24f*brace,-.91f+.25f*sweep,-.68f-.38f*sweep);
  Vector3 guide=Vector3.ProjectOnPlane(pole,axis).normalized;
  KnightFit.Bend(shoulder,elbow,wrist,target,(guide-reference)*w);
  var relax=Quaternion.AngleAxis(8f*sweep-6f*follow,Vector3.forward)*palmFrame[0];
  wrist.localRotation=Quaternion.Slerp(pose,relax,w*.9f);
  for(int k=24;k<=38;k++)rig[k].localRotation=Quaternion.Slerp(rig[k].localRotation,angles[k],(.36f+.14f*brace)*w);
 }
 bool Recovered(float f){
  if(original)return false;
  bool quick=id==7;
  if(quick?(f<=14||f>=229):((id!=2&&id!=3)||f<=218||f>=430))return false;
  old??=new PriorTake(data.takes,id,rig);
  float weight=quick?SoftEdge(f,14,54)*SoftEdge(f,229,198):SoftEdge(f,218,254)*SoftEdge(f,430,386);
  var clock=Mathf.Clamp(f-old.first,0,old.count-1);
  int prev=(int)clock,at=prev*old.width,next=Mathf.Min(prev+1,old.count-1)*old.width;
  float fraction=clock-prev;
  float A(int k)=>Mathf.Lerp(old.values[at+k],old.values[next+k],fraction);
  Vector3 V(int k)=>new Vector3(A(k),A(k+1),A(k+2));
  Quaternion Read(int k)=>new Quaternion(old.values[k],old.values[k+1],old.values[k+2],old.values[k+3]);
  Quaternion Q(int k)=>Quaternion.Slerp(Read(at+k),Read(next+k),fraction);
  if(quick){
   attackSample=Mathf.Clamp(f-64,0,140);
   fade=A(0);light=A(2);
  }else{
   skillSample=Mathf.Clamp(f-240,0,159);
   skillForce=id==2?Window(f,268,298,335,362):Window(f,265,299,328,358);
  }
  poseWeight=weight;
  var distance=destination ? Mathf.Max(0,Vector3.ProjectOnPlane(destination.position-baseHere,Vector3.up).magnitude-1.35f) : 1.5f;
  var anchor=baseHere+room.heading*Vector3.forward*(sceneTravel&&quick?A(1)*distance:0);
  Vector3 Point(int k)=>anchor+room.heading*V(k)*actorScale;
  Vector3 beforeL=rig[3].position,beforeR=rig[7].position;
  rig[0].SetPositionAndRotation(Vector3.Lerp(rig[0].position,Point(3),weight),
    Quaternion.Slerp(rig[0].rotation,room.heading*Q(6),weight));
  for(int i=1;i<67;i++)rig[i].localRotation=Quaternion.Slerp(rig[i].localRotation,Q(6+i*4),weight);
  int pos=6+4*67;
  foreach(int i in offsets){
   rig[i].localPosition=Vector3.Slerp(rig[i].localPosition,V(pos).normalized*baseline[i].magnitude,weight);
   pos+=3;
  }
  RestoreSpans();
  Vector3 l=Vector3.Lerp(beforeL,Point(pos),weight),r=Vector3.Lerp(beforeR,Point(pos+3),weight);
  if(quick){
   // The old clip's ankle spacing differs from this avatar by 44 mm.
   // Transfer between widths only under the existing teleport dissolve.
   float lockIdle=1-Window(f,74,83,170,179);
   l.x=Mathf.Lerp(l.x,beforeL.x,lockIdle);l.z=Mathf.Lerp(l.z,beforeL.z,lockIdle);
   r.x=Mathf.Lerp(r.x,beforeR.x,lockIdle);r.z=Mathf.Lerp(r.z,beforeR.z,lockIdle);
  }else{
   CastWeight13(f);
   // Give a deep lunge its reach through the knees instead of lifting the rear boot.
   float lower=0;
   for(int i=1;i<=5;i+=4){
    var v=rig[i].position-(i==1?l:r);
    float limit=Vector3.Distance(rig[i].position,rig[i+1].position)+Vector3.Distance(rig[i+1].position,rig[i+2].position)-.0035f;
    float height=Mathf.Sqrt(Mathf.Max(.001f,limit*limit-v.x*v.x-v.z*v.z));
    lower+=ReachSoft(v.y-height-lower,.023f);
   }
   rig[0].position-=Vector3.up*(lower*weight);
  }
  for(int s=0;s<2;s++){
   int i=s==0?3:7;var foot=rig[i];var pose=foot.rotation;
   var goal=s==0?l:r;
   KnightFit.Bend(rig[i-2],rig[i-1],foot,goal,Vector3.zero);
   foot.rotation=pose;
  }
  for(int s=0;s<(quick?2:1);s++){
   int a=s==0?21:47,k=s==0?23:50;
   var wrist=rig[k];var turn=wrist.rotation;
   var goal=Vector3.Lerp(wrist.position,Point(pos+6+3*s),weight);
   FollowShoulder(a,k,goal,weight);
   KnightFit.Bend(rig[a],rig[a+1],wrist,goal,Vector3.zero);
   wrist.rotation=turn;
  }
  if(quick)CounterArm(f);
  if(!quick){
   RollForearm(0,weight*.64f,74f);
   CarrySword(f,weight,Point(pos+9));
  }
  // 복원 트랙은 일반 포즈 처리 전에 반환하므로 같은 피격 보정을 여기서도 거친다.
  if(reacting)SampleHit();
  fit.Pose(P,Face,1);HoldBlade();
  return true;
 }
}
}
