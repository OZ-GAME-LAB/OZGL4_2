#if UNITY_EDITOR
using System;
using TMPro;
using GameLab.UI;
using UnityEditor;
using UnityEngine;
using UnityEngine.InputSystem;

namespace GameLab.Tools.StageMapSlicer
{
    // Unity Play 전용. 씬과 원본 TerrainData는 변경하지 않음
    public sealed partial class BattleStageTuner : MonoBehaviour
    {
        [Serializable]
        struct Frame
        {
            public Vector3 shift;
            public float scale, pitch, yaw, range, rise, pan, fov;
        }

        BattleHud hud;
        Camera view;
        Light sun;
        Quaternion sunRotation;
        Transform map;
        Terrain terrain;
        TerrainData source, scaled;
        TerrainCollider surface;
        TreeInstance[] trees, resized;
        Transform[] actors;
        Vector3[] starts;
        Vector3 origin, terrainOrigin;
        Transform[] groups;
        Vector3[] groupScale, groupOffset;
        Frame initial, current, saved;
        string key;

        BattleStageDirector director;
        int index;
        TMP_Text mapLabel;

        internal void ResetLayout()
        {
            if (!map) return;
            if (sun) sun.transform.rotation = sunRotation;
            if (current.scale != 1 || current.shift != Vector3.zero) PlaceMap(initial);
            if (scaled) Destroy(scaled);
            scaled = null;
            trees = resized = null;
        }

        // internal void Bind(BattleStageDirector owner, BattleStageSet.Layout layout, Terrain floor, Transform player)
        internal void Bind(BattleStageDirector owner, BattleStageSet.Layout layout, Terrain floor, Transform player, float distance)
        {
            director = owner;
            var set = owner.stages;
            index = set.IndexOf(layout);
            var spawner = owner.catalog.source;
            hud = owner.hud;
            view = owner.view;
            map = floor.GetComponentInParent<StageLightingSettings>().transform;
            sun = RenderSettings.sun;
            if (sun) sunRotation = sun.transform.rotation;
            origin = map.position;
            terrain = floor;
            terrainOrigin = terrain.transform.position;
            source = terrain.terrainData;
            surface = terrain.GetComponent<TerrainCollider>();
            var objects = new System.Collections.Generic.List<Transform>();
            foreach (Transform child in map)
                if (!terrain.transform.IsChildOf(child)) objects.Add(child);
            groups = objects.ToArray();
            groupScale = Array.ConvertAll(groups, g => g.localScale);
            groupOffset = Array.ConvertAll(groups, g => g.localPosition);

            // 스폰 지점과 플레이어의 원래 지면 간격 유지
            var points = new System.Collections.Generic.List<Transform> { player };
            using (var so = new SerializedObject(spawner))
            {
                void Add(SerializedProperty p)
                {
                    if (p?.objectReferenceValue is Transform t && !points.Contains(t)) points.Add(t);
                }
                foreach (var name in new[] { "points", "pairPoints" })
                {
                    var p = so.FindProperty(name);
                    for (int i = 0; i < p.arraySize; i++) Add(p.GetArrayElementAtIndex(i));
                }
                Add(so.FindProperty("singlePoint"));
            }
            actors = points.ToArray();
            starts = Array.ConvertAll(actors, a => a.position);
            initial = new Frame {
                scale = 1, pitch = layout.pitch, yaw = Mathf.DeltaAngle(0, layout.yaw),
                // range = layout.range, fov = layout.fov, rise = layout.rise, pan = layout.pan
                range = distance, fov = layout.fov, rise = layout.rise, pan = layout.pan
            };
            key = "GameLab.StageView.2." + Hash128.Compute(Application.dataPath + gameObject.scene.path +
                layout.prefab.name + origin.ToString("F4") + JsonUtility.ToJson(initial));
            current = saved = initial;
            if (EditorPrefs.HasKey(key))
            {
                saved = JsonUtility.FromJson<Frame>(EditorPrefs.GetString(key));
                SetFrame(saved);
            }
            if (window)
            {
                mapLabel.text = $"Stage {index+1:00}";
                status.text = EditorPrefs.HasKey(key) ? "저장한 구도" : "기본 구도";
                foreach (var refresh in sync) refresh();
            }
        }

        void SetFrame(Frame frame)
        {
            if (frame.scale != current.scale || frame.shift != current.shift) PlaceMap(frame);
            var orientation = Quaternion.Euler(frame.pitch, frame.yaw, 0);
            var target = Vector3.up * frame.rise + orientation * Vector3.right * frame.pan;
            view.transform.SetPositionAndRotation(target - orientation * Vector3.forward * frame.range, orientation);
            view.fieldOfView = frame.fov;
            // 좌우로 구도를 돌려도 몬스터 앞광 유지
            if (sun) sun.transform.rotation = Quaternion.AngleAxis(frame.yaw - initial.yaw, Vector3.up) * sunRotation;
            current = frame;
            hud.InvalidateSilhouettes();
        }

        void PlaceMap(Frame frame)
        {
            float factor = frame.scale;
            Vector3 Translate(Vector3 p) => p * factor + frame.shift;
            map.position = Translate(origin);
            terrain.transform.position = Translate(terrainOrigin);
            if (current.scale != factor)
            {
                for (int i = 0; i < groups.Length; i++)
                {
                    groups[i].localScale = groupScale[i] * factor;
                    groups[i].localPosition = groupOffset[i] * factor;
                }
                ScaleGround(factor);
            }
            for (int i = 0; i < actors.Length; i++)
            {
                Vector3 at = starts[i];
                at.y += terrain.transform.position.y - terrainOrigin.y + terrain.SampleHeight(at) -
                    source.GetInterpolatedHeight((at.x - terrainOrigin.x) / source.size.x, (at.z - terrainOrigin.z) / source.size.z);
                actors[i].position = at;
            }
        }

        void ScaleGround(float factor)
        {
            // Terrain 크기는 Transform 배율과 별개. 트리의 정규화 좌표는 유지
            if (factor != 1f)
            {
                if (!scaled)
                {
                    scaled = Instantiate(source);
                    scaled.hideFlags = HideFlags.DontSave;
                    trees = source.treeInstances;
                    resized = new TreeInstance[trees.Length];
                }
                scaled.size = source.size * factor;
                for (int i = 0; i < trees.Length; i++)
                {
                    resized[i] = trees[i];
                    resized[i].widthScale *= factor;
                    resized[i].heightScale *= factor;
                }
                scaled.SetTreeInstances(resized, false);
            }
            terrain.terrainData = factor == 1f ? source : scaled;
            if (surface) surface.terrainData = terrain.terrainData;
            terrain.Flush();
        }

        void OnDestroy()
        {
            if (window) Destroy(window.gameObject);
            if (scaled) Destroy(scaled);
        }

        void Update()
        {
            if (!hud || !hud.isActiveAndEnabled || !view) return;
            if (Keyboard.current?.f3Key.wasPressedThisFrame == true)
            {
                if (!window) CreateWindow();
                else window.gameObject.SetActive(!window.gameObject.activeSelf);
                window.SetAsLastSibling();
            }
        }
    }
}
#endif
