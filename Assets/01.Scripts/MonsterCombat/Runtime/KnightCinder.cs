using UnityEngine;
using System;
using U = UnityEngine.Object;

namespace OZGL4.Monsters
{
    internal sealed class KnightCinder
    {
        readonly Transform model, socket, plume;
        readonly MeshRenderer shell;
        readonly Material fire;
        readonly Light bounce;
        readonly KnightRegalia data;
        Vector3 prevRoot, transport;
        bool seen;
        public KnightCinder(Transform parent, Transform spine, KnightRegalia set)
        {
            socket = spine;
            data = set;
            model = new GameObject("Gorget", typeof(MeshFilter), typeof(MeshRenderer)).transform;
            model.SetParent(parent, false);
            model.GetComponent<MeshFilter>().sharedMesh = set.helm;
            shell = model.GetComponent<MeshRenderer>();
            shell.sharedMaterials = set.rim;
            plume = GameObject.CreatePrimitive(PrimitiveType.Cube).transform;
            plume.name = "Cinder";
            plume.SetParent(model, false);
            var box = plume.GetComponent<BoxCollider>();
            box.enabled = false;
            U.Destroy(box);
            var fx = plume.GetComponent<MeshRenderer>();
            fx.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            fx.sharedMaterial = fire = new Material(set.fire);
            bounce = new GameObject("Collar light").AddComponent<Light>();
            bounce.transform.SetParent(model, false);
            bounce.type = LightType.Point;
            bounce.shadows = LightShadows.None;
            bounce.color = new Color(1, .415f, .105f);
            Hide();
        }

        internal void Show(Transform face, ChaSpellGlow glow, float t, float energy, float scale)
        {
            if (energy < .008f)
            {
                Hide();
                return;
            }

            model.gameObject.SetActive(true);
            var pose = socket.rotation * data.collar;
            var root = socket.TransformPoint(data.mouth);
            bounce.range = .53f * scale;
            model.localScale = Vector3.one * (scale * .77f / model.parent.lossyScale.x);
            model.SetPositionAndRotation(root + pose * Vector3.up * (.106f * scale * .77f), pose);
            shell.enabled = energy > .08f;
            plume.gameObject.SetActive(energy > .01f);
            var up = Vector3.up;
            var fw = Vector3.ProjectOnPlane(face.forward, up).normalized;
            var heading = Quaternion.LookRotation(fw, up);
            Vector3 outward = Quaternion.Inverse(heading) * (pose * Vector3.up);
            Vector2 lift = Vector2.ClampMagnitude(new Vector2(outward.x, outward.z), .88f);
            // A short trail reacts to the actual socket velocity. A dissolve starts a new sample.
            var dt = Mathf.Clamp(Time.deltaTime, .001f, .05f);
            if (!seen || energy < .15f || Vector3.Distance(root, prevRoot) > .28f * scale)
            {
                transport = Vector3.zero;
                prevRoot = root;
            }

            seen = true;
            var surfaceSpeed = (root - prevRoot) / (dt * scale);
            transport = Vector3.Lerp(transport, Vector3.ClampMagnitude(-surfaceSpeed * .093f, .195f), 1 - Mathf.Exp(-dt * 11.7f));
            prevRoot = root;
            var wind = Quaternion.Inverse(heading) * transport;
            float pulse = .034f * Mathf.Sin(t * .138f) + .021f * Mathf.Sin(t * .28f + .4f) + .014f * Mathf.Sin(1.4f + t * .311f);
            float height = .55f * scale * (1 + pulse + wind.y * .28f) * Mathf.Lerp(.23f, 1, Mathf.Sqrt(energy));
            float width = .571f * Mathf.Lerp(.43f, 1, Mathf.Sqrt(energy));
            plume.transform.localScale = new Vector3(width / .77f, height / scale / .77f, width / .77f);
            plume.transform.SetPositionAndRotation(root + up * (height * .436f), heading);
            fire.SetVector("_Lift", new Vector4(lift.x, lift.y, wind.x, wind.z));
            bounce.enabled = energy > .02f;
            bounce.transform.position = root + up * (.176f * scale) + pose * Vector3.forward * (.031f * scale);
            bounce.intensity = (.195f + pulse * .36f) * energy;
            fire.SetFloat("_Fade", energy);
            fire.SetFloat("_Clock", t / 60);
            var hue = new Color(1, .27f, .026f);
            glow.Dot(root + up * (.098f * scale), .331f * scale, hue, energy * (.24f + .03f * Mathf.Sin(.17f * t)));
            for (int i = 0; i < 11; i++)
            {
                float p = Mathf.Repeat(t * (.015f + .004f * Mathf.Sin(i * 1.3f)) + i * .618f, 1);
                float a = i * 2.4f + p * (1.2f + .77f * Mathf.Cos(i + .07f * t));
                Vector3 pos = root + heading * new Vector3((.045f + .070f * p) * Mathf.Cos(a) + lift.x * .063f + wind.x * p * .5f, (.15f + p * .76f) * (height / scale), Mathf.Sin(a) * .105f + lift.y * .062f - p * p * .08f + wind.z * p * .5f) * scale;
                float gain = scale * (.016f + .006f * Mathf.Sin(i));
                glow.Dot(pos, gain, new Color(1, .46f, .091f), energy * Mathf.Sin(p * Mathf.PI) * .93f);
            }
        }

        internal void Hide()
        {
            if (model)
                model.gameObject.SetActive(false);
            seen = false;
        }

        internal void Dispose()
        {
            if (model)
                U.Destroy(model.gameObject);
            if (fire)
                U.Destroy(fire);
        }
    }
}
