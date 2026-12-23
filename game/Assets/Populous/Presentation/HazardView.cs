using UnityEngine;

namespace PopulousRemake
{
    internal sealed class HazardView : MonoBehaviour
    {
        private IslandSession game;
        private SpellHazard hazard;
        private FollowerSpellCast spell;
        private SpriteRenderer[] pieces;
        private AudioSource ambient;
        private int lastSound=-100;
        // The native radius-one search visits the centre twice before circling the eight neighbours.
        private static readonly Vector2Int[] SwampCells =
        {
            new(0,0), new(0,0), new(0,1), new(1,1), new(1,0),
            new(1,-1), new(0,-1), new(-1,-1), new(-1,0), new(-1,1)
        };
        // Each bit corresponds to one eligible cell in that traversal, including the repeated centre.
        private static readonly int[] ReedMasks = { 0x168, 0x040, 0x01a, 0x280, 0x020, 0x2c6, 0x20b, 0x399, 0x169, 0x304 };

        internal void Initialize(IslandSession session,FollowerSpellCast cast)
        {
            game=session; spell=cast;
            ambient=session.RegisterEffectSource(gameObject.AddComponent<AudioSource>());
            ambient.playOnAwake=false;
            ambient.spatialBlend=0;
        }

        private void CreatePieces()
        {
            bool swamp=spell.Model==11;
            pieces=new SpriteRenderer[swamp ? SwampCells.Length*2 : WindFunnel.LayerCount+WindFunnel.DustLifetime];
            for(int i=0;i<pieces.Length;i++)
            {
                var piece=new GameObject(swamp ? "Swamp reeds and mist" : "Whirlwind funnel").AddComponent<SpriteRenderer>();
                piece.transform.SetParent(transform,false);
                if (swamp)
                {
                    piece.spriteSortPoint=SpriteSortPoint.Pivot;
                    piece.sprite=i%2==0 ? game.Art.SwampMist[0] : game.Art.SwampReeds[hazard.ReedSprite];
                }
                else piece.sprite=i<16 ? game.Art.WhirlwindLayers[i] : game.Art.WindDust[0];
                pieces[i]=piece;
            }
        }

        private void LateUpdate()
        {
            int turn=game.Sim.TickNumber, age=turn-spell.ImpactTurn;
            if (hazard==null && age>=0)
            {
                hazard=game.Sim.HazardForView(spell);
                if (hazard!=null) { if (!IslandHud.Modern) CreatePieces(); }
                else if (age>2) { Destroy(gameObject); return; }
            }
            if (hazard==null) return;
            bool swamp=spell.Model==11;
            if (!game.Sim.IsFourTribeMatch || hazard.Finished && (swamp || age>=WindFunnel.DustEndAge))
            {
                Destroy(gameObject);
                return;
            }
            var camera=game.Rig.Camera;
            float x=hazard.X,z=hazard.Z;
            var centre=game.WorldPoint(x,z);
            if (age==0 && spell.Flight.IsDeflected)
                centre.y+=Mathf.Max(0,spell.Flight.TargetAltitude-TerrainSurface.SpellAltitude(game.Map,x,z))*WorldMap.HeightScale;
            var viewport=camera.WorldToViewportPoint(centre);
            bool audible=!hazard.Finished && viewport.z>0 && viewport.x>=0 && viewport.y>=0 && viewport.x<=1 && viewport.y<=1;
            if (audible && age>0 && !ambient.isPlaying && turn!=lastSound)
            {
                var clip=game.Art.FightSound(swamp ? "SP_SWAMP" : "SP_WHIRLWIND");
                if (clip!=null) ambient.PlayOneShot(clip,swamp ? .22f : .36f);
                lastSound=turn;
            }
            if (!audible && ambient.isPlaying) ambient.Stop();
            if (IslandHud.Modern) return;
            if (swamp)
            {
                DrawSwamp(camera);
                return;
            }
            var funnel=hazard.Funnel;
            for(int i=0;i<pieces.Length;i++)
            {
                var piece=pieces[i];
                float px,pz;
                int altitude;
                if(i<WindFunnel.LayerCount)
                {
                    piece.enabled=!hazard.Finished && i<funnel.VisibleLayers;
                    if(!piece.enabled) continue;
                    (px,pz,altitude)=funnel.Layers[i];
                    piece.transform.localScale=new Vector3((512/(WindFunnel.LayerCount-i))/256f,1,1);
                    // Native software capture on Inferno: RGB (140,106,71) at the centre of the funnel.
                    piece.color=new Color(.61f,.51f,.35f,.78f);
                }
                else
                {
                    int index=i-WindFunnel.LayerCount;
                    piece.enabled=funnel.HasDust(index,age);
                    if(!piece.enabled) continue;
                    var dust=funnel.Dust[index];
                    (px,pz,altitude)=(dust.x,dust.z,dust.altitude);
                    piece.color=new Color(1,1,1,.45f);
                }
                var point=game.WorldPoint(px,pz);
                point.y+=altitude*WorldMap.HeightScale-game.Map.SurfaceHeight(px,pz);
                piece.transform.SetPositionAndRotation(point,camera.transform.rotation);
            }
        }

        private void DrawSwamp(Camera camera)
        {
            int size=game.Map.Size;
            int cx=GridRoutes.Nearest(hazard.X,size), cz=GridRoutes.Nearest(hazard.Z,size);
            int frame=(int)(Time.unscaledTimeAsDouble*30 % game.Art.SwampMist.Length);
            int visibleCell=0;
            for (int i=0; i<SwampCells.Length; i++)
            {
                int x=GridRoutes.Wrap(cx+SwampCells[i].x,size), z=GridRoutes.Wrap(cz+SwampCells[i].y,size);
                var mist=pieces[2*i];
                var reed=pieces[2*i+1];
                bool land=!TerrainSurface.OpenSeaCell(game.Map,x,z);
                mist.enabled=land;
                reed.enabled=land && (ReedMasks[hazard.ReedLayout] & (1<<visibleCell))!=0;
                if (!land) continue;

                // Both bottom-centred sprites use the same map anchor. The fog is projected 32 raw units lower.
                var ground=game.WorldPoint(x+.25f,z+.25f);
                if (reed.enabled) reed.transform.SetPositionAndRotation(ground,camera.transform.rotation);
                mist.sprite=game.Art.SwampMist[(frame+visibleCell)%game.Art.SwampMist.Length];
                var low=ground-Vector3.up*(32*WorldMap.HeightScale);
                mist.transform.SetPositionAndRotation(low,camera.transform.rotation);
                visibleCell++;
            }
        }
    }

    public sealed partial class IslandSession
    {
        private void ShowHazard(FollowerSpellCast spell)
        {
            var effects=new GameObject(spell.Model==4 ? "Whirlwind spell" : "Swamp spell");
            effects.transform.SetParent(island.transform,false);
            effects.AddComponent<SummonView>().Initialize(this,spell);
            var area=new GameObject(spell.Model==4 ? "Whirlwind" : "Swamp");
            area.transform.SetParent(island.transform,false);
            area.AddComponent<HazardView>().Initialize(this,spell);
        }
    }
}
