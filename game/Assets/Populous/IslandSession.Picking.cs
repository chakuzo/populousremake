using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

namespace PopulousRemake
{
    public sealed partial class IslandSession
    {
        private static readonly Dictionary<(int model,int rotation),HashSet<Vector2Int>> plotShapes=new();
        private DwellingSite PlotAt(Vector2Int point)
        {
            foreach(var site in Sim.Dwellings)
            {
                if(site.Walls?.Destroyed==true || site.AssaultTarget?.Destroyed==true)continue;
                int dx=Mathf.RoundToInt(WorldMap.Near(point.x,site.X)-site.X);
                int dz=Mathf.RoundToInt(WorldMap.Near(point.y,site.Z)-site.Z);
                if(Mathf.Abs(dx)>3 || Mathf.Abs(dz)>3)continue;
                var key=(site.PlanModel,site.Orientation);
                if(!plotShapes.TryGetValue(key,out var shape))
                {
                    shape=new HashSet<Vector2Int>();
                    BuildingPlots.VisitFootprint(key.PlanModel,key.Orientation,(x,z)=>shape.Add(new Vector2Int(x,z)));
                    plotShapes.Add(key,shape);
                }
                if(shape.Contains(new Vector2Int(dx,dz)))return site;
            }
            return null;
        }

        private SimUnit lastTapped;
        private float lastTapTime;
        private Vector2 lastTapPosition;

        private void TapFollower(int index,Vector2 pointer)
        {
            var person=UnitAt(index);
            if(!person.IsAlive || person.Imprisoned || !CanControl(person.Role))return;
            bool same=person==lastTapped && Time.unscaledTime-lastTapTime<.37f &&
                Vector2.Distance(pointer,lastTapPosition)<Mathf.Max(11,17*IslandHud.Scale);
            lastTapPosition=pointer;lastTapTime=Time.unscaledTime;lastTapped=same?null:person;
            hud.ForgetInspectedPerson();
            if(same)
            {
                // Repeat a click to collect the same occupation in this view.
                // Include only people who can also be selected by a drag.
                var window=new Rect(0,0,Screen.width,Screen.height);
                if(!ExtendSelection)ClearSelection();
                else RememberSelection();
                if(!IsSelected(index))selectedIndices.Add(index);
                for(int i=0;i<=Sim.MyPeopleCount;i++)
                {
                    var candidate=UnitAt(i);
                    if(candidate.Role!=person.Role || candidate.Boat!=null || IsSelected(i))continue;
                    if(InsideSelection(i,window,out _))selectedIndices.Add(i);
                }
                selectedIndex=index;
                SelectedBoat=inspectedBoat=null;
                UpdateFollowerSelection();
                followers[index].PlaySelectionVoice();
            }
            else if(ExtendSelection)
            {
                if(Keyboard.current?.shiftKey.isPressed==true && IsSelected(index))
                {
                    if(SelectionCount==1)ClearSelection();
                    else
                    {
                        RememberSelection();
                        selectedIndices.Remove(index);
                        if(index==selectedIndex)selectedIndex=selectedIndices[0];
                    }
                    UpdateFollowerSelection();
                    return;
                }
                AddToSelection(index);
            }
            else Select(index);
        }
    }
}
