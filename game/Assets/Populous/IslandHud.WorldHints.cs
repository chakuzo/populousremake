using System.Collections.Generic;
using UnityEngine;

namespace PopulousRemake
{
    internal sealed partial class IslandHud
    {
        private int worldControlHint=-1, lastWorldHint=-1, hintWidth;
        private Tribe lastHintTribe, flagHintTribe;
        private int lastHintFollowers=-1, lastHintCapacity=-1, lastHintScreenHeight;
        private bool lastHintLarge;
        private float worldHintSince;
        private readonly List<string> hintLines=new();

        private int BuildingHint(DwellingSite site)
        {
            if (site==null) return -1;
            int model=site.Model;
            if (site.IsGuardPost) return site.Tribe==game.Sim.Viewer ? 848 : -1;
            if (!site.Construction.Complete && site.Tribe==game.Sim.Viewer)
                return model switch { 1 or 2 or 3=>842,4=>843,7=>844,8=>845,5=>846,6=>847,13 or 14=>849,15 or 16=>850,_=>-1 };
            int local=model switch { 1=>908,2=>909,3=>910,4=>911,7=>912,5=>913,6=>914,
                8=>915,13 or 14=>916,15 or 16=>917,_=>-1 };
            return local<0 || site.Tribe==game.Sim.Viewer ? local : 932+2*(local-908);
        }

        private void DrawWorldHint()
        {
            var site=game.PointedBuildingInfo;
            int id=worldControlHint>=0 ? worldControlHint : game.PointedStoneHead.HasValue ? 898 : BuildingHint(site);
            var tribe=id==952 ? flagHintTribe : site?.Tribe ?? game.Sim.Viewer;
            if(id<0 && game.PointedReincarnationSite is Tribe home)
            {
                tribe=home;
                id=home==game.Sim.Viewer ? 901 : 918;
            }
            bool runeHint=id is >=814 and <=833 or >=868 and <=887;
            bool sidebarHelp=runeHint || id is >=753 and <=812 or 952 or 965 or 966 or 968;
            bool circle=id is 901 or 918;
            bool worldPortrait=id is 858 or 859;
            bool personHelp=id is 852 or 853;
            bool large=(sidebarHelp || circle || worldPortrait || personHelp) && Screen.width>=1024;
            int Measure(string text) => game.Art.HintWidth(text,large);
            int followers=id==761 ? game.FollowerCount(null,FollowerGroup.All,nearbyFollowers) : -1;
            int capacity=id==761 ? game.Sim.HousingCapacity(game.Sim.Viewer)-1 : -1;
            bool changed=lastWorldHint!=id || lastHintTribe!=tribe;
            if (changed || lastHintFollowers!=followers || lastHintCapacity!=capacity ||
                lastHintScreenHeight!=Screen.height || lastHintLarge!=large)
            {
                lastWorldHint=id;
                lastHintTribe=tribe;
                lastHintFollowers=followers;
                lastHintCapacity=capacity;
                lastHintScreenHeight=Screen.height;
                lastHintLarge=large;
                if (changed) worldHintSince=Time.unscaledTime;
                hintLines.Clear();
                hintWidth=0;
                if (id>=0)
                {
                    string text=LoadEnglishBook()?.Hint(id);
                    if (!string.IsNullOrEmpty(text))
                    {
                        if (id==761) text=text.Replace("%d of %d",followers+" of "+capacity);
                        if (id==952) text=text.Replace("%s",tribe==game.Sim.Viewer ? "Player" : tribe.ToString());
                        if (!sidebarHelp)
                            text=text.Replace("%s",tribe.ToString()).Replace("{}to","|}to").Replace("|}query.","{}query.");
                        // Width of the native help field changes with the current object hint.
                        int limit=id switch {
                            >=768 and <=776 or >=814 and <=833 or >=868 and <=887=>Screen.height/3+12,
                            753=>large ? 216 : 130,754=>large ? 178 : 195,755=>large ? 280 : 195,756=>large ? 270 : 157,
                            758 or 759 or 968=>large ? 335 : 195,761=>large ? 370 : 220,>=762 and <=766=>large ? 210 : 130,
                            >=777 and <=812=>large ? 370 : 222,952=>large ? 246 : 141,
                            965=>large ? 410 : 236,966=>large ? 445 : 340,
                            852=>large ? 285 : 100,853=>large ? 284 : 163,
                            901=>large ? 280 : 160,918=>large ? 380 : 194,
                            908 or 909 or 910=>160,911 or 898=>181,913=>140,
                            912 or 914=>118,915=>188,916 or 917=>184,957 or 958 or 959=>128,_=>194 };
                        string line="";
                        if (worldPortrait)
                        {
                            int shift=text.IndexOf(" Shift+",System.StringComparison.Ordinal);
                            if (shift>=0) limit=Mathf.Max(Measure(text.Substring(0,shift)),Measure(text.Substring(shift+1)));
                        }
                        int alternate=text.IndexOf(" |}",System.StringComparison.Ordinal);
                        if ((runeHint || id is >=768 and <=776) && Measure(text)>limit && alternate>=0)
                            limit=Mathf.Max(Measure(text.Substring(0,alternate)),Measure(text.Substring(alternate+1)));
                        foreach (var word in text.Split(' '))
                        {
                            string next=line.Length==0 ? word : line+" "+word;
                            if (line.Length>0 && Measure(next)>limit)
                            {
                                hintLines.Add(line);
                                hintWidth=Mathf.Max(hintWidth,Measure(line));
                                next=word;
                            }
                            line=next;
                        }
                        hintLines.Add(line);
                        hintWidth=Mathf.Max(hintWidth,Measure(line));
                    }
                }
            }
            if (hintLines.Count==0 || Time.unscaledTime-worldHintSince<.35f || Event.current.type!=EventType.Repaint) return;
            float p=1/Scale;
            Vector2 pointer;
            if (worldControlHint>=0) pointer=Event.current.mousePosition*Scale;
            else if (game.WorldScreenPointer is Vector2 world) pointer=new Vector2(world.x,Screen.height-world.y);
            else return;
            int actual=hintWidth+8;
            int w=lastWorldHint switch { 852=>Mathf.Max(actual,large ? 293 : 108),853=>Mathf.Max(actual,large ? 288 : 168),
                858 or 859=>Mathf.Max(actual,large ? 263 : 158),908 or 909 or 910=>Mathf.Max(actual,166),911=>Mathf.Max(actual,185),
                913=>Mathf.Max(actual,146),912 or 914=>Mathf.Max(actual,126),_=>actual };
            int lineHeight=large ? 19 : 10;
            int h=(circle ? 9 : worldPortrait || personHelp ? 8 : 7)+lineHeight*hintLines.Count;
            if (sidebarHelp || circle) w=(hintWidth+9)/10*10+(circle ? 9 : 8);
            bool padded=sidebarHelp || circle || worldPortrait || personHelp;
            float x=Mathf.Clamp(Mathf.Round(pointer.x+(padded ? 8 : 7)-w*.5f),sidebarHelp ? -4 : 0,Screen.width-w);
            float y=Mathf.Clamp(Mathf.Round(pointer.y+(padded ? 15 : 16)),0,Screen.height-h+(sidebarHelp || id is 954 or 957 or 958 or 959 ? 3 : 0));
            var box=new Rect(x*p,y*p,w*p,h*p);
            Fill(box,new Color32(107,83,59,255));
            Fill(new Rect(box.x,box.y,box.width-p,box.height-p),new Color32(175,163,123,255));
            Fill(Inset(box,p),new Color32(191,111,23,255));
            for (int i=0;i<hintLines.Count;i++)
            {
                var line=new Rect(box.x+3*p,box.y+(4+i*lineHeight)*p,box.width-6*p,lineHeight*p);
                game.Art.DrawHintLine(line,hintLines[i],p,large);
            }
        }
    }
}
