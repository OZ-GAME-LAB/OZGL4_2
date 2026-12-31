using System.Collections.Generic;
using OZGL4.Monsters;
using UnityEngine;
using static UnityEngine.Mathf;

namespace GameLab.UI
{
    // 가방과 손 사이를 오가는 동안만 보스의 아이콘 레이어를 빌린다.
    // 판정과 입력은 BattlePack에 남겨 두고 슬롯 자체는 옮기지 않는다.
    internal sealed class TreantCarry
    {
        readonly BattleHud hud;
        BossVineOverlay layer;
        RectTransform plane;
        Camera uiCamera;
        BagItemView tile;
        BagItem held, expected;
        float requested;
        bool lifted;
        Mesh branch;
        readonly List<Vector3> stem = new(390);
        readonly List<Color32> dye = new(390);
        readonly List<int> indices = new(585);
        TreantGrowth holder;
        Vector2 departure, last;
        float angle, lastSpin, lastScale, departingScale, returning = -1;
        int seen = -1;

        internal TreantCarry(BattleHud view) => hud = view;

        static float Ease(float a, float b, float u) => SmoothStep(0, 1, InverseLerp(a, b, u));

        Vector2 Local(Vector2 px)
        {
            RectTransformUtility.ScreenPointToLocalPointInRectangle(plane, px, uiCamera, out var spot);
            return spot;
        }

        Vector2 Screen(Vector2 here) => RectTransformUtility.WorldToScreenPoint(uiCamera, plane.TransformPoint(here));
        Vector2 Slot => Local(RectTransformUtility.WorldToScreenPoint(uiCamera,
            tile.icon.rectTransform.TransformPoint(tile.icon.rectTransform.rect.center)));

        // 라운드 판정이 마지막 적의 애니메이션보다 먼저 끝나도 손을 뻗기 전에는 자물쇠를 그리지 않는다.
        internal bool Approaching(BagItem item)
        {
            if (item == held) return !lifted && returning < 0;
            if (item != expected || hud.EnemyAnimating) { expected = item; requested = Time.unscaledTime; }
            return Time.unscaledTime - requested < 1.45f;
        }

        bool Open(BagItem item, TreantGrowth tree)
        {
            Reset();
            if (!TreantTurn.CanSnare(item) || !hud.panel || !hud.panel.bag || !hud.panel.bag.grid) return false;
            foreach (var candidate in hud.panel.bag.grid.Items)
                if (candidate && candidate.entry?.source == item) { tile = candidate; break; }
            if (!tile || !tile.icon || !tile.isActiveAndEnabled || !tile.icon.overrideSprite) return false;

            var canvas = tile.icon.canvas.rootCanvas;
            if (!layer)
            {
                var prefab = Resources.Load<BossVineOverlay>("GameLab/Boss/BoundItem");
                if (!prefab) return false;
                layer = Object.Instantiate(prefab, canvas.transform, false);
                plane = (RectTransform)layer.transform;
                layer.icon.raycastTarget = layer.shade.raycastTarget = false;
                layer.layer.overrideSorting = true;
                layer.layer.sortingLayerID = canvas.sortingLayerID;
                layer.layer.sortingOrder = canvas.sortingOrder + 41;
                layer.tendril.transform.SetAsLastSibling();
                layer.tendril.materialCount = 1;
                layer.tendril.SetMaterial(UnityEngine.UI.Graphic.defaultGraphicMaterial, 0);
                layer.tendril.SetTexture(Texture2D.whiteTexture);
                branch = new Mesh { name = "Treant grip", hideFlags = HideFlags.HideAndDontSave };
                branch.MarkDynamic();
            }
            uiCamera = canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : canvas.worldCamera;
            layer.gameObject.SetActive(true);
            plane.ForceUpdateRectTransforms();
            layer.icon.sprite = layer.shade.sprite = tile.icon.overrideSprite;
            layer.icon.preserveAspect = layer.shade.preserveAspect = true;
            layer.icon.color = layer.shade.color = Color.clear;
            var box = tile.icon.rectTransform;
            var right = Local(RectTransformUtility.WorldToScreenPoint(uiCamera,
                box.TransformPoint(box.rect.center + Vector2.right * box.rect.width * .5f))) - Slot;
            var up = Local(RectTransformUtility.WorldToScreenPoint(uiCamera,
                box.TransformPoint(box.rect.center + Vector2.up * box.rect.height * .5f))) - Slot;
            angle = Atan2(right.y, right.x) * Rad2Deg;
            layer.icon.rectTransform.sizeDelta = layer.shade.rectTransform.sizeDelta =
                new Vector2(2 * right.magnitude, 2 * up.magnitude);
            lifted = false;
            held = item;
            holder = tree;
            return true;
        }

        void Fly(Vector2 center, float scale, float spin, float opacity)
        {
            var image = layer.icon.rectTransform;
            var shade = layer.shade.rectTransform;
            image.anchoredPosition = center;
            shade.anchoredPosition = center + new Vector2(-3, -5) * scale;
            shade.localRotation = image.localRotation = Quaternion.Euler(0, spin * .66f, spin + angle);
            image.localScale = Vector3.one * scale;
            shade.localScale = image.localScale * 1.045f;
            layer.icon.color = new Color(1, 1, 1, opacity);
            layer.shade.color = new Color(.038f, .023f, .012f, opacity * .67f);
        }

        internal bool Draw(TreantGrowth tree, BagItem item, ItemAppearance art, Camera lens, BossMatter wood,
                           Transform palm, float t)
        {
            if ((held != item || holder != tree || returning >= 0 || !tile || tile.entry?.source != item) &&
                !Open(item, tree)) return false;
            if (!layer || !lens || !palm || !tile.icon) return false;
            seen = Time.frameCount;
            var socket = tree.GripCenter(palm);
            var point = lens.WorldToScreenPoint(socket);
            var end = Local(point);
            var start = Slot;
            // 아이콘이 손에 닿을 때는 같은 카메라로 본 장비의 폭을 따른다.
            // 한 칸짜리 보석과 큰 방패를 같은 배율로 줄이면 보석이 도중에 사라진다.
            var iconSize = layer.icon.rectTransform.sizeDelta;
            float width = item.Record.category == ItemCategory.Armor ? .794f : Clamp(art.floorLength * .0058f, .567f, .686f);
            var edge = socket + lens.transform.right * (width * Abs(palm.lossyScale.x));
            float diameter = (Local(lens.WorldToScreenPoint(edge)) - end).magnitude;
            float fitted = Clamp(diameter / Max(1, Max(iconSize.x, iconSize.y)), .235f, .872f);
            if (t >= .956f)
            {
                lifted = true;
                last = end;
                lastScale = fitted;
                lastSpin = 0;
                if (layer.gameObject.activeSelf) layer.gameObject.SetActive(false);
                wood.Seized(art, palm, 1, socket, tree.ShieldRoll);
                return true;
            }
            if (!layer.gameObject.activeSelf) layer.gameObject.SetActive(true);
            StartStem();
            // 손에서 가방까지 공중에 가지를 긋지 않는다. 슬롯 안쪽에서 올라온 짧은 갈래만 테두리를 잡는다.
            var gap = new Vector2(border, Lerp(start.y, plane.rect.yMin + plane.rect.height * .469f, .808f));
            var carried = tree.ReelUnder(Screen(gap), t);
            var release = Local(lens.WorldToScreenPoint(carried));
            float pull = Ease(.421f, .594f, t);
            float climb = Ease(.748f, .926f, t);
            float reel = Ease(.412f, .592f, t);
            float bump = Sin(PI * Ease(.326f, .5f, t));
            float dive = Sin(PI * Ease(.437f, .628f, t));
            var rest = start + new Vector2(8 * bump, 18 * bump - 42 * dive) * unit;
            var path = Vector2.Lerp(rest, release, pull);
            var spot = Vector2.Lerp(path, end, climb);
            float spin = -13 * bump - 23 * Sin(PI * Ease(.406f, .867f, t)) + 9 * Sin(PI * climb);
            float visibleSize = Clamp(plane.rect.height * .044f / Max(1, Max(iconSize.x, iconSize.y)), .292f, .817f);
            float size = Lerp(1, Lerp(visibleSize, fitted, climb), reel) + bump * .046f;
            last = spot;
            lastScale = size;
            lastSpin = spin;
            lifted = t >= .408f;
            tile.icon.canvasRenderer.SetAlpha(Lerp(1, .32f, Ease(.334f, .45f, t)));
            float visible = Ease(.334f, .397f, t) * (1 - Ease(.818f, .911f, t));
            Fly(spot, size, spin, visible);

            float reach = Ease(.246f, .394f, t);
            if (reach > 0 && reel < .999f)
            {
                float half = Min(iconSize.x, iconSize.y) * .5f;
                var rim = spot + new Vector2(.839f, -.204f) * (half * size);
                var sprout = start + new Vector2(.326f, -.884f) * half;
                var stemAt = Vector2.Lerp(sprout, rim, reel);
                float depth = Max(lens.nearClipPlane + .12f, point.z - 1.19f);
                Vector3 Project(Vector2 local)
                {
                    var px = Screen(local);
                    return lens.ScreenToWorldPoint(new Vector3(px.x, px.y, depth));
                }
                wood.Reel(Project(stemAt), Project(rim), reach, reel, this);
                FinishStem(spot, rim, t, reel);
            }
            else if (branch.vertexCount > 0) ClearStem();
            if (climb > .195f)
            {
                var world = Vector3.Lerp(carried, socket, climb);
                wood.Seized(art, palm, Ease(.19f, .743f, climb), world, Lerp(1, tree.ShieldRoll, climb));
            }
            return true;
        }

        // 직격이나 기절, 처치로 놓으면 마지막으로 그린 위치에서 가방으로 돌아간다.
        internal void Tick(bool pause)
        {
            if (held == null) return;
            if (pause) { Hide(); return; }
            if (seen == Time.frameCount) return;
            if (!tile || tile.entry?.source != held || !tile.icon || !layer) { Reset(); return; }
            if (returning < 0)
            {
                ClearStem();
                if (Vector2.Distance(last, Slot) < 8) { Reset(); return; }
                returning = 0;
                departure = last;
                departingScale = lastScale;
            }
            if (!layer.gameObject.activeSelf) layer.gameObject.SetActive(true);
            returning = Min(1, returning + Min(Time.deltaTime, Time.unscaledDeltaTime * 1.64f) / .427f);
            var aim = Slot;
            float u = Ease(0, .90f, returning);
            float arc = Sin(PI * u);
            var place = Vector2.Lerp(departure, aim, u) +
                Vector2.up * (Min(plane.rect.height, Vector2.Distance(departure, aim)) * .112f * arc);
            float scale = Lerp(departingScale, 1, u) + .061f * Sin(PI * Ease(.73f, 1, returning));
            float settle = Ease(.813f, 1, returning);
            Fly(place, scale, (1 - u) * lastSpin - 22 * arc, 1 - settle);
            tile.icon.canvasRenderer.SetAlpha(Lerp(.21f, 1, settle));
            if (returning >= 1) Reset();
        }

        // 슬롯을 감싸는 부분만 가방보다 앞에 그린다.
        Vector2 prev;
        float border, unit;
        void StartStem()
        {
            stem.Clear();
            indices.Clear();
            dye.Clear();
            var box = (RectTransform)tile.owner.transform;
            var edge = box.TransformPoint(new Vector2(box.rect.xMax, box.rect.center.y));
            unit = plane.rect.height / 1080f;
            border = Local(RectTransformUtility.WorldToScreenPoint(uiCamera, edge)).x + 78 * unit;
        }

        void Quad(Vector2 a, Vector2 b, Vector2 c, Vector2 d, Color32 top, Color32 bottom)
        {
            int n = stem.Count;
            stem.Add(a); stem.Add(b); stem.Add(c); stem.Add(d);
            dye.Add(top); dye.Add(top); dye.Add(bottom); dye.Add(bottom);
            indices.Add(n); indices.Add(n + 2); indices.Add(n + 1);
            indices.Add(n); indices.Add(n + 3); indices.Add(n + 2);
        }

        void Twig(Vector2 a, Vector2 b, float r, float opacity)
        {
            if (opacity < .01f || r < .04f) return;
            var dir = (b - a).normalized;
            var n = new Vector2(-dir.y, dir.x) * r;
            var d = dir * (r * .195f);
            a -= d;
            b += d;
            byte alpha = (byte)(255 * Clamp01(opacity));
            var bark = new Color32(87, 64, 38, alpha);
            var light = new Color32(167, 140, 88, alpha);
            var dark = new Color32(44, 30, 19, alpha);
            Quad(a - n, b - n, b, a, dark, light);
            Quad(a, b, b + n * .66f, a + n * .66f, bark, dark);
            Quad(a + n * .66f, b + n * .66f, b + n, a + n, bark, dark);
        }

        internal void ContinueStem(Vector2 pixel, float progress, float width)
        {
            var p = Local(pixel);
            if (progress > 0)
                Twig(prev, p, width * 86 * unit, Ease(border + 124 * unit, border, p.x));
            prev = p;
        }

        void FinishStem(Vector2 center, Vector2 rim, float t, float pull)
        {
            float curl = Ease(.336f, .455f, t);
            float fade = 1 - Ease(.373f, .875f, pull);
            var radius = rim - center;
            float r = radius.magnitude;
            float theta0 = Atan2(radius.y, radius.x);
            float scale = Lerp(1, .48f, pull);
            if (curl > 0 && fade > .001f)
            {
                for (int s = -1; s <= 1; s += 2)
                {
                    Vector2 At(float u)
                    {
                        float theta = theta0 + (s < 0 ? 1.61f : .87f) * s * curl * u;
                        float grip = r * (1 + .036f * Sin(u * 5) - .195f * u * u);
                        return center + new Vector2(Cos(theta), Sin(theta)) * grip;
                    }
                    var a = At(0);
                    for (int j = 1; j <= 12; j++)
                    {
                        var b = At(j / 12f);
                        Twig(a, b, (7.81f - .544f * j) * unit * scale, curl * fade);
                        if (j == 4 || j == 8)
                        {
                            var radial = (a - center).normalized;
                            var bud = a + (radial * 14 + new Vector2(-radial.y, radial.x) * (s * 11)) *
                                (unit * scale * curl);
                            var mid = Vector2.Lerp(a, bud, .52f);
                            var vein = new Vector2(-radial.y, radial.x) * (unit * 5.1f * scale * curl);
                            byte alpha = (byte)(fade * curl * 246);
                            Quad(a, mid + vein, bud, mid - vein, new Color32(66, 74, 32, alpha), new Color32(151, 155, 78, alpha));
                        }
                        a = b;
                    }
                }
            }
            branch.Clear();
            branch.SetVertices(stem);
            branch.SetColors(dye);
            branch.SetTriangles(indices, 0);
            layer.tendril.SetMesh(branch);
        }

        void ClearStem()
        {
            if (!layer || !branch || branch.vertexCount == 0) return;
            branch.Clear();
            layer.tendril.SetMesh(branch);
        }

        internal void Hide()
        {
            if (layer) layer.gameObject.SetActive(false);
        }

        internal void Reset()
        {
            if (tile && tile.icon) tile.icon.canvasRenderer.SetAlpha(1);
            expected = null;
            ClearStem();
            tile = null;
            holder = null;
            held = null;
            returning = -1;
            Hide();
        }

        internal void Dispose()
        {
            Reset();
            if (layer) Object.Destroy(layer.gameObject);
            if (branch) Object.Destroy(branch);
        }
    }
}
