using System.Collections.Generic;
using UnityEngine;
using Cue = PopulousRemake.BattlefieldMix.Cue;

namespace PopulousRemake
{
    internal sealed class GuardFightAudio : MonoBehaviour
    {
        private IslandSession session;
        private IslandSimulation simulation;
        private AudioSource towerBell;
        private readonly Dictionary<SimUnit, AudioSource> emitters = new Dictionary<SimUnit, AudioSource>();

        internal void Initialize(IslandSession game)
        {
            session = game;
            simulation = game.Sim;
            if(!IslandHud.Modern) simulation.CombatActionFinished += FinishAttack;
            simulation.UnitDied += Death;
            simulation.DrowningStarted += WaterEntry;
            simulation.LightningThrowSoundDue += Thrown;
            simulation.BlastThrowStarted += Thrown;
            simulation.LightningDeathSoundDue += PlayDeath;
            simulation.HutWorkSound += Work;
            simulation.ManualWoodSound += Timber;
            simulation.SermonSound += Sermon;
            simulation.SpyLitFire += LightFire;
            simulation.GuardTowerAlarm += RingTowerBell;
        }

        private void RingTowerBell(DwellingSite tower)
        {
            if (towerBell==null) towerBell=session.RegisterEffectSource(gameObject.AddComponent<AudioSource>(),.65f);
            if (towerBell.isPlaying) return;
            var clip=session.Art.FightSound("FIGHT_ALARM");
            if (clip!=null) { towerBell.clip=clip; towerBell.Play(); }
        }

        private void FinishAttack(SimUnit unit, CombatAction action) => StrikeSound(unit,unit.AttackTarget,action);

        internal void StrikeSound(SimUnit unit,SimUnit target,CombatAction action)
        {
            if(IslandHud.Modern && unit.Role==UnitRole.Shaman && action!=CombatAction.Push)
            {
                Play(unit,"FLESH_HIT",action==CombatAction.Kick?.42f:.33f);
                return;
            }
            // The native person frame callback queues PUSH on completing a kick, too.
            if (action == CombatAction.Push || action == CombatAction.Kick) Play(unit, "PUSH", .42f);
            else if (action == CombatAction.Punch)
            {
                if (unit.Role!=UnitRole.Warrior || unit.IsGhost || target==null || !target.IsAlive)
                {
                    Play(unit,"PUNCH",.42f);
                    return;
                }
                if (target.Role==UnitRole.Warrior) Play(unit,"SWORD",.23f);
                else
                {
                    Play(unit,"FLESH_HIT",.28f);
                    Play(target,"FLESH_OUCH",.34f);
                }
            }
        }

        private readonly List<(SimUnit person,float turn)> lastCries=new();

        private void LateUpdate()
        {
            if(lastCries.Count==0 || !session || simulation!=session.Sim)return;
            float turn=simulation.TickNumber+session.RenderTurnFraction;
            for(int i=lastCries.Count-1;i>=0;i--)
                if(turn>=lastCries[i].turn)
                {
                    if(turn-lastCries[i].turn<3) PlayDeath(lastCries[i].person);
                    lastCries.RemoveAt(i);
                }
        }

        private void Death(SimUnit unit)
        {
            // A direct Lightning victim voices death on landing, seventeen turns after losing life.
            if(unit.LightningDraw>=0)return;
            var view=IslandHud.Modern?session.FightingFigure(unit):null;
            if(view && view.Finish.Contact>simulation.TickNumber)
                lastCries.Add((unit,view.Finish.Contact));
            else PlayDeath(unit);
        }

        private void PlayDeath(SimUnit unit)
        {
            if (unit.IsGhost) Play(unit,"GHOST_DIE",.34f);
            else if (unit.Role == UnitRole.Shaman) Play(unit, unit.Tribe==session.Sim.Viewer ? "SHAMAN_DIE" : "ESHAMAN_DIE", .27f);
            else Play(unit, "DIE", .34f);
        }

        private void Thrown(SimUnit unit) => Play(unit, "INTO_AIR", .20f);

        private void Sermon(SimUnit person, string cue) => Play(person,cue,cue=="CONVERT" ? .5f : .14f);
        private void LightFire(SimUnit spy) => Play(spy,"SET_ALIGHT",.32f);

        private void WaterEntry(SimUnit unit)
        {
            Play(unit,"DROWN",.34f);
            Play(unit,"W_SPLASH",.32f);
        }

        private void Timber(SimUnit unit,string cue)
        {
            // Lifting a loose pile shares its recording with attacks on walls.
            if(session.Sim.OnShores && cue=="LIFT_WOOD")return;
            Play(unit,cue,session.Sim.OnShores?.12f:cue=="DROP_WOOD"?.23f:.38f);
        }

        private void Work(SimUnit unit, HutWorkAction action)
        {
            // The 3D worker sounds the strike at the bottom of the swing.
            if(action is HutWorkAction.Chop or HutWorkAction.Build && IslandHud.Modern && session.ModelledSkirmish)return;
            // Centered native recordings give building taps a much lower level than chopping or stomping.
            float gain = action switch
            {
                HutWorkAction.Chop => .38f,
                HutWorkAction.Stomp => .21f,
                HutWorkAction.Build => .05f,
                _ => 0f
            };
            Play(unit, null, gain, action);
        }

        private void Play(SimUnit unit, string cue, float gain, HutWorkAction? work = null)
        {
            Vector2 focus = session.Rig.Focus;
            var offset = new Vector2(WorldMap.Near(unit.X, focus.x) - focus.x, WorldMap.Near(unit.Z, focus.y) - focus.y);
            // Fit to the near, six-cell and twelve-cell native stereo captures at opening zoom.
            float level = gain * Mathf.Clamp01(1f - offset.magnitude / 20f);
            if (level<=0 && session.FieldAudio==null)return;
            var clip = work.HasValue ? session.Art.WorkSound(work.Value) : session.Art.FightSound(cue);
            if (!clip) return;
            if(session.FieldAudio!=null)
            {
                var type=cue switch
                {
                    "SHAMAN_DIE" or "ESHAMAN_DIE" => Cue.Voice,
                    "DIE" or "GHOST_DIE" or "DROWN" => Cue.Fall,
                    "FLESH_OUCH" => Cue.Pain,
                    "INTO_AIR" => Cue.Thrown,
                    "W_SPLASH" => Cue.Splash,
                    "PUNCH" or "PUSH" => Cue.Blow,
                    "FLESH_HIT" or "SWORD" => Cue.Blade,
                    "PREACH" or "CONVERT" or "ENEMY_PREACH" => Cue.Preach,
                    "LIFT_WOOD" or "DROP_WOOD" => Cue.Timber,
                    _ => Cue.Work
                };
                session.FieldAudio.Play(type,clip,unit.X,unit.Z,gain);
                return;
            }
            if (!emitters.TryGetValue(unit, out var source))
            {
                source = session.RegisterEffectSource(gameObject.AddComponent<AudioSource>());
                emitters.Add(unit, source);
            }
            var right = session.Rig.Camera.transform.right;
            source.panStereo = Mathf.Clamp((offset.x * right.x + offset.y * right.z) / 10f, -.7f, .7f);
            source.PlayOneShot(clip, level);
        }

        private void OnDestroy()
        {
            if (simulation == null) return;
            simulation.CombatActionFinished -= FinishAttack;
            simulation.UnitDied -= Death;
            simulation.DrowningStarted -= WaterEntry;
            simulation.LightningThrowSoundDue -= Thrown;
            simulation.BlastThrowStarted -= Thrown;
            simulation.LightningDeathSoundDue -= PlayDeath;
            simulation.HutWorkSound -= Work;
            simulation.ManualWoodSound -= Timber;
            simulation.SermonSound -= Sermon;
            simulation.SpyLitFire -= LightFire;
            simulation.GuardTowerAlarm -= RingTowerBell;
        }
    }
}
