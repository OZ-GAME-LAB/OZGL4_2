using GameLab.UI;
using OZGL4.Monsters;
using UnityEngine;

namespace GameLab.Scenery
{
    // 전용 예배당에만 적용한다. 공용 맵 원본, 다른 전투의 조명과 머티리얼은 만지지 않는다.
    [DisallowMultipleComponent]
    public sealed partial class BernChapel : MonoBehaviour
    {
        public Renderer[] ornaments;
        // 무너진 외벽 뒤로 나타나는 아치. 전반에는 렌더러 자체를 꺼 둔다.
        public Renderer choir;
        static readonly int Source = Shader.PropertyToID("_VowSource");
        public Light[] votives;
        public Light moon;
        public Light vigil;
        public Light traveler;
        public Light[] reliquaries;
        public Transform[] sockets;
        static readonly int Age = Shader.PropertyToID("_Age");
        static readonly int Phase = Shader.PropertyToID("_Phase");
        static readonly int Force = Shader.PropertyToID("_Force");
        static readonly int Seals = Shader.PropertyToID("_Seals");
        static readonly int Dark = Shader.PropertyToID("_OathNight");
        static readonly int Wind = Shader.PropertyToID("_Stiff");

        MaterialPropertyBlock properties;
        BernKnight knight;
        UiRoot ui;
        Transform player;
        Color moonlight;
        float[] strength;
        float baseIntensity, age, peal, awake;
        Vector4 current;

        internal void Enter(BernKnight body, Transform hero, UiRoot root)
        {
            knight = body;
            knight.Chapel = this;
            ui = root;
            player = hero;
            properties = new MaterialPropertyBlock();
            strength = new float[votives.Length];
            for (int i = 0; i < strength.Length; i++) strength[i] = votives[i].intensity;
            moonlight = moon.color;
            baseIntensity = moon.intensity;
            awake = peal = 0;
            age = .7f;
            UpdateLight(0);
        }

        internal void Ring(float amount)
        {
            peal = Mathf.Max(peal, amount);
        }

        void OnDisable()
        {
            Erase();
            if (choir) choir.enabled = false;
            if (knight && knight.Chapel == this) knight.Chapel = null;
        }

        void LateUpdate()
        {
            if (knight && player && Time.deltaTime > 0) UpdateLight(Time.deltaTime);
        }

        void UpdateLight(float dt)
        {
            bool quiet = ui && ui.reduceMotion;
            age += quiet ? 0 : dt;
            // 칼이 내려앉는 순간부터 빛이 바닥과 창을 거쳐 회랑에 닿는다.
            float next = knight.Awakened
                ? knight.Changing && !quiet ? Mathf.SmoothStep(0, 1, Mathf.InverseLerp(1.349f, 3.477f, knight.ShiftAge)) : 1
                : 0;
            awake = quiet ? next : Mathf.MoveTowards(awake, next, dt * 2.85f);
            peal = quiet ? 0 : Mathf.Max(0, peal - dt * 1.69f);
            var selected = Vector4.zero;
            var order = knight.Order;
            if (knight.Changing) selected = Vector4.one;
            else if (order != null && knight.Gathering)
            {
                for (int i = 0; i < 4; i++)
                    selected[i] = order.Alive(i + 1) ? 1 : 0;
            }
            else if (order != null)
            {
                // 손에 쥔 무기는 밝게, 연계할 무기는 약하게 밝힌다. 끊어 낸 무기의 깃발은 다시 어두워진다.
                selected[(int)knight.Equipped] = 1;
                if (order.Left.IsEcho() && order.Alive(1))
                    selected[(int)order.Left.Weapon()] = .73f;
                else if (order.Bond && knight.Secondary)
                    selected[(int)order.Move.Echo()] = .73f;
            }
            current = quiet || dt == 0 ? selected : Vector4.MoveTowards(current, selected, dt * 3.4f);
            float call = 0;
            if (knight.Changing && !quiet)
            {
                float t = knight.ShiftAge;
                call = Pulse(t, 1.39f, .355f) * .53f + Pulse(t, 2.756f, .61f) * .74f;
            }
            Display(age, awake, Mathf.Max(peal, call), current, quiet);

            static float Pulse(float at, float start, float tail) =>
                Mathf.SmoothStep(0, 1, Mathf.InverseLerp(start - .083f, start, at)) *
                (1 - Mathf.SmoothStep(0, 1, Mathf.InverseLerp(start, start + tail, at)));
            vigil.transform.position = knight.transform.position + new Vector3(-.78f, 1.85f, -1.73f);
            traveler.transform.position = player.position + new Vector3(.46f, 2.27f, -.84f);
        }

        internal void Display(float at, float phase, float flash, Vector4 flags, bool still)
        {
            properties ??= new MaterialPropertyBlock();
            properties.SetFloat(Age, at);
            properties.SetFloat(Phase, phase);
            properties.SetFloat(Force, flash);
            float night = knight && !still ? knight.OathNight : 0;
            properties.SetFloat(Dark, night);
            properties.SetFloat(Wind, still ? 0 : 1 + night * 2.15f);
            properties.SetVector(Seals, flags);
            if (knight && knight.procession)
                properties.SetVector(Source, knight.procession.SealOrigin);
            if (choir)
            {
                bool lit = phase > .074f;
                if (choir.enabled != lit) choir.enabled = lit;
                if (lit) choir.SetPropertyBlock(properties);
            }
            foreach (var part in ornaments) if (part) part.SetPropertyBlock(properties);
            if (strength == null) return;
            for (int i = 0; i < votives.Length; i++)
            {
                float time = at + 5.15f * i;
                float flicker = still ? 0 : Mathf.Sin(time * 6.75f) * .041f + Mathf.Sin(time * 12.23f) * .027f;
                votives[i].intensity = strength[i] * (1 - night) * (1 + flicker + phase * .608f + flash * .93f);
            }
            moon.color = Color.Lerp(moonlight, new Color(.471f,.676f,1f), phase);
            moon.intensity = baseIntensity * (1 - .764f * night) * (1 + phase * .076f + flash * .31f);
            vigil.intensity = (2.8f + phase * 1.173f + flash * 1.55f) * (1 - .48f * night);
            for (int i = 0; i < reliquaries.Length; i++)
                reliquaries[i].intensity = (.61f + 1.75f * flags[i] + 1.66f * phase + 2f * flash) * (1 - .6f * night);
        }
    }
}
