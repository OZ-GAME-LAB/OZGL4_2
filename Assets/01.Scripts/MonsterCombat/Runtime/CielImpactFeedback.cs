using System;
using UnityEngine;

[DefaultExecutionOrder(290), DisallowMultipleComponent]
public sealed class CielImpactFeedback : MonoBehaviour
{
    [Range(0,1)] public float volume = .82f;
    [Range(.5f,2f)] public float size = 1;
    public AudioClip unspool, silk, curse, sweep, gust, voidCast, shroud;
    public AudioClip dagger, arrowHit, chainHit, heavyHit, blade;
#if UNITY_EDITOR
    void Reset() => Assign();
    [ContextMenu("Assign existing Ciel sounds")]
    public void Assign()
    {
        const string ui = "Assets/05.Art/UI/";
        AudioClip Load(string path)
        {
            var clip = UnityEditor.AssetDatabase.LoadAssetAtPath<AudioClip>(ui+path+".wav");
            if (!clip) Debug.LogWarning("Missing "+path,this);
            return clip;
        }
        AudioClip Item(string name) => Load("Audio/Items/"+name);
        unspool=Load("Resources/GameLab/StoryMix/Unspool");
        silk=Load("Resources/GameLab/Dressing/chimeSilk");
        curse=Item("curse"); sweep=Item("sweep"); gust=Item("gust");
        voidCast=Item("voidCast"); shroud=Item("shroud");
        dagger=Item("dagger"); arrowHit=Item("arrowHit"); chainHit=Item("chainHit");
        heavyHit=Item("heavyHit"); blade=Item("blade");
        UnityEditor.EditorUtility.SetDirty(this);
    }
#endif
    AudioSource source;
    AudioListener owned;
    CielEntrance intro;
    CielPhaseTwo phase;
    bool entering, transforming;
    ICielPattern[] attacks;
    readonly Action[] handlers = new Action[4];
    readonly int[] states = new int[4];
    Material mat;
    Mesh mesh;
    GameObject quad;
    float start, duration;
    int echoes;
    Vector3 center;
    float burstSize;
    void Awake()
    {
        source = gameObject.AddComponent<AudioSource>();
        source.playOnAwake=false;
        source.spatialBlend=0;
        intro=GetComponent<CielEntrance>();
        phase=GetComponent<CielPhaseTwo>();
        attacks=new ICielPattern[]{GetComponent<CielFirstStitch>(),GetComponent<CielNeedleRain>(),
            GetComponent<CielVerticalStitch>(),GetComponent<CielFinalCut>()};
        var shader=Resources.Load<Shader>("CielThread/CielImpact");
        if (!shader || !shader.isSupported) { Debug.LogWarning("Missing CielImpact shader",this); return; }
        mat=new Material(shader);
        quad=new GameObject("Ciel | Impact");
        quad.layer=gameObject.layer;
        mesh=new Mesh { name="Ciel impact quad" };
        mesh.vertices=new[]{new Vector3(-.5f,-.5f),new Vector3(.5f,-.5f),new Vector3(.5f,.5f),new Vector3(-.5f,.5f)};
        mesh.uv=new[]{Vector2.zero,Vector2.right,Vector2.one,Vector2.up};
        mesh.triangles=new[]{0,1,2,0,2,3};
        quad.AddComponent<MeshFilter>().sharedMesh=mesh;
        var renderer=quad.AddComponent<MeshRenderer>();
        renderer.sharedMaterial=mat;
        renderer.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
        renderer.receiveShadows=false;
        quad.SetActive(false);
    }

    void OnEnable()
    {
        if (GetComponent<CielQuarterViewDemo>() && Camera.main)
        {
            bool listening=false;
            foreach(var listener in FindObjectsByType<AudioListener>(FindObjectsSortMode.None))
                listening |= listener.isActiveAndEnabled;
            if (!listening && !Camera.main.GetComponent<AudioListener>())
                owned=Camera.main.gameObject.AddComponent<AudioListener>();
        }
        for(int i=0;i<4;i++)
        {
            int index=i;
            states[i]=0;
            handlers[i]=()=>Impact(index);
            if (attacks[i]!=null) attacks[i].CombatImpact+=handlers[i];
        }
    }
    void Sound(AudioClip clip,float gain)
    {
        if (clip && volume>0) source.PlayOneShot(clip,gain*volume);
    }
    void Impact(int id)
    {
        var target=attacks[id].CombatTarget;
        if (!isActiveAndEnabled || !target) return;
        center=target.position;
        echoes=0;
        start=Time.time;
        duration=id<2?.32f:.42f;
        burstSize=id==0?2.05f:id==1?1.95f:id==2?2.65f:3.1f;
        if (mat) mat.SetFloat("_Kind",id);
        switch(id)
        {
            case 0: Sound(dagger,.86f); break;
            case 1: Sound(arrowHit,.76f); echoes=2; duration=.48f; break;
            case 2: Sound(chainHit,.8f); Sound(heavyHit,.58f); break;
            case 3: Sound(blade,.86f); Sound(heavyHit,.62f); break;
        }
    }
    void LateUpdate()
    {
        bool now=intro && intro.IsPlaying;
        if(now && !entering) Sound(unspool,.65f);
        entering=now;
        now=phase && phase.IsTransitioning;
        if(now && !transforming) Sound(curse,.68f);
        transforming=now;
        for(int i=0;i<4;i++)
        {
            var p=attacks[i];
            if(p==null || !p.IsPlaying || !p.CombatTarget) { states[i]=0; continue; }
            if(states[i]==0) { Sound(silk,.44f); states[i]=1; }
            if(p.IsReady) states[i]=2;
            else if(states[i]==2)
            {
                states[i]=3;
                Sound(i==0?sweep:i==1?gust:i==2?voidCast:shroud,.52f);
            }
        }
        float age=Time.time-start;
        if(echoes>0 && age>=(3-echoes)*.087f)
        {
            Sound(arrowHit,echoes==2?.48f:.34f);
            echoes--;
        }
        if(!quad) return;
        if(age>=duration || !Camera.main) { if(quad.activeSelf) quad.SetActive(false); return; }
        var view=Camera.main.transform;
        quad.transform.SetPositionAndRotation(center-view.forward*.16f,view.rotation);
        quad.transform.localScale=Vector3.one*size*burstSize;
        mat.SetFloat("_Age",age/duration);
        if(!quad.activeSelf) quad.SetActive(true);
    }
    void OnDisable()
    {
        for(int i=0;i<4;i++)
            if(attacks[i]!=null) attacks[i].CombatImpact-=handlers[i];
        if(source) source.Stop();
        if(quad) quad.SetActive(false);
        echoes=0; duration=0;
        if(owned) { owned.enabled=false; Destroy(owned); }
    }
    void OnDestroy()
    {
        if(quad) Destroy(quad);
        if(mesh) Destroy(mesh);
        if(mat) Destroy(mat);
        if(source) Destroy(source);
    }
}
