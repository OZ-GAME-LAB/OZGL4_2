Shader "Hidden/OZGL4/KnightRig/ColdSteel" {
Properties{
 _GrainMap("Forge",2D)="gray"{}
 [HideInInspector] _Oath("Order blue", Color)=(0,0,0,0)
 _Wear("Finish, steel, exposure and signal",Vector)=(.4,1,.82,0)
 _Craft("Role, field and gear",Vector)=(0,0,0,0)
 _Alloy("Oxidised iron",Color)=(.55,.65,.72,1)
 _Panel("Blade, guard, mail and trim",Vector)=(0,0,0,0)
 [HideInInspector] _Inlay("Motif, strength, trim",Vector)=(0,0,0,0)
 _Flare("Magic",Vector)=(0,0,0,0)
 _Source("Socket",Vector)=(0,0,0,0)
 _Ash("Ash",Float)=0
 _Visibility("Visibility",Range(0,1))=1
 _Cull("Cull",Float)=2
 [MainTexture] _BaseMap("Albedo",2D)="white"{}
 [MainColor] _BaseColor("Color",Color)=(1,1,1,1)
 _Metallic("Metal",Range(0,1))=0
 _Smoothness("Smooth",Range(0,1))=.4
 _BumpScale("Strength",Float)=1
 _BumpMap("Normal",2D)="bump"{}
 _MetallicGlossMap("MetalMask",2D)="white"{}
 _Cutoff("Cut",Range(0,1))=.5
 _Phase("Phase",Range(0,1))=0
 _Vein("Rim",Color)=(.12,.68,1,1)
 _VeilSpace("Facing and scale",Vector)=(0,1,1,0)
 _Root("Root",Vector)=(0,0,0,0)
}
SubShader{
 Tags{"RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" "Queue"="Geometry"}
 HLSLINCLUDE
 #define _NORMALMAP 1
 #define _METALLICSPECGLOSSMAP 1
 #include "Packages/com.unity.render-pipelines.universal/Shaders/LitInput.hlsl"
 TEXTURE2D(_GrainMap);SAMPLER(sampler_GrainMap);
 float4x4 _GripLocal, _GripInverse;
 float4 _Craft;
 float4 _Wear,_Alloy,_Panel,_Flare,_Source,_Inlay,_Oath;
 float _Visibility,_Ash;
 float _Phase;
 float4 _Root, _VeilSpace;
 half4 _Vein;
 // The sword has exactly one authored bone. In its local coordinates
 // the handguard ends at y=.536, the blade starts at .569. Leave the grip alone.
 float3 widthOS(float3 v){
  if(_Panel.x<.5 || _Wear.y<=1.0001)return v;
  float3 pt=mul(_GripInverse,float4(TransformObjectToWorld(v),1)).xyz;
  float amount=smoothstep(.547,.593,pt.y);
  pt.x*=lerp(1.,_Wear.y,amount);
  pt.z*=lerp(1.,1.+(_Wear.y-1.)*.44,amount);
  return TransformWorldToObject(mul(_GripLocal,float4(pt,1)).xyz);
 }
 float stroke(float2 p,float2 a,float2 b){
  float2 side=b-a;
  return length(p-a-side*saturate(dot(p-a,side)/max(dot(side,side),.00001)));
 }
 // Coordinates on the original front cuirass UV island. The relief follows skinning.
 float3 relief(float2 uv,float grain){
  float2 p=float2(abs(uv.x-.30882)*3.49,(uv.y-.078)*3.55);
  float x=p.x,y=p.y;
  float outer=stroke(p,float2(0.,.145),float2(.176,.012));
  outer=min(outer,stroke(p,float2(0.,.160),float2(.132,.064)));
  float inset=min(stroke(p,float2(.131,.094),float2(.096,.247)),stroke(p,float2(.096,.247),float2(.037,.34)));
  float d=min(inset,outer);
  float pat=1;
  if(_Craft.x<1.5){
   pat=min(stroke(p,float2(0,.064),float2(.062,.026)),stroke(p,float2(.062,.026),float2(.052,.119)));
   pat=min(pat,stroke(p,float2(.052,.119),float2(0.,.206)));
   pat=min(pat,stroke(p,float2(.024,.101),float2(0.,.163)));
   pat=min(pat,stroke(p,float2(.0,.241),float2(.055,.172)));
  }else if(_Craft.x<3.5){
   float ring=length((p-float2(0,.126))*float2(1.04,.85));
   float inner=length((p-float2(0,.091))*float2(1.3,.78));
   pat=min(max(.079-inner,abs(ring-.075)),stroke(p,float2(.029,.122),float2(0.,.191)));
   pat=min(pat,stroke(p,float2(.044,.074),float2(0,.024)));
   pat=min(pat,stroke(p,float2(.03,.212),float2(.0,.302)));
   pat=min(pat,stroke(p,float2(.054,.198),float2(.0,.271)));
  }else{
   pat=stroke(p,float2(0.,.244),float2(.045,.041));
   pat=min(pat,stroke(p,float2(.033,.171),float2(.090,.051)));
   pat=min(pat,stroke(p,float2(.027,.204),float2(.062,.148)));
   pat=min(pat,stroke(p,float2(.014,.119),float2(.0,.074)));
   d=min(outer,inset+.002);
  }
  float stud=min(length(p-float2(.128,.082)),length(p-float2(.102,.208)));
  stud=min(stud,length(p-float2(.054,.290)));
  float a=min(d+.0009,pat);
  float aa=clamp(max(fwidth(p.x),fwidth(p.y)),.001,.012);
  float groove=(1.-smoothstep(.002,.005+aa,a))*.94;
  float bead=(1.-smoothstep(.002,.0045+aa,abs(a-.0065)))*.7;
  float bolt=1.-smoothstep(.004,.006+aa,stud);
  float etch=(1.-smoothstep(.0007,.004+aa,pat))*(.54+.41*grain);
  return float3(groove,bead+bolt,etch)*(smoothstep(-.007,.012,y)*(1.-smoothstep(.271,.348,y))*(1.-smoothstep(.135,.183,x)));
 }
 float hash3(float3 x){
 x=frac(x*.1031);
 x+=dot(x,x.yzx+33.33);
 return frac((x.x+x.y)*x.z);
 }
 float n3(float3 x){
 float3 j=floor(x),v=frac(x);v=v*v*(3-2*v);
 float4 a=float4(hash3(j),hash3(j+float3(1,0,0)),hash3(j+float3(0,1,0)),hash3(j+float3(1,1,0)));
 float4 b=float4(hash3(j+float3(0,0,1)),hash3(j+float3(1,0,1)),hash3(j+float3(0,1,1)),hash3(j+1));
 float4 c=lerp(a,b,v.z);
 return lerp(lerp(c.x,c.y,v.x),lerp(c.z,c.w,v.x),v.y);
 }
 float veil(float3 pos){
 if(_Visibility<.999)clip(_Visibility-frac(dot(floor(pos*169),float3(.2126,.7152,.0722))));
 if(_Phase<.0002)return 1;
 float3 d = (pos - _Root.xyz) * _VeilSpace.z;
 float3 p = float3(d.x * _VeilSpace.y - d.z * _VeilSpace.x, d.y, dot(d.xz, _VeilSpace.xy));
 float3 warp = p*float3(3.7,2.9,3.7);
 float fog=n3(warp+0.18*_Phase);
 float fine=n3(2.83*warp+fog*1.61)+.4*n3(9.16*warp+fog*2.8);
 float h=saturate((p.y+.17*p.z+.072*p.x)*.565);
 float dir=_Root.w>0?h:1-h;
 // Do not leave the far end of a lifted sword alone after its wrist is gone.
 if(_Panel.x>.5){
  float3 hilt = (mul(_GripLocal,float4(0,.353,0,1)).xyz-_Root.xyz)*_VeilSpace.z;
  float hc=saturate((hilt.y+.17*dot(hilt.xz,_VeilSpace.xy)+.072*(hilt.x*_VeilSpace.y-hilt.z*_VeilSpace.x))*.565);
  dir=min(dir,(_Root.w>0?hc:1-hc)+.03);
 }
 float k=.687*dir+.186*fog+.127*(fine*.715)-lerp(-.04,1.024,_Phase);
 clip(k);return k;
 }
 ENDHLSL
 Pass {
 Tags {"LightMode"="UniversalForwardOnly"} Cull [_Cull]
 HLSLPROGRAM
 #pragma target 3.5
 #pragma vertex ForgedVertex
 #pragma fragment VeilFrag
 #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
 #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
 #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
 #pragma multi_compile _ EVALUATE_SH_MIXED EVALUATE_SH_VERTEX
 #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
 #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
 #pragma multi_compile_fragment _ _REFLECTION_PROBE_BLENDING
 #pragma multi_compile_fragment _ _REFLECTION_PROBE_BOX_PROJECTION
 #pragma multi_compile_fragment _ _REFLECTION_PROBE_ATLAS
 // Carved into the weapon, in metres. Short swords follow the grip bone.
 // No time, camera vector or action state changes the colour of these inlays.
 float3 engraving(float3 world){
  float3 pos = _Inlay.x<1.5 && _Inlay.w<.5 ? mul(_GripInverse,float4(world,1)).xyz : TransformWorldToObject(world);
  float2 p=float2(abs(pos.x),pos.y);
  float d, jewel, width;
  if(_Inlay.x<1.5 && _Inlay.w>.5){
   // The edge of the held Oathblade faces down its own Y axis.
   p.y=-p.y;
   d=stroke(p,float2(0,.348),float2(0,1.145));
   width=lerp(.0052,.0027,smoothstep(.716,1.152,p.y));
   jewel=p.x+.57*abs(p.y-.252)-.016;
   if(_Inlay.z>.5)jewel=min(jewel,abs(p.x-.082)+.68*abs(p.y-.109)-.011);
  }else if(_Inlay.x<1.5){
   // One hand. Leave the point of the blade bare.
   d=stroke(p,float2(0,.715),float2(0,1.134));
   width=lerp(.0086,.0041,smoothstep(.746,1.141,p.y));
   jewel=p.x+.52*abs(p.y-.634)-.020;
   if(_Inlay.z>.5)jewel=min(jewel,p.x+.72*abs(p.y-1.202)-.012);
  }else if(_Inlay.x<2.5){
   // Bram. Two short shoulders meet at the base of the chipped spine.
   d=min(stroke(p,float2(.049,.484),float2(.031,.675)),
         stroke(p,float2(.031,.675),float2(.001,.813)));
   float2 spine=pos.xy;
   float ridge=stroke(spine,float2(.001,.931),float2(.005,1.084));
   ridge=min(ridge,stroke(spine,float2(.005,1.084),float2(.045,1.162)));
   ridge=min(ridge,stroke(spine,float2(.045,1.162),float2(.047,1.249)));
   d=min(d,ridge);
   width=lerp(.0094,.0051,smoothstep(.992,1.264,p.y));
   jewel=p.x+.81*abs(p.y-.394)-.034;
   if(_Inlay.z>.5)jewel=min(jewel,abs(p.x-.139)+.92*abs(p.y-.402)-.016);
  }else if(_Inlay.x<3.5){
   // Roth. A fork on either side of the opening, then a short tip.
   d=min(stroke(p,float2(.032,.937),float2(.025,1.041)),
         stroke(p,float2(.025,1.041),float2(0,1.103)));
   d=min(d,stroke(p,float2(0,1.142),float2(0,1.256)));
   width=lerp(.0073,.0042,smoothstep(1.16,1.26,p.y));
   jewel=p.x+.73*abs(p.y-.873)-.021;
   if(_Inlay.z>.5)jewel=min(jewel,abs(p.x-.112)+abs(p.y-.878)-.013);
  }else{
   // Ine. Catch the two entwined tips and the collar, never the open air.
   float3 a=abs(pos);
   float2 cap=float2(length(a.xz),a.y);
   d=stroke(cap,float2(.025,1.229),float2(.094,1.201));
   d=min(d,stroke(cap,float2(.018,1.119),float2(.088,1.109)));
   width=.0065;
   jewel=length((cap-float2(.18,1.154))*float2(1.,.82))-.025;
   jewel=min(jewel,abs(p.y-.985)+.49*p.x-.021);
  }
  // Preserve the stroke under subpixel coverage, with a little blue in the bevel.
  float aa=clamp(max(fwidth(pos.x),fwidth(pos.y))*.53,.00075,.015);
  float ink=1-smoothstep(max(0.,width-aa),width+aa,d);
  float gem=1-smoothstep(-aa,aa,jewel);
  float spill=1-smoothstep(.0,.034+aa,min(d-width*.25,jewel));
  return (float3(.092,.324,.914)*ink + float3(.181,.471,1.155)*gem
    + float3(.017,.057,.217)*spill*spill)*_Inlay.y;
 }
 void coldPlate(float2 uv,half3 N,float3 world,out SurfaceData s){
  InitializeStandardLitSurfaceData(uv,s);
  float4 mask=SAMPLE_TEXTURE2D(_MetallicGlossMap,sampler_MetallicGlossMap,uv);
  float3 base=SAMPLE_TEXTURE2D(_BaseMap,sampler_BaseMap,uv).rgb*_BaseColor.rgb;
  float freq=lerp(4.2,2.35,max(_Panel.x,_Panel.y));
  float4 ring=SAMPLE_TEXTURE2D(_GrainMap,sampler_GrainMap,uv*freq);
  float4 wave=SAMPLE_TEXTURE2D(_GrainMap,sampler_GrainMap,float2(-uv.y,uv.x)*freq*.36+float2(.39,.17));
  float grain=saturate(ring.b*.64+wave.b*.36);
  float etch=saturate(ring.a*1.33+wave.a*.34);
  float3 dx=ddx(N),dy=ddy(N),px=ddx(world),py=ddy(world);
  float bend=(dot(dx,px)+dot(dy,py))/max(1e-6,dot(px,px)+dot(py,py));
  float2 tap=float2(.00135,0);
  float3 sx=SampleNormal(uv+tap,TEXTURE2D_ARGS(_BumpMap,sampler_BumpMap),1)-SampleNormal(uv-tap,TEXTURE2D_ARGS(_BumpMap,sampler_BumpMap),1);
  float3 sy=SampleNormal(uv+tap.yx,TEXTURE2D_ARGS(_BumpMap,sampler_BumpMap),1)-SampleNormal(uv-tap.yx,TEXTURE2D_ARGS(_BumpMap,sampler_BumpMap),1);
  float contourEdge=sx.x+sy.y;
  float high=saturate(.59*smoothstep(9,47,bend)+.79*smoothstep(.14,.75,contourEdge));
  float cavity=saturate(.57*smoothstep(9,43,-bend)+.77*smoothstep(.14,.68,-contourEdge));
  float wood=1.-smoothstep(.08,.6,mask.r);
  float cloth=wood*(1-_Panel.x)*.81;
  float shine=1.-cloth;
  float wear=saturate(high*(.47+.60*grain)+etch*.31)*shine;
  float value=dot(base,float3(.25,.63,.12));
  float vit=saturate(pow(max(value,.0001),.782)*.60+.032);
  float3 iron=lerp(vit*_Alloy.rgb,base*.46+.023,lerp(.24,.54,_Panel.w));
  float red=saturate(12.*(base.r-max(base.b,base.g))-.09);
  float trim=saturate((base.r-base.b)*4.3)*_Panel.w;
  iron=lerp(iron,float3(.189,.139,.087)*(.79+value*1.2),trim*.63);
  iron=lerp(iron,base*.47+.013,cloth*.76);
  iron=lerp(iron,float3(.18,.019,.028)*(.66+value),red*.57);
  float coat=saturate((_Panel.w*1.2+_Panel.y)*smoothstep(.29,.79,value));
  iron*=1.-.49*coat;
  float3 worn=lerp(float3(.246,.257,.281),float3(.366,.29,.184),trim);
  iron=lerp(iron,worn*(.65+.69*grain),wear*.67);
  iron*=.974+.27*(grain-.5)+.122*(wave.b-.48);
  float ao=lerp(.74,1,smoothstep(.04,.86,mask.g));
  iron*=(1-.58*cavity)*ao;
  float3 en=relief(uv,grain)*_Craft.y*_Wear.w;
  float cut=en.x;
  float brass=en.y;
  float pulse=en.z;
  if(_Panel.x>.5){
   float3 pt=mul(_GripInverse,float4(world,1)).xyz;
   float x=abs(pt.x)/max(1.,_Wear.y);
   float bladeMask=smoothstep(.568,.664,pt.y)*(1.-smoothstep(1.06,1.49,pt.y));
   float2 lo=float2(x,pt.y);
   float rail=min(abs(x-.011)*.93,stroke(lo,float2(.02,.603),float2(.011,.868)));
   float facet=saturate((x-.026)*64.)*smoothstep(.56,.59,pt.y);
   float fuller=1-smoothstep(.006,.017,x);
   iron*=1.-fuller*bladeMask*.56;
   iron=lerp(iron,float3(.39,.42,.465),.49*facet);
   wear+=facet*.22;
   cut=(1-smoothstep(.0012,.0037,rail))*bladeMask*_Wear.w;
   brass=(1-smoothstep(.001,.0033,abs(rail-.004)))*bladeMask*_Wear.w;
   pulse=bladeMask*fuller*_Wear.w*.15;
  }
  iron*=1.-saturate(cut)*.95;
  float3 piping=lerp(float3(.179,.132,.094),float3(.193,.217,.258),saturate(_Panel.x+.36*_Panel.z));
  iron=lerp(iron,piping*(.62+.91*grain),saturate(brass*lerp(.55,.35,_Panel.x)));
  float groove=(brass*.75-cut);
  float2 dd=float2(ddx(groove),ddy(groove));
  float2 uvx=ddx(uv),uvy=ddy(uv);
  float2 slopes=clamp(float2(dd.x*uvy.y-dd.y*uvx.y,dd.y*uvx.x-dd.x*uvy.x)*sign(uvx.x*uvy.y-uvx.y*uvy.x)/max(.00013,length(uvx)+length(uvy)),-.55,.55);
  s.normalTS=normalize(s.normalTS-float3(.67*slopes,0));
  iron*=lerp(1.,.74+grain*.12,_Panel.z);
  s.emission+=_Flare.rgb*(.012+.24*_Flare.a)*pulse;
  s.albedo=clamp(iron*_Wear.z*(.91+.22*_Panel.x+.09*_Panel.y),.004,.43);
  s.metallic=saturate(.21+.34*shine+.17*wear+.07*_Panel.x-.18*cavity);
  s.albedo*=lerp(1.,.55,_Ash);
  s.smoothness=clamp(_Wear.x+.044*_Panel.x+(grain-.49)*.18+.12*wear+.08*(mask.a-.5)-.065*cavity-.16*cloth+.09*brass-.04*cut,.115,.682);
  s.occlusion=ao*(1.-.27*cavity);
  s.normalTS=normalize(s.normalTS+float3((ring.rg-.5f)*(.29+.35*shine)+(wave.gr-.5f)*.095,0));
  float fres=pow(1.-saturate(dot(normalize(N),normalize(GetWorldSpaceViewDir(world)))),3.);
  if(_Inlay.x>.5){
   // Keep the metal response subdued even where the torch passes near the hilt.
   float grey=dot(s.albedo,float3(.24,.63,.13));
   s.albedo=lerp(s.albedo,grey*float3(.869,.929,1.079),_Inlay.x>1.5 && _Inlay.x<2.5 ? .926 : .572);
   s.smoothness=min(.381,s.smoothness);
   s.metallic=min(.467,s.metallic);
   s.emission=engraving(world)+s.albedo*float3(.086,.106,.164);
   if(_Inlay.w>.5){
    // Use the same blue bevel and steel response without the boss's moving flare.
    float3 oath=lerp(float3(.034,.266,1.19),_Oath.rgb*(1.4/max(1.,_Oath.b)),.49);
    float cold=saturate(.6*mask.r+.1*mask.a+.12);
    float bevel=pow(saturate(dot(reflect(-normalize(GetWorldSpaceViewDir(world)),normalize(N)),normalize(float3(.6,.9,-.4)))),12);
    float sharp=1.-step(1.5,_Inlay.x);
    float ridge=smoothstep(.14,.78,fres)*cold;
    s.emission+=oath*(.028+.044*sharp+ridge*.11)+float3(.32,.55,.86)*bevel*(.061+.106*cold);
    s.albedo=lerp(s.albedo,s.albedo*float3(.69,.824,1.126),.67);
   }
   return;
  }
  s.emission+=s.albedo*float3(.104,.126,.166)*(.64+fres*.63)*shine;
  s.emission+=(_Flare.rgb*(_Flare.a/(1.+6.*dot(_Source.xyz-world,_Source.xyz-world))))*(.22+.64*fres+.24*wear);
 }
 #define InitializeStandardLitSurfaceData(u,s) coldPlate(u,input.normalWS,input.positionWS,s)
 #include "Packages/com.unity.render-pipelines.universal/Shaders/LitForwardPass.hlsl"
 Varyings ForgedVertex(Attributes a){
  a.positionOS.xyz=widthOS(a.positionOS.xyz);return LitPassVertex(a);
 }
 half4 VeilFrag(Varyings i):SV_Target{
 float k=veil(i.positionWS);
 half4 col;LitPassFragment(i,col);
 float3 N=normalize(i.normalWS); float3 V=normalize(GetWorldSpaceViewDir(i.positionWS));
 float view=saturate(dot(N,V));
 float diff=saturate(dot(N,normalize(float3(.55,.81,.23))));
 float3 alb=SAMPLE_TEXTURE2D(_BaseMap,sampler_BaseMap,i.uv).rgb*_BaseColor.rgb;
 float spec=pow(saturate(dot(N,normalize(V+float3(.55,.81,.23)))),46);
 col.rgb=lerp(col.rgb,max(col.rgb,alb*(.22+.53*diff)+float3(.034,.065,.09)*(.22+pow(1-view,1.65))+.45*spec),smoothstep(.02,.23,_Phase));
 half rim=(1-smoothstep(.003,.072,k))*smoothstep(.01,.13,_Phase);
 half edge=1-smoothstep(.0003,.014,k);
 half3 c=lerp(half3(.115,.119,.255),_Vein.rgb,edge);
 col.rgb*=1-.28*(1-smoothstep(.025,.146,k))*smoothstep(.01,.13,_Phase);
 col.rgb=lerp(col.rgb,c+edge*half3(.19,.15,.17),rim);
 return col;}
 ENDHLSL
 }
 Pass {
 Tags {"LightMode"="ShadowCaster"}
 ZWrite On ColorMask 0
 HLSLPROGRAM
 #pragma vertex shadowV
 #pragma fragment shadowF
 struct OutV{float4 p:SV_POSITION;float3 pos:TEXCOORD0;};
 OutV shadowV(float4 p:POSITION){OutV o;o.pos=TransformObjectToWorld(widthOS(p.xyz));o.p=TransformWorldToHClip(o.pos);return o;}
 half4 shadowF(OutV i):SV_Target{veil(i.pos);return 0;}
 ENDHLSL
 }
}
}
