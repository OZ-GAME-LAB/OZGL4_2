using UnityEngine;
using UnityEngine.Rendering;
using System.IO;
using System.Linq;
namespace OZGL4.Monsters.Knights.Visual {
// Effects are a separate transparent draw. The armour and the rig remain native Unity skins.
sealed partial class UmbralCast : System.IDisposable {
 const int Grad=0,Cloud=1,Plume=2,Iris=3,Wheel=4,Seal=5,Mana=6,Halo=7,Crest=8,Flash=9,Star=10,Heal=11,Ember=12,Wake=13,Glint=14,Shard=15,Diadem=16,Banner=17,Burst=18,Horns=19,Fall=20,Stars=21,Fog=22,Revenant=23,Veil=24;
 static readonly string[] labels={"","tele67","tele136","urp1288","urp178","arpg1132","arpg3868","arpg2678","arpg2369","urp1506","arpg1764","arpg3389","urp1731","urp1182","tele102","urp3233","arpg4111","arpg3363","arpg1593","arpg1857","arpg3356","arpg4280","arpg631","arpg2516","arpg2772"};
 static readonly Color cyan=new Color(.481f,.059f,1.085f),blue=new Color(.165f,.047f,.71f),ice=new Color(.68f,.485f,1.18f),warm=new Color(.799f,.321f,.055f),silver=new Color(.51f,.748f,1.07f),jade=new Color(.019f,.527f,.453f),mint=new Color(.12f,1.055f,.728f),ivory=new Color(.468f,.754f,.987f);
 static readonly Color garnet10=new Color(1.19f,.18f,.31f), frost10=new Color(.095f,.434f,.932f), deep10=new Color(.064f,.137f,.814f);
 static Color Ember10(int role){
  switch(role){
   case 1:return frost10;
   case 2:return cyan;
   case 3:return mint;
   case 4:return new Color(.15f,.31f,.94f);
   case 5:return new Color(.31f,.17f,1.085f);
   case 6:return garnet10;
   default:return new Color(.523f,.199f,.965f);
  }
 }
 static Material[] materials;
 static void Setup(SourceSet set){
  if(materials!=null)return;
  var sh=set.aura;
  using var buffer=new BinaryReader(new MemoryStream(set.effects.bytes));
  if(!sh||!sh.isSupported)throw new System.Exception("Lumen shader missing");
  materials=new Material[labels.Length];
  for(int k=0;k<labels.Length;k++){
   var m=materials[k]=new Material(sh){name="Knight motion "+labels[k]};
   // Apply the occluding smoke and void first, keeping the narrow, lit contours in front.
   m.renderQueue=k==Fog?3022:k==Cloud||k==Veil?3023:k==Mana||k==Revenant?3024:3026;
   if(k==0)continue;
   var tex=new Texture2D(2,2,TextureFormat.RGBA32,false,true);
   int count=buffer.ReadInt32();if(count==0){Studio.Cleanup(tex);continue;}
   var png=buffer.ReadBytes(count);
   if(!ImageConversion.LoadImage(tex,png,true))throw new System.Exception("Mask "+labels[k]);
   int s=Mathf.Min(tex.width,k==Fog?1024:512);
   var rt=RenderTexture.GetTemporary(s,s,0,RenderTextureFormat.ARGB32,RenderTextureReadWrite.Linear);
   var old=RenderTexture.active;
   Graphics.Blit(tex,rt);
   var fitted=new Texture2D(s,s,TextureFormat.RGBA32,true,true){name=labels[k]};
   RenderTexture.active=rt;fitted.ReadPixels(new Rect(0,0,s,s),0,0,false);
   RenderTexture.active=old;RenderTexture.ReleaseTemporary(rt);Studio.Cleanup(tex);
   var pixels=fitted.GetPixels32();int bright=0,lo=255;
   for(int j=0;j<pixels.Length;j++){
    byte mask=(k==Fog||k==Horns)?pixels[j].a:k==Mana||k==Veil?pixels[j].b:k==Burst?pixels[j].g:pixels[j].r;
    if(mask>bright)bright=mask;if(mask<lo)lo=mask;
   }
   if(bright-lo<40)throw new System.Exception("Empty mask "+labels[k]+" "+lo+" "+bright);
   fitted.wrapMode=k==Plume||k==Cloud||k==Iris?TextureWrapMode.Repeat:TextureWrapMode.Clamp;
   fitted.filterMode=FilterMode.Trilinear;fitted.anisoLevel=2;
   fitted.Apply(true,true);m.SetTexture("_Mask8",fitted);
  }
 }
 readonly Mesh m;
 readonly MeshRenderer draw;
 readonly NativeActor unit;
 readonly System.Collections.Generic.List<Vector3> xyz=new();
 readonly System.Collections.Generic.List<Vector4> uv=new(),aux=new();
 readonly System.Collections.Generic.List<Color> cols=new();
 readonly System.Collections.Generic.List<int>[] tri;
 readonly System.Collections.Generic.List<Material> active=new();
 readonly int[] used;
 Vector3 up,side,facing,front,axis,fire,bounce;
 int f;
 Color reflected; float strength,reach;
 Camera cam;
 public float margin; public string name;public float skillLive;public Vector3 attach;
 public UmbralCast(NativeActor owner){
  Setup(owner.room.set);unit=owner;
  var effect=new GameObject("Knight VFX",typeof(MeshFilter),typeof(MeshRenderer));effect.transform.SetParent(owner.hero.transform,false);
  draw=effect.GetComponent<MeshRenderer>();draw.receiveShadows=false;draw.shadowCastingMode=ShadowCastingMode.Off;
  draw.lightProbeUsage=LightProbeUsage.Off;draw.reflectionProbeUsage=ReflectionProbeUsage.Off;
  m=new Mesh{name="Timed sigils and strokes",indexFormat=IndexFormat.UInt32};m.MarkDynamic();
  effect.GetComponent<MeshFilter>().sharedMesh=m;
  tri=labels.Select(x=>new System.Collections.Generic.List<int>()).ToArray();
  used=new int[labels.Length];
  if(owner.arsenal && owner.arsenal.trail)EquipLight(owner.arsenal);
 }
 static float E(float v,float a,float b){var s=Mathf.Clamp01((v-a)/(b-a));return s*s*(3-2*s);}
 float On(float a,float b,float c,float d)=>E(f,a,b)*E(f,d,c);
 static float U(float age,float length)=>Mathf.Clamp01(age/length);
 static float R(int x)=>Mathf.Repeat(Mathf.Sin(x*73.3194f+1.553f)*913.427f,1);
 static float S(float x)=>Mathf.Sin(x);
 static float C(float x)=>Mathf.Cos(x);
 Vector3 Arc(float v)=>side*C(v)+up*S(v);
 Vector3 OnFloor(Vector3 p){p.y=unit.room.Alt(p);return p;}
 static Vector3 B(Vector3 a,Vector3 b,Vector3 c,float t)=>Vector3.Lerp(Vector3.Lerp(a,b,t),Vector3.Lerp(b,c,t),t);
 void Reflect(Vector3 centre,Color col,float energy,float fall){
  if(energy<=strength)return;
  bounce=centre;reflected=col;strength=energy;reach=fall;
 }
 void Keep(Vector3 p){
  var v=cam.WorldToViewportPoint(p);
  margin=Mathf.Min(margin,Mathf.Min(Mathf.Min(v.x,1-v.x)*cam.pixelWidth,Mathf.Min(v.y,1-v.y)*cam.pixelHeight));
 }
 void V(Vector3 p,float x,float y,int mode,Color c,float amount){
  xyz.Add(unit.hero.transform.InverseTransformPoint(p));
  c.a=amount;cols.Add(c);uv.Add(new Vector4(x,y,mode,f));aux.Add(Vector4.zero);
 }
 void Quad(int k,int n){
  var a=tri[k];a.Add(n);a.Add(n+1);a.Add(n+2);a.Add(n+2);a.Add(n+3);a.Add(n);
  used[k]++;
 }
 void Card(int k,int mode,Vector3 p,Vector3 a,Vector3 b,Color c,float amp,float phi=0){
  if(amp<.0007f)return;
  var d=.5f*(a*C(phi)+b*S(phi));var e=.5f*(b*C(phi)-a*S(phi));
  var i=xyz.Count;
  V(p-d-e,0,0,mode,c,amp);V(p+d-e,1,0,mode,c,amp);V(p+d+e,1,1,mode,c,amp);V(p-d+e,0,1,mode,c,amp);Quad(k,i);
  if(amp>.028f){Keep(p);Keep(p+d*.74f);Keep(p-d*.74f);Keep(p+e*.74f);Keep(p-e*.74f);}
 }
 void Sprite(int k,int mode,Vector3 p,float size,Color c,float amp,float a=0){Card(k,mode,p,side*size,up*size,c,amp,a);}
 void Soft(Vector3 p,float size,Color c,float v){Sprite(Grad,0,p,size,c,v);}
 void Strip(int mask,int mode,Vector3 a,Vector3 b,float left,float right,Color c,float power,float hr=1,float tail=1,float s=0,float t=1){
  if(power<=0||left+right<.00001f)return;
  Vector3 h=Vector3.Cross(facing,b-a).normalized*.5f;
  if(h.sqrMagnitude<.001f)return;
  int n=xyz.Count;
  V(a-left*h,s,0,mode,c,power*hr);V(b-right*h,t,0,mode,c,power*tail);
  V(b+right*h,t,1,mode,c,power*tail);V(a+left*h,s,1,mode,c,power*hr);
  Quad(mask,n);
  if(power*Mathf.Max(hr,tail)>.06f){Keep(a);Keep(b);}
 }
 void Gleam(Vector3 p,float span,Color c,float strength,float turn=0){
  Sprite(Star,1,p,span,c,strength,turn);
  Soft(p,span*.72f,c,strength*.13f);
 }
 // A tapered secondary filament. No full ring is drawn over a chest or face.
 void Wisp(Vector3 a,Vector3 mid,Vector3 end,Color tone,float power,float width,float from,float to){
  if(power<.004f||to-from<.002f)return;
  int count=18;
  Vector3 last=a;float v=0;
  for(int j=0;j<=count;j++){
   float d=j/(float)count,x=Mathf.Lerp(from,to,d);
   var p=B(a,mid,end,x);
   float intensity=E(d,0,.42f)*E(d,1,.77f);
   if(j>0)Strip(Cloud,3,last,p,width*(.28f+v),width*(.28f+intensity),tone,power,v,intensity,d-1f/count,d);
   v=intensity;last=p;
  }
 }
 void GroundSeal(Vector3 centre,int key,Color color,float size,float turn,float alpha){
  if(alpha<.001f)return;
  // Follow each terrain sample so detail on the low side of the projected circle stays attached.
  const int M=14;
  Vector3 x=(axis*C(turn)+front*S(turn))*size, z=(front*C(turn)-axis*S(turn))*size;
  int n=xyz.Count;
  for(int row=0;row<=M;row++)for(int col=0;col<=M;col++){
   var u=col/(float)M;var v=row/(float)M;
   var p=OnFloor(centre+(u-.5f)*x+(v-.5f)*z)+Vector3.up*.018f;
   V(p,u,v,1,color,alpha);
   if(row==M||col==M)continue;
   int k=n+row*(M+1)+col;
   var ar=tri[key];ar.Add(k);ar.Add(k+1);ar.Add(k+M+2);ar.Add(k+M+2);ar.Add(k+M+1);ar.Add(k);used[key]++;
   if((row==M/2||col==M/2)&&alpha>.025f)Keep(p);
  }
 }
 Vector3 HandAnchor()=>unit.SpellPoint;
 void Miasma(Vector3 p,float size,Color tone,float amount,float seed,bool rise=true){
  if(amount<.003f)return;
  for(int j=0;j<3;j++){
   float t=Mathf.Repeat(f*.019f+.33333f*j+seed,1);
   var offset=Arc(t*2.74f+j*2.094f+seed*2.39f)*(.165f*size*t);
   var q=p+offset+up*(rise?(.48f*t-.14f)*size:0)+facing*.011f;
   float span=size*(.48f+t*.76f);
   int k=xyz.Count;
   Card(Fog,14,q,side*span,up*span*1.27f,tone,amount*E(t,0,.21f)*E(t,1,.54f),j*1.476f+t*.7f);
   for(;k<xyz.Count;k++){var a=uv[k];a.w=Mathf.Lerp(.26f,74f,t);uv[k]=a;}
  }
 }
 void Thread10(Vector3 a,Vector3 b,Vector3 c,float t0,float t1,float width,Color tone,float amount){
  if(amount<.004f||t1-t0<.003f)return;
  int count=19;
  Vector3 last=B(a,b,c,t0);float prev=0;
  for(int j=1;j<=count;j++){
   float v=j/(float)count,t=Mathf.Lerp(t0,t1,v);
   Vector3 here=B(a,b,c,t);
   var mask=E(v,0,.32f)*E(v,1,.9f);
   Strip(Veil,17,last,here,width*(1-.25f*v),width*(1-.24f*v),tone,amount,prev,mask,(j-1)/(float)count,v);
   last=here;prev=mask;
  }
 }
 void Arcane(){
  var amount=On(270,296,333,357);
  if(amount<.0001f)return;
  var focus=On(287,309,325,347);var surge=On(317,328,331,345);
  float u=E(f,272,326);
  var p=HandAnchor();attach=p;skillLive=amount;name="orb";
  float size=(.11f+.21f*focus+.053f*surge+.01f*S(.27f*f))*Mathf.Sqrt(amount);
  float spin=f*.021f;
  // Two counter-rotating strata, just above the knuckles.
  Miasma(p,.83f,blue,.557f*amount,.06f);
  Sprite(Cloud,12,p,size*1.46f,cyan,amount,spin);
  Sprite(Mana,19,p,size*1.37f,ice,amount*.36f,spin);
  Sprite(Iris,9,p,size*1.265f,cyan,amount*.78f,-spin*1.7f);
  Sprite(Fall,16,p+facing*.003f,size*1.56f,ice,.73f*amount,-spin);
  Soft(p,size*3.9f,blue,.054f*amount);
  Sprite(Burst,13,p+up*size*.013f,size*.95f,ice,.58f*amount,-.391f);
  var plane=up*(.48f+.10f*C(spin*1.87f))-front*.505f+side*(.11f*S(spin*1.19f));
  float wheel=(.607f+.193f*focus-.12f*surge)*(.72f+.28f*amount);
  Card(Wheel,1,p,side*wheel,plane*wheel,cyan,.44f*amount,-spin*.69f);
  Sprite(Halo,18,p,.788f+.2f*(1-u),cyan,.412f*amount,-spin*2);
  Card(Flash,8,p,side*(1.6f+.45f*surge),up*(.89f+.22f*surge),ice,amount*(.097f+.145f*surge),.19f);
  for(int j=0;j<3;j++){
   float t=spin*(1.46f+.13f*j)+j*2.0944f;
   var h=p+Arc(t)*(.45f-.13f*u);
   var q=p+Arc(t+1.02f)*(.36f-.08f*u);
   Wisp(h,q,p+Arc(t+1.89f)*size*.34f,j==1?ice:cyan,.49f*amount,.039f,0,1);
  }
  for(int j=0;j<21;j++){
   float t=Mathf.Repeat((f-269f)/34f+R(j+10),1),a=j*2.3999f+t*2.75f+spin;
   var h=p+Arc(a)*(.12f+.56f*(1-t)*(.64f+.44f*R(13+j)))-up*(.2f*(1-t));
   float d=E(t,0,.28f)*E(t,1,.77f)*amount;
   Soft(h,.046f+.052f*R(24+j),j%3==0?ice:cyan,d*.89f);
   if(j%5==0)Gleam(h,.104f,ice,d*.54f,a);
  }
  // Draw two different breaths of mana from the front into the open hand. The right hand keeps its grip.
  for(int j=0;j<2;j++){
   float t=U(f-297-8*j,27+j*2);
   if(t<=.0f||t>=1)continue;
   float power=E(t,0,.245f)*E(t,1,.887f);
   float approach=t*t*(2-t);
   var dest=p+facing*.084f-side*.023f+up*(j==0?.015f:-.028f);
   var distant=unit.rig[0].position+side*(1.678f-.31f*j)+up*(-.206f-.36f*j)+facing*.66f;
   var mid=Vector3.Lerp(distant,dest,.56f)+up*(j==0?.22f:-.33f)+facing*.41f+side*.18f;
   var pos=B(distant,mid,dest,approach);
   Wisp(distant,mid,dest,j==0?cyan:ice,power*(j==0?.54f:.34f),j==0?.073f:.043f,Mathf.Max(0,approach-.57f),approach);
   Thread10(distant,mid,dest,Mathf.Max(0,approach-.67f),approach,.275f,j==0?cyan:ice,power*.931f);
   Sprite(Revenant,15,pos,.244f-.037f*j,cyan,power*.86f,3.04f+.64f*j);
   Soft(pos,.185f-.031f*j,cyan,power*.58f);
   Soft(pos,.068f,ice,power*.95f);
   for(int i=0;i<5;i++){
    float delay=(.07f+.075f*i)*t;
    var v=B(distant,mid,dest,Mathf.Max(0,approach-delay));
    v+=Arc(i*2.43f+t*2.54f)*(.042f+.009f*i);
    Soft(v,.041f+.032f*R(i+71),i==3?ice:cyan,power*(1-delay)*.76f);
   }
  }
  Sprite(Fall,16,p,size*1.72f,ice,.405f*amount,spin*2.08f);
  Card(Glint,1,p,side*(.61f+.43f*surge),up*.263f,ice,.55f*surge,-.09f);
  float break9=On(331,334,337,354);
  Sprite(Shard,1,p,.55f+.46f*E(f,332,354),cyan,.58f*break9,-spin*.69f);
  Reflect(p,cyan,amount*(.57f+.45f*surge),.93f);
 }

 void Restore(){
  if(f<251||f>=393)return;
  float opening=On(254,293,316,345),vow=On(284,307,314,333),outgoing=On(310,314,317,335);
  Vector3 p=HandAnchor();attach=p;name="restore";skillLive=opening;
  Color tint=Color.Lerp(jade,mint,vow);
  if(opening>.0001f){
   float spin=(f-287)*.0128f;
   float diameter=.346f+.246f*vow+.079f*outgoing;
   var anchor=p+up*(.042f+.013f*C(.155f*f));
   var plane=up*.83f+front*.18f;
   // A trapped soul rises out of a broken inscription, then follows the actual recipient.
   Miasma(anchor,.88f,jade,.67f*opening,.288f);
   Sprite(Cloud,12,anchor,diameter*.561f,jade,opening*.872f,-.246f-spin);
   Sprite(Horns,6,anchor,diameter*.981f,mint,.42f*opening,-.34f-spin);
   Card(Seal,18,anchor,side*diameter,plane*diameter,tint,.55f*opening,.745f+spin*.29f);
   Sprite(Ember,8,anchor,.99f,mint,.226f*opening,-spin);
   Sprite(Heal,18,anchor,.236f+.064f*outgoing,mint,.946f*vow);
   Soft(anchor,.083f+.041f*vow,mint,.184f*opening);
   Soft(anchor,.74f+.26f*vow,jade,.141f*opening);
   Card(Plume,5,p+up*.143f,side*.375f,up*.68f,mint,.33f*opening);
   for(int q=0;q<3;q++){
    float k=q*2.0944f+spin*2.35f;var away=side*C(k)+front*S(k);
    Wisp(p-up*.24f+away*.23f,p+away*.29f+up*.065f,anchor+up*.25f-away*.15f,q==1?ivory:jade,opening*.46f,.045f,0,1);
   }
   // Slow, upward drift on release. Offset from the eyes and the fire instead of an all-screen wash.
   for(int j=0;j<17;j++){
    float t=Mathf.Repeat(R(j*7+9)+(f-254)*(.022f+.007f*R(j)),1);
    Vector3 spot=anchor+up*(.88f*t-.28f)+side*(S(j*7.44f+t*.7f)*(.082f+.27f*t))+facing*(.11f*C(j+t));
    float power=opening*E(t,0,.24f)*E(t,1,.67f);
    Color c=j%3==0?ivory:mint;
    if(j%5==0)Gleam(spot,.125f+.083f*R(j+3),c,power*.96f,.14f);
    else Soft(spot,.039f+.052f*R(j+8),c,power*.97f);
   }
   Reflect(anchor,tint,opening*.63f+outgoing*.18f,1.03f);
  }
 }
 void Guard(){
  if(unit.P.shieldSet==0)return;
  float w=On(255,283,305,347);
  if(w<.001f)return;
  name="guard";skillLive=w;
  var local=unit.fit.Shield;
  var p=local.TransformPoint(new Vector3(0,0,unit.P.shieldSet==2?.152f:.121f+.0008f*unit.P.depth));
  var rt=local.right;
  var v=local.up;
  float response=unit.id==4 ? On(269,274,276,284)+On(289,294,296,304) : On(288,293,295,310);
  attach=p;
  var span=.44f+.105f*response;
  Card(Crest,18,p,rt*span*1.56f,v*span*1.56f,frost10,w*(.52f+.62f*response),.1f);
  Card(Banner,18,p,rt*span,v*span,silver,w*(.53f+.46f*response),-.087f);
  Miasma(p,.74f,deep10,w*.32f+.33f*response,.68f,false);
  Soft(p,.48f,frost10,.19f*w+.16f*response);
  Gleam(p,.53f,ivory,.425f*response,.21f);
  for(int i=0;i<5;i++){
   float t=U(f-292-1.8f*i,13);
   var start=p+v*(.17f+.18f*R(i))+rt*(.52f*R(i+15)-.26f);
   var end=start+(rt*(R(i)*.4f-.2f)+up*(.11f+.25f*R(i+51)))*t-Vector3.up*.12f*t*t;
   Strip(Grad,4,Vector3.Lerp(start,end,.64f),end,.004f,.019f,ivory,(1-t)*response);
  }
  Card(Shard,1,p,rt*.76f,v*.79f,silver,.78f*response,-.18f);
  Card(Glint,1,p,rt*.87f,v*.28f,silver,.89f*response,-.16f);
  Reflect(p,frost10,w*.13f+.35f*response,.73f);
 }
 void TakeGold(){
  var amount=On(322,341,350,362);
  if(amount<=.001f)return;
  name="gold";skillLive=amount;
  // The right hand never releases the hilt. Gold converges at the guard.
  var p=unit.fit.Sword.TransformPoint(new Vector3(0,.511f,0))+facing*.059f;
  var line=(unit.Tip-p).normalized;
  Strip(Grad,4,p+line*.58f,p,.01f,.036f,warm,.54f*amount,.015f,.95f);
  attach=p;
  Miasma(p,.54f,deep10,amount*.65f,.85f);
  Sprite(Cloud,12,p,.331f,deep10,amount*.76f,.142f*f);
  for(int n=0;n<13;n++){
   float age=U(f-321-16*R(82+n),17+6*R(41+n));
   float a=n*2.4f+age*1.3f;
   var curve=front*.61f-side*(.61f+.23f*R(n+694))+up*(.23f*S(a)+.064f)+side*.12f*C(a);
   var start=p+curve*(1-age*age)+up*(.33f*S(Mathf.PI*age));
   var x=side*C(a)+up*S(a);var y=Vector3.Cross(facing,x);
   float amp=E(age,0,.18f)*E(age,1,.89f)*amount;
   var dot=Color.Lerp(warm,ivory,R(n+14)*.65f);
   if(n%3==0){
    Card(Crest,11,start,x*.094f,y*(.015f+.074f*Mathf.Abs(C(a*4.1f))),warm,amp*.94f);
    Soft(start,.174f,warm,amp*.29f);
   }else Card(Grad,0,start,x*.088f,y*(.015f+.064f*Mathf.Abs(C(a*4.1f))),dot,amp*1.41f);
   Strip(Grad,4,start+curve.normalized*.098f+up*.048f,start,.002f,.022f,dot,amp*.76f);
  }
  Gleam(p,.37f,warm,.84f*amount,.28f);
  Soft(p,.47f,warm,.28f*amount);
  Reflect(p,warm,amount*.47f,.84f);
 }
 // The same binding glyph appears once at the issuing blade, then at the receiver.
 void Edgelight(Vector3 grip,Vector3 tip,float t,float p,Color main,float span=1f){
  var blade=(tip-grip).normalized;
  var cross=Vector3.Cross(facing,blade).normalized;
  var mid=Vector3.Lerp(grip,tip,t)+facing*.053f;
  Card(Glint,1,mid,blade*(.91f*span),cross*(.25f*span),ivory,p);
  var ans=Vector3.Lerp(grip,tip,t-.14f);
  Strip(Cloud,3,Vector3.Lerp(grip,tip,.21f)+facing*.065f,mid,.059f,.047f,main,.79f*p,.065f,1);
  Strip(Grad,4,ans+facing*.06f,mid,.011f,.019f,main,p,.09f,.87f);
 }
 static readonly Color sun=new Color(.894f,.025f,.110f), brass9=new Color(.395f,.021f,.136f), paler=new Color(1.086f,.255f,.315f);
 void Order(Vector3 tip){
  if(f<249||f>=403)return;
  float open=On(252,297,314,344);
  float flash=On(299,309,312,325);
  float shaft=On(258,290,314,339);
  float mark=On(277,301,312,325);
  name="order";skillLive=open;
  var grip=unit.Hilt;
  var blade=tip-grip;
  var sideBlade=Vector3.Cross(facing,blade).normalized;
  var p=tip+facing*.067f;
  attach=tip;
  if(open>.001f){
   float launch=E(f,264,309);
   float t=.165f+.817f*launch;
   Edgelight(grip,tip,t,shaft*1.34f,sun);
   // Light climbs with the actual fuller. Two twisted edges converge at the point.
   for(int i=0;i<2;i++){
    var prev=grip;
    float old=0;
    for(int k=0;k<=24;k++){
     float q=k/24f;
     float s=.187f+.813f*q;
     float th=q*5.5f-.125f*(f-277)+i*Mathf.PI;
     float amp=(.034f+.048f*S(q*Mathf.PI))*(1-.72f*q);
     var a=Vector3.Lerp(grip,tip,s)+sideBlade*(amp*C(th))+facing*(.072f+amp*S(th));
     float w=E(s,.19f,.41f)*E(s,t+.36f,t)*shaft;
     if(k>0)Strip(Grad,4,prev,a,.023f,.022f,i==1?sun:ivory,.82f,old,w);
     prev=a;old=w;
    }
   }
   // Compact, engraved stamp. A narrow break keeps the sword silhouette visible.
   float turn=.02f+.47f*(1-launch)+.21f*E(f,308,324);
   float radius=.27f+.374f*mark+.057f*flash;
   Miasma(p,.698f,sun,.54f*open,.267f,false);
   Sprite(Cloud,12,p,radius*.78f,sun,.926f*mark,-turn);
   Sprite(Banner,18,p,radius*1.23f,paler,1.236f*mark,turn);
   Sprite(Shard,1,p,radius*1.19f,sun,.87f*mark,-turn*2.17f);
   Sprite(Burst,13,p,.44f+.47f*flash,ivory,open*(.59f+flash*.36f),-.185f);
   Card(Glint,1,p,side*(.61f+1.06f*flash),up*.312f,ivory,flash*.84f,-.025f);
   Soft(p,.81f,brass9,.236f*open);
   Soft(p,.19f,garnet10,.224f*open);
   for(int i=0;i<19;i++){
    float q=Mathf.Repeat(R(i+330)+(f-252)*(.017f+.004f*R(i+41)),1);
    float theta=i*2.4f+q*1.51f+.42f;
    float strength=E(q,0,.22f)*E(q,1,.79f)*shaft;
    var at=Vector3.Lerp(grip,tip,.185f+q*.776f)+facing*.095f+sideBlade*(C(theta)*(.16f+.11f*R(i+13))*(1-.45f*q));
    Soft(at,.058f+.038f*R(i),i%3==0?ivory:sun,strength);
    Strip(Grad,4,at-blade*.038f,at,.002f,.014f,paler,strength*.87f);
   }
   Reflect(Vector3.Lerp(grip,tip,.3f)+facing*.17f,sun,open*(.65f+.28f*flash),1.21f);
  }
 }
 // Read a short curved sliver at the outer edge. Its cross-section follows
 // the blade and its world displacement. A thrust is a line, never a slash.
 public float contactFlash,fixedError;
 Vector3 savedSite;
 int savedHit=-1;
 void Contact13(int hit,Color hue){
  int now=(int)f,age=now-hit;
  if(!unit.Cutting13||age< -12||age>=18)return;
  var path=unit.cutPose;
  bool thrust=unit.id==3||unit.id==7&&hit==316;
  bool heavy=unit.id==5,fast=unit.id==7;
  int depth=fast?2:heavy?4:3;
  float energy=On(hit-12,hit-4,hit+1,hit+5);
  var steel=Color.Lerp(hue,silver,.59f);
  if(energy>0){
   for(int j=0;j<depth;j++){
    var a=path[now-j-1];var b=path[now-j];if(!a.valid||!b.valid)continue;
    float w=(depth-j)/(float)depth;
    var v=b.tip-a.tip;
    float draw=E(v.magnitude,thrust?.01f:.063f,thrust?.119f:.56f)*w*w*energy;
    if(draw<.007f)continue;
    var p0=Vector3.Lerp(a.grip,a.tip,.947f)+facing*.041f;
    var p1=Vector3.Lerp(b.grip,b.tip,.947f)+facing*.041f;
    if(!thrust){
     var q0=Vector3.Lerp(a.grip,a.tip,.60f)+facing*.037f;
     var q1=Vector3.Lerp(b.grip,b.tip,.60f)+facing*.037f;
     int n=xyz.Count;
     V(q0,0,0,4,hue,.003f); V(p0,0,1,4,hue,draw*.075f);
     V(p1,1,1,4,hue,draw*.127f); V(q1,1,0,4,hue,.003f);Quad(Grad,n);
    }
    Strip(Cloud,3,p0,p1,.068f*w,heavy?.115f:.074f,hue,.47f*draw,.65f,1);
    Strip(Grad,4,p0,p1,.007f*w,.017f,steel,.69f*draw,.61f,1);
   }
  }
  // Fix impact at the first point of contact, even as the sword carries on.
  if(age<0||!path[hit].valid||!path[hit-1].valid)return;
  var impact=path[hit];var near=path[hit-1];
  float distance=thrust?.982f:fast?.822f:.856f;
  var site=Vector3.Lerp(impact.grip,impact.tip,distance)+facing*.09f;
  if(heavy)site+=impact.edge*(.046f*(1+unit.P.breadth*.00925f)*unit.fit.Sword.lossyScale.x);
  var pathVec=Vector3.ProjectOnPlane(impact.tip-near.tip,facing).normalized;
  if(pathVec.sqrMagnitude<.01f)pathVec=side;
  float phi=Mathf.Atan2(Vector3.Dot(pathVec,up),Vector3.Dot(pathVec,side));
  float snap=1-E(age,0,heavy?6:4);
  float embers=1-E(age,1,heavy?15:10);
  float weight=heavy?1.17f:fast?.76f:thrust?.83f:.96f;
  var hot=Color.Lerp(silver,new Color(1.25f,1.23f,1.12f),.84f);
  contactFlash=snap;
  if(age==0){savedSite=site;savedHit=hit;}
  if(savedHit==hit)fixedError=Vector3.Distance(site,savedSite);
  Gleam(site,.56f*weight,hot,1.72f*snap,phi+.18f);
  Soft(site,.53f*weight,hue,.88f*embers);
  Soft(site,.17f*weight,hot,1.41f*snap);
  Sprite(Shard,1,site,.32f*weight+.38f*E(age,0,7),steel,.92f*embers,phi);
  if(age<1)return;
  for(int j=0;j<(heavy?10:fast?4:6);j++){
   int seed=j*16+unit.id*9;
   float q=age/(7+R(seed+2)*(heavy?10:6));
   if(q>=1)continue;
   float amp=E(q,1,.07f);
   float angle=phi+((j&1)==0?1:-1)*(.41f+R(seed)*1.91f);
   var dir=side*C(angle)+up*S(angle);
   float size=weight*(.157f+R(seed+1)*.39f);
   var point=site+dir*(size*q*(1.72f-.72f*q))-up*(.171f*q*q);
   Strip(Grad,4,point-dir*(.12f*amp),point,.005f,.019f,hot,amp,.17f,1);
   Soft(point,.051f,hue,amp*.77f);
  }
 }
 void Sweep(){
  var tip=unit.Tip;var grip=unit.Hilt;
  int id=unit.id;bool heavy=id==5;
  int impact=id==7?(f<124?112:f<202?138:316):f<210?126:346;
  if(f>210&&id!=7&&id!=5)return;
  float wind=On(impact-29,impact-8,impact+2,impact+22);
  float blow=unit.Cutting13?(f<impact?0:1-E(f,impact+1,impact+8)):On(impact-3,impact,impact+1,impact+14);
  var col=Ember10(id);
  float charge=heavy?On(257,309,343,359):0;
  float amount=(wind*.55f+charge*.69f)*E(unit.fade,.12f,.012f);
  blow*=E(unit.fade,.12f,.012f);
  Contact13(impact,col);
  if(amount<.001f)return;
  Edgelight(grip,tip,.72f+.15f*S(f*.079f),amount*.93f,col,.73f);
  var a=Vector3.Lerp(grip,tip,.34f)+facing*.039f;
  var b=Vector3.Lerp(tip,grip,.029f)+facing*.036f;
  Strip(Cloud,3,a,b,.095f,.043f,col,amount*.56f);
  int count=heavy?16:9;
  for(int j=0;j<count;j++){
   float t=Mathf.Repeat(f*.024f+R(35+j),1);
   var mid=Vector3.Lerp(a,b,t)+side*(.04f*S(j*4.92f+f*.082f))+up*(.061f*C(j*1.81f+f*.074f));
   Soft(mid,.036f+.034f*R(j),col,amount*.78f);
  }
  Miasma(Vector3.Lerp(a,b,.77f),.46f,col,.39f*amount,.39f);
  var impactPt=b-(b-a)*(id==7?.24f:.20f);
  if(heavy){
   float k=On(impact-9,impact-4,impact+2,impact+8);
   var edge=unit.fit.Sword.right*(.046f*(1+unit.P.breadth*.00925f)*unit.fit.Sword.lossyScale.x);
   var start=Vector3.Lerp(grip,tip,.43f)+edge;
   var end=Vector3.Lerp(grip,tip,.92f)+edge;
   Strip(Grad,4,start+facing*.014f,end+facing*.015f,.008f,.019f,silver,.71f*k,.12f,.78f);
   impactPt+=edge*blow;
  }
  if(!unit.Cutting13){
   Gleam(impactPt,heavy?.73f:.44f,silver,.65f*blow,-.27f);
   Sprite(Shard,1,impactPt,.41f+.53f*E(f,impact-1,impact+9),col,blow*.72f,.07f);
  }
  Reflect(a,col,.19f*amount+.06f*blow,.96f);
 }
 // 장비의 중심에 짧게 빛이 맺히고 닫힐 때 금속 부스러기가 빠져나온다.
 internal void Seating(Vector3 point, Vector3 floor, float lift, float seat, int part){
  float upturn=On(lift,lift+4,lift+6,lift+13);
  float joined=On(seat-3,seat,seat+1,seat+7);
  var latch=point+facing*(part==3?.091f:part==2?.178f:.076f);
  if(upturn>.001f){
   Soft(floor+facing*.084f,.39f,silver,.255f*upturn);
   var flow=E(f,lift,lift+13);
   for(int k=0;k<2;k++){
    var born=floor+Arc(k*2.4f+lift)*.076f;
    var rise=Vector3.Lerp(born,point,flow*.63f)+Y12*(.183f*flow);
    Soft(rise+facing*.092f,.056f,glint,.64f*upturn);
   }
  }
  float warmup=On(lift+1,lift+9,seat-6,seat);
  if(part>1 && warmup>.001f){
   Soft(latch,.317f,silver,.128f*warmup);
   Soft(latch,.061f,ivory,.515f*warmup);
  }
  if(joined<.001f)return;
  float size=part==3?.66f:part==2?.462f:.263f;
  Soft(latch,size,glint,joined*.392f);
  Gleam(latch,size*.825f,ivory,joined*(part==3?.72f:.42f),R(Mathf.RoundToInt(seat))*1.67f);
  float turn=E(f,seat-1,seat+7);
  for(int k=0;k<part+1;k++){
   float a=seat+2.4f*k;
   var ember=latch+Arc(a)*(size*(.17f+.44f*turn))+Y12*turn*(.117f-.212f*turn);
   Soft(ember,.061f,glint,.73f*joined);
  }
 }

 void Echo(){
  var col=unit.arsenal?OathBlue:Ember10(unit.P.fire);
  var p=unit.core;
  var c=p+facing*.025f;
  float ember=unit.soulAlpha*unit.free;
  float broken=On(16,20,21,38);
  float gather=unit.soulCut?0:On(175,196,224,249);
  float click=unit.soulCut?On(113,118,119,130):0;
  float close=unit.soulCut?0:On(230,240,242,257);
  Vector3 chest=unit.rig[19].position+Vector3.up*.33f+facing*.34f;
  name="remnant";attach=p;
  Soft(chest,1.14f,col,.29f*broken+.13f*close);
  if(broken>0||close>0){
   Sprite(Burst,1,chest,1.55f,col,.62f*broken+.25f*close,.42f);
   Gleam(chest,.89f,silver,.68f*broken+.31f*close,.18f);
  }
  for(int j=0;j<36;j++){
   float a=j*2.4f,u=U(f-18-R(j)*4,12+R(j+44)*22);
   Vector3 spark=chest+Arc(a)*(.42f+R(j+41)*.93f);
   float lm=E(u,0,.12f)*E(u,1,.39f);
   Vector3 pt=Vector3.Lerp(chest,spark,u)+Vector3.up*(u*(.16f-u*.7f));
   if(lm>0)Strip(Glint,1,pt,pt-Arc(a)*(.06f+.11f*lm),.024f,.001f,j%4==0?silver:col,.95f*lm);
  }
  var hue=Color.Lerp(col,silver,.30f);
  float aura=ember*(.85f+.1f*S(.11f*f));
  Soft(c,.95f,col,.23f*aura);
  Soft(c-up*.13f,.27f,hue,.38f*aura);
  Miasma(c-up*.2f,.83f,col,.29f*aura,.57f);
  if(unit.arsenal)gather*=unit.reducedMotion?0:.44f;
  GroundSeal(unit.baseHere,Veil,col,1.8f,.003f*f,.38f*ember+.33f*gather);
  GroundSeal(unit.baseHere,Wheel,col,1.55f,-.004f*f,.11f*ember+.29f*gather);
  if(ember>.001f){
   for(int j=0;j<23;j++){
    float age=Mathf.Repeat(f*.014f+R(323+j),1);
    float a=j*2.399f+f*.043f;
    float r=(.18f+.24f*R(j+83))*(1-age*.65f);
    var dust=c+(side*C(a)+facing*S(a))*r+Y12*(age-.54f)*1.25f;
    Soft(dust,.022f+.064f*R(8+j),hue,.79f*ember*S(Mathf.PI*age));
   }
  }
  if(unit.arsenal && f>=169){
   unit.JoinSparks(this);
  }else if(gather>.001f){
   for(int j=0;j<10;j++){
    float a=j*2.4f-.006f*f;
    var s=unit.baseHere+(axis*C(a)+front*S(a))*(.68f+R(j)*.76f);
    var mid=s+(axis*S(a)-front*C(a))*.41f+Y12*.69f;
    float age=Mathf.Repeat((f-179)*.039f+.173f*j,1);
    Wisp(s,mid,c,col,.67f*gather,.044f,Mathf.Max(0,age-.35f),age);
    Soft(B(s,mid,c,age),.079f,hue,.71f*gather*S(age*Mathf.PI));
   }
  }
  if(unit.soulCut&&f>=109&&f<150){
   var target=unit.baseHere+Y12*1.83f+facing*.16f;
   var slice=side*.85f+up*.69f;
   Vector3 end=target+slice*(.62f-1.28f*E(f,111,124));
   Strip(Cloud,3,end+slice*.51f,end,.018f,.061f,silver,click);
   Sprite(Shard,1,target,.61f+.84f*E(f,118,132),col,On(117,119,121,142),.85f);
   Gleam(target,.92f,silver,On(116,118,119,127),-.32f);
   float w=E(f,118,146);
   for(int i=0;i<17;i++)Soft(target+Arc(i*2.4f)*(.14f+.61f*w)*R(32+i)+Y12*.18f*w,.046f,hue,On(118,121,124,146));
  }
 }
 static readonly Vector3 Y12=Vector3.up;
 public void Draw(Camera c,int frame,bool enabled){
  cam=c;f=frame;side=c.transform.right;up=c.transform.up;facing=-c.transform.forward;front=unit.hero.transform.forward;axis=unit.hero.transform.right;fire=unit.rig[43].position;
  contactFlash=0;fixedError=0;
  strength=0;reach=1;reflected=Color.black;bounce=unit.rig[19].position;name="";skillLive=0;attach=bounce;
  margin=1000;xyz.Clear();cols.Clear();uv.Clear();aux.Clear();active.Clear();
  foreach(var a in tri)a.Clear();
  if(unit.soulFrame>=0){if(enabled)Echo();}
  else if(unit.arsenal){if(enabled)OathEffects();}
  else if(enabled&&unit.fade<.965f&&unit.test==0){
   Sweep();
   if(unit.id==1||unit.id==4&&unit.trim!=2)Guard();
   if(unit.id==2)Arcane();
   if(unit.id==3)Restore();
   if(unit.id==4&&unit.trim!=1)TakeGold();
   if(unit.id==6)Order(unit.Tip);
   float vanish=NativeActor.Window(unit.fade,.01f,.2f,.84f,.982f);
   if(vanish>.001f){
    var hip=unit.rig[0].position;
    var col=Ember10(unit.id);
    Miasma(hip+facing*.16f,1.73f,col,vanish*.84f,.17f);
    GroundSeal(hip,Veil,col,1.5f,.00035f*frame,.41f*vanish);
   }
  }
  FinishLight();
  if(strength>.03f)unit.Reflect(bounce,reflected,strength);
  m.Clear();draw.enabled=xyz.Count>0;
  if(draw.enabled){
   m.SetVertices(xyz);m.SetColors(cols);m.SetUVs(0,uv);m.SetUVs(1,aux);
   for(int k=0;k<tri.Length;k++)if(tri[k].Count>0)active.Add(materials[k]);
   m.subMeshCount=active.Count;int l=0;
   for(int k=0;k<tri.Length;k++)if(tri[k].Count>0)m.SetTriangles(tri[k],l++,false);
   m.RecalculateBounds();draw.SetSharedMaterials(active);
  }
  }
 public void Dispose(){if(draw)Studio.Cleanup(draw.gameObject);Studio.Cleanup(m);}
}
}
