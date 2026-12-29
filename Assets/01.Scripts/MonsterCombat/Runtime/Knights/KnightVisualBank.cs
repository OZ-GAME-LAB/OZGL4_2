using System;
using UnityEngine;
using OZGL4.Monsters.Knights.Visual;
namespace OZGL4.Monsters.Knights {
 public sealed class KnightVisualBank : ScriptableObject {
  public SourceSet source;
 }
}
namespace OZGL4.Monsters.Knights.Visual {
[Serializable] public sealed class FragmentCloud { public Mesh mesh; public Vector3[] vertices; }
[Serializable]
public sealed class SourceSet {
 public FragmentCloud[] clouds;
 public Vector3 shieldBar;
 public float scale;
 public KnightRegalia[] sets;
 public AnimationClip[] clips;
 public MonsterPerformance[] skills;
 public Material[] steel;
 public Shader cinder, aura, iron, glowShader;
 public TextAsset tile;
 public TextAsset effects, takes;
 public AnimationClip Clip(string n)=>Array.Find(clips,c=>c.name==n);
 public MonsterPerformance Performance(string n)=>Array.Find(skills,c=>c.name==n);
}
public sealed class Studio {
 public readonly Camera cam;
 public readonly Vector3 spot;
 public readonly Quaternion heading;
 public Quaternion rot => cam.transform.rotation;
 public readonly SourceSet set;
 readonly Func<Vector3,float> height;
 internal Studio(SourceSet data,Camera camera,Transform slot,Func<Vector3,float> floor) {
  cam=camera; spot=slot.position; heading=slot.rotation; set=data; height=floor;
 }
 public float Alt(Vector3 p)=>height==null?spot.y:height(p);
 public static void Cleanup(UnityEngine.Object obj){
  if(!obj)return;
  if(Application.isPlaying)UnityEngine.Object.Destroy(obj);
  else UnityEngine.Object.DestroyImmediate(obj);
 }
}
}
