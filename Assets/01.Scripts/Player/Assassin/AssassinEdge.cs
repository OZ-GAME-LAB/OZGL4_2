using System.Collections.Generic;
using UnityEngine;

internal sealed partial class AssassinEffects
{
sealed class DrawSet{
    GameObject root;
    Mesh mesh;
    Material mat;
    MeshRenderer display;
    List<Vector3> vs=new List<Vector3>(2500);List<Vector2> uv=new List<Vector2>(2500);
    List<Color> color=new List<Color>(2500);List<int> tris=new List<int>(11000);
    internal DrawSet(Shader basic,Texture map,bool add,int order,int layer){
        root=new GameObject("Assassin blade "+order){hideFlags=HideFlags.HideAndDontSave,layer=layer};
        mesh=new Mesh{name="Assassin sweep "+order,hideFlags=HideFlags.HideAndDontSave};mesh.MarkDynamic();
        root.AddComponent<MeshFilter>().sharedMesh=mesh;display=root.AddComponent<MeshRenderer>();
        display.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;display.receiveShadows=false;display.enabled=false;
        mat=new Material(basic){name="Assassin blade "+order,hideFlags=HideFlags.HideAndDontSave};
        mat.SetTexture("_BaseMap",map);mat.SetColor("_BaseColor",Color.white);
        mat.SetFloat("_Surface",1f);mat.SetFloat("_Blend",add?2f:0f);
        mat.SetFloat("_SrcBlend",5);mat.SetFloat("_DstBlend",add?1:10);
        mat.SetFloat("_SrcBlendAlpha",1);mat.SetFloat("_DstBlendAlpha",10);
        mat.SetFloat("_ZWrite",0);mat.SetFloat("_Cull",0);mat.SetFloat("_AlphaClip",0);
        mat.SetOverrideTag("RenderType","Transparent");mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        mat.DisableKeyword("_ALPHAPREMULTIPLY_ON");mat.DisableKeyword("_ALPHATEST_ON");
        mat.renderQueue=3000+order; display.sharedMaterial=mat;display.sortingOrder=order;
    }
    public void Clear(){vs.Clear();uv.Clear();color.Clear();tris.Clear();}
    public void Flush(){
       display.enabled=vs.Count>0;
       if(vs.Count==0)return;
       mesh.Clear();mesh.SetVertices(vs);mesh.SetUVs(0,uv);mesh.SetColors(color);mesh.SetTriangles(tris,0,true);
    }
    public void Dispose(){display.enabled=false;Object.Destroy(root);Object.Destroy(mesh);Object.Destroy(mat);}
    public void Vert(Vector3 p,Color c,float u=0f,float v=0f){vs.Add(p);color.Add(c);uv.Add(new Vector2(u,v));}
    void Span(int a,int b,int c,int d){tris.Add(a);tris.Add(b);tris.Add(c);tris.Add(c);tris.Add(d);tris.Add(a);}
    public void Puff(Vector3 p,Vector3 right,Vector3 up,float rot,float w,float h,Color tint,int cell=-1){
        int i=vs.Count;
        float a=Mathf.Cos(rot),b=Mathf.Sin(rot);
        Vector3 x=(a*right+b*up)*w*.5f,y=(a*up-b*right)*h*.5f;
        float s=cell<0?1f:.125f;
        float u=cell<0?0:(cell%8)*s,v=cell<0?0:(7-cell/8)*s;
        Vert(p-x-y,tint,u,v);Vert(p+x-y,tint,u+s,v);Vert(p+x+y,tint,u+s,v+s);Vert(p-x+y,tint,u,v+s);Span(i,i+1,i+2,i+3);
    }
    public void Spark(Vector3 p,Vector3 vel,Vector3 view,float w,Color core){
        var axis=Vector3.Cross(view,vel).normalized*w;
        var tip=core;tip.a*=.14f;var fade=core;fade.a=0;
        int i=vs.Count;
        Vert(p-vel,fade);Vert(p-axis,tip);Vert(p+vel*.29f,core);Vert(p+axis,tip);Span(i,i+1,i+2,i+3);
    }
    public void Next(int row){int i=vs.Count-1;Span(i-row-1,i-row,i,i-1);}
}

    readonly Transform root,pelvis,left,right;
    DrawSet trail, light, fog, wisp;
    Camera view;
    Vector3 direction, side, start;
    static readonly Color amber=new Color(1f,.60f,.235f);
    static float Rand(int n) => Mathf.Repeat(Mathf.Sin(n*85.219f+7.58f)*24739.919f,1f);
    bool phaseOn;
    struct Swap {public Renderer obj; public Material[] original,fade;}
    List<Swap> swaps=new List<Swap>();
    List<Material> cover=new List<Material>();
    struct Blade { public Vector3 near,tip;public float power,frame; }
    readonly List<Blade>[] twins={new List<Blade>(18),new List<Blade>(18)};
    static readonly float[] bands={0,.13f,.43f,.69f,.79f,.835f,.865f,.9f,1f};
    static readonly float[] opacity={0,.065f,.21f,.34f,.55f,.96f,.87f,.36f,0};
    static readonly Color moss=new Color(.017f,.128f,.121f);
    static readonly Color jade=new Color(.07f,.52f,.38f);
    static readonly Color pearl=new Color(.83f,1f,.92f);

    static Color Alpha(Color c,float amount){c.a=amount;return c;}
    static float Gate(float x,float start,float end){return Mathf.SmoothStep(0,1,Mathf.InverseLerp(start,end,x));}
    static float Window(float t,float a,float b,float c,float d){return Gate(t,a,b)*(1-Gate(t,c,d));}

    void PrepareEdges(Shader shader)
    {
        var erosion=Resources.Load<Shader>("LuciaDissolve");

        if(erosion && erosion.isSupported){
            var mats=new Dictionary<Material,Material>();
            foreach(var part in root.GetComponentsInChildren<Renderer>(false)){
               if(part.forceRenderingOff||!part.enabled)continue;
               var src=part.sharedMaterials;var dest=new Material[src.Length];
               for(int j=0;j<src.Length;j++){
                  if(!src[j])continue;
                  if(!mats.TryGetValue(src[j],out var fade)){
                       fade=new Material(erosion){hideFlags=HideFlags.HideAndDontSave};
                       fade.CopyPropertiesFromMaterial(src[j]);cover.Add(fade);mats[src[j]]=fade;
                  }
                  dest[j]=fade;
               }
               swaps.Add(new Swap{obj=part,original=src,fade=dest});
            }
        }
        int layer=root.gameObject.layer;
        if (set.smoke && set.wisp)
        {
            fog = new DrawSet(shader, set.smoke, false, 4, layer);
            wisp = new DrawSet(shader, set.wisp, false, 5, layer);
        }
        trail=new DrawSet(shader,Texture2D.whiteTexture,false,6,layer);
        light=new DrawSet(shader,Texture2D.whiteTexture,true,7,layer);

    }
    void Erode(float phase,bool exit){
        if(cover.Count==0)return;
        if(phaseOn!=(phase>0)){
           phaseOn=phase>0;
           foreach(var p in swaps)if(p.obj)p.obj.sharedMaterials=phaseOn?p.fade:p.original;
        }
        if(!phaseOn)return;
        var c=pelvis.position; c.y=root.position.y;
        foreach(var m in cover){
           m.SetVector("_Root",new Vector4(c.x,c.y,c.z,exit?1:-1));
           m.SetFloat("_Phase",phase);m.SetColor("_Vein",new Color(.11f,.87f,.63f));
           m.SetVector("_VeilSpace",new Vector4(root.forward.x,root.forward.z,1f,0));
        }
    }
    static Vector3 Cat(Vector3 a,Vector3 b,Vector3 c,Vector3 d,float t){
       return b+.5f*t*(c-a+t*(2*a-5*b+4*c-d+t*(3*b-a-3*c+d)));
    }
    internal static void BladeSegment(Transform hand,int which,out Vector3 near,out Vector3 tip){
       near=hand.TransformPoint(new Vector3(which==0?-.036f:.036f,.068f,-.098f));
       tip=hand.TransformPoint(new Vector3(which==0?-.014f:.059f,.068f,-.366f));
    }
    void Edge(Transform hand,int which,float f,float gate,bool cut){
       BladeSegment(hand,which,out var near,out var tip);
       var line=twins[which];
       // 근접 베기는 원본 클립의 프레임을 기준으로 한다. 저사양에서도 빠른 검끝이 순간이동으로 처리되지 않는다.
       const float life=5.8f;
       // 3배속 30fps에서는 한 번에 원본 6프레임을 지난다. 한 구간은 남겨서
       // 5.8프레임까지만 그린다. 동작이 바뀌면 Begin에서 두 목록을 비운다.
       if(cut && line.Count>0 && (f<line[0].frame || f-line[0].frame>life*2f))line.Clear();
       // 히트스톱에서 같은 자세가 여러 번 들어오면 맨 앞의 표본만 갱신한다.
       if(cut && line.Count>0 && (f-line[0].frame<.0001f ||
           line.Count>1 && f-line[1].frame<.83f))line.RemoveAt(0);
       float dt=cut && line.Count>0 ? Mathf.Max(.125f,f-line[0].frame) : 1f;
       float distance=line.Count==0?0:Vector3.Distance(tip,line[0].tip);
       float power=gate*Mathf.Lerp(.25f,1f,Gate(distance/dt,.055f,.29f));
       // 60fps보다 조밀한 표본에서는 기존 순간이동 기준을 더 좁히지 않는다.
       if(distance>1.12f*Mathf.Clamp(dt,1f,3f))line.Clear();
       line.Insert(0,new Blade{near=near,tip=tip,power=power,frame=f});
       if(cut)
       {
           while(line.Count>3 && f-line[line.Count-3].frame>=life)
               line.RemoveAt(line.Count-1);
       }
       else if(line.Count>8)line.RemoveAt(8);
       if(line.Count<2||gate==0 && line.TrueForAll(Empty))return;
       int seg=0;
       for(int i=0;i<line.Count-1;i++){
          var a=line[Mathf.Max(i-1,0)];var b=line[i];var c=line[i+1];var d=line[Mathf.Min(i+2,line.Count-1)];
          // 같은 시간 폭에는 같은 수의 띠를 그려 고주사율에서 정점이 불어나지 않게 한다.
          if(cut && f-b.frame>=life)break;
          int detail=cut ? Mathf.Clamp(Mathf.RoundToInt((b.frame-c.frame)*6),1,15) : 6;
          for(int j=0;j<detail;j++,seg++){
             float u=(float)j/detail;
             float age=(cut ? f-Mathf.Lerp(b.frame,c.frame,u) : i+u)/life;
             var from=Cat(a.near,b.near,c.near,d.near,u);
             var to=Cat(a.tip,b.tip,c.tip,d.tip,u);
             float amount=Mathf.Lerp(b.power,c.power,u)*(1-Gate(age,0,1));
             var dir=to-from;
             for(int y=0;y<bands.Length;y++){
                float w=bands[y];
                float pos=1f+(w-.85f)*Mathf.Lerp(1.36f,.24f,Gate(age,.02f,1));
                var point=from+dir*pos;
                var col=Color.Lerp(moss,jade,Gate(w,.12f,.85f));
                col=Color.Lerp(col,pearl,Window(w,.70f,.834f,.86f,.93f));
                col.a=Mathf.Clamp01(amount*opacity[y]);
                trail.Vert(point,col);
                if(y>0&&seg>0)trail.Next(bands.Length);
             }
             var tint=which==0?new Color(.32f,1,.85f):new Color(.65f,1,.83f);
             light.Vert(to-.028f*dir,Alpha(tint,0));
             light.Vert(to,Alpha(tint,amount*.86f));if(seg>0)light.Next(3);
             light.Vert(to+.08f*dir,Alpha(tint,0));
             if(seg>0)light.Next(3);
          }
       }
    }

    void Cloud(Vector3 origin,float age,float life,bool entry){
       if(age<=0||age>=life)return;
       float t=age/life,fade=Window(t,0,.15f,.36f,1);
       Vector3 right=view.transform.right,up=view.transform.up;
       var dir=entry?-direction:direction;
       float s=entry?.87f:1f;
       for(int i=0;i<7;i++){
          float a=Rand(i+10),b=Rand(i+30),r=Rand(i+4);
          float curl=r*6.28f+t*(entry?2.7f:-2.7f);
          float dist=(.11f+.32f*t)*s;
          var c=origin+side*(dist*Mathf.Sin(curl))+dir*(.13f*(i-2)+t*.49f)+Vector3.up*(.21f+b*(.42f+.38f*t)+.34f*t);
          float w=(.17f+.73f*Gate(t,0,.31f)+.29f*t)*(.84f+.55f*r)*s;
          var shade=Color.Lerp(new Color(.012f,.024f,.027f),new Color(.098f,.19f,.164f),a*a);
          fog.Puff(c,right,up,curl*.48f+a*4,w,w*.91f,Alpha(shade,.69f*fade));
       }
       for(int j=0;j<4;j++){
          int cell=Mathf.Clamp((int)(4+t*46+j*1.7f),0,63);
          var c=origin+side*(.35f*Mathf.Sin(j*2.4f+t*1.2f))+dir*(.43f*t+.135f*j)+Vector3.up*(.52f+.38f*t+.1f*(j%2));
          var a=Color.Lerp(new Color(.08f,.17f,.16f),new Color(.58f,.84f,.76f),j*.31f);
          wisp.Puff(c,right,up,(j-1.8f)*.72f+(t-.3f)*.72f,(1.23f+.87f*t)*s,(1.51f+1.14f*t)*s,Alpha(a,.82f*fade),cell);
       }
       for(int i=0;i<10;i++){
          float a=Rand(i+53),b=Rand(i+65),z=Rand(i+17);
          var v=side*((a-.5f)*1.32f)+dir*(b*.92f)+Vector3.up*(.36f+z*.95f);
          var p=origin+v*(.18f+t*.87f)+Vector3.up*(.39f+a*.24f-t*t*.35f);
          light.Spark(p,v*.093f,view.transform.forward,.014f,Alpha((i%4==1)?amber:pearl,.84f*fade*(1-t)));
       }
    }
    void Fog(float f,float arrival){
       float amount=Window(f,3f,8f,10.3f,16.6f);
       Erode(amount,f<=9.5f);
       var home=start+direction*.42f;
       var arrive=start+direction*arrival;
       Cloud(home,f-2.6f,23.1f,false);
       Cloud(arrive,f-9.1f,19.6f,true);
       for(int j=0;j<5;j++){
          float t=(f-5.7f-j*1.08f)/14f;
          if(t<0||t>=1)continue;
          float fade=Window(t,0,.18f,.26f,1);
          var center=Vector3.Lerp(home,arrive,(j+.5f)/5)+Vector3.up*(.52f+.13f*Mathf.Sin(j*2.13f)+t*.33f)+side*(Rand(j+70)-.5f)*.51f+direction*t*.46f;
          wisp.Puff(center,view.transform.right,view.transform.up,-.86f+t*.23f,.75f+t,1.18f+t,Alpha(new Color(.23f,.56f,.45f),fade*.83f),Mathf.Min(62,(int)(7+45*t)));
          fog.Puff(center,view.transform.right,view.transform.up,.38f,.77f+t*.29f,.59f+t*.37f,Alpha(new Color(.02f,.043f,.048f),fade*.66f));
       }
    }
    static bool Empty(Blade b) => b.power<.01f;
    // 12/26 전찬우 · 단검에서 공격자 쪽으로만 짧게 뻗는 궤적. 원거리에서는 끝이 먼저 날아간다. AI 검토 시 사용자에게 공유.
    void ReturnBlade(float frame, Vector3 target)
    {
        float time = frame - AssassinActor.RiposteFrame;
        if (!view || time <= -6 || time >= 4) return;
        if (startPoint == default) startPoint = (left.position + right.position) * .5f;
        var delta = target - startPoint;
        float distance = delta.magnitude;
        if (distance < .15f) return;
        var across = Vector3.Cross(view.transform.forward, delta).normalized;
        float head = Mathf.Clamp01(1 + time / 6);
        float tail = Mathf.Max(0, head - Mathf.Min(.84f, 1.86f / distance) * (1 - Gate(time, 0, 4)));
        float fade = Window(time, -6, -2, 0, 4);
        for (int i = 0; i <= 14; ++i)
        {
            float u = i / 14f;
            float x = Mathf.Lerp(tail, head, u);
            var p = startPoint + delta * x + across * (x * (1 - x) * Mathf.Min(distance * .75f, 1.85f));
            float taper = Mathf.Sin(Mathf.PI * u);
            float width = .014f + .067f * taper;
            float alpha = taper * fade * (.45f + u);
            light.Vert(p - across * width * 2, Alpha(jade, 0));
            light.Vert(p - across * width * .28f, Alpha(jade, alpha * .78f));
            if (i > 0) light.Next(5);
            light.Vert(p, Alpha(pearl, alpha));
            if (i > 0) light.Next(5);
            light.Vert(p + across * width * .26f, Alpha(jadeMist, alpha * .65f));
            if (i > 0) light.Next(5);
            light.Vert(p + across * width, Alpha(jade, 0));
            if (i > 0) light.Next(5);
        }
    }

    // void Edges(float f, float strength, bool actionMist = false, float arrival = 0)
    void Edges(float f, float strength, bool actionMist = false, float arrival = 0, Vector3 riposte = default, bool showMist = true)
    {
        trail.Clear();
        light.Clear();
        if (fog != null && actionMist)
        {
            fog.Clear();
            wisp.Clear();
            if (showMist && view && f < 33) Fog(f, arrival);
            fog.Flush();
            wisp.Flush();
        }
        Edge(left,0,f,strength,actionMist);
        Edge(right,1,f,strength,actionMist);
        if (riposte != default) ReturnBlade(f, riposte);
        trail.Flush();
        light.Flush();
    }
}
