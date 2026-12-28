using UnityEngine;

namespace GameLab.UI
{
    public sealed class UnlockFolio : ScriptableObject
    {
        public Texture2D room, cover, liner, clasp, compass;
        public Shader curtain, codex, sky, dial, gleam, patina;
        public AudioClip draw, release, facet, settle, pages, wake, armor, jewel;
        public TradeReceipt choice;

        internal CodexCeremony Create(UiShowcase ui)
        {
            var a = new CodexCeremony.Assets {
                room=room,cover=cover,liner=liner,clasp=clasp,compass=compass,
                curtain=curtain,codex=codex,sky=sky,dial=dial,gleam=gleam,patina=patina,
                draw=draw,release=release,facet=facet,settle=settle,pages=pages,wake=wake,armor=armor,jewel=jewel,
                tooltip=ui.tooltip,inventory=ui.inventory.library,
                inspect=(tip,entry,anchor)=>tip.InspectItem(ui.root,entry,"아이템 정보",anchor)
            };
            return new CodexCeremony(ui.root,a,ui.root.OpenModal);
        }
    }
}
