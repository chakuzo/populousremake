using UnityEngine;
using static PopulousRemake.SunPaint;

namespace PopulousRemake
{
    internal sealed partial class IslandHud
    {
        static readonly string[] Roles={"Shaman","Brave","Warrior","Firewarrior","Preacher","Spy"};
        static readonly string[] Jobs={"All","Selected","Idle","Housed","Busy","Boats","Air"};
        private FollowerGroup jobFilter;

        private string HealthText(SimUnit unit)
        {
            int life=game.HealthOf(unit).Life;
            return life>unit.MaxLife ? $"{unit.MaxLife} +{life-unit.MaxLife}" : $"{life} / {unit.MaxLife}";
        }

        private void DrawSunSelection(Rect r)
        {
            int count=game.SelectionCount;
            var person=count>0?game.SelectedUnit:game.Sim.MyShaman;
            int slot=Mathf.Clamp((int)person.Role,0,5);
            Rect frame=new(r.x-3,r.y+6,103,103);
            if(Painting)
            {
                var portrait=game.FaceOf(person);
                if(portrait)
                {
                    Tint(In(frame,.105f*frame.width),portrait,Color.white);
                    paint.Setting(frame,Color.white);
                }
                else paint.CrestIcon(frame,slot,person.IsAlive?1:.46f,person.IsAlive);
            }
            if(Hot(frame))Tint(In(frame,-6),paint.Falloff,Fade(Shine,.22f));
            if (!QueryHit(frame,PersonArticle(person.Role)))
            {
                if (RightPressed(frame))
                {
                    if(count==0) game.FocusShaman(); else game.FocusSelected();
                }
                else if(Click(frame))
                {
                    if (count==0) game.Select(UnitRole.Shaman);
                    else game.FocusSelected();
                }
            }
            Tip(frame,Roles[slot],count==0?"Select your shaman.":"Centre the camera on your selection.","Right-click to centre the camera");
            string name=count>1?"Group":Roles[slot];
            Rect info=new(r.x+99,r.y+13,84,88);
            paint.Label(new Rect(info.x,info.y,info.width,25),name,name.Length>=9?14:18,Shine,TextAnchor.MiddleCenter,true);
            paint.Label(new Rect(info.x,info.y+25,info.width,32),count>1?count.ToString():person.IsAlive?HealthText(person):"Fallen",count>1?25:15,White);
            if(count!=1 || !StatusIcons(new Rect(info.x,info.y+55,info.width,27),person))
                paint.Label(new Rect(info.x,info.y+55,info.width,22),count>1?"selected":"health",13,Silver);
            float current=game.HealthOf(person).Life,total=person.MaxLife;
            if(count>1)
            {
                current=total=0;
                for(int i=0;i<=game.Sim.MyPeopleCount;i++)
                {
                    if(!game.IsSelected(i))continue;
                    var member=game.UnitAt(i);
                    current+=game.HealthOf(member).Life;
                    total+=member.MaxLife;
                }
            }
            float hp=current/Mathf.Max(total,1);
            paint.Bar(new Rect(r.x+8,r.y+111,r.width-15,9),hp,hp>.5f?Life:hp>.24f?Shine:Fire);
            string action=count==0 && person.IsAlive?"Your shaman":game.FollowerActivity(count>0?game.SelectedBraveNumber:0);
            if(count>1 && game.Sim.IsFourTribeMatch)DrawSelectedRoles(r);
            else paint.Label(new Rect(r.x+5,r.y+119,r.width-10,35),action,13,White,wrap:true);
        }

        private void DrawSunCompany(Rect r)
        {
            if (!game.Sim.IsFourTribeMatch)
            {
                paint.Label(new Rect(r.x,r.y+7,r.width,24),"Your tribe",17,Shine,TextAnchor.MiddleCenter,true);
                int n=Mathf.Min(8,game.Sim.MyPeopleCount+1);
                int cols=n>6?4:3;
                float step=166f/cols;
                for(int i=0;i<n;i++)
                {
                    var p=game.UnitAt(i);
                    var cell=new Rect(r.x+10+step*(i%cols),r.y+37+step*(i/cols),step-4,step-4);
                    Portrait(cell,(int)p.Role,1,game.IsSelected(i),p.IsAlive);
                    if(p.IsAlive)paint.Bar(new Rect(cell.x+2,cell.yMax-5,cell.width-4,4),game.HealthOf(p).Life/(float)Mathf.Max(1,p.MaxLife),Life);
                    if(p.Imprisoned)
                    {
                        Tint(cell,paint.Shade,Fade(Obsidian,.65f));
                        paint.Jewel(cell.center,16,Gilt);
                        Tip(cell,"Captive","Break the prison walls to release your Shaman.");
                        continue;
                    }
                    if(RightPressed(cell) && !game.ReleaseFromSeat(p)) {game.Select(i); game.FocusSelected();}
                    else if(Click(cell))game.Select(i);
                    Tip(cell,Roles[(int)p.Role],game.FollowerActivity(i),"Right-click to select and centre");
                }
                if(cols==4 && SunKey(new Rect(r.x+9,r.y+124,r.width-18,32),"Roster    [R]"))ShowRoster=true;
                return;
            }
            var (income,slots,optimal,_,_)=game.Sim.SpellChargeRate();
            var bar=new Rect(r.x+5,r.y+7,r.width-10,32);
            paint.Orb(new Vector2(bar.x+11,bar.center.y),13,Mana);
            paint.Label(new Rect(bar.x+18,bar.y,69,32),"+"+income,15,Mana,TextAnchor.MiddleLeft);
            paint.Label(new Rect(bar.x+85,bar.y,74,32),$"{slots} active",13,slots>0 && income<optimal?Shine:White,TextAnchor.MiddleRight);
            Tip(bar,"Mana income","Available for spells and training.",optimal>0?$"{optimal} mana needed for full charge speed":"Right-click a spell to start charging it");
            for(int i=0;i<6;i++)
            {
                var role=(UnitRole)i;
                Rect tile=new(r.x+7+(i%3)*57,r.y+41+(i/3)*56,52,52);
                int count=i==0?(game.Sim.MyShaman.IsAlive?1:0):game.FollowerCount(role,FollowerGroup.All,nearbyFollowers);
                bool picked=selectedRoles[i]>0;
                Portrait(tile,i,count,picked,count>0);
                if(i==0)
                {
                    if (!QueryHit(tile,PersonArticle(role)))
                    {
                        if(RightPressed(tile))game.FocusShaman();
                        else if(Click(tile) && count>0)game.Select(role);
                    }
                    Tip(tile,"Shaman",game.FollowerActivity(0),"Click to select    /    Right-click to centre");
                }
                else
                {
                    if(count>0) ReadFollowerButton(tile,role,FollowerGroup.All);
                    Tip(tile,Roles[i],nearbyFollowers?"Gather near the camera.":"Gather from the whole island.","Ctrl for five    /    Shift for all    /    Right to find");
                }
            }
        }
        private void Portrait(Rect tile,int i,int n,bool picked,bool active)
        {
            var hot=Hot(tile);
            float glow=Warmth(tile,hot && active);
            var r=In(tile,Pressing(hot && active)?1:-glow*1.4f);
            paint.Art(In(r,1),paint.Faces,i,active?1:.72f);
            if(!active) Box(In(r,1),Fade(Deep,.26f));
            paint.Bevel(r,picked||hot ? Color.white:active?Silver:Tone(0x8e969e));
            if(picked||glow>0)
            {
                Tint(new Rect(r.x,r.y-3,r.width,8),paint.Glint,Fade(Shine,picked?1:glow));
                if(picked)paint.Jewel(new Vector2(r.center.x,r.y+2),8,Shine);
            }
            if(i!=0 && game.Sim.IsFourTribeMatch)
                paint.Counter(new Rect(r.xMax-24,r.yMax-19,24,19),n,n==0?Ash:White);
        }

        private void DrawSunGroups(Rect r)
        {
            for(int j=0;j<Jobs.Length;j++)
                if(SunKey(new Rect(r.x+8+j*77f,r.y+50,74,28),Jobs[j],j==(int)jobFilter,true,13))jobFilter=(FollowerGroup)j;
            for(int i=0;i<6;i++)
            {
                var role=i>0?(UnitRole?)i:null;
                int n=game.FollowerCount(role,jobFilter,nearbyFollowers);
                var tile=new Rect(r.x+13+i*73,r.y+85,66,66);
                if(i==0)
                {
                    Box(tile,Shell); Rim(tile,Hot(tile)?Shine:Metal);
                    paint.Label(new Rect(tile.x,tile.y+3,61,26),"All",16,White,TextAnchor.MiddleCenter,true);
                    paint.Label(new Rect(tile.x,tile.y+26,61,32),n.ToString(),20,Shine);
                }
                else Portrait(tile,i,n,false,n>0);
                if(n>0)ReadFollowerButton(tile,role,jobFilter);
                Tip(tile,i==0?"All followers":Roles[i],jobFilter==FollowerGroup.Selected?"Click to remove from the selection.":"Click to add to the selection.","Ctrl for five    /    Shift for all    /    Right to find");
            }
            var area=new Rect(r.xMax-103,r.y+85,90,66);
            if(SunKey(area,nearbyFollowers?"Nearby":"Island",nearbyFollowers))nearbyFollowers=!nearbyFollowers;
            Tip(area,"Roster range","Toggle nearby followers or the whole island.");
        }

        private Rect OrdersRect(float w,float h)
        {
            if(!Coastal)return new Rect(w-181,h-163,176,161);
            float breadth=game.SelectionCount==0?60:260;
            if(InspectionOpen && game.SelectionCount>0 && w<1250) return new Rect(w-breadth-6,h-219,breadth,64);
            return new Rect(w-breadth-6,h-69,breadth,64);
        }

        private static void AmberBorder(Rect r)
        {
            Box(r,Tone(0x331d12,.95f));
            Rim(In(r,1),Tone(0x71421f),1.4f);
            Rim(In(r,2.5f),Tone(0xeab968),1);
        }

        private bool CoastKey(Rect key,string word,bool on=false,bool enabled=true)
        {
            Plate(key,on,!enabled);
            paint.Label(key,word,15,on?Bone:enabled?Fired:Fade(Fired,.6f));
            return Click(key,enabled);
        }

        private void DrawCoastOrders(float width,float height)
        {
            var panel=OrdersRect(width,height);
            AmberBorder(panel);
            bool Order(int i,int sign,string key,string name,string hint,bool enabled,bool active=false)
            {
                var b=new Rect(panel.x+5+50*i,panel.y+5,50,54);
                Plate(b,active,!enabled);
                Stamp(new Rect(b.x,b.y+1,b.width,34),sign,30,active,enabled?1:.45f);
                paint.Label(new Rect(b.x,b.y+33,b.width,17),key,12.7f,active?Bone:enabled?Fired:Fade(Fired,.63f));
                Tip(b,name,hint);
                return Click(b,enabled);
            }
            int idle=game.IdleBraveCount;
            if(Order(0,56,$"F · {idle}","Find idle Brave","Select and centre on an available worker.",idle>0))
                game.FindIdleBrave();
            if(panel.width<100)return;
            if(Order(1,57,"A","Attack move","Right-click a destination to fight along the way. Add Shift to queue.",game.CanAdvance,game.AimingAdvance || game.QuickAdvance))
                game.ToggleAdvance();
            if(Order(2,58,"S","Stop","Cancel orders and return to normal defence.",game.CanStopSelectedOrder))
                game.StopSelectedOrder();
            if(Order(3,59,"H","Hold position","Defend in place. Press S or give a new order to release.",game.CanHoldSelected,game.HoldingSelection))
                game.HoldSelected();
            if(game.SelectionCount==1 && game.SelectedUnit.InGuardTower)
            {
                if(Order(4,4,"Exit","Stand down","Leave the guard tower.",true))
                    game.Sim.Orders.OrderExitTower(game.SelectedUnit);
            }
            else
            {
                bool escort=game.SelectionCount>(game.IsSelected(0)?1:0),release=false;
                if(!escort)for(int i=1;i<=game.Sim.MyPeopleCount;i++)
                    if(game.UnitAt(i).GuardedShaman==game.Sim.MyShaman) {release=true;break;}
                bool busy=game.Targeting || game.AimingAdvance || game.PlacingHut || game.ChoosingRallyPoint;
                if(Order(4,41,"G",release?"Dismiss guards":"Protect the shaman",
                    release?"Release everyone guarding the shaman.":"Selected followers will escort your shaman.",
                    !busy && game.Sim.MyShaman.IsAlive && (escort || release)))game.GuardSelectedShaman();
            }
        }

        private bool ActionKey(Rect r,OrderIcon icon,string label,string shortcut=null,bool enabled=true,bool selected=false)
        {
            bool hot=Hot(r) && enabled;
            paint.OrderSeal(r,icon,label,shortcut,Warmth(r,hot),Pressing(hot),enabled,selected);
            return Click(r,enabled);
        }

        private void DrawSunOrders(float w,float h)
        {
            if(Coastal) { DrawCoastOrders(w,h);return; }
            var r=OrdersRect(w,h);
            paint.Plaque(r,12);
            int idle=game.IdleBraveCount;
            bool full=game.Sim.IsFourTribeMatch;
            var find=new Rect(r.x+8,r.y+8,full?79:160,71);
            if(ActionKey(find,OrderIcon.Find,idle+" idle","F",idle>0))game.FindIdleBrave();
            Tip(find,"Find idle Brave","Select and centre on an available worker.","F");
            if(full)
            {
                var march=new Rect(r.x+89,r.y+8,79,71);
                if(ActionKey(march,OrderIcon.Advance,"Advance",null,game.CanAdvance,game.AimingAdvance || game.QuickAdvance))
                    game.ToggleAdvance();
                Tip(march,"Attack move","Fight nearby enemies on the way to a destination.","Alt + right-click    /    Add Shift to queue");
            }
            var stop=new Rect(r.x+8,r.y+82,79,71);
            if(ActionKey(stop,OrderIcon.Stop,"Stop",full?null:"X",game.CanStopSelectedOrder))game.StopSelectedOrder();
            Tip(stop,"Stop orders","Stop the selected group.",full?"Ctrl + X":"X");
            var guard=new Rect(r.x+89,r.y+82,79,71);
            if(full)
            {
                if(game.SelectionCount==1 && game.SelectedUnit.InGuardTower)
                {
                    if(ActionKey(guard,OrderIcon.Exit,"Exit"))game.Sim.Orders.OrderExitTower(game.SelectedUnit);
                    Tip(guard,"Stand down","Leave the guard tower.");
                }
                else
                {
                    bool escort=game.SelectionCount>(game.IsSelected(0)?1:0);
                    bool release=false;
                    if(!escort)
                        for(int i=1;i<=game.Sim.MyPeopleCount;i++)
                            if(game.UnitAt(i).GuardedShaman==game.Sim.MyShaman) {release=true;break;}
                    bool busy=game.Targeting || game.AimingAdvance || game.PlacingHut || game.ChoosingRallyPoint;
                    if(ActionKey(guard,release?OrderIcon.Dismiss:OrderIcon.Guard,release?"Release":"Guard","G",
                        !busy && game.Sim.MyShaman.IsAlive && (escort||release)))game.GuardSelectedShaman();
                    Tip(guard,release?"Dismiss guards":"Protect the shaman",
                        busy?"Finish or cancel your current order first.":
                        release?"Release everyone guarding the shaman.":escort?"Followers will escort your shaman.":"Select followers to escort your shaman.","G");
                }
            }
            else
            {
                if(ActionKey(guard,OrderIcon.Guide,"Guide",null,true,game.Guide))game.Guide=!game.Guide;
                Tip(guard,"Island guide","Show route and action hints for your selected person.");
            }
        }

        private void DrawJourneyActions(Rect r)
        {
            float left=r.x+12,y=r.y+44;
            DrawAbility(new Rect(left,y,72,72),12);
            DrawAbility(new Rect(left+78,y,72,72),3);
            paint.Label(new Rect(left,y+73,150,23),"Spells",14,Silver);
            if(game.HasHutPlan)
            {
                if(SunKey(new Rect(left+164,y,152,37),"Training hut",game.PlacingHut))game.ToggleHutPlan();
                if(game.PlacingHut)
                {
                    if(SunKey(new Rect(left+164,y+41,152,37),"Rotate   [Space]"))game.RotateHutPlan();
                }
                else if(game.DisplayedHut is TrainingHut site)
                {
                    if(SunKey(new Rect(left+164,y+41,152,37),site.Stage==4?"Send to train":"Send to build",false,game.CanAssignSelectedBrave(site)))game.OrderHut(site);
                }
                var hut=game.IdleTrainingHut;
                if(SunKey(new Rect(left+321,y,150,37),"Train idle Brave",false,hut!=null))
                    trainingNotice=(hut,game.TrainIdleBrave(hut),Time.unscaledTime+3.5f);
                Rect rally=new(left+321,y+41,150,37);
                if(game.ChoosingRallyPoint)
                {
                    if(SunKey(new Rect(rally.x,y+41,74,37),"Cancel"))game.CancelTargeting();
                    if(SunKey(new Rect(rally.x+77,y+41,73,37),"Clear"))game.SetRallyPoint(null);
                }
                else if (SunKey(rally,"Set rally",false,game.RallyHut!=null))game.BeginRallyPoint();
            }
            else
            {
                Rect status=new(left+165,y,309,82);
                JourneyObjective(status);
            }
        }
    }
}
