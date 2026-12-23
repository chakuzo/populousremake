using System.Collections.Generic;
using UnityEngine;

namespace PopulousRemake
{
    internal sealed class FlattenView : MonoBehaviour
    {
        private IslandSession game;
        private FlattenCast cast;
        private readonly List<(SpriteRenderer sprite,float x,float z,int altitude,int born)> flight = new();
        private readonly SpriteRenderer[,] rays = new SpriteRenderer[32,7];
        private int previous;

        internal void Initialize(IslandSession session, FlattenCast spell)
        {
            game = session;
            cast = spell;
            previous = spell.StartTurn-1;
            game.PlayIncantation(cast.Owner, "FLATTEN", cast.Flight, cast.StartTurn);
        }

        private SpriteRenderer Spark(string label)
        {
            var sprite = new GameObject(label).AddComponent<SpriteRenderer>();
            sprite.transform.SetParent(transform,false);
            return sprite;
        }

        private void LateUpdate()
        {
            if (!game) return;
            int turn = game.Sim.TickNumber, age = turn-cast.ImpactTurn;
            while (previous < turn)
            {
                int t = ++previous;
                if (t == cast.ImpactTurn) game.PlaySpellSound(game.Art.FightSound("SP_FLATTEN"), cast.Owner, cast.X, cast.Z, .55f);
                if (!IslandHud.Modern && t <= cast.ImpactTurn) cast.Flight.Emit(t-cast.StartTurn,(x,z,altitude) =>
                    flight.Add((Spark("Spell flight"),x,z,altitude,t)));
            }
            if (IslandHud.Modern)
            {
                if (turn>=cast.ImpactTurn) Destroy(gameObject);
                return;
            }
            var face = game.Rig.Camera.transform.rotation;
            var frames = game.Art.LightningSparks;
            for (int i = flight.Count-1; i >= 0; i--)
            {
                var part = flight[i];
                int frame = turn-part.born;
                if (frame >= frames.Length)
                {
                    Destroy(part.sprite.gameObject);
                    flight.RemoveAt(i);
                    continue;
                }
                var pos = game.WorldPoint(part.x,part.z);
                pos.y += part.altitude*WorldMap.HeightScale-game.Map.SurfaceHeight(part.x,part.z);
                part.sprite.sprite = frames[frame];
                part.sprite.transform.SetPositionAndRotation(pos,face);
            }
            if (age >= 1 && age <= 20)
            {
                for (int ray=0;ray<32;ray++)
                {
                    DrawRay(ray,0,age<=14,age-1,cast.Altitude,0,16,age-1);
                    for (int trail=0;trail<6;trail++)
                    {
                        int emitted=age-trail;
                        bool visible=emitted>=1 && emitted<=15;
                        DrawRay(ray,trail+1,visible,Mathf.Max(0,emitted-2),
                            visible ? cast.TrailAltitude(ray,emitted) : 0,6,6,trail);
                    }
                }
            }
            if (age>20)
            {
                if (rays[0,0])
                    for (int i=0;i<32;i++)
                    for (int j=0;j<7;j++)
                        if (rays[i,j]) rays[i,j].enabled=false;
                if (flight.Count==0) Destroy(gameObject);
            }
        }

        private void DrawRay(int ray,int slot,bool visible,int step,int altitude,int first,int count,int age)
        {
            var part=rays[ray,slot];
            if (!visible)
            {
                if (part) part.enabled=false;
                return;
            }
            if (!part) rays[ray,slot]=part=Spark(slot==0 ? "Flatten head" : "Flatten trail");
            var (x,z)=cast.RayPoint(ray,step);
            var position=game.WorldPoint(x,z);
            position.y+=altitude*WorldMap.HeightScale-game.Map.SurfaceHeight(x,z);
            int frame=Mathf.FloorToInt((age+game.RenderTurnFraction)*30f/IslandSimulation.TicksPerSecond)%count;
            part.sprite=game.Art.HomeSparkles[first+frame];
            part.enabled=true;
            part.transform.SetPositionAndRotation(position,game.Rig.Camera.transform.rotation);
        }
    }

    public sealed partial class IslandSession
    {
        private void ShowFlatten(FlattenCast cast)
        {
            var effect = new GameObject("Flatten");
            effect.transform.SetParent(island.transform,false);
            effect.AddComponent<FlattenView>().Initialize(this,cast);
        }
    }
}
