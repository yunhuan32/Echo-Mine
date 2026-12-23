using System;
using System.Collections.Generic;
using UnityEngine;
using V=UnityEngine.Vector2;
using static UnityEngine.Mathf;

[Serializable] public sealed class Fort {
    public int kind,team,lane,index;
    public V pos;
    public float hp,maxHp=1000;
    public int nextShot; public int interval=>kind==0?48:90; public V beam;
    public int pressureTicks,unpressuredTicks,lockId=-1,lockStart,lastShot=-100,alarmEnd;
    public bool lockScout;
    public int sight=>kind==0?750:650;
    public const int TowerRange=500, GuardRange=300;
    public int range=>kind==2?GuardRange:TowerRange;
    public bool alive=>hp>0;
}
[Serializable] public sealed class FieldEffect {
    public int kind,team,until,next,owner;
    public V pos,size,dir;
    public float hp=200;
}
public sealed partial class PvpRun {
    public const int CentralCaptureSeconds=20, CentralGrenadeDropLimit=3;
    public readonly float MapScale;
    V MapPoint(float x,float y)=>new V(x*MapScale,y*MapScale);
    public V[] Crystals;
    public struct Route {
        public V start,end;
        public int team;
        public float radius;
        public Route(V a,V b,int owner,float width){start=a;end=b;team=owner;radius=width;}
        public bool Contains(V p){
            V axis=end-start;
            return (p-start-axis*Clamp01(V.Dot(p-start,axis)/axis.sqrMagnitude)).sqrMagnitude<=radius*radius;
        }
    }
    public readonly List<Route> routes=new List<Route>();
    public readonly List<Route> launchers=new List<Route>();
    public const int FlightTicks=36;
    void SetupRoutes(){
        if(smallMap)return;
        for(int team=0;team<2;team++){
            int home=team*8,dir=team==0?1:-1;
            for(int lane=0;lane<2;lane++)for(int i=0;i<3;i++)
                routes.Add(new Route(LanePoint(lane,home+i*dir),LanePoint(lane,home+(i+1)*dir),team,104));
            V a=LanePoint(1,home+3*dir),b=LanePoint(1,4);
            V pad=V.Lerp(a,b,.35f);
            launchers.Add(new Route(pad,pad+(b-a).normalized*900,-1,44));
        }
        foreach(int y in new[]{1594,2406})routes.Add(new Route(MapPoint(2300,y),MapPoint(4100,y),-1,72));
        // Keep a walkable centerline through each rail and a clear launch corridor.
        var cover=new List<Rect>(mapWalls);
        void Clear(Route route,float margin){
            cover.RemoveAll(w=>SegmentHitsRect(route.start,route.end,new Rect(w.x-margin,w.y-margin,w.width+2*margin,w.height+2*margin)));
        }
        foreach(var route in routes)Clear(route,route.team<0?72:28);
        foreach(var route in launchers)Clear(route,62);
        mapWalls=cover.ToArray();
    }
    public float TravelSpeed(PvpPlayer p){
        foreach(var route in routes){
            if((route.team<0||route.team==p.team&&OutOfCombat(p))&&route.Contains(p.pos))return route.team<0?1.5f:2;
        }
        return 1;
    }
    bool Launch(PvpPlayer p,V move){
        if(p.launchEnd==0&&p.medEnd==0&&ticks>=p.launchReady){
            foreach(var pad in launchers){
                V axis=pad.end-pad.start;
                if((p.pos-pad.start).sqrMagnitude>pad.radius*pad.radius||V.Dot(axis,move)<=0)continue;
                p.launchStart=p.pos;p.launchTarget=p.pos+axis;
                p.launchEnd=ticks+FlightTicks;p.launchReady=ticks+3*Hz;
                p.dashLeft=p.scopeTime=0;p.scoped=false;
                break;
            }
        }
        if(p.launchEnd==0)return false;
        V next=V.Lerp(p.launchStart,p.launchTarget,1-(p.launchEnd-ticks)/(float)FlightTicks);
        if(Solid(next)||HalfWallBlocksShot(p.pos,next))p.launchEnd=0;
        else{p.pos=next;if(ticks>=p.launchEnd)p.launchEnd=0;}
        p.moving=true;
        return true;
    }
    public V[] mapMines;
    public Rect[] mapWalls;
    public Rect[] mapGrass;
    public const int Lanes=2,Tiers=3,TowerCount=2*Lanes*Tiers,Core=TowerCount,Guard=Core+2;
    // Twelve ordinary mines are interspersed through mirrored outer and central jungle pockets.
    // Index 4 remains the central objective for existing UI and snapshot compatibility.
    public static readonly V[] Mines=BuildMines(4.25f);
    static V[] BuildMines(float MapScale){
        var points=new V[13];
        void Quartet(int i,int x,int y){
            points[i]=new V(x*MapScale,y*MapScale);points[i+1]=new V((6400-x)*MapScale,y*MapScale);
            points[i+2]=new V(x*MapScale,(4000-y)*MapScale);points[i+3]=new V((6400-x)*MapScale,(4000-y)*MapScale);
        }
        Quartet(0,1400,1740);
        points[4]=new V(3200*MapScale,2000*MapScale);
        Quartet(5,2480,1340);
        Quartet(9,2890,1810);
        return points;
    }
    // Paths, strategic map and hit geometry share these exact control points.
    public V LanePoint(int lane,int node){
        int i=Min(node,8-node);
        V p=i==0?new V(360,2000):i==1?new V(1060,1610):i==2?new V(1810,1190):i==3?new V(2550,780):new V(3200,510);
        p=MapPoint(p.x,p.y);
        return new V(node>4?WorldW-p.x:p.x,lane==1?WorldH-p.y:p.y);
    }
    public static readonly Rect[] Walls=BuildCover(4.25f);
    static Rect[] BuildCover(float MapScale){
        var list=new List<Rect>();
        void Pair(int x,int y,int w,int h){
            V p=new V(x*MapScale,y*MapScale);float sw=w*MapScale,sh=h*MapScale;
            list.Add(new Rect(p.x,p.y,sw,sh));list.Add(new Rect(6400*MapScale-p.x-sw,p.y,sw,sh));
        }
        void JunglePair(int x,int y,int w,int h){
            Pair(x,y,w,h);Pair(x,4000-y-h,w,h);
        }
        void Centered(int x,int y,int w,int h){
            V p=new V(x*MapScale,y*MapScale);list.Add(new Rect(p.x,p.y,w*MapScale,h*MapScale));
        }
        // Upper lane: isolated flanking cover, uninterrupted long diagonal sightlines.
        Pair(870,1540,95,44);Pair(1390,1580,120,46);Pair(1610,1100,70,55);
        Pair(2050,1240,92,54);Pair(2300,700,116,51);Pair(2680,850,83,50);
        Pair(2840,460,66,80);Pair(3050,710,70,47);
        // Side jungle: split the base exit, then open onto the first two mines.
        Pair(760,1890,80,220);JunglePair(930,1770,145,54);JunglePair(1060,1910,70,57);
        JunglePair(1190,1580,65,136);JunglePair(1230,1830,138,48);
        JunglePair(1460,1500,145,55);JunglePair(1540,1720,54,150);
        Pair(1390,1965,155,70);Pair(1690,1910,100,180);
        // Stagger short ambush pockets and open crossings on the way to the central belt.
        JunglePair(1720,1370,70,165);JunglePair(1820,1610,120,52);
        JunglePair(1820,1750,54,100);JunglePair(1920,1820,88,51);
        JunglePair(1960,1330,80,96);JunglePair(2000,1515,52,125);
        Pair(2110,1920,180,160);JunglePair(2220,1610,65,175);
        JunglePair(2230,1130,71,209);JunglePair(2290,1450,125,55);
        // Central approaches: four mines in the long north/south arcs, four around the hub.
        JunglePair(2410,1110,193,58);JunglePair(2570,1310,65,161);
        JunglePair(2400,1620,175,60);JunglePair(2440,1770,57,100);
        JunglePair(2630,1730,65,185);Pair(2730,1960,113,80);
        JunglePair(2760,1000,105,60);JunglePair(2750,1190,57,147);
        JunglePair(2840,1370,150,56);JunglePair(2730,1540,73,88);
        JunglePair(2860,1620,125,51);JunglePair(2980,1780,52,118);
        JunglePair(3050,870,63,158);JunglePair(3020,1120,61,153);
        Centered(3120,1490,160,78);Centered(3120,2432,160,78);
        Centered(3100,1820,200,52);Centered(3100,2128,200,52);
        Pair(3010,1965,55,70);
        // Lower lane: alternate barricades on either shoulder with offset, traversable gates.
        Pair(790,2140,80,48);Pair(885,2400,60,90);Pair(958,2260,90,48);
        Pair(1125,2450,62,110);Pair(1285,2360,105,49);Pair(1260,2580,64,97);
        Pair(1360,2485,59,80);Pair(1450,2695,123,49);Pair(1500,2560,100,54);
        Pair(1600,2830,65,100);Pair(1660,2650,57,106);Pair(1740,2930,96,54);
        Pair(1870,2720,96,60);Pair(1910,2880,63,95);Pair(2025,2830,55,135);
        Pair(2050,3060,102,60);Pair(2140,2900,114,58);Pair(2240,3070,57,124);
        Pair(2320,2970,95,60);Pair(2370,3190,57,107);Pair(2450,3330,104,50);
        Pair(2460,3080,49,100);Pair(2590,3020,55,148);Pair(2620,3310,55,90);
        Pair(2700,3170,120,54);Pair(2770,3310,62,144);Pair(2860,3140,61,100);
        Pair(2875,3470,107,54);Pair(2930,3270,112,53);Pair(3020,3380,55,107);
        Pair(3060,3560,78,85);Centered(3130,3290,140,58);Centered(3140,3700,120,65);
        return list.ToArray();
    }
    public static Rect[] BuildGrass(float scale,bool small){
        var list=new List<Rect>();
        void Add(float x,float y,float w,float h){list.Add(new Rect(x*scale,y*scale,w*scale,h*scale));}
        void Pair(float x,float y,float w,float h){Add(x,y,w,h);Add(6400-x-w,y,w,h);}
        void MirrorY(float x,float y,float w,float h){Pair(x,y,w,h);Pair(x,4000-y-h,w,h);}
        if(small){
            Pair(1100,1640,180,90);MirrorY(1450,1810,170,85);Pair(2050,1350,210,90);MirrorY(2280,2560,190,82);
            Add(3000,1510,230,80);Add(3000,2410,230,80);
        }else{
            Pair(1050,1650,250,110);MirrorY(1320,1810,220,105);Pair(1720,1450,260,120);MirrorY(1940,2380,250,115);
            Pair(2280,1160,290,120);MirrorY(2360,2700,280,115);Pair(2750,1430,240,110);MirrorY(2860,2200,250,120);
            Add(3000,1470,360,120);Add(3000,2410,360,120);
        }
        return list.ToArray();
    }
    public static Rect[] BuildSmallCover(){
        const float s=1.35f;
        var list=new List<Rect>();
        void Add(float x,float y,float w,float h){list.Add(new Rect(x*s,y*s,w*s,h*s));}
        void Pair(float x,float y,float w,float h){Add(x,y,w,h);Add(6400-x-w,y,w,h);}
        void MirrorY(float x,float y,float w,float h){Pair(x,y,w,h);Pair(x,4000-y-h,w,h);}
        // 专用 1v1 小图：两条短路线，中部留出清晰的交战厅，矿区与出生点不被掩体封死。
        Pair(700,1580,150,54); Pair(1180,1450,120,52); Pair(1550,1190,130,54);
        Pair(2320,820,145,56); Pair(2750,580,110,52);
        MirrorY(900,1770,120,52); MirrorY(1250,1900,150,54);
        MirrorY(1640,1710,130,58); MirrorY(2040,1860,160,54);
        MirrorY(2400,1510,130,52); MirrorY(2700,1320,120,54);
        Add(2960,1450,180,58); Add(2960,2492,180,58);
        Add(3140,1780,170,48); Add(3140,2172,170,48);
        Pair(920,2180,150,54); Pair(1320,2320,120,52); Pair(1760,2600,130,54);
        Pair(2320,3120,145,56); Pair(2750,3370,110,52);
        return list.ToArray();
    }
    public Fort[] forts;
    public List<FieldEffect> effects=new List<FieldEffect>();
    public bool training,noCooldown;
    public bool Inside(V p,float r=0){
        return Abs(p.x-WorldW*.5f)*.625f+Abs(p.y-WorldH*.5f)+r*1.18f<=WorldH*.5f;
    }
    bool Solid(V p,float r=14){
        if(Blocked(p,r))return true;
        foreach(FieldEffect e in effects)if(e.kind==2&&e.hp>0){
            V d=p-e.pos,n=e.dir.sqrMagnitude<.01f?V.right:e.dir.normalized,t=V.Perpendicular(n);
            if(Abs(V.Dot(d,n))<12+r&&Abs(V.Dot(d,t))<e.size.x*.5f+r)return true;
        }
        return false;
    }
    void SetupForts(){
        forts=new Fort[Guard+mines.Length];
        for(int team=0;team<2;team++){
            for(int lane=0;lane<Lanes;lane++)for(int tier=0;tier<Tiers;tier++){
                forts[(team*Lanes+lane)*Tiers+tier]=new Fort{team=team,lane=lane,index=tier,
                    pos=LanePoint(lane,team==0?tier+1:7-tier),hp=1000};
            }
            forts[Core+team]=new Fort{kind=1,team=team,pos=Crystals[team],hp=3000,maxHp=3000};
        }
        for(int i=0;i<mines.Length;i++)forts[Guard+i]=new Fort{kind=2,team=-1,pos=mines[i].pos,maxHp=150};
    }
    public int Towers(int team,int lane){
        int n=0;
        for(int i=0;i<Tiers;i++)if(forts[(team*Lanes+lane)*Tiers+i].alive)n++;
        return n;
    }
    public bool Exposed(int team)=>Towers(team,0)==0||Towers(team,1)==0;
    public int MineBonus(PvpMine m)=>LargeEconomy?(m.big?2:1):m.bonus;
    public int Income(int team){int n=LargeEconomy?3:1;foreach(var m in mines)if(m.ownerTeam==team)n+=MineBonus(m);return n;}
    public int OwnedMine(PvpPlayer p){
        for(int i=0;i<mines.Length;i++){
            var m=mines[i];if(m.ownerTeam==p.team&&(p.pos-m.pos).sqrMagnitude<=m.radius*m.radius)return i;
        }
        return -1;
    }
    int centerReleasedAt=-1;

    void AwardCentralGrenade(int team){
        PvpPlayer carrier=null;
        int tied=0;
        foreach(var p in players){
            if(p.team!=team || p.dummy || !p.alive)continue;
            if(carrier==null || p.hp>carrier.hp){
                carrier=p;
                tied=1;
            }else if(p.hp==carrier.hp && rng.Next(++tied)==0){
                carrier=p;
            }
        }
        // A live participant completed the capture this tick.
        carrier.hasCentralGrenade=true;
        centralGrenadeDrops=0;
    }

    void ReleaseCentralGrenade(){
        var mine=CenterMine;
        mine.ownerTeam=mine.capturingTeam=-1;
        mine.capture=mine.progress=0;
        centerReleasedAt=ticks;
        centralGrenadeDrops=0;
        var guard=forts[Guard+CenterIndex];
        guard.hp=0;
        guard.team=-1;
        guard.nextShot=0;
    }

    void DropCentralGrenade(PvpPlayer p){
        if(!p.hasCentralGrenade)return;
        p.hasCentralGrenade=false;
        if(p.selectedItem==12)p.selectedItem=0;
        centralGrenadeDrops++;
        if(centralGrenadeDrops>=CentralGrenadeDropLimit)ReleaseCentralGrenade();
        else pickups.Add(new PvpPickup{pos=p.pos});
    }

    public void Disconnect(int slot){
        var p=players[slot];
        p.disconnected=true;
        p.scoutEnd=p.scanEnd=p.medEnd=0;
        DropCentralGrenade(p);
    }

    void UpdateMines(){
        for(int i=0;i<mines.Length;i++){
            var m=mines[i];
            if(m.big && (CenterLocked || ticks==centerReleasedAt))continue;
            int team=-1;bool contested=false;
            foreach(var p in players){
                if(!p.alive||p.dummy||(p.pos-m.pos).sqrMagnitude>m.radius*m.radius)continue;
                if(team>=0&&team!=p.team){contested=true;break;}
                team=p.team;
            }
            if(contested){m.idle=0;continue;}
            if(team<0){
                if(++m.idle>3*Hz&&m.progress>0)m.progress--;
                if(m.progress==0)m.capturingTeam=-1;
            }else{
                m.idle=0;
                if(team==m.ownerTeam||forts[Guard+i].alive&&forts[Guard+i].team!=team){
                    m.progress=0;m.capturingTeam=-1;
                }else if(team!=m.capturingTeam){m.progress=0;m.capturingTeam=team;}
            }
            int total=LargeEconomy?(m.big?15:5)*Hz:(m.big?CentralCaptureSeconds:4)*Hz;
            if(team>=0&&team==m.capturingTeam&&++m.progress>=total){
                m.ownerTeam=team;m.progress=0;m.capturingTeam=-1;
                if(m.big)AwardCentralGrenade(team);
                message=(team==0?"蓝方":"红方")+"占领"+(m.big?"中央大矿":"矿区")+"   +"+MineBonus(m)+" 金币 / 秒";
            }
            m.capture=m.progress/(float)total;
        }
    }
    public bool CanBuy(int id,int item){
        if(id<0||id>=players.Length)return false;
        var p=players[id];if(!p.alive)return false;
        if(item==20||item==21)return p.level<14&&(training||OwnedMine(p)>=0&&p.money>=UpgradePrice(p.level));
        int price=ItemPrice(item);
        if(price<=0||!CanShop(id)||(!training&&p.money<price))return false;
        if(item>=9&&item<=11)return p.visionCount<2&&(p.visionItem==0||p.visionItem==item);
        return p.Index(0)>=0&&p.Index(item)<0;
    }
    void PlaceWard(PvpPlayer p,V target){
        int item=p.visionItem;V delta=target-p.pos;
        if(p.visionCount<1||(item!=9&&item!=10))return;
        if(delta.magnitude>420)target=p.pos+delta.normalized*420;
        if(Solid(target,12)){message="放置位置被阻挡";return;}
        wards.Add(new PvpWard{pos=target,team=p.team,owner=p.id,kind=item,expiresAt=item==9?ticks+120*Hz:int.MaxValue,hp=item==10?120:150});
        p.RemoveVision();
    }
    void BuyItem(PvpPlayer p,int item){
        if(!CanBuy(p.id,item))return;
        if(item==20||item==21){
            int price=UpgradePrice(p.level);p.level++;if(item==20)p.maxHp+=4;else p.staminaMax+=.4f;
            if(!training)p.money-=price;
        }else{
            bool added=item>=9&&item<=11?p.AddVision(item):item!=7&&p.Add(item);
            if(!added)return;
            if(!training)p.money-=ItemPrice(item);
        }
        p.purchases++;
    }
    public static int UpgradePrice(int level){return level<3?100:level<6?200:level<9?300:level<12?400:500;}
    void UseItem(PvpPlayer p,PvpInput c,int item){
        switch(item){
            case 1:case 2:case 4:case 12:case 13:
                int selection=item==4?3:item;
                p.selectedItem=p.selectedItem==selection?0:selection;p.aimingGrenade=false;return;
            case 3:c.useShield=true;return;
            case 5:c.useDisarm=true;return;
            case 6:
                if(p.milkTime<=0)p.staminaMax++;
                p.stamina=Min(p.staminaMax,p.stamina+3);
                p.milkTime=10;break;
            case 14:
                if(p.hp<p.maxHp&&p.medEnd==0&&p.lastHit!=ticks){
                    p.medEnd=ticks+2*Hz;p.dashLeft=0;p.selectedItem=0;p.aimingGrenade=false;
                }
                return;
            case 8:
                int i=OwnedMine(p);if(i<0)return;
                Fort guard=forts[Guard+i];if(guard.alive)return;
                guard.hp=150;guard.team=p.team;guard.nextShot=0;break;
            default:return;
        }
        p.Remove(item);
    }
    public void Equip(PvpPlayer p,int gun){
        p.weaponId=Clamp(gun,0,Weapons.Length-1);p.magazine=Weapons[p.weaponId].magazineSize;
        p.scopeTime=p.reloadLeft=p.recoilAngle=p.fireCd=0;p.scoped=false;
    }
    bool HitBuilding(PvpBullet b,float amount){
        foreach(var e in effects)if(e.kind==2&&e.hp>0){
            V d=b.pos-e.pos;
            if(Abs(V.Dot(d,e.dir))<=15&&Abs(V.Dot(d,V.Perpendicular(e.dir)))<=83){e.hp-=amount;return true;}
        }
        foreach(var f in forts){
            float r=f.kind==1?48:f.kind==0?35:23;
            if(!f.alive||f.team==b.team||(b.pos-f.pos).sqrMagnitude>r*r)continue;
            DamageBuilding(f,amount,b.team,false);
            return true;
        }
        return false;
    }
    void DamageBuilding(Fort f,float amount,int team,bool grenade){
        if(f.kind==1&&!Exposed(f.team))return;
        if(f.kind==0&&!TowerCanBeDamaged(f)){message="必须先摧毁"+(f.lane==0?"上路":"下路")+"外侧防御塔";messageUntil=ticks+90;return;}
        if(f.kind==0){
            bool breached=f.pressureTicks>=BreachTicks;
            amount=grenade?(breached?400:100):(breached?amount*.35f:0);
            if(amount<=0)return;
        }
        if(f.kind==1){
            if(!UnderPressure(f))return;
            amount=grenade?400:amount*.60f;
            f.alarmEnd=ticks+150;
        }
        f.hp=Max(0,f.hp-amount);
        if(f.kind==0){
            towerAlertTeam=f.team;towerAlertLane=f.lane;towerAlertNumber=3-f.index;towerAlertUntil=ticks+150;
            // The tower alert is replicated independently and visible to both teams.
            message="";messageUntil=ticks;messageTeam=-1;
        }
        if(!f.alive){
            if(f.kind==1){ended=!training;winner=training?-1:team;message="水晶已摧毁";}
            else if(f.kind==0&&LargeEconomy){foreach(var player in players)if(player.team==team)player.Credit(150);}
            else if(f.kind==2)message="矿区守卫被摧毁";
        }
    }
    public Fort AlertTower(){
        if(towerAlertUntil<=ticks||towerAlertTeam<0||towerAlertTeam>1||towerAlertLane<0||
           towerAlertLane>=Lanes||towerAlertNumber<1||towerAlertNumber>Tiers)return null;
        return forts[(towerAlertTeam*Lanes+towerAlertLane)*Tiers+(Tiers-towerAlertNumber)];
    }
    bool TowerCanBeDamaged(Fort f){
        if(f.kind!=0)return true;
        for(int i=f.index+1;i<Tiers;i++)if(forts[(f.team*Lanes+f.lane)*Tiers+i].alive)return false;
        return true;
    }
    static bool ClipSegment(float p,float q,ref float t0,ref float t1){
        if(Abs(p)<.00001f)return q>=0;
        float t=q/p;
        if(p<0){if(t>t1)return false;if(t>t0)t0=t;}
        else{if(t<t0)return false;if(t<t1)t1=t;}
        return true;
    }
    bool SegmentHitsRect(V a,V b,Rect r){
        float t0=0,t1=1,dx=b.x-a.x,dy=b.y-a.y;
        r.xMin-=2;r.xMax+=2;r.yMin-=2;r.yMax+=2;
        return ClipSegment(-dx,a.x-r.xMin,ref t0,ref t1)&&ClipSegment(dx,r.xMax-a.x,ref t0,ref t1)&&ClipSegment(-dy,a.y-r.yMin,ref t0,ref t1)&&ClipSegment(dy,r.yMax-a.y,ref t0,ref t1);
    }
    bool HalfWallBlocksShot(V from,V to){
        foreach(FieldEffect e in effects){
            if(e.kind!=2||e.hp<=0||e.until<=ticks)continue;
            V d=e.dir.normalized,side=V.Perpendicular(d);
            V Local(V point)=>new V(V.Dot(point-e.pos,d),V.Dot(point-e.pos,side));
            if(SegmentHitsRect(Local(from),Local(to),new Rect(-12,-e.size.x*.5f,24,e.size.x)))return true;
        }
        return false;
    }
    public bool HasLineOfSight(V from,V to){
        float left=Min(from.x,to.x)-2,right=Max(from.x,to.x)+2,top=Min(from.y,to.y)-2,bottom=Max(from.y,to.y)+2;
        foreach(Rect r in mapWalls){
            if(r.xMin>right||r.xMax<left||r.yMin>bottom||r.yMax<top)continue;
            if(SegmentHitsRect(from,to,r))return false;
        }
        foreach(FieldEffect e in effects){
            if(e.hp<=0||e.until<=ticks)continue;
            if(e.kind==5){
                V line=to-from;
                float u=Clamp01(V.Dot(e.pos-from,line)/Max(.0001f,line.sqrMagnitude));
                if((from+line*u-e.pos).sqrMagnitude<=SmokeRadius*SmokeRadius)return false;
            }
        }
        return true;
    }
    public bool WardSeen(int team,PvpWard w){
        if(w==null||w.hp<=0||w.expiresAt<=ticks)return false;
        if(w.team==team)return true;
        if(w.kind==10&&Visible(team,w.pos))return true;
        foreach(var own in wards)if(own.hp>0&&own.team==team&&own.kind==10&&(own.pos-w.pos).sqrMagnitude<=300*300&&HasLineOfSight(own.pos,w.pos))return true;
        foreach(var p in players)if(p.team==team&&p.alive&&p.sweepEnd>ticks&&(p.pos-w.pos).sqrMagnitude<=700*700&&HasLineOfSight(p.pos,w.pos))return true;
        return false;
    }
    public const int BreachTicks=72, LockTicks=39;
    bool UnderPressure(Fort f){
        foreach(var p in players)
            if(p.alive&&!p.dummy&&p.team!=f.team&&(p.pos-f.pos).sqrMagnitude<=f.range*f.range)return true;
        return false;
    }
    void UpdateArmor(){
        foreach(var f in forts)if(f.kind==0&&f.alive){
            if(UnderPressure(f)){
                f.pressureTicks=Min(BreachTicks,f.pressureTicks+1);
                f.unpressuredTicks=0;
            }else if(f.pressureTicks<BreachTicks||++f.unpressuredTicks>=3*Hz){
                f.pressureTicks=f.unpressuredTicks=0;
            }
        }
    }
    bool CanTrack(Fort f,PvpPlayer p,bool scout){
        if(!p.alive||p.team==f.team||(scout&&p.scoutEnd<=ticks)||(f.kind==2&&Jammed(p)))return false;
        V pos=scout?p.scoutPos:p.pos;
        return (pos-f.pos).sqrMagnitude<=f.range*f.range&&HasLineOfSight(f.pos,pos)&&!HalfWallBlocksShot(f.pos,pos);
    }
    void TickForts(){
        foreach(var f in forts){
            if(!f.alive||f.kind==1)continue;
            bool tower=f.kind==0;
            if(!tower&&f.nextShot>ticks)continue;
            if(tower&&f.lockId>=0&&!CanTrack(f,players[f.lockId],f.lockScout)){
                f.lockId=-1;f.nextShot=0;
            }
            if(f.lockId<0){
                float best=float.PositiveInfinity;
                foreach(var p in players){
                    for(int i=0;i<2;i++){
                        bool scout=i==1;
                        if(!CanTrack(f,p,scout))continue;
                        float distance=((scout?p.scoutPos:p.pos)-f.pos).sqrMagnitude;
                        if(distance>=best)continue;
                        best=distance;f.lockId=p.id;f.lockScout=scout;
                    }
                }
                if(f.lockId<0)continue;
                if(tower){f.lockStart=ticks;f.nextShot=Max(ticks+LockTicks,f.lastShot+f.interval);}
            }
            if(f.nextShot>ticks)continue;
            var target=players[f.lockId];
            f.lastShot=ticks;f.nextShot=ticks+f.interval;f.beam=f.lockScout?target.scoutPos:target.pos;
            if(f.lockScout)BreakScout(target,-1);
            else Damage(target,tower?28:32,-1,f.pos-target.pos);
            if(!tower||f.lockScout||!target.alive)f.lockId=-1;
        }
    }
}
