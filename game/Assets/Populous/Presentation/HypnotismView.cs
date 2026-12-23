using System.Collections.Generic;
using UnityEngine;

namespace PopulousRemake
{
    internal sealed class HypnotismView : MonoBehaviour
    {
        private IslandSession session;
        private FollowerSpellCast spell;
        private SpriteRenderer pulse;
        private readonly List<(SpriteRenderer spark,int born)> sparks = new List<(SpriteRenderer,int)>();
        private int lastTurn, audibleFrom;

        internal void Initialize(IslandSession game, FollowerSpellCast cast)
        {
            session = game;
            spell = cast;
            lastTurn = cast.StartTurn - 1;
            audibleFrom = game.Sim.TickNumber;
            if (!IslandHud.Modern) pulse = NewSprite("Hypnotism pulse");
            if (pulse) pulse.enabled = false;
            string cue = spell.Model switch { 6=>"INVIS", 18=>"WRATH",19=>"SHIELD",20=>"BLOODLUST",21=>"TELEPORT",_=>"HYPNO" };
            session.PlayIncantation(cast.Owner, cue, cast.Flight, cast.StartTurn);
        }

        private SpriteRenderer NewSprite(string label)
        {
            var renderer = new GameObject(label).AddComponent<SpriteRenderer>();
            renderer.transform.SetParent(transform,false);
            return renderer;
        }

        private void Play(string name) =>
            session.PlaySpellSound(session.Art.FightSound(name), spell.Owner, spell.X, spell.Z, .55f);

        private void LateUpdate()
        {
            if (session == null) return;
            int now = session.Sim.TickNumber;
            while (lastTurn < now)
            {
                int turn = ++lastTurn;
                if (!IslandHud.Modern && turn <= spell.ImpactTurn)
                    spell.Flight.Emit(turn-spell.StartTurn,(x,z,altitude) => {
                        var spark = NewSprite("Hypnotism flight");
                        var pos = session.WorldPoint(x,z);
                        pos.y += altitude*WorldMap.HeightScale-session.Map.SurfaceHeight(x,z);
                        spark.transform.position = pos;
                        spark.color = new Color(1,1,1,.6f);
                        sparks.Add((spark,turn));
                    });
                if (turn >= audibleFrom && turn == spell.ImpactTurn && spell.Model is 7 or 18)
                    Play(spell.Model==7 ? "HYPNOTISE" : "SP_WRATH");
                if (turn >= audibleFrom && turn == spell.PulseTurn && spell.MadeFollowersInvisible) Play("INVIS");
            }
            if (IslandHud.Modern)
            {
                if (now>=spell.PulseTurn+2) Destroy(gameObject);
                return;
            }
            var rotation = session.Rig.Camera.transform.rotation;
            var trail = session.Art.LightningSparks;
            for (int i=sparks.Count-1; i>=0; i--)
            {
                var (spark,born) = sparks[i];
                if (now-born >= trail.Length)
                {
                    Destroy(spark.gameObject);
                    sparks.RemoveAt(i);
                }
                else
                {
                    spark.sprite = trail[now-born];
                    spark.transform.rotation = rotation;
                }
            }
            int age = now-spell.ImpactTurn;
            var frames = session.Art.HypnotismFrames;
            pulse.enabled = spell.Model == 7 && age>=0 && age<frames.Length;
            if (pulse.enabled)
            {
                pulse.sprite = frames[age];
                pulse.transform.SetPositionAndRotation(session.WorldPoint(spell.X,spell.Z)+Vector3.up*.035f,rotation);
            }
            if (age>=frames.Length && sparks.Count==0) Destroy(gameObject);
        }
    }

    public sealed partial class IslandSession
    {
        private void PlayRevealSound(SimUnit unit)
        {
            PlaySpellSound(Art.FightSound("INVIS_OFF"), unit.Tribe, unit.X, unit.Z, .5f);
        }

        private void ShowHypnotism(FollowerSpellCast cast)
        {
            var effect = new GameObject(cast.Model switch {6=>"Invisibility",18=>"Armageddon",19=>"Magical Shield",20=>"Bloodlust",21=>"Teleport",_=>"Hypnotism"});
            effect.transform.SetParent(island.transform,false);
            effect.AddComponent<HypnotismView>().Initialize(this,cast);
        }
    }
}
