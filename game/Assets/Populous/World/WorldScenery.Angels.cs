using System.Collections.Generic;
using UnityEngine;

namespace PopulousRemake
{
    internal sealed partial class WorldScenery
    {
        private readonly List<SkySpirit> spirits = new();
        private Material dragonPaint;
        private SkySpirit JoinSpirit(Transform parent)
        {
            if(!dragonPaint)
            {
                dragonPaint=new Material(Resources.Load<Shader>("SkySpirit")) { name="Fired scales" };
                sceneryResources.Add(dragonPaint);
            }
            return new SkySpirit(parent,dragonPaint,Art(1610,sceneryResources,m=>m.Spirit()));
        }

        internal SkySpirit Spirit(SummonedAngel actor)
        {
            foreach(var model in spirits)
                if(model.Actor==actor)return model;
            return null;
        }

        private readonly List<MeshFilter> angelViews = new List<MeshFilter>();
        private readonly List<SpriteRenderer> angelFlames = new List<SpriteRenderer>();
        private readonly Mesh[,] angelPoses = new Mesh[2,24];

        private Mesh AngelPose(bool attacking,int phase)
        {
            int track=attacking ? 1 : 0;
            if (angelPoses[track,phase]!=null) return angelPoses[track,phase];
            // MORPH0-0 records 4/5 give six key poses and two native turns per pair.
            // ANIOB0-0 uses the 100/107 meshes as the textured base for each sequence.
            int mesh=attacking ? 107 : 100;
            int from=mesh+1+phase/4, to=mesh+1+(phase/4+1)%6;
            var pose=ReadMesh(mesh,objectBank,faceBank,pointBank,poseFrom:from,poseTo:to,blend:phase%4*.25f);
            pose.name="Angel of Death "+from+"/"+to+" "+phase;
            angelPoses[track,phase]=pose;
            sceneryResources.Add(pose);
            return pose;
        }

        internal void SetAngels(IReadOnlyList<SummonedAngel> angels,Vector2 focus,WorldLandscape landscape,int turn,float fraction,CharacterArt art,Quaternion cameraRotation)
        {
            int flameCount=0;
            for (int i=0;i<angels.Count;i++)
            {
                if (i==angelViews.Count)
                {
                    var actor=new GameObject("Angel of Death");
                    actor.transform.SetParent(sceneryParent,false);
                    if(IslandHud.Modern) spirits.Add(JoinSpirit(actor.transform));
                    else actor.AddComponent<MeshRenderer>().sharedMaterial=hutMaterial;
                    angelViews.Add(actor.AddComponent<MeshFilter>());
                }
                var angel=angels[i];
                var view=angelViews[i];
                if (!view.gameObject.activeSelf) view.gameObject.SetActive(true);
                float part=angel.Alive || turn==angel.DiedAt?fraction:1;
                float x=WorldMap.Near(angel.PreviousX+GridRoutes.Delta(angel.PreviousX,angel.X,WorldMap.Width)*part,focus.x);
                float z=WorldMap.Near(angel.PreviousZ+GridRoutes.Delta(angel.PreviousZ,angel.Z,WorldMap.Width)*part,focus.y);
                float altitude=Mathf.Lerp(angel.PreviousAltitude,angel.Altitude,part);
                float age=turn-angel.Born+fraction;
                bool carrying=angel.CapturedAt>=0 || !angel.Alive;
                int phase=Mathf.FloorToInt(age*2)%24;
                if(IslandHud.Modern) spirits[i].Fly(angel,age,Banner((int)angel.Tribe));
                else view.sharedMesh=AngelPose(carrying,phase);
                float pitch=0;
                if (angel.Departing)
                {
                    // Let the last jet clear the mouth, then climb out
                    // along the direction of flight as the summon fades.
                    float t=turn-angel.DiedAt+fraction;
                    float climb=Mathf.Clamp01((t-3)/19);
                    float forward=.122f*t;
                    x+=angel.HeadingX*forward;
                    z+=angel.HeadingZ*forward;
                    pitch=-47*Mathf.SmoothStep(0,1,climb*1.6f);
                    altitude+=climb*climb*1040;
                }
                else if (!angel.Alive)
                {
                    float fall=Mathf.Clamp01((turn-angel.DiedAt+fraction)/16);
                    float floor=landscape.DisplayHeight(x,z)-landscape.DisplayAltitude(x,z,0);
                    altitude=Mathf.Lerp(altitude,(floor+.16f)/WorldMap.HeightScale,fall*fall);
                    pitch=54*fall-47*Mathf.SmoothStep(0,1,(turn-angel.DiedAt+fraction-13)/5);
                }
                float yaw=Mathf.LerpAngle(angel.PreviousFacing*(360f/2048),angel.Facing*(360f/2048),part);
                var rotation=Quaternion.Euler(pitch,yaw,0);
                // Apply the same displacement as the flight trail and any
                // captured person. Otherwise the creature floats above them
                // as the ground falls away beyond the camera's focus.
                float y=altitude*WorldMap.HeightScale;
                if(IslandHud.Modern)y+=landscape.DisplayAltitude(x,z,0);
                view.transform.SetPositionAndRotation(new Vector3(x,y,z),rotation);
                if (!IslandHud.Modern && angel.Fire?.Breath!=null && art!=null)
                {
                    for (int j=0;j<angel.Fire.FlameCount;j++)
                    {
                        var puff=angel.Fire.Breath[j];
                        int life=turn-puff.Born;
                        if (life<0 || life>=12) continue;
                        if (flameCount==angelFlames.Count)
                        {
                            var sprite=new GameObject("Angel breath").AddComponent<SpriteRenderer>();
                            sprite.transform.SetParent(sceneryParent,false);
                            angelFlames.Add(sprite);
                        }
                        var flame=angelFlames[flameCount++];
                        float elapsed=life+fraction;
                        float px=WorldMap.Near(puff.X+puff.StepX*elapsed/512f,focus.x);
                        float pz=WorldMap.Near(puff.Z+puff.StepZ*elapsed/512f,focus.y);
                        var point=new Vector3(px,(puff.Altitude+puff.StepY*elapsed)*WorldMap.HeightScale,pz);
                        flame.sprite=art.AngelBreath[life];
                        flame.enabled=true;
                        flame.transform.SetPositionAndRotation(point,cameraRotation);
                    }
                }
            }
            for (int i=flameCount;i<angelFlames.Count;i++) angelFlames[i].enabled=false;
            for (int i=angels.Count;i<angelViews.Count;i++)
                if (angelViews[i].gameObject.activeSelf) angelViews[i].gameObject.SetActive(false);
        }
    }
}
