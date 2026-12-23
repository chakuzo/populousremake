using System;
using System.IO;
using UnityEngine;
using static UnityEngine.Mathf;

namespace PopulousRemake
{
    internal sealed partial class TribalFigure
    {
        private static readonly string[] Shapes={"Speak","Blink","Focus","Surprise","Look left","Look right"};

        // Each split vertex belongs to the same cached model as its Blender
        // shape keys. Decode only once for a shared mesh, never per person.
        private static void ReadExpressions(Mesh mesh,string role)
        {
            var asset=Resources.Load<TextAsset>("People/Expressions/"+role);
            if(!asset)throw new InvalidDataException("Missing expressions for "+role);
            using var stream=new MemoryStream(asset.bytes,false);
            Resources.UnloadAsset(asset);
            using var reader=new BinaryReader(stream);
            if(reader.ReadUInt32()!=0x31454346 || reader.ReadInt32()!=mesh.vertexCount || reader.ReadUInt16()!=Shapes.Length)
                throw new InvalidDataException("Facial rig does not match "+role);
            var delta=new Vector3[mesh.vertexCount];
            foreach(var key in Shapes)
            {
                if(reader.ReadString()!=key)throw new InvalidDataException("Unknown facial pose for "+role);
                int count=reader.ReadUInt16();
                for(int i=0;i<count;i++)
                {
                    int index=reader.ReadUInt16();
                    delta[index]=new Vector3(reader.ReadSingle(),reader.ReadSingle(),reader.ReadSingle());
                }
                mesh.AddBlendShapeFrame(key,100,delta,null,null);
                Array.Clear(delta,0,delta.Length);
            }
            if(stream.Position!=stream.Length)throw new InvalidDataException("Trailing expression data");
        }

        private float lastExpression=-1;
        private Vector4 expression;
        private float eyes;

        private void Emote(CharacterPose pose,int draw,float turn,float phase,float lift)
        {
            float dt=(turn-lastExpression)/IslandSimulation.TicksPerSecond;
            float t=turn/IslandSimulation.TicksPerSecond;
            float age=(turn-gestureStart)/IslandSimulation.TicksPerSecond;
            bool snap=first || lastExpression<0 || dt<0 || dt>.5f;
            lastExpression=turn;
            float cycle=Repeat(t+offset*9,8.1f+.55f*offset);
            float blink=Gesture(cycle,.3f,.36f,.405f,.51f)+Gesture(cycle,3.83f,3.90f,3.93f,4.04f);
            if(offset>.36f)blink+=Gesture(cycle,4.10f,4.17f,4.21f,4.305f);
            float speak=0,effort=0,raise=0,look=0;
            float syllable=.53f+.29f*Sin(27*t)+.21f*Sin(16*t+.87f);
            if(flyingPose || draw is 416 or 616)
            {
                speak=.68f+.24f*Sin(12*t);
                raise=1;
            }
            else if(draw is 304 or 680 or 320 or 360)
            {
                blink=1;
                speak=.31f;
            }
            else if(preacher && draw is 160 or 168 or 176 or 184)
            {
                speak=bookShown*syllable;
                raise=.16f+.6f*bookLift;
                look=.37f*Sin(t*2.75f);
            }
            else if(draw==144 || draw<0 && pose==CharacterPose.Pray)
            {
                // The eyes close as the forehead lowers, and open again
                // before the hands crest the next upward sweep.
                blink=Max(blink,1-Ease(.11f,.4f,lift));
                speak=Ease(.42f,.82f,lift)*(.22f+syllable*.34f);
                raise=.24f*lift;
            }
            else if(draw<0 && pose is CharacterPose.Pushed or CharacterPose.Flinch)
            {
                blink=Max(blink,1-Ease(.08f,.25f,age));
                raise=.73f;
                speak=1-.77f*Ease(.07f,.35f,age);
            }
            else if(draw<0 && pose is CharacterPose.Punch or CharacterPose.Push or CharacterPose.Kick)
            {
                effort=1;
                speak=Gesture(phase,.18f,.37f,.58f,.86f)*.93f;
            }
            else if(draw is 88 or 96 or 56 || guardPose)
            {
                effort=.81f;
                speak=guardPose?.14f:draw==56?.6f:Gesture(WorkCycle,.28f,.45f,.65f,.82f)*.68f;
            }
            else if(Outside==WildActivity.Eat && draw==16)
                speak=.3f+.27f*Sin(16*t);
            else if(draw<0 && pose==CharacterPose.Idle)
            {
                // Saccades lead changes of attention and settle between glances.
                look=Gesture(cycle,.65f,.75f,1.27f,1.4f)-.77f*Gesture(cycle,4.55f,4.67f,5.94f,6.1f);
                raise=.58f*Gesture(cycle,.69f,1f,1.16f,1.64f);
            }
            else if(running>.05f) { effort=running*.52f;speak=running*(.19f+.12f*Sin(t*11)); }

            // Smooth the change of expression, including a cancelled attack.
            var goal=new Vector4(speak,blink,effort,raise);
            float follow=snap?1:1-Exp(-dt*22);
            var previous=expression;
            expression=Vector4.LerpUnclamped(previous,goal,follow);
            expression.y=LerpUnclamped(previous.y,blink,snap?1:1-Exp(-dt*73));
            float glance=LerpUnclamped(eyes,look*(1-expression.y),follow);
            for(int i=0;i<4;i++)Apply(i,expression[i],previous[i]);
            Apply(4,glance,eyes);
            Apply(5,-glance,-eyes);
            eyes=glance;
            void Apply(int i,float v,float old)
            {
                int next=RoundToInt(100*Clamp01(v));
                if(snap || next!=RoundToInt(100*Clamp01(old)))skin.SetBlendShapeWeight(i,next);
            }
        }
    }
}
