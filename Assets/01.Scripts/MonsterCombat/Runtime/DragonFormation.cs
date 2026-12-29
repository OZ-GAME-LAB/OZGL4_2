using UnityEngine;
using GameLab.UI;
using System.Collections.Generic;

namespace OZGL4.Monsters
{
    // 기존 HUD가 명패를 배치한 뒤, 행동 설명의 마우스 판정보다 먼저 적용한다.
    [DefaultExecutionOrder(165)]
    internal sealed class DragonFormation : MonoBehaviour
    {
        internal sealed class Station
        {
            public int slot;
            public Transform pivot, hips, chest;
            public Vector3 home, rest, original;
            public bool ready, shifted;
            public Vector3 Body => (hips.position + chest.position) * .5f;

            // 선택 원이 보는 외형 루트만 이동한다. 이 프레임의 스킨과 뼈는 월드 자세를 유지한다.
            public void Center(Vector3 destination)
            {
                var delta = destination - pivot.position;
                pivot.position = destination;
                for (int i = 0; i < pivot.childCount; i++)
                    pivot.GetChild(i).position -= delta;
            }
        }

        readonly List<Station> slots = new();
        BattleHud hud;
        internal void Track(int slot, MonsterAppearance view, DragonVfx art)
        {
            if (!art)
            {
                // 지상 보스의 명패는 소환 지점에 두고, 선택 원과 외형은 원래 동작을 따른다.
                slots.Add(new Station { slot = slot, pivot = view.Facing, rest = view.transform.position, ready = true });
                return;
            }
            var rig = DragonPlayback.Resolve(view.Facing, art.rig);
            if (rig == null)
                return;
            slots.Add(new Station { slot = slot, pivot = view.Facing, hips = rig[15], chest = rig[44] });
        }

        internal void Follow(MonsterAppearance active, bool entering)
        {
            if (entering)
                return;
            foreach (var at in slots)
            {
                if (!at.hips || !at.chest || !at.pivot || !at.pivot.gameObject.activeInHierarchy)
                    continue;
                if (!at.ready)
                {
                    at.home = at.pivot.position;
                    at.rest = at.Body;
                    at.ready = true;
                }

                if (!active || at.pivot != active.Facing)
                    continue;
                at.original = at.pivot.position;
                at.Center(at.home + Vector3.ProjectOnPlane(at.Body - at.rest, Vector3.up));
                at.shifted = true;
            }
        }

        void Update()
        {
            foreach (var at in slots)
            {
                if (at.shifted && at.pivot)
                    at.Center(at.original);
                at.shifted = false;
            }
        }

        internal void Clear()
        {
            Update();
            slots.Clear();
            hud = null;
        }

        void LateUpdate()
        {
            if (slots.Count == 0)
                return;
            if (!hud)
                hud = FindFirstObjectByType<BattleHud>();
            if (!hud || !hud.isActiveAndEnabled || hud.gameObject.scene != gameObject.scene)
                return;
            // Phase two is positioned in BattleHud with the full warning and all target bounds.
            if (hud.UsesBossLayout)
                return;
            var area = ((RectTransform)hud.transform).rect;
            var bag = hud.panel.bagSlot;
            float left = bag && bag.gameObject.activeInHierarchy ? bag.anchoredPosition.x + BattleHud.PlateSize(bag).x + 14.4f : 12;
            float narrow = Mathf.InverseLerp(16f / 9, 4f / 3, area.width / area.height);
            Rect previous = default;
            foreach (var at in slots)
            {
                if (!at.ready || !at.pivot || at.slot >= hud.VisibleCount || at.slot >= hud.plates.Length)
                    continue;
                var plate = hud.plates[at.slot];
                if (!plate || !plate.gameObject.activeInHierarchy || !hud.Project(at.rest, out var center))
                    continue;
                var size = BattleHud.PlateSize(plate);
                bool solo = hud.VisibleCount == 1;
                float x = center.x + size.x * (solo ? .05f : at.slot == 0 ? -.31f * narrow : 0);
                float top = -160 - size.y * .5f;
                float y = solo ? top - 5 : Mathf.Min(top, center.y + area.height * Mathf.Lerp(.161f, .141f, narrow));
                x = Mathf.Clamp(x, left + size.x * .5f, area.width - 12 - size.x * .5f);
                var box = new Rect(new Vector2(x, y) - size * .5f, size);
                if (previous.Overlaps(box))
                    box.y = previous.yMin - size.y - 8;
                plate.anchoredPosition = box.center;
                previous = box;
            }
        }
    }
}
