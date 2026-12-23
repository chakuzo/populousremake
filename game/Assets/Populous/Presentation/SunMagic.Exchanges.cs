using System.Collections.Generic;
using UnityEngine;
using static UnityEngine.Mathf;

namespace PopulousRemake
{
    public sealed partial class IslandSession
    {
        private readonly List<(PopulousCharacterView from,SimUnit to,CombatAction action,float age)> contacts=new(24);
        private void PrepareContact(SimUnit actor,PopulousCharacterView view,float alpha)
        {
            float age=Sim.TickNumber-actor.StrikeDue+alpha;
            if(actor.StrikeDue<0 || age< -1.5f || age>1.15f)return;
            var other=actor.SwingTarget ?? (actor.ContactTurn==actor.StrikeDue?view.Finish.Opponent:null);
            if(other!=null)contacts.Add((view,other,actor.LastSwing,age));
        }

        // Both bodies must have their current pose before the short final
        // reach. A countering opponent can lean far into the swing.
        private void AlignStrikes()
        {
            foreach(var (from,to,action,age) in contacts)
            {
                if(!from.OnIsland || !from.Sculpture)continue;
                var other=FightingFigure(to);
                if(!other || !other.OnIsland || !other.Sculpture)continue;
                from.Sculpture.MeetOpponent(other.Sculpture,action,age);
            }
        }

        internal PopulousCharacterView FightingFigure(SimUnit person)
        {
            if(followers==null || enemyViews==null)return null;
            for(int i=0;i<=Sim.MyPeopleCount && i<followers.Length;i++)
                if(UnitAt(i)==person)return followers[i];
            for(int i=0;i<Sim.OtherPeople.Count && i<enemyViews.Length;i++)
                if(Sim.OtherPeople[i]==person)return enemyViews[i];
            return null;
        }
    }

    internal sealed partial class SunMagic
    {
        private struct Exchange
        {
            public SimUnit Actor,Other;
            public PopulousCharacterView Source,Target;
            public CombatAction Action;
            public float Start,Contact;
            public int Damage,Counter;
            public Vector3 Point;
            public bool Sounded;
        }
        private readonly List<Exchange> exchanges=new(64);
        private GuardFightAudio clatter;

        private void Strike(SimUnit actor,SimUnit other,int damage,int counter)
        {
            var action=actor.CombatAction;
            float contact=sim.TickNumber;
            var target=game.FightingFigure(other);
            var source=game.FightingFigure(actor);
            if(source)source.Finish.Begin(actor,other,contact);
            if(target)
            {
                if(damage>0)target.Finish.Incoming(contact);
                target.Duel.React(contact,actor,other);
            }
            exchanges.Add(new Exchange{
                Actor=actor,Other=other,Source=source,Target=target,
                Action=action,Damage=damage,Counter=counter,Start=actor.CombatActionTurn,Contact=contact
            });
        }

        private void Bruise(SimUnit person,float time,float weight)
        {
            if(!person.IsAlive || person.IsInvisible && person.Tribe!=sim.Viewer)return;
            if(!wounded.TryGetValue(person,out var previous) || time>=previous.time+.64f)
                wounded[person]=(time,weight);
        }

        // Trace actual motion through the wind-up, even for a swing that
        // ultimately misses. Damage, sound and sparks belong to contact.
        private void StrokePath(SimUnit unit,PopulousCharacterView view)
        {
            if(!InView(view.GroundPosition,.5f))return;
            float age=now-unit.StrikeDue;
            var action=unit.LastSwing;
            bool staff=unit.Role==UnitRole.Shaman;
            var point=view.ContactPoint(action);
            var tip=staff && view.Sculpture ? view.Sculpture.StaffLight : point;
            var dt=now-view.LastStrikeDraw;
            if(view.LastStrikeDraw<=0 || dt<0 || dt>1.2f || (point-view.StrikeTail).sqrMagnitude>.36f)
            {
                view.StrikeTail=point;
                view.StaffTail=tip;
            }
            float strength=InverseLerp(staff?-2.9f:-1.85f,-.28f,age)*Fade(Max(0,age)/(staff?1.71f:1.04f));
            float speed=Min(1,(point-view.StrikeTail).magnitude*13);
            float alpha=strength*speed;
            if(staff && strength>.01f)
            {
                var ink=IslandHud.TribeInk(sim.BannerFor(unit.Tribe));
                float sweep=Min(1,(tip-view.StaffTail).magnitude*6)*strength;
                if(sweep>.01f)
                {
                    Ray(tip,view.StaffTail,.053f,.008f,ink,.94f*sweep,0);
                    Ray(tip,view.StaffTail,.019f,.002f,Milk,.73f*sweep,0);
                }
                Glow(tip,.16f,ink,.84f*strength);
            }
            else if(alpha>.01f)
                Ray(point,view.StrikeTail,action==CombatAction.Kick?.046f:.028f,.004f,Milk,.48f*alpha,0);
            view.StrikeTail=Vector3.Lerp(view.StrikeTail,point,1-Exp(-Max(0,dt)*1.56f));
            view.StaffTail=Vector3.Lerp(view.StaffTail,tip,1-Exp(-Max(0,dt)*1.18f));
            view.LastStrikeDraw=now;
        }

        private void DrawExchanges()
        {
            for(int i=exchanges.Count-1;i>=0;i--)
            {
                var hit=exchanges[i];
                float age=now-hit.Contact;
                if(age>5.8f) {exchanges.RemoveAt(i);continue;}
                bool visible=hit.Source && hit.Source.OnIsland && !hit.Actor.IsInsideHut &&
                    (!hit.Actor.IsInvisible || hit.Actor.Tribe==sim.Viewer);
                bool opponent=hit.Target && hit.Target.OnIsland && !hit.Other.IsInsideHut &&
                    (!hit.Other.IsInvisible || hit.Other.Tribe==sim.Viewer);
                bool foot=hit.Action==CombatAction.Kick && hit.Actor.Role!=UnitRole.Shaman;
                Vector3 point=visible ? hit.Source.ContactPoint(hit.Action) :
                    Ground(hit.Actor.X,hit.Actor.Z)+Y*.36f;
                float size=Lerp(.21f,.392f,Clamp01(hit.Damage/280f));
                if(age>=0 && !hit.Sounded)
                {
                    hit.Sounded=true;
                    if(!clatter)TryGetComponent(out clatter);
                    if(clatter)clatter.StrikeSound(hit.Actor,hit.Other,hit.Action);
                    if(hit.Damage>0)Bruise(hit.Other,hit.Contact,.45f+size*.39f);
                    if(hit.Counter>0)Bruise(hit.Actor,hit.Contact,.27f);
                    if(opponent)
                    {
                        var centre=hit.Target.GroundPosition+Y*(hit.Other.Role==UnitRole.Shaman?.395f:.35f);
                        if(foot) centre-=Y*.053f;
                        // Cap at the near edge of the target if the attacker
                        // has been interrupted or knocked off their feet.
                        var normal=Vector3.ClampMagnitude(point-centre,.084f);
                        hit.Point=centre+normal;
                    }
                    else hit.Point=point;
                }
                exchanges[i]=hit;
                if(age<0 || age>4.75f || !visible && !opponent)continue;
                var p=hit.Point;
                p.x=WorldMap.Near(p.x,game.Rig.Focus.x);
                p.z=WorldMap.Near(p.z,game.Rig.Focus.y);
                if(!InView(p,.14f))continue;
                bool opening=hit.Damage==0;
                if(opening)Dust(Project(p),age,(int)hit.Start,.46f,false);
                float weight=Fade(age/(opening?1.74f:2.76f));
                float alpha=opening?.57f:1f;
                Glow(p,size*1.23f,Sun,weight*.92f*alpha,0,.34f);
                Star(p,size*weight,Milk,weight*1.29f*alpha,.65f+(int)hit.Start);
                if(!opening)
                    Burst(p,age*1.84f,(int)hit.Start,Sun,Milk,size*.71f,foot?6:4);
            }
        }
    }
}
