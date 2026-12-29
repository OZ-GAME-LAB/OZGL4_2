using UnityEngine;
using OZGL4.Monsters;
namespace OZGL4.Monsters.Knights.Visual {
public sealed partial class NativeActor {
 // Clip offsets can drift on the knees and wrists. Keep the imported segment lengths
 // and retain the sampled directions and rotations. Socket travel stays independent.
 static readonly int[] limb={1,2,3,4,5,6,7,8,20,21,22,23,45,47,48,50};
 readonly Vector3[] baseline=new Vector3[67];
 Vector3 readyFoot,landingFoot;
 void MeasureStance(){
  foreach(var i in limb)baseline[i]=rig[i].localPosition;
  if(id!=6||original)return;
  Vector3 PositionAt(float t){
   veil.Evaluate(t,rig,Face,veilScale,1);RestoreSpans();
   return Quaternion.Inverse(room.heading)*(rig[7].position-rig[3].position);
  }
  readyFoot=PositionAt(42);landingFoot=PositionAt(62);
 }
 void RestoreSpans(){
  foreach(var i in limb){
   var local=rig[i].localPosition;
   if(Mathf.Abs(local.sqrMagnitude-baseline[i].sqrMagnitude)>.00000008f)
    rig[i].localPosition=local.sqrMagnitude>1e-9f?local.normalized*baseline[i].magnitude:baseline[i];
  }
 }
 public float SpanError(){
  float m=0;
  foreach(var i in limb)m=Mathf.Max(m,Mathf.Abs(rig[i].localPosition.magnitude-baseline[i].magnitude));
  return m;
 }
 void SupportStep(float f){
  float active=Window(f,100,108,158,162);
  if(active<=0)return;
  float step=Window(f,112,122,143,154);
  var ankle=rig[7];var desired=rig[3].position+room.heading*Vector3.Lerp(readyFoot,landingFoot,step);
  desired.y=ankle.position.y;
  MonsterFooting.Bend(ankle,Vector3.Lerp(ankle.position,desired,active),ankle.rotation);
 }
 Vector3[] poles=new Vector3[2],targets=new Vector3[2];
 Quaternion[] footR=new Quaternion[2];
 Vector3 pelvisBase;
 float restHeight;
 public float plantError,penetration;
 void ReferenceFeet(){
  pelvisBase=Face.InverseTransformPoint(rig[0].position);
  var body=skins["Knight"];body.BakeMesh(sample,false);sample.GetVertices(vertices);
  var down=Quaternion.Inverse(body.transform.rotation)*Vector3.up;
  float low=100;foreach(var point in vertices)low=Mathf.Min(low,Vector3.Dot(point,down));
  restHeight=body.transform.position.y+low-Face.position.y;
  for(int i=0;i<2;i++){
   var foot=rig[3+4*i];var knee=foot.parent;var hip=knee.parent;
   var side=Vector3.ProjectOnPlane(knee.position-hip.position,foot.position-hip.position);
   if(side.sqrMagnitude<1e-5f)side=Face.forward;
   poles[i]=Quaternion.Inverse(Face.rotation)*side.normalized;
  }
 }
 static float Step(float f,float a,float b){float x=Ease(f,a,b);return 4*x*(1-x);}
 void Plant(float f,float skill){
  // A planted stance is measured once per actor. Carry the root weight in hips and knees,
  // never by changing scale or moving the skinned boots separately.
  plantError=0;penetration=0;
  if(test>0||f<217||f>434)return;
  var centre=Face.InverseTransformPoint(rig[0].position);
  float force=Window(f,217,231,419,434);
  var to=centre-pelvisBase;
  float travel=0,lift=0;
  if(id==1||id==4){
   travel=.119f*Window(f,250,278,357,382);
   lift=.052f*(Step(f,249,279)+Step(f,356,383));
  }else if(id==7){
   travel=.163f*Window(f,270,304,357,391);
   lift=.053f*(Step(f,269,305)+Step(f,356,392));
   to.x*=.51f;to.z=Mathf.Clamp(to.z,-.055f,.123f);
  }
  if(id==5){
   var prep=Window(f,250,301,320,341);
   var brace=Window(f,325,341,351,379);
   to.x=.049f*prep-.048f*brace;
   to.y=Map(f,230,0,278,-.048f,317,-.021f,330,-.042f,342,-.104f,351,-.134f,360,-.108f,369,-.114f,395,-.038f,418,0);
   to.z=Map(f,230,0,296,-.054f,319,-.079f,328,-.068f,338,.041f,347,.139f,352,.151f,369,.098f,404,0);
   travel=.151f*Window(f,322,336,377,401);
   lift=.041f*Step(f,319,339)+.033f*Step(f,373,405);
  }
  if(id==4){
   float stomp=Step(f,268,280)+Step(f,288,300);
   to.y-=.032f*stomp;to.z+=.021f*stomp;
  }
  var desired=Face.TransformPoint(pelvisBase+to);
  rig[0].position=Vector3.Lerp(rig[0].position,desired,force);
  for(int i=0;i<2;i++){
   var v=idlePoints[i]+(i==0?new Vector3(0,lift,travel)*actorScale/Face.lossyScale.x:Vector3.zero);
   targets[i]=Face.TransformPoint(v);
   footR[i]=Face.rotation*idleRot[i];
  }
  // Lower to a physically reachable stance. Both soles keep their reference orientation.
  for(int i=0;i<2;i++){
   var foot=rig[3+4*i];var knee=foot.parent;var hip=knee.parent;
   Vector3 vector=hip.position-targets[i];
   float limit=Vector3.Distance(hip.position,knee.position)+Vector3.Distance(knee.position,foot.position)-.0026f*actorScale;
   float reach=Mathf.Sqrt(Mathf.Max(.002f,limit*limit-vector.x*vector.x-vector.z*vector.z));
   rig[0].position-=Vector3.up*Mathf.Max(0,vector.y-reach)*force;
  }
  for(int i=0;i<2;i++){
   var foot=rig[3+4*i];var axis=Face.rotation*poles[i];
   var target=Vector3.Lerp(foot.position,targets[i],force);
   var turn=Quaternion.Slerp(foot.rotation,footR[i],force);
   MonsterFooting.Bend(foot,target,turn,axis);
   // Preserve toe roll in the attack. The idle toe rotation is restored for the flat stance.
   var toe=rig[4+4*i];
   toe.localRotation=Quaternion.Slerp(toe.localRotation,idleToe[i],force);
   plantError=Mathf.Max(plantError,Vector3.Distance(foot.position,target));
  }
 }
 readonly Quaternion[] idleToe=new Quaternion[2];
}
}
