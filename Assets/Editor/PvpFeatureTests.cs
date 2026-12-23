using System;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;
using UnityEditor;

/// <summary>
/// Headless logic checks for weapon profiles, magazine / auto-reload / recoil, dash displacement,
/// random fire rings, hit direction / shake tiers, client render smoothing and item selection.
/// Run: Tuanjie.exe -batchmode -nographics -projectPath "Echo Mine工程" -executeMethod PvpFeatureTests.Run -logFile tests.log
/// </summary>
public static class PvpFeatureTests {
    sealed class ConstRng : System.Random {
        readonly double m_Value;
        public ConstRng(double value){m_Value=value;}
        public override double NextDouble(){return m_Value;}
    }

    static void Check(bool ok,string what){if(!ok)throw new Exception("FAIL: "+what);}
    static void Near(float got,float want,float eps,string what){Check(Mathf.Abs(got-want)<=eps,what+" (got "+got+", want "+want+" ± "+eps+")");}
    static PvpInput[] NewControls(PvpRun run){var c=new PvpInput[run.players.Length];for(int i=0;i<c.Length;i++)c[i]=new PvpInput();return c;}
    static float AngleOf(PvpBullet b){return Mathf.Atan2(b.vel.y,b.vel.x)*Mathf.Rad2Deg;}

    static FieldInfo PrivateField(object target,string name){
        FieldInfo f=target.GetType().GetField(name,BindingFlags.Instance|BindingFlags.NonPublic|BindingFlags.Public);
        Check(f!=null,"private field "+name+" exists on "+target.GetType().Name);return f;
    }
    static T PrivateGet<T>(object target,string name){return (T)PrivateField(target,name).GetValue(target);}
    static void PrivateSet(object target,string name,object value){PrivateField(target,name).SetValue(target,value);}
    static object PrivateCall(object target,string name,params object[] args){
        MethodInfo m=target.GetType().GetMethod(name,BindingFlags.Instance|BindingFlags.Static|BindingFlags.NonPublic|BindingFlags.Public);
        Check(m!=null,"private method "+name+" exists on "+target.GetType().Name);return m.Invoke(target,args);
    }

    static void TestWeaponProfileAndShopRemoval(){
        PvpRun run=new PvpRun(2,new[]{"A","B"});PvpPlayer p=run.players[0];PvpWeaponDef w=PvpRun.WeaponOf(p);
        Check(PvpRun.Weapons.Length==3&&w==PvpRun.Weapons[0],"three profiles, default rifle");
        Check(w.id==0&&w.name=="步枪"&&w.magazineSize==30&&w.pellets==1,"rifle profile: 30-round magazine, one projectile per shot");
        Near(w.reloadSeconds,1.5f,.0001f,"rifle reloadSeconds = 1.5");
        Near(w.fireInterval,.18f,.0001f,"rifle fireInterval = .18");
        Near(w.hipSpreadDeg,4f,.0001f,"rifle hip spread");
        Near(w.scopeSpreadDeg,1.8f,.0001f,"rifle scoped spread");
        Near(w.damage,16f,.0001f,"rifle damage = 16");
        Near(w.recoilKickDeg,1.25f,.0001f,"rifle recoilKickDeg = 1.25");
        Near(w.maxRecoilDeg,4f,.0001f,"rifle maxRecoilDeg = 4");
        Near(w.recoilRecoverDelay,.35f,.0001f,"rifle recoilRecoverDelay = .35");
        Near(w.recoilRecoverDegPerSec,12f,.0001f,"rifle recoilRecoverDegPerSec = 12");
        Near(w.fireShakePower,2.2f,.0001f,"rifle fireShakePower = 2.2px");
        Near(w.fireShakeDuration,.10f,.0001f,"rifle fireShakeDuration = .10s");
        foreach(PvpWeaponDef def in PvpRun.Weapons)Check(def.fireShakePower>0f&&def.fireShakeDuration>0f,"weapon profile carries fire shake tuning: "+def.name);
        p.weaponId=99;Check(PvpRun.WeaponOf(p)==w,"unknown weaponId falls back to the default profile");
        var flags=BindingFlags.Instance|BindingFlags.Static|BindingFlags.Public|BindingFlags.NonPublic;
        Check(typeof(PvpRun).GetMethod("BuyUpgrade",flags)==null&&typeof(PvpRun).GetMethod("UpgradePrice",flags)!=null&&typeof(PvpRun).GetMethod("UpgradeMaxed",flags)==null,"weapon-upgrade purchase methods are gone");
        Check(typeof(PvpPlayer).GetField("damageLevel",flags)==null&&typeof(PvpPlayer).GetField("rateLevel",flags)==null&&typeof(PvpPlayer).GetField("spreadLevel",flags)==null,"weapon-upgrade player fields are gone");
        Check(typeof(PvpInput).GetField("buyUpgrade",flags)==null&&typeof(PvpInput).GetField("buyUpgradeId",flags)==null,"PvpInput no longer carries upgrade purchase events");
        Debug.Log("PASS weapon profile table (recoil/fire-shake/damage) + shop weapon upgrades removed from data model");
    }

    static void TestDefaultsAndAutoReload(){
        PvpRun run=new PvpRun(2,new[]{"A","B"});run.rng=new ConstRng(0.0);
        PvpInput[] c=NewControls(run);PvpPlayer p=run.players[0];
        Check(p.magazine==30,"rifle starts with a full 30-round magazine");
        Check(p.reloadLeft==0f&&p.recoilAngle==0f,"no reload/recoil before the first shot");
        c[0].aim=p.pos+new Vector2(200,0);c[0].fireHeld=true;
        int shots=0;float prev=p.magazine;int emptyTick=-1;
        for(int i=0;i<3000;i++){
            run.Tick(c);
            if(p.magazine==prev-1){shots++;prev=p.magazine;}
            Check(p.magazine>=0,"magazine never goes negative");
            if(p.magazine==0){emptyTick=i+1;break;}
        }
        Check(p.magazine==0&&shots==30,"holding fire empties the magazine after 30 shots, got "+shots+" shots at tick "+emptyTick);
        Check(p.reloadLeft>0f&&Mathf.Abs(p.reloadLeft-PvpRun.WeaponOf(p).reloadSeconds)<.02f,"the last shot starts an automatic reload (reloadLeft="+p.reloadLeft+")");
        c[0].fireHeld=false;
        int ticksLeft=0;
        while(p.magazine==0&&ticksLeft<120){
            run.Tick(c);ticksLeft++;
            if(ticksLeft<90)Check(p.magazine==0&&p.reloadLeft>0f,"auto reload does not finish early at tick "+ticksLeft);
        }
        Check(p.magazine==30&&p.reloadLeft==0f,"automatic reload refills to 30 after 1.5s (got mag "+p.magazine+", left "+p.reloadLeft+")");
        Check(ticksLeft==90,"auto reload takes exactly 90 ticks at 60Hz, got "+ticksLeft);
        c[0].fireHeld=true;run.Tick(c);c[0].fireHeld=false;
        Check(p.magazine==29,"can fire again immediately after the auto reload completes, got "+p.magazine);
        Debug.Log("PASS defaults + 30-round magazine + automatic reload after the last round ("+ticksLeft+" ticks)");
    }

    static void TestReloadLifecycle(){
        PvpRun run=new PvpRun(2,new[]{"A","B"});run.rng=new ConstRng(.5);
        PvpInput[] c=NewControls(run);PvpPlayer p=run.players[0];
        c[0].aim=p.pos+new Vector2(200,0);c[0].fireHeld=true;
        int guard=0;while(p.magazine>27&&guard++<1000)run.Tick(c);
        c[0].fireHeld=false;
        Check(p.magazine==27,"setup: 3 shots fired");
        float startX=p.pos.x;
        c[0].move=new Vector2(1,0);
        c[0].reload=true;run.Tick(c);c[0].reload=false;
        Check(p.reloadLeft>0f&&p.magazine==27,"pressing R starts a 1.5s reload on a partial magazine");
        Check(p.pos.x>startX,"the player can move while reloading");
        int totalTicks=1;
        while(totalTicks<90){
            run.Tick(c);totalTicks++;
            Check(p.pos.x>startX,"still moving during reload at tick "+totalTicks);
            if(totalTicks<90)Check(p.magazine==27&&p.reloadLeft>0f,"reload is not early at tick "+totalTicks);
        }
        Check(p.magazine==30&&p.reloadLeft==0f,"reload refills to 30 after exactly 90 ticks, got mag "+p.magazine+" left "+p.reloadLeft);
        c[0].move=Vector2.zero;
        c[0].reload=true;run.Tick(c);c[0].reload=false;
        Check(p.reloadLeft==0f&&p.magazine==30,"R with a full magazine does nothing");
        Debug.Log("PASS manual reload: 1.5s full refill, free movement, no-op when full");
    }

    static void TestReloadCancelAndFireLock(){
        PvpRun run=new PvpRun(2,new[]{"A","B"});run.rng=new ConstRng(.5);
        PvpInput[] c=NewControls(run);PvpPlayer p=run.players[0];
        c[0].aim=p.pos+new Vector2(200,0);c[0].fireHeld=true;
        int guard=0;while(p.magazine>27&&guard++<1000)run.Tick(c);
        c[0].fireHeld=false;
        Check(p.magazine==27,"setup: 3 shots fired");
        int mag=p.magazine;
        c[0].reload=true;run.Tick(c);c[0].reload=false;
        c[0].fireHeld=true;
        for(int i=0;i<40;i++)run.Tick(c);
        Check(p.magazine==mag&&p.reloadLeft>0f,"holding fire during reload neither shoots nor cancels the reload");
        c[0].fireHeld=false;
        c[0].reload=true;run.Tick(c);c[0].reload=false;
        Check(p.reloadLeft==0f&&p.magazine==mag,"a second R cancels the reload without refilling");
        c[0].fireHeld=true;guard=0;while(p.magazine==mag&&guard++<200)run.Tick(c);c[0].fireHeld=false;
        Check(p.magazine==mag-1,"shooting works again right after cancelling");
        Debug.Log("PASS reload: only R cancels, firing locked during reload, refill only on completion");
    }

    static void TestRecoilCapAndRecovery(){
        PvpRun run=new PvpRun(2,new[]{"A","B"});
        run.rng=new ConstRng(1.0); // every kick is the maximum +1.25 degrees
        PvpInput[] c=NewControls(run);PvpPlayer p=run.players[0];
        c[0].aim=p.pos+new Vector2(200,0);c[0].fireHeld=true;
        int shots=0;int prev=p.magazine;int guard=0;
        var kicks=new List<float>();
        while(shots<7&&guard++<2000){
            run.Tick(c);
            if(p.magazine==prev-1){shots++;prev=p.magazine;kicks.Add(p.recoilAngle);}
        }
        Check(shots==7,"fired 7 shots for the cap check");
        Near(kicks[0],1.25f,.001f,"first shot adds +1.25° with a maximal random roll");
        Near(kicks[1],2.5f,.001f,"second shot accumulates (fire interval < .35s recovery delay)");
        Near(kicks[2],3.75f,.001f,"third shot accumulates");
        Near(kicks[3],4f,.001f,"fourth shot reaches the 4° cap");
        Near(kicks[4],4f,.001f,"a further kick is clamped to 4°");
        Near(kicks[6],4f,.001f,"clamped again");
        PvpBullet last=run.bullets[run.bullets.Count-1];
        Near(AngleOf(last),4f,.01f,"recoil stays inside hip cone");
        Near(last.vel.magnitude,1050f,.01f,"rifle bullet speed");
        c[0].fireHeld=false;
        float frozen=p.recoilAngle;
        for(int i=0;i<20;i++)run.Tick(c);
        Near(p.recoilAngle,frozen,.0001f,"no recovery during the first .35s after the last shot");
        for(int i=0;i<30;i++)run.Tick(c);
        Check(p.recoilAngle==0f,"recoil returns fully to zero at 12°/s after the delay (got "+p.recoilAngle+")");
        Debug.Log("PASS recoil: +1.25 / +2.5 / +3.75 / 4° cap, bullet follows offset, .35s delay then 12°/s recovery");
    }

    static void TestRecoilRandomness(){
        PvpRun run=new PvpRun(2,new[]{"A","B"});
        run.rng=new System.Random(424242);
        PvpInput[] c=NewControls(run);PvpPlayer p=run.players[0];
        c[0].aim=p.pos+new Vector2(200,0);c[0].fireHeld=true;
        int shots=0;int prev=p.magazine;int guard=0;float min=0,max=0;
        while(shots<20&&guard++<2000){
            run.Tick(c);
            if(p.magazine==prev-1){shots++;prev=p.magazine;var b=run.bullets[run.bullets.Count-1];float a=AngleOf(b);if(a<min)min=a;if(a>max)max=a;}
        }
        Check(shots==20,"20 shots fired");
        Check(max-min>.05f,"hip spread varies from shot to shot (range "+min+".."+max+")");
        Check(min>=-4.0001f&&max<=4.0001f,"random offsets stay inside the ±4° cone ("+min+".."+max+")");
        Check(run.players[0].recoilAngle>=-4.0001f&&run.players[0].recoilAngle<=4.0001f,"accumulated angle inside ±4°");
        Debug.Log("PASS randomness: range "+min.ToString("F3")+"°.."+max.ToString("F3")+"°, deterministic for a fixed seed 424242");
    }

    static void TestDashDisplacement(){
        PvpRun run=new PvpRun(2,new[]{"A","B"});PvpInput[] c=NewControls(run);PvpPlayer p=run.players[0];
        float x0=p.pos.x;
        c[0].move=new Vector2(1,0);c[0].dash=true;run.Tick(c);c[0].dash=false;
        float first=p.pos.x-x0;
        Check(p.dashLeft>0f&&p.stamina<5f,"dash starts a timed displacement window and uses stamina");
        Near(first,PvpRun.DashSpeed*PvpRun.Step,.01f,"first dash tick moves only one tick's worth");
        Check(first<20f,"dash is a visible movement, not an instant jump ("+first+"px on tick 1)");
        int guard=0;float last=p.pos.x;
        while(p.dashLeft>0f&&guard++<60){
            run.Tick(c);
            Check(p.pos.x>=last-.001f,"dash advances every tick");
            Near(p.pos.x-last,Mathf.Min(PvpRun.DashDistance-(last-x0),PvpRun.DashSpeed*PvpRun.Step),.05f,"constant dash speed per tick");
            last=p.pos.x;
        }
        int dashTicks=guard+1;
        Check(dashTicks==11,"dash spans 11 ticks at 60Hz, got "+dashTicks);
        Near(p.pos.x-x0,PvpRun.DashDistance,.05f,"dash covers new tuned distance");
        c[0].move=Vector2.zero;float endX=p.pos.x;c[0].dash=true;run.Tick(c);c[0].dash=false;
        Check(p.dashLeft>0f&&p.stamina<2f,"second dash can start without waiting");
        for(int i=0;i<10;i++)run.Tick(c);
        c[0].dash=true;run.Tick(c);
        Check(p.dashLeft==0&&p.stamina<2,"third dash denied");
        PvpRun run2=new PvpRun(2,new[]{"A","B"});PvpInput[] c2=NewControls(run2);PvpPlayer p2=run2.players[0];
        float y0=p2.pos.y,x2=p2.pos.x;
        c2[0].aim=p2.pos+new Vector2(0,100);c2[0].move=Vector2.zero;c2[0].dash=true;run2.Tick(c2);c2[0].dash=false;
        Near(p2.pos.y-y0,PvpRun.DashSpeed*PvpRun.Step,.01f,"dash without WASD moves toward the aim");
        Near(p2.pos.x,x2,.001f,"aim-directed dash does not add sideways displacement");
        Debug.Log("PASS dash: "+dashTicks+" ticks for 110px in .18s (not teleport), no cooldown");
    }

    static void TestScopedDash(){
        var r=new PvpRun(2,null,null,new[]{2,0},true);
        var p=r.players[0];var controls=NewControls(r);var c=controls[0];
        c.aim=p.pos+Vector2.right*200;c.dash=c.scope=true;
        var start=p.pos;
        r.Tick(controls);
        Check(p.scoped&&p.dashLeft==0&&p.stamina==5&&p.pos==start,"scoped aim dash blocked without spending stamina");
        c.move=Vector2.right;
        for(int i=0;i<12;i++)r.Tick(controls);
        Check(p.dashLeft==0&&p.stamina==5,"scoped movement dash blocked even with Shift held");
        Near(p.pos.x-start.x,12*PvpRun.MoveSpeed*PvpRun.Step*.6f,.01f,"scoped movement remains slow");
        c.scope=false;r.Tick(controls);
        Check(p.dashLeft>0&&p.stamina==3,"unscoped sniper can dash");
        c.scope=true;start=p.pos;r.Tick(controls);
        Check(p.scoped&&p.dashLeft==0&&p.dashDir==Vector2.zero,"scoping cancels active dash");
        Near(p.pos.x-start.x,PvpRun.MoveSpeed*PvpRun.Step*.6f,.01f,"no dash movement while scoped");
        Debug.Log("PASS sniper scoped dash rejection and interruption");
    }

    static void TestMinimapHold(){
        var game=new GameObject("MinimapInputTest");
        try{
            game.SetActive(false);
            var view=game.AddComponent<PvpGame>();
            foreach(bool small in new[]{true,false}){
                var r=new PvpRun(small?2:10,null,null,new[]{2},small);
                PrivateSet(view,"run",r);PrivateCall(view,"ResetControls");
                var input=PrivateGet<PvpInput>(view,"localInput");
                var p=r.players[0];
                Vector2 Mini(Vector2 world)=>(Vector2)PrivateCall(view,"Mini",world);
                void Pointer(Vector2 pos,bool held,bool right=false)=>PrivateCall(view,"UpdatePointer",pos,held,right);
                void CheckCamera(Vector2 world,string label){
                    Near(Vector2.Distance(PrivateGet<Vector2>(view,"cam"),r.Camera(world)),0,.05f,label);
                }
                Vector2 center=r.mapMines[4],other=r.LanePoint(0,5),outside=new Vector2(750,400);
                Pointer(outside,false);
                var aim=input.aim;
                Pointer(Mini(center),true);CheckCamera(center,"press centers on mine");
                Pointer(Mini(other),true);CheckCamera(other,"drag follows pointer");
                Pointer(outside,true);CheckCamera(other,"drag out holds last view");
                Check(!input.fireHeld&&input.aim==aim,"map drag does not aim or fire");
                Pointer(Mini(center),true);CheckCamera(center,"drag re-entry resumes");
                Pointer(outside,false);CheckCamera(p.pos,"release anywhere restores player");
                Check(input.mousePressId==0&&input.mouseReleaseId==0,"no throw or blink on map gesture");
                Pointer(outside,true);Pointer(Mini(other),true);
                Check(input.fireHeld&&!PrivateGet<bool>(view,"mapInspect"),"shooting across map does not steal drag");
                Pointer(outside,false);
                Check(input.mousePressId==1&&input.mouseReleaseId==1,"next ordinary click works");
                Pointer(Mini(center),true,true);Pointer(outside,false,true);
                Check(input.scope,"scope restored on release with right held");
                CheckCamera(p.pos+outside-new Vector2(640,360),"return to scoped view");
                p.scoutEnd=100;p.scoutPos=other;
                Pointer(Mini(center),true);Pointer(Mini(center),false);
                CheckCamera(other,"release follows active scout");
                Pointer(Mini(center),true);PrivateSet(view,"menuOpen",true);
                Pointer(outside,true);CheckCamera(other,"menu cancels map");
                PrivateSet(view,"menuOpen",false);Pointer(outside,true);
                Check(!input.fireHeld,"cancelled drag stays suppressed until release");
                Pointer(outside,false);
            }
        }finally{UnityEngine.Object.DestroyImmediate(game);}
        Debug.Log("PASS minimap press, drag, release, scope/scout return and mouse capture on both maps");
    }

    static void TestHitDirectionAndDeathReset(){
        PvpRun run=new PvpRun(2,new[]{"A","B"});
        run.rng=new System.Random(7);
        PvpPlayer a=run.players[0],b=run.players[1];
        b.pos=a.pos+Vector2.right*90;b.hp=100f;
        PvpInput[] c=NewControls(run);c[0].aim=b.pos;c[0].fireHeld=true;
        int guard=0;while(b.hp==100f&&guard++<20){c[0].aim=b.pos;run.Tick(c);}
        Check(b.hp<100f,"bullet hit the opponent within 20 ticks, hp "+b.hp);
        Near(b.hp,84f,.01f,"reference rifle bullet deals 16");
        Check(b.hitDirTime>0f,"being hit starts the hit-direction timer");
        Check(Vector2.Dot(b.hitFrom,Vector2.left)>.99f,"hitFrom points back toward the shooter (left), got "+b.hitFrom);
        Check(b.hitDirTime<=PvpRun.HitDirectionSeconds,"timer never exceeds .9s");
        b.reloadLeft=.5f;b.recoilAngle=1.5f;b.dashLeft=.1f;b.dashDir=Vector2.right;b.hp=5f;b.hitFlash=0f;
        guard=0;while(b.alive&&guard++<60){c[0].aim=b.pos;run.Tick(c);}
        Check(!b.alive,"second bullet kills the 5hp target, hp "+b.hp);
        Check(b.reloadLeft==0f&&b.recoilAngle==0f&&b.respawn>0f&&b.dashLeft==0f,"death cancels reload, recoil and dash");
        c[0].fireHeld=false;
        PvpRun run2=new PvpRun(2,new[]{"A","B"});run2.rng=new System.Random(7);
        PvpPlayer a2=run2.players[0],b2=run2.players[1];
        b2.pos=a2.pos+Vector2.right*90;
        PvpInput[] c2=NewControls(run2);c2[0].aim=b2.pos;c2[0].fireHeld=true;
        guard=0;while(b2.hp==100f&&guard++<20){c2[0].aim=b2.pos;run2.Tick(c2);}
        c2[0].fireHeld=false;
        for(int i=0;i<60;i++)run2.Tick(c2);
        Check(b2.hitDirTime==0f,"hit-direction indicator expires after .9s (got "+b2.hitDirTime+")");
        Debug.Log("PASS hit direction: set on bullet hit, points to shooter, 0.9s expiry; death clears reload+recoil+dash");
    }

    static void TestSelectionAndJson(){
        PvpRun run=new PvpRun(2,new[]{"A","B"});
        PvpPlayer p=run.players[0];PvpInput[] c=NewControls(run);
        c[0].aim=p.pos+new Vector2(100,0);
        p.flashItems=1;p.blinkItems=1;
        c[0].selectChanged=true;c[0].selectedItem=1;run.Tick(c);
        Check(p.selectedItem==1,"selecting an owned flash grenade sets selectedItem=1");
        c[0].selectedItem=2;run.Tick(c);
        Check(p.selectedItem==0,"selecting a fire grenade that is not owned is rejected");
        c[0].selectedItem=3;run.Tick(c);
        Check(p.selectedItem==3,"selecting an owned blink sets selectedItem=3");
        c[0].selectedItem=9;run.Tick(c);
        Check(p.selectedItem==0,"unknown item id is rejected");
        c[0].selectChanged=false;
        PvpInput input=new PvpInput{reload=true,reloadId=7,fireHeld=true,selectChanged=true,selectId=5,aim=new Vector2(12,34),selectedItem=2};
        PvpInput back=JsonUtility.FromJson<PvpInput>(JsonUtility.ToJson(input));
        Check(back.reload&&back.reloadId==7&&back.fireHeld&&back.selectChanged&&back.selectId==5&&back.selectedItem==2,"PvpInput reload/reloadId survive JSON round trip");
        Check((back.aim-new Vector2(12,34)).sqrMagnitude<1e-6f,"PvpInput aim survives JSON round trip");
        p.magazine=12;p.reloadLeft=.5f;p.recoilAngle=1.5f;p.recoilIdle=.1f;p.hitDirTime=.4f;p.hitFrom=new Vector2(-1,0);
        p.dashLeft=.05f;p.dashDir=new Vector2(1,0);p.weaponId=0;
        PvpSnapshot snap=JsonUtility.FromJson<PvpSnapshot>(JsonUtility.ToJson(run.Snapshot()));
        PvpPlayer q=snap.players[0];
        Check(q.magazine==12&&Mathf.Approximately(q.reloadLeft,.5f)&&Mathf.Approximately(q.recoilAngle,1.5f)&&Mathf.Approximately(q.recoilIdle,.1f)&&Mathf.Approximately(q.hitDirTime,.4f),"new snapshot fields survive JSON round trip");
        Check((q.hitFrom-new Vector2(-1,0)).sqrMagnitude<1e-6f,"hitFrom survives JSON round trip");
        Check(Mathf.Approximately(q.dashLeft,.05f)&&(q.dashDir-new Vector2(1,0)).sqrMagnitude<1e-6f&&q.weaponId==0,"dash + weaponId snapshot fields survive JSON round trip");
        Debug.Log("PASS selection guard + JSON snapshot fields");
    }

    static PvpFlame[] FireRingForSeed(int seed,out Vector2 center,out int fuseTicks){
        PvpRun run=new PvpRun(2,new[]{"A","B"});run.rng=new System.Random(seed);
        PvpPlayer p=run.players[0];PvpInput[] c=NewControls(run);
        p.fireItems=1;p.selectedItem=2;c[0].aim=p.pos+new Vector2(220,0);
        c[0].mousePressed=true;run.Tick(c);c[0].mousePressed=false;
        Check(p.aimingGrenade,"seed "+seed+": fire grenade aiming starts on mouse down");
        c[0].mouseReleased=true;run.Tick(c);c[0].mouseReleased=false;
        Check(run.grenades.Count==1&&p.fireItems==0&&p.selectedItem==0&&!p.aimingGrenade,"seed "+seed+": mouse up throws the fire grenade and consumes it");
        center=run.grenades[0].to;
        int guard=0;while(run.grenades.Count>0&&guard++<240)run.Tick(c);
        Check(guard<240,"seed "+seed+": fire grenade detonated");
        fuseTicks=guard;
        Check(p.alive,"fire ring test leaves the thrower alive for geometry inspection");
        return run.flames.ToArray();
    }

    static void TestDisarmAreaAndHitFlash(){
        PvpRun run=new PvpRun(2,new[]{"A","B"});run.rng=new ConstRng(.5);
        PvpInput[] c=NewControls(run);PvpPlayer p=run.players[0],e=run.players[1];
        Check(PvpRun.DisarmRadius==120f,"disarm radius is 120");
        Check(PvpRun.DisarmRadius*PvpRun.DisarmRadius<225f*225f,"disarm area is smaller than before");
        Near(PvpRun.DisarmSeconds,1.8f,.001f,"disarm lasts 1.8 seconds");
        Near(PvpRun.DisarmFlashSeconds,.8f,.001f,"white range ring lasts .8 seconds");
        e.pos=p.pos+new Vector2(PvpRun.DisarmRadius-1f,0);
        p.disarmItems=1;c[0].useDisarm=true;run.Tick(c);c[0].useDisarm=false;
        Check(p.disarmItems==0,"using disarm consumes one item");
        Near(e.disarmed,PvpRun.DisarmSeconds-PvpRun.Step,.001f,"an enemy 119 units away is disarmed");
        Near(p.disarmShow,PvpRun.DisarmFlashSeconds,.001f,"using disarm starts the white ring flash timer");
        PvpSnapshot snap=JsonUtility.FromJson<PvpSnapshot>(JsonUtility.ToJson(run.Snapshot()));
        Near(snap.players[0].disarmShow,PvpRun.DisarmFlashSeconds,.001f,"disarmShow survives the JSON snapshot to clients");
        int ringTicks=0;while(p.disarmShow>0f&&ringTicks<120){run.Tick(c);ringTicks++;}
        Check(ringTicks>=46&&ringTicks<=49,"white ring flash decays over .8s ("+ringTicks+" ticks)");
        Check(e.disarmed>0f,"enemy remains disarmed after the ring fades");
        e.disarmed=0f;e.pos=p.pos+new Vector2(PvpRun.DisarmRadius+1f,0);p.disarmItems=1;
        c[0].useDisarm=true;run.Tick(c);c[0].useDisarm=false;
        Check(e.disarmed==0f,"an enemy 121 units away is outside the new disarm radius");
        PrivateCall(run,"Damage",e,18f,0,new Vector2(-1,0));
        Near(e.hitFlash,PvpRun.HitFlashSeconds,.001f,"Damage(18) sets the hit flash timer");
        float oldPeak=1200f*PvpRun.HitFlashSeconds,newPeak=PvpRun.HitFlashAlphaPerSecond*PvpRun.HitFlashSeconds;
        Check(newPeak<=oldPeak*.35f&&newPeak>0f,"hit screen red flash peak is reduced (old "+oldPeak+", new "+newPeak+")");
        Debug.Log("PASS disarm radius 120, 1.8s effect, white range ring .8s synced for host/client; hit red flash peak alpha "+oldPeak+"→"+newPeak);
    }

    static void TestRandomFireRing(){
        Vector2 center;int fuseTicks;
        PvpFlame[] flames=FireRingForSeed(20261216,out center,out fuseTicks);
        Check(fuseTicks>=45&&fuseTicks<=52,"fire grenade fuse is about .82s ("+fuseTicks+" ticks)");
        Check(flames.Length>=9&&flames.Length<=12,"fire ring has a random 9..12 flames, got "+flames.Length);
        float minR=9999f,maxR=0f,maxGap=0f;var angles=new List<float>();
        foreach(PvpFlame f in flames){
            float r=(f.pos-center).magnitude;minR=Mathf.Min(minR,r);maxR=Mathf.Max(maxR,r);angles.Add(Mathf.Atan2(f.pos.y-center.y,f.pos.x-center.x));
            Check(r>50f&&r<110f,"flame sits on a ring around the impact point, r="+r);
            Check(f.ttl>5.65f&&f.ttl<=7.2f,"flame lifetime in 5.8..7.2s, got "+f.ttl);
            Check(f.radius>=23.9f&&f.radius<=31.1f,"flame radius in 24..31, got "+f.radius);
        }
        angles.Sort();
        for(int i=0;i<angles.Count;i++){float next=i+1<angles.Count?angles[i+1]:angles[0]+Mathf.PI*2f;maxGap=Mathf.Max(maxGap,next-angles[i]);}
        Check(maxGap<1.3f,"flames cover the full circle around the impact point, max gap "+maxGap+" rad");
        Check(maxR-minR>.5f,"radii vary randomly (min "+minR+", max "+maxR+")");
        Check(minR>50f,"flames ring the outside rather than pooling at the impact point");
        Vector2 c2;int ft2;PvpFlame[] other=FireRingForSeed(999111,out c2,out ft2);
        bool same=other.Length==flames.Length;
        if(same)for(int i=0;i<other.Length;i++)if((other[i].pos-flames[i].pos).sqrMagnitude>1f)same=false;
        Check(!same,"different seeds produce a different fire ring scatter/count");
        var counts=new HashSet<int>();Vector2 tmp;int tmpTicks;
        for(int seed=1;seed<=16;seed++)counts.Add(FireRingForSeed(seed*7919,out tmp,out tmpTicks).Length);
        Check(counts.Count>=2,"flame count varies randomly with the seed");
        Debug.Log("PASS random fire ring: "+flames.Length+" flames around impact, radius "+minR.ToString("F1")+".."+maxR.ToString("F1")+", count set "+string.Join(",",new List<int>(counts).ConvertAll(x=>x.ToString()).ToArray()));
    }

    static void TestShakeTiers(){
        var method=typeof(PvpGame).GetMethod("HitShakePower",BindingFlags.Static|BindingFlags.NonPublic);
        var duration=typeof(PvpGame).GetMethod("HitShakeDuration",BindingFlags.Static|BindingFlags.NonPublic);
        Check(method!=null&&duration!=null,"PvpGame hit-shake helpers exist");
        Func<float,float> power=d=>(float)method.Invoke(null,new object[]{d});
        Func<float,float> dur=d=>(float)duration.Invoke(null,new object[]{d});
        Near(power(5f),4f,.001f,"5 dmg -> reduced 4px shake");
        Near(power(18f),7f,.001f,"18 dmg -> reduced 7px shake");
        Near(power(30f),10f,.001f,"30+ dmg -> reduced 10px shake");
        Near(dur(5f),.18f,.001f,"5 dmg -> .18s");
        Near(dur(18f),.24f,.001f,"18 dmg -> .24s");
        Near(dur(30f),.32f,.001f,"30+ dmg -> .32s");
        Debug.Log("PASS reduced hit shake tiers: <10 dmg 4px/.18s, <25 dmg 7px/.24s, else 10px/.32s");
    }

    static void TestClientSmoothingAndFeedback(){
        Check(PvpGame.RenderFps>=100,"render target is 100+ fps (got "+PvpGame.RenderFps+")");
        Check(PvpGame.NetworkRate==30f&&PvpRun.Hz==60,"network snapshots and input use 30 Hz while authoritative simulation remains 60 Hz");
        GameObject go=new GameObject("PvpFeatureTest");PvpGame game=go.AddComponent<PvpGame>();
        try{
            PvpRun run=new PvpRun(2,new[]{"A","B"});
            PrivateSet(game,"run",run);
            PrivateSet(game,"mode",Enum.Parse(PrivateField(game,"mode").FieldType,"Client"));
            run.players[0].pos=new Vector2(100,100);
            run.ticks=1;
            PvpSnapshot s1=JsonUtility.FromJson<PvpSnapshot>(JsonUtility.ToJson(run.Snapshot()));
            PrivateCall(game,"AcceptClientSnapshot",s1);
            Vector2[] currPos=PrivateGet<Vector2[]>(game,"clientCurrPos"),prevPos=PrivateGet<Vector2[]>(game,"clientPrevPos");
            bool[] currAlive=PrivateGet<bool[]>(game,"clientCurrAlive"),prevAlive=PrivateGet<bool[]>(game,"clientPrevAlive");
            Check(currAlive[0]&&!prevAlive[0]&&Mathf.Abs(currPos[0].x-100f)<.001f,"first snapshot fills the current render buffer only");
            run.players[0].pos=new Vector2(118,100);
            run.ticks=2;
            PvpSnapshot s2=JsonUtility.FromJson<PvpSnapshot>(JsonUtility.ToJson(run.Snapshot()));
            PrivateCall(game,"AcceptClientSnapshot",s2);
            currPos=PrivateGet<Vector2[]>(game,"clientCurrPos");prevPos=PrivateGet<Vector2[]>(game,"clientPrevPos");currAlive=PrivateGet<bool[]>(game,"clientCurrAlive");prevAlive=PrivateGet<bool[]>(game,"clientPrevAlive");
            Check(currAlive[0]&&prevAlive[0]&&Mathf.Abs(prevPos[0].x-100f)<.001f&&Mathf.Abs(currPos[0].x-118f)<.001f,"second snapshot keeps the previous sample for interpolation");
            PvpSnapshot duplicate=JsonUtility.FromJson<PvpSnapshot>(JsonUtility.ToJson(run.Snapshot()));
            PrivateCall(game,"AcceptClientSnapshot",duplicate);
            currPos=PrivateGet<Vector2[]>(game,"clientCurrPos");prevPos=PrivateGet<Vector2[]>(game,"clientPrevPos");
            Check(Mathf.Abs(prevPos[0].x-100f)<.001f&&Mathf.Abs(currPos[0].x-118f)<.001f&&PrivateGet<int>(game,"clientSnapshotTicks")==2,"duplicate snapshot of the same simulation tick does not erode extrapolation samples");
            PrivateSet(game,"clientSnapGap",.2f);PrivateSet(game,"clientSnapAge",0f);
            PrivateCall(game,"AdvanceClientVisuals",.1f);
            Near(run.players[0].pos.x,127f,.01f,"render position extrapolates ahead of the latest snapshot (118→136 at t=.5)");
            PrivateCall(game,"AdvanceClientVisuals",.1f);
            Near(run.players[0].pos.x,136f,.01f,"render position reaches the predicted next snapshot at t=1");
            PrivateCall(game,"AdvanceClientVisuals",.1f);
            Near(run.players[0].pos.x,136f,.01f,"render position holds at the predicted point after t=1 without drifting further");
            run.players[0].pos=new Vector2(500,100);
            run.ticks=3;
            PvpSnapshot s3=JsonUtility.FromJson<PvpSnapshot>(JsonUtility.ToJson(run.Snapshot()));
            PrivateCall(game,"AcceptClientSnapshot",s3);
            PrivateCall(game,"AdvanceClientVisuals",.05f);
            Near(run.players[0].pos.x,500f,.01f,"teleports (>120px between snapshots) snap instead of stretching");
            run.bullets.Add(new PvpBullet{pos=Vector2.zero,vel=new Vector2(100,0),ttl=1f});
            run.grenades.Add(new PvpGrenade{from=Vector2.zero,to=new Vector2(100,0),pos=Vector2.zero,ttl=.5f,total=1f});
            PrivateCall(game,"AdvanceClientVisuals",.05f);
            Near(run.bullets[0].pos.x,5f,.01f,"client bullets extrapolate by velocity between snapshots");
            Check(Mathf.Abs(run.grenades[0].ttl-.45f)<.001f&&Mathf.Abs(run.grenades[0].pos.x-55f)<.2f,"client grenade follows its arc between snapshots (ttl "+run.grenades[0].ttl+", x "+run.grenades[0].pos.x+")");
            PrivateSet(game,"shakeTimer",0f);
            PrivateCall(game,"StartHitShake",18f);
            Check(Mathf.Abs(PrivateGet<float>(game,"shakePower")-7f)<.001f&&Mathf.Abs(PrivateGet<float>(game,"shakeDuration")-.24f)<.001f,"an 18-damage hit starts the reduced 7px/.24s shake");
            PrivateCall(game,"StartShake",2.2f,.10f);
            Check(Mathf.Abs(PrivateGet<float>(game,"shakePower")-7f)<.001f,"a weaker simultaneous fire shake does not override a fresh hit shake");
            PrivateSet(game,"shakeTimer",.02f);
            PrivateCall(game,"StartShake",2.2f,.10f);
            Check(Mathf.Abs(PrivateGet<float>(game,"shakePower")-2.2f)<.001f&&Mathf.Abs(PrivateGet<float>(game,"shakeDuration")-.10f)<.001f&&Mathf.Abs(PrivateGet<float>(game,"shakeTimer")-.10f)<.001f,"once hit shake decays, fire shake can take over");
            PrivateSet(game,"shakeTimer",0f);
            PrivateCall(game,"StartFireShake",0);
            Check(Mathf.Abs(PrivateGet<float>(game,"shakePower")-2.2f)<.001f&&Mathf.Abs(PrivateGet<float>(game,"shakeDuration")-.10f)<.001f,"StartFireShake uses the weapon profile (2.2px/.10s)");
            Debug.Log("PASS high frame pacing config (render target 144 fps, 30 Hz snapshots/input, duplicate-tick packets ignored) + client render extrapolation + fire/hit shake");
        }finally{UnityEngine.Object.DestroyImmediate(go);}
    }

    static void TestCharacterArtPackAndSelectionSync(){
        string[] keys={"Claude","DeepSeek","GLM","GPT","Grok","Kimi","Qwen","Seedance","哈基米"};
        string[] actions={"idle","run","run_fire","stand_fire","throw"};
        foreach(string key in keys){
            var face=Resources.Load<Texture2D>("CharacterArt/Radar/"+key);
            Check(face&&face.width==64&&face.height==64,"radar face loads: "+key);
            Check(Resources.Load<Texture2D>("CharacterArt/Cards/"+key)!=null,"card texture loads: "+key);
            Check(Resources.Load<Texture2D>("CharacterArt/Portraits/"+key)!=null,"portrait texture loads: "+key);
            foreach(string action in actions){
                Texture2D strip=Resources.Load<Texture2D>("CharacterArt/Animations/"+key+"/"+action);
                Check(strip!=null,"animation strip loads: "+key+" / "+action);
                Check(strip.filterMode==FilterMode.Point,"pixel sprite sampling: "+key+" / "+action);
                Check(strip.width==512&&strip.height==128,"four-frame strip has 512x128 dimensions: "+key+" / "+action);
            }
        }
        Check(Resources.Load<Texture2D>("CharacterArt/Radar/Claude")!=null,"radar faces load");
        Check(Resources.Load<Texture2D>("CharacterArt/MainMenu")!=null,"main menu background loads");
        Check(Resources.Load<Texture2D>("CharacterArt/Room")!=null,"waiting-room background loads");
        PvpPlayer anim=new PvpPlayer(0,0,"test",Vector2.zero);
        Check(PvpCharacterArt.ActionOf(anim)==0,"idle strip");
        anim.moving=true;Check(PvpCharacterArt.ActionOf(anim)==1,"run strip");
        anim.firing=true;Check(PvpCharacterArt.ActionOf(anim)==2,"run-fire strip");
        anim.moving=false;Check(PvpCharacterArt.ActionOf(anim)==3,"stand-fire strip");
        anim.firing=false;anim.aimingGrenade=true;
        Check(PvpCharacterArt.ActionOf(anim)==4&&PvpCharacterArt.ThrowFrame(anim)==0,"aim holds throw pose");
        anim.aimingGrenade=false;
        for(int i=0;i<4;i++){
            anim.throwAnim=PvpCharacterArt.ThrowDuration*(1-(i+.5f)/4);
            Check(PvpCharacterArt.ThrowFrame(anim)==i,"throw sequence frame "+i);
        }
        PvpRun run=new PvpRun(2,new[]{"A","B"},new[]{7,1});
        Check(run.players[0].characterId==7&&run.players[1].characterId==1,"room roster selects two distinct character IDs");
        PvpSnapshot snapshot=JsonUtility.FromJson<PvpSnapshot>(JsonUtility.ToJson(run.Snapshot()));
        Check(snapshot.players[0].characterId==7&&snapshot.players[1].characterId==1,"selected character IDs survive authoritative snapshot serialization");
        PvpWirePacket packet=JsonUtility.FromJson<PvpWirePacket>(JsonUtility.ToJson(new PvpWirePacket{kind="room",characterIds=new[]{8,3,4,6}}));
        Check(packet.characterIds!=null&&packet.characterIds.Length==4&&packet.characterIds[1]==3,"room roster character choices survive network packet serialization");
        Debug.Log("PASS nine-character art pack loads + card/portrait/animation resources + multiplayer selection snapshot sync");
    }

    static void TestItemAudio(){
        var host=new PvpRun(2,new[]{"A","B"});
        var client=new PvpRun(2,new[]{"A","B"});
        var inputs=NewControls(host);
        var c=inputs[0];
        var heard=new List<PvpSoundEvents.Cue>();
        var events=new PvpSoundEvents((cue,slot,variant)=>heard.Add(cue));
        events.Read(client,0);
        Action sync=()=>{
            client.Apply(JsonUtility.FromJson<PvpSnapshot>(JsonUtility.ToJson(host.Snapshot())));
            events.Read(client,0);events.Read(client,0);
        };
        c.buyItem=4;inputs[1].buyItem=1;
        host.Tick(inputs);sync();
        Check(heard.Count==0,"failed purchase and remote purchase silent");
        inputs[1].buyItem=0;c.buyItem=1;host.Tick(inputs);sync();
        Check(heard.Count==1&&heard[0]==PvpSoundEvents.Cue.Buy,"local purchase once");
        c.buyItem=0;c.selectChanged=true;c.selectedItem=1;c.mousePressed=true;
        c.aim=host.players[0].pos+Vector2.right*100;
        host.Tick(inputs);sync();
        Check(heard.Count==1&&host.players[0].aimingGrenade,"aim has no sound");
        c.selectChanged=false;c.mousePressed=false;c.mouseReleased=true;
        host.Tick(inputs);c.mouseReleased=false;
        for(int i=0;i<6;i++)host.Tick(inputs);
        sync();
        Check(heard.Count==2&&heard[1]==PvpSoundEvents.Cue.Throw,"throw survives missed snapshots");
        var origin=host.grenades[0].to;
        for(int i=0;i<55;i++)host.Tick(inputs);
        sync();
        Check(heard.Count==3&&heard[2]==PvpSoundEvents.Cue.Flash&&client.players[0].flashOrigin==origin,"ding at explosion");
        host.players[0].blinkItems=1;host.players[0].selectedItem=3;
        host.players[1].pos=host.players[0].pos+Vector2.left*100;
        c.mousePressed=true;c.aim=host.players[1].pos;host.Tick(inputs);sync();
        Check(heard.Count==3,"blocked blink is silent");
        host.players[0].selectedItem=3;c.aim=host.players[0].pos+Vector2.right*100;
        host.Tick(inputs);sync();
        Check(heard.Count==4&&heard[3]==PvpSoundEvents.Cue.Blink,"valid blink plays exactly once");
        c.mousePressed=false;
        host.grenades.Add(new PvpGrenade{owner=0,kind=2,to=origin,total=.82f,ttl=.01f});
        host.Tick(inputs);sync();
        Check(heard.Count==4,"no flash ding for incendiary");
        Debug.Log("PASS item sound snapshots, throw, flash position, blink and purchase");
    }

    static void TestProfileResources(){
        var data=JsonUtility.FromJson<ArenaProfiles>(Resources.Load<TextAsset>("CharacterProfiles").text);
        Check(data.characters.Length==PvpCharacterArt.CharacterCount,"profile count");
        var keys=new HashSet<string>();
        foreach(var p in data.characters){
            Check(keys.Add(p.key)&&Resources.Load<Texture2D>("CharacterArt/Cards/"+p.key)!=null,"unique profile and card "+p.key);
            Check(!String.IsNullOrWhiteSpace(p.story)&&!String.IsNullOrWhiteSpace(p.weapon),"profile info "+p.key);
        }
        foreach(string name in new[]{"Album","Orbit","Logo","Panel","Tray"})
            Check(Resources.Load<Texture2D>("ArenaUI/"+name)!=null,"UI artwork "+name);
        foreach(string name in new[]{"Duel","Squad","Profile","Primary","Secondary"})
        foreach(string state in new[]{"","Hot","Down"}){
            var texture=Resources.Load<Texture2D>("ArenaUI/"+name+state);
            Check(texture!=null&&texture.width==480&&texture.height==120,"button plate "+name+state);
        }
        Debug.Log("PASS profiles and all button artwork states");
    }

    static void TestSoundEvents(){
        foreach(string name in new[]{"Rifle","Shotgun","Sniper","Kill","Capture","ReloadRifle","ReloadShotgun","ReloadSniper","Foot0","Foot1","Foot2","Foot3","Throw","Flash","Blink","Buy"}){
            AudioClip clip=Resources.Load<AudioClip>("PvpSfx/"+name);
            Check(clip!=null&&clip.length>.1f,"audio loads: "+name);
            if(name=="Rifle")Near(clip.length,.16f,.002f,"rifle transient length");
        }
        var root=new GameObject("Sound routing test");
        try{
            var game=root.AddComponent<PvpGame>();
            PrivateCall(game,"LoadSounds");
            var feet=PrivateGet<AudioSource[]>(game,"footSound");
            Check(root.GetComponent<AudioLowPassFilter>()==null,"no filter on listener or gunfire");
            var buses=new HashSet<GameObject>();
            foreach(var source in feet){
                Check(source&&source.GetComponent<AudioLowPassFilter>()&&buses.Add(source.gameObject)
                    &&source.GetComponents<AudioSource>().Length==1,"independent footstep filter per player");
            }
        }finally{UnityEngine.Object.DestroyImmediate(root);}
        int shots=0,steps=0,kills=0,mines=0,reloads=0,cancels=0;
        var events=new PvpSoundEvents((cue,slot,variant)=>{
            if(cue==PvpSoundEvents.Cue.Rifle)shots++;
            if(cue==PvpSoundEvents.Cue.Foot)steps++;
            if(cue==PvpSoundEvents.Cue.Kill)kills++;
            if(cue==PvpSoundEvents.Cue.Capture)mines++;
            if(cue==PvpSoundEvents.Cue.Reload)reloads++;
            if(cue==PvpSoundEvents.Cue.CancelReload)cancels++;
        });
        var match=new PvpRun(2,new[]{"A","B"});
        var c=NewControls(match);
        events.Read(match,0);
        Check(mines==0&&shots==0&&steps==0&&kills==0,"silent match start");
        c[0].move=Vector2.right;c[0].fireHeld=true;c[0].aim=match.players[0].pos+Vector2.right*200;
        for(int i=0;i<60;i++){match.Tick(c);events.Read(match,0);events.Read(match,0);}
        int fired=match.players[0].shots;
        Check(fired>0&&shots==fired&&steps==3,"one sound per shot and three steps despite duplicate reads");
        c[0].move=Vector2.zero;c[0].fireHeld=false;c[0].reload=true;
        match.Tick(c);events.Read(match,0);c[0].reload=false;
        Check(reloads==1&&match.players[0].reloadLeft>0,"manual reload emits one start event");
        c[0].reload=true;match.Tick(c);events.Read(match,0);c[0].reload=false;
        Check(reloads==1&&cancels==1&&match.players[0].reloadLeft==0,"manual reload cancel emits one stop event");
        c[0].dash=true;c[0].move=Vector2.left;
        for(int i=0;i<9;i++){match.Tick(c);events.Read(match,0);}
        Check(steps==5&&shots==fired,"dash has accelerated steps, no gunshot on reload");
        c[0].dash=false;c[0].move=Vector2.zero;
        match.players[0].blinkItems=1;match.Tick(c);events.Read(match,0);
        c[0].mousePressed=true;match.players[0].selectedItem=3;c[0].aim=match.players[0].pos+Vector2.right*100;
        match.Tick(c);events.Read(match,0);c[0].mousePressed=false;
        Check(match.players[0].blinkItems==0&&steps==5,"blink adds no footsteps");
        match.players[1].kills++;match.mines[1].ownerTeam=1;match.Tick(c);events.Read(match,0);
        Check(mines==0&&kills==0,"no positive cue for opponent events");
        match.players[0].kills++;match.mines[1].ownerTeam=0;match.Tick(c);events.Read(match,0);
        match.ticks--;events.Read(match,0);match.ticks++;events.Read(match,0);
        Check(mines==1&&kills==1,"friendly capture and local kill, stale packets ignored");
        var next=new PvpRun(4,new[]{"A","B","C","D"});
        events.Read(next,3);
        next.players[3].kills++;next.players[3].magazine--;next.players[3].shots++;next.mines[1].ownerTeam=1;
        next.ticks++;events.Read(next,3);events.Read(next,3);
        Check(mines==2&&kills==2&&shots==fired+1,"fresh 2v2 roster, red client cues");
        var fresh=new PvpRun(2,new[]{"A","B"});
        fresh.players[0].magazine=0;fresh.players[0].reloadLeft=PvpRun.Step;
        events.Read(fresh,0);c=NewControls(fresh);c[0].fireHeld=true;fresh.Tick(c);events.Read(fresh,0);
        Check(shots==fired+2&&fresh.players[0].magazine==29,"first shot after automatic reload");
        var autoRun=new PvpRun(2,new[]{"A","B"});autoRun.players[0].magazine=1;var ac=NewControls(autoRun);ac[0].fireHeld=true;ac[0].aim=autoRun.players[0].pos+Vector2.right*200;events.Read(autoRun,0);autoRun.Tick(ac);events.Read(autoRun,0);
        Check(reloads==2&&autoRun.players[0].reloadLeft>0,"empty magazine emits one automatic reload event");
        Near(PvpSoundEvents.FootstepAttenuation(0),1,.001f,"near footstep at full level");
        Check(PvpSoundEvents.FootstepAttenuation(350)<.6f&&PvpSoundEvents.FootstepAttenuation(780)==0,"footsteps attenuate with distance and fade out");
        Check(PvpSoundEvents.FootstepCutoff(600)<PvpSoundEvents.FootstepCutoff(100),"distant footsteps become more muffled");
        Debug.Log("PASS PVP sound clips, reload start/cancel, footstep distance, capture, kill and deduplication");
    }

    static void TestRangeAndFog(){
        foreach(int count in new[]{2,4,8,10}){
            var r=new PvpRun(count,null,null,null,count==2);
            var tower=r.forts[8];var p=r.players[0];
            p.pos=tower.pos+Vector2.right*501;
            r.Tick(null);
            Check(p.hp==100&&tower.nextShot==0&&r.Visible(1,p.pos),"501 is in vision but outside tower range");
            p.pos=tower.pos+Vector2.right*500;
            r.Tick(null);
            Check(p.hp==100&&tower.nextShot==41,"first shot telegraphed");
            for(int i=0;i<39;i++)r.Tick(null);
            Check(p.hp==72&&tower.nextShot==89,"500 boundary is in range");
        }
        var game=new GameObject("FogTest");
        try{
            game.SetActive(false);
            var view=game.AddComponent<PvpGame>();
            var r=new PvpRun(2,null,null,null,true);
            var p=r.players[0];
            PrivateSet(view,"run",r);
            PrivateCall(view,"SampleFog",p.pos-new Vector2(100,400));
            var opacity=PrivateGet<byte[]>(view,"fogOpacity");
            var levels=new HashSet<byte>(opacity);
            Check(levels.Contains(0)&&levels.Contains(156)&&levels.Count>=6,"soft fog with intermediate opacity");
            Check(!r.Visible(0,p.pos+Vector2.right*501),"visual blur cannot reveal enemies");
        }finally{UnityEngine.Object.DestroyImmediate(game);}
        Debug.Log("PASS fog feathering, hard LOS and 500/501 range in all modes");
    }

    static void TestSiege(){
        foreach(int size in new[]{2,4,8,10})foreach(int team in new[]{0,1})foreach(int lane in new[]{0,1}){
            var r=new PvpRun(size,null,null,null,size==2);
            Check(r.players.Length==size&&r.forts.Length==PvpRun.Guard+r.mines.Length&&r.mines.Length==(size==2?5:13),"roster, towers + crystals + map guard slots");
            Check(r.WorldW==(size==2?8640:size==4?17600:27200)&&r.WorldH==(size==2?5400:size==4?11000:17000),"map dimensions");
            for(int i=0;i<r.mines.Length;i++)Check(!r.Blocked(r.mines[i].pos,r.mines[i].radius),"mine "+i+" has a walkable capture area");
            for(int path=0;path<2;path++)for(int node=0;node<=8;node++)Check(!r.Blocked(r.LanePoint(path,node),34),"lane "+path+" node "+node+" is unobstructed");
            foreach(var p in r.players)Check(r.CanShop(p.id)&&!r.Blocked(p.pos),"all spawns valid");
            for(int i=0;i<6;i++){
                Fort left=r.forts[i],right=r.forts[i+6];
                Check(left.kind==0&&left.range==500&&right.range==500&&left.hp==1000&&right.hp==1000&&!r.Blocked(left.pos,35),"clear tower positions");
                Check(left.pos.x+right.pos.x==r.WorldW&&left.pos.y==right.pos.y,"tower symmetry");
            }
            Check(r.Towers(team,0)==3&&r.Towers(team,1)==3&&!r.Exposed(team),"two intact lanes");
            int first=team*6+lane*3,other=team*6+(1-lane)*3;
            var core=r.forts[12+team];
            foreach(var fort in r.forts)if(fort.kind==0){fort.pressureTicks=72;fort.nextShot=int.MaxValue;}
            Action<int,float> shoot=(i,damage)=>{
                if(i>=12)r.players[1-team==0?0:r.playerCount/2].pos=r.forts[i].pos;
                r.bullets.Add(new PvpBullet{pos=r.forts[i].pos+Vector2.down*5,team=1-team,ttl=1,damage=damage});
                r.Tick(null);
            };
            shoot(first,16);Check(r.forts[first].hp==1000,"inner tower is protected by outer tower");
            shoot(first+2,16);Check(Mathf.Abs(r.forts[first+2].hp-994.4f)<.1f,"opened tower takes 35% rifle damage");
            foreach(int index in new[]{first+2,first+1,other+2}){shoot(index,3000);Check(!r.forts[index].alive,"gun damage destroys open tower");}
            shoot(12+team,96);
            Check(!r.Exposed(team)&&core.hp==3000,"three kills split between lanes cannot unlock");
            shoot(first,3000);Check(!r.forts[first].alive,"inner tower destroyed");shoot(12+team,96);
            Check(r.Exposed(team)&&Mathf.Abs(core.hp-2942.4f)<.1f,"one whole lane opens crystal and core receives 60% rifle damage");
            shoot(12+team,5000);
            Check(r.ended&&r.winner==1-team,"crystal destruction ends game (ended="+r.ended+", winner="+r.winner+", core="+core.hp+", exposed="+r.Exposed(team)+")");
        }
        Debug.Log("PASS 16 siege cases: exactly two lanes, 3 towers per team per lane, mixed lane protection and win");
        var run=new PvpRun(10,null);
        Check(run.mines.Length==13&&run.mines[4].big&&run.Income(0)==3,"12 ordinary mines plus the central mine");
        for(int i=0;i<run.mines.Length;i++)if(i!=4){
            var p=run.mines[i].pos;bool paired=false;
            foreach(var q in run.mines)if(q!=run.mines[i]&&Mathf.Abs(p.x+q.pos.x-run.WorldW)<.1f&&Mathf.Abs(p.y-q.pos.y)<.1f)paired=true;
            Check(paired,"ordinary mines mirror around the central axis");
        }
        var a=run.players[0];a.pos=run.mines[4].pos;
        for(int i=0;i<899;i++)run.Tick(null);
        Check(run.mines[4].ownerTeam==-1,"full fifteen seconds");
        run.Tick(null);Check(run.Income(0)==5,"central mine adds two per second");
        a.pos=run.mines[0].pos;
        for(int i=0;i<300;i++)run.Tick(null);
        Check(run.Income(0)==6&&run.Income(1)==3,"normal mine adds one per second");
        float before=run.players[4].money;
        for(int i=0;i<60;i++)run.Tick(null);
        Check(run.players[4].money==before+6,"shared even for far teammate");
        var c=NewControls(run);
        a.money=10000;c[0].buyItem=20;run.Tick(c);Check(a.hp==100&&a.maxHp==104,"no upgrade healing");
        c[0].buyItem=21;for(int i=0;i<15;i++)run.Tick(c);
        Check(a.level==14,"upgrade cap");Near(a.staminaMax,10.2f,.001f,"stamina upgrades");
        c[0].buyItem=8;run.Tick(c);run.Tick(c);Check(a.carried==1,"no duplicate item");
        c[0]=new PvpInput{useSlot=1};run.Tick(c);
        Fort guard=run.forts[14];Check(guard.hp==150&&guard.range==300,"guard placement and reduced 300-unit range");
        var e=run.players[5];a.pos=run.Spawn(0,10);
        e.pos=guard.pos+Vector2.right*301;
        run.Tick(null);Check(e.hp==100&&run.Visible(0,e.pos),"guard sees but cannot shoot at 301");
        e.pos=guard.pos+Vector2.right*300;
        run.Tick(null);Check(e.hp==68,"guard shoots at 300");
        e.pos=guard.pos;
        for(int i=0;i<89;i++)run.Tick(null);
        Check(run.mines[0].progress==0,"guard blocks capture");
        Check(e.hp==68,"1.5 second interval");run.Tick(null);Check(e.hp==36,"second guard shot");
        var packed=PvpNet.Pack(JsonUtility.ToJson(run.Snapshot()));
        var snap=JsonUtility.FromJson<PvpSnapshot>(PvpNet.Decode(packed));
        Check(snap.players.Length==10&&snap.forts[14].hp==150&&snap.mines[4].big,"compressed 5v5 snapshot");
        Debug.Log("PASS economy and guard lock + 10-player compressed snapshot: "+packed.Length);
    }

    public static void TestScreenAndWall(){
        var r=new PvpRun(2,null,new[]{0,3});
        var a=r.players[0];var b=r.players[1];
        // Isolate both skills from the authored cover and unrelated turrets.
        r.mapWalls=Array.Empty<Rect>();
        foreach(var f in r.forts)f.hp=0;
        Vector2 middle=new Vector2(r.WorldW/2,r.WorldH/2),right=Vector2.right;
        a.pos=middle-right*120;b.pos=middle+right*120;
        var c=NewControls(r);c[0].cast=true;c[0].aim=b.pos;r.Tick(c);
        var wall=r.effects[0];
        Check(wall.pos==middle&&wall.hp==200&&a.readyAt==r.ticks+600,"half wall spawn and cooldown");
        Check(r.PlayerVisible(0,b)&&r.PlayerVisible(1,a),"both teams see across wall");
        foreach(var p in r.players){
            r.bullets.Add(new PvpBullet{pos=p.pos,origin=p.pos,owner=p.id,team=p.team,
                vel=(middle-p.pos).normalized*1750,damage=96,ttl=1});
        }
        for(int i=0;i<6;i++)r.Tick(null);
        Check(wall.hp==8&&a.hp==100&&b.hp==100&&r.bullets.Count==0,"both sniper shots stopped");
        c=NewControls(r);c[0].move=right;c[1].move=-right;
        for(int i=0;i<35;i++)r.Tick(c);
        c[0].dash=c[1].dash=true;r.Tick(c);
        for(int i=0;i<12;i++)r.Tick(null);
        Check(a.pos.x<=middle.x-26&&b.pos.x>=middle.x+26,"wall stops walks and dashes");
        a.pos=middle-right*120;b.pos=middle+right*120;
        var tower=r.forts[0];tower.pos=a.pos;tower.hp=1000;
        r.Tick(null);Check(b.hp==100&&tower.nextShot==0,"no automatic shots through half wall");
        r.effects.Add(new FieldEffect{kind=5,pos=middle,until=r.ticks+1});
        Check(!r.HasLineOfSight(a.pos,b.pos),"smoke still opaque");
        r.mapWalls=new[]{new Rect(middle.x-10,middle.y-30,20,60)};
        r.Tick(null);Check(!r.HasLineOfSight(a.pos,b.pos),"map cover still opaque");
        r.mapWalls=Array.Empty<Rect>();
        r.bullets.Add(new PvpBullet{pos=middle,owner=1,team=1,damage=16,ttl=1});
        r.Tick(null);Check(wall.hp<=0&&b.hp==100,"wall break starts lock");Advance(r,39);Check(b.hp==72,"broken wall restores 28-damage tower fire");
        tower.hp=0;a.pos=middle-right*1200;b.pos=middle;b.hp=100;
        b.markEnd=r.ticks+200;c=NewControls(r);c[1].cast=true;r.Tick(c);
        int start=r.ticks;
        Check(b.markEnd==0&&b.screenEnd==start+360&&b.readyAt==start+900,"screen cleanses, 6s/15s");
        Check(r.PlayerVisible(1,b)&&!r.PlayerVisible(0,b),"team visibility");
        foreach(int kind in new[]{9,10}){
            r.wards.Add(new PvpWard{pos=middle,kind=kind,team=0,expiresAt=int.MaxValue});
            Check(r.Visible(0,b.pos)&&!r.PlayerVisible(0,b),"ward reveals only terrain "+kind);
            r.wards.Clear();
        }
        a.scoutPos=middle;a.scoutEnd=r.ticks+100;
        Check(r.Visible(0,b.pos)&&!r.PlayerVisible(0,b),"scout cannot spot GPT");
        PrivateCall(r,"BreakScout",a,1);
        Check(b.markEnd==0,"no scout retaliation mark");
        a.characterId=7;a.readyAt=0;c=NewControls(r);c[0].target=1;c[0].cast=true;r.Tick(c);
        Check(b.markEnd==0,"no pending Seedance mark");
        a.characterId=6;a.readyAt=0;r.Tick(c);
        Check(a.scanEnd>r.ticks&&!r.Marked(0,b),"Qwen scan blocked");
        var guard=r.forts[PvpRun.Guard];
        guard.team=0;guard.pos=middle-right*200;guard.hp=150;guard.nextShot=0;r.Tick(null);
        Check(r.Visible(0,b.pos)&&!r.PlayerVisible(0,b)&&!r.RadarVisible(0,b)&&guard.nextShot==0,"guard cannot spot screened GPT");
        a.pos=middle-right*100;r.Tick(null);
        Check(r.PlayerVisible(0,b)&&r.RadarVisible(0,b)&&guard.nextShot==0,"direct player sight relayed");
        a.pos=middle-right*1200;guard.hp=0;
        r.bullets.Add(new PvpBullet{pos=b.pos,owner=0,team=0,damage=16,ttl=1});
        r.Tick(null);Check(b.hp==84,"screen does not mitigate rifle");
        guard.hp=150;
        var replica=new PvpRun(2,null);
        replica.Apply(JsonUtility.FromJson<PvpSnapshot>(PvpNet.Decode(PvpNet.Pack(JsonUtility.ToJson(r.Snapshot())))));
        Check(replica.players[1].screenEnd==b.screenEnd&&!replica.PlayerVisible(0,replica.players[1])
            &&!replica.Marked(0,replica.players[1]),"screen replicated");
        while(r.ticks<start+359)r.Tick(null);
        Check(r.Jammed(b)&&b.hp==84&&b.markEnd==0,"last screened tick");
        r.Tick(null);
        Check(r.ticks==start+360&&!r.Jammed(b)&&b.hp==52&&guard.nextShot==r.ticks+90&&b.markEnd==0&&r.PlayerVisible(0,b),"guard and sight resume after screen");
        guard.hp=0;
        while(r.ticks<start+898)r.Tick(null);
        c=NewControls(r);c[1].cast=true;r.Tick(c);Check(!r.Jammed(b),"cannot recast before cooldown");
        r.Tick(c);Check(r.Jammed(b),"recast exactly at 15s");
        PrivateCall(r,"Damage",b,96f,0,right);
        Check(!b.alive&&b.screenEnd==0,"death clears screen");
        Debug.Log("PASS half wall, screening, hostile sensors, combat and network replication");
    }

    static void TestTowerRadar(){
        foreach(int size in new[]{2,4,8,10}){
            var r=new PvpRun(size,null,null,null,size==2);
            r.mapWalls=Array.Empty<Rect>();
            var tower=r.forts[2];var gpt=r.players[size/2];var ally=r.players[0];
            gpt.characterId=3;gpt.pos=tower.pos+Vector2.right*500;tower.pressureTicks=72;
            var c=NewControls(r);c[gpt.id].cast=true;r.Tick(c);
            Advance(r,39);Check(gpt.hp==72&&tower.nextShot==r.ticks+48,"screened GPT shot at 500");
            Check(r.PlayerVisible(0,gpt)&&!r.RadarVisible(0,gpt),"tower sight is battlefield only");
            r.bullets.Add(new PvpBullet{pos=tower.pos,team=gpt.team,owner=gpt.id,ttl=1,damage=16});
            r.Tick(null);
            Check(r.AlertTower()==tower&&tower.hp==994.4f&&r.towerAlertNumber==1&&r.towerAlertUntil==r.ticks+150,
                  "screened tower hit raises public alert");
            r.message="other event";
            var replica=new PvpRun(size,null,null,null,size==2);
            replica.Apply(JsonUtility.FromJson<PvpSnapshot>(PvpNet.Decode(PvpNet.Pack(JsonUtility.ToJson(r.Snapshot())))));
            Check(replica.AlertTower()==replica.forts[2]&&replica.AlertTower().hp==994.4f&&
                !replica.RadarVisible(0,replica.players[gpt.id]),"public alert without remote portrait");
            ally.pos=gpt.pos+Vector2.right*90;
            Check(r.RadarVisible(0,gpt),"direct squad sight overrides tower-only radar restriction");
            ally.pos=r.Spawn(0,size);gpt.screenEnd=r.ticks;
            Check(r.RadarVisible(0,gpt),"tower radar returns after screen");
            r.ticks=r.towerAlertUntil;Check(r.AlertTower()==null,"alert timer expires");
        }
        var go=new GameObject("RadarLayoutTest");
        try{
            go.SetActive(false);
            var view=go.AddComponent<PvpGame>();
            var r=new PvpRun(10,null);PrivateSet(view,"run",r);PrivateCall(view,"ResetControls");
            var positions=PrivateGet<Vector2[]>(view,"pinCenters");
            var slots=PrivateGet<int[]>(view,"pinSlots");
            r.mapWalls=Array.Empty<Rect>();
            foreach(var origin in new[]{r.Crystals[0],r.Crystals[1],r.mapMines[4]}){
                foreach(var p in r.players)p.pos=origin;
                PrivateCall(view,"LayoutRadarPins");
                Check(PrivateGet<int>(view,"pinCount")==10,"all ten overlapping players represented");
                for(int i=0;i<10;i++){
                    Check((int)PrivateCall(view,"RadarPinAt",positions[i])==slots[i],"portrait hit test");
                    for(int j=0;j<i;j++)Check(Vector2.Distance(positions[i],positions[j])>=22,"portrait spacing");
                }
            }
            PrivateCall(view,"UpdatePointer",positions[2],true,false);
            Check(PrivateGet<Vector2>(view,"cam")==r.Camera(r.mapMines[4]),"displaced pin inspects real position");
            PrivateCall(view,"UpdatePointer",new Vector2(10,10),false,false);
            for(int i=5;i<10;i++)r.players[i].pos=r.Crystals[1];
            r.players[5].markEnd=120;r.players[6].screenEnd=120;r.players[6].markEnd=120;
            r.players[1].hp=0;
            PrivateCall(view,"LayoutRadarPins");
            Check(PrivateGet<int>(view,"pinCount")==5&&slots[4]==5,"no hidden or dead pins, marked target shown");
        }finally{UnityEngine.Object.DestroyImmediate(go);}
        Debug.Log("PASS tower-only screen, public alerts and radar portrait layout");
    }

    static void TestAbilities(){
        var run=new PvpRun(2,null,new[]{0,3});var a=run.players[0];var b=run.players[1];
        void CastAt(int id,int target=1){
            var controls=NewControls(run);controls[id].cast=true;controls[id].target=target;
            controls[id].aim=run.players[id].pos+Vector2.right*150;
            run.Tick(controls);
        }
        a.pos=run.CenterMine.pos;CastAt(0);Check(run.effects.Count==1&&run.effects[0].hp==200,"Claude half wall");
        CastAt(1);Check(run.Jammed(b)&&!run.PlayerVisible(0,b),"GPT screen in fog");
        PrivateCall(run,"Damage",b,50f,0,Vector2.left);Near(b.hp,50,.01f,"no screen damage reduction");
        b.screenEnd=0;
        a.characterId=7;a.readyAt=0;CastAt(0);
        Check(run.Marked(0,b)&&a.readyAt==run.ticks+900,"Seedance global mark");
        a.characterId=6;a.readyAt=b.markEnd=0;CastAt(0);Check(run.Marked(0,b),"Qwen scan");
        a.characterId=1;a.readyAt=0;a.hp=50;CastAt(0);
        for(int i=0;i<345;i++)run.Tick(null);
        Check(a.hp==75&&run.effects.Count==1,"five self heal ticks, expires, wall persists");
        a.characterId=5;a.readyAt=0;a.scanEnd=0;b.pos=a.pos+Vector2.right*220;CastAt(0);
        for(int i=0;i<8;i++)run.Tick(null);
        Check(run.Marked(0,b)&&run.arrows.Count==1&&a.readyAt==run.ticks+1192&&run.effects.Count==1,"Kimi arrow marks an enemy on its path for five seconds and has a twenty-second cooldown");
        a.characterId=2;b.Add(6);PrivateCall(run,"Damage",b,200f,0,Vector2.left);
        Check(a.capacity==5&&a.bag[0]==6&&b.bag[0]==0,"GLM loot");
        var c=NewControls(run);b.money=40;c[1].buyItem=33;c[0].useSlot=1;
        float income=(run.ticks+1)%60==0?run.Income(b.team):0;
        run.Tick(c);Check(b.weaponId==2&&b.money==income&&a.staminaMax==6,"respawn gun and milk");
        for(int i=0;i<601;i++)run.Tick(null);
        Check(a.stamina==5&&a.staminaMax==5&&b.magazine==1,"milk clamp and sniper respawn");
        run=new PvpRun(2,null,new[]{4,8});a=run.players[0];b=run.players[1];
        b.pos=a.pos+Vector2.right*80;CastAt(0);
        c=NewControls(run);c[0].aim=b.pos;c[0].fireHeld=true;run.Tick(c);
        for(int i=0;i<190;i++)run.Tick(null);
        Near(b.hp,78,.01f,"16 plus six bleed ticks");
        var origin=b.pos;CastAt(1);int expires=run.ticks+420;
        c=NewControls(run);c[1].fireHeld=true;c[1].aim=a.pos;c[1].move=Vector2.right;c[1].dash=true;
        for(int i=0;i<150;i++)run.Tick(c);
        Check(b.pos==origin&&b.magazine==30&&b.scoutEnd==expires&&b.scoutPos.x>origin.x+500,"scout locks body, shares vision");
        Check(run.Visible(1,b.scoutPos)&&b.stamina==5,"scout sight and no dash");
        run.bullets.Add(new PvpBullet{pos=b.scoutPos,owner=0,team=0,ttl=1,damage=16});
        run.Tick(null);
        Check(b.scoutEnd==0&&b.hp==78&&a.markEnd==run.ticks+300&&run.Marked(1,a),"scout marks shooter for 5 seconds");
        b.readyAt=0;CastAt(1);
        for(int i=0;i<419;i++)run.Tick(null);
        Check(b.scoutEnd>run.ticks&&!run.Marked(1,a),"scout active at tick 419, mark expired");
        run.Tick(null);Check(b.scoutEnd==run.ticks,"scout expires at seven seconds");
        var tr=new PvpRun(1,null);tr.PlaceDummy(tr.players[0].pos+Vector2.right*100);
        Check(tr.players[1].alive&&tr.CanBuy(0,4),"training dummy and unlimited shopping");
        Debug.Log("PASS nine abilities, visibility, respawn, milk and training");
    }

    static void TestSquad(){
        var order=(int[])typeof(PvpGame).GetField("StoreOrder",BindingFlags.Static|BindingFlags.NonPublic).GetValue(null);
        int[] prices={350,250,300,800,350,200,350,300,200,100,150,100};
        Check(order.Length==12&&Array.IndexOf(order,7)<0&&Array.IndexOf(order,12)<0,"store excludes retired toolbox and central grenade");
        foreach(int count in new[]{8,10}){
            var shop=new PvpRun(count,null);
            Check(shop.players[0].money==300&&!shop.CanBuy(0,7),"squad starts with 300");
            for(int i=0;i<order.Length;i++)Check(shop.ItemPrice(order[i])==(count==10?prices[i]:prices[i]*4/5),"shop price "+i);
            Check(shop.ItemPrice(12)==0&&!shop.CanBuy(0,12),"central grenade cannot be purchased in squad modes");
        }
        foreach(string icon in new[]{"grenade","smoke","medkit","stealthward","controlward","scanner"})
            Check(Resources.Load<Texture2D>("ItemIcons/"+icon)!=null,"load "+icon);
        foreach(int count in new[]{2,4}){
            var small=new PvpRun(count,null);var q=small.players[0];
            Check(q.money==20&&small.ItemPrice(1)==15&&!small.CanBuy(0,7)&&!small.CanBuy(0,12),"legacy prices");
            var foe=small.players[count-1];
            PrivateCall(small,"Damage",foe,200f,0,Vector2.left);
            foe.hp=100;foe.respawn=0;
            PrivateCall(small,"Damage",foe,200f,0,Vector2.left);
            Check(q.money==32,"legacy kills");
        }
        var r=new PvpRun(10,null);var a=r.players[0];var b=r.players[5];var tower=r.forts[8];
        void Tick(PvpInput input){r.Tick(new[]{input});}
        void Hit(PvpPlayer target,int source,float amount=200){PrivateCall(r,"Damage",target,amount,source,Vector2.left);}
        Hit(b,0);Check(a.money==600&&a.kills==1,"squad first kill reward");
        r=new PvpRun(10,null);a=r.players[0];b=r.players[5];b.pos=a.pos+Vector2.right*200;
        for(int i=1;i<=4;i++)a.Add(i);
        Tick(new PvpInput{buyItem=9});Check(!r.CanBuy(0,10),"no mixed vision items");
        Tick(new PvpInput{buyItem=9});a.money=200;
        Check(a.carried==4&&a.visionCount==2&&!r.CanBuy(0,9),"dedicated cap independent of full inventory");
        Tick(new PvpInput{useVision=true,aim=b.pos});
        Check(r.wards[0].expiresAt==r.ticks+7200&&!r.WardSeen(1,r.wards[0]),"hidden ward lasts two minutes");
        var c=NewControls(r);c[5].buyItem=11;b.AddVision(11);c[5].useVision=true;r.Tick(c);
        Check(b.sweepEnd>r.ticks&&r.WardSeen(1,r.wards[0])&&r.wards.Count==1,"scanner reveals without placing");
        a.RemoveVision();Tick(new PvpInput{buyItem=10});Tick(new PvpInput{useVision=true,aim=a.pos});
        Check(r.wards[1].hp==120&&r.WardSeen(1,r.wards[1]),"control ward");
        r.bullets.Add(new PvpBullet{team=1,owner=5,pos=a.pos,ttl=2,damage=120});
        r.Tick(null);r.Tick(null);Check(r.wards.Count==1&&a.hp==100,"ward destructible");

        r=new PvpRun(8,null);a=r.players[0];tower=r.forts[8];a.pos=tower.pos+Vector2.right*400;
        Advance(r,39);Check(a.hp==100,"39 ticks before fire");r.Tick(null);Check(a.hp==72&&tower.nextShot==88,"automatic tower shot interval");
        for(int i=0;i<47;i++)r.Tick(null);
        Check(a.hp==72,"no early shot");r.Tick(null);Check(a.hp==44,"tower shoots at .8 s");
        a.invulnerable=1;a.Add(13);
        Tick(new PvpInput{useSlot=1,mousePressed=true,aim=(a.pos+tower.pos)*.5f});
        for(int i=0;i<100;i++)r.Tick(null);
        Check(r.flames.Count==0&&!r.HasLineOfSight(a.pos,tower.pos)&&a.hp==44,"smoke prevents tower shot");
        int expiry=r.effects[0].until;
        r.ticks=expiry-1;r.Tick(null);
        Check(a.hp==44&&tower.nextShot==r.ticks+39,"fresh lock after smoke");Advance(r,39);
        Check(r.HasLineOfSight(a.pos,tower.pos)&&a.hp==16,"tower reacquires on smoke expiry");
        Debug.Log("PASS squad store, kills, inventory, vision, smoke and towers");
    }

    static void TestGrenadeModePrices(){
        foreach(int count in new[]{2,4,8,10}){
            var run=new PvpRun(count,null);var player=run.players[0];
            Check(run.ItemPrice(12)==0&&!run.CanBuy(0,12)&&!player.Add(12),"central grenade is unavailable to shop and inventory in mode "+count);
        }
        var go=new GameObject("CentralGrenadeHotkeyTest");
        try{
            var game=go.AddComponent<PvpGame>();
            var keys=PrivateGet<KeyCode[]>(game,"bindings");
            Check(keys[7]==KeyCode.Q,"Q is the default independent grenade key");
        }finally{UnityEngine.Object.DestroyImmediate(go);}
        Debug.Log("PASS central grenade is not purchasable in any mode and has a Q hotkey");
    }

    static void TestCentralGrenade(){
        var run=new PvpRun(10,null);
        var mine=run.CenterMine;
        var first=run.players[0];
        var carrier=run.players[1];
        for(int i=2;i<5;i++){run.players[i].hp=40;run.players[i].dummy=true;}
        first.hp=60;carrier.hp=82;
        first.pos=carrier.pos=mine.pos;
        for(int item=1;item<=4;item++)carrier.Add(item);
        Advance(run,899);
        Check(!run.CenterLocked&&!carrier.hasCentralGrenade,"no early award before 15 seconds");
        run.Tick(null);
        Check(mine.ownerTeam==0&&carrier.hasCentralGrenade&&!first.hasCentralGrenade,
            "central capture awards the grenade to the same-team player with most current HP (team "+mine.ownerTeam+", p0 "+first.hp+"/"+first.hasCentralGrenade+", p1 "+carrier.hp+"/"+carrier.hasCentralGrenade+", progress "+mine.progress+")");
        Check(run.CenterLocked&&run.ItemPrice(12)==0&&!carrier.Add(12),
            "captured center remains locked and the grenade uses a separate inventory slot");
        Check(carrier.carried==4&&carrier.hasCentralGrenade,"full inventory does not block the central grenade");

        var enemy=run.players[5];
        enemy.pos=mine.pos;
        PrivateCall(run,"Damage",carrier,200f,5,Vector2.left);
        Check(run.pickups.Count==1&&run.centralGrenadeDrops==1&&mine.ownerTeam==0,
            "first carrier death drops the grenade while the center remains locked");
        first.pos=run.Spawn(first.id,run.playerCount);
        for(int item=1;item<=4;item++)enemy.Add(item);
        run.Tick(null);
        Check(enemy.hasCentralGrenade&&enemy.carried==4&&run.pickups.Count==0,
            "the opposing team can collect the grenade even with a full inventory (pos="+enemy.pos+", alive="+enemy.alive+", held="+enemy.hasCentralGrenade+", drops="+run.pickups.Count+")");
        for(int t=0;t<15*PvpRun.Hz;t++)run.Tick(null);
        Check(mine.ownerTeam==0&&mine.progress==0&&enemy.hasCentralGrenade,"enemy carrying the grenade cannot recapture center");
        var replica=new PvpRun(10,null);
        replica.Apply(JsonUtility.FromJson<PvpSnapshot>(PvpNet.Decode(PvpNet.Pack(JsonUtility.ToJson(run.Snapshot())))));
        Check(replica.players[5].hasCentralGrenade&&replica.CenterLocked&&replica.centralGrenadeDrops==1,
            "carrier and center lock replicate through snapshots");

        var next=run.players[6];next.pos=mine.pos;
        PrivateCall(run,"Damage",enemy,200f,0,Vector2.left);
        run.Tick(null);
        Check(next.hasCentralGrenade&&run.centralGrenadeDrops==2,"second drop can be collected by another player");
        PrivateCall(run,"Damage",next,200f,0,Vector2.left);
        Check(!run.CenterLocked&&run.centralGrenadeDrops==0&&run.pickups.Count==0,
            "third drop destroys the grenade and makes the center neutral");

        run=new PvpRun(10,null);
        mine=run.CenterMine;mine.ownerTeam=0;
        first=run.players[0];first.pos=mine.pos;first.hasCentralGrenade=true;
        var guard=run.forts[PvpRun.Guard+PvpRun.CenterIndex];guard.team=0;guard.hp=150;
        run.Tick(new[]{new PvpInput{useSlot=PvpRun.GrenadeSlot,mousePressed=true,aim=mine.pos+Vector2.right*1000}});
        Check(!run.CenterLocked&&!first.hasCentralGrenade&&run.grenades.Count==1&&run.grenades[0].kind==4,
            "Q-slot grenade fires and immediately resets the center");
        Check(!guard.alive&&guard.team==-1&&mine.progress==0,"release removes the old guard and starts neutral");
        run.Tick(null);
        Check(mine.progress==1,"center can be captured again after launch, before impact");

        foreach(int size in new[]{1,2,4,8,10}){
            var r=new PvpRun(size,null,null,null,size==2);
            var m=r.CenterMine;m.capturingTeam=0;m.progress=(r.LargeEconomy?15:20)*PvpRun.Hz-1;
            r.players[0].pos=m.pos;
            r.Tick(null);
            var holders=Array.FindAll(r.players,p=>p.hasCentralGrenade);
            Check(holders.Length==1&&holders[0].team==0,"one award across all modes including ties");
            r.Disconnect(holders[0].id);
            Check(r.CenterLocked&&r.pickups.Count==1&&!holders[0].hasCentralGrenade,"disconnect drops the unique grenade");
        }
        Debug.Log("PASS central grenade assignment, full-bag pickup, three-drop limit, neutral reset and snapshot");
    }

    static void TestKimiArrow(){
        var run=new PvpRun(10,null);
        var shooter=run.players[0];
        var firstEnemy=run.players[5];
        var screenedEnemy=run.players[6];
        Vector2 center=new Vector2(run.WorldW*.5f,run.WorldH*.5f);
        shooter.characterId=5;shooter.pos=center-new Vector2(1800,0);
        firstEnemy.pos=center+new Vector2(950,0);
        screenedEnemy.pos=center+new Vector2(1750,0);screenedEnemy.screenEnd=run.ticks+600;
        run.players[7].pos=center+new Vector2(0,90);
        run.players[8].pos=center+new Vector2(0,-91);
        var controls=NewControls(run);
        controls[0].cast=true;controls[0].aim=center+new Vector2(5000,0);
        run.Tick(controls);
        Near((run.arrows[0].pos-shooter.pos).magnitude,1800f/PvpRun.Hz,.01f,"Kimi arrow speed");
        for(int i=0;i<120;i++)run.Tick(null);
        Check(run.Marked(0,firstEnemy)&&run.arrows.Count==1,
            "arrow reveals an enemy more than 420 units away along its path");
        Check(!run.Marked(0,screenedEnemy),"GPT screen blocks the arrow's information reveal");
        Check(run.Marked(0,run.players[7])&&!run.Marked(0,run.players[8]),"90-unit inclusive detection boundary");
        Check(run.RadarVisible(0,firstEnemy)&&!run.PlayerVisible(0,firstEnemy),"arrow only reveals on allied radar");
        Check(shooter.readyAt==1201,"Kimi arrow cooldown is twenty seconds");
        var clone=new PvpRun(10,null);
        clone.Apply(JsonUtility.FromJson<PvpSnapshot>(PvpNet.Decode(PvpNet.Pack(JsonUtility.ToJson(run.Snapshot())))));
        Check(clone.arrows.Count==1&&clone.Marked(0,clone.players[5])&&clone.arrows[0].hitMask==run.arrows[0].hitMask,
            "arrow and its reveal state replicate to clients");
        int expiry=firstEnemy.markEnd;
        Check(expiry==89+5*PvpRun.Hz,"first contact starts a single five-second mark");
        while(run.ticks<expiry-1)run.Tick(null);
        Check(run.Marked(0,firstEnemy),"mark persists until the last tick");
        run.Tick(null);
        Check(!run.Marked(0,firstEnemy),"mark expires after five seconds");
        for(int i=0;i<200;i++)run.Tick(null);
        Check(run.arrows.Count==0,"arrow despawns at the far map boundary");
        Debug.Log("PASS Kimi unlimited map-length arrow, five-second enemy reveal, screen and network snapshot");
    }

    static void TestArmorAndCore(){
        var r=new PvpRun(10,null);
        var a=r.players[0];var f=r.forts[8];var core=r.forts[PvpRun.Core+1];
        void Hit(Fort fort,float value,bool grenade=false)=>PrivateCall(r,"DamageBuilding",fort,value,0,grenade);
        a.invulnerable=30;a.pos=f.pos+Vector2.right*350;
        Advance(r,71);Check(f.pressureTicks==71,"continuous pressure");
        Hit(f,500);Check(f.hp==1000,"high damage gun cannot bypass armor");
        Hit(f,400,true);Check(f.hp==900,"armored grenade");
        a.scoutPos=a.pos;a.scoutEnd=r.ticks+120;a.pos=r.Crystals[0];r.Tick(null);
        Check(f.pressureTicks==0&&f.lockScout,"scout draws fire but cannot sustain pressure");
        a.scoutEnd=0;a.pos=f.pos+Vector2.right*350;Advance(r,72);
        Hit(f,400,true);Check(f.hp==500,"breached grenade");
        a.pos=r.Crystals[0];Advance(r,179);Check(f.pressureTicks==72,"armor grace");
        r.Tick(null);Check(f.pressureTicks==0&&f.hp==500,"armor restored without hp");
        foreach(int index in new[]{8,7,6}){
            a.pos=r.forts[index].pos;Advance(r,72);Hit(r.forts[index],3000);
        }
        Check(r.players[1].money==300+r.ticks/60*3+450,"team receives tower rewards");
        Hit(core,400,true);Check(core.hp==3000,"crystal requires a player even for grenade");
        a.pos=core.pos;Hit(core,400,true);Hit(core,100);
        Check(core.hp==2540&&core.alarmEnd==r.ticks+150,"crystal alarm and damage");
        var copy=new PvpRun(10,null);copy.Apply(JsonUtility.FromJson<PvpSnapshot>(JsonUtility.ToJson(r.Snapshot())));
        Check(copy.forts[PvpRun.Core+1].alarmEnd==core.alarmEnd,"crystal alert replication");
        Debug.Log("PASS armor timing, scout, rewards and crystal alarm");
    }
    static void TestReviewCombat(){
        var r=new PvpRun(10,null);var a=r.players[0];var b=r.players[5];var c=NewControls(r);
        a.pos=r.CenterMine.pos;b.pos=a.pos+Vector2.right*80;
        b.shieldTime=2;
        for(int i=0;i<8;i++){
            var pos=b.pos-Vector2.right*(i<4?25:40);
            r.bullets.Add(new PvpBullet{pos=pos,origin=a.pos,vel=Vector2.right*780,weaponId=1,shot=5,owner=0,team=0,ttl=1});
        }
        r.Tick(null);Near(b.hp,36,.01f,"first four shielded pellets");
        r.Tick(null);Near(b.hp,12,.01f,"eight pellets in two frames deal 88");
        b.hp=100;PrivateCall(r,"Damage",b,96f,0,Vector2.left);Near(b.hp,40.8f,.01f,"shielded sniper");
        b.shieldTime=0;b.streak=4;PrivateCall(r,"Damage",b,100f,1,Vector2.left);
        Check(a.money==400&&a.assists==1&&r.players[1].money==1050,"one assist and 450 shutdown");
        c[5].buyItem=33;r.Tick(c);Check(b.weaponId==2&&b.money==150,"respawn gun price");
        r.Equip(a,1);a.magazine=2;c[0].reload=true;r.Tick(c);
        Advance(r,40);Check(a.magazine==2,"shotgun preparation and first shell not early");
        r.Tick(null);Check(a.magazine==3,"first shell at 42 ticks");
        Advance(r,18);Check(a.magazine==4,"second shell at 60 ticks");
        c[0].reload=false;c[0].aim=a.pos+Vector2.right*300;c[0].fireHeld=true;r.Tick(c);
        Check(a.magazine==3&&a.reloadLeft==0&&r.bullets.Count==8,"interrupt and keep loaded shells");
        Near(AngleOf(r.bullets[0]),-8.4f,.01f,"fixed first pellet");
        Near(AngleOf(r.bullets[7]),8.4f,.01f,"fixed last pellet");
        r.Equip(a,0);r.bullets.Clear();int shots=a.shots;
        for(int i=0;i<108;i++)r.Tick(c);
        Check(a.shots==shots+10,"rifle retains sub-tick cadence");r.Tick(c);Check(a.shots==shots+11,"eleventh shot exactly 1.8 seconds later");
        r.Equip(a,2);r.bullets.Clear();c[0].scope=true;c[0].fireHeld=false;
        for(int i=0;i<14;i++)r.Tick(c);
        Check(a.scopeTime<.25f,"sniper settling");
        c[0].fireHeld=true;r.Tick(c);Near(AngleOf(r.bullets[0]),0,.001f,"settled sniper");
        Check(a.shotRevealEnd>r.ticks&&r.RadarVisible(1,a),"sniper shot reveals position");
        Debug.Log("PASS cross-tick shield, economy, sequential reload, rifle cadence and sniper");
    }
    static void TestReviewSupport(){
        var r=new PvpRun(10,null);var a=r.players[0];var b=r.players[5];var m=r.mines[0];
        a.pos=m.pos;Advance(r,80);b.pos=m.pos;Advance(r,200);
        Check(m.progress==80,"contested progress frozen");
        a.pos=r.Crystals[0];b.pos=r.Crystals[1];Advance(r,180);Check(m.progress==80,"abandonment grace");
        r.Tick(null);Check(m.progress==79,"progress decays");
        a.hp=40;a.pos=r.CenterMine.pos;a.Add(14);
        var use=new[]{new PvpInput{useSlot=1,move=Vector2.right,dash=true,fireHeld=true}};
        r.Tick(use);Near(a.pos.x-r.CenterMine.pos.x,110f/60,.01f,"medkit movement");
        Check(a.shots==0&&a.dashLeft==0&&a.medEnd>r.ticks,"medkit restrictions");
        PrivateCall(r,"Damage",a,5f,5,Vector2.right);
        Check(a.medEnd==0&&a.Index(14)>=0,"interrupted medkit retained");
        r.Tick(use);Advance(r,119);Check(a.hp==35,"no early healing");
        r.Tick(null);Check(a.hp==70&&a.Index(14)<0,"completion heals once");
        a.Add(6);a.stamina=0;r.Tick(new[]{new PvpInput{useSlot=1}});
        Near(a.stamina,3+PvpRun.Step,.01f,"milk burst");Advance(r,60);Near(a.stamina,4.3167f,.01f,"milk recovery");
        for(int i=0;i<2;i++)r.effects.Add(new FieldEffect{kind=1,pos=a.pos,team=0,next=r.ticks+1,until=r.ticks+300});
        r.Tick(null);Check(a.hp==75,"overlapping healing does not stack");
        a.pos=r.Crystals[0];r.Tick(new[]{new PvpInput{fireHeld=true,aim=a.pos+Vector2.right*90}});
        Advance(r,179);Check(a.hp==75,"attacking cancels base recovery");
        r.Tick(null);Near(a.hp,75.25f,.01f,"base recovery at three seconds");
        Debug.Log("PASS mine contest, medical interruption, milk, healing and base recovery");
    }
    static void TestRoutesAndVisibility(){
        foreach(int count in new[]{1,4,8,10}){
            var game=new PvpRun(count,null);var p=game.players[0];
            Advance(game,180);
            foreach(var road in game.routes){
                for(int i=0;i<=60;i++)Check(!game.Blocked(Vector2.Lerp(road.start,road.end,i/60f)),"clear support route");
                p.pos=(road.start+road.end)/2;
                Check(game.TravelSpeed(p)==(road.team<0?1.5f:road.team==0?2:1),"route access");
            }
            foreach(var pad in game.launchers){
                p.pos=pad.start;
                game.Tick(new[]{new PvpInput{move=(pad.end-pad.start).normalized}});
                Check(p.launchEnd>game.ticks,"landing warning");
                Advance(game,180);Near(Vector2.Distance(p.pos,pad.start),900,.02f,"launch distance");
            }
        }
        var r=new PvpRun(10,null);var a=r.players[0];var b=r.players[5];
        b.pos=r.CenterMine.pos;a.pos=b.pos-Vector2.right*180;
        r.mapGrass=new[]{new Rect(b.pos.x-80,b.pos.y-80,160,160)};
        Check(!r.PlayerVisible(0,b),"grass hides enemy");
        b.markEnd=120;Check(r.RadarVisible(0,b)&&!r.PlayerVisible(0,b),"mark grants radar only");
        a.pos=b.pos-Vector2.right*60;Check(r.PlayerVisible(0,b),"same grass");
        a.pos=b.pos-Vector2.right*180;
        r.wards.Add(new PvpWard{pos=b.pos,team=0,expiresAt=500});
        Check(r.PlayerVisible(0,b),"inside ward");
        r.wards.Clear();var controls=NewControls(r);controls[5].fireHeld=true;controls[5].aim=b.pos+Vector2.up*100;
        r.Tick(controls);Advance(r,89);Check(r.PlayerVisible(0,b),"last grass exposure tick");
        r.Tick(null);Check(!r.PlayerVisible(0,b),"grass concealment returns");
        Debug.Log("PASS routes, launch pads, grass and radar separation");
    }
    static void TestLocalRoom(){
        var first=new GameObject("Host");var second=new GameObject("Client");
        first.SetActive(false);second.SetActive(false);
        var host=first.AddComponent<PvpGame>();var guest=second.AddComponent<PvpGame>();
        using(var server=new PvpNet())using(var client=new PvpNet()){
            try{
                PrivateSet(host,"soundEvents",new PvpSoundEvents((cue,slot,index)=>{}));
                PrivateCall(host,"StartTraining");
                var training=PrivateGet<PvpRun>(host,"run");
                Check(training.training&&training.players.Length==2&&training.WorldW==27200,"training entry");
                PrivateCall(host,"LeaveArena");
                server.StartHost(0);
                int port=((System.Net.IPEndPoint)PrivateGet<System.Net.Sockets.UdpClient>(server,"socket").Client.LocalEndPoint).Port;
                client.StartClient("127.0.0.1",port);
                PrivateSet(host,"net",server);PrivateSet(guest,"net",client);
                PrivateSet(host,"mode",Enum.Parse(PrivateField(host,"mode").FieldType,"Host"));
                PrivateSet(guest,"mode",Enum.Parse(PrivateField(guest,"mode").FieldType,"Client"));
                PrivateSet(host,"matchSize",2);PrivateSet(guest,"localSlot",-1);
                PrivateGet<bool[]>(host,"connected")[0]=true;
                PrivateCall(host,"StartMatch");Check(PrivateGet<PvpRun>(host,"run")==null,"missing player blocks start");
                void WaitFor(Func<bool> ready){
                    for(int i=0;i<200&&!ready();i++){
                        System.Threading.Thread.Sleep(5);
                        PrivateCall(host,"PollNetwork");PrivateCall(guest,"PollNetwork");
                    }
                    Check(ready(),"loopback delivery timeout");
                }
                client.SendServer(JsonUtility.ToJson(new PvpWirePacket{kind="join",playerName="访客",weaponId=2,characterId=5}));
                WaitFor(()=>PrivateGet<int>(guest,"localSlot")==1);
                Check(PrivateGet<bool>(host,"countdownActive"),"full roster starts countdown");
                PrivateCall(host,"StartMatch");
                WaitFor(()=>PrivateGet<PvpRun>(guest,"run")!=null);
                var r=PrivateGet<PvpRun>(host,"run");
var copy=PrivateGet<PvpRun>(guest,"run");
                Check(copy.smallMap&&copy.players[1].weaponId==2&&copy.players[1].characterId==5,"replicated roster and map");
                var controls=PrivateGet<PvpInput>(guest,"localInput");
                controls.aim=r.CenterMine.pos;controls.skillId=1;PrivateCall(guest,"SendInput");
                WaitFor(()=>PrivateGet<PvpInput[]>(host,"remoteInput")[1].skillId==1);
                var inputs=NewControls(r);inputs[1]=(PvpInput)PrivateCall(host,"ControlForTick",1);
                r.Tick(inputs);PrivateCall(host,"BroadcastState");
                WaitFor(()=>copy.ticks==1);
                Check(copy.arrows.Count==1&&copy.players[1].readyAt==1201,"skill input and compressed state round trip");
            }finally{UnityEngine.Object.DestroyImmediate(first);UnityEngine.Object.DestroyImmediate(second);}
        }
        Debug.Log("PASS training entry and UDP loopback room, roster, input and snapshot");
    }
    static void TestFourPlayerRoom(){
        var hostObject=new GameObject("2v2 Host");
        var guestObjects=new[]{new GameObject("2v2 Guest 1"),new GameObject("2v2 Guest 2"),new GameObject("2v2 Guest 3")};
        hostObject.SetActive(false);foreach(var go in guestObjects)go.SetActive(false);
        var host=hostObject.AddComponent<PvpGame>();
        var guests=Array.ConvertAll(guestObjects,go=>go.AddComponent<PvpGame>());
        using(var server=new PvpNet())using(var first=new PvpNet())using(var second=new PvpNet())using(var third=new PvpNet()){
            try{
                PrivateSet(host,"soundEvents",new PvpSoundEvents((cue,slot,index)=>{}));
                server.StartHost(0);
                int port=((System.Net.IPEndPoint)PrivateGet<System.Net.Sockets.UdpClient>(server,"socket").Client.LocalEndPoint).Port;
                PrivateSet(host,"net",server);
                PrivateSet(host,"mode",Enum.Parse(PrivateField(host,"mode").FieldType,"Host"));
                PrivateSet(host,"matchSize",4);
                PrivateGet<bool[]>(host,"connected")[0]=true;
                PrivateCall(host,"StartMatch");
                Check(PrivateGet<PvpRun>(host,"run")==null,"2v2 cannot start with a partial roster");
                var transports=new[]{first,second,third};
                for(int i=0;i<guests.Length;i++){
                    var guest=guests[i];transports[i].StartClient("127.0.0.1",port);
                    PrivateSet(guest,"net",transports[i]);
                    PrivateSet(guest,"mode",Enum.Parse(PrivateField(guest,"mode").FieldType,"Client"));
                    PrivateSet(guest,"localSlot",-1);
                    PrivateSet(guest,"playerName","队员"+(i+1));
                    PrivateSet(guest,"localCharacterId",i+1);
                }
                for(int i=0;i<guests.Length;i++)transports[i].SendServer(JsonUtility.ToJson(new PvpWirePacket{kind="join",playerName="队员"+(i+1),weaponId=i%3,characterId=i+1}));
                void PollAll(){PrivateCall(host,"PollNetwork");foreach(var guest in guests)PrivateCall(guest,"PollNetwork");}
                void WaitFor(Func<bool> ready,string what){
                    for(int i=0;i<240&&!ready();i++){System.Threading.Thread.Sleep(5);PollAll();}
                    Check(ready(),what);
                }
                WaitFor(()=>Array.TrueForAll(guests,g=>PrivateGet<int>(g,"localSlot")>0),"all 2v2 clients receive welcome");
                Check(Array.FindAll(PrivateGet<bool[]>(host,"connected"),x=>x).Length==4,"2v2 roster is full before countdown");
                PrivateCall(host,"StartMatch");
                Check(PrivateGet<PvpRun>(host,"run")!=null,"2v2 host starts");

                var r=PrivateGet<PvpRun>(host,"run");
                r.forts[0].hp=432;r.forts[0].nextShot=91;r.forts[0].lockId=2;r.forts[0].beam=new Vector2(12,34);
                PrivateCall(host,"BroadcastState");
                WaitFor(()=>Array.TrueForAll(guests,g=>{var rr=PrivateGet<PvpRun>(g,"run");return rr!=null&&rr.forts!=null&&rr.forts.Length>0;}),"all 2v2 clients receive compact authoritative start state");

                int packetBytes=PvpNet.Pack(JsonUtility.ToJson(new PvpWirePacket{kind="state",matchSize=4,names=PrivateGet<string[]>(host,"names"),snapshot=r.Snapshot()})).Length;
                foreach(var guest in guests){
                    var copy=PrivateGet<PvpRun>(guest,"run");
                    Check(copy.players.Length==4&&copy.smallMap==false,"2v2 client builds the four-player match");
                    Check(copy.forts[0].hp==432&&copy.forts[0].nextShot==91&&copy.forts[0].lockId==2&&copy.forts[0].beam==new Vector2(12,34),"2v2 snapshot synchronizes dynamic tower data");
                    Check(copy.players[1].playerName=="队员1"&&copy.players[3].playerName=="队员3","2v2 snapshot carries complete team roster");
                }
                Debug.Log("PASS 2v2 UDP state and 60 Hz simulation / 30 Hz network ("+packetBytes+" bytes)");
            }finally{UnityEngine.Object.DestroyImmediate(hostObject);foreach(var go in guestObjects)UnityEngine.Object.DestroyImmediate(go);}
        }
    }
    static void Advance(PvpRun r,int ticks){while(ticks-->0)r.Tick(null);}
    public static void Run(){
        try{
            Action[] checks={
                TestLocalRoom,TestFourPlayerRoom,
                TestArmorAndCore,
                TestReviewCombat,
                TestReviewSupport,
                TestRoutesAndVisibility,
                TestScreenAndWall,
                TestTowerRadar,
                TestGrenadeModePrices,
                TestCentralGrenade,
                TestKimiArrow,
                TestSquad,
                TestRangeAndFog,
                TestSiege,
                TestAbilities,
                TestWeaponProfileAndShopRemoval,
                TestDefaultsAndAutoReload,
                TestReloadLifecycle,
                TestReloadCancelAndFireLock,
                TestRecoilCapAndRecovery,
                TestRecoilRandomness,
                TestDashDisplacement,
                TestScopedDash,
                TestMinimapHold,
                TestHitDirectionAndDeathReset,
                TestSelectionAndJson,
                TestDisarmAreaAndHitFlash,
                TestRandomFireRing,
                TestShakeTiers,
                TestClientSmoothingAndFeedback,
                TestCharacterArtPackAndSelectionSync,
                TestSoundEvents,
                TestItemAudio,
                TestProfileResources,
            };
            int failures=0;
            foreach(var check in checks){
                try{check();}
                catch(Exception ex){failures++;Debug.LogError(check.Method.Name+" "+ex);}
            }
            if(failures>0)throw new Exception(failures+" test groups failed");
            Debug.Log("PVP FEATURE TESTS PASSED");
            if(Application.isBatchMode)EditorApplication.Exit(0);
        }catch(Exception e){
            Debug.LogError("PVP FEATURE TESTS FAILED: "+e);
            if(Application.isBatchMode)EditorApplication.Exit(1);
            throw;
        }
    }
}
