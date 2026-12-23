using UnityEngine;
using UnityEngine.InputSystem;
using static PopulousRemake.SunPaint;
using MapChoice = PopulousRemake.IslandSession.SoloMap;

namespace PopulousRemake
{
    internal sealed partial class IslandHud
    {
        internal bool AtTitle { get; private set; }

        // The title lists ways to play. Individual maps and their starting rules
        // belong to the map picker, independently of the order of these rows.
        private enum TitleAction { Skirmish, Host, Join, Maps, Training, Load, Settings, Quit }
        private static readonly (TitleAction action,string label,string hint)[] TitleItems =
        {
            (TitleAction.Skirmish,"Play a skirmish","Choose a map and face up to seven computer opponents."),
            (TitleAction.Host,"Host a LAN game","Set up a match for friends on your local network."),
            (TitleAction.Join,"Join a LAN game","Find a room on your network or enter its address."),
            (TitleAction.Maps,"Original maps","Play a standalone map from The Beginning."),
            (TitleAction.Training,"Training","Learn the basics or practise with every spell."),
            (TitleAction.Load,"Load game","Resume a saved game or reopen a LAN room."),
            (TitleAction.Settings,"Settings","Adjust sound, display, controls and spell keys."),
            (TitleAction.Quit,"Quit game","Return to the desktop.")
        };
        private int titleFocus;
        private bool titleKeys,controlsFromTitle;
        private Vector2 titlePointer;

        internal void OpenTitle()
        {
            AtTitle=true;
            systemPage=SystemPage.Game;
            titleFocus=0;
            titleKeys=controlsFromTitle=false;
            practiceChoice=0;
            chosenOpening=Opening.Standard;
        }

        private void ChooseTitleAction(TitleAction action)
        {
            shoreProblem=null;
            switch(action)
            {
                case TitleAction.Skirmish: StartSoloSkirmish(); break;
                case TitleAction.Host: OpenLanForm(true); break;
                case TitleAction.Join: OpenLanForm(false); break;
                case TitleAction.Training: systemPage=SystemPage.Training; break;
                case TitleAction.Maps: slotMessage=null;systemPage=SystemPage.Map;break;
                case TitleAction.Load: OpenSavedGames(); break;
                case TitleAction.Settings: systemPage=SystemPage.Options; break;
                case TitleAction.Quit: systemPage=SystemPage.Quit; break;
            }
        }

        internal void ReadTitleKeys(Keyboard keys)
        {
            if(keys.escapeKey.wasPressedThisFrame){BackFromSystemMenu();return;}
            if(systemPage==SystemPage.Controls && keys.f1Key.wasPressedThisFrame)
            {
                BackFromSystemMenu();
                return;
            }
            bool enter=keys.enterKey.wasPressedThisFrame || keys.numpadEnterKey.wasPressedThisFrame;
            int direction=keys.downArrowKey.wasPressedThisFrame?1:keys.upArrowKey.wasPressedThisFrame?-1:0;
            if(systemPage is SystemPage.Library or SystemPage.Load)
            {
                ReadSaveKeys(direction,enter,keys.leftArrowKey.wasPressedThisFrame || keys.rightArrowKey.wasPressedThisFrame);
                return;
            }
            if(systemPage==SystemPage.Training)
            {
                int count=Practice.Length;
                practiceChoice=(practiceChoice+direction+count)%count;
                if(enter)BeginPractice();
                return;
            }
            if(systemPage==SystemPage.Map)
            {
                if(keys.leftArrowKey.wasPressedThisFrame)direction=-1;
                if(keys.rightArrowKey.wasPressedThisFrame)direction=1;
                if(direction!=0)slotMessage=null;
                int count=Openings.Length;
                chosenOpening=(Opening)(((int)chosenOpening+direction+count)%count);
                if(enter)BeginOriginalMap();
                return;
            }
            if(systemPage!=SystemPage.Game)return;
            if(keys.f1Key.wasPressedThisFrame)
            {
                controlsFromTitle=ShowControls=true;
                systemPage=SystemPage.Controls;
                return;
            }
            if(direction!=0)
            {
                titleFocus=(titleFocus+direction+TitleItems.Length)%TitleItems.Length;
                titleKeys=true;
                titlePointer=HudPointer;
                game.PlayButton();
            }
            if(enter)
            {
                game.PlayButton();
                ChooseTitleAction(TitleItems[titleFocus].action);
            }
        }

        private void BeginOriginalMap()
        {
            slotMessage=null;
            if(chosenOpening==Opening.Village)
            {
                game.StartCoastalVillage();
                return;
            }
            game.SelectSoloIsland(MapChoice.Inferno,chosenOpening!=Opening.Standard,chosenOpening==Opening.Full);
            if(!AtTitle)CloseSystemMenu(true);
        }

        private void BeginPractice()
        {
            if(Practice[practiceChoice].map is MapChoice map)game.SelectSoloIsland(map,false);
            else game.EnterTraining();
        }

        private void DrawTitle(float x,float y)
        {
            const float stride=53;
            float top=y-(260+stride*TitleItems.Length)*.5f;
            float row=top+209;
            if((HudPointer-titlePointer).sqrMagnitude>4)titleKeys=false;
            if(!titleKeys)titleFocus=0;
            for(int i=0;i<TitleItems.Length;i++)
            {
                var item=TitleItems[i];
                row+=item.action switch
                {
                    TitleAction.Host=>14,TitleAction.Maps=>10,TitleAction.Settings=>12,_=>0
                };
                if(!titleKeys && Hot(new Rect(x-185,row,370,50)))titleFocus=i;
                if(SunEntry(x,row,item.label,i==0,focus:titleKeys?i==titleFocus:null))
                {
                    ChooseTitleAction(item.action);
                    return;
                }
                row+=stride;
            }
            DrawMast(x,top,shoreProblem??TitleItems[titleFocus].hint);
        }
    }
}
