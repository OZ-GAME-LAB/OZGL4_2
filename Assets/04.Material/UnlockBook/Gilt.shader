Shader "GameLab/Unlock/Gilt"{
 Properties{[PerRendererData] _MainTex("Model",2D)="white"{}}
 SubShader{
 Tags{"Queue"="Transparent" "RenderType"="Transparent"}
 Cull Off ZWrite Off ZTest [unity_GUIZTestMode] Blend SrcAlpha OneMinusSrcAlpha
 Pass{
 CGPROGRAM
 #pragma vertex vert
 #pragma fragment frag
 #include "UnityCG.cginc"
 struct app {float4 vertex:POSITION;float4 color:COLOR;float2 uv:TEXCOORD0;};
 struct pix {float4 pos:SV_POSITION;float2 uv:TEXCOORD0;float4 color:COLOR;};
 pix vert(app v){pix o;o.pos=UnityObjectToClipPos(v.vertex);o.uv=v.uv;o.color=v.color;return o;}
 sampler2D _MainTex;
 float4 _MainTex_TexelSize,_Glint;
 float4 frag(pix i):SV_Target {
    float4 c=tex2D(_MainTex,i.uv);
    float2 s=_MainTex_TexelSize.xy*1.5;
    float a=tex2D(_MainTex,i.uv+s).a+tex2D(_MainTex,i.uv-s).a;
    float b=tex2D(_MainTex,i.uv+float2(s.x,-s.y)).a+tex2D(_MainTex,i.uv+float2(-s.x,s.y)).a;
    float rim=saturate(1.-(a+b)*.25);
    float u=abs(i.uv.x+.38*i.uv.y-_Glint.x);
    float gleam=exp2(-u*13.)*.42+exp2(-u*160.)*.3;
    float3 lit=float3(1,.76,.39);
    if(_Glint.w>.5){
        c.rgb+=lit*(rim*.105+_Glint.y*.23);
        return float4(c.rgb,i.color.a*c.a);
    }
    c.rgb*=1.07;
    c.rgb+=lit*(rim*(.68+.18*_Glint.z)+gleam*(.35+1.8*c.g)+_Glint.y*1.1);
    return float4(c.rgb,i.color.a*c.a);
 }
 ENDCG
 }
 }
}
