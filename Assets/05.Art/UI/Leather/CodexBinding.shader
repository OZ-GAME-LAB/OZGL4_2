Shader "GameLab/UI/CodexBinding"
{
    Properties
    {
        _Spread("Open book",2D)="white"{}
        _Cover("Front cover",2D)="white"{}
    }
    SubShader
    {
        Pass
        {
            ZWrite On ZTest LEqual Cull Off
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            sampler2D _Spread, _Cover;
            float _Open;
            float4 _Page; // half width, height and centre in canvas units
            float2 _CanvasToClip;
            float4 _Cover_TexelSize;
            struct V { float4 pos:POSITION; float4 info:TEXCOORD0; };
            struct P { float4 pos:SV_POSITION; float2 uv:TEXCOORD0; float4 info:TEXCOORD1; };

            // A stiff leather board is followed by a single, flexible flyleaf.
            // Arc length stays constant as the top and bottom edges curl at different rates.
            P vert(V v)
            {
                float u=v.pos.x,t=v.pos.y,part=v.info.x;
                float a=saturate(_Open),lift=sin(a*UNITY_PI);
                float angle=(a+.115*lift)*UNITY_PI;
                float width=770, y=(t-.5)*770, curl=0;
                if(part<.5)angle=0;
                else if(part<1.5){
                    angle=(a+.04*lift)*UNITY_PI;
                    curl=lift*(1.08+.56*t);
                    width=725;
                    y=(t-.5)*668+12;
                }
                else if(part<2.5)y=(t-.5)*732+12;
                width*=_Page.x/770;
                if(part>1.5 && part<2.5)
                    y=(t-.5)*width*_Cover_TexelSize.w/_Cover_TexelSize.z+12;
                else y*=_Page.y/770;
                float halfArc=u*curl*.5;
                float r=width*u*(halfArc>.0001?sin(halfArc)/max(halfArc,.0001):1);
                float x=r*cos(angle-halfArc)-v.info.z*sin(angle);
                float z=r*sin(angle-halfArc)+v.info.z*cos(angle);
                if(part>.5 && part<1.5)z+=.65;
                if(part>1.5)z+=3.5*(1-a);
                // Track the changing centre of mass instead of sliding a fixed spine sideways.
                float settle=smoothstep(.23,1,a);
                float scale=.86+.14*settle-.056*lift;
                float2 xy=float2(x-.5*_Page.x*(1-settle),y)*scale;
                float tilt=-.057*(1-settle);
                xy=xy*cos(tilt)+float2(-xy.y,xy.x)*sin(tilt);
                float k=1-z/5400;
                P o;
                xy+=_Page.zw*settle;
                o.pos=float4(xy*_CanvasToClip,.62-z*.00056,k);
                #if UNITY_UV_STARTS_AT_TOP
                    o.pos.y=-o.pos.y;
                #endif
                #if UNITY_REVERSED_Z
                    o.pos.z=o.pos.w-o.pos.z;
                #elif defined(SHADER_API_GLCORE) || defined(SHADER_API_GLES3)
                    o.pos.z=2*o.pos.z-o.pos.w;
                #endif
                o.uv=float2(u,t);
                o.info=float4(part,sin(angle-curl*u),cos(angle-curl*u),angle);
                return o;
            }
            half4 frag(P i):SV_Target
            {
                float2 uv=i.uv;
                float part=i.info.x,n=i.info.z;
                float lift=sin(_Open*UNITY_PI);
                float hinge=1-.68*exp(-8*uv.x)*lift;
                half4 c;
                if(part<.5){
                    c=tex2D(_Spread,float2(.5+.5*uv.x,uv.y));
                    // The uncovered page catches the light progressively from the fore-edge.
                    float shade=1-smoothstep(.91,1.4,uv.x+_Open*1.8);
                    c.rgb*=hinge*(1-.79*shade);
                }
                else if(part<1.5){
                    if(_Open<.006 || _Open>.995)discard;
                    float2 actual=float2(.5-.5*uv.x*(725./770.),(uv.y-.5)*(668./770.)+.5+12./770.);
                    half4 inside=tex2D(_Spread,actual);
                    float border=min(1-uv.x,min(uv.y,1-uv.y));
                    float trim=1-smoothstep(.0006,.0028,min(abs(border-.022),abs(border-.029)));
                    float foil=pow(saturate(1-abs(n-.55)),7);
                    float grain=tex2D(_Cover,uv*.82+.09).r;
                    half3 color=inside.rgb*half3(1.76,1.35,1.12)+half3(.014,.005,.002);
                    color+=half3(.27,.132,.028)*(trim+1-smoothstep(.001,.005,border))*(.4+foil);
                    color+=half3(.085,.047,.02)*foil*(.48+grain*3);
                    color*=.55+.46*abs(n);
                    c=half4(lerp(color,inside.rgb,smoothstep(.70,.985,_Open)),1);
                    c.rgb*=hinge;
                }
                else if(part<2.5){
                    if(n<0)discard;
                    c=tex2D(_Cover,uv);
                    float gleam=pow(saturate(1-abs(i.info.w*1.55-uv.x-.17-.28*uv.y)),5);
                    c.rgb*=.31+.69*n;
                    c.rgb+=half3(.052,.033,.016)*gleam*(.48+4*c.r);
                }
                else if(part<3.5){
                    if(n>=0)discard;
                    c=tex2D(_Spread,float2(.5-.5*uv.x,uv.y));
                    c.rgb*=hinge*(.47-.53*n);
                }else{
                    if(lift<.08)discard;
                    c=half4(.095,.041,.014,1);
                    c.rgb*=.63+.5*lift+.22*sin(uv.y*552);
                }
                clip(c.a-.25);
                return c;
            }
            ENDHLSL
        }
    }
}
