using UnityEngine;
using static UnityEngine.Mathf;

namespace PopulousRemake
{
    internal sealed partial class IslandCraft
    {
        // Front is +Z. The two gates run on rails behind the jambs. Keep
        // their transforms independent of the permanent collision surface.
        internal Mesh Archive(int leaf=0)
        {
            workshop=true;
            var obsidian=C(0x29354e,221);
            var weathered=C(0x788b92,221);
            var limestone=C(0xdac5a0,221);
            var slate=C(0x435566,221);
            var brass=C(0xc68032);
            var edge=C(0xffdc76);
            var teal=C(0x18727a);
            var glow=C(0x68ffe0);

            void Block(float x,float y,float z,float u,float v,float w,Color32 k) =>
                Box(new Vector3(x,y,z),East*u,Up*v,North*w,k);
            void Seal(Vector3 o,float size,int sign)
            {
                var old=o+Up*size;
                for(int i=1;i<=9;i++)
                {
                    float a=sign*PI*i/9;
                    var ray=Up*Cos(a)+East*Sin(a);
                    var arc=o+ray*size;
                    Beam(old,arc,.052f,.051f,i%3==0?edge:brass,5,.08f,false);
                    if(i<9 && i%2==1)
                        Beam(arc,o+ray*size*1.46f,.047f,0,edge,5);
                    old=arc;
                }
            }
            if(leaf!=0)
            {
                Block(leaf*.265f,.79f,1.07f,.26f,.619f,.073f,obsidian);
                for(int i=0;i<4;i++)
                {
                    Block(leaf*.275f,.33f+i*.305f,1.147f,.249f,.138f,.017f,i%2==0?slate:weathered);
                    Block(leaf*.275f,.18f+i*.305f,1.164f,.247f,.012f,.017f,brass);
                }
                Block(leaf*.036f,.79f,1.18f,.02f,.612f,.018f,brass);
                var anchor=North*1.209f+Up*.78f+East*leaf*.022f;
                Seal(anchor,.285f,leaf);
                Tri(anchor+East*(leaf*.172f),anchor+Up*.236f,anchor-Up*.236f,glow);
                return Build(leaf<0?"Western sun gate":"Eastern sun gate");
            }

            Block(0,-.16f,0,1.31f,.24f,1.2f,obsidian);
            Block(0,.106f,0,1.265f,.047f,1.174f,limestone);
            Block(0,.197f,0,1.23f,.053f,1.136f,slate);
            Block(0,.86f,-.309f,1.04f,.697f,.77f,obsidian);
            Block(0,.815f,.458f,.525f,.636f,.01f,C(0x151324));
            for(int i=0;i<3;i++)
            {
                float y=.198f-i*.076f;
                float z=1.234f+.156f*i;
                Block(0,y-.083f,z,.635f,.083f,.093f,slate);
                Block(0,y,z,.643f,.023f,.093f,limestone);
                Block(0,y+.022f,z,.28f,.004f,.09f,teal);
            }

            foreach(int side in new[]{-1,1})
            {
                float x=side*.938f;
                for(int row=0;row<4;row++)
                {
                    for(int j=0;j<4;j++)
                        Block(side*.835f,.38f+row*.3f,.774f-j*.527f,.355f,.146f,.26f,
                            Tone(row==0?slate:weathered,Rand(.88f,1.08f)));
                    Block(side*.841f,.38f+row*.3f,1.025f,.348f,.146f,.077f,obsidian);
                }
                for(int j=-1;j<=1;j++)
                {
                    Vector3 foot=new(1.13f*side,.18f,.92f*j);
                    Beam(foot,foot+Up*1.31f,.198f,.154f,slate,8);
                    Beam(foot+Up*.2f,foot+Up*1.27f,.157f,.123f,teal,8);
                    foreach(float h in new[]{0,.195f,1.065f,1.192f})
                        Beam(foot+Up*h,foot+Up*(h+.071f),.212f,.211f,h==0?limestone:brass,8);
                }
                // Recess and jamb. The sliding blocks disappear fully inside the walls.
                Block(side*.864f,.81f,1.212f,.34f,.633f,.089f,slate);
                Block(side*.669f,.822f,1.301f,.133f,.675f,.10f,obsidian);
                Block(side*.669f,.816f,1.416f,.069f,.563f,.017f,brass);
                Block(side*.669f,.916f,1.44f,.023f,.39f,.014f,glow);
                for(int i=0;i<3;i++)Block(side*.672f,.254f+.528f*i,1.345f,.168f,.045f,.131f,limestone);
                var stem=new Vector3(x,.336f,1.408f);
                Beam(stem,stem+Up*.481f,.078f,.101f,brass,6);
                Beam(stem+Up*.403f,stem+Up*.568f,.071f,.184f,slate,8);
                Beam(stem+Up*.568f,stem+Up*.613f,.192f,.189f,edge,8);
                Lump(stem+Up*.65f,new Vector3(.13f,.14f,.13f),glow,7,.04f);
            }
            Block(0,1.489f,0,1.35f,.088f,1.343f,slate);
            Block(0,1.553f,.052f,1.322f,.027f,1.392f,brass);
            Block(0,1.629f,.056f,1.245f,.06f,1.332f,limestone);
            for(int i=0;i<4;i++)
            {
                float z=1.18f-i*.169f;
                Block(0,1.75f+i*.133f,0,z,.066f,z, i%2==1?slate:weathered);
                Block(0,1.784f+i*.133f,0,z+.004f,.019f,z+.004f,i==0?teal:brass);
            }
            for(int j=0;j<4;j++)
            {
                float angle=Tau*j*.25f;
                var u=Around(angle);var v=Around(angle+Tau*.25f);
                var b=(u+v)*.98f;
                Beam(b+Up*1.73f,b+Up*2.14f,.208f,.138f,slate,6);
                Beam(b+Up*2.06f,b+Up*2.15f,.159f,.16f,edge,6);
                Beam(b+Up*2.14f,b+Up*2.51f+(.09f*(u+v)),.139f,0,brass,6);
            }
            // The suspended turquoise crystal is animated by the shrine renderer.
            Beam(Up*2.18f,Up*2.349f,.702f,.469f,obsidian,12);
            Beam(Up*2.327f,Up*2.393f,.52f,.516f,edge,12);
            Beam(Up*2.388f,Up*2.448f,.451f,.392f,teal,12);
            for(int i=0;i<10;i++)
            {
                var p=Around(i*Tau/10);
                Beam(Up*2.36f+p*.417f,Up*2.68f+p*.532f,.095f,.015f,brass,5);
            }
            return Build("Tide archive");
        }

        internal Mesh VaultStar()
        {
            Beam(Up*(-.378f),Vector3.zero,.001f,.267f,C(0x218789),6,.19f);
            Beam(Vector3.zero,Up*.45f,.267f,.001f,C(0x69fbe1),6,.18f);
            Beam(-Up*.053f,Up*.031f,.28f,.28f,C(0xffd472),6);
            return Build("Sun crystal");
        }
    }
}
