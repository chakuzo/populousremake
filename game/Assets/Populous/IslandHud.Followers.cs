using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

namespace PopulousRemake
{
    internal enum FollowerGroup { All, Selected, Idle, InBuildings, Working, InBoats, InBalloons, Fighting }

    internal sealed partial class IslandHud
    {

        private Texture2D selectedFollowerArrow, pointedFollowerCorner, pointedFollowerElbows;
        // The 4752 hover highlight brightens and dims about every 0.4 seconds.
        private static readonly byte[] FollowerCornerPulse = { 158, 158, 166, 186, 209, 230, 242, 242, 230, 209, 186, 166 };

        private void DrawWorldFollowerMarkers()
        {
            if (DialogOpen || Event.current.type != EventType.Repaint) return;
            for (int i = 0; i <= game.Sim.MyPeopleCount; i++) DrawFollower(i, false, game.UnitAt(i));
            for (int i = 0; i < game.Sim.OtherPeople.Count; i++) DrawFollower(i, true, game.Sim.OtherPeople[i]);

            void DrawFollower(int index, bool enemy, SimUnit unit)
            {
                if (!game.TryFollowerMarker(index, enemy, out Rect bounds, out bool pointed)) return;
                if (game.Sim.IsFourTribeMatch)
                {
                    DrawInfernoFollowerMarker(bounds, !enemy && game.IsSelected(index), pointed, enemy);
                    return;
                }
                var track = new Rect(Mathf.Round(bounds.center.x / Scale - 8), Mathf.Round((Screen.height - bounds.yMax) / Scale) - 5, 16, 4);
                if (track.x < Width || track.yMax < 0) return;
                Fill(track, Dark);
                var fill = Inset(track, 1);
                fill.width = Mathf.Ceil(fill.width * unit.Life / unit.MaxLife);
                Fill(fill, enemy ? EnemyLife : new Color32(118, 159, 235, 255));
            }
        }

        private void DrawInfernoFollowerMarker(Rect bounds, bool selected, bool pointed, bool enemy)
        {
            int left = Mathf.RoundToInt(bounds.xMin) - 4, right = Mathf.RoundToInt(bounds.xMax) + 4;
            int top = Mathf.RoundToInt(Screen.height - bounds.yMax) - 9;
            int bottom = Mathf.RoundToInt(Screen.height - bounds.yMin) + 2;
            if (left < PixelWidth || top >= Screen.height || bottom < 0) return;
            if (!selectedFollowerArrow) CreateFollowerMarkers();

            float scale = Scale;
            var old = GUI.color;
            if (selected)
            {
                GUI.color = RuneLight;
                int middle = Mathf.RoundToInt(bounds.center.x);
                GUI.DrawTexture(new Rect((middle-3)/scale, (top+2)/scale, 7/scale, 6/scale), selectedFollowerArrow);
            }
            if (pointed)
            {
                int phase = (int)(Time.unscaledTimeAsDouble * 30) % FollowerCornerPulse.Length;
                Color tint = enemy ? (Color)RuneGold : Color.white;
                float intensity = FollowerCornerPulse[phase] / 255f;
                tint.a = enemy ? .78f + .22f * intensity : intensity;
                GUI.color = tint;
                DrawCorner(left, top, false, false);
                DrawCorner(right-6, top, true, false);
                DrawCorner(left, bottom-6, false, true);
                DrawCorner(right-6, bottom-6, true, true);
            }
            GUI.color = old;

            void DrawCorner(int x, int y, bool flipX, bool flipY)
            {
                var uv = new Rect(flipX ? 1 : 0, flipY ? 1 : 0, flipX ? -1 : 1, flipY ? -1 : 1);
                var destination = new Rect(x/scale, y/scale, 7/scale, 7/scale);
                GUI.DrawTextureWithTexCoords(destination, pointedFollowerCorner, uv);
                GUI.DrawTextureWithTexCoords(destination, pointedFollowerElbows, uv);
            }
        }

        private void CreateFollowerMarkers()
        {
            int[] arrowWidths = { 3, 3, 7, 5, 3, 1 };
            var arrow = new Color32[7 * 6];
            for (int y = 0; y < arrowWidths.Length; y++)
                for (int x = (7-arrowWidths[y])/2; x < (7+arrowWidths[y])/2; x++)
                    arrow[(5-y)*7+x] = Color.white;
            selectedFollowerArrow = MakeMarker(arrow, 6);

            var corner = new Color32[7 * 7];
            var elbows = new Color32[7 * 7];
            for (int y = 0; y < 7; y++)
                for (int x = 0; x < 7; x++)
                {
                    // Two six-pixel L strokes, inset diagonally. Their elbows receive both passes.
                    int strokes = (x == 0 && y < 6 ? 1 : 0) + (y == 0 && x < 6 ? 1 : 0)
                        + (x == 1 && y >= 1 ? 1 : 0) + (y == 1 && x >= 1 ? 1 : 0);
                    int i = (6-y)*7+x;
                    if (strokes > 0) corner[i] = Color.white;
                    if (strokes > 1) elbows[i] = Color.white;
                }
            pointedFollowerCorner = MakeMarker(corner, 7);
            pointedFollowerElbows = MakeMarker(elbows, 7);

            static Texture2D MakeMarker(Color32[] pixels, int height)
            {
                var texture = new Texture2D(7, height, TextureFormat.RGBA32, false)
                    { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
                texture.SetPixels32(pixels);
                texture.Apply(false, true);
                return texture;
            }
        }

        private static bool RightPressed(Rect bounds)
        {
            var e = Event.current;
            if (!GUI.enabled || e.type != EventType.MouseDown || e.button != 1 || !bounds.Contains(e.mousePosition)) return false;
            e.Use();
            return true;
        }

        // IMGUI mouse events can retain an old modifier after key-up. Use the
        // same keyboard as world orders whenever the Input System has one.
        private static bool ShiftHeld => Keyboard.current?.shiftKey.isPressed ?? Event.current.shift;
        private static bool CtrlHeld => Keyboard.current?.ctrlKey.isPressed ?? Event.current.control;

        private void ReadFollowerButton(Rect bounds, UnitRole? role, FollowerGroup group,bool choose=false)
        {
            if (QueryHit(bounds,role.HasValue ? PersonArticle(role.Value) : 70)) return;
            bool cycle = RightPressed(bounds);
            bool shift = ShiftHeld;
            int limit = shift ? int.MaxValue : CtrlHeld ? 5 : 1;
            if (cycle || GUI.Button(bounds, GUIContent.none, GUIStyle.none))
            {
                bool ledger=Coastal && followersOpen;
                game.PickFollowerGroup(role,group,nearbyFollowers,limit,cycle,choose && !shift && !ledger);
                if(ledger && !cycle)KeepLedgerOpen();
            }
        }


        private static readonly int[] ActivityMarks={639,641,643,645,653,647};
        private static readonly float[] GroupTops={209.8f,250.8f,291.8f,332.8f,393.8f,434.9f};
        private static readonly float[] GroupColumns={0,15.6f,31.6f,47.6f,63.6f,80};

        private void DrawFollowerTable()
        {
            bool boats=false,balloons=false;
            foreach (var vessel in game.Sim.Boats)
            {
                if (vessel.Tribe!=game.Sim.Viewer || vessel.Life<=0) continue;
                if (vessel.IsBalloon) balloons=true;
                else boats=true;
            }
            for (int column=0;column<GroupColumns.Length;column++)
            {
                UnitRole? role=column==0 ? null : FollowerButtons[column-1];
                bool owned=!role.HasValue || game.FollowerCount(role,FollowerGroup.All,false)>0;
                for (int row=0;row<GroupTops.Length;row++)
                {
                    var group=(FollowerGroup)(row+1);
                    if (group==FollowerGroup.InBoats && !boats || group==FollowerGroup.InBalloons && !balloons) continue;
                    int count=owned ? game.FollowerCount(role,group,nearbyFollowers) : 0;
                    var rect=PanelRect(GroupColumns[column],GroupTops[row],15,34);
                    if (owned) game.Art.DrawRuneFrame(rect,1005,Scale);
                    else game.Art.DrawInactiveFollowerFrame(rect,Scale,SectionTop(203));
                    bool hover=rect.Contains(Event.current.mousePosition);
                    if (hover && owned) worldControlHint=777+row*6+column;
                    bool bright=column==0 || hover && count>0;
                    var glyph=game.Art.FollowerActivityMark(ActivityMarks[row],bright,hover && count>0);
                    if (glyph)
                    {
                        float width=(glyph.width-1)*RuneUnit,height=(glyph.height-1)*RuneUnit;
                        var face=new Rect(Mathf.Floor((rect.center.x-width*.5f)*Scale)/Scale,
                            rect.y+RuneUnit,width,height);
                        GUI.DrawTexture(face,glyph);
                    }
                    if (count>0)
                    {
                        game.Art.DrawFollowerCount(rect,count,Scale,nearbyFollowers);
                        ReadFollowerButton(rect,role,group);
                    }
                }
            }
        }

    }

    public sealed partial class IslandSession
    {
        internal void DrawShamanPortrait(Vector2 feet,float pixelSize) => followers[0].DrawShamanPortrait(feet,pixelSize);
        internal void FocusShaman() { StopCameraFollow(); FocusUnit(Sim.MyShaman); }
        private readonly List<int> matchingFollowers = new();
        private readonly HashSet<SimBoat> matchingBoats = new();
        private readonly Dictionary<(UnitRole?,FollowerGroup),SimUnit> lastVisitedFollower = new();
        private (UnitRole? role,FollowerGroup group,bool local,SimUnit person)? rosterVisit;

        private bool FollowerBusy(SimUnit p) =>
            p.HasDestination || p.HasAttackOrder || p.InCombat || p.HasPreachOrder ||
            p.HutOrder!=null || p.GuardStation!=null || p.EscortTarget!=null || p.BoardingBoat!=null ||
            p.SermonStart>=0 || p.ListeningTo!=null || p.SabotageTarget!=null || p.ArsonWood!=null ||
            p.InterrogateTarget!=null || Sim.HasWorshipOrder(p) ||
            IslandHud.Modern && (p.HoldingGround || p.ManualTimber || p.GuardedShaman!=null);

        // All 42 ledger cells share the same projected roster for the frame.
        // Keep the count stable when a tooltip or the selection strip appears.
        private int rosterFrame=-1;
        private bool[] onScreen=System.Array.Empty<bool>();
        private void ProjectRoster()
        {
            int n=Sim.MyPeopleCount;
            if(rosterFrame==Time.frameCount && onScreen.Length>n)return;
            rosterFrame=Time.frameCount;
            if(onScreen.Length<=n)onScreen=new bool[Mathf.NextPowerOfTwo(n+1)];
            var camera=Rig.Camera;
            float left=hud.RosterLeftEdge;
            for(int i=1;i<=n;i++)
            {
                var p=UnitAt(i);
                onScreen[i]=false;
                if(!p.IsAlive || p.IsGhost)continue;
                var place=p.IsInsideHut && p.HutOrder!=null
                    ? WorldPoint(p.HutOrder.X,p.HutOrder.Z)+Vector3.up*.65f
                    : followers[i].AimPoint;
                var point=camera.WorldToScreenPoint(place);
                onScreen[i]=point.z>0 && point.x>=left && point.x<Screen.width &&
                    point.y>=0 && point.y<Screen.height && (p.IsInsideHut || CanSeeFollower(followers[i]));
            }
        }

        internal int FollowerCount(UnitRole? role,FollowerGroup group,bool local)
        {
            matchingFollowers.Clear();
            matchingBoats.Clear();
            if(local && IslandHud.Modern)ProjectRoster();
            for (int i = 1; i <= Sim.MyPeopleCount; i++)
            {
                var p = UnitAt(i);
                if (!p.IsAlive || p.IsGhost || role.HasValue && p.Role != role.Value) continue;
                if(IslandHud.Modern && (p.Imprisoned || !CanControl(p.Role) || local && !onScreen[i]))continue;
                if (local && !IslandHud.Modern)
                {
                    // The native local roster has a 6,144-world-unit radius around the
                    // camera focus, including across the map seam.
                    float dx=GridRoutes.Delta(Rig.Focus.x,p.X,Map.Size);
                    float dz=GridRoutes.Delta(Rig.Focus.y,p.Z,Map.Size);
                    if (dx*dx+dz*dz>=12*12) continue;
                }
                if (group == FollowerGroup.Fighting && !p.InCombat && !p.HasAttackOrder && !p.HittingBuilding) continue;
                if (group == FollowerGroup.Selected && !IsSelected(i)) continue;
                if (group == FollowerGroup.InBuildings && !p.IsInsideHut) continue;
                if (group == FollowerGroup.Idle || group == FollowerGroup.Working)
                {
                    if (p.IsInsideHut || p.Boat != null) continue;
                    if (FollowerBusy(p) != (group == FollowerGroup.Working)) continue;
                }
                if (group is FollowerGroup.InBoats or FollowerGroup.InBalloons &&
                    (p.Boat == null || p.Boat.IsBalloon != (group == FollowerGroup.InBalloons) || !matchingBoats.Add(p.Boat)))
                    continue;
                matchingFollowers.Add(i);
            }
            return matchingFollowers.Count;
        }

        internal void PickFollowerGroup(UnitRole? role,FollowerGroup group,bool local,int limit,bool cycle,bool choose=false)
        {
            var visit=rosterVisit;
            rosterVisit=null;
            int count = FollowerCount(role,group,local);
            if (count == 0) return;
            if (cycle)
            {
                var key=(role,group);
                lastVisitedFollower.TryGetValue(key,out var previous);
                int last=matchingFollowers.FindIndex(i=>UnitAt(i)==previous);
                bool backwards=limit==int.MaxValue;
                int next=last<0 ? (backwards ? count-1 : 0) : (last+(backwards ? count-1 : 1))%count;
                var member=UnitAt(matchingFollowers[next]);
                lastVisitedFollower[key]=member;
                if(IslandHud.Modern)rosterVisit=(role,group,local,member);
                float x=member.IsInsideHut && member.HutOrder!=null ? member.HutOrder.X : member.X;
                float z=member.IsInsideHut && member.HutOrder!=null ? member.HutOrder.Z : member.Z;
                hud.VisitMapLocation(new Vector2(x,z));
                return;
            }
            bool remove=group==FollowerGroup.Selected;
            if (!IslandHud.Modern && remove && limit==5) return;
            // The original command includes the scanner focus. Moving it from one
            // end of the settlement to the other changes which Brave is picked.
            Vector2 focus=Rig.Focus;
            float Distance(int index)
            {
                var unit=UnitAt(index);
                float dx=GridRoutes.Delta(focus.x,unit.X,Map.Size);
                float dz=GridRoutes.Delta(focus.y,unit.Z,Map.Size);
                return dx*dx+dz*dz;
            }
            // A single portrait click should pick somebody who can act now.
            // Preserve scanner order for the activity grid, cycling and groups.
            bool availableFirst=IslandHud.Modern && choose && group==FollowerGroup.All && role.HasValue && limit==1;
            int Availability(int index)
            {
                var unit=UnitAt(index);
                if (unit.IsInsideHut || unit.Boat!=null || unit.IsDrowning || unit.IsAirborne) return 2;
                return FollowerBusy(unit) ? 1 : 0;
            }
            matchingFollowers.Sort((a,b)=>
            {
                if(availableFirst)
                {
                    int rank=Availability(a).CompareTo(Availability(b));
                    if(rank!=0) return rank;
                }
                int difference=Distance(a).CompareTo(Distance(b));
                return difference!=0 ? difference : a.CompareTo(b);
            });
            // Several people can share a hut, a boat or the same patch of
            // ground. Camera proximity alone can't identify the last visitor.
            if(visit is {} found && found.role==role && found.group==group && found.local==local)
            {
                int index=matchingFollowers.FindIndex(slot=>UnitAt(slot)==found.person);
                if(index>0)
                {
                    int visitedSlot=matchingFollowers[index];
                    matchingFollowers.RemoveAt(index);
                    matchingFollowers.Insert(0,visitedSlot);
                }
            }
            // A portrait is a direct selection. The activity grid and Shift
            // deliberately keep accumulating followers across roles.
            if(choose && !remove)
            {
                matchingFollowers.RemoveAll(i=>UnitAt(i).Imprisoned || !CanControl(UnitAt(i).Role));
                if(matchingFollowers.Count==0)return;
                if(limit==1)
                {
                    StopCameraFollow();
                    Select(matchingFollowers[0]);
                    return;
                }
                ClearSelection();
            }
            int changed=0,first=-1;
            foreach (int index in matchingFollowers)
            {
                if (!remove && IsSelected(index)) continue;
                if (changed==0) { RememberSelection(); first=index; }
                if (remove) selectedIndices.Remove(index);
                else selectedIndices.Add(index);
                if (++changed==limit) break;
            }
            if (changed==0) return;
            CloseSettlementInspection();
            inspectedBoat=null;
            inspectedHut=null;
            OrderCell=null;
            if (noticeForSelection) Notice=null;
            if (SelectionCount>0) selectedIndex=selectedIndices[0];
            SelectedBoat=SelectionCount==1 ? SelectedUnit.Boat : null;
            StopCameraFollow();
            CancelTargeting();
            UpdateFollowerSelection();
            if(choose)hud?.ShowOrdersForSelection(true);
            if (!remove) followers[first].PlaySelectionVoice();
        }
    }
}
