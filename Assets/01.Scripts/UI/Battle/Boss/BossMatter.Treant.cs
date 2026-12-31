using UnityEngine;
using static UnityEngine.Mathf;
using static UnityEngine.Vector3;

namespace GameLab.UI
{
    internal sealed partial class BossMatter
    {
        // 이 전투에서만 수액과 같이 날리는 잎 조각을 주위 풀빛에 맞춘다. 보스의 발광은 그대로 둔다.
        internal void DrawUnderstory()
        {
            for (int i = 0; i < grain.Count; i++)
            {
                if (grain[i].z != (float)Surface.Leaf) continue;
                Color c = pigments[i];
                float green = c.g * .152f;
                pigments[i] = new Color(.47f * green + c.r * .09f, green, .52f * green + c.b * .086f, c.a * .38f);
            }
            Draw();
        }

        internal void Buds(Vector3 at, float time, float scale)
        {
            float grow = Sin(time * PI);
            for (int i = 0; i < 8; i++)
            {
                float k = i * 2.39996f;
                var d = Radial(k);
                var p = at + scale * ((.17f + time * .61f) * d + up * (.82f * time - .33f + .37f * Noise(k)));
                float leaf = scale * grow;
                Carve(p, p + d * (.13f * leaf) + up * .06f, p + up * (.29f * leaf),
                    Radial(k + 1.5f + 2 * time), .076f * leaf, .023f * leaf, Surface.Leaf, k, Moss(k), 4);
            }
        }

        // 나무 열매 공격은 호박색이다. 꽃에서 나온 수액에는 주변 반딧불과 같은 연두색을 쓴다.
        static Color Nectar(float power) => new(.414f, .803f, .163f, power);

        void DriftingPetal(Vector3 at, Vector3 tip, Vector3 axis, float size, float k)
        {
            if (size <= .005f) return;
            Vector3 curl = Cross(axis, tip).normalized;
            Carve(at - tip * size, at + curl * (.51f * size), at + tip * size, axis,
                .408f * size, .109f * size, Surface.Petal, k, new Color(.67f, .867f, .616f), 5);
        }

        // 손바닥에서 돋은 꽃이 피면서 수액이 보인다. 회복이 끊기면 꽃부터 오므린다.
        internal void Dew(Vector3 l, Vector3 r, float amount, bool still)
        {
            var across = Unit(ProjectOnPlane(l - r, up), right);
            for (int n = 0; n < 2; n++)
            {
                var hand = n == 0 ? l : r;
                var axis = Unit(up * .81f - camera.transform.forward * .76f + across * (n == 0 ? .28f : -.31f), up);
                float bloom = SmoothStep(0, 1, InverseLerp(.42f + .045f * n, .97f, amount));
                float scale = Sqrt(amount) * (n == 0 ? .347f : .401f);
                var bud = hand + axis * (scale * .31f + .067f);
                var pose = Quaternion.FromToRotation(up, axis) * Quaternion.AngleAxis(137 * n, up);
                Carve(hand, hand + axis * .084f, bud, pose * right, scale * .166f, scale * .137f,
                    Surface.Leaf, n, Moss(n), 6);
                Corolla(bud, pose, scale, bloom);
                var resin = bud + axis * (scale * .144f);
                float rise = still ? 1f : 1f + .053f * Sin(now * 3.32f + n);
                Orb(resin, scale * (.072f + .051f * bloom) * rise, pose, Surface.Vein, Nectar(1.39f), n, 6);
            }
        }

        internal void Pour(Vector3 from, Vector3 to, float time)
        {
            var delta = to - from;
            var side = Unit(Cross(up, delta), right);
            // 수액이 한 줄기에서 방울로 갈라지며 날아간다.
            Vector3 Flow(float u, float offset)
            {
                float lift = Sin(PI * Clamp01(u));
                return from + delta * u + up * ((.847f + .078f * offset) * lift)
                    + side * (lift * (.12f * Sin(PI * u + .23f) + offset * .113f));
            }
            for (int n = 0; n < 9; n++)
            {
                // 큰 한 방울과 그 뒤를 따르는 작은 방울 사이에 틈을 둔다.
                float wait = n * .060f + .029f * Sin(n * 2.782f) + (n == 0 ? 0 : .039f);
                float u = time - wait;
                if (u <= 0 || u >= 1) continue;
                float offset = n == 0 ? 0 : Sin(n * 4.37f) * (n < 4 ? .678f : 1.664f);
                var p = Flow(u, offset);
                float width = n == 0 ? .076f : (.041f + .025f * Noise(n)) * (1 - .066f * n);
                var tail = Flow(Max(0, u - (n == 0 ? .09f : .036f)), offset);
                Carve(tail, p, p + Unit(p - tail, up) * width, side, width * .594f,
                    width * .563f, Surface.Vein, n, Nectar(.663f), 5);
                Orb(p, width, Quaternion.identity, Surface.Vein, Nectar(n == 0 ? 1.518f : .96f), n, 5);
                if (n != 2 && n != 5 && n != 7) continue;
                float open = Sin(PI * u), spin = u * 4.36f + n;
                Vector3 course = Unit(p - tail, up);
                Vector3 turn = Quaternion.AngleAxis(spin * 57.296f, course) * side;
                DriftingPetal(p + turn * (.223f * open), course, turn, .131f * open, n);
            }
            float bloom = InverseLerp(.96f, 2.65f, time);
            if (bloom <= 0 || bloom >= 1) return;
            Buds(to, bloom, 1.33f);
            // 맞은 곳에서 퍼져 가볍게 내려앉는다. 숫자가 뜨는 머리 위는 비운다.
            for (int n = 0; n < 8; n++)
            {
                float k = 2.4f * n + .664f;
                float u = InverseLerp(.014f * (n % 4), .72f + .264f * Noise(k), bloom);
                if (u <= 0 || u >= 1) continue;
                float fan = (1 - (1 - u) * (1 - u)) * (.71f + .312f * Noise(k + .7f));
                float roll = Sin(u * 7.167f + k);
                float air = Sin(PI * u);
                Vector3 ray = Radial(k + .39f * air);
                var p = to + ray * fan + up * (air * (.58f + .217f * roll) - .46f * u * u);
                var tip = Unit(ray * roll + up * Cos(7.167f * u + k), up);
                DriftingPetal(p, tip, Cross(ray, up), .136f * Sqrt(air), k);
                if (n % 2 == 0) Orb(p - tip * .154f + up * (.15f * u), .039f * air,
                    Quaternion.identity, Surface.Vein, Nectar(1.671f), k, 4);
            }
        }

        // 찌르는 자리에서 튀는 파편만 그린다.
        internal void Burrow(Vector3 from, Vector3 at, float t, bool heavy)
        {
            var forward = Unit(Ground(at) - from, Vector3.forward);
            float scale = heavy ? 1 : .748f;
            if (t < .632f || t > 2.61f) return;
            for (int i = 0; i < 23; ++i)
            {
                float k = 2.39996f * i;
                float lift = (t - .659f - .286f * Noise(k)) / (.983f + .68f * Noise(k + 2.31f));
                if (lift <= 0 || lift >= 1) continue;
                var axis = Radial(k);
                float spring = 4 * lift * (1 - lift);
                float reach = .235f + lift * (.64f + .83f * Noise(k + .814f));
                var p = Ground(at + axis * (reach * scale));
                p += up * (spring * (.269f + .73f * Noise(k + .3f)) * scale);
                float size = (.041f + Noise(k + 4.63f) * .123f) * scale * Sqrt(spring);
                var tilt = Unit(axis + up * Cos(7.83f * lift + k), forward) * size;
                Carve(p - tilt, p + up * .034f, p + tilt, Radial(k + 1.3f), size * .67f,
                    size * .71f, Surface.Stone, k, new Color(.109f, .077f, .048f, .156f), 4);
            }
        }

        // 잡은 아이템의 중심과 각도를 손바닥의 로컬 좌표로 고정한다. 실제 손가락에 돋는 가지가 테두리를 감싼다.
        internal static Vector3 ShieldCenter(Transform palm) =>
            palm.TransformPoint(new Vector3(-.519f, -.354f, .066f));

        internal void Seized(ItemAppearance art, Transform palm, float grip, Vector3 center, float travel)
        {
            if (grip <= .001f || !palm || art?.item == null || !art.model || !art.modelMaterial || art.item.Data.category == ItemCategory.Weapon) return;
            var rest = Quaternion.Euler(-55.44f, -61.09f, 80.16f);
            var seat = palm.rotation * rest;
            var roll = Quaternion.Euler(-6, 14, 19);
            var face = seat * roll;
            var box = art.model.bounds;
            bool small = art.item.Data.category != ItemCategory.Armor;
            if (small) face = Quaternion.Slerp(face, camera.transform.rotation, .806f);
            float reach = !small ? .794f :
                Mathf.Clamp(art.floorLength * .0058f, .567f, .686f);
            float size = reach * Mathf.Abs(palm.lossyScale.x);
            float scale = grip * size / Max(.001f, Max(box.size.x, box.size.y));
            if (travel > 0) face = Quaternion.Slerp(face, camera.transform.rotation, Clamp01(travel * 2.8f));
            var model = Matrix4x4.TRS(center - face * (box.center * scale), face, one * scale);
            prize.SetMatrix("_Pose", Matrix4x4.Rotate(Quaternion.Inverse(camera.transform.rotation) * face));
            prize.SetFloat("_InWorld", 1);
            prize.SetFloat("_Focus", 1.34f);
            var props = new RenderParams(art.modelMaterial)
            {
                camera = camera, matProps = prize, shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off,
                receiveShadows = false, lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.Off
            };
            Graphics.RenderMesh(props, art.model, 0, model);
            if (!small || travel > .075f || grip < .7f) return;

            // 방금 당긴 잔뿌리가 물건의 가장자리만 감싼다. 보석의 면과 물약 색은 남겨 둔다.
            var anchor = palm.position;
            var across = camera.transform.right;
            var over = camera.transform.up;
            var near = -camera.transform.forward;
            float r = size * .5f;
            float close = SmoothStep(0, 1, 1 - travel / .075f) * grip;
            for (int side = -1; side <= 1; side += 2)
            {
                var outward = across * side;
                var rim = center + r * (outward * .938f + near * .053f - over * .11f);
                var end = center + r * (outward * .544f + near * .686f + over * (side == 1 ? .185f : -.418f));
                var bend = 2 * rim - .5f * (anchor + end);
                Carve(anchor, bend, end, over, .039f * close, .031f * close, Surface.Wood, side + 8, Bark(side + 8, .079f), 7);
            }
        }

        // 팔에서 굽은 가지가 뻗은 뒤 어깨의 실제 수피 조각이 비늘처럼 포개진다.
        // 나뭇결이 손에서 아이템까지만 이어진다. 잡고 있는 동안에는 손 모핑만 남는다.
        internal void Reel(Vector3 hand, Vector3 tip, float reach, float pull, TreantCarry overlay)
        {
            var face = camera.transform;
            var span = tip - hand;
            var bend = face.up * .62f - face.forward * .89f;
            float width = SmoothStep(0, 1, reach * 4) * (1 - SmoothStep(0, 1, InverseLerp(.74f, 1, pull)));
            if (width < .01f) return;
            Vector3 Path(float u)
            {
                float air = Sin(PI * u);
                var curl = bend + face.up * (.165f * Sin(11 * u + .68f)
                    + .083f * Sin(24 * u - 2 * pull));
                return hand + span * u + curl * (air * (1 - pull));
            }
            var axis = face.up;
            var color = new Color(.139f, .095f, .048f, .193f);
            for (int j = 0; j <= 28; ++j)
            {
                float f = j / 28f;
                float u = reach * f;
                float r = width * (.125f - .071f * f + .011f * Sin(u * 24) + .007f * Cos(41 * u));
                var tangent = Path(u + .012f) - Path(u - .012f);
                var point = Path(u);
                Section(point, tangent, ref axis, r, r * .83f, f, Surface.Wood, 6, color);
                overlay.ContinueStem(camera.WorldToScreenPoint(point), f, r);
            }
            for (int j = 1; j <= 5; ++j)
            {
                float f = j * .173f;
                if (reach < f) break;
                float s = (j % 2 == 0 ? 1 : -1);
                float leaf = SmoothStep(0, 1, (reach - f) * 8) * width;
                var shoot = Unit(span, right) * .6f + face.up * s;
                var twig = Path(f) + shoot * (.298f * leaf);
                var bud = Path(f) + shoot * (.128f * leaf) - Unit(span, right) * .106f;
                Carve(Path(f - .014f), bud, twig, face.forward, .041f * leaf, .033f * leaf, Surface.Wood, j, color, 4);
                Sprig(twig, shoot, 1.3f + j, .749f * leaf);
            }
        }

        // 방벽의 몸체는 덩굴목과 같은 메시다. 밑동과 잔가지는 보스의 나무 재질로 잇는다.
        internal void RootWake(Vector3 from, Vector3 at, float time, float scale = 1)
        {
            var delta = Ground(at) - from;
            var side = Unit(Cross(up, delta), right);
            // 위에서 보는 전투 카메라에서도 팔과 방패를 잇는 둔덕이 보이도록 흙 양옆을 잠깐 들어 올린다.
            Vector3 Path(float u) => Ground(from + delta * u + side * (Sin(PI * u) * .168f));
            var here = Path(0);
            for (int i = 1; i <= 10; i++)
            {
                float u = i * .1f;
                float age = time - (u - .1f) * .792f;
                if (age < 0) break;
                var next = Path(u);
                float weight = SmoothStep(0, 1, Clamp01(age * 5.2f)) * (1 - SmoothStep(0, 1, Clamp01((age - .314f) * 1.32f))) * scale;
                if (weight > .01f)
                {
                    var mid = (here + next) * .5f;
                    var lift = up * (.137f + .059f * Noise(i + 2.04f)) * weight;
                    Carve(here + lift * .39f, mid + lift, next + lift * .43f, side,
                        .152f * weight, .131f * weight, Surface.Wood, i + .7f, Bark(i, .145f), 5);
                    for (int n = -1; n <= 1; n += 2)
                    {
                        var outward = side * n;
                        var clod = outward * (.195f + .126f * age) * weight;
                        Carve(here + clod, mid + clod + lift * .842f, next + clod * 1.13f, side,
                            .122f * weight, .123f * weight, Surface.Stone, 6.74f * i + n,
                            new Color(.184f, .131f, .088f, .117f), 4);
                    }
                }
                here = next;
            }
        }

        internal void Parry(Vector3 ground, Vector3 front, float height, float brace, float recoil)
        {
            var x = Unit(Cross(up, front), right);
            float size = SmoothStep(0, 1, Clamp01(height / .59f));
            for (int j = -1; j <= 1; j += 2)
            {
                var side = x * j;
                var low = ground + side * (.791f * size) - up * .16f - front * .08f;
                var mid = ground + side * (.47f * size) + up * (.243f * height) + front * .245f;
                var tip = ground + side * (.319f * size) + up * ((j < 0 ? .55f : .489f) * height)
                    + front * (.165f + brace * .16f - recoil * .083f);
                Carve(low, mid, tip, side, .115f * size, .113f * size, Surface.Wood, 4 + j, Bark(3 + j, .073f), 7);
                if (size > .23f) Sprig(tip, side + front * .16f, 2.41f + j, size * .716f);
            }
        }

        internal void Gather(Vector3 at, Vector3 heading, float amount)
        {
            Seed(at, heading, SmoothStep(0, 1.24f, amount), Resin(.93f), 14, false);
        }

        internal void Hurl(Vector3 palm, Vector3 to, float t)
        {
            if (t >= 1.39f) return;
            var delta = to - palm;
            var side = Unit(Cross(up, delta), right);
            Vector3 Path(float u) => palm + delta * u + (up * .72f + side * .22f) * (4 * u * (1 - u));
            if (t < 1)
            {
                var axis = Unit(Path(t + .008f) - Path(t), forward);
                Gather(Path(t), axis, 1);
            }
            for (int i = 1; i <= 6; i++)
            {
                float u = t - .053f * i;
                if (u < 0 || u >= 1) continue;
                float k = i * 1.817f;
                float size = .107f * (1 - i * .11f);
                var dest = Path(u) + side * Sin(k) * .17f + up * .109f * Cos(k);
                var p = dest - Unit(delta, forward) * .226f;
                Carve(p, (p + dest) * .5f + up * .111f, dest + Unit(delta, forward) * .23f, Radial(k + now * 4),
                    size, size * .34f, Surface.Leaf, k, Moss(k), 4);
            }
        }

        internal void SapSpill(Vector3 l, Vector3 r, float elapsed)
        {
            for (int i = 0; i < 10; ++i)
            {
                var p = i % 2 == 0 ? l : r;
                float k = 3.74f * i;
                float u = (elapsed - i * .003f) / (.492f + .168f * Noise(k));
                if (u < 0 || u >= 1.18f) continue;
                var side = Radial(k) * (.238f + Noise(k + .8f) * .67f);
                var foot = Ground(p + side);
                Vector3 Arc(float t) => p + side * t + up * ((foot.y - p.y) * t * t + .037f +
                    (.18f + .17f * Noise(k)) * Sin(PI * t));
                var drop = Arc(Min(1, u));
                float size = (i < 2 ? .076f : .031f + .029f * Noise(k + 3)) * (1 - InverseLerp(1, 1.18f, u));
                Orb(drop, size, Quaternion.identity, Surface.Vein, Nectar(1.33f), i, 6);
                if (u > .047f && u < .99f)
                {
                    var tail = Arc(Max(0, u - .058f));
                    Carve(drop, Vector3.Lerp(drop, tail, .39f), tail, right, size * .61f, size * .54f,
                        Surface.Vein, k, Nectar(.76f), 5);
                }
            }
        }
    }
}
