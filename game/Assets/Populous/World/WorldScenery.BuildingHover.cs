using UnityEngine;
using System;
using System.Collections.Generic;

namespace PopulousRemake
{
    public sealed partial class WorldLandscape
    {
        internal void LightBuilding(DwellingSite site,DakiniBuilding wall,TrainingHut hut,Vector2Int? home,WorshipSite? head,WoodSource wood)
            => scenery?.LightBuilding(site,wall,hut,home,head,wood,Residents);

        internal void DrawBuildingHover(Camera camera,Vector2 pointer,DwellingSite site,DakiniBuilding wall,TrainingHut hut,
            Vector2Int? home,WorshipSite? head,int turn)
        {
            scenery?.DrawBuildingHover(camera,pointer,site,wall,hut,home,head,turn);
        }
    }

    internal sealed partial class WorldScenery
    {
        private MeshFilter HoverFilter(DwellingSite site,DakiniBuilding wall,TrainingHut hut,
            Vector2Int? home,WorshipSite? head,out bool friendly)
        {
            MeshFilter filter=null;
            friendly=true;
            if (head.HasValue)
                filter=ShrineFor(head.Value)?.Filter;
            else if (site!=null)
            {
                friendly=site.Tribe==Tribe.Blue;
                foreach (var village in villageSites)
                    if (village.Site==site.Construction) { filter=village.Structure; break; }
            }
            else if (wall!=null && dakiniViews.TryGetValue(new Vector2Int(wall.X,wall.Z),out var village))
            {
                filter=village.Filter;
                friendly=false;
            }
            else if (hut!=null)
            {
                foreach (var training in trainingViews)
                    if (training.Site==hut) { filter=training.Structure; break; }
            }
            else if (home.HasValue)
            {
                foreach (var house in homeHuts)
                    if (house.Cell==home.Value) { filter=house.Collider.GetComponent<MeshFilter>(); break; }
            }
            return filter;
        }

        private Renderer lastLit;
        private bool priorInk;
        private MaterialPropertyBlock focusInk;
        private static readonly int FocusInk=Shader.PropertyToID("_FocusInk");

        internal void LightBuilding(DwellingSite site,DakiniBuilding wall,TrainingHut hut,Vector2Int? home,WorshipSite? head,WoodSource wood,IslandSimulation sim)
        {
            var filter=HoverFilter(site,wall,hut,home,head,out bool friendly);
            if(site!=null && sim!=null)friendly=sim.Allied(site.Tribe,sim.Viewer);
            var target=filter && filter.gameObject.activeInHierarchy ? filter.GetComponent<Renderer>() : null;
            bool tree=false;
            if(!target && wood!=null && standing.TryGetValue(wood,out var trunk) && trunk.gameObject.activeInHierarchy)
            {
                target=trunk.GetComponent<Renderer>();
                tree=true;
            }
            if(target==lastLit)return;
            focusInk??=new MaterialPropertyBlock();
            if(lastLit)
            {
                lastLit.GetPropertyBlock(focusInk);
                focusInk.SetVector(FocusInk,Vector4.zero);
                lastLit.SetPropertyBlock(priorInk || disturbed.Exists(entry=>entry.trunk==lastLit)?focusInk:null);
            }
            lastLit=target;
            if(!target)return;
            priorInk=target.HasPropertyBlock();
            target.GetPropertyBlock(focusInk);
            focusInk.SetVector(FocusInk,tree ? new Vector4(1,.92f,.41f,1.6f) :
                friendly ? new Vector4(1,.81f,.32f,1.13f) : new Vector4(1,.25f,.05f,1.35f));
            target.SetPropertyBlock(focusInk);
        }

        Texture2D hoverEdge;
        Mesh lastHoverMesh;
        Matrix4x4 lastHoverProjection;
        int lastHoverWidth,lastHoverHeight;
        RectInt hoverBounds;
        readonly List<Vector3> hoverVertices=new();
        readonly List<int> hoverTriangles=new();
        Vector2[] projected;
        byte[] rim;
        Color32[] hoverPixels;
        int[] flood;

        internal void DrawBuildingHover(Camera camera,Vector2 pointer,DwellingSite site,DakiniBuilding wall,TrainingHut hut,
            Vector2Int? home,WorshipSite? head,int turn)
        {
            MeshFilter filter=HoverFilter(site,wall,hut,home,head,out var friendly);
            if (filter==null || !filter.gameObject.activeInHierarchy || filter.sharedMesh==null) return;
            // The command picker also accepts the ground inside the footprint.
            if (!filter.TryGetComponent<MeshCollider>(out var solid) || !solid.Raycast(camera.ScreenPointToRay(pointer),out var hit,150f) || !head.HasValue && Sightline.Occludes(hit)) return;
            var mesh=filter.sharedMesh;
            int w=camera.pixelWidth,h=camera.pixelHeight;
            var projection=camera.projectionMatrix*camera.worldToCameraMatrix*filter.transform.localToWorldMatrix;
            bool changed=lastHoverMesh!=mesh;
            if (changed)
            {
                mesh.GetVertices(hoverVertices);
                mesh.GetTriangles(hoverTriangles,0);
                if (projected==null || projected.Length<hoverVertices.Count) projected=new Vector2[hoverVertices.Count];
            }
            if (changed || !lastHoverProjection.Equals(projection) || lastHoverWidth!=w || lastHoverHeight!=h)
            {
                lastHoverMesh=mesh;
                lastHoverProjection=projection;
                lastHoverWidth=w;
                lastHoverHeight=h;
                BuildHoverEdge(projection,w,h);
            }
            if (hoverBounds.width<=0 || hoverBounds.height<=0) return;
            var tint=GUI.color;
            float pulse=.80f+.20f*Mathf.Cos((turn-32)*(2*Mathf.PI/4.8f));
            GUI.color=friendly ? new Color(1,.97f,.96f,pulse) : new Color(1,.145f,0,pulse);
            GUI.DrawTextureWithTexCoords(new Rect(hoverBounds.x,h-hoverBounds.yMax,hoverBounds.width,hoverBounds.height),
                hoverEdge,new Rect(0,0,(float)hoverBounds.width/hoverEdge.width,(float)hoverBounds.height/hoverEdge.height),true);
            GUI.color=tint;
        }

        void BuildHoverEdge(Matrix4x4 projection,int screenWidth,int screenHeight)
        {
            var min=new Vector2(screenWidth,screenHeight);
            var max=Vector2.zero;
            for (int i=0;i<hoverVertices.Count;i++)
            {
                var clip=projection.MultiplyPoint(hoverVertices[i]);
                var pixel=new Vector2((clip.x+1)*(.5f*screenWidth),(clip.y+1)*(.5f*screenHeight));
                projected[i]=pixel;
                min=Vector2.Min(min,pixel); max=Vector2.Max(max,pixel);
            }
            const int margin=6;
            int left=Mathf.Max(0,Mathf.FloorToInt(min.x)-margin), bottom=Mathf.Max(0,Mathf.FloorToInt(min.y)-margin);
            int width=Mathf.Min(screenWidth,Mathf.CeilToInt(max.x)+margin)-left;
            int height=Mathf.Min(screenHeight,Mathf.CeilToInt(max.y)+margin)-bottom;
            hoverBounds=new RectInt(left,bottom,width,height);
            if (width<=0 || height<=0) return;
            if (hoverEdge==null || hoverEdge.width<width || hoverEdge.height<height)
            {
                int capacityX=Mathf.NextPowerOfTwo(Mathf.Max(width,hoverEdge ? hoverEdge.width : 0));
                int capacityY=Mathf.NextPowerOfTwo(Mathf.Max(height,hoverEdge ? hoverEdge.height : 0));
                if (hoverEdge==null)
                {
                    hoverEdge=new Texture2D(capacityX,capacityY,TextureFormat.RGBA32,false,true)
                    { name="Pointed building silhouette",filterMode=FilterMode.Point,wrapMode=TextureWrapMode.Clamp };
                    sceneryResources.Add(hoverEdge);
                }
                else hoverEdge.Reinitialize(capacityX,capacityY);
                rim=new byte[capacityX*capacityY];
                hoverPixels=new Color32[rim.Length];
                flood=new int[rim.Length];
            }
            Array.Clear(rim,0,rim.Length);
            int stride=hoverEdge.width;
            for (int i=0;i<hoverTriangles.Count;i+=3)
                CoverTriangle(projected[hoverTriangles[i]],projected[hoverTriangles[i+1]],projected[hoverTriangles[i+2]],stride);

            // The native highlight follows the exterior and the open doorway, skipping enclosed windows.
            // Flood the uncovered pixels from the four screen-space bounds of the projected mesh.
            int next=0,tail=0;
            void Visit(int p)
            {
                if (rim[p]!=0) return;
                rim[p]=1;
                flood[tail++]=p;
            }
            for (int x=0;x<width;x++) { Visit(x); Visit((height-1)*stride+x); }
            for (int y=0;y<height;y++) { Visit(y*stride); Visit(y*stride+width-1); }
            while (next<tail)
            {
                int p=flood[next++], x=p%stride;
                if (x>0) Visit(p-1);
                if (x+1<width) Visit(p+1);
                if (p>=stride) Visit(p-stride);
                if (p<(height-1)*stride) Visit(p+stride);
            }
            // A two-pass chamfer distance gives the original two bright pixels and three fading steps.
            for (int y=0;y<height;y++)
            for (int x=0;x<width;x++)
            {
                int p=y*stride+x;
                if (rim[p]!=1) { rim[p]=0; continue; }
                int distance=16;
                if (x>0) distance=Math.Min(distance,rim[p-1]+3);
                if (y>0)
                {
                    distance=Math.Min(distance,rim[p-stride]+3);
                    if (x>0) distance=Math.Min(distance,rim[p-stride-1]+4);
                    if (x+1<width) distance=Math.Min(distance,rim[p-stride+1]+4);
                }
                rim[p]=(byte)distance;
            }
            for (int y=height-1;y>=0;y--)
            for (int x=width-1;x>=0;x--)
            {
                int p=y*stride+x,distance=rim[p];
                if (distance==0) continue;
                if (x+1<width) distance=Math.Min(distance,rim[p+1]+3);
                if (y+1<height)
                {
                    distance=Math.Min(distance,rim[p+stride]+3);
                    if (x>0) distance=Math.Min(distance,rim[p+stride-1]+4);
                    if (x+1<width) distance=Math.Min(distance,rim[p+stride+1]+4);
                }
                rim[p]=(byte)distance;
            }
            for (int y=0;y<height;y++)
            for (int x=0;x<width;x++)
            {
                int p=y*stride+x,distance=rim[p];
                byte alpha=(byte)(distance==0 || distance>15 ? 0 : distance<=3 ? 255 : distance<=6 ? 240 :
                    distance<=9 ? 171 : distance<=12 ? 102 : 46);
                hoverPixels[p]=new Color32(255,255,255,alpha);
            }
            hoverEdge.SetPixelData(hoverPixels,0);
            hoverEdge.Apply(false,false);
        }

        void CoverTriangle(Vector2 a,Vector2 b,Vector2 c,int stride)
        {
            if (a.y>b.y) (a,b)=(b,a);
            if (b.y>c.y) (b,c)=(c,b);
            if (a.y>b.y) (a,b)=(b,a);
            int first=Mathf.Max(hoverBounds.yMin,Mathf.CeilToInt(a.y-.5f));
            int end=Mathf.Min(hoverBounds.yMax,Mathf.CeilToInt(c.y-.5f));
            for (int y=first;y<end;y++)
            {
                float center=y+.5f;
                float x1=a.x+(c.x-a.x)*((center-a.y)/(c.y-a.y));
                var start=center<b.y ? a : b;
                var finish=center<b.y ? b : c;
                float x2=start.x+(finish.x-start.x)*((center-start.y)/(finish.y-start.y));
                int xMin=Mathf.Max(hoverBounds.xMin,Mathf.CeilToInt(Mathf.Min(x1,x2)-.5f));
                int xMax=Mathf.Min(hoverBounds.xMax,Mathf.CeilToInt(Mathf.Max(x1,x2)-.5f));
                if (xMin<xMax) Array.Fill(rim,(byte)255,(y-hoverBounds.y)*stride+xMin-hoverBounds.x,xMax-xMin);
            }
        }
    }
}
