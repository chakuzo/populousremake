using System.Collections.Generic;
using UnityEngine;

namespace PopulousRemake
{
    internal sealed class FireDisasterView : MonoBehaviour
    {
        private IslandSession game;
        private FireDisasterCast spell;
        private AudioSource ambience;
        private readonly List<SpriteRenderer> pool=new();
        private readonly List<(float x,float z,int alt,int born)> flight=new();
        private int used,previousTurn;

        internal void Initialize(IslandSession session,FireDisasterCast cast)
        {
            game=session; spell=cast; previousTurn=cast.StartTurn-1;
            ambience=game.RegisterEffectSource(gameObject.AddComponent<AudioSource>(), .35f);
            ambience.loop=true;
            if (cast.Model==16) GroundFireView.Attach(game,transform.parent,cast.Fire,cast.ImpactTurn+240);
            game.PlayIncantation(cast.Fire.Owner, cast.Model == 8 ? "FSTORM" : "VOLCANO", cast.Flight, cast.StartTurn);
        }

        private void Play(string name,float gain,float x,float z) =>
            game.PlaySpellSound(game.Art.FightSound(name), spell.Fire.Owner, x, z, gain);

        private void Particle(Sprite sprite,float x,float z,float height,float scale=1f)
        {
            if (!sprite) return;
            if (used==pool.Count)
            {
                var item=new GameObject("Spell particle").AddComponent<SpriteRenderer>();
                item.transform.SetParent(transform,false);
                pool.Add(item);
            }
            var part=pool[used++];
            part.enabled=true;
            part.sprite=sprite;
            var position=game.WorldPoint(x,z);
            position.y+=(height*WorldMap.HeightScale)-game.Map.SurfaceHeight(x,z);
            part.transform.SetPositionAndRotation(position,game.Rig.Camera.transform.rotation);
            part.transform.localScale=Vector3.one*scale;
        }

        private void LateUpdate()
        {
            if (!game) return;
            game.PositionSpellSound(ambience, spell.X, spell.Z, .35f);
            int turn=game.Sim.TickNumber,age=turn-spell.ImpactTurn;
            bool firestorm=spell.Model==8;
            while (previousTurn<turn)
            {
                int now=++previousTurn;
                if (!IslandHud.Modern && now<=spell.ImpactTurn)
                    spell.Flight.Emit(now-spell.StartTurn,(x,z,alt)=>flight.Add((x,z,alt,now)));
                if (now==spell.ImpactTurn)
                {
                    ambience.clip=game.Art.FightSound(firestorm ? "SP_FIRESTORM" : "SP_VOLC_START");
                    if (ambience.clip) ambience.Play();
                }
                if (!firestorm && now==spell.ImpactTurn+80) Play("SP_VOLC_RISE",.65f,spell.X,spell.Z);
                if (now==spell.ImpactTurn+(firestorm?220:160)) ambience.Stop();
                foreach (var meteor in spell.Meteors)
                    if (now==meteor.Land) {Play(firestorm ? "EXPLOSION_1" : "SHOT_VOLCANO",.26f,meteor.X,meteor.Z);break;}
            }
            if (IslandHud.Modern)
            {
                if (age>=240) Destroy(gameObject);
                return;
            }
            used=0;
            for (int i=flight.Count-1;i>=0;i--)
            {
                var p=flight[i];int a=turn-p.born;
                if (a>=game.Art.LightningSparks.Length) flight.RemoveAt(i);
                else Particle(game.Art.LightningSparks[a],p.x,p.z,p.alt);
            }
            foreach (var meteor in spell.Meteors)
            {
                int a=turn-meteor.Start,land=turn-meteor.Land;
                if (a<0 || land>=16) continue;
                float ground=game.Map.SurfaceHeight(meteor.X,meteor.Z)/WorldMap.HeightScale;
                if (land<0)
                {
                    float t=a+game.RenderTurnFraction;
                    float x=meteor.OriginX+meteor.StepX*t, z=meteor.OriginZ+meteor.StepZ*t;
                    var frames=meteor.ShotModel==4 ? game.Art.BlastFire :
                        meteor.ShotModel==7 ? game.Art.FirewarriorFire : game.Art.VolcanoBomb;
                    Particle(frames[a%frames.Length],x,z,meteor.HeightAt(t));
                    if (firestorm && a>0 && a<=8)
                        for (int n=0;n<4;n++)
                        {
                            float angle=(meteor.Start+n)*1.571f+a*.14f;
                            Particle(game.Art.FirestormSmoke[a-1],x+Mathf.Cos(angle)*a*.025f,
                                z+Mathf.Sin(angle)*a*.025f,1200+a*4);
                        }
                }
                else
                {
                    if (land<9) Particle(game.Art.BlastExplosion[land],meteor.X,meteor.Z,ground);
                    if (!firestorm && land<14) Particle(game.Art.VolcanoLava[land],meteor.X,meteor.Z,ground+2);
                    float drift=(meteor.Start&7)*.08f;
                    Particle(game.Art.BuildingSmoke[land%game.Art.BuildingSmoke.Length],
                        meteor.X+.12f*Mathf.Sin(drift+land*.35f),meteor.Z,ground+land*12);
                }
            }
            if (!firestorm && age>=111 && age<154)
            {
                for (int i=0;i<12;i++)
                {
                    float phase=(age+i*7)%16;
                    float x=spell.X+Mathf.Sin(i*2.4f)*phase/46;
                    float z=spell.Z+Mathf.Cos(i*2.4f)*phase/46;
                    float h=game.Map.SurfaceHeight(x,z)/WorldMap.HeightScale+phase*19;
                    Particle(game.Art.VolcanoPlume[(int)phase],x,z,h);
                }
            }
            for (int i=used;i<pool.Count;i++) pool[i].enabled=false;
            if (age>=240) Destroy(gameObject);
        }
    }

    public sealed partial class IslandSession
    {
        private void ShowFireDisaster(FireDisasterCast cast)
        {
            var effect=new GameObject(cast.Model==8?"Firestorm":"Volcano");
            effect.transform.SetParent(island.transform,false);
            effect.AddComponent<FireDisasterView>().Initialize(this,cast);
        }
    }
}
