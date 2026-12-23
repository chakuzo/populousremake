using System.Collections.Generic;
using UnityEngine;

namespace PopulousRemake
{
    public sealed partial class CharacterArt
    {
        // HFX0 holds the radar surround, command tabs and carved panel materials.
        private readonly Dictionary<int, Texture2D> panelTiles = new();
        private readonly Dictionary<int, Texture2D> mutedActivityMarks = new();
        internal Texture2D FollowerActivityMark(int id,bool active,bool hovered) =>
            active ? PanelTile(hovered ? id+1 : id) : mutedActivityMarks.TryGetValue(id,out var tile) ? tile : null;
        internal Texture2D PanelTile(int id) => panelTiles.TryGetValue(id, out var tile) ? tile : null;
        internal Texture2D EmptyWorshipper { get; private set; }
        internal Texture2D EmptyTimber { get; private set; }
        private OriginalSpriteBank.Tile followerStone;
        private OriginalSpriteBank.Tile[] followerFrame;
        private Color32[] followerPalette;
        private byte[] followerBlend;
        private readonly Dictionary<(int w,int h,int x,int y),Texture2D> inactiveFrames=new();
        private int inactiveFrameHeight;

        private void LoadFollowerBlend(OriginalSpriteBank source,byte[] table)
        {
            if (table.Length!=256*256) return;
            followerBlend=table;
            followerStone=source.GetTile(712);
            followerPalette=source.Palette;
            int[] order={0,4,1,6,8,7,2,5,3};
            followerFrame=System.Array.ConvertAll(order,i=>source.GetTile(1005+i));
        }

        internal void DrawInactiveFollowerFrame(Rect rect,float scale,int panelTop)
        {
            if (followerBlend==null || Event.current.type!=EventType.Repaint) return;
            if (inactiveFrameHeight!=Screen.height)
            {
                ClearInactiveFrames();
                inactiveFrameHeight=Screen.height;
            }
            int w=Mathf.RoundToInt(rect.width*scale),h=Mathf.RoundToInt(rect.height*scale);
            int ox=Mathf.RoundToInt(rect.x*scale)%followerStone.Width;
            int oy=(Mathf.RoundToInt(rect.y*scale)-panelTop)%followerStone.Height;
            if (w<=0 || h<=0 || oy<0) return;
            var key=(w,h,ox,oy);
            if (!inactiveFrames.TryGetValue(key,out var texture))
            {
                var pixels=new Color32[w*h];
                int fw=followerFrame[0].Width,fh=followerFrame[0].Height;
                for (int y=0;y<h;y++)
                for (int x=0;x<w;x++)
                {
                    int col=x<fw ? 0 : x>=w-fw ? 2 : 1,row=y<fh ? 0 : y>=h-fh ? 2 : 1;
                    var part=followerFrame[row*3+col];
                    int tx=col==0 ? x : col==2 ? x-w+fw : (2*(x-fw)+1)*fw/(2*(w-2*fw));
                    int ty=row==0 ? y : row==2 ? y-h+fh : (2*(y-fh)+1)*fh/(2*(h-2*fh));
                    int fg=part.Indices[ty*fw+tx];
                    int bg=followerStone.Indices[((oy+y)%followerStone.Height)*followerStone.Width+(ox+x)%followerStone.Width];
                    pixels[(h-y-1)*w+x]=followerPalette[fg<0 ? bg : followerBlend[(fg<<8)+bg]];
                }
                inactiveFrames.Add(key,texture=MakeTexture(pixels,w,h,"Unavailable follower command"));
            }
            GUI.DrawTexture(rect,texture);
        }

        private void ClearInactiveFrames()
        {
            foreach (var tile in inactiveFrames.Values) Object.Destroy(tile);
            inactiveFrames.Clear();
        }

        private Texture2D panelLetters, bookLetters, hintLetters, largeHintLetters, lifeLetters;
        private readonly RectInt[] lifeRects=new RectInt[95];

        internal bool DrawPersonLife(Rect area,string life,float pixel) =>
            DrawLetters(area,life,true,lifeLetters,lifeRects,pixel,0,true);
        private readonly RectInt[] hintRects=new RectInt[95], largeHintRects=new RectInt[95];
        private const int PrintableCharacters=95;
        private readonly RectInt[] bookRects = new RectInt[PrintableCharacters+10];
        private readonly RectInt[] letterRects = new RectInt[95];

        private static Texture2D LoadLetters(OriginalSpriteBank bank,RectInt[] rectangles)
        {
            const int width = 256, height = 256;
            var atlas = new Color32[width * height];
            int x = 0, y = 0, rowHeight = 0;
            for (int i = 0; i < rectangles.Length; i++)
            {
                // Font four also supplies the local follower counters in a sea-green shade.
                bool localDigit=i>=PrintableCharacters;
                var tile = bank.GetTile(localDigit ? '0'-' '+i-PrintableCharacters : i);
                if (x + tile.Width > width) { x = 0; y += rowHeight + 1; rowHeight = 0; }
                if (y + tile.Height > height) return null;
                rectangles[i] = new RectInt(x, y, tile.Width, tile.Height);
                var pixels = TilePixels(bank, tile);
                if (localDigit)
                    for (int row=0;row<tile.Height;row++)
                    for (int col=0;col<tile.Width;col++)
                        if (tile.Indices[row*tile.Width+col] is 130 or 155 or 158)
                            pixels[(tile.Height-1-row)*tile.Width+col]=bank.Palette[146];
                for (int j = 0; j < tile.Height; j++)
                    System.Array.Copy(pixels, j * tile.Width, atlas, (y + j) * width + x, tile.Width);
                x += tile.Width + 1;
                rowHeight = Mathf.Max(tile.Height, rowHeight);
            }
            return MakeTexture(atlas, width, height, "Enhanced Edition lettering");
        }

        internal bool DrawInscription(Rect area, string text, bool centered)
            => DrawLetters(area,text,centered,panelLetters,letterRects,1);

        internal bool DrawVerdictLine(Rect area,string text,float pixel)
            => DrawLetters(area,text,true,panelLetters,letterRects,pixel,0);

        internal int NarrativeWidth(string text)
        {
            int width=0;
            foreach (char c in text) width+=panelLetters && c is >= ' ' and <= '~' ? letterRects[c-' '].width : 8;
            return width;
        }

        internal bool DrawNarrativeLine(Rect area,string text,float pixel)
            => DrawLetters(area,text,false,panelLetters,letterRects,pixel,0);

        internal bool DrawStatusText(Rect area,string text,float pixel) => DrawLetters(area,text,false,panelLetters,letterRects,pixel,0,true);

        internal int HintWidth(string text,bool large=false)
        {
            var rectangles=large ? largeHintRects : hintRects;
            var letters=large ? largeHintLetters : hintLetters;
            int width=0;
            foreach (char c in text)
                width+=c is >= ' ' and <= '~' && letters ? rectangles[c-' '].width : 6;
            return width;
        }

        internal bool DrawHintLine(Rect area,string text,float pixel,bool large=false) =>
            DrawLetters(area,text,true,large ? largeHintLetters : hintLetters,large ? largeHintRects : hintRects,pixel,0);

        internal void DrawFollowerCount(Rect cell,int count,float scale,bool local)
        {
            if (!bookLetters || Event.current.type!=EventType.Repaint) return;
            string digits=count.ToString("00");
            int width=0;
            foreach (char digit in digits) width+=bookRects[digit-' '].width;
            float left=Mathf.Floor(cell.center.x*scale-width*.5f+.001f)/scale;
            float y=(Mathf.Round(cell.yMax*scale)-11)/scale;
            foreach(char digit in digits)
            {
                var src=bookRects[local ? PrintableCharacters+digit-'0' : digit-' '];
                var uv=new Rect((float)src.x/bookLetters.width,(float)src.y/bookLetters.height,
                    (float)src.width/bookLetters.width,(float)src.height/bookLetters.height);
                GUI.DrawTextureWithTexCoords(new Rect(left,y,src.width/scale,src.height/scale),bookLetters,uv);
                left+=src.width/scale;
            }
        }

        internal float BookWidth(string text)
        {
            if (!bookLetters) return text.Length*8f;
            float width=0;
            foreach (char c in text) width+=c is >= ' ' and <= '~' ? bookRects[c-' '].width+1 : 7;
            return width*BookScale;
        }
        private const float BookScale = 1.5f;
        internal bool DrawBookText(Rect area,string text)
            => DrawLetters(area,text,false,bookLetters,bookRects,BookScale);

        private static bool DrawLetters(Rect area,string text,bool centered,Texture2D panelLetters,RectInt[] letterRects,float maxScale,int spacing=1,bool alignTop=false)
        {
            if (panelLetters == null || string.IsNullOrEmpty(text)) return false;
            int width = 0;
            foreach (char c in text)
            {
                if (c < ' ' || c > '~') return false;
                width += letterRects[c - ' '].width + spacing;
            }
            if (Event.current.type != EventType.Repaint) return true;
            float size = Mathf.Min(maxScale, area.width / width, area.height / letterRects[0].height);
            float x = centered ? area.center.x - width * size * .5f : area.x;
            foreach (char c in text)
            {
                RectInt src = letterRects[c - ' '];
                var rect = new Rect(x, alignTop ? area.y : area.center.y - src.height * size / 2, src.width * size, src.height * size);
                GUI.DrawTextureWithTexCoords(rect, panelLetters, new Rect((float)src.x / panelLetters.width,
                    (float)src.y / panelLetters.height, (float)src.width / panelLetters.width, (float)src.height / panelLetters.height));
                x += (src.width + spacing) * size;
            }
            return true;
        }

        private void LoadPanelArt(OriginalSpriteBank bank)
        {
            Texture2D Empty(int id,string name)
            {
                var tile=bank.GetTile(id);
                var silhouette=TilePixels(bank,tile);
                for (int i=0;i<silhouette.Length;i++)
                    if (silhouette[i].a!=0) silhouette[i]=new Color32(48,53,9,146);
                return MakeTexture(silhouette,tile.Width,tile.Height,name);
            }
            EmptyWorshipper=Empty(75,"Unoccupied place");
            EmptyTimber=Empty(40,"Required timber");
            foreach (int id in new[] {25,26,27,28,29,30,31,32,34,36,39,40,46,47,48,49,50,51,52,60,61,62,75,76,77,78,79,80,171,172,176,177})
                panelTiles.Add(id,CreateTileTexture(bank,id,$"Thing status {id}"));
            foreach (int id in new[] { 54, 55, 105, 666, 667, 668, 669, 670, 671, 672, 673, 674, 675, 676, 677, 678, 679, 680, 681, 690, 691, 692, 693, 700, 701, 702, 703, 704, 705, 706, 707, 708, 709, 710, 711, 712, 535, 875, 876, 877, 878 })
            {
                var texture = CreateTileTexture(bank, id, $"Panel stone {id}");
                if (id is 700 or 706 or 712) texture.wrapMode = TextureWrapMode.Repeat;
                panelTiles.Add(id, texture);
            }
            foreach (int id in new[] {639,641,643,645,653,647})
            {
                panelTiles.Add(id,CreateTileTexture(bank,id,$"Follower activity {id}"));
                panelTiles.Add(id+1,CreateTileTexture(bank,id+1,$"Pointed follower activity {id}"));
                var tile=bank.GetTile(id);
                var mask=TilePixels(bank,tile);
                for (int i=0;i<mask.Length;i++)
                    if (mask[i].a!=0) mask[i]=new Color32(231,179,63,255);
                mutedActivityMarks.Add(id,MakeTexture(mask,tile.Width,tile.Height,$"Empty follower activity {id}"));
            }
            // Nine pieces per button face. Assemble once so Unity can draw a scaled
            // button while keeping the carved corners at their original pixel size.
            foreach (int first in new[] { 713,722,740,749,758,794,803,812,821,830,839,879,888,897,906,915,933,942,960,969,996,1005,1014 })
            {
                int[] order = { 0, 4, 1, 6, 8, 7, 2, 5, 3 };
                var tile = bank.GetTile(first);
                int w = tile.Width, h = tile.Height;
                var pixels = new Color32[9 * w * h];
                for (int i = 0; i < order.Length; i++)
                {
                    var source=bank.GetTile(first+order[i]);
                    var part=TilePixels(bank,source);
                    // The Shaman surround has half-depth edge strips. Anchor each to its outer border.
                    int left=i%3==2 ? w-source.Width : 0;
                    int bottom=i/3==0 ? h-source.Height : 0;
                    for (int y=0;y<h;y++)
                    for (int x=0;x<w;x++)
                    {
                        int sx=Mathf.Clamp(x-left,0,source.Width-1),sy=Mathf.Clamp(y-bottom,0,source.Height-1);
                        pixels[((2-i/3)*h+y)*w*3+i%3*w+x]=part[sy*source.Width+sx];
                    }
                }
                panelTiles.Add(first, MakeTexture(pixels, w * 3, h * 3, $"Panel button {first}"));
            }
        }

        // The original keeps frame corners at device resolution even when the panel
        // and its glyphs grow. On a short charge trough the lower corners overlap the upper pair.
        internal void DrawRuneFrame(Rect rect,int first,float scale)
        {
            var atlas=PanelTile(first);
            if (!atlas || Event.current.type!=EventType.Repaint) return;
            float w=Mathf.Min(atlas.width/(3f*scale),rect.width);
            float h=Mathf.Min(atlas.height/(3f*scale),rect.height);
            for (int row=0; row<3; row++)
            {
                float y=row==0 ? rect.y : row==1 ? rect.y+h : rect.yMax-h;
                float height=row==1 ? rect.height-2*h : h;
                if (height<=0) continue;
                for (int col=0; col<3; col++)
                {
                    float x=col==0 ? rect.x : col==1 ? rect.x+w : rect.xMax-w;
                    float width=col==1 ? rect.width-2*w : w;
                    if (width>0)
                        GUI.DrawTextureWithTexCoords(new Rect(x,y,width,height),atlas,
                            new Rect(col/3f,(2-row)/3f,1f/3,1f/3));
                }
            }
        }

        private void DisposePanelArt()
        {
            if (panelLetters != null) Object.Destroy(panelLetters);
            if (bookLetters != null) Object.Destroy(bookLetters);
            if (hintLetters) Object.Destroy(hintLetters);
            if (largeHintLetters) Object.Destroy(largeHintLetters);
            if (lifeLetters) Object.Destroy(lifeLetters);
            if (EmptyWorshipper) Object.Destroy(EmptyWorshipper);
            if (EmptyTimber) Object.Destroy(EmptyTimber);
            ClearInactiveFrames();
            foreach(var tile in mutedActivityMarks.Values) Object.Destroy(tile);
            mutedActivityMarks.Clear();
            foreach (var texture in panelTiles.Values) Object.Destroy(texture);
            panelTiles.Clear();
        }
    }
}
