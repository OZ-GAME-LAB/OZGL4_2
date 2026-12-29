using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using OZGL4.Monsters.Knights;
namespace OZGL4.Monsters.Knights.Visual {
public sealed partial class NativeActor {
 Wreck wreck;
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
  wreck.Reset();
  soulFrame=f;
  soulCut=remove;
  int at=18;
  bool gone=remove&&f>=118;
  bool rise=!remove&&f>=184;
  // Record the real idle pose of the fitted knight once. The material, socket,
  // transform hierarchy and world-space flame volume survive the entire break.
  Frame(initial!=0?initial:f<at?Mathf.Lerp(0,3,Ease(f,0,9))*(1-Ease(f,9,at)):rise?Mathf.Max(0,f-249):0);
  frame=f;

  float hover=Ease(f,at+4,at+49);
  free=Ease(f,at,at+24)*(rise?1-Ease(f,203,248):1);
  assembly=rise?Ease(f,184,248):0;
  if(terminal){free=0;hover=0;}
  float stop=terminal?Ease(f,18,36):gone?Ease(f,118+1,118+15):0;
  soulAlpha=1-stop;
  bool broken=f>=at&&(!rise||f<249);
  var plume=cinder.transform;
  Vector3 home=plume.position;
  float air=free*(1-stop);
  Vector3 floating=baseHere+Vector3.up*(1.83f+.070f*Mathf.Sin((f-26)*.079f))+room.rot*new Vector3(.078f*Mathf.Sin(.059f*f),0,.045f*Mathf.Cos(.085f*f));
  Vector3 lift=home+Vector3.up*(.245f*Step(f,at,at+28));
  core=Vector3.Lerp(lift,floating,hover);
  if(rise)core=Vector3.Lerp(core,home,Ease(f,188,242));
  core+=Vector3.up*(.044f*Step(f,234,249)-.204f*stop);
  plume.position=core;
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
  cast.Draw(room.cam,f,effects);
 }
 // A detached shard is an exact subset of the baked triangles. No edit to the
 // source weights or shared meshes. Pieces use the same URP materials and shadows.
 sealed class Shard {
  public Quaternion originRotation=Quaternion.identity;
  public Vector3 originAt;
  public Func<Vector3[]> readPose;
  public string name;
  public MeshRenderer draw;
  public Transform pivot;
  public Mesh ownedMesh;
  public Vector3 start,ground,spin,drift;
  public Quaternion settle;
  public Vector3[] vtx;
  public float fall,delay,order,restClearance;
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
   if(bits.Count<10)throw new InvalidOperationException("Missing armour partitions");
   pieces.SetActive(false);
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
   for(int i=0;i<pos.Length;i++){
    var w=t.position+t.rotation*pos[i];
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
    var live=b.readPose();
    if(live.Length!=b.vtx.Length)throw new InvalidOperationException("Pose topology changed");
    b.originAt=live.Aggregate(Vector3.zero,(a,v)=>a+v)/live.Length;
    var q=Quaternion.identity;
    int j=0,c=0;
    for(int k=1;k<live.Length;k++)if(b.vtx[k].sqrMagnitude>b.vtx[j].sqrMagnitude)j=k;
    for(int k=1;k<live.Length;k++)if(Vector3.Cross(b.vtx[j],b.vtx[k]).sqrMagnitude>Vector3.Cross(b.vtx[j],b.vtx[c]).sqrMagnitude)c=k;
    if(Vector3.Cross(b.vtx[j],b.vtx[c]).sqrMagnitude>1e-14f)
     q=Quaternion.LookRotation(live[j]-b.originAt,live[c]-b.originAt)*Quaternion.Inverse(Quaternion.LookRotation(b.vtx[j],b.vtx[c]));
    for(int n=0;n<12;n++){
     Vector3 torque=Vector3.zero;float mass=0;
     for(int k=0;k<live.Length;k++){
      Vector3 v=q*b.vtx[k],d=live[k]-b.originAt;
      torque+=Vector3.Cross(v,d);mass+=v.sqrMagnitude;
     }
     float shift=torque.magnitude/Mathf.Max(mass,.000001f);
     if(shift<.00002f)break;
     q=Quaternion.AngleAxis(shift*Mathf.Rad2Deg,torque.normalized)*q;
    }
    b.originRotation=q;
   }
  }
  void Slice(SkinnedMeshRenderer r){
   var baked=new Mesh();r.BakeMesh(baked,false);
   var t=r.transform;
   var pos=World(r,baked);var nor=baked.normals;var uv=baked.uv;var tang=baked.tangents;
   Vector3[] atImpact=null;
   Vector3[] Snapshot(){
    if(atImpact==null){var m=new Mesh();r.BakeMesh(m,false);atImpact=World(r,m);Studio.Cleanup(m);}
    return atImpact;
   }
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
  void Add(string name,Mesh m,Material[] mats,Vector3[] w,Vector3 pos,Quaternion orient,Vector3 scale,bool own){
   var pivot=new GameObject(name+" shard").transform;
   pivot.SetParent(pieces.transform,false);var centre=w.Aggregate(Vector3.zero,(u,v)=>u+v)/w.Length;
   pivot.position=centre;
   var obj=new GameObject(name,typeof(MeshFilter),typeof(MeshRenderer));
   obj.GetComponent<MeshFilter>().sharedMesh=m;
   var mr=obj.GetComponent<MeshRenderer>();mr.sharedMaterials=mats.Select(Fragment).ToArray();mr.renderingLayerMask=129;
   obj.transform.SetParent(pivot,false);obj.transform.SetPositionAndRotation(pos,orient);obj.transform.localScale=scale;
   var bit=new Shard{name=name,draw=mr,ownedMesh=own?m:null,pivot=pivot,start=centre,vtx=w.Select(x=>x-centre).ToArray()};
   bit.originAt=centre;bits.Add(bit);int n=bits.Count*17+who.id;
   Vector3 camRt=cam*Vector3.right,fw=Vector3.Cross(camRt,Y);
   var delta=centre-origin;
   float h=Mathf.Clamp01(delta.y/2.47f);
   float az=2.399963f*bits.Count+.34f*who.id;
   bool blade=name=="Sword",shield=name=="Shield"||name.Contains("L_weapon");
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
   // Drop the long axes flat. Use the actual sampled surface for ground contact.
   for(int k=0;k<64;k++){
    float y=(k+.5f)/32f-1;
    float a=k*2.399963f,d=Mathf.Sqrt(1-y*y);
    var normal=new Vector3(d*Mathf.Cos(a),y,d*Mathf.Sin(a));
    var q=turn*Quaternion.FromToRotation(normal,Y);
    float z=-bit.Low(q)-bit.Low(Quaternion.AngleAxis(180,Vector3.right)*q);
    if(z<height){height=z;bit.settle=q;}
   }
   if(blade){
    Vector3 longAxis=(who.Tip-who.Hilt).normalized;
    var aim=(fw-.19f*camRt).normalized;
    bit.settle=Quaternion.LookRotation(Y,aim)*Quaternion.Inverse(Quaternion.LookRotation(who.fit.Sword.forward,longAxis));
   }
   bit.ground.y=who.room.Alt(bit.ground)+.003f-bit.Low(bit.settle);
   // Account for uneven terrain even under the sword and edges of the shield.
   float penetration=float.NegativeInfinity;
   foreach(var v in bit.vtx){
    var p=bit.ground+bit.settle*v;penetration=Mathf.Max(penetration,who.room.Alt(p)+.003f-p.y);
   }
   bit.ground+=Y*penetration;
   bit.restClearance=float.PositiveInfinity;
   foreach(var v in bit.vtx){var sample=bit.ground+bit.settle*v;bit.restClearance=Mathf.Min(bit.restClearance,sample.y-who.room.Alt(sample));}
   bit.spin=Vector3.Slerp(side,Vector3.up,R(n+2)*.54f);
   bit.drift=side*(.11f+.16f*R(n+3));
   bit.fall=17f+20f*Mathf.Sqrt(h)+R(n+5)*4;
   bit.delay=blade?3f:shield?5f:(1-h)*5f+R(n+6)*3;
   bit.order=blade?29:shield?26:shoulder?23:Mathf.Clamp(21*h+7*R(n+7),0,28);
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
   var soul=Hex(flame[who.P.fire]);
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
    if(rise){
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
     p.y=Mathf.Max(p.y,y);
    }
    b.pivot.SetPositionAndRotation(p,q);
    if(f>=246)joinGap=Mathf.Max(joinGap,(b.start-p).magnitude+Quaternion.Angle(q,Quaternion.identity));
    if(!b.draw.enabled)continue;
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
