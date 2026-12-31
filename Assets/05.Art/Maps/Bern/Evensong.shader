Shader "OZGL4/Knights/Bern/The lost choir"
{
    Properties
    {
        _Phase("Restoration",Range(0,1))=0
        _Force("Impact",Range(0,1))=0
        _Age("Time",Float)=0
        _Stiff("Animate",Float)=1
        _Seals("Four vows",Vector)=(1,0,0,0)
        _VowSource("Source",Vector)=(0,0,0,1)
        _Level("Light",Range(0,2))=1
    }
    SubShader
    {
        Tags {"RenderPipeline"="UniversalPipeline" "Queue"="Transparent-142" "RenderType"="Transparent"}
        Pass
        {
            Blend One OneMinusSrcAlpha
            ZWrite Off ZTest LEqual Cull Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma editor_sync_compilation
            #pragma target 4.5
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Sanctum.hlsl"
            CBUFFER_START(UnityPerMaterial)
            float4 _Seals, _VowSource;
            float _Age,_Phase,_Force,_Stiff,_Level;
            CBUFFER_END

            struct V {
                float4 hp:SV_POSITION;
                float2 uv:TEXCOORD0;
                float4 shape:TEXCOORD1;
                float3 local:TEXCOORD2;
                float4 energy:TEXCOORD3;
            };

            V Vert(float3 vertex:POSITION,float2 uv:TEXCOORD0,float4 shape:TEXCOORD1)
            {
                V o;
                float3 p=TransformObjectToWorld(vertex);
                float dist=length(p.xz-_VowSource.xz);
                float initiate=.102+min(.38,dist*.035);
                float lift=smoothstep(initiate,initiate+.46,_Phase);
                // The ruin is solid. Only the lost upper courses rise out of it.
                p.y-=(1-lift)*(.37+max(0,vertex.y)*.144);
                o.local=vertex;
                o.hp=TransformWorldToHClip(p);
                o.uv=uv;
                o.shape=shape;
                float arm=shape.y<0?.32:_Seals[clamp((int)shape.y,0,3)];
                float range=smoothstep(2.74,5.09,length(p-_WorldSpaceCameraPos));
                float note=saturate(.5+.5*sin(_Age*1.69+shape.z*13.72-vertex.y*1.58));
                o.energy=float4(lift,arm,note,range);
                return o;
            }

            float opening(float2 p)
            {
                return length(float2(abs(p.x)+.727, max(0,p.y-.42)*2.74))-1.733;
            }

            // Rose, quatrefoil, lancets and leadwork follow the piers in the mesh.
            half4 Frag(V i):SV_Target
            {
                float t=_Age;
                float2 p=float2(2*i.uv.x-1,i.uv.y);
                float h=saturate(i.local.y/5.8);
                float grain=noise2(i.local.xz*17.68+i.local.y*12.09);
                float s=noise2(i.local.xz*1.97+i.local.y*2.22-float2(0,t*.087));
                float show=i.energy.x*1.62-h*.52+.19*(s-.64);
                float restore=smoothstep(.015,.254,show);
                float trim=_Stiff*smoothstep(.045,.17,show)*(1-smoothstep(.19,.36,show));
                float low=smoothstep(.025,1.23,i.local.y);
                float presence=restore*low*i.energy.w*_Level*min(1,.68+s*.43);
                float lit=.87+.23*i.energy.z+.35*i.energy.y+.29*_Force;
                float3 ice=float3(.135,.695,1.525);
                float3 sea=float3(.033,.27,.956);
                float3 silver=float3(.68,1.26,1.654);
                float3 glass=lerp(sea,ice,.189+.411*grain);
                float3 c;
                float opacity;
                if(i.shape.x<.5)
                {
                    float arch=opening(p);
                    clip(-arch);
                    float2 q=float2(p.x,(p.y-.561)*2.716);
                    float u=length(q);
                    float aa=clamp(max(fwidth(p.x),fwidth(p.y)*2.716)*.72,.002,.079);
                    float2 cell=fold(rot2(q,PI*.125),8);
                    float2 rose=fold(q,4);
                    float cusp=abs(length(cell-float2(.256,0))-.103);
                    float petals=abs(length(rose-float2(.134,0))-.111);
                    float inner=min(abs(u-.413),abs(u-.438));
                    float dial=min(inner,min(cusp,petals));
                    float2 pane=float2(abs(p.x)-.443,p.y*2.-.61);
                    float rib=abs(length(float2(abs(pane.x)+.34,max(0,pane.y)*2))-.739);
                    float grille=abs(abs(pane.x)-.179);
                    float archRib=min(abs(arch+.052),abs(arch+.103));
                    float cutout=1-smoothstep(.012-aa,.012+aa,dial);
                    float mullion=min(max(min(grille,rib),u<.526?.5:pane.y-.19),archRib);
                    mullion=min(mullion,min(max(abs(p.x),p.y-.345),abs(arch+.018)));
                    float lead=cut(mullion,.017,aa);
                    float2 mesh=float2((p.x+p.y*2.3)*3.41,(p.x-p.y*2.3)*3.41);
                    float diamond=min(abs(frac(mesh.x)-.5),abs(frac(mesh.y)-.5));
                    float check=cut(diamond,.037,aa*3.3)*smoothstep(.41,.51,u);
                    float stained=hash2(floor(mesh+.5)+i.shape.z);
                    float pinprick=exp2(-72*u*u);
                    float tracery=exp(-24*dial)*.31+exp(-31*abs(arch+.05))*.27;
                    float crystal=saturate(.128+.712*stained);
                    float glaze=smoothstep(.064,.428,p.y)*(1-.37*check);
                    float3 iridescent=lerp(sea,float3(.392,.367,1.296),crystal);
                    c=iridescent*(.038+.154*crystal)*(.57+.54*s)*glaze;
                    c+=glass*(lead*.36+tracery*.52+cutout*.496);
                    c+=silver*(.6*pinprick+.087*lead+.12*cutout);
                    c*=.65+.38*i.energy.y+.24*i.energy.z;
                    opacity=.146*glaze+.21*cutout+.174*lead;
                }
                else if(i.shape.x<1.5)
                {
                    // True beveled arches. The two lit fillets bracket a recessed stone core.
                    float edge=1-smoothstep(.009,.119,min(i.uv.x,1-i.uv.x));
                    float filet=cut(abs(abs(p.x)-.536),.074,clamp(fwidth(p.x),.038,.29));
                    float block=1-smoothstep(.024,.083,abs(frac(i.uv.y*16.5)-.5));
                    float side=i.shape.w;
                    float core=saturate(1-p.x*p.x);
                    c=lerp(sea,glass,grain)*(.051+.081*side+.077*core);
                    c+=ice*(edge*.384+filet*.293+core*.052);
                    c+=silver*(filet*.123+.057*side);
                    c*=.87+.196*s-.163*block;
                    opacity=.462+.175*filet+.182*edge;
                }
                else
                {
                    // Narrow columns of blue light behind the standards.
                    float2 ray=float2(i.uv.x*12+i.shape.z*56,i.uv.y*.65);
                    float beam=(.38+.667*noise2(ray+t*.099))*(.436+.667*noise2(ray*float2(2.7,1)+t*.13));
                    float edge=saturate(1-p.x*p.x);
                    float veil=edge*edge*edge*beam*(1-smoothstep(.5,1,p.y))*smoothstep(.036,.32,p.y);
                    c=lerp(sea,ice,s)*veil*(.139+.228*i.energy.y);
                    opacity=0;
                }
                float soft=lerp(.585,1,smoothstep(.32,.67,h+.123*s));
                c*=lit*soft;
                c+=silver*(trim*.417);
                return half4(c*presence*i.shape.z,saturate(presence*opacity));
            }
            ENDHLSL
        }
    }
}
