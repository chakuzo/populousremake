using System;
using System.IO;
using UnityEngine;

namespace PopulousRemake
{
    // Pose samples have no dependencies on the main game clock, installed data
    // or frame rate. All the visible figures read the same blended pose.
    internal sealed class TrialMovement
    {
        internal enum Clip { Idle, Walk, Run, Cast, Pray, Hurl, Tempest, Fault, Bless, Summon, Whorl, Founding }
        private const int Joints = TribalFigure.StudyJointCount;
        private const float ModelScale = 1.66f;
        internal const float WalkStride = .69f;
        internal const float RunStride = 1.28f;
        internal const float WalkPeriod = 26f / 30f;
        internal const float RunPeriod = 18f / 30f;
        internal const float WalkSpeed = ModelScale * WalkStride / WalkPeriod;
        internal const float RunSpeed = ModelScale * RunStride / RunPeriod;
        internal const float Scale = ModelScale;

        private sealed class Track
        {
            internal Vector3[] Positions;
            internal Quaternion[] Rotations;
            internal int Frames;
            internal float Duration;
        }

        private static Track[] shared;
        private readonly Track[] clips;
        internal readonly Quaternion[] Pose = new Quaternion[Joints];
        internal Vector3 Root { get; private set; }
        internal float Step { get; private set; }
        internal float Gait { get; private set; }
        internal float Travelling => Gait*(1-actionWeight);
        internal float Run { get; private set; }
        internal Clip Action { get; private set; }
        internal float Progress { get; private set; }
        private float breathing, actionWeight;

        internal TrialMovement()
        {
            clips=shared ??= ReadClips();
            Reset();
        }

        // Only the small per-character pose buffers are mutable. All tribes,
        // including the three review figures, share a single set of tracks.
        private static Track[] ReadClips()
        {
            var clips=new Track[Enum.GetValues(typeof(Clip)).Length];
            var resource=Resources.Load<TextAsset>("ShamanSculpt/Motion");
            if (!resource) throw new InvalidDataException("Missing study motion table");
            using var reader = new BinaryReader(new MemoryStream(resource.bytes,false));
            Resources.UnloadAsset(resource);
            if (reader.ReadUInt32()!=0x31544341 || reader.ReadInt32()!=Joints ||
                reader.ReadInt32()!=clips.Length) throw new InvalidDataException("Unexpected motion data");
            int fps=reader.ReadInt32();
            if (fps<1 || fps>120) throw new InvalidDataException("Unexpected motion sampling rate");
            for (int i=0; i<clips.Length; i++)
            {
                int n=reader.ReadInt32();
                if (n<1 || n>900) throw new InvalidDataException("Unexpected clip length");
                var clip=clips[i]=new Track
                {
                    Frames=n, Duration=(float)n/fps, Positions=new Vector3[n+1],
                    Rotations=new Quaternion[(n+1)*Joints]
                };
                for (int j=0;j<=n;j++)
                {
                    clip.Positions[j]=new Vector3(reader.ReadSingle(),reader.ReadSingle(),reader.ReadSingle());
                    for (int b=0;b<Joints;b++)
                    {
                        var q=new Quaternion(reader.ReadSingle(),reader.ReadSingle(),reader.ReadSingle(),reader.ReadSingle());
                        if (Mathf.Abs(Quaternion.Dot(q,q)-1)>.001f) throw new InvalidDataException("Invalid joint rotation");
                        clip.Rotations[j*Joints+b]=q;
                    }
                }
            }
            if (reader.BaseStream.Position!=reader.BaseStream.Length) throw new InvalidDataException("Trailing motion data");
            return clips;
        }

        internal void Reset()
        {
            Step=Gait=Run=Progress=breathing=actionWeight=0;
            Action=Clip.Idle;
            Sample(Clip.Idle,0,1);
        }

        internal void Start(Clip action)
        {
            if (action!=Clip.Cast && action!=Clip.Pray) return;
            if (Action==action) return;
            Action=action;
            Progress=actionWeight=0;
        }

        internal void Tick(float dt, float distance, float speed)
        {
            if (dt<=0) return;
            breathing=Mathf.Repeat(breathing+dt/clips[0].Duration,1);
            float run=Mathf.InverseLerp(WalkSpeed,RunSpeed,speed);
            Run=Mathf.MoveTowards(Run,run,dt*8);
            Gait=Mathf.MoveTowards(Gait,Mathf.Clamp01(speed/WalkSpeed),dt*10);
            Step=Mathf.Repeat(Step+distance/(ModelScale*TribalFigure.Stride(Run,0)),1);
            Sample(Clip.Idle,breathing,1);
            if (Action==Clip.Idle) return;
            var track=clips[(int)Action];
            Progress=Mathf.Clamp01(Progress+dt/track.Duration);
            actionWeight=Mathf.Min(1,actionWeight+dt*10);
            Sample(Action,Progress,actionWeight*Mathf.SmoothStep(0,1,Mathf.Min(1,(1-Progress)*12)));
            if (Progress>=1) Action=Clip.Idle;
        }

        internal void At(Clip clip,float cycle) => Sample(clip,Mathf.Clamp01(cycle),1);

        private void Sample(Clip id, float time, float mix)
        {
            var track=clips[(int)id];
            float position=time*track.Frames;
            int a=Mathf.Min((int)position,track.Frames-1);
            float t=position-a;
            Root=Vector3.Lerp(Root,Vector3.Lerp(track.Positions[a],track.Positions[a+1],t),mix);
            int start=a*Joints;
            for (int b=0;b<Joints;b++)
            {
                var joint=Quaternion.SlerpUnclamped(track.Rotations[start+b],track.Rotations[start+b+Joints],t);
                Pose[b]=mix>=1 ? joint : Quaternion.SlerpUnclamped(Pose[b],joint,mix);
            }
        }
    }
}
