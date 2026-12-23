using UnityEngine;
using UnityEngine.Rendering;

namespace PopulousRemake
{
    public sealed partial class IslandSession
    {
        private SunPortrait portrait;
        internal Texture FaceOf(SimUnit person)
        {
            if (!ModelledSkirmish || !person.IsAlive || followers==null) return null;
            var view=followers[SelectionCount>0 ? selectedIndex : 0];
            return view && view.OnIsland ? portrait?.For(view.Sculpture) : null;
        }

        private void PosePortrait(float turn)
        {
            if(!ModelledSkirmish || ArenaView || CameraOnly || hud.WorldView || hud.DialogOpen)return;
            int i=SelectionCount>0 ? selectedIndex : 0;
            var view=followers[i];
            if(!view || !view.OnIsland || !UnitAt(i).IsAlive || !view.Sculpture || !view.Sculpture.PortraitMesh)return;
            portrait??=new SunPortrait();
            portrait.Show(view.Sculpture,turn);
        }
    }

    internal sealed partial class TribalFigure
    {
        // Use just the shoulders, neck and head of each painted costume.
        // Leave the arms and equipment below the crop, even in a swing.
        // Read the split vertices only once, along with their expression keys.
        private static Mesh MakePortrait(Mesh body,Vector3[] full,Vector3[] normals,Color32[] paint,Vector2[] uv,
            BoneWeight[] bones,int[] indices)
        {
            var remap=new int[full.Length];
            int count=0;
            for(int i=0;i<full.Length;i++)
            {
                int joint=bones[i].boneIndex0;
                if(full[i].y>.57f && ((Joint)joint is Joint.Head or Joint.Chest or Joint.LeftArm or Joint.RightArm || joint>=FanLeft))
                    remap[i]=++count;
            }
            if(count==0)return null;
            T[] Gather<T>(T[] values)
            {
                var lifted=new T[count];
                for(int i=0;i<remap.Length;i++)if(remap[i]>0)lifted[remap[i]-1]=values[i];
                return lifted;
            }
            var head=new Vector2[count];
            var fan=body.blendShapeCount==0?new Vector3[count]:null;
            var locks=fan!=null?new Vector2[count]:null;
            void JointWeight(int v,int joint,float weight)
            {
                if(joint==(int)Joint.Head || joint>=FanLeft)head[v].x+=weight;
                if(joint>=FanLeft && joint<=FanRight)fan[v][joint-FanLeft]=weight;
                else if(joint==LocksLeft || joint==LocksRight)locks[v][joint-LocksLeft]=weight;
            }
            for(int i=0;i<remap.Length;i++)
            {
                int k=remap[i]-1;
                if(k<0)continue;
                var b=bones[i];
                JointWeight(k,b.boneIndex0,b.weight0);
                JointWeight(k,b.boneIndex1,b.weight1);
                JointWeight(k,b.boneIndex2,b.weight2);
                JointWeight(k,b.boneIndex3,b.weight3);
            }
            var tris=new System.Collections.Generic.List<int>(count*5);
            for(int f=0;f<indices.Length;f+=3)
            {
                int a=remap[indices[f]],b=remap[indices[f+1]],c=remap[indices[f+2]];
                if(a==0 || b==0 || c==0) continue;
                tris.Add(a-1);tris.Add(b-1);tris.Add(c-1);
            }
            var bust=new Mesh
            {
                name=body.name+" portrait",
                vertices=Gather(full),normals=Gather(normals),colors32=Gather(paint),uv=Gather(uv),uv2=head
            };
            bust.SetTriangles(tris,0);
            if(body.blendShapeCount>0)
            {
                var offsets=new Vector3[full.Length];
                for(int i=0;i<body.blendShapeCount;i++)
                {
                    body.GetBlendShapeFrameVertices(i,0,offsets,null,null);
                    bust.SetUVs(2+i,Gather(offsets));
                }
            }
            else
            {
                // The masked head uses two facial channels for the fan and locks.
                bust.SetUVs(2,fan);
                bust.SetUVs(3,locks);
            }
            bust.UploadMeshData(true);
            return bust;
        }

        private Matrix4x4[] headwear;
        internal Mesh PortraitMesh=>assets.Portrait;
        internal void PortraitPose(Material paint,float time)
        {
            var head=bones[(int)Joint.Head];
            var orientation=Quaternion.Inverse(transform.rotation)*head.rotation;
            var angles=orientation.eulerAngles;
            float Tilt(float degrees,float amount,float limit) =>
                Mathf.Clamp(Mathf.DeltaAngle(0,degrees)*amount,-limit,limit);
            float glance=4*Mathf.Sin(time*1.12f+offset*6)+1.7f*Mathf.Sin(time*.57f);
            float pitch=Tilt(angles.x,.43f,10),yaw=Tilt(angles.y,.45f,16),roll=Tilt(angles.z,.41f,9);
            bool still=shaman && priorPose==CharacterPose.Pray;
            if(still)glance=0;
            if(shaman && bones.Length==StudyJointCount)
            {
                headwear??=new Matrix4x4[5];
                for(int i=0;i<headwear.Length;i++)
                {
                    var part=bones[FanLeft+i];
                    var pivot=part.localPosition;
                    var rotation=part.localRotation;
                    headwear[i]=Matrix4x4.TRS(pivot-rotation*pivot,rotation,Vector3.one);
                }
                paint.SetMatrixArray("_Headdress",headwear);
            }
            paint.SetFloat("_Sway",still?0:1);
            var look=Quaternion.Euler(3.5f+pitch,-12+yaw+glance,roll);
            var chest=Quaternion.Euler(4+pitch*.16f,-17+yaw*.43f,roll*.27f);
            paint.SetMatrix("_View",Matrix4x4.Rotate(look));
            paint.SetMatrix("_Body",Matrix4x4.Rotate(chest));
            paint.SetVector("_Act",shaman?Vector4.zero:expression);
            paint.SetVector("_State",lightState);
            float energy=0;
            if(shaman && priorPose==CharacterPose.Cast)
                energy=Founding?.16f+.11f*Mathf.Sin(time*5):Gesture(time*12-gestureStart,0,4,6.5f,10);
            if(firewarrior && priorDraw==56)energy=Gesture(time*12-gestureStart,0,2,3,6);
            paint.SetFloat("_Surge",energy);
            paint.SetVector("_Gaze",new Vector4(Mathf.Max(eyes,0),Mathf.Max(-eyes,0),shaman?1:0,offset));
            paint.SetTexture("_Paint",assets.Albedo);
            paint.SetFloat("_Width",shaman?.36f:role==UnitRole.Warrior?.335f:.298f);
            paint.SetFloat("_Sample",assets.Albedo?1:0);
        }
    }

    // One isolated render target for the leader of the selected group. No
    // spectator camera, extra world layers or duplicate actors in the scene.
    internal sealed class SunPortrait
    {
        private readonly Material paint;
        private readonly RenderTexture surface;
        private readonly CommandBuffer pass;
        private TribalFigure actor;
        private float last=-1;

        internal SunPortrait()
        {
            paint=new Material(Resources.Load<Shader>("SunPortrait")){name="Command portrait"};
            surface=new RenderTexture(384,384,24,RenderTextureFormat.ARGB32)
            {
                name="Leader",filterMode=FilterMode.Trilinear,wrapMode=TextureWrapMode.Clamp,
                useMipMap=true,autoGenerateMips=false
            };
            pass=new CommandBuffer {name="Leader portrait"};
        }

        internal Texture For(TribalFigure subject) =>
            actor && actor==subject && surface.IsCreated() ? surface : null;

        internal void Show(TribalFigure subject,float turn)
        {
            if(subject==actor && surface.IsCreated() && turn>=last && turn-last<.18f)return;
            actor=subject;
            last=turn;
            if(!surface.IsCreated())surface.Create();
            subject.PortraitPose(paint,turn/IslandSimulation.TicksPerSecond);
            paint.SetFloat("_Clock",turn/IslandSimulation.TicksPerSecond);
            pass.Clear();
            pass.SetRenderTarget(surface);
            pass.ClearRenderTarget(true,true,Color.black);
            pass.DrawProcedural(Matrix4x4.identity,paint,0,MeshTopology.Triangles,3,1);
            pass.DrawMesh(subject.PortraitMesh,Matrix4x4.identity,paint,0,1);
            pass.GenerateMips(surface);
            Graphics.ExecuteCommandBuffer(pass);
        }

        internal void Dispose()
        {
            pass.Dispose();
            surface.Release();
            Object.Destroy(surface);
            Object.Destroy(paint);
        }
    }
}
