using UnityEngine;

namespace OZGL4.Monsters
{
    // 흑룡의 기존 리그에서 날개 관절과 막의 접힘만 보정한다. 재생 속도는 기존 전투 연출을 따른다.
    [PreferBinarySerialization]
    public sealed class BlackDragonForm : ScriptableObject
    {
        [System.Serializable]
        public sealed class Track
        {
            public TextAsset motion;
            public Quaternion[] rotations;
            public Vector2[] weights;
        }

        public BossPhaseAsset phase;
        public Mesh body, head;
        public int[] joints;
        public Track idle, shift;
        public Track[] actions;

        internal sealed class Instance
        {
            readonly BlackDragonForm form;
            readonly MonsterSpeedProfile profile;
            readonly SkinnedMeshRenderer body, head;
            readonly Mesh bodySource, headSource;
            readonly Transform[] wings;
            readonly Quaternion[] original;
            readonly int membrane, tuck;
            bool posed;
            float idleFrame, strength;

            internal static Instance Bind(MonsterSpeedProfile profile, MonsterAppearance view, Transform[] rig)
            {
                if (rig == null) return null;
                var form = Resources.Load<BlackDragonForm>("GameLab/BlackDragonForm");
                if (!form || form.phase != profile.phaseAsset || !form.body || !form.head) return null;
                var all = view.Facing.GetComponentsInChildren<SkinnedMeshRenderer>(true);
                var body = System.Array.Find(all, r => r.enabled && r.name == "Body");
                var head = System.Array.Find(all, r => r.enabled && r.name == "HeadB");
                if (!body || !head || !body.sharedMesh || !head.sharedMesh ||
                    body.sharedMesh.vertexCount != form.body.vertexCount ||
                    head.sharedMesh.vertexCount != form.head.vertexCount) return null;
                return new Instance(form, profile, body, head, rig);
            }

            Instance(BlackDragonForm form, MonsterSpeedProfile profile, SkinnedMeshRenderer body,
                SkinnedMeshRenderer head, Transform[] rig)
            {
                this.form = form;
                this.profile = profile;
                this.body = body;
                this.head = head;
                bodySource = body.sharedMesh;
                headSource = head.sharedMesh;
                wings = System.Array.ConvertAll(form.joints, i => rig[i]);
                original = new Quaternion[wings.Length];
                membrane = form.body.GetBlendShapeIndex("Membrane");
                tuck = form.body.GetBlendShapeIndex("Tuck");
                body.sharedMesh = form.body;
                head.sharedMesh = form.head;
            }

            internal bool Owns(SkinnedMeshRenderer part) => part == body || part == head;

            internal void Restore()
            {
                if (!posed) return;
                for (int i = 0; i < wings.Length; i++)
                    if (wings[i]) wings[i].localRotation = original[i];
                if (body && body.sharedMesh == form.body)
                {
                    body.SetBlendShapeWeight(membrane, 0);
                    body.SetBlendShapeWeight(tuck, 0);
                }
                posed = false;
            }

            internal void Animate(ChaTierView stage, MonsterUnit unit, MonsterAppearance view, float frame)
            {
                if (!unit || unit.IsDead || !view || !view.isActiveAndEnabled) return;
                var motion = stage.Airborne?.Playing == true && stage.PlayingKey is { } key
                    ? profile.CastFor(key)?.motion : null;
                // 입장과 그로기, 2페이즈 전용 기술은 원래 클립의 날갯짓을 유지한다.
                bool free = !view.IsGroggy && !view.EnteringField;
                strength = Mathf.MoveTowards(strength, free ? 1 : 0, Time.deltaTime * 5);
                float weight = strength;
                var beat = stage.PatternBeat;
                if (beat?.FlightMotion && beat.Actor == unit)
                {
                    Present(false, beat.FlightMotion, beat.FlightFrame, weight);
                    return;
                }
                if (beat != null && beat.Actor == unit && !beat.Dissipates)
                {
                    var edge = Mathf.Min(beat.Phase, 1 - beat.Phase);
                    weight *= 1 - Mathf.SmoothStep(0, 1, edge / .16f);
                }
                Present(false, motion, frame, weight);
            }

            internal void TransformPhase(float frame) => Present(true, null, frame, 1);

            void Present(bool transition, TextAsset motion, float frame, float weight)
            {
                if (!body || body.sharedMesh != form.body) return;
                var track = transition ? form.shift : form.idle;
                if (motion)
                {
                    foreach (var action in form.actions)
                        if (motion == action.motion) { track = action; break; }
                }
                if (track == form.idle)
                {
                    idleFrame = (idleFrame + Time.deltaTime * 30) % (track.weights.Length - 1);
                    frame = idleFrame;
                }
                frame = Mathf.Clamp(frame, 0, track.weights.Length - 1);
                int a = (int)frame, b = Mathf.Min(a + 1, track.weights.Length - 1);
                float t = frame - a;
                var amount = Vector2.Lerp(track.weights[a], track.weights[b], t) * weight;
                body.SetBlendShapeWeight(membrane, amount.x);
                body.SetBlendShapeWeight(tuck, amount.y);
                if (weight <= 0) return;
                for (int i = 0; i < wings.Length; i++)
                {
                    var joint = wings[i];
                    original[i] = joint.localRotation;
                    var rotation = Quaternion.Slerp(track.rotations[a * wings.Length + i],
                        track.rotations[b * wings.Length + i], t);
                    joint.localRotation = Quaternion.Slerp(original[i], rotation, weight);
                }
                posed = true;
            }

            internal void Release()
            {
                Restore();
                if (body && body.sharedMesh == form.body) body.sharedMesh = bodySource;
                if (head && head.sharedMesh == form.head) head.sharedMesh = headSource;
            }
        }
    }
}
