using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using static GameLab.UI.Details.Inlay;

namespace GameLab.UI
{
    public sealed partial class InventoryDesk
    {
        internal bool EmptyTransferTray => onBench && arrangement != null && !arrangement.HasUnpacked && !BusySorting && !Show.root.Dragging && !Grid.IsDragging && !InFlight && returning.Count == 0 && !flyers.Exists(f => f && f.gameObject.activeInHierarchy);
        internal bool InspectingTray => onBench && !BusySorting && !Grid.IsDragging && !blockedExit && !InFlight && !hoveredBin && !Show.root.Dragging && unpacked.Count > 0;
        internal bool HasTrayHint => blockedExit || hoveredBin && Show.root.Dragging || closeTime >= 0;
        internal bool HasPendingDiscard => binItems.Count != 0;

        internal void RefreshTrayHint()
        {
            if (onBench)
                Caption();
        }
    }
}

namespace GameLab.UI.Details
{
    public sealed partial class UiDetails
    {
        void SetExample(InventoryDesk desk)
        {
            var table = desk.sortingView;
            var tray = table.mat;
            var skin = desk.library;
            Sprite Art(int id)
            {
                var item = Array.Find(skin.entries, p => p?.item && p.item.Data.id == id);
                return item?.sprite;
            }

            var sword = Icon(tray, "Suggested blade", Art(11001), 139, 237, -267, 7);
            var shield = Icon(tray, "Suggested shield", Art(12001), 181, 183, -103, 0);
            sword.rectTransform.localRotation = Quaternion.Euler(0, 0, -24);
            var title = Text(tray, "Sorting caption", table.title, 342, 52, 32, Linen, 198, 71);
            if (serif)
                title.font = serif;
            title.text = "정리대";
            var guide = Text(tray, "Place items", table.hint, 392, 78, 23, Linen, 198, -52);
            guide.text = "가방에서 꺼낸 장비를\n여기에 놓아 보세요.";
            guide.lineSpacing = 8;
            var thread = Accent(tray, "Tool mark", 310, 20, (m, t) =>
            {
                m.Rule(0, 0, 310, Amber, .63f);
                m.Bead(0, 0, 3.24f, Amber);
                m.Glint(-98 + 196 * Ease(t), 0, 71, Rise(t) * .61f, Honey);
            }, 198, 22);
            bool present = false;
            float ready = 0;
            void ShowExample(bool value)
            {
                present = value;
                Set(sword, value);
                Set(shield, value);
                Set(title, value);
                Set(guide, value);
                thread.Show(value);
            }

            ShowExample(false);
            Listen(tray, open =>
            {
                bool vacant = desk.EmptyTransferTray;
                if (!vacant)
                {
                    if (present)
                        ShowExample(false);
                    return;
                }

                if (open || !present)
                {
                    ShowExample(true);
                    thread.Play(.49f);
                    ready = Time.unscaledTime;
                }

                float phase = Calm ? 1 : Mathf.Clamp01((Time.unscaledTime - ready) / .49f);
                sword.color = Fade(Linen, .28f * Ease(Part(phase, 0, .78f)));
                shield.color = Fade(Linen, .24f * Ease(Part(phase, .13f, 1)));
            }, () => ShowExample(false));
        }

        void TrayHint(InventoryDesk desk)
        {
            var tray = desk.sortingView;
            var tools = tray.tools.transform;
            var title = tray.hint;
            var notes = tray.detail;
            // A single owner sets the two real lines. The original drag, blocked exit and
            // return-in-progress notices always win over any ordinary help on the worktable.
            var main = new LabelLayout(title);
            var sub = new LabelLayout(notes);
            var divider = Accent(tools, "Storage controls", 32, 62, (g, t) =>
            {
                g.Divide(0, 0, 56, Amber, .83f);
                g.Bead(0, 0, 3.4f, Honey);
                g.Glint(0, 0, 34, .6f * Rise(t), Honey);
            });
            Place(divider, 1406, 882, 38, 68);
            divider.Show(false);
            bool showing = false;
            void Home(bool update)
            {
                if (!showing)
                    return;
                showing = false;
                divider.Show(false);
                main.Restore();
                sub.Restore();
                if (update)
                    desk.RefreshTrayHint();
            }

            Listen(tools, first =>
            {
                if (!desk.Sorting || desk.HasTrayHint || desk.HasPendingDiscard || !desk.InspectingTray)
                {
                    Home(true);
                    return;
                }

                if (!showing)
                {
                    main.Set(1178, 882, 403, 58, 23, Linen, TextAlignmentOptions.Center);
                    sub.Set(1592, 882, 347, 58, 23, Linen, TextAlignmentOptions.Center);
                    divider.Show(true);
                    divider.Play(.46f);
                    showing = true;
                }

                Put(title, "<color=#F6CD8E>클릭</color>하거나 <color=#F6CD8E>끌어서</color> 가방에 넣기");
                Put(notes, "드래그 중 <color=#F6CD8E>휠</color> 또는 <color=#F6CD8E>R</color>로 회전");
            }, () => Home(false));
        }
    }
}
