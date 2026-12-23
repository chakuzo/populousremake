using UnityEngine;

namespace PopulousRemake
{
    internal sealed class SpellMeteorView : MonoBehaviour
    {
        private IslandSession session;
        private SpellMeteor meteor;
        private SpriteRenderer[] orbs, smoke;
        private int lastTurn;
        private bool heardLanding;

        internal void Initialize(IslandSession game,SpellMeteor effect)
        {
            session=game;
            meteor=effect;
            lastTurn=game.Sim.TickNumber;
            heardLanding=effect.WaveTurns.Count>0;
        }

        private SpriteRenderer[] MakeSprites(int count,string label)
        {
            var sprites=new SpriteRenderer[count];
            for (int i=0;i<count;i++)
            {
                var sprite=new GameObject(label).AddComponent<SpriteRenderer>();
                sprite.transform.SetParent(transform,false);
                sprites[i]=sprite;
            }
            return sprites;
        }

        private void Place(SpriteRenderer sprite,float x,float z,float altitude,Sprite frame)
        {
            var point=session.WorldPoint(x,z);
            point.y+=altitude*WorldMap.HeightScale-session.Map.SurfaceHeight(x,z);
            sprite.sprite=frame;
            sprite.transform.SetPositionAndRotation(point,session.Rig.Camera.transform.rotation);
        }

        private void Play(string cue,float gain)
        {
            var cast=meteor.Cast;
            session.PlaySpellSound(session.Art.FightSound(cue),cast.Owner,cast.X,cast.Z,gain);
        }

        private void LateUpdate()
        {
            int now=session.Sim.TickNumber;
            int age=now-meteor.StartTurn;
            if (age>=48) { Destroy(gameObject); return; }
            if (!IslandHud.Modern && age>=2)
            {
                orbs??=MakeSprites(meteor.Orbs.Length,"Meteor orb");
                float fraction=session.RenderTurnFraction;
                var frames=session.Art.AngelOrb;
                int frame=Mathf.FloorToInt((age-2+fraction)*30f/IslandSimulation.TicksPerSecond);
                for (int i=0;i<orbs.Length;i++)
                {
                    var orb=meteor.Orbs[i];
                    orbs[i].enabled=orb.Visible;
                    if (!orb.Visible) continue;
                    var previous=meteor.PreviousOrbs[i];
                    Place(orbs[i],Mathf.Lerp(previous.X,orb.X,fraction),Mathf.Lerp(previous.Z,orb.Z,fraction),
                        Mathf.Lerp(previous.Altitude,orb.Altitude,fraction),frames[(frame+meteor.FrameOffsets[i])%frames.Length]);
                }
            }

            int pulseAge=now-meteor.Cast.PulseTurn;
            if (!IslandHud.Modern && meteor.DepartureSmoke!=null && pulseAge>=0 && pulseAge<7)
            {
                smoke??=MakeSprites(meteor.DepartureSmoke.Length,"Teleport smoke");
                int phase=Mathf.FloorToInt((pulseAge+session.RenderTurnFraction)*30f/IslandSimulation.TicksPerSecond)&3;
                var frame=session.Art.BuildingDust[(pulseAge<4 ? 0 : 4)+phase];
                for (int i=0;i<smoke.Length;i++)
                {
                    var puff=meteor.DepartureSmoke[i];
                    Place(smoke[i],puff.X,puff.Z,puff.Altitude+pulseAge*10,frame);
                }
            }
            else if (smoke!=null)
            {
                foreach (var sprite in smoke) Destroy(sprite.gameObject);
                smoke=null;
            }

            if (meteor.Cast.Model==13 && lastTurn<meteor.StartTurn+1 && age>=1)
                Play("ANGEL_FALL",.70f);
            if (!heardLanding && meteor.WaveTurns.Count>0)
            {
                // Two ground callbacks produce one audible 473_Angelland in the native mix.
                Play("ANGEL_LAND",.70f);
                heardLanding=true;
            }
            if (meteor.Cast.Model==13 && meteor.BreakTurn!=int.MaxValue)
            {
                if (lastTurn<meteor.Cast.PulseTurn && pulseAge>=0) Play("ANGEL_APPEAR",.38f);
                if (lastTurn<meteor.Cast.PulseTurn+1 && pulseAge>=1) Play("EXPLOSION_1",.70f);
            }
            lastTurn=now;
        }
    }

    public sealed partial class IslandSession
    {
        private void ShowSpellMeteor(SpellMeteor meteor)
        {
            var obj=new GameObject("Descending meteor");
            obj.transform.SetParent(island.transform,false);
            obj.AddComponent<SpellMeteorView>().Initialize(this,meteor);
        }
    }
}
