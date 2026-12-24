using UnityEngine;
using MagicaCloth2;

namespace P09Lucia
{
    // Keep the metal links rigid while following the directions sampled by BoneCloth.
    [DisallowMultipleComponent]
    public sealed class P09LuciaChain : MonoBehaviour
    {
        [SerializeField] Transform[] links;
        [SerializeField] Vector3[] offsets;
        [SerializeField] MagicaCloth solver;
        readonly Vector3[] directions = new Vector3[4];
        readonly Quaternion[] rotations = new Quaternion[4];

#if UNITY_EDITOR
        public void Configure(MagicaCloth cloth, Transform root)
        {
            solver = cloth;
            links = new Transform[5];
            offsets = new Vector3[4];
            links[0] = root;
            for (int i = 0; i < 4; ++i)
            {
                if (links[i].childCount != 1) throw new System.InvalidOperationException(links[i].name);
                links[i + 1] = links[i].GetChild(0);
                offsets[i] = links[i + 1].localPosition;
            }
        }
#endif
        void OnEnable()
        {
            if (Application.isPlaying)
            {
                MagicaManager.OnPostSimulation -= Constrain;
                MagicaManager.OnPostSimulation += Constrain;
            }
        }
        void OnDisable() => MagicaManager.OnPostSimulation -= Constrain;
        void Constrain()
        {
            if (!solver || !solver.isActiveAndEnabled || !solver.IsValid() || !solver.Process.IsRunning()) return;
            if (links == null || links.Length != 5 || offsets == null || offsets.Length != 4) return;
            for (int i = 0; i < 4; ++i)
            {
                Transform a = links[i], b = links[i + 1];
                if (!a || !b) return;
                var v = (b.position - a.position).normalized;
                var source = a.TransformVector(offsets[i]).normalized;
                if (v.sqrMagnitude < .5f) v = source;
                if (i > 0) v = Vector3.RotateTowards(directions[i-1], v, 44f * Mathf.Deg2Rad, 0f);
                directions[i] = v;
                rotations[i] = Quaternion.FromToRotation(source, v) * a.rotation;
            }
            for (int i = 0; i < 4; ++i)
            {
                links[i].rotation = rotations[i];
                links[i+1].localPosition = offsets[i];
            }
        }
    }
}

