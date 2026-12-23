using System;
using System.IO;
using UnityEngine;

namespace PopulousRemake
{
    internal sealed partial class TribalFigure
    {
        // F7 keeps the three earlier studies accessible for the local player.
        internal enum CasterLook { Standard, Blender, Tripo, Higgsfield, Coast }
        internal static readonly string[] Masks={"Azure","Rust","Sun","Jade","Tide","Iris","Ash","Ember"};

        internal const int StudyJointCount = 25;
        private const int FanLeft=20, FanTop=21, FanRight=22, LocksLeft=23, LocksRight=24;
        private const int FrontDrape = 16, BackDrape = 17, FrontHem = 18, BackHem = 19;
        private static CasterLook SelectedCaster;
        private CasterLook casterLook;
        private bool playerCaster;
        internal bool CasterChanged => playerCaster && casterLook != SelectedCaster;

        internal static void SelectCaster(string[] args)
        {
            SelectedCaster = IslandHud.Modern?CasterLook.Coast:CasterLook.Standard;
            int flag = Array.IndexOf(args, "--caster");
            if (flag >= 0 && flag + 1 < args.Length &&
                Enum.TryParse<CasterLook>(args[flag+1], true, out var choice) && Enum.IsDefined(typeof(CasterLook), choice))
                SelectedCaster = choice;
        }

        internal static string NextCaster()
        {
            SelectedCaster = (CasterLook)(((int)SelectedCaster + 1) % 5);
            return SelectedCaster switch
            {
                CasterLook.Coast => "Tribe colours",
                CasterLook.Blender => "Shaman model 1",
                CasterLook.Tripo => "Shaman model 2",
                CasterLook.Higgsfield => "Shaman model 3",
                _ => "Classic shaman"
            };
        }

        internal static TribalFigure Study(Transform parent, CasterLook look, int mask=0) =>
            BuildFigure(parent, UnitRole.Shaman, mask, look, true);

        internal void ApplyStudyPose(TrialMovement motion)
        {
            bakedFrame=-1;
            float amount=motion.Travelling;
            if(amount>0)
            {
                // Keep the mask showcase and the match on the same rig.
                offset=.5f;
                vigour=1;
                running=motion.Run;
                stepTime=motion.Step;
                Travel(-1,0);
                if(amount>=1)return;
                bones[0].localPosition=Vector3.Lerp(motion.Root,bones[0].localPosition,amount);
                for(int i=0;i<bones.Length;i++)
                    bones[i].localRotation=Quaternion.Slerp(motion.Pose[i],bones[i].localRotation,amount);
                return;
            }
            leftSupport=rightSupport=default;
            bones[0].localPosition=motion.Root;
            for(int i=0;i<bones.Length;i++)bones[i].localRotation=motion.Pose[i];
        }

        internal Vector3 StaffLight => bones[(int)Joint.RightEquipment].TransformPoint(Vector3.up * (casterLook==CasterLook.Standard?.391f:.424f));
        internal int TriangleCount => triangles.Length / 3;

        private void Drape(int index, string name, float height, float depth, int parent = 0)
        {
            var pivot = new GameObject(name).transform;
            pivot.SetParent(bones[parent], false);
            rests[index] = new Vector3(0, height, depth);
            pivot.localPosition = rests[index] - rests[parent];
            bones[index] = pivot;
        }

        private void FollowStep(float left, float right)
        {
            float front = Mathf.Clamp(Mathf.Min(left, right), -82, 0);
            float rear = Mathf.Clamp(Mathf.Max(left, right), 0, 54);
            bones[FrontDrape].localRotation = Quaternion.Euler(front, 0, 0);
            bones[BackDrape].localRotation = Quaternion.Euler(rear, 0, 0);
            bones[FrontHem].localRotation = Quaternion.Euler(-.34f * front, 0, 0);
            bones[BackHem].localRotation = Quaternion.Euler(-.29f * rear, 0, 0);
        }

        // Skins baked by bake_shamans.py and bake_people.py. This is a local build resource,
        // never an input from a network peer, a saved game or a character mod.
        private void LoadModel(FigureSkin target,string path,string label,bool caster)
        {
            var resource=Resources.Load<TextAsset>(path);
            if (!resource) throw new InvalidDataException("Missing skin: "+path);
            using var stream=new MemoryStream(resource.bytes,false);
            Resources.UnloadAsset(resource);
            using var reader=new BinaryReader(stream);
            if (reader.ReadUInt32()!=0x31444552) throw new InvalidDataException("Unknown skin version");
            int count=reader.ReadInt32(), indices=reader.ReadInt32(), imageBytes=reader.ReadInt32();
            if (count<=0 || count>65535 || indices<3 || indices%3!=0 || imageBytes<0 ||
                stream.Length!=16L + count*44L + indices*2L + imageBytes)
                throw new InvalidDataException("Invalid character geometry");
            var points=new Vector3[count];
            var normals=new Vector3[count];
            var uv=new Vector2[count];
            var paint=new Color32[count];
            var weights=new BoneWeight[count];
            var bind=new Matrix4x4[bones.Length];
            for (int i=0;i<bind.Length;i++) bind[i]=Matrix4x4.Translate(-rests[i]);
            Vector3 Point() => new Vector3(reader.ReadSingle(),reader.ReadSingle(),reader.ReadSingle());
            for (int v=0;v<count;v++)
            {
                points[v]=Point();
                normals[v]=Point();
                uv[v]=new Vector2(reader.ReadSingle(),reader.ReadSingle());
                paint[v]=new Color32(reader.ReadByte(),reader.ReadByte(),reader.ReadByte(),reader.ReadByte());
                var skinning=new BoneWeight
                {
                    boneIndex0=reader.ReadByte(),boneIndex1=reader.ReadByte(),boneIndex2=reader.ReadByte(),boneIndex3=reader.ReadByte(),
                    weight0=reader.ReadByte()/255f,weight1=reader.ReadByte()/255f,
                    weight2=reader.ReadByte()/255f,weight3=reader.ReadByte()/255f
                };
                if (skinning.boneIndex0>=bones.Length || skinning.boneIndex1>=bones.Length ||
                    skinning.boneIndex2>=bones.Length || skinning.boneIndex3>=bones.Length)
                    throw new InvalidDataException("Missing character joint");
                weights[v]=skinning;
                // The most influential bone supplies the broad pick bounds. The
                // final hit still uses triangles from the current deformed mesh.
                int j=skinning.boneIndex0;
                var local=points[v]-rests[j];
                if (!hasBounds[j]) { jointBounds[j]=new Bounds(local,Vector3.zero); hasBounds[j]=true; }
                else jointBounds[j].Encapsulate(local);
            }
            triangles=new int[indices];
            for (int i=0;i<indices;i++)
            {
                triangles[i]=reader.ReadUInt16();
                if (triangles[i]>=count) throw new InvalidDataException("Character index exceeds vertex count");
            }
            target.Mesh=new Mesh
            {
                name=label, vertices=points, normals=normals, uv=uv,
                colors32=paint, triangles=triangles, boneWeights=weights, bindposes=bind
            };
            if (!caster) ReadExpressions(target.Mesh,label);
            if(IslandHud.Modern)
                target.Portrait=MakePortrait(target.Mesh,points,normals,paint,uv,weights,triangles);
            target.Paint=new Material(Resources.Load<Shader>(caster?"ShamanSculpt":"TribalFigure")) {name=target.Mesh.name};
            if (imageBytes>0)
            {
                target.Albedo=new Texture2D(2,2,TextureFormat.RGBA32,true,false)
                    {name=target.Mesh.name+" paint",wrapMode=TextureWrapMode.Clamp,filterMode=FilterMode.Trilinear};
                if (!target.Albedo.LoadImage(reader.ReadBytes(imageBytes),true))
                    throw new InvalidDataException("Unreadable character paint");
                target.Paint.SetTexture("_BaseMap",target.Albedo);
            }
        }
    }
}
