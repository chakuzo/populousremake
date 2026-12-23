using System.Collections.Generic;
using UnityEngine;

namespace PopulousRemake
{
    internal sealed partial class WorldScenery
    {
        private Material carving,mobilePaint;
        private readonly Dictionary<int,Mesh> carvings=new();
        private readonly Dictionary<Monument,(Transform Jaw, Renderer Idol)> stoneMouths=new();
        private MaterialPropertyBlock prayerInk;
        private static readonly int Devotion=Shader.PropertyToID("_Devotion");

        private Mesh Art(int id,List<Object> resources,System.Func<IslandCraft,Mesh> create)
        {
            if(carvings.TryGetValue(id,out var mesh))return mesh;
            mesh=carvings[id]=create(new IslandCraft(unchecked(id*15173+987)));
            resources.Add(mesh);
            return mesh;
        }
        private Mesh NativeSite(WorldMap.LevelObject item,List<Object> resources)
        {
            if (item.Type==2 && item.Model==18) return Art(940,resources,m=>m.Archive());
            if (item.Type==2 && item.Model is 1 or 2 or 3 or 4 or 7 or 19)
                return Village(item.Model,item.Owner,0,4);
            if (item.Type!=5)return null;
            if (item.Model==12)
            {
                int shape=(item.AppearTurn/2)&3;
                return Art(960+item.Owner*4+shape,resources,m=>m.Sentinel(Banner(item.Owner),shape));
            }
            if (item.Model==9)return Art(920,resources,m=>m.Idol());
            if (item.Model is >=1 and <=6)
            {
                int v=(item.Cell.x*5+item.Cell.y*7)&3;
                return Art(800+item.Model*10+v,resources,m=>m.Tree(item.Model,v));
            }
            return null;
        }
        private Transform eastDoor,westDoor,vaultStar;
        private void HouseOfWisdom(WorldMap map,Vector2Int cell,List<Object> resources)
        {
            var baseTransform=vault.Filter.transform;
            int x=cell.x,z=cell.y;
            if (map.Buildings.Redirect(ref x,ref z))
            {
                var face=new Vector3(WorldMap.Near(x,cell.x)-cell.x,0,WorldMap.Near(z,cell.y)-cell.y);
                if(face.sqrMagnitude>.01f)baseTransform.localRotation=Quaternion.LookRotation(face);
            }
            Transform Attach(Mesh m)
            {
                var child=new GameObject(m.name);
                child.transform.SetParent(baseTransform,false);
                child.AddComponent<MeshFilter>().sharedMesh=m;
                child.AddComponent<MeshRenderer>().sharedMaterial=mobilePaint;
                return child.transform;
            }
            westDoor=Attach(Art(941,resources,m=>m.Archive(-1)));
            eastDoor=Attach(Art(942,resources,m=>m.Archive(1)));
            vaultStar=Attach(Art(943,resources,m=>m.VaultStar()));
            vaultStar.localPosition=Vector3.up*2.921f;
        }
        private void AnimateArchive(KnowledgeVault state,float turn,float fraction)
        {
            if (!eastDoor || state==null)return;
            float open=state.DrawNumber switch
            {
                153=>1,
                152=>state.ClosingDoor ? 1-(state.DoorAge+fraction)/40 : (state.DoorAge+fraction)/40,
                _=>0
            };
            float slide=Mathf.SmoothStep(0,.521f,open);
            westDoor.localPosition=Vector3.left*slide;
            eastDoor.localPosition=Vector3.right*slide;
            float lift=state.RewardPending?1:Mathf.Clamp01(state.Progress/(float)state.Threshold);
            vaultStar.localPosition=Vector3.up*(2.947f+.205f*lift+.067f*Mathf.Sin(turn*.121f));
            vaultStar.localRotation=Quaternion.Euler(0,turn*2.3f,7);
            vaultStar.localScale=Vector3.one*(state.PlanUnlocked?0:.82f+lift*.32f);
        }

        private void Oracle(Monument shrine,List<Object> resources)
        {
            var jaw=new GameObject("Hinged jaw");
            jaw.transform.SetParent(shrine.Filter.transform,false);
            jaw.AddComponent<MeshFilter>().sharedMesh=Art(921,resources,m=>m.Jaw());
            jaw.AddComponent<MeshRenderer>().sharedMaterial=mobilePaint;
            jaw.transform.localPosition=IslandCraft.OracleHinge;
            stoneMouths[shrine]=(jaw.transform,shrine.Filter.GetComponent<Renderer>());
        }
        private void AnimateOracle(Monument shrine,StoneHead state,float turn)
        {
            if (!stoneMouths.TryGetValue(shrine,out var piece))return;
            bool active=state?.Worshippers>0 || state?.RewardPending==true;
            float pulse=active?.5f+.5f*Mathf.Sin(turn*.349066f):0;
            float chant=pulse*pulse;
            piece.Jaw.localPosition=IslandCraft.OracleHinge-new Vector3(0,.018f*chant,.004f*chant);
            piece.Jaw.localRotation=Quaternion.Euler(11*chant,0,0);
            float scale=shrine==firestormHead?1.05f:1;
            shrine.Filter.transform.localScale=Vector3.one*scale+Vector3.up*(.012f*chant);
            if(!active && !piece.Idol.HasPropertyBlock())return;
            // Share the block with the pointer highlight on this individual head.
            prayerInk??=new MaterialPropertyBlock();
            piece.Idol.GetPropertyBlock(prayerInk);
            prayerInk.SetFloat(Devotion,active?.69f+.26f*pulse:0);
            piece.Idol.SetPropertyBlock(active || lastLit==piece.Idol?prayerInk:null);
        }
    }
}
