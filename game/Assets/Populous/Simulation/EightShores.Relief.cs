using System;

namespace PopulousRemake
{
    internal sealed partial class EightShores
    {
        // The coast, easy passes and rivers are separate fields. Distort
        // the shore in two dimensions without ever cutting a promised path.
        // Coordinates are relative to the centre, in simulation cells.
        private readonly struct Point
        {
            internal readonly double X,Z;
            internal Point(double x,double z) { X=x;Z=z; }
            internal double Length=>Math.Sqrt(X*X+Z*Z);
            internal Point Left=>new Point(-Z,X);
            public static Point operator +(Point a,Point b)=>new Point(a.X+b.X,a.Z+b.Z);
            public static Point operator -(Point a,Point b)=>new Point(a.X-b.X,a.Z-b.Z);
            public static Point operator *(Point a,double b)=>new Point(a.X*b,a.Z*b);
        }

        private static double Mix(double from,double to,double t)=>from+(to-from)*t;
        private static double Distance(double x,double z)=>Math.Sqrt(x*x+z*z);

        private sealed class Relief
        {
            private readonly EightShores map;
            private readonly ShoreMap design;
            private readonly double radius,scale;
            private readonly int size,centre;
            private readonly Point[] homes;
            private readonly Point angel,volcano;
            private readonly float[] land,pass,inlets;
            private readonly double[] angles;
            private readonly double[,] split;

            internal Relief(EightShores map)
            {
                this.map=map;
                design=map.Design;
                radius=design.Radius;
                size=design.Size;
                centre=design.Centre;
                scale=radius/86;
                homes=new Point[design.Capacity];
                angles=new double[design.Capacity];
                for(int i=0;i<homes.Length;i++)
                {
                    var p=map.starts[i];
                    homes[i]=new Point(p.x,p.z);
                    angles[i]=Math.Atan2(p.z,p.x);
                }
                split=new double[homes.Length,homes.Length];
                for(int i=0;i<homes.Length;i++)for(int j=0;j<i;j++)
                    split[j,i]=split[i,j]=.5/(homes[i]-homes[j]).Length;
                var a=design.Shrine(Angel);
                var b=design.Shrine(Volcano);
                angel=new Point(a.x-centre,a.z-centre);
                volcano=new Point(b.x-centre,b.z-centre);
                land=new float[size*size];
                pass=new float[size*size];
                inlets=new float[size*size];
                Array.Fill(land,-1000f);
                Array.Fill(inlets,-1000f);
            }

            private double Roll(int i,int salt)=>map.Noise(i,1,1,salt);
            private static Point Direction(double angle)=>new Point(Math.Cos(angle),Math.Sin(angle));

            // A tapered stroke of signed distance. Only visit its local
            // bounding box, even on a 512-cell map.
            private void Stroke(float[] layer,Point a,Point b,double start,double end)
            {
                var d=b-a;
                double r=Math.Max(start,end)+(layer==pass?0:10+12*scale);
                int x0=Math.Max(0,(int)Math.Floor(centre+.5+Math.Min(a.X,b.X)-r));
                int z0=Math.Max(0,(int)Math.Floor(centre+.5+Math.Min(a.Z,b.Z)-r));
                int x1=Math.Min(size-1,(int)Math.Ceiling(centre+.5+Math.Max(a.X,b.X)+r));
                int z1=Math.Min(size-1,(int)Math.Ceiling(centre+.5+Math.Max(a.Z,b.Z)+r));
                double factor=1/Math.Max(.001,d.X*d.X+d.Z*d.Z);
                for(int z=z0;z<=z1;z++)
                {
                    double dz=z-centre-.5-a.Z;
                    int row=z*size;
                    for(int x=x0;x<=x1;x++)
                    {
                        double dx=x-centre-.5-a.X;
                        double t=Math.Max(0,Math.Min(1,(dx*d.X+dz*d.Z)*factor));
                        double edge=Mix(start,end,t)-Distance(dx-d.X*t,dz-d.Z*t);
                        if(edge>layer[row+x])layer[row+x]=(float)edge;
                    }
                }
            }

            private void Trail(Point a,Point b,double width=5.1)=>Stroke(pass,a,b,width,width);
            private void Bank(Point a,Point b,double width,double tip)=>Stroke(land,a,b,width,tip);
            private void Lake(Point a,Point b,double width,double tip)=>Stroke(inlets,a,b,width,tip);

            private void Reach(Point a,Point b,double start,double end,int salt,double meander=.17)
            {
                var normal=(b-a).Left*meander;
                var p=a+(b-a)*.33+normal*Roll(salt,871);
                var q=a+(b-a)*.69+normal*Roll(salt,731);
                double waist=(start+end)*(.39+Roll(salt,227)*.12);
                Bank(a,p,start,waist); Bank(p,q,waist,waist*1.21); Bank(q,b,waist*1.21,end);
                Trail(a,p);Trail(p,q);Trail(q,b);
            }

            private void Outcrops(Point focus,double width,int count,int salt)
            {
                for(int i=0;i<count;i++)
                {
                    int id=i+salt*71;
                    var unit=Direction(Roll(id,245)*Math.PI);
                    var spur=focus+unit*(width*(.69+.46*Roll(id,957)));
                    Bank(focus+unit*(width*.26),spur,width*(.45+.14*Roll(id,79)),width*(.3+.18*Roll(id,811)));
                }
            }

            private void District(int slot)
            {
                var home=homes[slot];
                var unit=Direction(angles[slot]);
                var across=unit.Left;
                double s=Roll(slot,155);
                double span=(.24+.027*Roll(slot,775))*(8.0/homes.Length);
                span=Math.Min(.38,span);
                double width=Math.Max(14.2,radius*span);
                // Camp on the edge of a headland. A winding spur, a side
                // bay and a longer inland shelf differ at every start.
                var back=home-unit*(width*.47)+across*(width*s*.31);
                var spur=home-unit*(width*(1.04+.25*Roll(slot,261)))-across*(width*s*.72);
                var bluff=back+across*(width*(s>0?-1.12:1.12));
                Bank(back,home,width,Math.Max(13,width*.47));
                Bank(back,bluff,width*.66,width*(.34+.19*Roll(slot,441)));
                Bank(back,spur,width*.68,width*.52);
                Outcrops(back,width*1.42,5,32+slot);
                if(width>20)Trail(home,spur,5.2);
            }

            private void Islands()
            {
                for(int i=0;i<homes.Length;i++)
                {
                    Point u=Direction(angles[i]);
                    var inner=homes[i]*(.59+.074*Roll(i,499));
                    var point=inner+u.Left*(radius*Roll(i,1223)*.13);
                    double width=radius*Math.Min(.39,1.95/homes.Length);
                    Reach(homes[i]*.91,point,width,width*(.50+.21*Roll(i,551)),211+i);
                    Outcrops(point,width*.72,4,i+211);
                    // Offshore rocks along the outer coast.
                    var rock=homes[i]+u*(.20*radius)+u.Left*(.19*radius*(i%2==0?-1:1));
                    Bank(rock,rock-u*(radius*.06),2.5+2.7*scale,2+scale);
                }
                if(design.Layout!=ShoreLayout.Archipelago)return;
                for(int i=0;i<homes.Length;i+=2)
                {
                    var a=homes[i];var b=homes[i+1];
                    var neck=(a+b)*(.53+.045*Roll(i,638));
                    var w=radius*(.23+.048*Roll(i,913));
                    Reach(a,neck,w*.88,w,i+24);
                    Reach(b,neck,w,w*1.22,i+27);
                    Outcrops(neck,w*1.68,6,i+926);
                    var outside=neck*(1+.31*radius/neck.Length);
                    Lake(outside,neck*1.1,w*.36,w*.22);
                }
            }

            private void Crown()
            {
                // Adjacent valleys meet below the summit. A seed decides
                // which approaches branch and where each one bends.
                var core=new Point(radius*.09*Roll(0,249),radius*.08*Roll(1,249));
                double width=radius*.255;
                Bank(core,default,width,Math.Max(14,width*.8));
                Outcrops(core,width*1.65,7,151);
                for(int i=0;i<homes.Length;)
                {
                    bool pair=i+1<homes.Length && (Roll(i,42)>-.14 || i==homes.Length-2);
                    var neck=(pair?(homes[i]+homes[i+1])*.5:homes[i])*(.46+.18*Roll(i,517));
                    var broad=radius*(.168+.048*Roll(i,355))+2;
                    Reach(neck,core,broad*.74,width*.72,i+777,.31);
                    Outcrops(neck,broad*1.36,3,233+i);
                    Reach(homes[i],neck,broad,broad*.67,i+615,.29);
                    if(pair)Reach(homes[i+1],neck,broad*1.22,broad*.75,i+823,.24);
                    i+=pair?2:1;
                }
                Lake(homes[1]*.15,homes[1]*.27,3+scale,1+2*scale);
            }

            private void Straits()
            {
                var core=new Point(-.032*radius,.045*radius);
                Bank(core,default,radius*.405,radius*.347);
                for(int i=0;i<homes.Length;i++)
                {
                    var p=homes[i];
                    double width=radius*(.213+Roll(i,15)*.043)+3;
                    // An advertised crossing has two approaching tongues
                    // of land and a line of sight to the opposite bank.
                    var ford=p*.48;
                    var bend=p*.69+p.Left*(Roll(i,461)*.135);
                    Reach(p,bend,width,width*.76,i+48);
                    Bank(bend,ford,width*.8,5+scale*2);
                    Bank(ford,p*.3,5+scale*2,8+scale*4);
                    Trail(bend,ford);Trail(p*.66,p*.29);Trail(p*.29,core);
                    Outcrops(bend,width,4,i+117);
                }
            }

            private void Ring()
            {
                var centrePoint=new Point(.036*radius,-.06*radius);
                Bank(centrePoint,default,.31*radius,.266*radius);
                Outcrops(centrePoint,.365*radius,8,11);
                int branch=(int)Math.Floor((Roll(1,117)+1)*.25*homes.Length);
                for(int i=0;i<homes.Length;i++)
                {
                    var a=homes[i];var b=homes[(i+1)%homes.Length];
                    var mid=(a+b)*.5;
                    mid=mid*(radius/mid.Length*(.92+.08*Roll(i,87)));
                    double w=(.18+.048*Roll(i,14))*radius+3;
                    Reach(a,mid,w,w*.72,i+131,.24);
                    Reach(mid,b,w*.72,w*1.18,i+745,.21);
                    if(i==branch || i==(branch+homes.Length/2)%homes.Length)
                        Reach(mid,centrePoint,w*.78,w*.66,i+273,.29);
                }
            }

            private void Continent()
            {
                bool rift=design.Layout==ShoreLayout.Rift;
                bool high=design.Layout==ShoreLayout.Highlands;
                var pivot=new Point(Roll(1,642)*radius*.09,Roll(2,642)*radius*.11);
                double w=radius*(high?.87:.81);
                Bank(default,pivot,w,w*.91);
                Outcrops(pivot,radius*1.03,9,23);
                for(int i=0;i<homes.Length;i++)
                {
                    var home=homes[i];
                    var inner=home*(.42+.12*Roll(i,248));
                    var end=rift?(home.X<0?angel:volcano):pivot;
                    var elbow=home*.76+home.Left*(Roll(i,919)*.12);
                    double width=radius*(.30+.064*Roll(i,723));
                    Bank(elbow,inner,width,width*1.21);
                    Bank(home,elbow,width*.75,width);
                    Trail(home,elbow);Trail(elbow,inner);Trail(inner,end);
                    var shore=home+homes[(i+1)%homes.Length];
                    var channel=shore*(radius/shore.Length);
                    var lake=channel*(.54+.19*Roll(i,121));
                    var fork=lake+channel.Left*(.16*Roll(i,17));
                    double inlet=radius*(.073+.041*Roll(i,739));
                    if(Roll(i,671)>.33) Lake(channel*1.22,lake,inlet*1.6,inlet*.46);
                    else if(!high || i%2==0)Lake(lake,fork,inlet,inlet*.68);
                }
            }

            internal void Carve()
            {
                for(int i=0;i<homes.Length;i++)District(i);
                switch(design.Layout)
                {
                    case ShoreLayout.Archipelago:
                    case ShoreLayout.Ocean:Islands();break;
                    case ShoreLayout.Crown:Crown();break;
                    case ShoreLayout.Ring:Ring();break;
                    case ShoreLayout.Straits:Straits();break;
                    default:Continent();break;
                }
                if(!design.SeaTotems && design.Layout!=ShoreLayout.Rift)
                    Trail(angel,volcano,6.5);
                if(design.Layout==ShoreLayout.Highlands)
                {
                    var mesa=new Point(0,design.Mesa.z-centre);
                    double extent=design.MesaRadius+9;
                    Bank(mesa,default,extent,extent);
                    Trail(mesa,default,extent);
                }
                for(int z=0;z<size;z++)
                for(int x=0;x<size;x++)
                    map.Heights[z*size+x]=Sample(x-centre-.5,z-centre-.5,z*size+x);
            }

            private double Read(float[] field,double x,double z)
            {
                x=Math.Min(size-1.001,Math.Max(0,x+centre+.5));
                z=Math.Min(size-1.001,Math.Max(0,z+centre+.5));
                int i=(int)x,j=(int)z,k=j*size+i;
                return Mix(Mix(field[k],field[k+1],x-i),
                    Mix(field[k+size],field[k+size+1],x-i),z-j);
            }

            // Voronoi boundaries between different islands are navigable
            // channels. Interpolate the divide near a pass instead of
            // cutting a strip through a camp or an approach to a landing.
            private double Divide(double x,double z,int near,double best)
            {
                double margin=double.MaxValue;
                for(int i=0;i<homes.Length;i++)
                {
                    if(design.Island(i)==design.Island(near))continue;
                    double dx=x-homes[i].X,dz=z-homes[i].Z;
                    margin=Math.Min(margin,(dx*dx+dz*dz-best)*split[near,i]);
                }
                return margin;
            }

            private ushort Sample(double x,double z,int index)
            {
                double r=Distance(x,z);
                if(r>centre-1.4 || design.DeepChannel(x+centre,z+centre))return 0;
                double best=double.MaxValue;
                int near=0;
                for(int i=0;i<homes.Length;i++)
                {
                    double ax=x-homes[i].X,az=z-homes[i].Z;
                    double d=ax*ax+az*az;
                    if(d<best){best=d;near=i;}
                }
                double home=Math.Sqrt(best);
                double dx=x-homes[near].X,dz=z-homes[near].Z;
                for(int i=0;i<map.starts[near].rotation;i++)(dx,dz)=(dz,-dx);

                // No mirrored coordinates or recycled peak stamps. Long,
                // medium and short waves each have independent seeds.
                int length=8+size/17;
                double broad=map.Noise(x,z,length,1961);
                double fold=map.Noise(x,z,6+size/29,333);
                double detail=map.Noise(x,z,5,779),grit=map.Noise(x,z,2,338);
                double u=x+fold*(3+3.7*scale)+detail*1.9;
                double v=z+broad*(3+5.7*scale)+map.Noise(x,z,7,814)*3.4;
                double edge=(2.1+scale*1.1)*detail+grit*1.03;
                double wave=map.Noise(u,v,5+size/41,72319);
                double wet=Read(inlets,u,v);
                double coast=Math.Min(Read(land,u,v)+edge,-wet+.47*edge);
                // Leave a clear through-route and a low shoulder beside it.
                double route=pass[index];
                if(route>0)coast=Math.Max(coast,route+.6+detail*.65);
                // Erode an irregular shoulder on each side of the path.
                // The guaranteed walkable strip never shifts into a cliff.
                double valley=Read(pass,x+3.4*wave+1.4*detail,z+3.7*fold-1.25*grit);
                double erosion=Math.Max(route, valley*(.91+.22*detail+.135*fold));
                coast=Math.Min(coast,centre-4-r+Math.Min(3,edge));
                double well=Math.Min(Distance(x-angel.X,z-angel.Z),Distance(x-volcano.X,z-volcano.Z));
                double ford=0;
                bool sea=design.SeaTotems;
                if(sea || design.Layout==ShoreLayout.Straits)
                {
                    double divide=Divide(x,z,near,best);
                    if(sea)
                    {
                        double strait=Math.Max(2.8,radius*(.081+.056*wave+.041*fold)+detail*2.4+grit*1.23);
                        coast=Math.Min(coast,divide-strait);
                        // Keep deep water around the two independent islands.
                        // With totems disabled this entire basin is open sea.
                        double inner=Math.Max(24.25,radius*(.442+.073*wave+.031*fold)+edge);
                        coast=Math.Min(coast,r-inner);
                        if(design.Totems)
                        {
                            double islet=3.95+radius*.067;
                            double rock=islet-well+(detail+.88*fold+.75*wave)*(.65+scale*1.19)+grit*.86;
                            rock=Math.Min(rock,Math.Min(Math.Abs(x)-2.34,radius*.327-r));
                            coast=Math.Max(coast,rock);
                        }
                    }
                    else
                    {
                        var p=homes[near];
                        double cross=Math.Abs(x*p.Z-z*p.X)/radius;
                        double bank=Ease((cross-3)/6);
                        double along=r-.48*radius;
                        double side=along+bank*(fold*radius*.058+detail*1.48);
                        double water=Math.Abs(side)-2.55-bank*(1.25+scale*(1.33+.7*detail));
                        coast=Math.Min(coast,water);
                        if(side>0)
                        {
                            double channel=Math.Max(2.5,radius*(.049+.041*wave+.036*fold)+detail*1.72+grit);
                            coast=Math.Min(coast,divide-channel);
                        }
                        ford=Ease((11-cross)/6)*Ease((14-Math.Abs(along))/6);
                    }
                }
                else if(design.Layout==ShoreLayout.Rift)
                {
                    double turn=map.Noise(1,z,8+size/19,733);
                    double channel=3.1+scale*2.35+(fold+.7)*scale*1.3;
                    double bend=turn*Math.Min(7,radius*.066)+detail*.85;
                    double bank=Math.Abs(x-bend)-channel;
                    coast=Math.Min(coast,bank);
                }

                if(home<15.5)coast=Math.Max(coast,14.2-home);
                if(design.Totems && well<7.4)coast=Math.Max(coast,6.1-well);
                if(coast<-.42 && home>16)return 0;

                // Curved spines of hard rock with high shoulders and sharp
                // scarps, then valleys eroded through the lower ridges.
                double fault=map.Noise(u,v,9+size/41,7319);
                double stone=map.Noise(u,v,4,629);
                double line=Math.Abs(fault+.31*fold+.11*stone);
                double alpine=design.Layout==ShoreLayout.Highlands ? .34 : 0;
                double band=Ease((.38+broad*.99+fold*.42+alpine)*1.38);
                double ridge=Ease(1-line/(.4+alpine*.34));
                double escarpment=Ease((fault-.19+stone*.14)*5);
                double rise=band*(ridge*(545+170*alpine)+escarpment*328+183);
                double low=212+57*broad+58*fold+23*detail+11*grit;
                double height=low+rise+band*(stone*58+grit*20);
                height=Mix(height,low+28*stone,Ease(erosion*(1+.25*detail+.19*wave)/4.28));
                if(ford>0)height=Mix(height,215,ford);
                // Protect the building square and a gradual beach for the
                // boat yard. The cove can turn beyond the launch channel.
                double town=Ease((15-home)/4.7);
                height=Mix(height,HomeAltitude+6*detail,town);
                if(home<4)height=HomeAltitude;
                if(design.Totems && well<7.4)
                    height=Mix(height,256,Ease((7.4-well)/3.5));
                height*=Ease((coast+.42)/4.45);
                if(dz<-7)
                {
                    double mouth=Math.Max(0,-dz-12);
                    // Preserve a level slipway in the centre. The coves
                    // open to one side, with a rounded lip and sloping banks.
                    double drift=Ease(mouth/16);
                    double bend=fold*Math.Min(3.3,mouth*.35)+drift*(2*wave+1.4*detail);
                    double side=Math.Abs(dx+bend);
                    double shoulder=Math.Max(0,side-2.8);
                    double lip=12.65+Math.Min(4,.213*shoulder*shoulder)*(.99+.32*fold);
                    double spread=(.39+.19*wave+.078*fold)*mouth;
                    double halfWidth=6.68+spread+drift*(1.65*detail+.72*grit);
                    double harbour=Ease((halfWidth-side)/(2.53+.155*mouth))*Ease((-dz-7)/2.3);
                    height=Mix(height,HomeAltitude*Ease((lip+dz)/4.7),harbour);
                }
                if(design.Layout==ShoreLayout.Highlands)
                {
                    // A broken step shields a productive summit. The gap
                    // between ledges is climbable after a single bridge.
                    double q=Distance(x,z+centre-design.Mesa.z)-design.MesaRadius;
                    if(q<8)
                    {
                        double edgeHeight=Ease((.68-q+detail*.5+stone*.28)/1.34);
                        double bench=232+edgeHeight*(648+21*fold+12*detail);
                        height=Mix(height,bench,Ease((8-q)/3.2));
                    }
                }
                return height<6?(ushort)0:(ushort)Math.Min(1024,Math.Round(height));
            }
        }
    }
}
