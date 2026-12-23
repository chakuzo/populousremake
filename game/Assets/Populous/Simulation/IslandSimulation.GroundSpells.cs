using System;
using System.Collections.Generic;

namespace PopulousRemake
{
    internal sealed class GroundFireSource
    {
        internal readonly Tribe Owner;
        internal GroundFireSource(Tribe owner) { Owner=owner; }
        internal event Action<SimUnit,int> FireStep;
        internal void EmitSmoke(SimUnit person,int turn) => FireStep?.Invoke(person,turn);
    }

    internal sealed class GroundSpellCast
    {
        internal readonly int Model, StartTurn, Side;
        internal int ImpactTurn=>StartTurn+Flight.ReleaseTurn;
        internal readonly float X, Z;
        internal readonly LandBridgeFlight Flight;
        internal readonly List<(int x,int z,int altitude)> Rupture = new();
        internal readonly List<(int x,int z)> Lava = new();
        internal readonly GroundFireSource Fire;
        internal bool Dispersed;
        internal int Duration => Model==10 ? 64 : 120;

        internal readonly HashSet<int> ChangedVertices = new();
        private (int x,int z)? flowSource;
        private readonly Random variation;
        private readonly double[] height = new double[64];
        private readonly double[] downhill = new double[64];
        private readonly int[] lower = new int[64];
        private readonly int[] runoff = new int[64];
        private static readonly int[] Neighbours = {-8,-1,1,8,-9,-7,7,9};

        internal GroundSpellCast(int model,IPlayfield world,SimUnit shaman,float x,float z,int turn,int seed)
        {
            Model=model;
            Fire=new GroundFireSource(shaman.Tribe);
            X=GridRoutes.Wrap(x,world.Size);
            Z=GridRoutes.Wrap(z,world.Size);
            StartTurn=turn;
            variation=new Random(seed);
            Side=variation.Next(4);
            Flight=new LandBridgeFlight(world,shaman,X,Z,TerrainSurface.SpellAltitude(world,X,Z));

        }

        internal bool AdvanceGround(IPlayfield world,int turn)
        {
            int age=turn-ImpactTurn;
            ChangedVertices.Clear();
            if (Model==10) return age>0 && age<64 && Erode(world);
            if (age==60) return OpenFault(world);
            return age>60 && age<84 && SettleLava(world,age-60);
        }

        // The original erodes a drifting 8x8 patch. Its interior drains into the steepest of
        // eight neighbours. A channel receiving runoff from upstream cuts faster than a ridge.
        private bool Erode(IPlayfield world)
        {
            int startX=GridRoutes.Nearest(X,world.Size)+variation.Next(4)-6;
            int startZ=GridRoutes.Nearest(Z,world.Size)+variation.Next(4)-6;
            int top=0;
            Array.Clear(runoff,0,runoff.Length);
            for (int i=0;i<64;i++)
            {
                int h=world.GetHeight(GridRoutes.Wrap(startX+i%8,world.Size),GridRoutes.Wrap(startZ+i/8,world.Size));
                height[i]=h==0 ? -50 : h;
                top=Math.Max(top,h);
            }
            if (top==0) return false;
            for (int z=1;z<7;z++)
            for (int x=1;x<7;x++)
            {
                int i=z*8+x;
                downhill[i]=-2;
                for (int n=0;n<Neighbours.Length;n++)
                {
                    int j=i+Neighbours[n];
                    double grade=(height[i]-height[j])*(n<4 ? 1 : .707107);
                    if (grade<=downhill[i]) continue;
                    downhill[i]=grade;
                    lower[i]=j;
                }
            }
            int greatestRunoff=1;
            // EE accumulates upstream catchments in descending two-unit altitude bands.
            for (int band=top;band>=0;band-=2)
            for (int z=1;z<7;z++)
            for (int x=1;x<7;x++)
            {
                int i=z*8+x;
                if (height[i]>band || height[i]<=band-2 || downhill[i]<0) continue;
                int j=lower[i];
                runoff[j]+=runoff[i]+1;
                greatestRunoff=Math.Max(greatestRunoff,runoff[j]);
            }
            for (int z=1;z<7;z++)
            for (int x=1;x<7;x++)
            {
                int i=z*8+x;
                if (height[i]<=0 || downhill[i]<0) continue;
                double channel=0;
                if (runoff[i]>1)
                    channel=downhill[i]*(50000.0/65536)*(.5+runoff[i]/(double)greatestRunoff)*Jitter();
                double loose=downhill[i]*(4000.0/65536)*Jitter();
                height[i]-=loose+channel;
                height[lower[i]]+=loose*.75;
            }
            bool changed=false;
            for (int i=0;i<64;i++)
            {
                int x=GridRoutes.Wrap(startX+i%8,world.Size),z=GridRoutes.Wrap(startZ+i/8,world.Size);
                int h=Math.Max(0,(int)Math.Floor(height[i]));
                if (h==world.GetHeight(x,z)) continue;
                world.SetHeight(x,z,h);
                ChangedVertices.Add(z*world.Size+x);
                changed=true;
            }
            return changed;
        }

        private double Jitter() => .75+variation.Next(32768)/65536.0;

        private bool OpenFault(IPlayfield world)
        {
            int cx=GridRoutes.Nearest(X,world.Size),cz=GridRoutes.Nearest(Z,world.Size);
            // Lava square coordinates refer to the upper-left vertex of the original map cell.
            for (int t=-5;t<5;t++)
            for (int width=-1;width<=0;width++)
            {
                int x=GridRoutes.Wrap(cx+(Side<2 ? width : t),world.Size);
                int z=GridRoutes.Wrap(cz+(Side<2 ? t : width),world.Size);
                if (TerrainSurface.CellMean(world,x,z)>world.WaterHeight) Lava.Add((x,z));
            }
            for (int dz=-7;dz<=7;dz++)
            for (int dx=-7;dx<=7;dx++)
            {
                bool lowered=Side switch {0=>dx<0,1=>dx>=0,2=>dz<0,_=>dz>=0};
                if (!lowered) continue;
                int drop=(int)(600-75*Math.Sqrt(dx*dx+dz*dz));
                if (drop<=0) continue;
                int x=GridRoutes.Wrap(cx+dx,world.Size),z=GridRoutes.Wrap(cz+dz,world.Size);
                int before=world.GetHeight(x,z);
                if (before<=0) continue;
                Rupture.Add((x,z,before));
                ChangedVertices.Add(z*world.Size+x);
                world.SetHeight(x,z,Math.Max(0,before-drop));
            }
            // The fault can cut a one-unit coastal vertex back to zero. The original
            // restores its waterline after the surrounding terrain has finished dropping.
            foreach (var corner in Rupture) TerrainSurface.RefreshCoast(world,corner.x,corner.z);
            if (Lava.Count>0)
            {
                var start=Lava[0];
                // A flow starts on the lip of the fissure and runs down into the cut.
                // The observed 24-turn release deposits roughly 600ÃƒÂ¢Ã¢â€šÂ¬Ã¢â‚¬Å“750 height units.
                if (world.GetHeight(start.x,start.z)-world.GetHeight(Lava[Lava.Count-1].x,Lava[Lava.Count-1].z)>128)
                    start=Lava[Lava.Count-1];
                flowSource=start;
            }
            return Rupture.Count>0;
        }

        private bool SettleLava(IPlayfield world,int age)
        {
            if (!flowSource.HasValue) return false;
            var source=flowSource.Value;
            int reach=1+age/4;
            int size=world.Size;
            // Spread the cooling rock between neighbouring low points as the flow lengthens.
            for (int load=0;load<8;load++)
            {
                int x=source.x,z=source.z;
                for (int step=0;step<reach;step++)
                {
                    int bestX=x,bestZ=z,lowest=world.GetHeight(x,z);
                    int direction=variation.Next(4);
                    for (int n=0;n<4;n++)
                    {
                        int dir=(direction+n)&3;
                        int nx=GridRoutes.Wrap(x+(dir==0 ? 1 : dir==2 ? -1 : 0),size);
                        int nz=GridRoutes.Wrap(z+(dir==1 ? 1 : dir==3 ? -1 : 0),size);
                        int h=world.GetHeight(nx,nz);
                        if (h>=lowest) continue;
                        bestX=nx;bestZ=nz;lowest=h;
                    }
                    if (bestX==x && bestZ==z) break;
                    x=bestX;z=bestZ;
                }
                world.SetHeight(x,z,world.GetHeight(x,z)+4);
                ChangedVertices.Add(z*size+x);
            }
            return true;
        }

        internal bool IsLavaAt(float x,float z,int size)
        {
            var cell=(GridRoutes.Nearest(x,size),GridRoutes.Nearest(z,size));
            return Lava.Contains(cell);
        }
    }

    public sealed partial class IslandSimulation
    {
        private readonly List<GroundSpellCast> groundSpells=new();
        internal readonly struct LandDamage
        {
            internal readonly int HotFrom, HotUntil, FertileAt;
            internal LandDamage(int hotFrom,int hotUntil,int fertileAt)
            {
                HotFrom=hotFrom; HotUntil=hotUntil; FertileAt=fertileAt;
            }
        }
        private readonly Dictionary<int,LandDamage> scorchedGround=new();
        private readonly List<int> recoveredLand=new();
        private int nextLandRecovery=int.MaxValue;
        internal IReadOnlyDictionary<int,LandDamage> ScorchedGround => scorchedGround;
        internal bool IsScorched(int x,int z) => scorchedGround.ContainsKey(z*world.Size+x);

        private void DamageLand(int cell,int hotFrom,int hotUntil,int lastScorch)
        {
            // Original Inferno cleared the building restriction in sixteen-turn batches,
            // about 6,000ÃƒÂ¢Ã¢â€šÂ¬Ã¢â‚¬Å“6,400 turns after the fissure or the last active lava flow.
            int fertileAt=(lastScorch+6288+15)&~15;
            if (scorchedGround.TryGetValue(cell,out var previous))
            {
                fertileAt=Math.Max(previous.FertileAt,fertileAt);
                if (previous.HotUntil>=hotFrom)
                {
                    hotFrom=Math.Min(previous.HotFrom,hotFrom);
                    hotUntil=Math.Max(previous.HotUntil,hotUntil);
                }
            }
            scorchedGround[cell]=new LandDamage(hotFrom,hotUntil,fertileAt);
            nextLandRecovery=Math.Min(nextLandRecovery,fertileAt);
        }

        private void RecoverDamagedLand()
        {
            if (TickNumber<nextLandRecovery) return;
            nextLandRecovery=int.MaxValue;
            recoveredLand.Clear();
            foreach (var cell in scorchedGround)
            {
                if (cell.Value.FertileAt<=TickNumber) recoveredLand.Add(cell.Key);
                else nextLandRecovery=Math.Min(nextLandRecovery,cell.Value.FertileAt);
            }
            foreach (int cell in recoveredLand) scorchedGround.Remove(cell);
        }
        internal float QuakeShake(float x,float z)
        {
            float strength=0;
            foreach (var spell in groundSpells)
            {
                if (spell.Model!=14) continue;
                int age=TickNumber-spell.ImpactTurn;
                if (age<=0 || age>=120) continue;
                float falloff=Math.Max(0,1-CellDistance(spell.X,spell.Z,x,z)/400);
                strength=Math.Max(strength,falloff*(float)Math.Sin(Math.Min(age,120-age)*Math.PI/240));
            }
            return strength;
        }
        private int lastGroundCast { get=>Book.Ground; set=>Book.Ground=value; }
        internal event Action<GroundSpellCast> GroundSpellStarted;
        internal int GroundSpellCastAge => TickNumber-lastGroundCast<CastingTurns ? TickNumber-lastGroundCast : -1;
        internal float GroundSpellRange => CurrentSpellRange(16);

        internal CastTarget CheckGroundSpellTarget(int model,float x,float z)
        {
            if ((model!=10 && model!=14) || !IsFourTribeMatch || SkirmishEnded || !Leader.IsAlive ||
                IsShamanCasting || Leader.IsAirborne || Leader.GroundShoved ||
                SpellShots(model)<=Book.Reserved[model] || float.IsNaN(x) || float.IsNaN(z) ||
                float.IsInfinity(x) || float.IsInfinity(z)) return CastTarget.Blocked;
            float dx=GridRoutes.Delta(Leader.X,x,world.Size),dz=GridRoutes.Delta(Leader.Z,z,world.Size);
            return dx*dx+dz*dz<=GroundSpellRange*GroundSpellRange ? CastTarget.Available : CastTarget.OutOfRange;
        }

        internal bool CastGroundSpell(int model,float x,float z)
        {
            if (CheckGroundSpellTarget(model,x,z)!=CastTarget.Available) return false;
            BeginMobileCast(Leader,x,z);
            lastGroundCast=TickNumber;
            Book.Reserved[model]++;
            BeginGroundSpell(model,Leader,x,z);
            return true;
        }

        private void BeginGroundSpell(int model,SimUnit caster,float x,float z)
        {
            var spell=new GroundSpellCast(model,world,caster,x,z,TickNumber,combatRandom.Next());
            FollowDeck(caster,spell.Flight,spell.X,spell.Z);
            groundSpells.Add(spell);
            ReportCast(caster,model,x,z);
            GroundSpellStarted?.Invoke(spell);
        }

        private bool AdvanceGroundSpells()
        {
            bool changed=false;
            for (int i=groundSpells.Count-1;i>=0;i--)
            {
                var spell=groundSpells[i];
                int age=TickNumber-spell.ImpactTurn;
                if (age==0)
                {
                    DeliverShot(spell.Fire.Owner,spell.Model);
                }
                bool moved=spell.AdvanceGround(world,TickNumber);
                if (spell.Model==14 && age==60)
                    foreach (var cell in spell.Lava) DamageLand(cell.z*world.Size+cell.x,TickNumber+1,TickNumber+13,TickNumber);
                if (spell.Model==14 && age==62)
                    foreach (var cell in spell.Lava) IgniteTimberCell(cell.x,cell.z);
                if (moved) disturbedVertices.UnionWith(spell.ChangedVertices);
                if (moved || (spell.Model==14 && age>0)) AffectGroundSpellOccupants(spell,age,moved);
                changed|=moved;
                if (age>=spell.Duration) groundSpells.RemoveAt(i);
            }
            return changed;
        }

        private bool AllSeaAt(int x,int z)
        {
            int nx=GridRoutes.Wrap(x+1,world.Size),nz=GridRoutes.Wrap(z+1,world.Size);
            return world.GetHeight(x,z)<=world.WaterHeight && world.GetHeight(nx,z)<=world.WaterHeight &&
                world.GetHeight(x,nz)<=world.WaterHeight && world.GetHeight(nx,nz)<=world.WaterHeight;
        }

        private void AffectGroundSpellOccupants(GroundSpellCast spell,int age,bool moved)
        {
            foreach (var site in raisedBuildings)
            {
                if (site.Destroyed || CellDistance(spell.X,spell.Z,site.X,site.Z)>80) continue;
                if (spell.Model==14 && (age==24 || age==56 || age==88) &&
                    CellDistance(spell.X,spell.Z,site.X,site.Z)<64 && combatRandom.Next(4)==0)
                {
                    site.Rock(8);
                    site.Hit(2001,spell.Fire.Owner);
                }
                if (!moved) continue;
                if (spell.Model==14 && spell.IsLavaAt(site.X,site.Z,world.Size) && site.TouchesGround(spell.ChangedVertices,world.Size))
                    IgniteRoof(site,RoofFireSource.Earthquake,spell.Fire.Owner);
            }
            if (moved)
            {
                for (int i=woodSources.Count-1;i>=0;i--)
                {
                    var wood=woodSources[i];
                    if (wood.Wood<100 || wood.Unavailable) continue;
                    int x=wood.X,z=wood.Z,nx=GridRoutes.Wrap(x+1,world.Size),nz=GridRoutes.Wrap(z+1,world.Size);
                    if (!spell.ChangedVertices.Contains(z*world.Size+x) && !spell.ChangedVertices.Contains(z*world.Size+nx) &&
                        !spell.ChangedVertices.Contains(nz*world.Size+x) && !spell.ChangedVertices.Contains(nz*world.Size+nx)) continue;
                    if (!AllSeaAt(x,z)) continue;
                    ReleaseTimberCollectors(wood);
                    wood.SinkTurn=TickNumber;
                }
            }
            Apply(Shaman);
            foreach (var unit in braves) Apply(unit);
            foreach (var unit in enemies) Apply(unit);
            foreach (var p in wildmen) Apply(p.Body);

            void Apply(SimUnit person)
            {
                if (!person.IsAlive || (person.IsAirborne && !person.FallingWithGround) || person.Boat!=null || person.IsInsideHut ||
                    CellDistance(spell.X,spell.Z,person.X,person.Z)>72) return;
                if (person.GroundBurnUntil>=TickNumber) return;
                if (spell.Model==14 && age>=60 && age<84 && spell.IsLavaAt(person.X,person.Z,world.Size))
                {
                    if (age>60) IgnitePerson(person,spell.Fire);
                    return;
                }
                if (moved && !person.FallingWithGround && TerrainSurface.SpellAltitude(world,person.X,person.Z)<=world.WaterHeight &&
                    !(person.HasOldFooting && person.LastFootAltitude-world.WaterHeight>32))
                    StartDrowning(person,spell.Fire.Owner);
            }
        }

        internal bool IgnitePerson(SimUnit person,GroundFireSource source)
        {
            if (person==null || source==null || !person.IsAlive || (person.IsAirborne && !person.FallingWithGround) || person.Boat!=null ||
                person.IsInsideHut || person.GroundBurnUntil>=TickNumber) return false;
            // A 4,000-life EE Brave survived 71 hits of 31. Smoke and a voice accompany every step.
            ClearCurrentOrder(person);
            person.Stop();
            person.GroundFire=source;
            person.GroundBurnUntil=TickNumber+71;
            person.FireHeadingChange=TickNumber+1;
            return true;
        }

        private void AdvanceGroundBurn(SimUnit unit)
        {
            if (unit.GroundFire==null) return;
            if (!unit.IsAlive || TickNumber>unit.GroundBurnUntil)
            {
                unit.GroundFire=null;
                return;
            }
            if (TickNumber==unit.GroundBurnUntil-71) return;
            double facing=Math.Atan2(unit.FacingX,unit.FacingZ);
            if (TickNumber>=unit.FireHeadingChange)
            {
                unit.FireHeading=facing+(combatRandom.NextDouble()*2-1)*Math.PI;
                unit.FireHeadingChange=TickNumber+4+combatRandom.Next(12);
            }
            double turn=Math.Atan2(Math.Sin(unit.FireHeading-facing),Math.Cos(unit.FireHeading-facing));
            facing+=Math.Max(-Math.PI/4,Math.Min(Math.PI/4,turn));
            unit.FacingX=(float)Math.Sin(facing);
            unit.FacingZ=(float)Math.Cos(facing);
            const float runningStep=116f/512;
            if (!unit.FallingWithGround && unit.LastForcedStep!=TickNumber)
            {
                unit.X=GridRoutes.Wrap(unit.X+runningStep*unit.FacingX,world.Size);
                unit.Z=GridRoutes.Wrap(unit.Z+runningStep*unit.FacingZ,world.Size);
            }
            unit.GroundFire.EmitSmoke(unit,TickNumber);
            DamagePerson(unit,unit.NominalLife/32,attacker:unit.GroundFire.Owner);
        }
    }

    public sealed partial class SimUnit
    {
        internal int GroundBurnUntil=-1;
        internal GroundFireSource GroundFire;
        internal int FireHeadingChange;
        internal double FireHeading;
    }
}
