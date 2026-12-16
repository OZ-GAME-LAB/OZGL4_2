using UnityEngine;

namespace GameLab.UI
{
    public sealed partial class InventoryDesk
    {
        // Borrow only the growth scenery and controls. Keep the live bag and the pending loot callback.
        UiPanel growth;
        GrowthBench workbench;
        static readonly string[] DeskArt={"background_scene_0","room_journey_0","panel_j-header_0"};

        void PresentGrowth()
        {
            if(!growth){
                var sample=Show.samples.Resolve("expand");
                growth=System.Array.Find(Show.panels,p=>p.screenId==sample.screen);
                Show.RenderScreen(growth,sample);
                growth.bagSlot.gameObject.SetActive(false);
                growth.transform.SetAsFirstSibling();
                foreach(var key in DeskArt)Show.currentPanel.Find(key).anchor.gameObject.SetActive(false);
                controls.SetActive(false);
                foreach(var key in new[]{"panel_vellum_0","panel_j-stats_0","panel_j-actions_1","control_j-btn_2","control_j-btn_3","hud_readout_0"})
                    growth.Find(key).anchor.gameObject.SetActive(false);
                workbench=growth.GetComponent<GrowthBench>();
            }
            string level="Lv. "+Show.testLevel.Level;
            growth.Find("panel_j-header_0").texts[0].text="모험가　 /　 "+level;
            workbench.Present(growth,Show.Bag,Model,Show.root.reduceMotion);
        }

        void CloseGrowth()
        {
            if(!growth)return;
            workbench.Close();
            workbench=null;
            growth.gameObject.SetActive(false);
            growth=null;
            foreach(var key in DeskArt)Show.currentPanel.Find(key).anchor.gameObject.SetActive(true);
            controls.SetActive(!Sorting);
        }
    }
}
