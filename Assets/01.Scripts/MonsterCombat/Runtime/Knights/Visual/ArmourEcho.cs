using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using OZGL4.Monsters.Knights;
namespace OZGL4.Monsters.Knights.Visual {
public sealed partial class NativeActor {
 Wreck wreck;
 internal bool flatGround;
 public int soulFrame=-1;
 public bool soulCut;
 public float soulAlpha,free,assembly;
 public Vector3 core;
 public bool laying=>wreck!=null&&wreck.exposed;
 public void ClearSoul(){
  if(wreck==null)return;
  wreck.Dispose();wreck=null;soulFrame=-1;
  Apply(P);
 }
 public int trim;
 int initial;
 bool terminal;
 public void SoulFrame(int f,bool remove,int startPose=0,bool finalFall=false){
  if(initial!=startPose)ClearSoul();
  initial=startPose;terminal=finalFall;
  if(original)throw new InvalidOperationException("Requires a fitted knight");
  f=Mathf.Clamp(f,0,remove?179:283);
  if(wreck==null){
   Frame(0);
   wreck=new Wreck(this);
   if(initial!=0){Frame(initial);wreck.CaptureInitial();}
  }
  bool broken=f>=18&&(remove||f<249);
  if(!broken || !arsenal)wreck.Reset();
  soulFrame=f;
  soulCut=remove;
  int at=18;
  bool gone=remove&&f>=118;
  bool rise=!remove && f>=(arsenal?169:184);
  // Record the real idle pose of the fitted knight once. The material, socket,
  // transform hierarchy and world-space flame volume survive the entire break.
  // 조각은 첫 자세에서 분리되지만 재결합 위치는 0번 프레임의 갑옷이다.
  // 혼이 다 떠오른 동안 빈 몸과 무기도 그 기준으로 되돌려 엄호 자리에 창과 불이 남지 않게 한다.
  int fitted=arsenal&&f>=at+49 ? 0 : initial;
  Frame(fitted!=0?fitted:f<at?Mathf.Lerp(0,3,Ease(f,0,9))*(1-Ease(f,9,at)):rise?Mathf.Max(0,f-249):0);
  frame=f;

  float hover=Ease(f,at+4,at+49);
  free=Ease(f,at,at+24)*(rise?1-Ease(f,203,248):1);
  assembly=rise?Ease(f,184,248):0;
  if(terminal){free=0;hover=0;}
  float stop=terminal?Ease(f,18,36):gone?Ease(f,118+1,118+15):0;
  soulAlpha=1-stop;

  var plume=cinder.transform;
  Vector3 home=plume.position;
  float air=free*(1-stop);
  Vector3 floating=baseHere+Vector3.up*(1.83f+.070f*Mathf.Sin((f-26)*.079f))+room.rot*new Vector3(.078f*Mathf.Sin(.059f*f),0,.045f*Mathf.Cos(.085f*f));
  Vector3 lift=home+Vector3.up*(.245f*Step(f,at,at+28));
  // 영혼이 검을 피한 것처럼 보이지 않도록 공격을 준비할 때만 타점 가까이 끌어내린다.
  float engage=Ease(Time.time-claimedAt,0,.276f)*(1-Ease(Time.time-claimedAt,1.1f,1.42f));
  floating.y-=.52f*engage;
  core=Vector3.Lerp(lift,floating,hover);
  if(rise)core=Vector3.Lerp(core,home,Ease(f,188,242));
  core+=Vector3.up*(.044f*Step(f,234,249)-.204f*stop);
  plume.position=core;
  if(hitSocket && free>.04f)hitSocket.position=core;
  float flare=Step(f,at-1,at+13)+.72f*Step(f,234,246)+(gone?.85f*(1-Ease(f,118,125)):0);
  float extent=1+.58f*free+.18f*flare+.038f*air*Mathf.Sin(f*.127f);
  plume.localScale*=extent*Mathf.Max(.06f,1-stop*.96f);
  cinder.enabled=stop<1;
  cold.SetFloat("_Clock",(f+14)/60f);
  cold.SetFloat("_Fade",soulAlpha*P.spirit*.01f*(1+free*.21f+flare*.25f));
  if(lamp){
   lamp.transform.position=core-Vector3.up*(.15f+.22f*air);
   lamp.intensity=(lamp.intensity*(1+flare*1.5f)+air*.88f)*soulAlpha;
   lamp.range+=air*1.6f;
  }
  if(broken)wreck.Break(f,rise,gone,core);
  if(arsenal)Hearth(soulAlpha,true);
  cast.Draw(room.cam,f,effects);
 }
 // 작은 빛과 불티는 조각에 붙는다. 바닥과 혼불 사이에 별도 선을 긋지 않는다.
 internal void JoinSparks(UmbralCast fire){
  if(wreck==null || !wreck.exposed || soulCut || soulFrame<169 || reducedMotion)return;
  foreach(var b in wreck.bits){
   if(b.accent==0 || soulFrame<b.lift || soulFrame>b.seat+8)continue;
   var point=b.pivot.position;
   if(b.arm)point+=b.pivot.rotation*b.handle;
   fire.Seating(point,b.ground,b.lift,b.seat,b.accent);
  }
 }
 // A detached shard is an exact subset of the baked triangles. No edit to the
 // source weights or shared meshes. Pieces use the same URP materials and shadows.
 sealed class Shard {
  public Quaternion originRotation=Quaternion.identity;
  public Vector3 originAt;
  public Func<Vector3[]> readPose;
  public Transform rigid;
  public Quaternion restRotation;
  public Vector3 anchor;
  public string name;
  public MeshRenderer draw;
  public Transform pivot;
  public Mesh ownedMesh;
  public MaterialPropertyBlock bladeBlock;
  public Matrix4x4 gripBaked;
  public Vector3 start,ground,spin,drift;
  public Quaternion settle;
  public Vector3[] vtx;
  public float fall,delay,order,restClearance;
  public bool arm;
  public float lift,seat,arch,latch;
  public Vector3 handle,normal,curl;
  public int accent;
  public float Low(Quaternion q){
   var dir=Quaternion.Inverse(q)*Vector3.up;
   float h=100;
   foreach(var p in vtx)h=Mathf.Min(h,Vector3.Dot(dir,p));
   return h;
  }
 }
 sealed class Wreck:IDisposable {
  readonly NativeActor who;
  public readonly List<Shard> bits=new();
  readonly List<Renderer> source=new();
  readonly List<Material> metal=new();
  readonly Dictionary<Material,Material> map=new();
  readonly GameObject pieces;
  readonly Vector3[] sites;
  public bool exposed;
  public float margin,floor,joinGap;
  readonly Quaternion cam;
  readonly Vector3 origin;
  static readonly Vector3 Y=Vector3.up;
  static float R(int i)=>Mathf.Repeat(Mathf.Sin(i*19.83f+1.98f)*952.31f,1);
  public Wreck(NativeActor owner){
   who=owner;cam=who.room.rot;origin=who.baseHere;
   pieces=new GameObject("K"+who.id+" | fitted armour");
   var j=who.rig;var s=new List<Vector3>();
   Vector3 J(int k)=>j[k].position;
   foreach(int n in new int[]{1,5,21,47}){
    int h=n==47?50:n+2;
    s.Add(Vector3.Lerp(J(n),J(n+1),.49f));s.Add(Vector3.Lerp(J(n+1),J(h),.44f));
    s.Add(J(h)+((n==1||n==5)?who.Face.forward*.1f-Y*.044f:(J(h)-J(n+1))*.29f));
   }
   var right=who.Face.right*.133f;var front=who.Face.forward*.093f;
   foreach(float y in new[]{.035f,.31f,.555f})
    foreach(int k in new[]{-1,1})s.Add(J(0)+Y*y+k*right+front*(y>.18f?1:-.34f));
   s.Add(J(0)+Y*.39f-front*1.45f);
   sites=s.ToArray();
   foreach(var skin in who.skins.Values.OrderBy(x=>x.name,StringComparer.Ordinal)){
    if(!skin.enabled||skin.forceRenderingOff||!skin.gameObject.activeInHierarchy)continue;
    source.Add(skin);Slice(skin);
   }
   foreach(var obj in who.props.Values.Append(who.shell)){
    if(!obj.enabled||obj.forceRenderingOff||!obj.gameObject.activeInHierarchy)continue;
    source.Add(obj);
    var mesh=obj.GetComponent<MeshFilter>().sharedMesh;
    var cloud=who.data.clouds.FirstOrDefault(x=>x.mesh==mesh);
    if(who.arsenal && who.arsenal.shells!=null){
     Mesh original=mesh;
     if(obj.name=="spine armor" && who.gear.stride>0)
      original=Array.Find(who.gear.pieces,x=>x.socket=="spine").mesh;
     var contact=Array.Find(who.arsenal.shells,s=>s.source==original);
     if(contact!=null){
      AddShell(obj,mesh,original,contact,cloud);
      continue;
     }
    }
    // The existing mantle is animated on its own mesh instance, outside the
    // source mesh bank. Freeze that live pose, never modify its cloth mesh.
    bool cloth=cloud==null;
    if(cloth){
     if(!mesh.isReadable)throw new InvalidOperationException("Unresolved shell "+obj.name);
     mesh=UnityEngine.Object.Instantiate(mesh);
    }
    var t=obj.transform;
    var verts=(cloth?mesh.vertices:cloud.vertices).Select(x=>t.TransformPoint(x)).ToArray();
    Add(obj.name,mesh,obj.sharedMaterials,verts,t.position,t.rotation,t.lossyScale,cloth);
    bits[bits.Count-1].readPose=()=> (cloth?obj.GetComponent<MeshFilter>().sharedMesh.vertices:cloud.vertices).Select(x=>t.TransformPoint(x)).ToArray();
   }
   if(who.arsenal && who.carried)AddMainHand(who.carried);
   if(bits.Count<10)throw new InvalidOperationException("Missing armour partitions");
   pieces.SetActive(false);
  }
  // 장검을 포함해 손에서 떨어진 바로 그 무기가 손잡이부터 돌아온다.
  // 런타임에 읽기 권한이 없는 원본 메시도 그대로 그린다. 바닥 접촉만 로컬 경계로 검사한다.
  void AddMainHand(MeshRenderer renderer){
   var node=renderer.transform;
   Mesh mesh=renderer.GetComponent<MeshFilter>().sharedMesh;
   Bounds box=mesh.bounds;
   var support=new Vector3[8];
   for(int i=0;i<8;i++){
    Vector3 v=new((i&1)==0?-1:1,(i&2)==0?-1:1,(i&4)==0?-1:1);
    support[i]=node.TransformPoint(box.center+Vector3.Scale(v,box.extents));
   }
   source.Add(renderer);
   Add("Equipped",mesh,renderer.sharedMaterials,support,node.position,node.rotation,node.lossyScale,false,node.TransformPoint(box.center));
   var b=bits[bits.Count-1];
   b.rigid=node;
   b.anchor=box.center;
   b.restRotation=node.rotation;
   b.draw.renderingLayerMask=renderer.renderingLayerMask;
   b.draw.shadowCastingMode=renderer.shadowCastingMode;
   b.draw.receiveShadows=renderer.receiveShadows;

   // 손잡이의 실제 위치를 따로 기억해 끝이 긴 무기도 손으로 걸려 들어가게 한다.
   b.handle=who.Hilt-b.start;
   b.normal=node.forward;
  }

  // 어깨 판과 흉갑은 뼈에 붙은 단일 물체다. 재조립 때에는 0번 자세를 쓰고,
  // 피격 순간에는 관절의 실제 회전과 중심을 한 번만 읽는다.
  void AddShell(MeshRenderer obj,Mesh live,Mesh original,KnightArsenal.ContactShell shell,FragmentCloud cloud){
   bool draped=live!=original;
   var mesh=draped?UnityEngine.Object.Instantiate(live):live;
   var points=cloud!=null ? cloud.vertices : live.vertices;
   var t=obj.transform;
   var matrix=t.localToWorldMatrix;
   var hull=new Vector3[shell.support.Length];
   for(int i=0;i<hull.Length;i++)hull[i]=matrix.MultiplyPoint3x4(points[shell.support[i]]);
   var centre=shell.centre;
   if(draped){
    // 접힌 천은 착용 중 움직이므로 이 자세의 무게중심만 다시 구한다.
    centre=Vector3.zero;
    foreach(var point in points)centre+=point;
    centre/=points.Length;
   }
   Add(obj.name,mesh,obj.sharedMaterials,hull,t.position,t.rotation,t.lossyScale,draped,matrix.MultiplyPoint3x4(centre));
   var shard=bits[bits.Count-1];
   shard.rigid=t;
   shard.restRotation=t.rotation;
   shard.anchor=centre;
  }
  Material Fragment(Material src){
   if(!src)return null;
   if(map.TryGetValue(src,out var m))return m;
   m=new Material(src);metal.Add(m);map.Add(src,m);
   if(m.HasProperty("_Wear")){
    var w=m.GetVector("_Wear");w.y=1;m.SetVector("_Wear",w);
    m.SetFloat("_Cull",0);m.SetFloat("_Phase",0);
    m.SetMatrix("_GripLocal",who.fit.Sword.localToWorldMatrix);
    m.SetMatrix("_GripInverse",who.fit.Sword.worldToLocalMatrix);
   }
   return m;
  }
  Vector3[] World(SkinnedMeshRenderer r,Mesh baked){
   var t=r.transform;
   var pos=baked.vertices;
   var origin=t.position;
   var pose=t.rotation;
   for(int i=0;i<pos.Length;i++){
    var w=origin+pose*pos[i];
    if(r.name=="Sword"){
     var g=who.fit.Sword;
     var p=g.InverseTransformPoint(w);
     float k=Ease(p.y,.547f,.593f)*who.P.breadth*.00925f;
     p.x*=1+k;p.z*=1+k*.44f;w=g.TransformPoint(p);
    }
    pos[i]=w;
   }
   return pos;
  }
  // Keep identical vertex groups and landing points across entry poses.
  // Estimate each rigid piece transform from the skinned vertices on contact.
  public void CaptureInitial(){
   foreach(var b in bits){
    if(b.rigid){
     b.originAt=b.rigid.TransformPoint(b.anchor);
     b.originRotation=b.rigid.rotation*Quaternion.Inverse(b.restRotation);
     continue;
    }
    var live=b.readPose();
    b.readPose=null;
    if(live.Length!=b.vtx.Length)throw new InvalidOperationException("Pose topology changed");
    Vector3 total=Vector3.zero;
    foreach(var pt in live)total+=pt;
    b.originAt=total/live.Length;
    var q=Quaternion.identity;
    int j=0,c=0;
    for(int k=1;k<live.Length;k++)if(b.vtx[k].sqrMagnitude>b.vtx[j].sqrMagnitude)j=k;
    for(int k=1;k<live.Length;k++)if(Vector3.Cross(b.vtx[j],b.vtx[k]).sqrMagnitude>Vector3.Cross(b.vtx[j],b.vtx[c]).sqrMagnitude)c=k;
    if(Vector3.Cross(b.vtx[j],b.vtx[c]).sqrMagnitude>1e-14f)
     q=Quaternion.LookRotation(live[j]-b.originAt,live[c]-b.originAt)*Quaternion.Inverse(Quaternion.LookRotation(b.vtx[j],b.vtx[c]));
    // 회전 전후의 축별 내적은 한 번만 모아 두고, 반복마다 축 세 개만 돌린다.
    Vector3 x=Vector3.zero, y=Vector3.zero, z=Vector3.zero;
    float mass=0;
    for(int k=0;k<live.Length;k++){
     var v=b.vtx[k];var d=live[k]-b.originAt;
     x+=v.x*d;y+=v.y*d;z+=v.z*d;
     mass+=v.sqrMagnitude;
    }
    for(int n=0;n<12;n++){
     var torque=Vector3.Cross(q*Vector3.right,x)+Vector3.Cross(q*Y,y)+Vector3.Cross(q*Vector3.forward,z);
     float shift=torque.magnitude/Mathf.Max(mass,.000001f);
     if(shift<.00002f)break;
     q=Quaternion.AngleAxis(shift*Mathf.Rad2Deg,torque.normalized)*q;
    }
    b.originRotation=q;
   }
  }
  // 공통 도면으로 기존 스킨의 삼각형을 나눈다. 좌표와 법선은 실제 장비·자세에서 읽는다.
  void Split(SkinnedMeshRenderer skin,Mesh whole,Vector3[] rest,Func<Vector3[]> posed,KnightArsenal.Pattern pattern){
   var tex=whole.uv;
   var normals=whole.normals;
   var tangents=whole.tangents;
   var orientation=skin.transform.rotation;
   var surface=skin.sharedMaterial;
   bool normal=normals.Length==rest.Length,tangent=tangents.Length==rest.Length,uv=tex.Length==rest.Length;
   Vector3[] Cloud(Vector3[] live,int[] support){
    var points=new Vector3[support.Length];
    for(int n=0;n<points.Length;n++)points[n]=live[support[n]];
    return points;
   }
   foreach(var piece in pattern.pieces){
    var points=Cloud(rest,piece.support);
    Vector3 middle=Vector3.zero;
    foreach(var v in points)middle+=v;
    middle/=points.Length;
    var map=piece.vertices;
    var p=new Vector3[map.Length];
    var t=uv ? new Vector2[map.Length] : null;
    var a=normal ? new Vector3[map.Length] : null;
    var b=tangent ? new Vector4[map.Length] : null;
    for(int i=0;i<map.Length;i++){
     int j=map[i];
     p[i]=rest[j]-middle;
     if(uv)t[i]=tex[j];
     if(normal)a[i]=orientation*normals[j];
     if(tangent){
      var value=tangents[j];
      var v=orientation*(Vector3)value;
      b[i]=new Vector4(v.x,v.y,v.z,value.w);
     }
    }
    var shard=new Mesh{name=skin.name+" fragment",vertices=p};
    if(uv)shard.uv=t;
    if(normal)shard.normals=a;
    if(tangent)shard.tangents=b;
    shard.triangles=piece.triangles;
    if(!normal)shard.RecalculateNormals();
    if(!tangent && uv)shard.RecalculateTangents();
    Add(skin.name,shard,new[]{surface},points,middle,Quaternion.identity,Vector3.one,true,middle);
    bits[bits.Count-1].readPose=()=>Cloud(posed(),piece.support);
   }
  }

  void Slice(SkinnedMeshRenderer r){
   var baked=new Mesh();r.BakeMesh(baked,false);
   var t=r.transform;
   var pos=World(r,baked);
   Vector3[] atImpact=null;
   Vector3[] Snapshot(){
    if(atImpact==null){var m=new Mesh();r.BakeMesh(m,false);atImpact=World(r,m);Studio.Cleanup(m);}
    return atImpact;
   }
   if(who.arsenal && who.arsenal.patterns!=null && baked.subMeshCount==1){
    var pattern=Array.Find(who.arsenal.patterns,p=>p.skin==r.name);
    if(pattern!=null && pattern.count==pos.Length && pattern.indices==baked.GetIndexCount(0)){
     try { Split(r,baked,pos,Snapshot,pattern); }
     finally { Studio.Cleanup(baked); }
     return;
    }
   }
   var nor=baked.normals;var uv=baked.uv;var tang=baked.tangents;
   int Bucket(Vector3 world){
    if(r.name=="Knight"){
     int best=0;float err=100;
     for(int k=0;k<sites.Length;k++){
      var d=(sites[k]-world).sqrMagnitude;
      if(d<err){err=d;best=k;}
     }return best;
    }
    if(r.name=="Skirt"||r.name=="Waist"){
     var v=Quaternion.Inverse(who.Face.rotation)*(world-who.rig[0].position);
     return Mathf.FloorToInt((Mathf.Atan2(v.z,v.x)+Mathf.PI)*(r.name=="Skirt"?6:3)/(Mathf.PI*2));
    }
    return 0;
   }
   for(int sub=0;sub<baked.subMeshCount;sub++){
    var idx=baked.GetTriangles(sub);
    var groups=new SortedDictionary<int,List<int>>();
    for(int i=0;i<idx.Length;i+=3){
     var cell=Bucket((pos[idx[i]]+pos[idx[i+1]]+pos[idx[i+2]])/3);
     if(!groups.TryGetValue(cell,out var faces)){faces=new List<int>();groups[cell]=faces;}
     faces.Add(idx[i]);faces.Add(idx[i+1]);faces.Add(idx[i+2]);
    }
    foreach(var g in groups){
     var order=g.Value.Distinct().ToArray();var look=new Dictionary<int,int>();
     var w=order.Select(i=>pos[i]).ToArray();
     var centre=Vector3.zero;
     for(int j=0;j<order.Length;j++){look[order[j]]=j;centre+=w[j];}
     centre/=w.Length;
     var mesh=new Mesh{name=r.name+" / "+g.Key};
     mesh.vertices=w.Select(q=>q-centre).ToArray();
     if(uv.Length==pos.Length)mesh.uv=order.Select(i=>uv[i]).ToArray();
     if(nor.Length==pos.Length)mesh.normals=order.Select(i=>t.rotation*nor[i]).ToArray();
     if(tang.Length==pos.Length)mesh.tangents=order.Select(i=>{
      Vector3 v=t.rotation*(Vector3)tang[i];return new Vector4(v.x,v.y,v.z,tang[i].w);
     }).ToArray();
     mesh.triangles=g.Value.Select(i=>look[i]).ToArray();mesh.RecalculateBounds();
     if(nor.Length==0)mesh.RecalculateNormals();if(tang.Length==0)mesh.RecalculateTangents();
     Add(r.name,mesh,new[]{r.sharedMaterials[sub]},w,centre,Quaternion.identity,Vector3.one,true);
     bits[bits.Count-1].readPose=()=>order.Select(i=>Snapshot()[i]).ToArray();
    }
   }
   Studio.Cleanup(baked);
  }
  void Add(string name,Mesh m,Material[] mats,Vector3[] w,Vector3 pos,Quaternion orient,Vector3 scale,bool own,Vector3? anchor=null){
   var pivot=new GameObject(name+" shard").transform;
   pivot.SetParent(pieces.transform,false);var centre=anchor??w.Aggregate(Vector3.zero,(u,v)=>u+v)/w.Length;
   pivot.position=centre;
   var obj=new GameObject(name,typeof(MeshFilter),typeof(MeshRenderer));
   obj.GetComponent<MeshFilter>().sharedMesh=m;
   var mr=obj.GetComponent<MeshRenderer>();mr.sharedMaterials=mats.Select(Fragment).ToArray();mr.renderingLayerMask=129;
   obj.transform.SetParent(pivot,false);obj.transform.SetPositionAndRotation(pos,orient);obj.transform.localScale=scale;
   var bit=new Shard{name=name,draw=mr,ownedMesh=own?m:null,pivot=pivot,start=centre,vtx=w.Select(x=>x-centre).ToArray()};
   // 부활할 때 한손검은 스킨 대신 굳힌 조각으로 그린다. 홈도 조각과 함께 돌아야 한다.
   if(who.arsenal && name=="Sword"){
    bit.bladeBlock=new MaterialPropertyBlock();
    bit.gripBaked=who.fit.Sword.worldToLocalMatrix*pivot.localToWorldMatrix;
   }
   bit.originAt=centre;bits.Add(bit);int n=bits.Count*17+who.id;
   Vector3 camRt=cam*Vector3.right,fw=Vector3.Cross(camRt,Y);
   var delta=centre-origin;
   float h=Mathf.Clamp01(delta.y/2.47f);
   float az=2.399963f*bits.Count+.34f*who.id;
   bool blade=name=="Sword"||name=="Equipped",shield=name=="Shield"||name.Contains("L_weapon");
   bool shoulder=name.Contains("Pauldron")||name.Contains("paudron");
   bool chest=name.Contains("spine");
   var hori=Vector3.ProjectOnPlane(delta,Y);
   var outDir=((camRt*Mathf.Cos(az)+fw*Mathf.Sin(az))*.72f+hori*.76f).normalized;
   if(blade)outDir=(-camRt-fw*.28f).normalized;
   if(shield)outDir=(camRt-fw*.38f).normalized;
   if(shoulder)outDir=(camRt*Mathf.Sign(Vector3.Dot(camRt,delta))+.40f*fw).normalized;
   if(chest)outDir=(camRt*.89f+.63f*fw).normalized;
   // Leave the projected centre behind the hovering flame clear in quarter view.
   float off=Vector3.Dot(camRt,outDir);
   if(Vector3.Dot(fw,outDir)>.23f&&Mathf.Abs(off)<.57f)
     outDir=(camRt*(off<0?-.65f:.65f)+.64f*fw).normalized;
   float distance=blade?1.39f:shield?1.53f:shoulder?1.46f:chest?1.02f:.3f+.98f*(.41f*h+.72f*R(n));
   bit.ground=origin+outDir*distance;
   var side=Vector3.Cross(outDir,Y);
   float height=float.PositiveInfinity;
   var turn=Quaternion.AngleAxis(R(n+4)*320,Y);
   // 서약의 대검사는 망토와 흉갑이 한 장이다. 망토 안쪽이 받치고 자락이 땅을 따라 뉘도록
   // 등뼈 기준으로 넓게 맞닿는 면을 고른다. 빈 갑옷의 양 끝에 세워지지 않게 한다.
   bool cloak=who.arsenal && who.id==2 && chest;
   if(cloak){
    var back=who.rig[19];
    var plane=back.rotation*new Vector3(.2535f,.9137f,.3177f).normalized;
    var lay=Quaternion.FromToRotation(plane,Y);
    var hem=Vector3.ProjectOnPlane(lay*back.right,Y);
    bit.settle=Quaternion.FromToRotation(hem,Quaternion.AngleAxis(-132f,Y)*fw)*lay;
    bit.ground=origin+camRt*.761f+fw*.627f;
   }
   // Drop the long axes flat. Use the actual sampled surface for ground contact.
   for(int k=0;!cloak && k<64;k++){
    float y=(k+.5f)/32f-1;
    float a=k*2.399963f,d=Mathf.Sqrt(1-y*y);
    var normal=new Vector3(d*Mathf.Cos(a),y,d*Mathf.Sin(a));
    // 같은 법선으로 양 끝을 한 번에 검사한다. 이미 더 두꺼우면 나머지 정점은 보지 않는다.
    float low=float.PositiveInfinity,high=float.NegativeInfinity;
    foreach(var pt in bit.vtx){
     float d0=normal.x*pt.x+normal.y*pt.y+normal.z*pt.z;
     if(d0<low)low=d0;
     if(d0>high)high=d0;
     if(high-low>=height)break;
    }
    if(high-low<height){height=high-low;bit.settle=turn*Quaternion.FromToRotation(normal,Y);}
   }
   if(blade){
    Vector3 longAxis=(who.Point-who.Hilt).normalized;
    var aim=(fw-.19f*camRt).normalized;
    float bank=0;
    if(who.arsenal){
     // 긴 날은 갑주 앞에 비스듬히, 검과 지팡이는 손 옆에 눕힌다.
     var (offset,depth,angle,tilt)=who.spec.Arm switch {
      Weapon.Sword => (1.50f,.83f,-34f,-8f),
      Weapon.Staff => (1.32f,1.15f,-53f,10f),
      _ => (.91f,1.54f,-64f,6f)
     };
     bit.ground=origin-camRt*offset-fw*depth;
     aim=Quaternion.AngleAxis(angle,Y)*fw;
     bank=tilt;
    }
    bit.settle=Quaternion.AngleAxis(bank,aim)*Quaternion.LookRotation(Y,aim)*
               Quaternion.Inverse(Quaternion.LookRotation(who.fit.Sword.forward,longAxis));
   }
   bit.ground.y=who.room.Alt(bit.ground)+.003f-bit.Low(bit.settle);
   // Account for uneven terrain even under the sword and edges of the shield.
   float settled=bit.ground.y;
   if(!who.flatGround){
    float clearance=float.PositiveInfinity;
    foreach(var v in bit.vtx){
     var p=bit.ground+bit.settle*v;
     clearance=Mathf.Min(clearance,p.y-who.room.Alt(p));
    }
    bit.ground+=Y*(.003f-clearance);
    // 착지 높이만 바꾸므로 같은 점을 두 번 표본으로 삼을 필요가 없다.
    bit.restClearance=clearance+(bit.ground.y-settled);
   }else bit.restClearance=settled+bit.Low(bit.settle)-who.room.spot.y;
   bit.spin=Vector3.Slerp(side,Vector3.up,R(n+2)*.54f);
   bit.drift=side*(.11f+.16f*R(n+3));
   bit.fall=17f+20f*Mathf.Sqrt(h)+R(n+5)*4;
   bit.delay=blade?3f:shield?5f:(1-h)*5f+R(n+6)*3;
   bit.order=blade?29:shield?26:shoulder?23:Mathf.Clamp(21*h+7*R(n+7),0,28);
   if(who.arsenal)Sequence(bit,delta.y,blade,shield,shoulder,chest,n);
  }
  // 제 자리에 조립되는 순서. 판정과 마지막 결합 프레임은 바꾸지 않는다.
  void Sequence(Shard b,float level,bool blade,bool shield,bool shoulder,bool chest,int seed){
   float t=Mathf.Clamp01(level/1.81f);
   bool boot=level<.48f;
   if(blade){
    b.seat=242;
    b.lift=203;
    b.arm=true;
    if(b.name=="Sword"){
     b.handle=who.Hilt-b.start;
     b.normal=who.fit.Sword.forward;
    }
   }else if(shield){
    b.lift=201;
    b.seat=237;
   }else if(shoulder){
    // 양쪽 견갑이 한 프레임에 맞물리지 않게 한다.
    b.seat=Vector3.Dot(b.start-origin,cam*Vector3.right)>0 ? 233 : 229;
    b.lift=b.seat-36;
   }else if(chest){
    b.lift=186;
    b.seat=217;
   }else{
    b.seat=(boot?194:197)+29*t+4.4f*R(seed+7);
    b.lift=b.seat-(boot?23:26)-6*t-3*R(seed+2);
   }
   b.accent=blade ? 3 : (shield||shoulder||chest) ? 2 : (level<.29f) ? 1 : 0;
   b.lift=Mathf.Max(170,b.lift);
   b.curl=Vector3.ProjectOnPlane(b.ground-origin,Y).normalized;
   b.arch=boot?.131f:chest?.39f:shoulder?.33f:.19f+.094f*t;
   b.latch=boot?.06f:shoulder?.142f:.102f;
  }
  // 바닥에서 먼저 들리고, 무게중심이 이동한 다음 접합부의 마지막 간격이 닫힌다.
  void Assemble(Shard b,float f,ref Vector3 p,ref Quaternion q){
   if(f>=b.seat){p=b.start;q=Quaternion.identity;return;}
   if(f<=b.lift){p=b.ground;q=b.settle;return;}
   float u=(f-b.lift)/(b.seat-b.lift);
   if(who.reducedMotion){
    float t=Ease(u,0,1);
    p=Vector3.Lerp(b.ground,b.start,t);
    q=Quaternion.Slerp(b.settle,Quaternion.identity,t);
    return;
   }
   float align=Ease(u,.083f,.865f);
   float drift=Ease(u,.189f,1);
   float lockIn=Ease(f,b.seat-5,b.seat);
   float open=align*(1-lockIn);
   float bow=Mathf.Sin(Mathf.PI*Ease(u,0,.91f));
   if(b.arm){
    // 손잡이를 기준으로 돌려 자루가 주먹을 뚫고 지나가지 않게 한다.
    float up=Ease(u,.035f,.783f);
    float swing=Ease(u,.12f,.928f);
    q=Quaternion.AngleAxis(-12f*bow,b.normal)*Quaternion.Slerp(b.settle,Quaternion.identity,up);
    var from=b.ground+b.settle*b.handle;
    var socket=b.start+b.handle;
    var handle=Vector3.Lerp(from,socket,swing);
    handle+=Y*(.237f*bow-.124f*open)+b.curl*(.178f*open+.085f*bow);
    p=handle-q*b.handle;
   }else{
    q=Quaternion.AngleAxis(-bow*12,b.spin)*Quaternion.Slerp(b.settle,Quaternion.identity,align);
    p=Vector3.Lerp(b.ground,b.start,drift);
    p.y=Mathf.Lerp(b.ground.y,b.start.y,Ease(u,0,.861f))+b.arch*bow;
    p+=b.drift*(.31f*bow)+b.curl*(b.latch*open);
   }
  }
  public void Reset(){
   if(exposed){
    foreach(var r in source)r.forceRenderingOff=false;
    pieces.SetActive(false);exposed=false;
   }
   who.cinder.enabled=true;floor=margin=1000;joinGap=0;
  }
  public void Break(float f,bool rise,bool gone,Vector3 core){
   foreach(var r in source)r.forceRenderingOff=true;
   if(!pieces.activeSelf)pieces.SetActive(true);
   exposed=true;
   float vanish=who.terminal?Ease(f,36,79):gone?Ease(f,127,165):0;
   float phase=Ease(f,19,55)*(rise?1-Ease(f,189,241):1);
   var soul=who.arsenal ? UmbralCast.OathBlue : Hex(flame[who.P.fire]);
   foreach(var m in metal)if(m.HasProperty("_Wear")){
    m.SetFloat("_Visibility",1-vanish);
    m.SetVector("_Source",core);
    var strength=.32f*Step(f,18,32)+.18f*phase+.48f*Step(f,186,246);
    m.SetVector("_Flare",new Vector4(soul.r,soul.g,soul.b,strength));
    m.SetFloat("_Ash",phase);
   }
   foreach(var b in bits){
    float elapsed=f-18-b.delay;
    float t=Mathf.Clamp01(elapsed/b.fall);
    float after=elapsed-b.fall;
    float arc=Mathf.Max(0,.28f+.019f*b.delay);
    float slip=t*(1.36f-.36f*t);
    float spin=Ease(t,0,1);
    float bounce=after<=0?0:.082f*Step(after,0,9)+.017f*Step(after,9,14);
    var rest=b.ground;
    Vector3 p=Vector3.Lerp(b.originAt,rest,slip);
    p.y=Mathf.Lerp(b.originAt.y,rest.y,t*t)+4*t*(1-t)*arc+bounce;
    Quaternion q=Quaternion.AngleAxis(29f*Mathf.Sin(Mathf.PI*t)+bounce*85,b.spin)*Quaternion.Slerp(b.originRotation,b.settle,spin);
    if(rise && who.arsenal)Assemble(b,f,ref p,ref q);
    else if(rise){
     float a=Ease(f,184+b.order,217+b.order);
     var curl=Mathf.Sin(Mathf.PI*a);
     p=Vector3.Lerp(rest,b.start,a)+b.drift*curl+Y*(.29f*curl);
     q=Quaternion.AngleAxis(-curl*28,b.spin)*Quaternion.Slerp(b.settle,Quaternion.identity,a);
     if(f>=246){q=Quaternion.identity;p=b.start;}
    }
    if(who.terminal){
     b.draw.enabled=f<80;
    }else if(gone){
     float ash=Ease(f,131+b.delay,161+b.delay);
     b.draw.enabled=ash<.9999f;
    }else b.draw.enabled=true;
    // Avoid rotating corners through the stage when armour lands.
    if((who.initial!=0&&elapsed<=0)||(elapsed>0&&(t<1||bounce>0))||(rise&&f<246)){
     float y=who.room.Alt(p)+.001f-b.Low(q);
     float raised=Mathf.Max(p.y,y);
     // 결합 직전 여섯 프레임에 지면 보정을 풀어 원래 장화의 높이로 돌아간다.
     p.y=who.arsenal&&rise?Mathf.Lerp(raised,p.y,Ease(f,b.seat-6,b.seat)):raised;
    }
    b.pivot.SetPositionAndRotation(p,q);
    if(b.bladeBlock!=null){
     b.bladeBlock.SetMatrix("_GripInverse",b.gripBaked*b.pivot.worldToLocalMatrix);
     b.draw.SetPropertyBlock(b.bladeBlock);
    }
    if(f>=246)joinGap=Mathf.Max(joinGap,(b.start-p).magnitude+Quaternion.Angle(q,Quaternion.identity));
    // 화면 여백 검사용 전 정점 투영은 편집 도구 전용이다. 전투의 지면 높이 보정은 위에서 끝난다.
    if(!b.draw.enabled || who.arsenal)continue;
    Vector3 dir=Quaternion.Inverse(q)*Y;
    float h=Vector3.Dot(dir,b.vtx[0]);
    var camera=who.room.cam;
    Vector3 x=Quaternion.Inverse(q)*camera.transform.right,yAxis=Quaternion.Inverse(q)*camera.transform.up;
    var mid=camera.WorldToScreenPoint(p);float px=camera.pixelHeight/(2*camera.orthographicSize);
    float min=10000,cw=camera.pixelWidth,ch=camera.pixelHeight;
    foreach(var v in b.vtx){
     float ux=mid.x+px*Vector3.Dot(v,x),uy=mid.y+px*Vector3.Dot(v,yAxis);
     min=Mathf.Min(min,Mathf.Min(Mathf.Min(ux,cw-ux),Mathf.Min(uy,ch-uy)));
     h=Mathf.Min(h,Vector3.Dot(dir,v));
    }
    floor=Mathf.Min(floor,!rise&&after>14?b.restClearance:p.y+h-who.room.Alt(p));margin=Mathf.Min(margin,min);
   }
  }
  public void Dispose(){
   Reset();
   Studio.Cleanup(pieces);foreach(var m in metal)Studio.Cleanup(m);
   foreach(var b in bits)if(b.ownedMesh)Studio.Cleanup(b.ownedMesh);
  }
 }
}
}
