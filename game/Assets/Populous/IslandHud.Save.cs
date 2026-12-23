using UnityEngine;

namespace PopulousRemake
{
    internal sealed partial class IslandHud
    {
        private void DrawInfernoSaveButtons(Rect box)
        {
            float y=box.y+242;
            if (SystemButton(new Rect(box.x+10,y,102,27),"Save match"))
            {
                game.TrySaveInferno();
                showInfernoMenu=false;
            }
            bool enabled=GUI.enabled;
            GUI.enabled=enabled && game.HasInfernoSave;
            if (SystemButton(new Rect(box.x+118,y,102,27),"Load match"))
            {
                game.TryLoadInferno();
                showInfernoMenu=false;
            }
            GUI.enabled=enabled;
        }

        private void DrawLoadSavedMatch(Rect box)
        {
            float y=box.y+104;
            if (chooserHasQuickSave && SimpleButton(new Rect(box.x+15,y,290,24),"Load saved Inferno"))
            {
                if(game.TryLoadInferno())ShowModeSwitch=false;
                return;
            }
            if(chooserHasQuickSave)y+=31;
            if(chooserHasNamedSave && SimpleButton(new Rect(box.x+15,y,290,24),"Saved games"))
            {
                if(systemPage!=SystemPage.Map)ShowModeSwitch=false;
                HoldMenuPause();
                ChooseSystemSlot(false);
                loadFromMap=true;
            }
        }

        private void DrawInfernoLoadProgress(float width,float height)
        {
            var box=new Rect((width-230)/2,(height-98)/2,230,98);
            DrawPanelStone(box,700);
            Inscription(new Rect(box.x+8,box.y+10,214,22),game.LoadTitle+"  "+game.LoadProgress,true);
            if (SimpleButton(new Rect(box.x+45,box.y+46,140,27),"Cancel load")) game.CancelInfernoLoad();
        }
    }
}
