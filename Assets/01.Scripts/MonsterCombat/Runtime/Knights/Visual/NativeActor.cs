using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using OZGL4.Monsters;
using U=UnityEngine.Object;
namespace OZGL4.Monsters.Knights.Visual {

/// One gameplay instance per slot. The actual character, its skinned mesh renderers and animation curves
/// are instances of the existing prefab assets. No substitute geometry is generated here.
public sealed partial class NativeActor:IDisposable {
 public readonly Studio room;
 readonly UmbralCast cast;
 public bool sceneTravel;
 public float castPower=>cast==null?0:cast.skillLive;
 public float Framing(Camera cam){
  float min=1000;
  void Pt(Vector3 pt){
   var v=cam.WorldToViewportPoint(pt);
   min=Mathf.Min(min,Mathf.Min(Mathf.Min(v.x,1-v.x)*cam.pixelWidth,Mathf.Min(v.y,1-v.y)*cam.pixelHeight));
  }
  if(fade<.992f){
   if(swordPhase<.99f){Pt(Point);Pt(Hilt);Pt(fit.Sword.position);}
   Pt(fit.Palm);Pt(fit.Wrist.position);Pt(rig[7].position);Pt(rig[3].position);
   Pt(rig[4].position);Pt(rig[8].position);Pt(cinder.transform.position);
   Pt(rig[21].position);Pt(rig[47].position);
   if(P.shieldSet!=0)for(int i=0;i<12;i++){float t=i*Mathf.PI/6f;Pt(fit.Shield.TransformPoint(new Vector3(Mathf.Cos(t),Mathf.Sin(t),0)*(.4f+P.shield*.0021f)));}
  }
  if(cast!=null&&sceneTravel)min=Mathf.Min(min,cast.margin);
  return min;
 }
 public bool effects=true;
 readonly SourceSet data;
 public readonly int id;
 public readonly GameObject hero;
 public readonly MonsterAppearance view;
 public readonly KnightVeilMotion veil;
 public readonly Transform[] rig;
 public readonly KnightFit fit;
 public readonly Dictionary<string,SkinnedMeshRenderer> skins;
 public readonly GameObject model;
 readonly KnightWardrobe wardrobe;
 readonly ChaSpellGlow glow;
 readonly KnightRegalia gear;
 readonly Dictionary<string,MeshRenderer> props;
 readonly Dictionary<string,Material[]> slotMats=new();
 readonly Dictionary<Renderer,Material[]> defaults=new();
 readonly List<Material> owned=new();
 readonly Mesh sample=new Mesh();
 readonly List<Vector3> vertices=new(20000);
 readonly Vector3[] rest,saveP;readonly Quaternion[] angles,saveQ;
 readonly Material cold;
 static Texture2D grain;
 readonly MeshRenderer cinder,shell;
 readonly Light lamp;
 readonly Vector3 restPos;
 readonly Quaternion restRot;
 readonly float actorScale,veilScale;
 public KnightProfile P;
 public Transform Face=>view.Facing;
 public readonly bool original;
 public float fade,frame,swordPhase,soleLow,elapsed;
 public Vector3 baseHere;
 public float attackSample,skillSample;
 public Vector3 Tip=>fit.Sword.TransformPoint(tipLocal);
 public Vector3 tipLocal;
 internal NativeActor(Studio studio,KnightProfile p,GameObject instance,KnightArsenal book,KnightSpec owner) {
  arsenal=book;spec=owner;
  p.Limit();room=studio;data=room.set;id=p.id;original=false;
  int source=(id-1)%6;
  hero=instance;
  // The spawner owns this object and its MonsterUnit. No secondary target or gameplay clock.
  hero.transform.localScale*=data.scale;
  view=hero.GetComponent<MonsterAppearance>();model=view.Model.gameObject;view.Model.enabled=false;
  model.transform.localScale=Vector3.one*(.89f*(spec.Elite?1.05f:1));
  Face.rotation=room.heading;baseHere=room.spot;
  restPos=Face.localPosition;restRot=Face.localRotation;
  veil=hero.GetComponent<KnightVeil>().motion;
  rig=veil.Bind(model.transform);
  if(rig==null||rig.Length!=67)throw new Exception("Rig paths missing");
  actorScale=Mathf.Abs(model.transform.lossyScale.y);veilScale=actorScale/veil.modelScale;
  rest=rig.Select(t=>t.localPosition).ToArray();angles=rig.Select(t=>t.localRotation).ToArray();
  saveP=new Vector3[rig.Length];saveQ=new Quaternion[rig.Length];
  skins=model.GetComponentsInChildren<SkinnedMeshRenderer>(true).ToDictionary(r=>r.name);
  Clip(data.Clip("Idle"),60);
  gear=Compose(source,p);
  fit=new KnightFit(rig,skins);
  wardrobe=new KnightWardrobe(gear,view);glow=new ChaSpellGlow(hero.transform);
  props=hero.GetComponentsInChildren<MeshRenderer>(true).Where(m=>m.name.EndsWith(" armor")).ToDictionary(m=>m.name.Replace(" armor",""));
  cinder=hero.GetComponentsInChildren<MeshRenderer>(true).First(t=>t.name=="Cinder");
  shell=hero.GetComponentsInChildren<MeshRenderer>(true).First(t=>t.name=="Gorget");
  lamp=hero.GetComponentsInChildren<Light>(true).FirstOrDefault(t=>t.name=="Collar light");
  cold=new Material(cinder.sharedMaterial);owned.Add(cold);cinder.sharedMaterial=cold;
  if(!original){
   cold.shader=data.cinder;
   if(!grain){
    grain=new Texture2D(1024,1024,TextureFormat.RGBA32,true,true){name="Cold forged metal",wrapMode=TextureWrapMode.Repeat,filterMode=FilterMode.Trilinear,anisoLevel=4};
    grain.SetPixelData(data.tile.bytes,0);grain.Apply(true,true);
   }
  }
  foreach(var r in hero.GetComponentsInChildren<Renderer>(true)){
   r.renderingLayerMask=129;
   if(r is SkinnedMeshRenderer s){s.updateWhenOffscreen=true;s.forceMatrixRecalculationPerRender=true;}
   if(r==cinder||r.name=="CHA Spell Glow")continue;
   defaults[r]=r.sharedMaterials;
  }
  Apply(p);
  PrepareMotion();
  if(!original)cast=new UmbralCast(this);
  Equip();
 }
 Mesh originalMail, fittedMail;
 // 정예의 겉판과 그 안에 가려진 몸통만 함께 맞춘다. 무기와 방패, 팔다리와 뼈의 길이는 그대로 둔다.
 void FitPlate(ref KnightRegalia.Piece plate){
  if(!spec.Elite)return;
  if(plate.socket=="paudron_L" || plate.socket=="paudron_R"){
   plate.scale*=id==4?.86f:.88f;
   return;
  }
  if(plate.socket!="spine" || !skins.TryGetValue("Knight",out var mail) || !mail.sharedMesh || !mail.sharedMesh.isReadable)return;
  int spine=Array.FindIndex(mail.bones,b=>b.name=="spine");
  if(spine<0)return;
  var joint=mail.bones[spine];
  var size=id switch {
   4=>new Vector3(.844f,.948f,.795f),
   5=>new Vector3(.797f,.927f,.747f),
   _=>new Vector3(.849f,.947f,.801f)
  };
  // 신체는 척추 뼈 기준, 흉갑은 캐릭터의 부모 기준이다. 둘을 같은 기준으로 옮긴 뒤 중심을 고정한다.
  var relative=plate.scale*(view.Facing.parent.lossyScale.x/joint.lossyScale.x);
  var pivot=plate.mesh.bounds.center;
  var center=plate.point+plate.rotation*Vector3.Scale(relative,pivot);
  plate.scale=Vector3.Scale(plate.scale,size);
  plate.point=center-plate.rotation*Vector3.Scale(Vector3.Scale(relative,size),pivot);

  originalMail=mail.sharedMesh;
  var local=Matrix4x4.TRS(center,plate.rotation,Vector3.one).inverse*originalMail.bindposes[spine];
  var inner=new Vector3(size.x-.085f,.985f,size.z-.078f);
  var fitMail=local.inverse*Matrix4x4.Scale(inner)*local;
  var vertices=originalMail.vertices;
  var weights=originalMail.boneWeights;
  for(int i=0;i<vertices.Length;i++)
   if(weights[i].boneIndex0==spine)vertices[i]=fitMail.MultiplyPoint3x4(vertices[i]);
  fittedMail=U.Instantiate(originalMail);
  fittedMail.vertices=vertices;
  mail.sharedMesh=fittedMail;
 }
 KnightRegalia Compose(int source,KnightProfile p){
  if(original)return U.Instantiate(data.sets[source]);
  int SetIndex(int bank)=>bank==0?source:bank+2;
  var kit=FittedKit(data.sets[SetIndex(p.bodySet)],p.bodySet!=0);
  var selected=new List<KnightRegalia.Piece>();
  void Add(int bank,params string[] slots){
   if(bank==0)return;
   var asset=data.sets[SetIndex(bank)];
   foreach(var k in asset.pieces.Where(x=>slots.Contains(x.socket))){
    var part=k;part.scale*=.757275f*actorScale/(asset.scale*data.scale*.89f);
    FitPlate(ref part);
    selected.Add(part);
   }
  }
  // The source piece.scale is relative to the outer parent; use the base body's ratio, once.
  Add(p.bodySet,"spine");Add(p.padSet,"paudron_L","paudron_R");
  if(p.shieldSet==2)Add(1,"L_weapon");
  kit.scale=data.sets[0].scale*actorScale/(data.scale*.89f);kit.hidden=Array.Empty<string>();kit.pieces=selected.ToArray();
  kit.tint=Color.white;kit.embers=null;kit.wake=null;kit.seal=null;
  if(p.bodySet==0)kit.stride=0;
  return kit;
 }
 static readonly string[] metal={"Knight Metal","Knight Metal Leather","Knight Dark Metal","Knight Old Metal Leather","Knight Death Metal Leather"};
 static readonly string[] tint={"","A2ADBA","BBB1A4","94AFC4","A7B4BF","ADB0B8","C0AF96","A6A8AE"};
 static readonly string[] flame={"","FAA861","FFA54D","FFBC79","F2A563","FFB562","FF9944","FBB064"};
 static Color Hex(string s){ColorUtility.TryParseHtmlString("#"+s,out Color c);return c;}
 public void Apply(KnightProfile p){
  P=p.Copy();P.Limit();System.Array.Clear(cutPose,0,cutPose.Length);
  if(!original)fit.Shapes(P);
  foreach(var r in defaults.Keys){
   if(!slotMats.TryGetValue(r.name,out var list)){
    list=defaults[r].Select(s=>{
      if(!s)return null;
      var m=new Material(s);owned.Add(m);return m;
    }).ToArray();
    slotMats.Add(r.name,list);r.sharedMaterials=list;
   }
   bool plain=r is SkinnedMeshRenderer&&r.name!="Shield"&&r.name!="Sword";
   bool blade=r.name=="Sword"||r.name=="R_weapon";bool plate=r.name=="Shield"||r.name=="L_weapon";
   for(int i=0;i<list.Length;i++){
    var m=list[i];var sample=defaults[r][i];if(!m||!sample||!sample.HasProperty("_BaseColor"))continue;
    bool metalPart=plain||blade||plate;
    if(plain&&!original)sample=data.steel.First(s=>s.name==metal[P.steel]);
    if(plate&&!original&&r is SkinnedMeshRenderer)sample=data.steel.First(s=>s.name==(id==4?"Shield_4":"Shield_3"));
    if(blade&&!original&&r is SkinnedMeshRenderer)sample=data.steel.First(s=>s.name=="Sword_3");
    m.shader=sample.shader;m.CopyPropertiesFromMaterial(sample);
    if(!original){
     m.shader=data.iron;
     m.renderQueue=2000;
     var tone=Color.Lerp(new Color(.78f,.85f,.96f),Hex(tint[P.fire]),plate?.55f:.27f);
     m.SetColor("_Alloy",tone);
     var srcTint=sample.GetColor("_BaseColor");srcTint.a=1;
     if(!metalPart){
      var tex=sample.GetTexture("_BaseMap");
      if(!tex&&srcTint.maxColorComponent>.96f&&Mathf.Min(srcTint.r,Mathf.Min(srcTint.g,srcTint.b))>.9f)srcTint=new Color(.41f,.46f,.53f,1);
      m.SetColor("_BaseColor",srcTint);
     }else m.SetColor("_BaseColor",Color.white);
     m.SetFloat("_Metallic",.62f);m.SetFloat("_Smoothness",P.polish*.01f);
     m.SetTexture("_GrainMap",grain);
     m.SetVector("_Panel",new Vector4(blade?1:0,plate?1:0,plain?1:0,metalPart?0:1));
     if(arsenal && r.name=="Sword")m.SetVector("_Inlay",Inlay(Weapon.Sword));
     float exposure=P.shade*.01f*(plain?.77f:blade?1.03f:plate?.85f:r==shell?.64f:.78f);
     m.SetVector("_Wear",new Vector4(P.polish*.01f,1+P.breadth*.00925f,exposure,P.accent*.01f));
     m.SetVector("_Craft",new Vector4(id,r.name=="Knight"&&P.bodySet==0?1:0,P.bodySet,P.fire));
     m.SetFloat("_Visibility",1);m.SetFloat("_Phase",0);
    }
   }
  }
  if(!original)cold.SetFloat("_Soul",P.fire);
  if(!original&&lamp)lamp.color=Hex(flame[P.fire]);
  FindTip();
 }
 void FindTip(){
  var blade=skins["Sword"];
  blade.BakeMesh(sample,false);sample.GetVertices(vertices);
  Vector3 max=Vector3.zero;
  foreach(var pt in vertices){
   var local=fit.Sword.InverseTransformPoint(blade.transform.position+blade.transform.rotation*pt);
   if(local.y>max.y)max=local;
  }
  if(!original)max.x*=1+P.breadth*.00925f;
  tipLocal=max;
 }
 // Pose history is sampled from this actor, not the previous draw call.
 // Scrubbing from a distant frame and sequential playback yield the same trail.
 public struct CutPose {public Vector3 grip,tip,edge;public bool valid;}
 public readonly CutPose[] cutPose=new CutPose[448];
 bool cutTravel;
 Vector2 cutOrigin;
 public int Contact13(int f){
  if(f<210)return id==7?(f<124?112:138):126;
  return id==5?346:id==7?316:-99;
 }
 public bool Cutting13=>!original&&soulFrame<0&&test==0;
 public void Frame(float f){
  if(arsenal&&test==0){Present(f);return;}
  int ix=Mathf.Clamp(Mathf.RoundToInt(f),0,447);
  int hit=Contact13(ix);
  if(Cutting13&&effects&&ix>=hit-12&&ix<hit+19){
   var at=new Vector2(baseHere.x,baseHere.z);
   if(at!=cutOrigin||sceneTravel!=cutTravel){
    System.Array.Clear(cutPose,0,cutPose.Length);
    cutOrigin=at;cutTravel=sceneTravel;
   }
   for(int i=Mathf.Min(ix-4,hit-1);i<ix;i++){
    if(cutPose[i].valid)continue;
    Sample13(i);Capture13(i);
   }
   Sample13(f);Capture13(ix);
  }else Sample13(f);
  Refresh(f);
  RefreshCameraFx();
 }
 void Capture13(int frameIndex){
  cutPose[frameIndex]=new CutPose{grip=Hilt,tip=Tip,edge=fit.Sword.right,valid=true};
 }
 void Sample13(float f){
  frame=f;fade=0;swordPhase=0;
  // The gameplay root and selection collider stay in their assigned slot.
  Face.SetLocalPositionAndRotation(restPos,restRot);
  for(int i=0;i<rig.Length;i++)rig[i].SetLocalPositionAndRotation(rest[i],angles[i]);
  EvaluatePose(StrikeClock(f));
  // Unity 6000.3.30f1 incl. original Shield scale 25. BakeMesh(false) returns scaled offsets.
  var body=skins["Knight"];body.BakeMesh(sample,false);sample.GetVertices(vertices);
  Vector3 down=Quaternion.Inverse(body.transform.rotation)*Vector3.up;
  float height=100;
  foreach(var pos in vertices)height=Mathf.Min(height,Vector3.Dot(down,pos));
  float bottom=body.transform.position.y+height;
  if(sceneTravel){var sampleAt=(rig[3].position+rig[7].position)*.5f;baseHere.y=room.Alt(sampleAt);}
  Face.position+=Vector3.up*(baseHere.y-bottom);soleLow=body.transform.position.y+height-baseHere.y;
 }
 public void RefreshCameraFx(){
  cast?.Draw(room.cam,arsenal && test==0 ? Mathf.FloorToInt(frame) : Mathf.RoundToInt(frame),effects);
 }
 void Refresh(float f){
  float visible=1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(.03f,.36f,fade));
  var hip=rig[0].position;
  var root=new Vector4(hip.x,baseHere.y,hip.z,(attackSample<83?attackSample:attackSample-83)<=21?1:-1);
  if(arsenal && test==0 && soulFrame<0 && take!=null && take.reach>0){
   root.w=1;
   visible=1-.25f*fade;
  }
  var space=new Vector4(Face.forward.x,Face.forward.z,1/veilScale,0);
  glow.Begin();
  int drape=cape!=null ? cape.Sample(this) : attackSample>=0 ? Mathf.RoundToInt(attackSample)+38 : 0;
  wardrobe.Refresh(fade,root,space,drape,f+14,visible,glow);
  if(original)glow.EndFrame();else glow.Clear();
  if(!original){
   if(lamp)lamp.intensity*=.45f*P.spirit*.01f;
   cold.SetFloat("_Fade",visible*P.spirit*.01f);
   cold.SetVector("_Lift",new Vector4(-.08f,.14f,.015f*Mathf.Sin(f*.092f),.011f*Mathf.Cos(f*.13f)));
   foreach(var item in props){
    var t=item.Value.transform;
    bool left=item.Key=="paudron_R";
    bool pad=item.Key=="paudron_L"||left;
    bool shield=item.Key=="L_weapon";
    if(!pad&&!shield)continue;
    var bind=gear.pieces.First(x=>x.socket==item.Key);
    var pivot=pad?item.Value.GetComponent<MeshFilter>().sharedMesh.bounds.center:data.shieldBar;
    var factor=pad?1+(left?P.plateL:P.plateR)*.0026f:1+P.shield*.0042f;
    t.localScale=bind.scale;
    var a=shield?fit.Palm:t.TransformPoint(pivot);
    t.localScale=pad?bind.scale*factor:Vector3.Scale(bind.scale,new Vector3(1+P.depth*.0007f,factor,factor));
    t.position+=a-t.TransformPoint(pivot)+(pad?Face.up*(P.offset*.001f*actorScale):Vector3.zero);
    if(pad)item.Value.enabled=(P.cover&(left?1:2))!=0;
   }
  }
  foreach(var kv in slotMats)foreach(var m in kv.Value){
   if(!m||!m.HasProperty("_BaseColor"))continue;
   if(!original){
    if(m.shader!=data.iron)continue;
    var energy=(arsenal?UmbralCast.OathBlue:Hex(flame[P.fire]))*(.45f+.3f*light);
    m.SetVector("_Flare",new Vector4(energy.r,energy.g,energy.b,.029f+.047f*skillForce));
    m.SetVector("_Source",cinder.transform.position);
    if(kv.Key=="Sword"){
     m.SetMatrix("_GripInverse",fit.Sword.worldToLocalMatrix);
     m.SetMatrix("_GripLocal",fit.Sword.localToWorldMatrix);
     m.SetFloat("_Visibility",1-swordPhase);
    }
   }
   if(fade>0||!original){
    if(original&&m.shader!=veil.dissolve)m.shader=veil.dissolve;
    m.SetFloat("_Phase",fade);m.SetVector("_Root",root);m.SetVector("_VeilSpace",space);
    m.SetColor("_Vein",original?new Color(.46f,.49f,1.07f):arsenal?UmbralCast.OathBlue:Hex(flame[P.fire])*1.15f);
   }
  }
  if(fade<=0&&wasFading&&original)Apply(P);
  wasFading=fade>0;
  if(!original&&P.shieldSet==2&&props.TryGetValue("L_weapon",out var actual)&&fade<.996f)
   fit.shieldError=Vector3.Distance(actual.transform.TransformPoint(data.shieldBar),fit.Palm);
  if(!original)skins["Sword"].forceRenderingOff=carried||swordPhase>.999f;
  if(arsenal)Hearth(visible);
 }
 bool wasFading;
 public void Reflect(Vector3 at,Color color,float energy){
  foreach(var list in slotMats.Values)foreach(var m in list)if(m&&m.shader==data.iron){
    m.SetVector("_Source",at);
    m.SetVector("_Flare",new Vector4(color.r,color.g,color.b,.31f*energy));
  }
 }
 bool disposed;
 public void Dispose(){
  if(disposed)return;
  disposed=true;
  wreck?.Dispose();cast?.Dispose();fit.Dispose();
  if(fittedMail){
   if(skins["Knight"] && skins["Knight"].sharedMesh==fittedMail)skins["Knight"].sharedMesh=originalMail;
   Studio.Cleanup(fittedMail);
  }
  if(Application.isPlaying){wardrobe.Dispose();glow.Dispose();}
  foreach(var m in owned)Studio.Cleanup(m);
  Studio.Cleanup(sample);Studio.Cleanup(gear);
 }
}
}
