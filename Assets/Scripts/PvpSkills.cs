using UnityEngine;
using V=UnityEngine.Vector2;
using static UnityEngine.Mathf;
public sealed partial class PvpRun {
    public const float ArrowSpeed=1800f, ArrowRadius=90f;
    public const int ArrowMarkTicks=5*Hz;

    void UpdateArrows(){
        float travel=ArrowSpeed*Step;
        for(int i=arrows.Count-1;i>=0;i--){
            var arrow=arrows[i];
            foreach(var enemy in players){
                int bit=1<<enemy.id;
                if(enemy.team==arrow.team || !enemy.alive || (arrow.hitMask&bit)!=0)continue;
                // Sweep this tick's segment. A single pass gives exactly one five-second mark.
                float along=V.Dot(enemy.pos-arrow.pos,arrow.dir);
                V closest=arrow.pos+arrow.dir*Clamp(along,0,travel);
                if((enemy.pos-closest).sqrMagnitude>ArrowRadius*ArrowRadius)continue;
                arrow.hitMask|=bit;
                TryMark(enemy,ArrowMarkTicks);
            }
            arrow.pos+=arrow.dir*travel;
            if(!Inside(arrow.pos))arrows.RemoveAt(i);
        }
    }

    public int SkillCooldown(int character)=>character==6?60*Hz:character==7?15*Hz:character==0?10*Hz:character==1?20*Hz:character==3?15*Hz:character==4?8*Hz:character==5?20*Hz:20*Hz;
    void Cast(PvpPlayer p,int target){
        if(p.characterId==2||(!noCooldown&&p.readyAt>ticks))return;
        if(p.characterId==7&&(target<0||target>=players.Length||players[target].team==p.team||!players[target].alive))return;
        p.readyAt=noCooldown?ticks:ticks+SkillCooldown(p.characterId);
        V aim=(p.aim-p.pos).normalized;if(aim.sqrMagnitude<.01f)aim=p.team==Blue?V.right:V.left;
        switch(p.characterId){
            case 0:
                foreach(var other in players)if(other.alive){
                    V offset=other.pos-p.pos-aim*120;
                    if(Abs(V.Dot(offset,aim))<26&&Abs(V.Dot(offset,V.Perpendicular(aim)))<94){p.readyAt=ticks;return;}
                }
                int owned=0;FieldEffect oldest=null;
                foreach(var wall in effects)if(wall.kind==2&&wall.owner==p.id){owned++;if(oldest==null||wall.until<oldest.until)oldest=wall;}
                if(owned>=2&&oldest!=null)effects.Remove(oldest);
                effects.Add(new FieldEffect{kind=2,team=p.team,owner=p.id,pos=p.pos+aim*120,dir=aim,size=new V(160,0),hp=200,until=int.MaxValue});break;
            case 1: p.throwAnim=PvpCharacterArt.ThrowDuration;p.throwsMade++;grenades.Add(new PvpGrenade{from=p.pos,to=p.pos+V.ClampMagnitude(p.aim-p.pos,560),pos=p.pos,owner=p.id,team=p.team,kind=3,total=.55f,ttl=.55f});break;
            case 3:p.screenEnd=ticks+6*Hz;p.markEnd=0;break;
            case 4:p.lastAttack=ticks;p.woundEnd=ticks+5*Hz;break;
            case 5:
                arrows.Add(new PvpArrow{team=p.team,pos=p.pos,dir=aim});
                break;
            case 6:p.scanEnd=ticks+6*Hz;break;
            case 7:TryMark(players[target],6*Hz);break;
            case 8:
                p.scoutPos=p.pos;p.scoutEnd=ticks+7*Hz;p.scopeTime=p.dashLeft=0;p.scoped=false;
                p.selectedItem=0;p.aimingGrenade=false;p.throwAnim=0;break;
        }
    }
    void TickEffects(){
        for(int i=effects.Count-1;i>=0;i--){
            var e=effects[i];
            if(e.kind==1&&ticks>=e.next){
                foreach(var p in players)if(p.team==e.team&&p.alive&&ticks>=p.nextHeal&&(p.pos-e.pos).sqrMagnitude<=180*180){
                    p.hp=Min(p.maxHp,p.hp+p.maxHp*.05f);p.nextHeal=ticks+Hz;
                }
                e.next+=Hz;
            }
            if(e.hp<=0||ticks>=e.until)effects.RemoveAt(i);
        }
        foreach(var p in players)if(p.bleedEnd>=ticks&&ticks>=p.bleedNext){
            Damage(p,p.bleedDamage,p.bleedBy,V.zero);p.bleedNext+=30;
        }
    }
    public static float Sight(PvpPlayer p)=>p.scoped?(p.weaponId==2?1100:720):500;
    public bool Jammed(PvpPlayer p)=>p!=null&&p.screenEnd>ticks;
    bool DirectPlayerSight(int team,V pos){
        foreach(var p in players)if(p.team==team&&p.alive&&(pos-p.pos).sqrMagnitude<=Sight(p)*Sight(p)&&HasLineOfSight(p.pos,pos))return true;
        return false;
    }
    bool FortSight(int team,V pos,bool towersOnly=false){
        foreach(var f in forts)
            if((f.kind==0||(!towersOnly&&f.kind==2))&&f.team==team&&f.alive&&
                (pos-f.pos).sqrMagnitude<=f.sight*f.sight&&HasLineOfSight(f.pos,pos))return true;
        return false;
    }
    public bool Visible(int team,V pos){
        if(DirectPlayerSight(team,pos))return true;
        foreach(var p in players)if(p.team==team&&p.alive&&p.scoutEnd>ticks&&(pos-p.scoutPos).sqrMagnitude<=500*500&&HasLineOfSight(p.scoutPos,pos))return true;
        if(FortSight(team,pos))return true;
        foreach(var w in wards)if(w.team==team&&w.hp>0&&w.expiresAt>ticks&&(pos-w.pos).sqrMagnitude<=450*450&&HasLineOfSight(w.pos,pos))return true;
        return false;
    }
    bool HiddenInGrass(int team,PvpPlayer target){
        if(target.grassRevealEnd>ticks)return false;
        foreach(var grass in mapGrass)if(grass.Contains(target.pos)){
            foreach(var p in players)if(p.alive&&p.team==team){
                if(grass.Contains(p.pos)&&(p.pos-target.pos).sqrMagnitude<=Sight(p)*Sight(p)&&HasLineOfSight(p.pos,target.pos))return false;
                if(!Jammed(target)&&p.scoutEnd>ticks&&grass.Contains(p.scoutPos)&&(p.scoutPos-target.pos).sqrMagnitude<=500*500&&HasLineOfSight(p.scoutPos,target.pos))return false;
            }
            if(!Jammed(target))foreach(var w in wards)
                if(w.team==team&&w.hp>0&&w.expiresAt>ticks&&grass.Contains(w.pos)&&(w.pos-target.pos).sqrMagnitude<=450*450&&HasLineOfSight(w.pos,target.pos))return false;
            return true;
        }
        return false;
    }
    public bool Glint(PvpPlayer viewer,PvpPlayer sniper){
        V axis=viewer.pos-sniper.pos;
        return viewer.alive&&sniper.alive&&viewer.team!=sniper.team&&sniper.weaponId==2&&sniper.scoped&&sniper.scopeTime>=.25f
            &&axis.sqrMagnitude<=1100*1100&&V.Dot(axis.normalized,(sniper.aim-sniper.pos).normalized)>.94f
            &&!HiddenInGrass(viewer.team,sniper)&&HasLineOfSight(viewer.pos,sniper.pos);
    }
    public bool PlayerVisible(int team,PvpPlayer target){
        if(target==null||!target.alive)return false;
        if(target.team==team)return true;
        if(HiddenInGrass(team,target))return false;
        if(!Jammed(target))return Visible(team,target.pos);
        return DirectPlayerSight(team,target.pos)||FortSight(team,target.pos,true);
    }
    public bool RadarVisible(int team,PvpPlayer target){
        if(target==null||!target.alive)return false;
        if(target.team==team)return true;
        if(Jammed(target))return !HiddenInGrass(team,target)&&DirectPlayerSight(team,target.pos);
        return Marked(team,target)||target.shotRevealEnd>ticks||PlayerVisible(team,target);
    }
    bool TryMark(PvpPlayer target,int duration){
        if(!target.alive||Jammed(target))return false;
        target.markEnd=Max(target.markEnd,ticks+duration);
        return true;
    }
    public bool Marked(int team,PvpPlayer enemy){
        if(enemy.team==team||!enemy.alive||Jammed(enemy))return false;
        if(enemy.markEnd>ticks)return true;
        foreach(var p in players)if(p.team==team&&p.scanEnd>ticks)return true;
        return false;
    }
    public void PlaceDummy(V pos){
        if(!training||Solid(pos,16))return;
        var d=players[1];d.pos=pos;d.hp=100;d.lastDamage=0;d.bleedEnd=d.markEnd=0;
    }
}
