using UnityEngine;

namespace PopulousRemake
{
    internal sealed partial class SunPaint
    {
        private readonly RenderTexture[] cloth=new RenderTexture[ShoreRules.Seats];
        private Material dye;

        private Material farewell;
        private RenderTexture crest;

        private Texture2D leaders;

        internal void Face(Rect target,SimUnit person,IslandSimulation sim)
        {
            if(!Painting || !Faces)return;
            Tribe viewer=sim.Viewer;
            Tribe banner=sim.BannerFor(person.Tribe==viewer?viewer:person.DisplayTribe);
            var role=person.DisplayRole(viewer);
            if(role==UnitRole.Shaman && sim.OnShores)
            {
                LeaderPortrait(target,banner,1);
                return;
            }
            GUI.DrawTextureWithTexCoords(target,PortraitSheet(banner),Cell((int)role,3,2));
        }

        private Texture LeaderSheet(Tribe banner,out Rect cell)
        {
            if(!leaders)leaders=Resources.Load<Texture2D>("CoastLeaders");
            if(leaders && (uint)banner<ShoreRules.Seats)
            {
                cell=Cell((int)banner,4,2,.012f);
                return leaders;
            }
            cell=Cell(0,3,2);
            return PortraitSheet(banner);
        }

        internal void LeaderPortrait(Rect target,Tribe banner,float alpha)
        {
            if(!Painting || !Faces || alpha<=0)return;
            Color old=GUI.color;
            GUI.color=new Color(1,1,1,alpha);
            var sheet=LeaderSheet(banner,out var cell);
            GUI.DrawTextureWithTexCoords(target,sheet,cell);
            GUI.color=old;
        }

        private Texture PortraitSheet(Tribe tribe)
        {
            int team=(int)tribe;
            if(team<1 || team>=cloth.Length)return Faces;
            if(!cloth[team] || !cloth[team].IsCreated())
            {
                if(!dye)dye=new Material(Resources.Load<Shader>("SunDye"));
                if(!cloth[team])cloth[team]=new RenderTexture(768,512,0,RenderTextureFormat.ARGB32,RenderTextureReadWrite.sRGB)
                {
                    name="Portraits - "+tribe,
                    filterMode=FilterMode.Trilinear,
                    wrapMode=TextureWrapMode.Clamp,
                    useMipMap=true,autoGenerateMips=true
                };
                Vector4 ink=(Tribe)team switch
                {
                    Tribe.Dakini=>new Vector4(1.28f,.19f,.074f,0),
                    Tribe.Chumara=>new Vector4(1.66f,1.113f,.031f,0),
                    Tribe.Violet=>new Vector4(.92f,.22f,1.45f,0),
                    Tribe.Ember=>new Vector4(1.57f,.50f,.04f,0),
                    Tribe.Teal=>new Vector4(.08f,1.36f,1.19f,0),
                    Tribe.Ivory=>new Vector4(1.46f,1.38f,1.23f,0),
                    _=>new Vector4(.064f,1.2f,.483f,0)
                };
                var last=RenderTexture.active;
                dye.SetVector("_Thread",ink);
                // IMGUI may already be in display space. The dye shader
                // returns linear light for this explicitly sRGB attachment.
                bool encode=GL.sRGBWrite;
                GL.sRGBWrite=true;
                Graphics.Blit(Faces,cloth[team],dye);
                RenderTexture.active=last;
                GL.sRGBWrite=encode;
            }
            return cloth[team];
        }

        internal void BrokenSeal(Rect where,Tribe owner,Color colour,float age,bool own)
        {
            if(!Painting || !Faces || age<=0 || age>=25)return;
            if(!farewell)farewell=new Material(Resources.Load<Shader>("SunRelease"));
            if(!crest)crest=new RenderTexture(448,448,0,RenderTextureFormat.ARGB32,RenderTextureReadWrite.sRGB)
            {
                name="Falling Shaman",
                filterMode=FilterMode.Bilinear,
                wrapMode=TextureWrapMode.Clamp
            };
            var sheet=LeaderSheet(owner,out var frame);
            farewell.SetVector("_Frame",new Vector4(frame.x,frame.y,frame.width,frame.height));
            var last=RenderTexture.active;
            bool encode=GL.sRGBWrite;
            farewell.SetVector("_Hue",new Vector4(colour.r,colour.g,colour.b,own?1:0));
            farewell.SetFloat("_Age",age);
            GL.sRGBWrite=true;
            Graphics.Blit(sheet,crest,farewell);
            RenderTexture.active=last;
            GL.sRGBWrite=encode;
            GUI.DrawTexture(where,crest);
        }

        private void ReleaseFaces()
        {
            foreach(var atlas in cloth)if(atlas){atlas.Release();Object.Destroy(atlas);}
            if(dye)Object.Destroy(dye);
            if(crest)Object.Destroy(crest);
            if(farewell)Object.Destroy(farewell);
        }
    }
}
