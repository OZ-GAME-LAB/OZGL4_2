using OZGL4.Monsters;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using static UnityEngine.Mathf;

namespace GameLab.UI
{
    internal sealed partial class BossSequence
    {
        BernKnight bern;
        BernProcession cortege;
        bool preparedKnight;
        static float Aperture(float a, float b, float t) => InverseLerp(a, b, t);

        void PrepareKnight()
        {
            duration = shot switch
            {
                BossShot.Intro => 5.83f,
                BossShot.Shift => 4.28f,
                BossShot.Triumph => 3.758f,
                _ => 3.473f
            };
            if (shot == BossShot.Intro) bern.Direct(shot, 0);
            preparedKnight = true;
        }

        AudioClip KnightSound() => bern ? bern.Score(shot) : null;

        // 혼불이 투명하므로 배경을 지나치게 흐리면 실루엣까지 퍼진다.
        float LensStop(float t) => shot switch
        {
            BossShot.Intro => Lerp(2.98f, 8.78f, Ease(.36f, 1.28f, t)),
            BossShot.Shift => Lerp(6.751f, 10.62f, Ease(1.586f, 1.786f, t)),
            BossShot.Fall => Lerp(8.822f, 21.8f, Ease(1.731f, 2.388f, t)),
            _ => 7.684f
        };

        void StageKnight()
        {
            if (shot == BossShot.Fall)
            {
                body.DefeatTime = body.DeathLength * Clamp(clock / duration, .001f, .999f);
            }
            else if (shot != BossShot.Shift) bern.Direct(shot, clock);
        }

        void ReturnKnight()
        {
            if (!preparedKnight) return;
            preparedKnight = false;
            if (shot != BossShot.Shift && cortege) cortege.Finish();
            if (bern) bern.Dismiss();
        }

        void ChapelLights(float t)
        {
            float dusk = ending ? Ease(1.87f, duration, t) : 0;
            float dark = shot == BossShot.Intro ? 1 - Ease(.34f, 1.467f, t) : 0;
            float shiftHeat = shot == BossShot.Shift ? Jolt(1.383f) + Jolt(2.731f) : 0;
            bool blue = shot == BossShot.Shift || bern.Awakened;
            key.color = blue ? new Color(.552f, .768f, 1) : new Color(1, .828f, .63f);
            edge.color = new Color(.134f, .544f, 1);
            grade.postExposure.Override(-.083f - .55f * dusk - .41f * dark + .027f * shiftHeat);
            grade.contrast.Override(12);
            grade.saturation.Override(4);
            key.intensity = (34 - 14 * dusk - 22 * dark) * (1 + shiftHeat * .18f);
            edge.intensity = (65 - 24 * dusk - 31 * dark) * (1 + shiftHeat * .57f);
            var headAt = Local(head);
            key.transform.position = World(1.622f, headAt.y + 2.26f, 2.731f);
            edge.transform.position = World(-1.92f, headAt.y + 1.389f, -1.91f);
            if (profile.TryGet<SplitToning>(out var tones))
            {
                tones.shadows.Override(new Color(.436f, .477f, .565f));
                tones.highlights.Override(blue ? new Color(.476f, .524f, .555f) : new Color(.554f, .511f, .451f));
            }
            if (profile.TryGet<Bloom>(out var halo))
            {
                halo.intensity.Override(blue ? .36f : .315f);
                halo.threshold.Override(.914f);
            }
        }

        void DrawKnight()
        {
            if (!preparedKnight || !cortege) return;
            switch (shot)
            {
                case BossShot.Intro:
                    cortege.Entrance(clock, origin, basis, head.position);
                    Oath(clock);
                    break;
                case BossShot.Shift:
                    Summons(clock);
                    break;
                case BossShot.Fall:
                    cortege.Depart(clock, origin, basis, true);
                    Farewell(clock);
                    break;
                case BossShot.Triumph:
                    cortege.Depart(clock, origin, basis, false);
                    Reverence(clock);
                    break;
            }
            key.transform.LookAt(Vector3.Lerp(head.position, hand.position, .21f));
            last = clock;
        }

        bool heroBack;

        // 화면 밖에 있을 때 장비까지 함께 돌려놓아 전투 구도로 넘어가며 자연스럽게 등장시킨다.
        void ReturnAdventurer(float exit)
        {
            if (heroBack || exit < .654f) return;
            heroBack = true;
            RevealGear();
            if (player) player.forceRenderingOff = playerHidden;
        }

        void Oath(float t)
        {
            var face = Local(head);
            float close = Ease(.387f, 1.741f, t);
            if (t < 1.846f)
            {
                float track = Aperture(0, 1.846f, t);
                var low = new Vector3(.379f, .416f, .759f);
                var high = face + new Vector3(.021f, -.264f, .043f);
                var aim = Vector3.Lerp(low, high, close);
                var eye = new Vector3(.277f - 1.052f * track, .533f + 1.318f * close, 3.438f - .341f * track);
                Frame(eye, aim, Lerp(26.1f, 24.22f, track), Lerp(-1.46f, 0, close), .093f * Jolt(1.306f));
            }
            else if (t < 3.665f)
            {
                float track = Aperture(1.846f, 3.665f, t);
                float rise = Ease(1.841f, 3.116f, t);
                var aim = new Vector3(.038f, 1.012f + .697f * rise, .167f);
                var eye = new Vector3(1.803f - track * 3.19f, .502f + track * .592f, 6.454f - .497f * track);
                Frame(eye, aim, 35.1f + 4.84f * rise, Lerp(.785f, -.364f, track), .282f * Jolt(2.761f));
            }
            else
            {
                float track = Ease(3.665f, 4.962f, t);
                float exit = Ease(4.317f, duration - .028f, t);
                ReturnAdventurer(exit);
                var eye = Vector3.Lerp(new Vector3(1.793f, 1.43f, 4.257f), new Vector3(.619f, 1.739f, 4.681f), track);
                var aim = Vector3.Lerp(Vector3.Lerp(face, Local(hand), .321f) - Vector3.up * .164f, new Vector3(.02f, 1.648f, .173f), exit);
                Frame(eye, aim, 27 + 8.84f * track, -.498f * (1 - exit), .243f * Jolt(4.081f), exit);
            }
        }

        void Summons(float t)
        {
            var face = Local(head);
            float reach = Ease(.173f, 1.382f, t);
            if (t < 1.738f)
            {
                // 검 끝의 회전 대신 바닥에 꽂힐 자리를 먼저 바라본다.
                var mark = Quaternion.Inverse(basis) * (cortege.SealOrigin - origin);
                var departure = Vector3.Lerp(face, Local(hand), .36f);
                var center = Vector3.Lerp(departure, new Vector3(.065f, 1.989f, .488f), Ease(0, .464f, t));
                var at = Vector3.Lerp(center, mark + new Vector3(-.089f, .624f, 0), Ease(.46f, 1.382f, t));
                at.y = Max(.728f, at.y);
                var eye = new Vector3(2.473f + .597f * reach, 2.182f - 1.682f * reach, 4.514f - .829f * reach);
                Frame(eye, at, Lerp(36.41f, 33.729f, reach), -2.056f + 2.056f * reach, .247f * Jolt(1.391f));
            }
            else if (t < 2.684f)
            {
                float focusAt = Aperture(1.738f, 2.684f, t);
                var eye = new Vector3(1.935f - focusAt * 1.786f, face.y - .503f, 4.267f - .534f * focusAt);
                var at = face + new Vector3(.121f, -.507f, 0);
                Frame(eye, at, 31.46f - 2.757f * focusAt, .391f);
            }
            else
            {
                float turn = Ease(2.684f, 3.82f, t);
                // 방패를 소환하면 오른쪽의 창과 얼굴 위 혼불을 함께 잡는다.
                bool guard = bern.Successor == BernArm.Lance;
                var eye = guard
                    ? new Vector3(3.847f - 1.888f * turn, 1.316f + 1.357f * turn, 5.692f + .681f * turn)
                    : new Vector3(.923f - 2.711f * turn, .58f + 1.24f * turn, 6.488f);
                float exit = Ease(3.288f, 4.247f, t);
                ReturnAdventurer(exit);
                var aim = new Vector3(.411f * (1 - exit), 1.912f, .074f);
                Frame(eye, aim, 36.429f, -.783f * (1 - turn), .543f * Jolt(2.754f), exit);
            }
        }

        void Farewell(float t)
        {
            float bow = Ease(.405f, 1.376f, t);
            float release = Ease(1.685f, 3.391f, t);
            float travel = Ease(.075f, 3.086f, t);
            var fire = Quaternion.Inverse(basis) * (cortege.Spirit - origin);
            var cradle = Vector3.Lerp(new Vector3(.107f, 2.433f, .039f),
                new Vector3(-.081f, 1.389f, .411f), bow);
            var aim = Vector3.Lerp(cradle, fire, .093f + .317f * Ease(1.162f, 1.818f, t));
            aim.x = Lerp(aim.x, .041f, release);
            // 불씨를 놓으면 조준점을 네 문양과 빈 갑옷 사이에 머물게 한다.
            float spread = Ease(1.747f, 2.481f, t);
            aim.y += .263f * Ease(1.733f, 2.203f, t);
            aim = Vector3.Lerp(aim, new Vector3(.025f, 1.961f, .035f), spread);
            aim.y -= .282f * Ease(3.036f, 3.468f, t);
            var eye = Vector3.Lerp(new Vector3(2.046f, 1.729f, 4.538f),
                new Vector3(-1.5f, 1.222f, 5.015f), travel);
            eye.z += release * 1.148f + Ease(1.591f, 2.584f, t) * 1.071f;
            eye.y += release * 1.138f;
            float angle = Lerp(33.187f, 32.938f, travel) + 3.625f * spread;
            if (camera.aspect < 1.7f)
            {
                float width = Lerp(1, 1.7f / Max(1, camera.aspect), spread);
                angle = 2 * Rad2Deg * Atan(Tan(.5f * Deg2Rad * angle) * width);
            }
            Frame(eye, aim, angle, .665f * (1 - travel), .421f * Jolt(1.161f));
            // 반투명 문양 뒤의 나무와 성벽까지 초점 범위에 넣어 양쪽 테두리를 보존한다.
            focus.focalLength.Override(Lerp(focus.focalLength.value, 43f, spread));
        }

        void Reverence(float t)
        {
            float track = Ease(.175f, duration, t);
            float sink = Ease(1.743f, 3.375f, t);
            var face = Local(head);
            var aim = Vector3.Lerp(face + new Vector3(.11f, -.365f, .054f), new Vector3(.036f, 1.14f, .309f), sink);
            var eye = Vector3.Lerp(new Vector3(.479f, 1.331f, 4.526f), new Vector3(-1.488f, .942f, 5.94f), track);
            Frame(eye, aim, Lerp(30.07f, 33.176f, track), -.49f * (1 - track));
        }
    }
}
