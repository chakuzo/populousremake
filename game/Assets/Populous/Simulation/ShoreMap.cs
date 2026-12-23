using System;

namespace PopulousRemake
{
    internal enum ShoreLayout : byte { Crown, Heartland, Straits, Ocean, Rift, Ring, Archipelago, Highlands }
    internal enum ShoreScale : byte { Compact, Standard, Vast, Grand, Epic }

    // One immutable description drives terrain, camp coordinates, AI,
    // lobby chart, packets and saves. No process-wide simulation dimensions.
    internal readonly struct ShoreMap : IEquatable<ShoreMap>
    {
        internal readonly ShoreLayout Layout;
        internal readonly ShoreScale Scale;
        private readonly byte closed;
        private readonly bool withoutTotems;
        internal bool Totems=>!withoutTotems;
        internal const int LayoutCount=(int)ShoreLayout.Highlands+1,ScaleCount=(int)ShoreScale.Epic+1;
        internal int Capacity=>8-closed;
        internal int Size=>Scale switch { ShoreScale.Grand=>384, ShoreScale.Epic=>512, _=>128+64*(int)Scale };
        internal int Centre=>Size/2;
        internal int Radius=>(Size*11-64)/32;
        internal bool SeaTotems=>Layout is ShoreLayout.Ocean or ShoreLayout.Archipelago;
        internal bool BoatTotems=>Totems && Layout==ShoreLayout.Archipelago;
        internal int Island(int slot)=>Layout==ShoreLayout.Archipelago ? slot/2 : slot;
        internal int MesaRadius=>3+Radius/22;
        internal (int x,int z) Mesa=>(Centre,Centre-Radius*45/100);
        internal int Code=>(int)Layout+((int)Scale<<4)+(closed<<8)+(Totems?0:1<<12);
        internal static ShoreMap Classic=>default;
        internal static ShoreMap Default=>new ShoreMap(ShoreLayout.Archipelago,ShoreScale.Grand,8);
        internal ShoreMap(ShoreLayout layout,ShoreScale scale,int capacity,bool totems=true)
        {
            if ((int)layout>=LayoutCount || (int)scale>=ScaleCount || capacity is not (4 or 6 or 8))
                throw new ArgumentException("Unknown map layout, size or starting camp count.");
            Layout=layout;
            Scale=scale;
            closed=(byte)(8-capacity);
            withoutTotems=!totems;
        }
        public bool Equals(ShoreMap other)=>Code==other.Code;
        public override bool Equals(object other)=>other is ShoreMap map && Equals(map);
        public override int GetHashCode()=>Code;
        internal string Name=>Title(Layout);
        internal static string Title(ShoreLayout layout)=>layout switch
        {
            ShoreLayout.Heartland=>"Mainland", ShoreLayout.Straits=>"Narrow straits",
            ShoreLayout.Ocean=>"Open ocean", ShoreLayout.Rift=>"Two coasts",
            ShoreLayout.Ring=>"Crater", ShoreLayout.Archipelago=>"Shared islands",
            ShoreLayout.Highlands=>"Highlands", _=>"Ridges"
        };
        internal string Hint=>Layout switch
        {
            ShoreLayout.Heartland=>"A wide continent with lakes and hills.",
            ShoreLayout.Straits=>"One Land Bridge reaches the centre.",
            ShoreLayout.Ocean=>Totems?"Separate islands. Sail to the two offshore totems.":"Every camp has an island. Prepare a fleet.",
            ShoreLayout.Rift=>"Two continents face across a rift.",
            ShoreLayout.Ring=>"A ring road with two routes to the caldera.",
            ShoreLayout.Archipelago=>Totems?"Two camps per island. Only boats can land at totems.":"Two camps per island, with open ocean between islands.",
            ShoreLayout.Highlands=>"Follow the valleys or raise a bridge onto the mesa.",
            _=>"Winding ridges lead inland to the high ground."
        };
        internal string SizeName=>Scale+"  "+Size;
        internal ShoreMap With(ShoreLayout? layout=null,ShoreScale? scale=null,int? capacity=null,bool? totems=null)=>
            new ShoreMap(layout??Layout,scale??Scale,capacity??Capacity,totems??Totems);

        // The two objectives flank the centre. Their separation grows with
        // the playing field, while each start stays close to the same radius.
        internal (int x,int z) Shrine(int model)
        {
            int sign=model==EightShores.Angel ? -1 : 1;
            int reach=Math.Max(Layout==ShoreLayout.Rift?10:9,(Radius*18+50)/100);
            int tilt=Layout switch
            {
                ShoreLayout.Ocean or ShoreLayout.Heartland=>-7, ShoreLayout.Rift=>-4,
                ShoreLayout.Straits=>3, ShoreLayout.Ring=>-6, _=>7
            };
            return (Centre+sign*reach,Centre+sign*tilt*Radius/100);
        }

        // Shared islands have a ring of deep water around each altar.
        // The same radii control generation, terrain edits and crew orders.
        internal double ReefRadius=>Math.Max(6.6,Radius*.111);
        private double ReefDistance(double x,double z)
        {
            var a=Shrine(EightShores.Angel);
            var v=Shrine(EightShores.Volcano);
            return Math.Min((x-a.x)*(x-a.x)+(z-a.z)*(z-a.z),(x-v.x)*(x-v.x)+(z-v.z)*(z-v.z));
        }
        internal bool Offshore(double x,double z)=>BoatTotems &&
            ReefDistance(x,z)<(ReefRadius+3.8)*(ReefRadius+3.8);

        internal bool DeepChannel(double x,double z)
        {
            if(!BoatTotems)return false;
            double d=ReefDistance(x,z);
            return d>=ReefRadius*ReefRadius && d<(ReefRadius+3.8)*(ReefRadius+3.8);
        }

        // The road and garden coordinates are relative to a cardinal
        // frontage. Point the Boat Hut towards the nearest outer beach.
        internal (int x,int z) Offset(int slot)
        {
            if ((uint)slot>=Capacity) throw new ArgumentOutOfRangeException(nameof(slot));
            // Shift the approaches tangentially. In the smallest camps
            // there is no room to shift a capital without losing its port.
            double sway=Scale==ShoreScale.Compact?0:Math.Sin(slot*4.14+(int)Layout*1.96+.61)*.118;
            double angle=(slot-.5+sway)*Math.PI*2/Capacity;
            return ((int)Math.Round(Radius*Math.Sin(angle)),-(int)Math.Round(Radius*Math.Cos(angle)));
        }
        internal int Rotation(int slot)
        {
            var (x,z)=Offset(slot);
            return Math.Abs(x)>Math.Abs(z) ? (x>0 ? 1 : 3) : z>0 ? 2 : 0;
        }
        internal int Seaward(int slot)=>(2-Rotation(slot))&3;
        internal (int across,int inland) Local(int slot,int offsetX,int offsetZ)
        {
            for(int i=0;i<Rotation(slot);i++)(offsetX,offsetZ)=(offsetZ,-offsetX);
            var home=Offset(slot);
            for(int i=0;i<Rotation(slot);i++)home=(home.z,-home.x);
            return (home.x>0 ? -offsetX : offsetX,offsetZ);
        }
        internal (int x,int z) Camp(int slot,int across=0,int inland=0)
        {
            var (x,z)=Offset(slot);
            int rotation=Rotation(slot);
            int a=rotation switch { 1=>z, 2=>-x, 3=>-z, _=>x };
            if (a>0) across=-across;
            for(int i=0;i<rotation;i++)(across,inland)=(-inland,across);
            return (Centre+x+across,Centre+z+inland);
        }

        internal (float x,float z) CirclePlace(int slot,int index)
        {
            var camp=Camp(slot);
            float a=.735f,b=1.774f;
            if((index&1)!=0)(a,b)=(b,a);
            for(int i=0;i<(index>>1);i++)(a,b)=(b,-a);
            return (camp.x+a,camp.z+b);
        }

        internal (int x,int z) Brave(int slot,int index)
        {
            var point=CirclePlace(slot,index);
            return ((int)Math.Round(point.x),(int)Math.Round(point.z));
        }
    }
}
