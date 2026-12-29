using UnityEngine;
using static UnityEngine.Mathf;
using static UnityEngine.Vector3;

namespace GameLab.UI
{
    internal sealed partial class BossMatter
    {
        // Cache only live joints. A hatch replaces the escort model, so never keep sockets by slot.
        sealed class Rig
        {
            internal readonly Transform root, breast, spine, throat, neck, crest;
            internal readonly Transform leftClaw, rightClaw;
            internal readonly Arm left, right;

            internal Rig(Transform model, bool dragon)
            {
                root = model;
                var bones = model.GetComponentsInChildren<Transform>(true);
                string prefix = dragon ? "YoungDragon" : "Treant";
                Transform Find(string joint)
                {
                    string name = prefix + joint;
                    foreach (var bone in bones) if (bone.name == name) return bone;
                    return null;
                }
                Arm Socket(string side) => dragon
                    ? new Arm(Find(side + "Wing1"), Find(side + "Wing2"), Find(side + "WingPalm"))
                    : new Arm(Find(side + "Upperarm"), Find(side + "Forearm"), Find(side + "Palm"));
                left = Socket("L");
                right = Socket("R");
                breast = Find("Ribcage");
                spine = Find("Spine2");
                if (dragon)
                {
                    leftClaw = Find("LArmPalm");
                    rightClaw = Find("RArmPalm");
                    throat = Find("Neck1");
                    neck = Find("Neck2");
                    crest = Find("Neck3");
                }
            }

            internal bool Valid => breast && spine && left.Valid && right.Valid;
            internal Vector3 Side => Unit(right.palm.position - left.palm.position, root.right);
        }

        readonly struct Arm
        {
            internal readonly Transform upper, elbow, palm;
            internal bool Valid => upper && elbow && palm;
            internal Arm(Transform a, Transform b, Transform c) { upper = a; elbow = b; palm = c; }
        }

        // The forefeet travel with both take-off and landing clips. The tips curl down along the toes.
        internal void Foreclaws(float size, float speed)
        {
            if (!main.leftClaw || !main.rightClaw || size < .02f) return;
            for (int s = -1; s <= 1; s += 2)
            {
                var paw = s < 0 ? main.leftClaw : main.rightClaw;
                var along = paw.forward;
                var side = paw.right;
                var high = paw.up;
                float phase = .82f + .18f * Sin(now * 5.1f + s);
                for (int j = -1; j <= 1; j++)
                {
                    var n = Unit(along + side * (.27f * j), along);
                    var at = paw.position + n * .13f + side * (.145f * j);
                    var tip = at + (n * (.69f - .13f * Abs(j)) + high * .094f) * size;
                    var bow = at + (n * .38f + high * .31f) * size;
                    float seed = 5.2f * s + j;
                    var basalt = new Color(.116f,.042f,.017f,phase * 1.47f);
                    Carve(at, bow, tip, side, .131f * size, .096f * size, Surface.Stone, seed, basalt);
                    var flare = new Color(2.3f,.46f,.02f,phase);
                    Strand(at, bow + high * (.185f * size), tip, .028f * size, flare, seed);
                    var edge = paw.position - n * (.28f * size) + high * (.063f * j);
                    Carve(at, at + high * .19f, edge, side, .137f * size, .099f * size, Surface.Stone,
                        seed + 14, basalt);
                    if (speed > .04f)
                    {
                        var drift = (up * .72f - n) * speed;
                        Strand(edge, edge + drift * .63f + side * (.12f * j), edge + drift * 1.12f,
                            .043f * speed, flare, seed);
                    }
                }
            }
        }

        static readonly int BreathMask = Shader.PropertyToID("_CHADrake");
        SkinnedMeshRenderer scales, carapace;
        MaterialPropertyBlock frost;
        static readonly int Wear = Shader.PropertyToID("_CHAWear");
        Vector4 drake, lastDrake;
        float wear, lastWear;

        void FindScales(Transform model)
        {
            foreach (var skin in model.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                if (!skin.enabled || !skin.sharedMesh) continue;
                if (skin.name == "Body") scales = skin;
                else if (skin.name == "Carapace") carapace = skin;
            }
            frost = new MaterialPropertyBlock();
        }

        // A local property block preserves the phase tint, face light and horn growth.
        void ApplyDrake(Vector4 value)
        {
            if (value.y <= 0) wear = 0;
            if (frost == null || value == lastDrake && wear == lastWear) return;
            void Paint(SkinnedMeshRenderer skin)
            {
                if (!skin) return;
                skin.GetPropertyBlock(frost);
                frost.SetFloat(Wear, wear);
                frost.SetVector(BreathMask, value);
                skin.SetPropertyBlock(frost);
            }
            Paint(scales);
            Paint(carapace);
            lastWear = wear;
            lastDrake = value;
        }

        internal void Ward(float gain)
        {
            drake.x = gain;
            drake.w = now;
        }

        internal void Wings(float growth, int stagger = 0)
        {
            wear = Clamp(stagger, 0, 2) * .5f;
            drake.y = growth;
            drake.w = now;
        }

        internal Vector3 ReverseScale(float growth)
        {
            if (!main.Valid || !main.neck || !main.throat || !main.crest)
                return main.breast ? main.breast.position : main.root.position + up * 2;
            drake.z = growth;
            drake.w = now;
            var axis = Unit(main.crest.position - main.throat.position, up);
            var side = Unit(ProjectOnPlane(main.Side, axis), main.root.right);
            var front = Unit(Cross(side, axis), main.root.forward);
            return main.neck.position + front * .45f + axis * .12f;
        }

        internal Vector3 PlateCenter(bool wing, int side)
        {
            var limb = side == 1 ? main.right : main.left;
            if (!main.Valid) return main.root.position + up * 2;
            var n = main.Side * side;
            if (wing)
                return Vector3.Lerp(limb.palm.position, limb.elbow.position, .46f) + n * .24f + up * .14f;
            return Vector3.Lerp(limb.elbow.position, limb.palm.position, .34f) + n * .45f;
        }

        internal Vector3 Cover(Transform ally)
        {
            if (escort == null || escort.root != ally || !escort.Valid) escort = new Rig(ally, true);
            return escort.Valid ? escort.breast.position + up * .19f : ally.position + up * .91f;
        }
    }
}
