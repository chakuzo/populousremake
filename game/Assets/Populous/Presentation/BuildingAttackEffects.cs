using System.Collections.Generic;
using UnityEngine;

namespace PopulousRemake
{
    internal sealed partial class BuildingAttackEffects : MonoBehaviour
    {
        private sealed class DustBurst
        {
            internal DakiniBuilding Site;
            internal int Turn = -1000;
            internal readonly SpriteRenderer[] Puffs = new SpriteRenderer[18];
            internal readonly Vector2[] Offsets = new Vector2[18];
            internal readonly SpriteRenderer[] Columns = new SpriteRenderer[6];
            internal readonly Vector2[] SmokeOffsets = new Vector2[6];
            internal int ColumnCount;
            internal MeshRenderer[] Fires;
        }

        private IslandSession session;
        private WorldLandscape landscape;
        private IslandSimulation simulation;
        private AudioSource sound;
        private DustBurst[] bursts;
        private readonly List<(WoodSource source,int start,MeshRenderer fire,SpriteRenderer[] smoke)> stockFires = new();
        private Material flameMaterial;
        private Mesh flameQuad;
        private MaterialPropertyBlock flameProperties;
        private static readonly int FlameFrame = Shader.PropertyToID("_FlameFrame");

        internal void Initialize(IslandSession owner, WorldLandscape world)
        {
            session = owner;
            landscape = world;
            flameMaterial = world.FlameMaterial;
            flameProperties = new MaterialPropertyBlock();
            simulation = owner.Sim;
            if(session.FieldAudio==null)sound=session.RegisterEffectSource(gameObject.AddComponent<AudioSource>());
            simulation.BuildingSound += PlaySound;
            simulation.WindLayerLost += TearLoose;
            simulation.FoundationGaveWay += Collapse;
            if(IslandHud.Modern) { enabled=false; return; }
            bursts = new DustBurst[simulation.RaisedBuildings.Count];
            for (int i = 0; i < bursts.Length; i++)
                bursts[i] = new DustBurst { Site = simulation.RaisedBuildings[i] };
            simulation.TimberIgnited += AddTimberFire;
            foreach (var source in simulation.WoodSources)
                if (source.BurnTurn>=0 && simulation.TickNumber-source.BurnTurn<=83) AddTimberFire(source);
        }

        private void Collapse(DakiniBuilding wall)=>TearLoose(wall,wall.CollapseStage);

        // Sample on the turn the visible layer leaves the hut, not on
        // every exposure tick. A missed frame cannot swallow the crash.
        private void TearLoose(DakiniBuilding site,int layer)
        {
            void Play(BattlefieldMix.Cue family,string cue,float level,float pitch)
            {
                var clip=session.Art.FightSound(cue);
                if(!clip)clip=session.Art.FightSound("WOOD_STRESS");
                if(session.FieldAudio!=null)
                    session.FieldAudio.Play(family,clip,site.X,site.Z,level,pitch);
                else session.PlaySpellSound(clip,site.Owner,site.X,site.Z,level,pitch);
            }
            if(site.Destroyed)
            {
                Play(BattlefieldMix.Cue.Collapse,"BLDG_EXPLODE",.85f,.94f);
                return;
            }
            if(layer==4)Play(BattlefieldMix.Cue.Timber,"WOOD_STRESS",.75f,1.06f);
            Play(BattlefieldMix.Cue.Splinter,layer%2==0?"BRANCH_BREAK":"SHRAPNEL",
                layer%2==0?.71f:.39f,.79f+layer*.047f);
        }

        private void PlaySound(DakiniBuilding site, bool stress)
        {
            if(simulation.OnShores && !stress)
            {
                // A single low thud at contact. Reserve splintering timber for
                // a section actually breaking off the building.
                var thud=session.Art.FightSound("PUNCH");
                if(session.FieldAudio!=null)session.FieldAudio.Play(BattlefieldMix.Cue.Timber,thud,site.X,site.Z,.18f,.78f);
                else session.PlaySpellSound(thud,site.Owner,site.X,site.Z,.18f,.78f);
                return;
            }
            if(session.FieldAudio!=null)
            {
                session.FieldAudio.Play(BattlefieldMix.Cue.Timber,session.Art.FightSound(stress?"WOOD_STRESS":"CHOP_WOOD"),
                    site.X,site.Z,stress?.14f:.32f);
                return;
            }
            var focus = session.Rig.Focus;
            var offset = new Vector2(WorldMap.Near(site.X, focus.x) - focus.x, WorldMap.Near(site.Z, focus.y) - focus.y);
            float gain = Mathf.Clamp01(1f - offset.magnitude / 20f) * (stress ? .14f : .32f);
            if (gain <= 0) return;
            var clip = session.Art.FightSound(stress ? "WOOD_STRESS" : "CHOP_WOOD");
            if (clip == null) return;
            var right = session.Rig.Camera.transform.right;
            sound.panStereo = Mathf.Clamp((offset.x * right.x + offset.y * right.z) / 10f, -.7f, .7f);
            sound.PlayOneShot(clip, gain);
        }

        private void LateUpdate()
        {
            if (simulation == null || session.Art == null) return;
            UpdateStrikeFires();
            UpdateTimberFires();
            if (simulation.RaisedBuildings.Count > bursts.Length)
            {
                int first = bursts.Length;
                System.Array.Resize(ref bursts, simulation.RaisedBuildings.Count);
                for (int i = first; i < bursts.Length; i++) bursts[i] = new DustBurst { Site = simulation.RaisedBuildings[i] };
            }
            if (simulation.RaisedBuildings.Count == 0)
            {
                foreach (var burst in bursts)
                {
                    if (burst.Fires != null) foreach (var fire in burst.Fires) fire.enabled = false;
                    foreach (var puff in burst.Puffs) if (puff != null) puff.enabled = false;
                    foreach (var column in burst.Columns) if (column != null) column.enabled = false;
                }
                return;
            }
            foreach (var burst in bursts)
            {
                var site = burst.Site;
                UpdateFires(burst);
                if (burst.Turn != site.LastVisualLossTurn)
                {
                    burst.Turn = site.LastVisualLossTurn;
                    var random = new System.Random(burst.Turn + site.X * 127);
                    var anchors = landscape.RoofEmitters(site,site.LastLostModel);
                    for (int i = 0; anchors.Length>0 && i < (site.Destroyed ? 2 : 1) && burst.ColumnCount < burst.Columns.Length; i++)
                    {
                        int slot = burst.ColumnCount++;
                        var smoke = new GameObject("Damaged timber smoke");
                        smoke.transform.SetParent(transform, false);
                        burst.Columns[slot] = smoke.AddComponent<SpriteRenderer>();
                        var anchor=anchors[random.Next(anchors.Length)];
                        burst.SmokeOffsets[slot] = new Vector2(anchor.x,anchor.z)/16;
                    }
                    for (int i = 0; i < burst.Puffs.Length; i++)
                        burst.Offsets[i] = new Vector2((float)(random.NextDouble() * 2 - 1), (float)(random.NextDouble() * 2 - 1))
                            * (site.Model == 7 ? 1.1f : .8f);
                }
                // Smoke model 3 appears in small groups 4..7 turns after a section gives way.
                // Each puff rises 10 altitude units per turn for seven turns.
                int elapsed = simulation.TickNumber - burst.Turn;
                for (int i = 0; i < burst.ColumnCount; i++)
                {
                    var column = burst.Columns[i];
                    // A 440-turn holdout still had native columns after the building disappeared.
                    float opacity = site.Destroyed ? Mathf.Clamp01((456f - elapsed) / 16f) : 1f;
                    column.enabled = opacity > 0;
                    if (!column.enabled) continue;
                    var offset = burst.SmokeOffsets[i];
                    var position = session.WorldPoint(site.X + offset.x, site.Z + offset.y);
                    column.transform.SetPositionAndRotation(position, session.Rig.Camera.transform.rotation);
                    column.color = new Color(1, 1, 1, opacity);
                    int frame = ((int)((simulation.TickNumber + session.RenderTurnFraction) * 2.25f) + 3 * i) & 15;
                    column.sprite = session.Art.BuildingSmoke[frame];
                }
                if (elapsed > 20) continue;
                for (int i = 0; i < burst.Puffs.Length; i++)
                {
                    int age = elapsed - 4 - i % 4;
                    bool visible = age >= 0 && age < 7 && (site.Destroyed || i < 10);
                    var puff = burst.Puffs[i];
                    if (puff == null && visible)
                    {
                        var particle = new GameObject("Building dust");
                        particle.transform.SetParent(transform, false);
                        puff = burst.Puffs[i] = particle.AddComponent<SpriteRenderer>();
                    }
                    if (puff == null) continue;
                    puff.enabled = visible;
                    if (!visible) continue;
                    var offset = burst.Offsets[i];
                    var position = session.WorldPoint(site.X + offset.x, site.Z + offset.y);
                    position.y += .22f + (age + session.RenderTurnFraction) * 10 * WorldMap.HeightScale;
                    puff.transform.SetPositionAndRotation(position, session.Rig.Camera.transform.rotation);
                    puff.sprite = session.Art.BuildingDust[age];
                }
            }
        }

        private void UpdateFires(DustBurst burst)
        {
            var site = burst.Site;
            int age = simulation.TickNumber - site.BurnStartTurn;
            if (age >= 135 && burst.Fires == null) return;
            var anchors = landscape.RoofEmitters(site,site.BurningModel);
            int count=anchors.Length+1;
            if (burst.Fires == null || burst.Fires.Length<count)
            {
                int first=burst.Fires?.Length ?? 0;
                System.Array.Resize(ref burst.Fires,count);
                for (int i=first;i<count;i++) burst.Fires[i]=MakeFire("Burning timber");
            }
            for (int i=count;i<burst.Fires.Length;i++) burst.Fires[i].enabled=false;
            for (int i = 0; i < count; i++)
            {
                var fire = burst.Fires[i];
                bool central=i==anchors.Length;
                (int x,int z,int scale) anchor=central ? (0,0,160) : anchors[i];
                int fireAge = central ? simulation.TickNumber - site.LastDirectStrikeTurn : age;
                bool active = fireAge < (central ? 24 : 135) && !(central && HasStrikeFire(site));
                fire.enabled = active;
                if (!active) continue;
                int size = central ? 160 - 6 * fireAge :
                    fireAge < 10 ? 1 + fireAge * (anchor.scale / 10) :
                    Mathf.Max(1,anchor.scale - Mathf.Max(0, fireAge - 106) * (anchor.scale / 28));
                fire.transform.localScale = Vector3.one * (size / 512f);
                Vector2 offset = new Vector2(anchor.x, anchor.z) / 16;
                var position = session.WorldPoint(site.X + offset.x, site.Z + offset.y);
                fire.transform.SetPositionAndRotation(position, session.Rig.Camera.transform.rotation);
                flameProperties.SetFloat(FlameFrame, (fireAge + 3 * i) % 9);
                fire.SetPropertyBlock(flameProperties);
            }
        }

        private MeshRenderer MakeFire(string name)
        {
            if (flameQuad == null)
            {
                flameQuad = new Mesh { name = "Timber fire" };
                flameQuad.vertices = new[] { new Vector3(-.52f, 0), new Vector3(.52f, 0),
                    new Vector3(-.52f, 1.1f), new Vector3(.52f, 1.1f) };
                // BL320 row zero is the top of the flame.
                flameQuad.uv = new[] { Vector2.up, Vector2.one, Vector2.zero, Vector2.right };
                flameQuad.triangles = new[] { 0, 2, 1, 2, 3, 1 };
            }
            var flame = new GameObject(name);
            flame.transform.SetParent(transform, false);
            flame.AddComponent<MeshFilter>().sharedMesh = flameQuad;
            var renderer = flame.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = flameMaterial;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            return renderer;
        }

        private void AddTimberFire(WoodSource source)
        {
            var fire=MakeFire("Burning wood source");
            fire.enabled=false;
            var smoke=new SpriteRenderer[7];
            for (int i=0;i<smoke.Length;i++)
            {
                var puff=new GameObject("Burning wood smoke");
                puff.transform.SetParent(transform,false);
                smoke[i]=puff.AddComponent<SpriteRenderer>();
                smoke[i].enabled=false;
            }
            stockFires.Add((source,source.BurnTurn,fire,smoke));
        }

        private void UpdateTimberFires()
        {
            for (int i=stockFires.Count-1;i>=0;i--)
            {
                var (source,start,fire,smoke)=stockFires[i];
                int age=simulation.TickNumber-start-1;
                if (age<0) continue;
                if (age>=83)
                {
                    if (fire!=null) Destroy(fire.gameObject);
                    foreach (var puff in smoke) Destroy(puff.gameObject);
                    stockFires.RemoveAt(i);
                    continue;
                }
                var origin=session.WorldPoint(source.X,source.Z);
                var rotation=session.Rig.Camera.transform.rotation;
                if (age<76)
                {
                    int size=age<10 ? 1+32*age : 320-11*Mathf.Max(0,age-47);
                    fire.transform.SetPositionAndRotation(origin,rotation);
                    fire.transform.localScale=Vector3.one*(size/512f);
                    flameProperties.SetFloat(FlameFrame,age%9);
                    fire.SetPropertyBlock(flameProperties);
                    fire.enabled=true;
                }
                else if (fire!=null) Destroy(fire.gameObject);
                // Scenery fire emits one seven-turn puff per turn, starting the turn after ignition of the flame.
                for (int n=0;n<smoke.Length;n++)
                {
                    int birth=age-n;
                    var puff=smoke[n];
                    puff.enabled=birth>=1 && birth<=76;
                    if (!puff.enabled) continue;
                    uint seed=unchecked((uint)(start+birth*31+source.X*131+source.Z*109)*2654435761u);
                    var offset=new Vector3(((int)(seed>>8&63)-32)/512f,
                        (110+(6+(seed&1))*(n+session.RenderTurnFraction))*WorldMap.HeightScale,((int)(seed>>20&63)-32)/512f);
                    puff.transform.SetPositionAndRotation(origin+offset,rotation);
                    puff.sprite=session.Art.BuildingDust[n];
                }
            }
        }

        private void OnDestroy()
        {
            if (flameQuad != null) Destroy(flameQuad);
            if (simulation != null)
            {
                simulation.BuildingSound -= PlaySound;
                simulation.WindLayerLost -= TearLoose;
                simulation.FoundationGaveWay -= Collapse;
                simulation.TimberIgnited -= AddTimberFire;
            }
        }
    }
}
