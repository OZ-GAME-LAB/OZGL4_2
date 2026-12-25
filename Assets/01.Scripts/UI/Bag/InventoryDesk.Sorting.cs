using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace GameLab.UI
{
    public sealed partial class InventoryDesk
    {
        [Serializable]
        public sealed class SortingView
        {
            public CanvasGroup table, tools;
            public RectTransform mat, bin, bucket;
            public RawImage back, lip;
            public Texture2D[] frames;
            public Image glow, blocker;
            public Button undo, undoAll;
            public TMP_Text title, hint, detail, caption;
            public AudioClip open, shut, leather;
            public GameObject[] ornaments;
        }

        [SerializeField] public SortingView sortingView;
        readonly Stack<(BagItem item, bool packed)> binItems = new();
        readonly Dictionary<BagItem, Vector2> lastSpot = new();
        readonly List<(BagItem item, bool packed, Vector2 at, InventoryFloorArt art)> returning = new();
        readonly HashSet<Vector2Int> reserved = new();
        readonly List<InventoryFloorArt> flyers = new();
        bool onBench, direct, blockedExit, latched, waitForExit, hoveredBin;
        Vector2 savedFloor, savedSize, slotHome, tossStart;
        Vector3 slotScale;
        Quaternion tossRotation;
        float closeTime = -1, lid, sinceOpen, toss = -1, undoTime = -1, cadence, bumpTime, warnTime;
        int landed, shownCount, lidFrame;
        bool BusySorting => onBench && (toss >= 0 || undoTime >= 0 || closeTime >= 0);

        internal void Organize()
        {
            if (OpenTray(Array.Empty<ItemData>(), 0, null)) direct = onBench;
        }

        internal void EndSorting()
        {
            if (!onBench) { BackFromTray(); return; }
            if (BusySorting || Show.root.CapturesGameInput) return;
            if (arrangement.HasUnpacked)
            {
                blockedExit = true;
                warnTime = sinceOpen;
                Caption();
                return;
            }
            if (direct && !Show.root.reduceMotion)
            {
                Show.tooltip.Hide();
                sortingView.blocker.gameObject.SetActive(true);
                closeTime = 0;
                return;
            }
            FinishBench();
        }

        void FinishBench()
        {
            bool leave = direct;
            ConfirmTray();
            if (!Sorting)
            {
                if (leave)
                {
                    var ui = Show;
                    ui.Back();
                    ui.root.PlayAccent(sounds && sounds.confirm ? sounds.confirm : ui.root.style?.sounds?.select, .85f);
                }
            }
            else
            {
                closeTime = -1;
                sortingView.blocker.gameObject.SetActive(false);
            }
        }

        void StartBench()
        {
            var w = sortingView;
            onBench = true;
            direct = blockedExit = hoveredBin = waitForExit = latched = false;
            toss = undoTime = -1;
            shownCount = 0;
            lidFrame = -1;
            bumpTime = warnTime = -2;
            lid = sinceOpen = 0;
            var panel = Show.currentPanel;
            if (panel.TryGetComponent<UiEntrance>(out var entrance)) entrance.Finish();
            var slot = panel.bagSlot;
            slotHome = slot.anchoredPosition;
            slotScale = slot.localScale;
            savedFloor = floor.anchoredPosition;
            savedSize = floor.sizeDelta;

            w.table.transform.SetParent(panel.transform, false);
            w.table.transform.SetSiblingIndex(panel.Find("room_journey_0").anchor.GetSiblingIndex() + 1);
            w.table.gameObject.SetActive(true);
            w.tools.transform.SetParent(panel.transform, false);
            w.tools.gameObject.SetActive(true);
            Show.Bag.Say("", true);
            Show.Bag.ask.interactable = false;
            Show.Bag.SetFolded(false, false);
            foreach (var o in w.ornaments) o.SetActive(false);
            ReserveFloor();
            Grid.DiscardArea = w.bin;
            Align(floor, w.mat, new Vector2(1016, 454));

            w.undo.onClick.AddListener(UndoOne);
            w.undoAll.onClick.AddListener(UndoAll);
            Show.root.PlayAccent(w.leather, .55f);
            TickBench(0);
        }

        static void Align(RectTransform target, RectTransform guide, Vector2 size)
        {
            target.sizeDelta += size - target.rect.size;
            target.position += guide.TransformPoint(guide.rect.center) - target.TransformPoint(target.rect.center);
        }

        void StopBench()
        {
            closeTime = -1;
            onBench = false;
            var w = sortingView;
            w.undo.onClick.RemoveListener(UndoOne);
            w.undoAll.onClick.RemoveListener(UndoAll);
            w.blocker.gameObject.SetActive(false);
            w.mat.anchoredPosition = new Vector2(1250, -471);
            w.mat.localRotation = Quaternion.identity;
            w.tools.gameObject.SetActive(false);
            w.tools.transform.SetParent(transform, false);
            w.table.gameObject.SetActive(false);
            w.table.transform.SetParent(transform, false);
            foreach (var obj in w.ornaments) obj.SetActive(true);
            floor.sizeDelta = savedSize;
            floor.anchoredPosition = savedFloor;

            foreach (var f in flyers) if (f) f.gameObject.SetActive(false);
            var slot = Show.currentPanel.bagSlot;
            slot.anchoredPosition = slotHome;
            slot.localScale = slotScale;
            Show.Bag.ask.interactable = true;
            returning.Clear();
            lastSpot.Clear();
            binItems.Clear();
            toss = undoTime = -1;
            direct = false;
        }

        void PresentBench()
        {
            var w = sortingView;
            foreach (var v in w.ornaments) v.SetActive(false);
            trayDiscard.gameObject.SetActive(false);
            cancel.gameObject.SetActive(false);
            skip.gameObject.SetActive(false);
            confirm.gameObject.SetActive(false);
            randomDrop.gameObject.SetActive(false);
            Show.Bag.SetAction("정리 마치기", "");
            Show.Bag.action.button.interactable = true;
            Show.Bag.action.Refresh();
            blockedExit = false;
            Caption();
        }

        void Caption()
        {
            var w = sortingView;
            int count = binItems.Count;
            w.title.text = unpacked.Count == 0 ? "임시 보관" : $"임시 보관   <color=#E5BA79>{unpacked.Count}개</color>";
            w.hint.text = hoveredBin && Show.root.Dragging ? "놓으면 휴지통에 들어가요." :
                blockedExit ? "정리대에 남은 물건을 가방에 넣어 주세요." :
                unpacked.Count > 0 ? "클릭하거나 끌어서 가방에 다시 넣으세요." : "잠시 꺼내 둘 물건을 정리대에 올려놓으세요.";
            w.hint.color = blockedExit ? new Color32(255, 175, 135, 255) : new Color32(249, 236, 213, 255);
            w.detail.text = undoTime >= 0 ? (returning.Count > 1 ? "버린 물건을 모두 되돌리는 중" : "마지막 물건을 되돌리는 중") :
                count > 0 ? binItems.Peek().item.Record.displayName + (count > 1 ? $" 외 {count - 1}개" : "") + " 버림" : "드래그 중 휠 또는 R로 회전";
            w.detail.color = count > 0 && undoTime < 0 ? new Color32(255, 175, 135, 255) : new Color32(237, 195, 134, 255);
            w.undo.gameObject.SetActive(count > 0);
            w.undoAll.gameObject.SetActive(count > 1 || returning.Count > 1);
            w.undo.interactable = w.undoAll.interactable = !BusySorting;
            w.caption.text = shownCount > 0 || undoTime >= 0 ? $"휴지통  <color=#FFE8B5>{shownCount}개</color>" :
                hoveredBin && Show.root.Dragging ? "놓아서 버리기" : "버리기";
            w.caption.color = hoveredBin ? new Color32(249, 236, 213, 255) : new Color32(237, 195, 134, 255);
        }

        InventoryFloorArt GetFlyer(BagItem item, int index)
        {
            if (index == flyers.Count)
            {
                var copy = Instantiate(picks[0].surface, sortingView.bucket, false);
                flyers.Add(copy);
                sortingView.lip.transform.SetAsLastSibling();
            }
            var flight = flyers[index];
            flight.gameObject.SetActive(false);
            flight.InWorld = false;
            flight.Focus(false);
            var image = flight.GetComponent<Image>();
            image.raycastTarget = false;
            image.sprite = library.Find(item).sprite;
            image.color = Color.white;
            image.enabled = true;
            image.rectTransform.localScale = Vector3.one;
            UiWidget.Place(image.rectTransform, new Rect(80, 72, 96, 96));
            flight.model.gameObject.SetActive(true);
            flight.model.SetEffect(library.Effect(item.Enhancement, Show.root.reduceMotion));
            return flight;
        }

        void DiscardFromGrid(BagItem item)
        {
            if (onBench) Toss(item, true);
            else AskDiscard(item);
        }

        void Toss(BagItem item, bool packed)
        {
            if (BusySorting || !onBench || item == null || !item.CanRemove) return;
            if (!arrangement.Discard(item)) return;
            binItems.Push((item, packed));
            if (!packed) DisplayTray();
            Show.tooltip.Hide();
            var w = sortingView;
            waitForExit = true;
            hoveredBin = false;
            tossStart = lifted ? w.bucket.InverseTransformPoint(lifted.transform.position) : Vector2.up * 50;
            tossRotation = lifted ? lifted.Rotation : Quaternion.identity;
            GetFlyer(item, 0).gameObject.SetActive(true);
            w.blocker.gameObject.SetActive(true);
            toss = 0;
            Caption();
            DropIntoBin(Show.root.reduceMotion ? 1 : 0);
        }

        static float Sine(float t) => Mathf.Sin(Mathf.PI * Mathf.Clamp01(t));
        void DropIntoBin(float dt)
        {
            var art = library.Find(binItems.Peek().item);
            var bounds = art.model.bounds.size;
            var p = Mathf.Clamp01(toss / .37f);
            var smooth = Mathf.SmoothStep(0, 1, p);
            var bob = Sine(p);
            var pos = Vector2.Lerp(tossStart, new Vector2(0, -76), p * p) + Vector2.up * 60 * bob;
            pos.x = Mathf.Lerp(tossStart.x, 0, smooth);
            var length = Mathf.Lerp(Mathf.Max(98, art.floorLength * 1.08f), 22, smooth);
            var size = (Vector2)bounds * (length / Mathf.Max(.001f, bounds.x, bounds.y));
            var flight = flyers[0];
            flight.transform.localPosition = pos;
            ((RectTransform)flight.transform).sizeDelta = size;
            flight.Pose(tossRotation * Quaternion.Euler(0, -36 * bob, -54 * smooth), 5, size, art, 28 * (1 - p));
            if (toss < .276f && toss + dt >= .276f)
            {
                // Show.root.Play(sounds.discard);
                // 12/25 전찬우 · 전용 음원이 없는 환경은 일반 버리기와 같은 효과음 사용. AI 검토 시 사용자에게 공유
                // if (sounds) Show.root.Play(sounds.discard);
                PlayBag(sounds ? sounds.discard : null, Show.root.style?.sounds?.hit);
                shownCount = binItems.Count;
                bumpTime = sinceOpen;
                Caption();
            }
            toss += dt;
            if (toss >= .37f) flight.gameObject.SetActive(false);
            if (toss < .62f) return;
            toss = -1;
            sortingView.blocker.gameObject.SetActive(false);
            Caption();
        }

        void UndoOne() => RestoreItems(false);
        void UndoAll() => RestoreItems(true);
        void RestoreItems(bool all)
        {
            if (binItems.Count == 0 || BusySorting || Show.root.CapturesGameInput) return;
            reserved.Clear();
            landed = 0;
            var w = sortingView;
            foreach (var entry in binItems)
            {
                var item = entry.item;
                bool pack = entry.packed && Model.CanPlace(item.Record, item.Position);
                if (pack) foreach (var cell in item.OccupiedCells()) if (reserved.Contains(cell)) { pack = false; break; }
                if (pack) foreach (var cell in item.OccupiedCells()) reserved.Add(cell);
                Vector2 at;
                if (pack) at = BagCenter(item);
                else if (!lastSpot.TryGetValue(item, out at)) at = floor.rect.center;
                returning.Add((item, pack, at, GetFlyer(item, returning.Count)));
                if (!all) break;
            }
            cadence = Mathf.Clamp(2.7f / returning.Count, .058f, .197f);
            undoTime = 0;
            w.blocker.gameObject.SetActive(true);
            Show.tooltip.Hide();
            Caption();
            if (Show.root.reduceMotion) { BringBack(10); return; }
            waitForExit = false;
            Show.root.PlayAccent(w.open, .34f);
            latched = true;
            Show.Bag.face.Look(new Vector2(.9f, .23f), .34f);
        }

        Vector2 BagCenter(BagItem item)
        {
            var a = Grid.CellCenter(item.Position);
            var b = Grid.CellCenter(item.Position + item.Size - Vector2Int.one);
            return sortingView.bucket.InverseTransformPoint((a + b) * .5f);
        }

        void LandItem(BagItem item, bool packed, Vector2 pos)
        {
            if (!arrangement.Reclaim(item)) return;
            binItems.Pop();
            if (packed && arrangement.Pack(item, item.Position)) { PlaceSound(item, false); return; }
            trayPage = arrangement.Owned.Count;
            DisplayTray();
            var pick = Array.Find(picks, p => p.Item == item);
            if (!pick) return;
            var point = RectTransformUtility.WorldToScreenPoint(null, floor.TransformPoint(packed ? floor.rect.center : pos));
            ReleaseOnStone(pick, new PointerEventData(EventSystem.current) { position = point });
        }

        void BringBack(float dt)
        {
            float prev = undoTime;
            undoTime += dt;
            for (int i = landed; i < returning.Count; ++i)
            {
                float begin = .13f + i * cadence;
                if (undoTime < begin) break;
                var (item, packed, at, flight) = returning[i];
                if (prev < begin)
                {
                    flight.gameObject.SetActive(true);
                    if (!Show.root.reduceMotion && (i < 3 || i % 4 == 0)) LiftSound();
                }
                if (prev < begin + .054f && undoTime >= begin + .054f)
                {
                    shownCount--;
                    bumpTime = sinceOpen;
                    Caption();
                }
                float p = Mathf.Clamp01((undoTime - begin) / .68f);
                var dest = packed ? BagCenter(item) : (Vector2)sortingView.bucket.InverseTransformPoint(floor.TransformPoint(at));
                float ease = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(.08f, 1, p));
                float bob = Sine(p);
                float shot = 1 - Mathf.Pow(1 - Mathf.Min(1, p * 3.6f), 3);
                var pos = Vector2.Lerp(new Vector2(0, -52 + 114 * shot), dest, ease);
                pos.y += bob * (packed ? 170 + 12 * (i % 3) : 114);
                var art = library.Find(item);
                var bounds = (Vector2)art.model.bounds.size;
                float natural = Mathf.Clamp(art.floorLength * 1.06f, 95, 204);
                var size = bounds * (Mathf.Lerp(28, natural, shot) / Mathf.Max(.001f, bounds.x, bounds.y));
                float cell = sortingView.bucket.parent.InverseTransformVector(Grid.CellCenter(Vector2Int.right) - Grid.CellCenter(Vector2Int.zero)).magnitude;
                var end = packed ? cell * Mathf.Max(item.Size.x, item.Size.y) * .85f : natural;
                size *= Mathf.Lerp(1, end / natural, Mathf.SmoothStep(0, 1, Mathf.InverseLerp(.64f, 1, p))) * (1 + .06f * bob);
                flight.transform.localPosition = pos;
                ((RectTransform)flight.transform).sizeDelta = size;
                flight.Pose(Quaternion.Euler(20 * bob, 43 * bob, -90 * item.QuarterTurns - 26 * (1 - shot) + 19 * bob), 6, size, art, 66 * bob);
                if (p < 1) continue;
                flight.gameObject.SetActive(false);
                LandItem(item, packed, at);
                landed++;
            }
            if (landed != returning.Count) return;
            returning.Clear();
            sortingView.blocker.gameObject.SetActive(false);
            undoTime = -1;
            Caption();
        }

        void TickBench(float dt)
        {
            var w = sortingView;
            bool reduced = Show.root.reduceMotion;
            sinceOpen += dt;
            if (reduced) sinceOpen = Mathf.Max(1, sinceOpen);
            float t = Mathf.Clamp01(sinceOpen / .9f);
            float spring = t >= 1 ? 1 : 1 - Mathf.Exp(-6 * t) * Mathf.Cos(8 * t);
            var slot = Show.currentPanel.bagSlot;
            float close = closeTime < 0 ? 0 : Mathf.SmoothStep(0, 1, closeTime / .31f);
            spring *= 1 - close;
            float factor = 1 + .105f * spring;
            slot.localScale = slotScale * factor;
            slot.anchoredPosition = slotHome + new Vector2(-5, -5) * spring + Vector2.Scale(slot.pivot - Vector2.one * .5f, slot.rect.size) * (factor - 1);
            float lift = Mathf.Pow(1 - Mathf.Clamp01(sinceOpen / .62f), 4);
            w.table.alpha = Mathf.SmoothStep(0, 1, sinceOpen / .28f);
            w.mat.anchoredPosition = new Vector2(1250, -471 - 53 * lift);
            w.mat.localEulerAngles = Vector3.forward * lift * -1.2f;
            w.tools.alpha = Mathf.SmoothStep(0, 1, (sinceOpen - .11f) / .38f);
            if (closeTime >= 0)
            {
                w.table.alpha *= 1 - close;
                w.tools.alpha *= 1 - close;
                closeTime += dt;
                if (close >= 1) FinishBench();
                return;
            }
            if (toss >= 0) DropIntoBin(dt);
            if (undoTime >= 0) BringBack(dt);
            if (sinceOpen < .68f) Show.tooltip.Hide();
            bool over = Mouse.current != null && RectTransformUtility.RectangleContainsScreenPoint(w.bin, Mouse.current.position.ReadValue(), null);
            if (!over) waitForExit = false;
            over &= !waitForExit && !Show.root.HasModal;
            if (over != hoveredBin)
            {
                hoveredBin = over;
                Caption();
                if (over && !latched) { Show.root.PlayAccent(w.open, .32f); latched = true; }
            }
            float target = over || undoTime >= 0 && undoTime < .44f + (returning.Count - 1) * cadence || toss >= 0 && toss < .34f ? 1 : 0;
            lid = reduced ? target : Mathf.MoveTowards(lid, target, dt / (target > 0 ? .255f : .2f));
            if (latched && target == 0 && lid < .15f) { Show.root.PlayAccent(w.shut, .74f); latched = false; }
            int frame = Mathf.RoundToInt((w.frames.Length - 1) * Mathf.SmoothStep(0, 1, lid));
            if (lidFrame != frame) { w.back.texture = w.lip.texture = w.frames[frame]; lidFrame = frame; }
            float bump = reduced ? 0 : Sine((toss - .39f) / .21f);
            w.bucket.localScale = Vector3.one * (1 + .04f * lid - .042f * bump);
            w.bucket.anchoredPosition = new Vector2(821, -834 + 4 * lid - 5 * bump);
            w.glow.color = new Color(1, .5f, .16f, .103f * lid + .13f * bump);
            w.caption.rectTransform.localScale = Vector3.one * (1 + (reduced ? 0 : .055f * Sine((sinceOpen - bumpTime) / .23f)));
            w.hint.rectTransform.localScale = Vector3.one * (1 + (reduced ? 0 : .03f * Sine((sinceOpen - warnTime) / .67f)));
        }
    }
}
