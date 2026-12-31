using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace OZGL4.Monsters.Knights.Visual {
// One serializable recipe format covers existing knights and any derivative on this rig.
// Shape values are percentages. Signed values address exactly one side of an authored pair.
[Serializable]
public sealed class KnightProfile {
 public int id, arms, waist, breast, plateL, plateR, padShape, offset, skirt, front, panels;
 public int blade, breadth, curve, guard, hilt, shield, depth, elbow, raise, brace, incline;
 public int polish, shade, spirit, bodySet, padSet, cover, shieldSet, steel, accent, fire;
 public KnightProfile Copy()=>(KnightProfile)MemberwiseClone();
 public int Key()=>id+10*bodySet+100*padSet+1000*shieldSet;
 public void Limit(){
  int R(int v,int a,int b)=>Mathf.Clamp(v,a,b);
  id=R(id,1,7);bodySet=R(bodySet,0,3);padSet=R(padSet,0,3);cover=R(cover,0,3);shieldSet=R(shieldSet,0,2);
  if(id!=1&&id!=4)shieldSet=0;
  plateL=R(plateL,-85,55);plateR=R(plateR,-85,55);offset=R(offset,-12,15);
  arms=R(arms,0,100);waist=R(waist,0,55);breast=R(breast,0,70);padShape=R(padShape,0,100);
  skirt=R(skirt,0,60);front=R(front,-48,72);panels=R(panels,0,60);
  breadth=R(breadth,0,100);accent=R(accent,0,100);blade=R(blade,-95,95);curve=R(curve,-42,42);guard=R(guard,-65,65);hilt=R(hilt,0,id==5?8:80);
  shield=R(shield,-50,56);depth=R(depth,0,65);elbow=R(elbow,-10,52);raise=R(raise,0,100);brace=R(brace,0,100);incline=R(incline,-12,12);
  polish=R(polish,24,60);shade=R(shade,57,100);spirit=R(spirit,25,100);fire=R(fire,1,7);steel=R(steel,0,4);
 }
}
[Serializable] public sealed class ProfileSet {public int version;public KnightProfile[] profiles;}
public sealed class KnightFit : IDisposable {
 readonly Transform[] joints,parents;
 readonly Vector3[] scales;
 readonly Dictionary<string,SkinnedMeshRenderer> skin;
 readonly Dictionary<string,float[]> saved=new();
 readonly Dictionary<string,Mesh> src=new();
 readonly Dictionary<string,Transform[]> anchors=new();
 readonly Dictionary<string,bool> enabled=new(),hidden=new();
 readonly Dictionary<string,int> index=new();
 readonly Transform arm,elbow,hand,weapon,handR,weaponR,leftPad,rightPad;
 public readonly Vector3 lockPoint, gripOffset;
 public readonly Quaternion gripOrientation;
 public int channels=>index.Count;
 public float elbowTravel,handError,shieldError,wristTurn,firstReach,secondReach;
 public Vector3 Grip=>weapon.TransformPoint(lockPoint);
 public Vector3 Palm=>hand.TransformPoint(gripOffset);
 public Vector3 GuardNormal=>weapon.forward;
 public Transform Wrist=>hand;
 public Transform Finger=>joints[27];
 public Transform Sword=>weaponR;
 public Transform Shield=>weapon;
 public Transform SwordHand=>handR;
 public bool CheckReferences(){
  for(int i=0;i<joints.Length;i++)if(!joints[i]||joints[i].parent!=parents[i]||(joints[i].localScale-scales[i]).sqrMagnitude>1e-8f)return false;
  foreach(var kv in skin)if(kv.Value.sharedMesh!=src[kv.Key]||!kv.Value.bones.SequenceEqual(anchors[kv.Key]))return false;
  return true;
 }
 public KnightFit(Transform[] rig,Dictionary<string,SkinnedMeshRenderer> input){
  joints=rig;skin=input;
  parents=joints.Select(x=>x.parent).ToArray();scales=joints.Select(x=>x.localScale).ToArray();
  foreach(var kv in skin){
   var s=kv.Value;var m=s.sharedMesh;string id=kv.Key;
   if(!m||m.bindposeCount!=s.bones.Length||s.bones.Any(b=>!b)||!s.rootBone)throw new InvalidOperationException("Bad skin "+id);
   saved[id]=Enumerable.Range(0,m.blendShapeCount).Select(i=>s.GetBlendShapeWeight(i)).ToArray();
   src[id]=m;anchors[id]=s.bones;enabled[id]=s.enabled;hidden[id]=s.forceRenderingOff;
   for(int i=0;i<m.blendShapeCount;i++){
    string k=id+"/"+m.GetBlendShapeName(i);
    if(!index.ContainsKey(k))index.Add(k,i);
   }
  }
  Transform Bone(string key)=>joints.Single(x=>x.name==key);
  arm=Bone("L_arm");elbow=Bone("L_elbow");hand=Bone("L_hand");weapon=Bone("L_weapon");
  weaponR=Bone("R_weapon");handR=Bone("R_hand");
  leftPad=skin["Pauldron_L"].bones.Single();rightPad=skin["Pauldron_R"].bones.Single();
  if(weapon.parent!=hand||weaponR.parent!=handR||skin["Shield"].bones.Single()!=weapon||skin["Sword"].bones.Single()!=weaponR||elbow.parent!=arm||hand.parent!=elbow)
   throw new InvalidOperationException("Unrecognised equipment chain");
  // In L_weapon space the original bar runs along Y behind the shield boss.
  lockPoint=new Vector3(0,0,-.0964f);
  gripOffset=hand.InverseTransformPoint(Grip);
  gripOrientation=weapon.localRotation;
 }
 void Set(string slot,string shape,float value,string prefix="SFB_BS_"){
  string k=slot+"/"+prefix+shape;
  if(!index.TryGetValue(k,out var i))throw new InvalidOperationException("Missing shape "+k);
  skin[slot].SetBlendShapeWeight(i,Mathf.Clamp(value,0,100));
 }
 void Opposed(string slot,string pair,float signed){
  Set(slot,pair+"Minus",Mathf.Max(0,-signed));Set(slot,pair+"Plus",Mathf.Max(0,signed));
 }
 public void Shapes(KnightProfile p){
  p.Limit();
  Set("Knight","ArmArmorShape",p.arms);
  Set("Knight","BellySize",p.waist);
  Set("Knight","ShorterChestArmour",p.breast);
  Opposed("Pauldron_L","PauldronLeftSize",p.plateL);
  Opposed("Pauldron_R","PauldronRightSize",p.plateR);
  Set("Pauldron_L","ArmArmorShape",p.padShape,"SFB_BSM_paudronL_");
  Set("Pauldron_R","ArmArmorShape",p.padShape,"SFB_BSM_paudronR_");
  Opposed("Skirt","SkirtCenterLength",p.front);
  Set("Skirt","SkirtLength",p.skirt);
  Set("Skirt","SkirtCount",p.panels);
  Opposed("Shield","ShieldSize",p.shield);
  Set("Shield","ShieldDepth",p.depth);
  Opposed("Sword","SwordCrossbarShape",p.guard);
  Opposed("Sword","SwordBladeShape",p.curve);
  Opposed("Sword","SwordLength",p.blade);
  Set("Sword","SwordPommelLength",p.hilt);
  bool Visible(int bit)=>p.padSet==0&&(p.cover&bit)!=0;
  Show("Head",false);Show("Shield",p.shieldSet==1);
  Show("Pauldron_L",Visible(1));Show("Pauldron_R",Visible(2));
  Show("Armpit_Plate_L",false);Show("Armpit_Plate_R",false);
  Show("Sword",true);
  void Show(string id,bool visible){skin[id].enabled=visible;skin[id].forceRenderingOff=!visible;}
 }
 // Evaluate AFTER the action pose, never on top of last frame's correction.
 // No bone length, bone scale, parent, weight, bind pose or source geometry is edited.
 public void Pose(KnightProfile p,Transform face,float carry,float clearance=0){
  elbowTravel=handError=wristTurn=shieldError=0;
  float scale=hand.lossyScale.x;
  if(p.padSet==0&&p.offset!=0){
   var delta=face.up*(p.offset*.001f*scale);
   leftPad.position+=delta;rightPad.position+=delta;
  }
  if(p.shieldSet==0)return;
  var start=hand.position;var before=hand.rotation;
  var normal=weapon.forward;
  float motion=Mathf.Clamp01(carry);
  var offset=(face.forward*(p.brace*.00195f)+face.up*(p.raise*.00174f)-face.right*(p.elbow*.0008f))*motion*scale;
  // Lift the near rim past the raised leading knee as the knight comes out of the veil.
  offset+=(face.forward*.082f+face.up*.101f-face.right*.102f)*clearance*scale;
  float swing=p.brace*.29f*motion;
  var trend=Vector3.RotateTowards(normal,face.forward,swing*Mathf.Deg2Rad,0);
  var twist=Quaternion.AngleAxis(p.incline*motion,face.right)*Quaternion.FromToRotation(normal,trend);
  var wristPose=twist*before;
  var desired=Palm+offset-wristPose*(gripOffset*scale);
  firstReach=Vector3.Distance(arm.position,elbow.position);
  secondReach=Vector3.Distance(hand.position,elbow.position);
  Bend(arm,elbow,hand,desired,-face.right*(p.elbow*.004f)*motion);
  hand.rotation=wristPose;
  // Give the vambrace room on the back of the shield by pronating the entire grip.
  var fore=(hand.position-elbow.position).normalized;
  var aim=weapon.forward;
  float roll=.284f*(1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(.475f,.746f,Vector3.Dot(aim,fore))));
  hand.rotation=Quaternion.Slerp(Quaternion.identity,Quaternion.FromToRotation(aim,fore),roll)*hand.rotation;
  var drift=Vector3.Distance(Grip,Palm);
  // Follow the fingers during small authored socket drift only. The release belongs to the clip.
  if(drift<.004f && Quaternion.Angle(weapon.localRotation,gripOrientation)<.2f)
    weapon.position+=Palm-Grip;
  elbowTravel=Vector3.Distance(hand.position,start);
  handError=Vector3.Distance(desired,hand.position);
  wristTurn=Quaternion.Angle(before,hand.rotation);
  shieldError=Vector3.Distance(Palm,Grip);
 }
 public static bool Bend(Transform upper,Transform lower,Transform wrist,Vector3 target,Vector3 poleDelta){
  Vector3 a=upper.position,b=lower.position,c=wrist.position;
  float ab=(a-b).magnitude,bc=(b-c).magnitude;
  if((a-target).sqrMagnitude<.00001f||ab<.0001f||bc<.0001f)return false;
  Vector3 axis=(target-a).normalized;
  var pole=Vector3.ProjectOnPlane(b-a,(c-a).normalized);
  if(pole.sqrMagnitude<1e-8f)pole=Vector3.ProjectOnPlane(b-a,axis);
  pole=Vector3.ProjectOnPlane(pole.normalized+poleDelta,axis);
  if(pole.sqrMagnitude<1e-6f)return false;
  float span=Mathf.Clamp(Vector3.Distance(a,target),Mathf.Abs(ab-bc)+.0001f,ab+bc-.002f);
  float along=(ab*ab-bc*bc+span*span)/(2*span);
  Vector3 goal=axis*along+pole.normalized*Mathf.Sqrt(Mathf.Max(0,ab*ab-along*along));
  upper.rotation=Quaternion.FromToRotation(b-a,goal)*upper.rotation;
  lower.rotation=Quaternion.FromToRotation(wrist.position-lower.position,a+axis*span-lower.position)*lower.rotation;
  return true;
 }
 public void Dispose(){
  foreach(var kv in skin)if(kv.Value){
   var s=kv.Value;var init=saved[kv.Key];
   if(s.sharedMesh==src[kv.Key])for(int i=0;i<init.Length;i++)s.SetBlendShapeWeight(i,init[i]);
   s.enabled=enabled[kv.Key];s.forceRenderingOff=hidden[kv.Key];
  }
 }
}
}
