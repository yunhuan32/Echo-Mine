using System;
using System.Collections.Generic;
using UnityEngine;
using V = UnityEngine.Vector2;
using static UnityEngine.Mathf;

public enum PvpShopItem { Flash=1, Fire=2, Shield=3, Blink=4, Disarm=5, Milk=6, Guard=8, StealthWard=9, ControlWard=10, Scanner=11, Smoke=13, Medkit=14 }

[Serializable]
public sealed class PvpWeaponDef {
    public int id;
    public string name;
    public int magazineSize;
    public float reloadSeconds, fireInterval, damage;
    public int pellets;
    public float pelletSpreadDeg, hipSpreadDeg, scopeSpreadDeg, bulletSpeed;
    public float recoilKickDeg, maxRecoilDeg, recoilRecoverDelay, recoilRecoverDegPerSec;
    public float fireShakePower, fireShakeDuration;
    
}

[Serializable]
public sealed class PvpPlayer {
    public int id, team, characterId;
    public string playerName;
    public bool moving, firing;
    public float throwAnim;
    // Monotonic per match: even a purchase and use between two snapshots can be heard.
    public int throwsMade,blinksMade,purchases,flashBursts;
    public V flashOrigin;
    public V pos, aim;
    public float hp=100, maxHp=100, money=20, fireCd, respawn, invulnerable, blind, disarmed, shieldTime, burnCd, burnTime, hitFlash;
    public float stamina=5,staminaMax=5,milkTime;
    public int assists, earned, kills, deaths, streak, lastKillTick=-10000;
    public int[] bag=new int[5];
    public int visionItem,visionCount;
    public int capacity=>characterId==2?5:4;
    public int carried=>Array.FindAll(bag,x=>x!=0).Length;
    public int Index(int item)=>Array.IndexOf(bag,item,0,capacity);
    public bool Add(int item){
        int slot=Index(0);
        if(slot<0||Index(item)>=0||item<1||item>14||item==7||item==9||item==10||item==11||item==12)return false;
        bag[slot]=item;return true;
    }
    public void Remove(int item){
        int i=Index(item);if(i>=0)bag[i]=0;
        if(item!=3&&selectedItem==(item==4?3:item)){selectedItem=0;aimingGrenade=false;}
    }
    public bool AddVision(int item){if(item<9||item>11||visionCount>=2||visionItem!=0&&visionItem!=item)return false;visionItem=item;visionCount++;return true;}
    public void RemoveVision(){if(visionCount>0&&--visionCount==0)visionItem=0;}
    void SetItem(int item,int n){if(n>0)Add(item);else Remove(item);}
    public int flashItems{get=>Index(1)>=0?1:0;set=>SetItem(1,value);}
    public int fireItems{get=>Index(2)>=0?1:0;set=>SetItem(2,value);}
    public int shieldItems{get=>Index(3)>=0?1:0;set=>SetItem(3,value);}
    public int blinkItems{get=>Index(4)>=0?1:0;set=>SetItem(4,value);}
    public int disarmItems{get=>Index(5)>=0?1:0;set=>SetItem(5,value);}
    public int level,readyAt,scoutEnd,screenEnd,scanEnd,markEnd,woundEnd,bleedEnd,bleedNext,bleedBy,shots,lastGun,sweepEnd,towerAlertUntil,towerAlertLane,shotRevealEnd,grassRevealEnd,dashFailUntil;
    public bool changedGun,dummy,scoped,scoutMoving,hasCentralGrenade,disconnected;
    public V scoutPos;
    public void Credit(int value){money+=value;earned+=value;}
    public float bleedDamage,lastDamage;
    public int lastHit,lastAttack,medEnd,nextHeal,launchEnd,launchReady;
    public V launchStart,launchTarget;
    public int selectedItem, weaponId;
    public bool aimingGrenade,waitRelease;
    public int magazine=PvpRun.Weapons[0].magazineSize;
    public float reloadLeft, recoilAngle, recoilIdle, hitDirTime, dashLeft,scopeTime;
    public V hitFrom, dashDir;
    public float disarmShow;
    public bool alive=>!disconnected&&respawn<=0&&hp>0;

    public PvpPlayer(){}
    public PvpPlayer(int id,int team,string name,V spawn){this.id=id;this.team=team;playerName=name;pos=spawn;aim=spawn+(team==0?V.right:V.left);}
}

[Serializable] public sealed class PvpBullet {public V pos,vel,origin;public int owner,team,weaponId,shot;public float damage,ttl,bleed;}
[Serializable] public sealed class PvpGrenade {public V from,to,pos;public int owner,team,kind;public float ttl,total;}
[Serializable] public sealed class PvpArrow {
    public V pos,dir;
    public int team,hitMask;
}
[Serializable] public sealed class PvpFlame {public V pos;public float ttl,radius;public int owner,team;}
[Serializable] public sealed class PvpWard {public V pos;public int owner,team,kind,expiresAt;public float hp=150;}
[Serializable] public sealed class PvpPickup {public V pos;}
[Serializable] public sealed class PvpMine {public V pos;public int ownerTeam=-1,capturingTeam=-1;public float capture; public bool big;public int progress,idle;public float radius=>big?160:100;public int bonus=>big?5:3;}

[Serializable] public sealed class PvpInput {
    public int useSlot,useId,swapId,swapA,swapB,skillId,target,visionUseId;
    public bool cast,swap,scope;
    public V move,aim;
    public bool fireHeld,dash,mousePressed,mouseReleased,useShield,useDisarm,selectChanged,reload,useVision;
    public int selectedItem;
    public int mousePressId,mouseReleaseId,shieldId,disarmId,selectId,buyItemId,buyItem,reloadId;
    public PvpInput Copy(){return (PvpInput)MemberwiseClone();}
    public void ClearActions(){mousePressed=mouseReleased=useShield=useDisarm=selectChanged=reload=useVision=false;buyItem=0;}
}

[Serializable] public sealed class PvpSnapshot {
    public PvpPlayer[] players;
    public PvpBullet[] bullets;
    public PvpGrenade[] grenades;
    public PvpArrow[] arrows;
    public PvpFlame[] flames;
    public PvpWard[] wards;
    public PvpPickup[] pickups;
    public PvpMine[] mines;
    public int centralGrenadeDrops;
    public Fort[] forts;
    public FieldEffect[] effects;
    public int ticks,scoreBlue,scoreRed,winner=-1,playerCount;
    public bool ended;
    public string message;
    public int messageTeam=-1,messageUntil;
    public int towerAlertTeam=-1,towerAlertLane=-1,towerAlertNumber,towerAlertUntil;
}

/// <summary>Authoritative, fixed-step siege arena simulation.</summary>
public sealed partial class PvpRun {
    public const int Hz=60, MaxPlayers=10;
    public const int GrenadeSlot=6, CenterIndex=4;
    public PvpMine CenterMine=>mines[CenterIndex];
    public bool CenterLocked=>CenterMine.ownerTeam>=0;
    public const int GrenadeRange=420, BlastRadius=100, SmokeRadius=160, SmokeTicks=8*Hz;
    readonly int[,] assistUntil=new int[MaxPlayers,MaxPlayers];
    public const float Step=1f/Hz;
    public float WorldW=>6400*MapScale; public float WorldH=>4000*MapScale;
    public const float HitDirectionSeconds=.9f;
    public const float DisarmRadius=120f, DisarmSeconds=1.8f, DisarmFlashSeconds=.8f;
    public const float HitFlashSeconds=.16f, HitFlashAlphaPerSecond=300f;
    public const float MoveSpeed=220f, DashDuration=.18f, DashDistance=110f, DashSpeed=DashDistance/DashDuration;
    public const int Blue=0, Red=1;
    public int GunPrice=>LargeEconomy?150:40;
    public const float ShieldDuration=2f, FlashRadius=350f, FlashMaxDuration=2.5f;
    public static readonly PvpWeaponDef[] Weapons={
        new PvpWeaponDef{ id=0, name="步枪", magazineSize=30, reloadSeconds=1.5f, fireInterval=.18f, damage=16f, pellets=1, pelletSpreadDeg=0f, hipSpreadDeg=4f, scopeSpreadDeg=1.8f, bulletSpeed=1050f,
            recoilKickDeg=1.25f, maxRecoilDeg=4f, recoilRecoverDelay=.35f, recoilRecoverDegPerSec=12f, fireShakePower=2.2f, fireShakeDuration=.10f },
        new PvpWeaponDef{ id=1, name="霰弹枪", magazineSize=6, reloadSeconds=2.2f, fireInterval=.85f, pellets=8,pelletSpreadDeg=2.4f,hipSpreadDeg=0f,scopeSpreadDeg=0f,bulletSpeed=780f,
            recoilKickDeg=2.1f,maxRecoilDeg=5f,recoilRecoverDelay=.42f,recoilRecoverDegPerSec=9f,fireShakePower=5.8f,fireShakeDuration=.24f },
        new PvpWeaponDef{ id=2, name="狙击枪", magazineSize=1, reloadSeconds=2.5f, fireInterval=.35f, damage=96f, pellets=1, pelletSpreadDeg=0f, hipSpreadDeg=8f, scopeSpreadDeg=0f,bulletSpeed=1750f,
            recoilKickDeg=3.5f,maxRecoilDeg=5f,recoilRecoverDelay=.55f,recoilRecoverDegPerSec=6f,fireShakePower=7.5f,fireShakeDuration=.31f }
    };
    public static PvpWeaponDef WeaponOf(PvpPlayer p){int id=p!=null?p.weaponId:0;return Weapons[id>=0&&id<Weapons.Length?id:0];}
    public PvpPlayer[] players;
    public List<PvpBullet> bullets=new List<PvpBullet>();
    public List<PvpGrenade> grenades=new List<PvpGrenade>();
    public List<PvpArrow> arrows=new List<PvpArrow>();
    public List<PvpFlame> flames=new List<PvpFlame>();
    public List<PvpWard> wards=new List<PvpWard>();
    public List<PvpPickup> pickups=new List<PvpPickup>();
    public PvpMine[] mines;
    public int centralGrenadeDrops;
    public int ticks,scoreBlue,scoreRed,winner=-1,playerCount=4;
    public bool ended;
    public string message="";
    public int messageTeam=-1,messageUntil;
    public int towerAlertTeam=-1,towerAlertLane=-1,towerAlertNumber,towerAlertUntil;
    public bool smallMap;
    public System.Random rng=new System.Random(); // host-only randomness (recoil); never serialized

    V[] BuildSmallMines()=>new[]{MapPoint(1850,1650),MapPoint(4550,1650),MapPoint(1850,2350),MapPoint(4550,2350),MapPoint(3200,2000)};
    public float time=>ticks*Step;

    public static int Size(int n)=>n==2||n==8||n==10?n:4;
    public PvpRun(int count,string[] names,int[] characters=null,int[] guns=null,bool useSmallMap=false){
        training=count==1;smallMap=useSmallMap&&!training;
        MapScale=smallMap?1.35f:count==4?2.75f:4.25f;
        Crystals=new[]{MapPoint(360,2000),MapPoint(6040,2000)};
        mapMines=smallMap?BuildSmallMines():BuildMines(MapScale);
        mapWalls=smallMap?BuildSmallCover():BuildCover(MapScale);
        mapGrass=BuildGrass(MapScale,smallMap);
        mines=new PvpMine[mapMines.Length];
        playerCount=training?2:Size(count);
        players=new PvpPlayer[playerCount];
        for(int i=0;i<playerCount;i++){
            var p=players[i]=new PvpPlayer(i,i<playerCount/2?Blue:Red,names!=null&&i<names.Length&&!String.IsNullOrWhiteSpace(names[i])?names[i]:"玩家"+(i+1),Spawn(i,playerCount));
            if(LargeEconomy)p.money=300;
            p.earned=(int)p.money;
            p.characterId=characters!=null&&i<characters.Length?Clamp(characters[i],0,8):8;
            Equip(p,guns!=null&&i<guns.Length?guns[i]:0);
        }
        if(training){players[1].dummy=true;players[1].hp=0;players[1].playerName="训练假人";}
        for(int i=0;i<mapMines.Length;i++)mines[i]=new PvpMine{pos=mapMines[i],big=i==CenterIndex};
        SetupForts();SetupRoutes();
    }
    public V Spawn(int id,int count=4){
        int n=Max(1,count/2);
        return Crystals[id<n?Blue:Red]+new V(id<n?120:-120,(id%n-(n-1)*.5f)*66);
    }
    public V Camera(V player){return new V(Clamp(player.x-640,0,WorldW-1280),Clamp(player.y-360,0,WorldH-720));}
    public bool Blocked(V p,float r=14){
        if(!Inside(p,r))return true;
        foreach(Rect b in mapWalls)if(p.x>b.xMin-r&&p.x<b.xMax+r&&p.y>b.yMin-r&&p.y<b.yMax+r)return true;
        return false;
    }
    V Move(V p,V delta,float r=14){V q=new V(p.x+delta.x,p.y);if(!Solid(q,r))p=q;q=new V(p.x,p.y+delta.y);return Solid(q,r)?p:q;}
    public bool CanShop(int id){
        PvpPlayer p=players[id];
        if(training)return true;
        if((p.pos-Crystals[p.team]).sqrMagnitude<205*205)return true;
        foreach(PvpMine m in mines)if(m.ownerTeam==p.team&&(p.pos-m.pos).sqrMagnitude<m.radius*m.radius)return true;
        return false;
    }
    // IDs are stable across the shop, network and inventory. 7 is retired.
    static readonly int[] squadPrices={0,350,250,300,800,350,200,0,350,100,150,100,0,300,200};
    static readonly int[] smallPrices={0,15,15,20,60,30,10,0,10};
    public bool LargeEconomy=>playerCount==8||playerCount==10;
    public int ItemPrice(int item){
        var prices=LargeEconomy||training?squadPrices:smallPrices;
        if(item<1||item>=prices.Length)return 0;
        return playerCount==8?prices[item]*4/5:prices[item];
    }
    static bool CanSelect(PvpPlayer p,int item)=>item==1?p.flashItems>0:item==2?p.fireItems>0:item==3?p.blinkItems>0:item==12?p.hasCentralGrenade:false;

    public void Tick(PvpInput[] controls){
        if(ended)return;
        ticks++;
        if(ticks%Hz==0)foreach(var unit in players)if(!training)unit.Credit(Income(unit.team));
        TickEffects();
        for(int i=0;i<players.Length;i++){
            PvpPlayer p=players[i];PvpInput c=controls!=null&&i<controls.Length?controls[i]:null;if(c==null)c=new PvpInput();
            V tickStartPos=p.pos;p.moving=false;p.firing=false;p.throwAnim=Max(0f,p.throwAnim-Step);
            p.invulnerable=Max(0,p.invulnerable-Step);
            p.staminaMax=Max(5,p.staminaMax);
            if(p.milkTime>0){p.milkTime=Max(0,p.milkTime-Step);if(p.milkTime<.0001f)p.milkTime=0;if(p.milkTime<=0)p.staminaMax=Max(5,p.staminaMax-1);}
            p.stamina=Min(p.staminaMax,p.stamina+Step*(p.milkTime>0?1.3f:1));p.blind=Max(0,p.blind-Step);p.disarmed=Max(0,p.disarmed-Step);
            p.shieldTime=Max(0,p.shieldTime-Step);p.burnCd=Max(0,p.burnCd-Step);p.burnTime=Max(0,p.burnTime-Step);
            if(p.shieldTime>0){p.blind=0;p.disarmed=0;p.burnTime=0;p.burnCd=0;}
            p.hitFlash=Max(0,p.hitFlash-Step);p.fireCd=p.fireCd>0?p.fireCd-Step:0;
            p.hitDirTime=Max(0,p.hitDirTime-Step);
            p.disarmShow=Max(0,p.disarmShow-Step);
            if(p.dummy||p.disconnected)continue;
            if(!p.alive&&p.respawn>0&&c.buyItem>=31&&c.buyItem<=33&&!p.changedGun&&p.money>=GunPrice&&p.weaponId!=c.buyItem-31){
                Equip(p,c.buyItem-31);p.money-=GunPrice;p.changedGun=true;p.purchases++;
            }
            if(!p.alive){if(p.respawn>0){p.respawn=Max(0,p.respawn-Step);if(p.respawn<=.001f){p.respawn=0;p.hp=p.maxHp;p.pos=Spawn(p.id,playerCount);p.invulnerable=1.1f;p.aim=p.pos+(p.team==Blue?V.right:V.left);p.magazine=PvpRun.WeaponOf(p).magazineSize;p.reloadLeft=0;p.recoilAngle=0;p.recoilIdle=0;p.hitDirTime=0;p.disarmShow=0;p.selectedItem=0;p.aimingGrenade=false;p.throwAnim=0;p.moving=false;p.firing=false;p.dashLeft=0;p.dashDir=V.zero;}}continue;}
            p.aim=c.aim;
            if(Launch(p,c.move))continue;
            if(c.cast&&p.scoutEnd<=ticks&&p.medEnd==0)Cast(p,c.target);
            if(p.scoutEnd>ticks){
                V before=p.scoutPos;
                p.scoutPos=Move(before,V.ClampMagnitude(c.move,1)*MoveSpeed*Step);
                p.scoutMoving=(before-p.scoutPos).sqrMagnitude>.08f;
                p.waitRelease=c.fireHeld;
                continue;
            }
            p.scoped=c.scope&&(p.weaponId==0||p.weaponId==2);
            p.scopeTime=p.scoped?p.scopeTime+Step:0;
            if(pickups.Count>0 && (p.pos-pickups[0].pos).sqrMagnitude<=34*34){
                p.hasCentralGrenade=true;
                pickups.Clear();
            }
            if(c.useVision&&p.visionCount>0){
                if(p.visionItem==11){p.sweepEnd=ticks+8*Hz;p.RemoveVision();}
                else PlaceWard(p,c.aim);
            }
            if(c.swap&&c.swapA>=0&&c.swapB>=0&&c.swapA<p.capacity&&c.swapB<p.capacity){
                int a=p.bag[c.swapA];p.bag[c.swapA]=p.bag[c.swapB];p.bag[c.swapB]=a;
            }
            if(p.medEnd==0&&c.useSlot==GrenadeSlot && p.hasCentralGrenade)UseItem(p,c,12);
            else if(p.medEnd==0&&c.useSlot>0&&c.useSlot<=p.capacity)UseItem(p,c,p.bag[c.useSlot-1]);
            PvpWeaponDef w=PvpRun.WeaponOf(p);
            if(c.selectChanged&&p.medEnd==0){int want=c.selectedItem;p.selectedItem=CanSelect(p,want)?want:0;p.aimingGrenade=false;}
            if(c.reload&&!(p.weaponId==2&&p.reloadLeft>0)){
                if(p.reloadLeft>0&&p.magazine>0)p.reloadLeft=0;
                else if(p.reloadLeft==0&&p.magazine<w.magazineSize)p.reloadLeft=w.id==1?.7f:w.reloadSeconds;
            }
            if(p.reloadLeft>0){
                p.reloadLeft-=Step;
                if(p.reloadLeft<=.0001f){
                    p.magazine=w.id==1?p.magazine+1:w.magazineSize;
                    p.reloadLeft=p.magazine<w.magazineSize?.3f:0;
                }
            }
            p.recoilIdle+=Step;if(p.recoilIdle>=w.recoilRecoverDelay)p.recoilAngle=MoveTowards(p.recoilAngle,0f,w.recoilRecoverDegPerSec*Step);
            if(c.useShield&&p.shieldItems>0){p.aimingGrenade=false;p.shieldItems--;p.shieldTime=ShieldDuration;p.blind=0;p.disarmed=0;p.burnTime=0;p.burnCd=0;p.selectedItem=0;}
            if(c.useDisarm&&p.disarmItems>0){p.aimingGrenade=false;p.disarmItems--;p.lastAttack=ticks;p.selectedItem=0;p.disarmShow=DisarmFlashSeconds;foreach(PvpPlayer e in players)if(e.team!=p.team&&e.alive&&e.shieldTime<=0&&(e.pos-p.pos).sqrMagnitude<DisarmRadius*DisarmRadius)e.disarmed=DisarmSeconds;}
            if(c.buyItem>0)BuyItem(p,c.buyItem);
            // Scope wins even when a dash started on an earlier simulation tick.
            if(c.dash&&p.dashLeft<=0&&(p.stamina<1.99999f||p.medEnd>0||p.scoped&&p.weaponId==2))p.dashFailUntil=ticks+12;
            if(p.medEnd>0||p.scoped&&p.weaponId==2){p.dashLeft=0;p.dashDir=V.zero;}
            else if(c.dash&&(c.move.sqrMagnitude>.01f||(p.aim-p.pos).sqrMagnitude>.01f)&&p.stamina>=1.99999f&&p.dashLeft<=0){p.stamina=Max(0,p.stamina-2);p.dashDir=c.move.sqrMagnitude>.01f?c.move.normalized:(p.aim-p.pos).normalized;p.dashLeft=DashDuration;}
            bool dashing=p.dashLeft>0;
            if(dashing){float dashStep=Min(Step,p.dashLeft);p.pos=Move(p.pos,p.dashDir*DashSpeed*dashStep);p.dashLeft=Max(0,p.dashLeft-dashStep);if(p.dashLeft<=.0001f)p.dashLeft=0;}
            else{V move=V.ClampMagnitude(c.move,1);float scopeSpeed=p.weaponId==0?.75f:.6f;
                bool attacking=c.fireHeld&&p.selectedItem==0&&!p.waitRelease&&p.disarmed<=0&&p.medEnd==0&&p.fireCd<=.00001f&&p.magazine>0&&(p.reloadLeft<=0||w.id==1);
                float speed=(p.medEnd>0?.5f:1)*(p.scoped?scopeSpeed:1)*(attacking?1:TravelSpeed(p));
                p.pos=Move(p.pos,move*MoveSpeed*Step*speed);
            }
            bool usingItem=p.selectedItem!=0;
            if(!c.fireHeld)p.waitRelease=false;
            if(c.mousePressed&&p.medEnd==0){
                if(p.selectedItem==3){Blink(p,c.aim);p.waitRelease=true;}
                else if((p.selectedItem==12 && p.hasCentralGrenade) ||
                        (p.selectedItem==13 && p.Index(13)>=0)){
                    bool shell=p.selectedItem==12;
                    float flight=shell ? .42f : .82f;
                    V target=p.pos+V.ClampMagnitude(c.aim-p.pos,shell ? GrenadeRange : 560);
                    grenades.Add(new PvpGrenade{
                        from=p.pos,to=target,pos=p.pos,owner=p.id,team=p.team,
                        kind=shell ? 4 : 5,total=flight,ttl=flight
                    });
                    if(shell){
                        p.lastAttack=ticks;p.hasCentralGrenade=false;
                        p.selectedItem=0;
                        ReleaseCentralGrenade();
                    }else p.Remove(13);
                    p.waitRelease=true;
                    p.throwsMade++;
                    p.throwAnim=PvpCharacterArt.ThrowDuration;
                }
                else if(p.selectedItem==1||p.selectedItem==2)p.aimingGrenade=true;
            }
            if(c.mouseReleased&&p.aimingGrenade&&p.medEnd==0){Throw(p);p.aimingGrenade=false;p.selectedItem=0;p.throwAnim=PvpCharacterArt.ThrowDuration;}
            if(!usingItem&&!p.waitRelease&&c.fireHeld&&p.disarmed<=0&&p.medEnd==0&&p.fireCd<=.00001f&&p.magazine>0&&(p.reloadLeft<=0||w.id==1)){
                p.reloadLeft=0;Shoot(p,dashing);
            }
            p.moving=(p.pos-tickStartPos).sqrMagnitude>.08f;
            p.firing=p.medEnd==0&&!p.waitRelease&&c.fireHeld&&p.selectedItem==0&&p.disarmed<=0&&p.reloadLeft<=0&&p.magazine>0;
        }
        for(int i=wards.Count-1;i>=0;i--)if(wards[i].expiresAt<=ticks||wards[i].hp<=0)wards.RemoveAt(i);
        UpdateMines();UpdateArmor();UpdateGrenades();UpdateArrows();UpdateBullets();
        if(!ended){UpdateFlames();TickForts();Recover();}
    }
    bool OutOfCombat(PvpPlayer p)=>ticks-Max(p.lastHit,p.lastAttack)>=3*Hz;
    void Recover(){
        foreach(var p in players)if(p.alive&&!p.dummy){
            if(p.medEnd>0&&ticks>=p.medEnd){
                p.medEnd=0;
                if(p.Index(14)>=0){p.Remove(14);p.hp=Min(p.maxHp,p.hp+35);}
            }
            if((p.pos-Crystals[p.team]).sqrMagnitude<=260*260&&OutOfCombat(p))p.hp=Min(p.maxHp,p.hp+15*Step);
        }
    }
    void Shoot(PvpPlayer p,bool dashing){
        PvpWeaponDef w=WeaponOf(p);
        p.shots++;p.lastGun=w.id;
        V d=(p.aim-p.pos).normalized;if(d.sqrMagnitude<.01f)d=p.team==Blue?V.right:V.left;
        p.fireCd+=w.fireInterval;p.magazine--;p.lastAttack=ticks;p.grassRevealEnd=ticks+90;
        if(w.id==2)p.shotRevealEnd=ticks+45;
        if(p.scoped){p.recoilAngle=0f;p.recoilIdle=0f;}
        else{p.recoilAngle=Clamp(p.recoilAngle+(float)(rng.NextDouble()*2.0-1.0)*w.recoilKickDeg,-w.maxRecoilDeg,w.maxRecoilDeg);p.recoilIdle=0f;}
        int pelletCount=w.pellets;
        float spread=p.scoped&&(w.id!=2||p.scopeTime>=.25f)?w.scopeSpreadDeg:w.hipSpreadDeg;
        if(w.id==0&&dashing)spread*=1.8f;
        float offset=spread>0?(float)(rng.NextDouble()*2-1)*spread:0;
        float baseAngle=Atan2(d.y,d.x)+offset*Deg2Rad;
        for(int i=0;i<pelletCount;i++){
            float a=baseAngle+(pelletCount<=1?0f:(i-(pelletCount-1)*.5f)*w.pelletSpreadDeg*(dashing?1.2f:1)*Deg2Rad);
            V dir=new V(Cos(a),Sin(a));
            bullets.Add(new PvpBullet{pos=p.pos,origin=p.pos,vel=dir*w.bulletSpeed,damage=w.damage,shot=p.shots,bleed=ticks<p.woundEnd?.01f:0,weaponId=w.id,owner=p.id,team=p.team,ttl=1.25f});
        }
        if(p.magazine<=0)p.reloadLeft=w.id==1?.7f:w.reloadSeconds;
    }
    void Throw(PvpPlayer p){
        int kind=p.selectedItem==1?1:2;
        if(kind==1&&p.flashItems<=0)return;if(kind==2&&p.fireItems<=0)return;
        if(kind==1)p.flashItems--;else p.fireItems--;
        p.lastAttack=ticks;
        V delta=p.aim-p.pos;if(delta.magnitude>560)delta=delta.normalized*560;
        V target=p.pos+delta;target.x=Clamp(target.x,24,WorldW-24);target.y=Clamp(target.y,24,WorldH-24);
        p.throwsMade++;
        grenades.Add(new PvpGrenade{from=p.pos,to=target,pos=p.pos,owner=p.id,team=p.team,kind=kind,total=.82f,ttl=.82f});
    }
    void Blink(PvpPlayer p,V target){
        if(p.blinkItems<=0){p.selectedItem=0;return;}
        V d=target-p.pos;if(d.magnitude>520)d=p.pos+d.normalized*520;else d=target;
        if(Solid(d,18)){message="闪现目标位置被阻挡";p.selectedItem=0;return;}
        foreach(PvpPlayer e in players)if(e.id!=p.id&&e.alive&&(e.pos-d).sqrMagnitude<48*48){message="闪现目标位置被玩家占据";p.selectedItem=0;return;}
        p.pos=d;p.blinkItems--;p.blinksMade++;p.invulnerable=Max(p.invulnerable,.12f);p.selectedItem=0;p.dashLeft=0;
    }
    static readonly float[] ranges={100,150,200,250,350,500}, damages={30,23,16,12,8,4};
    public static float Impact(PvpBullet b){
        if(b.weaponId!=1)return b.damage;
        float d=V.Distance(b.pos,b.origin);
        // Piecewise-linear falloff prevents hard-band damage cliffs.
        var x=ranges;var y=damages;
        if(d<=x[0])return y[0];
        for(int i=1;i<x.Length;i++)if(d<=x[i])return Mathf.Lerp(y[i-1],y[i],(d-x[i-1])/(x[i]-x[i-1]));
        return y[y.Length-1];
    }
    int RespawnSeconds(){int minute=ticks/(60*Hz);return minute<4?5:minute<8?8:minute<12?12:minute<16?16:20;}
    // A pellet group can cross frame boundaries or hit several different players.
    readonly Dictionary<(int shooter,int shot,int victim),float> volleys=new Dictionary<(int,int,int),float>();
    readonly List<(int shooter,int shot,int victim)> expired=new List<(int,int,int)>();
    static float ShieldDamage(float d)=>d<=50?d:50+(d-50)*.2f;
    void UpdateBullets(){
        for(int i=bullets.Count-1;i>=0&&!ended;i--){
            var b=bullets[i];b.ttl-=Step;bool remove=b.ttl<=0;
            for(int j=0;j<3&&!remove;j++){
                b.pos+=b.vel*(Step/3);
                float amount=Impact(b);
                remove=Blocked(b.pos,3)||HitBuilding(b,amount);
                if(remove)break;
                foreach(var p in players)if(p.team!=b.team&&p.scoutEnd>ticks&&(p.scoutPos-b.pos).sqrMagnitude<24*24){
                    BreakScout(p,b.owner);remove=true;break;
                }
                if(remove)break;
                foreach(var w in wards)if(w.team!=b.team&&(w.pos-b.pos).sqrMagnitude<=16*16&&WardSeen(b.team,w)){
                    w.hp-=amount;remove=true;break;
                }
                if(remove)break;
                foreach(var p in players){
                    if(!p.alive||p.team==b.team||p.invulnerable>0||(p.pos-b.pos).sqrMagnitude>=24*24)continue;
                    if(b.weaponId==1&&p.shieldTime>0){
                        var key=(b.owner,b.shot,p.id);
                        volleys.TryGetValue(key,out float prior);
                        volleys[key]=prior+amount;
                        amount=ShieldDamage(prior+amount)-ShieldDamage(prior);
                    }
                    Damage(p,amount,b.owner,-b.vel);
                    if(b.bleed>0&&p.alive){
                        if(p.bleedEnd<=ticks)p.bleedNext=ticks+30;
                        p.bleedEnd=ticks+180;p.bleedDamage=p.maxHp*b.bleed;p.bleedBy=b.owner;
                    }
                    remove=true;break;
                }
            }
            if(remove)bullets.RemoveAt(i);
        }
        foreach(var key in volleys.Keys){
            bool flying=false;
            foreach(var b in bullets)if(b.owner==key.shooter&&b.shot==key.shot){flying=true;break;}
            if(!flying)expired.Add(key);
        }
        foreach(var key in expired)volleys.Remove(key);
        expired.Clear();
    }
    void BreakScout(PvpPlayer p,int shooter){
        p.scoutEnd=0;p.scoutMoving=false;
        if(shooter<0||shooter>=players.Length||players[shooter].team==p.team)return;
        TryMark(players[shooter],5*Hz);
    }
    void Damage(PvpPlayer p,float damage,int source,V from){
        if(!p.alive||p.invulnerable>0)return;
        if(from.sqrMagnitude>.0001f){p.hitFrom=from.normalized;p.hitDirTime=HitDirectionSeconds;}
        // A pellet delta is at most 30 and passes through this threshold unchanged.
        if(p.shieldTime>0&&damage>50)damage=ShieldDamage(damage);
        p.medEnd=0;
        if(p.dummy){
            if(ticks-p.lastHit>12)p.lastDamage=0;
            p.lastDamage+=damage;p.lastHit=ticks;p.hitFlash=.16f;return;
        }
        if(source>=0&&source<players.Length&&players[source].team!=p.team)assistUntil[p.id,source]=ticks+8*Hz;
        p.hp=Max(0,p.hp-damage);p.hitFlash=HitFlashSeconds;p.lastHit=ticks;
        if(p.hp>0)return;
        p.reloadLeft=0;p.recoilAngle=0;p.recoilIdle=0;p.aimingGrenade=false;
        int victimStreak=p.streak;
        p.scopeTime=0;p.shotRevealEnd=p.grassRevealEnd=p.launchEnd=p.scanEnd=0;
        DropCentralGrenade(p);
        p.dashLeft=0;p.dashDir=V.zero;p.disarmShow=0;
        p.selectedItem=0;p.changedGun=p.scoutMoving=p.scoped=false;p.scoutEnd=p.screenEnd=p.bleedEnd=p.woundEnd=p.markEnd=p.sweepEnd=0;
        p.blind=p.disarmed=p.burnCd=p.burnTime=p.shieldTime=0;
        foreach(var attacker in players){
            if(attacker.id!=source&&assistUntil[p.id,attacker.id]>ticks){
                attacker.assists++;
                if(LargeEconomy)attacker.Credit(100);
            }
            assistUntil[p.id,attacker.id]=0;
        }
        p.deaths++;p.streak=0;p.respawn=LargeEconomy?RespawnSeconds():2.6f;
        PvpPlayer killer=source>=0&&source<players.Length?players[source]:null;
        if(killer!=null&&killer.team!=p.team){
            bool large=LargeEconomy;
            int reward=large?300+Mathf.Min(4,Mathf.Max(0,killer.streak))*100:((ticks-killer.lastKillTick<=8*Hz&&killer.streak>0)?7:5);
            if(large)reward+=victimStreak>=5?700:victimStreak==4?450:victimStreak==3?250:victimStreak==2?100:0;
            bool chain=large?killer.streak>0:(reward==7);
            killer.streak=chain?killer.streak+1:1;killer.lastKillTick=ticks;killer.kills++;killer.Credit(reward);
            if(killer.team==Blue)scoreBlue++;else scoreRed++;
            message=killer.playerName+" 击败了 "+p.playerName+"  +"+reward+"元";
            if(killer.characterId==2){
                int lootSlot=-1;
                for(int slot=0;slot<p.capacity;slot++){
                    int candidate=p.bag[slot];
                    if(candidate!=0&&killer.Index(candidate)<0&&killer.Index(0)>=0){lootSlot=slot;break;}
                }
                if(lootSlot>=0){
                    int loot=p.bag[lootSlot];
                    p.bag[lootSlot]=0;
                    killer.Add(loot);
                }else killer.Credit(LargeEconomy?300:5);
            }
        }
    }
    void UpdateGrenades(){
        for(int i=grenades.Count-1;i>=0&&!ended;i--){PvpGrenade g=grenades[i];g.ttl-=Step;float t=1-g.ttl/g.total;g.pos=V.Lerp(g.from,g.to,Clamp01(t));if(g.ttl<=0){Explode(g);grenades.RemoveAt(i);}}
    }
    void Explode(PvpGrenade g){
        if(g.kind==5){
            effects.Add(new FieldEffect{kind=5,pos=g.to,team=g.team,until=ticks+SmokeTicks});return;
        }
        if(g.kind==4){
            effects.Add(new FieldEffect{kind=6,pos=g.to,team=g.team,until=ticks+15});
            const float radiusSq=BlastRadius*BlastRadius;
            foreach(var p in players)if(p.alive&&p.team!=g.team){
                if(p.scoutEnd>ticks&&(p.scoutPos-g.to).sqrMagnitude<=radiusSq)BreakScout(p,g.owner);
                if((p.pos-g.to).sqrMagnitude<=radiusSq)Damage(p,50,g.owner,g.to-p.pos);
            }
            foreach(var f in forts)if(f.alive&&f.kind!=2&&f.team!=g.team&&(f.pos-g.to).sqrMagnitude<=radiusSq)
                DamageBuilding(f,400,g.team,true);
            return;
        }
        if(g.kind==3){effects.Add(new FieldEffect{kind=1,team=g.team,pos=g.to,until=ticks+300,next=ticks+60});return;}
        if(g.kind==1){
            players[g.owner].flashBursts++;
            players[g.owner].flashOrigin=g.to;
            foreach(PvpPlayer p in players){
                float distance=(p.pos-g.to).magnitude;
                if(p.alive&&distance<FlashRadius&&p.shieldTime<=0&&HasLineOfSight(g.to,p.pos)){
                    V look=(p.aim-p.pos).normalized;V toward=(g.to-p.pos).normalized;
                    float facing=distance<.001f||look.sqrMagnitude<.01f?1f:Vector2.Dot(look,toward);
                    float facingScale=facing>=.5f?1f:facing>=0f?.6f:.25f;
                    float duration=FlashMaxDuration*Clamp01(1f-distance/FlashRadius)*facingScale;
                    p.blind=Max(p.blind,duration);
                }
            }
            return;}
        // A truly random host-side ring around the impact point: random count, phase, radius and per-flame scatter.
        int count=9+rng.Next(0,4);float phase=(float)rng.NextDouble()*PI*2f;float baseRadius=78f+((float)rng.NextDouble()*2f-1f)*8f;
        for(int i=0;i<count;i++){
            float a=phase+PI*2f*i/count+((float)rng.NextDouble()-.5f)*(PI*2f/count)*.6f;
            float r=baseRadius+((float)rng.NextDouble()-.5f)*28f;
            V pos=g.to+new V(Cos(a),Sin(a))*r;
            flames.Add(new PvpFlame{pos=pos,ttl=5.8f+(float)rng.NextDouble()*1.4f,radius=24f+(float)rng.NextDouble()*7f,owner=g.owner,team=g.team});
        }
    }
    void UpdateFlames(){
        for(int i=flames.Count-1;i>=0;i--){PvpFlame f=flames[i];f.ttl-=Step;if(f.ttl<=0){flames.RemoveAt(i);continue;}foreach(PvpPlayer p in players){if(p.scoutEnd>ticks&&p.team!=f.team&&(p.scoutPos-f.pos).sqrMagnitude<=(f.radius+13)*(f.radius+13))BreakScout(p,f.owner);if(!p.alive||p.shieldTime>0||(p.pos-f.pos).sqrMagnitude>(f.radius+13)*(f.radius+13))continue;p.burnTime=.55f;if(p.burnCd<=0){p.burnCd=.55f;Damage(p,5,f.owner,f.pos-p.pos);}}}
    }
    public PvpSnapshot Snapshot()=>new PvpSnapshot{forts=forts,effects=effects.ToArray(),players=players,bullets=bullets.ToArray(),grenades=grenades.ToArray(),arrows=arrows.ToArray(),flames=flames.ToArray(),wards=wards.ToArray(),pickups=pickups.ToArray(),mines=mines,centralGrenadeDrops=centralGrenadeDrops,ticks=ticks,scoreBlue=scoreBlue,scoreRed=scoreRed,winner=winner,ended=ended,message=message,playerCount=playerCount,messageTeam=messageTeam,messageUntil=messageUntil,towerAlertTeam=towerAlertTeam,towerAlertLane=towerAlertLane,towerAlertNumber=towerAlertNumber,towerAlertUntil=towerAlertUntil};
    public void Apply(PvpSnapshot s){if(s==null)return;forts=s.forts??forts;effects=new List<FieldEffect>(s.effects??Array.Empty<FieldEffect>());players=s.players??players;playerCount=s.playerCount>0?s.playerCount:players.Length;bullets=new List<PvpBullet>(s.bullets??new PvpBullet[0]);grenades=new List<PvpGrenade>(s.grenades??new PvpGrenade[0]);arrows=new List<PvpArrow>(s.arrows??Array.Empty<PvpArrow>());flames=new List<PvpFlame>(s.flames??new PvpFlame[0]);wards=new List<PvpWard>(s.wards??Array.Empty<PvpWard>());pickups=new List<PvpPickup>(s.pickups??Array.Empty<PvpPickup>());mines=s.mines??mines;centralGrenadeDrops=s.centralGrenadeDrops;ticks=s.ticks;scoreBlue=s.scoreBlue;scoreRed=s.scoreRed;winner=s.winner;ended=s.ended;message=s.message;messageTeam=s.messageTeam;messageUntil=s.messageUntil;towerAlertTeam=s.towerAlertTeam;towerAlertLane=s.towerAlertLane;towerAlertNumber=s.towerAlertNumber;towerAlertUntil=s.towerAlertUntil;}
}
