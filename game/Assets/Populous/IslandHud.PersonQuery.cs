using UnityEngine;

namespace PopulousRemake
{
    internal sealed partial class IslandHud
    {
        private int inspectedPersonIndex=-1;
        private SimUnit inspectedPerson;
        private float personQuerySeen;
        private readonly (Texture2D icon,Vector2? target)[] shownOrders=new (Texture2D,Vector2?)[FollowerCommandList.Capacity];
        private int shownOrderCount;

        internal void InspectPerson(int index,SimUnit person)
        {
            rival=null;
            inspectedPersonIndex=index;
            inspectedPerson=person;
            personQuerySeen=Time.unscaledTime;
        }

        private bool PersonQueryBounds(out Rect box,out Texture2D icon,out Vector2? destination)
        {
            box=default;
            icon=null;
            destination=null;
            if (inspectedPerson==null || !game.TryInspectedPersonBounds(inspectedPersonIndex,inspectedPerson,out var body)) return false;
            shownOrderCount=0;
            int width=10;
            var list=inspectedPerson.CommandList;
            if (list==null) Add(PersonCommand(inspectedPerson));
            else
            {
                for (int i=list.Index;i<list.Steps.Length;i++) Add(QueuedCommand(list.Steps[i]));
            }
            if (shownOrderCount==0) return false;
            (icon,destination)=shownOrders[0];
            float p=1/Scale;
            box=new Rect((Mathf.Round(body.center.x)-width/2)*p,(Mathf.Round(Screen.height-body.yMax)-62)*p,width*p,28*p);
            return box.xMax>InfernoWidth && box.x<Screen.width*p && box.yMax>0 && box.y<Screen.height*p;

            void Add((int tile,Vector2? target) command)
            {
                var image=game.Art.PanelTile(command.tile);
                if (!image) return;
                shownOrders[shownOrderCount++]=(image,command.target);
                width+=image.width+1;
            }
        }

        private (int tile,Vector2? target) QueuedCommand(FollowerCommand order)
        {
            if (order.Target is DwellingSite site)
            {
                int tile=order.Action is FollowerAction.Build or FollowerAction.Dismantle ? 30 : site.IsGuardPost ? 36 : 27;
                return (tile,new Vector2(site.X,site.Z));
            }
            if (order.Target is SimUnit person) return (inspectedPerson.Role==UnitRole.Preacher && !IslandSimulation.PriestCanFight(person) ? 25 : 26,new Vector2(person.X,person.Z));
            if (order.Target is DakiniBuilding building)
            {
                if (inspectedPerson.Role==UnitRole.Preacher) return (25,new Vector2(building.EntranceX,building.EntranceZ));
                return (inspectedPerson.Role==UnitRole.Spy ? 29 : 26,new Vector2(building.X,building.Z));
            }
            if (order.Target is WoodSource wood) return (inspectedPerson.Role==UnitRole.Spy ? 29 : 28,new Vector2(wood.X,wood.Z));
            if (order.Target is SimBoat boat) return (boat.IsBalloon ? 31 : 32,new Vector2(boat.X,boat.Z));
            if (order.Action==FollowerAction.Worship && game.Sim.StoneAt((WorshipSite)order.X) is StoneHead head)
                return (34,new Vector2(head.X,head.Z));
            if (order.Action==FollowerAction.Escort) return (36,new Vector2(game.Sim.MyShaman.X,game.Sim.MyShaman.Z));
            return (order.Guard ? 36 : 25,new Vector2(order.X,order.Z));
        }

        private (int tile,Vector2? target) PersonCommand(SimUnit person)
        {
            if (person.AttackTarget is SimUnit opponent) return (26,new Vector2(opponent.X,opponent.Z));
            if (person.BuildingTarget is DakiniBuilding target) return (26,new Vector2(target.X,target.Z));
            if (person.ArsonWood is WoodSource arson) return (29,new Vector2(arson.X,arson.Z));
            if (person.SabotageTarget is DakiniBuilding sabotage) return (29,new Vector2(sabotage.X,sabotage.Z));
            if (person.HasPreachOrder) return (25,new Vector2(person.SermonX,person.SermonZ));
            if (person.GuardedShaman is SimUnit shaman) return (36,new Vector2(shaman.X,shaman.Z));
            if (person.BoardingBoat is SimBoat boat) return (boat.IsBalloon ? 31 : 32,new Vector2(boat.X,boat.Z));
            if(game.Sim.AngelHead is {} angel && angel.HasOrder(person))return (34,new Vector2(angel.X,angel.Z));
            if(game.Sim.VolcanoHead is {} volcano && volcano.HasOrder(person))return (34,new Vector2(volcano.X,volcano.Z));
            if (game.Sim.FirestormHead is StoneHead head && head.HasOrder(person)) return (34,new Vector2(head.X,head.Z));
            if (person.HutOrder is TrainingHut hut)
            {
                bool entering=person.WorkAction is HutWorkAction.Queue or HutWorkAction.Train or HutWorkAction.EnterHome;
                return (entering ? 27 : 30,new Vector2(hut.X,hut.Z));
            }
            if (person.ManualTimber && person.Source is WoodSource tree) return (28,new Vector2(tree.X,tree.Z));
            if (person.GuardStation is DwellingSite post) return (36,new Vector2(post.X,post.Z));
            if (person.HasDestination) return (25,new Vector2(person.GoalX,person.GoalZ));
            return (39,null);
        }

        private bool PersonQueryContains(Vector2 point) => !DialogOpen && !WorldView &&
            point.x>=InfernoWidth && PersonQueryBounds(out var box,out _,out _) && box.Contains(point);

        private void DrawPersonQuery()
        {
            if (inspectedPerson==null) return;
            if (!PersonQueryBounds(out var box,out _,out _)) { inspectedPerson=null; return; }
            float p=1/Scale;
            // A person and the controls above them are separated by the tether.
            var tether=new Rect(box.x,box.yMax,box.width,40*p);
            if (game.IsPointedFollower(inspectedPersonIndex) || box.Contains(Event.current.mousePosition) || tether.Contains(Event.current.mousePosition))
                personQuerySeen=Time.unscaledTime;
            else if (Time.unscaledTime-personQuerySeen>.22f) { inspectedPerson=null; return; }
            DrawInfoTether(box,p);
            var health=new Rect(box.x,box.y,6*p,28*p);
            DrawAmberPanel(health,p);
            int fill=Mathf.Clamp(27*inspectedPerson.Life/Mathf.Max(1,inspectedPerson.MaxLife),0,27);
            if (fill>0) Fill(new Rect(health.x+p,health.yMax-fill*p,4*p,fill*p),Color.white);
            SetBuildingControlHint(health,853);
            var command=new Rect(health.xMax,box.y,box.width-health.width,box.height);
            DrawAmberPanel(command,p);
            game.Art.DrawPersonLife(new Rect(box.center.x-25*p,box.y-12*p,50*p,10*p),inspectedPerson.Life.ToString(),p);
            SetBuildingControlHint(command,852);
            float x=command.x+2*p;
            for (int i=0;i<shownOrderCount;i++)
            {
                var order=shownOrders[i];
                GUI.DrawTexture(new Rect(x,box.y+2*p,order.icon.width*p,order.icon.height*p),order.icon);
                float left=i==0 ? command.x : x-p;
                x+=(order.icon.width+1)*p;
                float right=i==shownOrderCount-1 ? command.xMax : x-p;
                var slot=new Rect(left,box.y,right-left,box.height);
                if (QueryHit(slot,PersonArticle(inspectedPerson.Role)) || !RightPressed(slot) || !(order.target is Vector2 goal)) continue;
                inspectedPerson=null;
                VisitMapLocation(goal);
                break;
            }
        }
    }
}
