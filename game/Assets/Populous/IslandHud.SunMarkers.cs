using UnityEngine;
using static PopulousRemake.SunPaint;

namespace PopulousRemake
{
    internal sealed partial class IslandHud
    {
        // Both charts speak the same language. A disguise changes the
        // silhouette as well as the colour on the opponent's chart.
        private void MarkFollower(Vector2 point,SimUnit person,bool globe,bool selected=false)
        {
            if(!Painting)return;
            bool ours=person.Tribe==game.Sim.Viewer;
            var role=ours?person.Role:person.DisplayRole(game.Sim.Viewer);
            var ink=ChartInk(ours?person.Tribe:person.DisplayTribe);
            var rim=selected?Shine:Obsidian;
            if(role==UnitRole.Shaman)
            {
                // Keep a narrow light rim even when the leader is in a crowd.
                // A Brave is 4.9 units across at the same chart scale.
                float d=globe?10:7;
                Tint(Centre(point,d),paint.Disk,Obsidian);
                Tint(Centre(point,d*.88f),paint.Disk,selected?Shine:White);
                Tint(Centre(point,d*.63f),paint.Disk,ink);
                return;
            }
            (Texture2D shape,float size)=role switch
            {
                UnitRole.Warrior=>(paint.Gem,8.1f),
                UnitRole.Firewarrior=>(Texture2D.whiteTexture,5.8f),
                UnitRole.Preacher=>(paint.Cross,9.4f),
                UnitRole.Spy=>(paint.Disk,6.7f),
                _=>(paint.Disk,4.9f)
            };
            size*=globe?1.39f:selected?1.18f:1;
            Tint(Centre(point,size),shape,rim);
            Tint(Centre(point,size-(globe?2.4f:1.7f)),shape,ink);
            if(role==UnitRole.Spy)Tint(Centre(point,size*.36f),shape,Obsidian);
        }

        private void MarkAngel(Vector2 point,Tribe tribe,float width)
        {
            if(!Painting)return;
            var ink=ChartInk(tribe);
            CoastArt.Seal(Centre(point,width+5),12,Obsidian);
            CoastArt.Seal(Centre(point,width+2),12,White);
            CoastArt.Seal(Centre(point,width),12,ink);
        }
    }
}
