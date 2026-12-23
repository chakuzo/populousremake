using UnityEngine;

namespace PopulousRemake
{
    internal sealed class GroundSpellView : MonoBehaviour
    {
        private GroundParticles particles;
        private IslandSession game;
        private GroundSpellCast spell;
        private AudioSource rumble;
        private int previous;

        internal void Initialize(IslandSession owner,GroundSpellCast cast)
        {
            game=owner;
            spell=cast;
            particles=new GroundParticles(owner,transform);
            previous=cast.StartTurn-1;
            rumble=owner.RegisterEffectSource(gameObject.AddComponent<AudioSource>(),.45f);
            rumble.loop=true;
            if (cast.Model==14) GroundFireView.Attach(owner,transform.parent,cast.Fire,cast.ImpactTurn+84);
            game.PlayIncantation(cast.Fire.Owner, cast.Model == 10 ? "ERODE" : "QUAKE", cast.Flight, cast.StartTurn);
        }

        private void Play(string cue) =>
            game.PlaySpellSound(game.Art.FightSound(cue), spell.Fire.Owner, spell.X, spell.Z, .7f);

        private void LateUpdate()
        {
            if (!game) return;
            game.PositionSpellSound(rumble, spell.X, spell.Z, .45f);
            int turn=game.Sim.TickNumber;
            while (previous<turn)
            {
                int t=++previous;
                int age=t-spell.ImpactTurn;
                if (!IslandHud.Modern && age<=0) spell.Flight.Emit(t-spell.StartTurn,(x,z,h)=>particles.Emit(x,z,h,t,GroundParticle.Shot));
                if (age==1)
                {
                    rumble.clip=game.Art.FightSound(spell.Model==10 ? "SP_ERODE" : "SP_QUAKE");
                    if (rumble.clip) rumble.Play();
                }
                if (spell.Model==14 && age==60)
                {
                    Play("LANDSPLIT");
                    if (!IslandHud.Modern) foreach (var corner in spell.Rupture)
                        particles.Emit(corner.x-.5f,corner.z-.5f,corner.altitude,t,GroundParticle.Dust);
                }
                if (spell.Model==14 && age==61 && spell.Lava.Count>0) Play("VOLCANO_FIRE");
                if (age>=spell.Duration) rumble.Stop();
            }
            particles.Present(turn);
            if (turn>=spell.ImpactTurn+spell.Duration && particles.Count==0) Destroy(gameObject);
        }

    }

    public sealed partial class IslandSession
    {
        private void ShowGroundSpell(GroundSpellCast cast)
        {
            var effect=new GameObject(cast.Model==10 ? "Erosion" : "Earthquake");
            effect.transform.SetParent(island.transform,false);
            effect.AddComponent<GroundSpellView>().Initialize(this,cast);
        }
    }
}
