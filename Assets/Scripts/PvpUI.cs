using System;
using System.Collections.Generic;
using UnityEngine;
using V=UnityEngine.Vector2;
using static UnityEngine.Mathf;

public partial class PvpGame {
    static readonly Color inkColor=new Color(.025f,.045f,.065f,.97f), edgeColor=new Color(.19f,.29f,.36f,.95f), blueColor=new Color(.25f,.86f,1), redColor=new Color(1,.39f,.29f), goldColor=new Color(1,.76f,.34f), textColor=new Color(.88f,.94f,.97f), mutedColor=new Color(.55f,.66f,.72f);
    readonly Dictionary<long,GUIStyle> labelStyleCache=new Dictionary<long,GUIStyle>();

    GUIStyle MakeStyle(int size,Color color,bool bold=false,TextAnchor align=TextAnchor.MiddleLeft){
        Color32 c=color;
        long key=((long)size<<41)|((long)(int)align<<33)|((long)(bold?1:0)<<32)|((long)c.r<<24)|((long)c.g<<16)|((long)c.b<<8)|c.a;
        GUIStyle s;if(!labelStyleCache.TryGetValue(key,out s)){s=new GUIStyle(GUI.skin.label){font=font,fontSize=size,fontStyle=bold?FontStyle.Bold:FontStyle.Normal,normal={textColor=color},alignment=align,wordWrap=true};labelStyleCache[key]=s;}
        return s;
    }
    void Label(Rect r,string text,int size,Color color,bool bold=false,TextAnchor align=TextAnchor.MiddleLeft){GUI.Label(r,text,MakeStyle(size,color,bold,align));}
    void OnGUI(){
        Matrix4x4 old=GUI.matrix;GUI.matrix=Matrix4x4.TRS(new Vector3(inset.x,inset.y,0),Quaternion.identity,new Vector3(Scale,Scale,1));GUI.color=Color.white;
        if(run==null)DrawLobby();else{DrawArenaCharacters();DrawGameUI();}
        GUI.matrix=old;GUI.color=Color.white;
    }
    void FillRect(Rect r,Color c){Color old=GUI.color;GUI.color=c;GUI.DrawTexture(r,Texture2D.whiteTexture);GUI.color=old;}

    static readonly int[] StoreOrder={1,2,3,4,5,6,8,13,14,9,10,11};
    static readonly string[] Items={"","闪光弹","燃烧弹","护盾","闪现","铁丝网","牛奶","","矿区守卫","假眼","真眼","扫描","榴弹","烟雾弹","医疗包"};
    static readonly string[] Info={"","范围致盲，距离越远持续越短","落地生成火圈","2 秒减伤，免疫闪光、火焰和禁枪","瞬移至合法位置","半径 120 · 禁枪 1.8 秒","回 3 耐力 · 10 秒上限 +1，回复 +30%","","己方矿区限一座","隐形视野 120 秒","反隐 · 120 HP","探测附近眼位 8 秒","塔 / 水晶 400 · 敌人 50","遮挡视野 8 秒","2 秒回 35 生命 · 受击中断"};
    static readonly string[] Skills={"半墙","治疗瓶","妙手","屏蔽","裂伤弹","寻敌箭","全域扫描","定点标记","侦察假身"};
    void DrawGameUI(){
        var me=run.players[localSlot];
        foreach(var f in run.forts)if(f.alive&&(f.team==MyTeam||run.Visible(MyTeam,f.pos))){
            V a=f.pos-cam;
            if(a.x>=-70&&a.x<1350&&a.y>=100&&a.y<800)
                Centre(a.x-110,a.y-83,220,23,(f.kind==1?"水晶":f.kind==2?"守卫":f.lane==0?"上路塔":"下路塔")+"  "+CeilToInt(f.hp),14,textColor);
        }
        foreach(var tower in run.forts)if(tower.kind==0&&tower.alive&&tower.pressureTicks>0&&run.Visible(MyTeam,tower.pos)){
            V pos=tower.pos-cam;
            if(pos.x<0||pos.x>1280||pos.y<80||pos.y>650)continue;
            string armor=tower.pressureTicks<PvpRun.BreachTicks?"破甲 "+FloorToInt(tower.pressureTicks*100f/PvpRun.BreachTicks)+"%":
                tower.unpressuredTicks==0?"已破甲":"复甲 "+((180-tower.unpressuredTicks)/60f).ToString("0.0")+" 秒";
            Centre(pos.x-80,pos.y+55,160,22,armor,14,goldColor);
        }
        foreach(var m in run.mines){
            V a=m.pos-cam;
            if(a.x<0||a.x>1280||a.y<0||a.y>720)continue;
            int bonus=run.MineBonus(m);
            Centre(a.x-145,a.y+m.radius+2,290,26,(m.big ? (run.CenterLocked ? "中央大矿 · 锁定" : "中央大矿 · 榴弹") : "矿区")+"  +"+bonus+"/秒"+(m.capture>0&&run.Visible(MyTeam,m.pos)?"   "+CeilToInt(m.capture*100)+"%":""),14,goldColor);
        }
        DrawPlayerTags();
        FillRect(new Rect(0,0,1280,54),inkColor);
        for(int t=0;t<2;t++){
            float x=t==0?16:844;Color c=t==0?blueColor:redColor;
            Centre(x,4,420,31,(t==0?"蓝方":"红方")+"    上路 "+run.Towers(t,0)+"/3    下路 "+run.Towers(t,1)+"/3    水晶 "+CeilToInt(run.forts[PvpRun.Core+t].hp)+(run.Exposed(t)?"  进圈可攻":"  保护中"),16,c);
            FillRect(new Rect(x+17,40,386,4),edgeColor);
            FillRect(new Rect(x+17,40,386*run.forts[PvpRun.Core+t].hp/3000,4),c);
        }
        Centre(438,2,404,29,ModeName+"     "+Clock(run.ticks),18,textColor);
        Centre(420,29,440,22,run.training?"F1 训练菜单    /    G 放置假人":"推通任意一路，摧毁敌方水晶",13,goldColor);
        if(!Modal&&me.alive&&me.scoutEnd<=run.ticks&&!run.ended&&Button(new Rect(1098,65,164,38),"军需商店  [B]"))storeOpen=true;
        FillRect(new Rect(16,608,365,96),inkColor);
        GUI.DrawTexture(new Rect(24,616,80,80),characterCards[me.characterId]);
        Label(new Rect(118,614,262,25),CharacterNames[me.characterId]+"    "+CeilToInt(me.hp)+" / "+me.maxHp+" HP     Lv."+me.level,16,textColor,true);
        FillRect(new Rect(120,644,251,6),edgeColor);FillRect(new Rect(120,644,251*me.hp/me.maxHp,6),blueColor);
        Label(new Rect(118,654,260,23),"击杀 "+me.kills+"     阵亡 "+me.deaths+"     助攻 "+me.assists,14,textColor,true);
        Label(new Rect(118,678,260,21),"Tab 计分板     Esc 指南 / 设置",12,mutedColor);
        DrawGold(me);
        DrawItemBar(me);
        DrawGrenadeSlot(me);
        FillRect(new Rect(846,619,168,85),inkColor);
        Centre(846,622,168,33,PvpRun.WeaponOf(me).name+"    "+me.magazine,19,textColor);
        Centre(846,657,168,36,me.reloadLeft>0?"换弹 "+me.reloadLeft.ToString("0.0")+" 秒":(me.weaponId==0||me.weaponId==2)?(localInput.scope?(me.weaponId==2?(me.scopeTime>=.25f?"已稳定 · 禁用冲刺":"瞄准中"):"开镜中 · 可冲刺"):"右键开镜"):"R 换弹",14,goldColor);
        Centre(420,604,410,30,(me.characterId==2?"被动":KeyName(5))+"   "+Skills[me.characterId]+"    "+(me.readyAt>run.ticks?CeilToInt((me.readyAt-run.ticks)/60f)+" 秒":"就绪"),17,blueColor);
        if(me.screenEnd>run.ticks)Centre(400,561,480,28,"屏蔽中   /   反侦察生效     "+((me.screenEnd-run.ticks)/60f).ToString("0.0")+" s",17,blueColor);
        if(me.scoutEnd>run.ticks)Centre(400,561,480,32,"侦察中   /   本体停留原地     "+((me.scoutEnd-run.ticks)/60f).ToString("0.0")+" s",18,blueColor);
        if(me.sweepEnd>run.ticks)Centre(389,580,110,25,"扫描 "+CeilToInt((me.sweepEnd-run.ticks)/60f)+"s",14,blueColor);
        if(!run.smallMap&&me.alive&&me.medEnd==0){
            float speed=run.TravelSpeed(me);
            if(speed>1)Centre(400,531,480,26,speed==2?"己方轨道 · 双倍移速":"野区加速 · 移速 +50%",15,blueColor);
        }
        if(me.medEnd>run.ticks)Centre(400,531,480,26,"包扎中 · "+((me.medEnd-run.ticks)/60f).ToString("0.0")+" 秒",17,blueColor);
        if(run.Marked(1-MyTeam,me)||me.shotRevealEnd>run.ticks&&!run.Jammed(me))
            Centre(400,499,480,26,"敌方小地图可见",17,redColor);
        for(int t=0;t<2;t++)if(run.forts[PvpRun.Core+t].alarmEnd>run.ticks)
            Centre(t==0?16:844,105,420,29,(t==0?"蓝方":"红方")+"水晶正在遭受攻击",18,redColor);
        var alert=run.AlertTower();
        if(alert!=null){
            var tint=alert.team==0?blueColor:redColor;
            FillRect(new Rect(429,58,422,32),inkColor);
            FillRect(new Rect(429,58,4,32),tint);
            FillRect(new Rect(847,58,4,32),tint);
            string name=(alert.team==0?"蓝方":"红方")+"  "+(alert.lane==0?"上路":"下路")+"第"+run.towerAlertNumber+"塔";
            string status=alert.alive?"受到攻击     HP "+CeilToInt(alert.hp):"已被摧毁";
            Label(new Rect(433,58,414,32),name+"   "+status,17,tint,true,TextAnchor.MiddleCenter);
        }
        Centre(316,alert==null?59:120,648,25,run.message,14,goldColor);
        if(me.disarmed>0||me.burnTime>0||me.bleedEnd>run.ticks)
            Centre(408,92,464,25,me.disarmed>0?"铁丝网 · 禁枪 "+me.disarmed.ToString("0.0")+" 秒":me.burnTime>0?"灼烧":"裂伤流血",17,redColor);
        if(!Modal&&!mapInspect&&!run.ended&&startBanner<=0&&me.alive)DrawItemCrosshair(me);
        DrawRadarFaces();
        if(me.blind>0){FillRect(new Rect(0,0,1280,720),darkFlash?new Color(.09f,.1f,.12f,1):Color.white);return;}
        if(startBanner>0){DrawStartBanner();return;}
        if(menuOpen){DrawMenu();return;}
        if(settingsOpen){DrawSettings();return;}
        if(run.ended){DrawResult();return;}
        if(!Modal&&Key(KeyCode.Tab)&&me.blind<=0){DrawScoreboard();return;}
        if(helpOpen)DrawHelp();
        else if(!me.alive)DrawRespawn(me);
        else if(storeOpen)DrawStore(me);
        else if(targetOpen)DrawTargets();
        else if(trainingOpen)DrawTraining(me);
    }
    void DrawGold(PvpPlayer p){
        FillRect(new Rect(16,65,216,52),inkColor);
        FillRect(new Rect(16,65,5,52),goldColor);
        var r=new Rect(31,65,128,49);
        string value=run.training?"无限":"$ "+FloorToInt(p.money);
        var style=MakeStyle(27,goldColor,true);
        var old=style.fontStyle;style.fontStyle=FontStyle.BoldAndItalic;
        var oldColor=GUI.color;
        GUI.color=new Color(.45f,.23f,.18f);GUI.Label(new Rect(r.x+2,r.y+3,r.width,r.height),value,style);
        GUI.color=oldColor;GUI.Label(r,value,style);style.fontStyle=old;
        Centre(153,72,74,36,run.training?"训练":"+"+run.Income(p.team)+" / 秒",14,goldColor);
    }
    void DrawScoreboard(){
        Sheet("战况     "+run.scoreBlue+"    :    "+run.scoreRed+"                  "+Clock(run.ticks));
        Label(new Rect(320,171,250,28),"玩家    /    角色",14,mutedColor,true);
        Centre(608,171,140,28,"击杀 / 阵亡 / 助攻",14,mutedColor);
        Centre(752,171,103,28,"持有金币",14,goldColor);
        Centre(855,171,110,28,"累计收入",14,mutedColor);
        foreach(var p in run.players){
            float y=204+p.id*36+p.team*14;
            var c=p.team==0?blueColor:redColor;
            FillRect(new Rect(309,y,662,33),new Color(c.r,c.g,c.b,p.id==localSlot?.23f:.08f));
            FillRect(new Rect(309,y,4,33),c);
            Label(new Rect(322,y,183,33),p.playerName,14,c,true);
            Label(new Rect(509,y,98,33),CharacterNames[p.characterId],14,textColor);
            Centre(608,y,140,33,p.kills+"   /   "+p.deaths+"   /   "+p.assists,15,textColor);
            Centre(752,y,103,33,FloorToInt(p.money).ToString(),16,goldColor);
            Centre(855,y,110,33,p.earned.ToString(),15,textColor);
        }
    }
    void DrawRespawn(PvpPlayer p){
        FillRect(new Rect(323,258,634,199),inkColor);
        Centre(330,271,620,45,"重生  "+p.respawn.ToString("0.0")+" 秒      /      "+FloorToInt(p.money)+" 金币",23,textColor);
        Centre(330,321,620,32,p.changedGun?"已换枪":"更换主武器  /  "+run.GunPrice+" 金币",15,goldColor);
        for(int i=0;i<3;i++){
            GUI.enabled=!p.changedGun&&p.money>=run.GunPrice&&p.weaponId!=i;
            if(Button(new Rect(355+195*i,370,180,56),PvpRun.Weapons[i].name,p.weaponId==i))QueueItem(31+i);
            GUI.enabled=true;
        }
    }
    static readonly Rect GrenadePanel=new Rect(846,557,168,56);
    void DrawGrenadeSlot(PvpPlayer p){
        bool held=p.hasCentralGrenade;
        bool selected=held && p.selectedItem==12;
        Color tint=selected ? blueColor : held ? goldColor : mutedColor;
        FillRect(GrenadePanel,inkColor);
        FillRect(new Rect(846,557,4,56),tint);
        Color old=GUI.color;
        GUI.color=held ? Color.white : new Color(1,1,1,.4f);
        GUI.DrawTexture(new Rect(855,565,40,40),itemIcons[12]);
        GUI.color=old;
        string state="占领中央矿";
        if(run.CenterLocked){
            state="中央矿锁定";
            if(run.pickups.Count>0)state="榴弹已掉落";
            else if(held)state=selected ? "左键发射" : "按键切出";
        }
        string count=run.CenterLocked ? "  "+run.centralGrenadeDrops+"/"+PvpRun.CentralGrenadeDropLimit : "";
        Centre(896,560,114,24,KeyName(7)+"  榴弹"+count,14,tint);
        Centre(896,584,114,24,state,14,tint);
        var e=Event.current;
        if(held && p.alive && !Modal && !run.ended && p.scoutEnd<=run.ticks &&
           e.type==EventType.MouseDown && e.button==0 && GrenadePanel.Contains(e.mousePosition)){
            UseSlot(PvpRun.GrenadeSlot-1);
            e.Use();
        }
    }

    void DrawItemBar(PvpPlayer p){
        var e=Event.current;
        if(run.LargeEconomy||run.training){
            var vision=new Rect(389,640,56,64);
            FillRect(vision,p.visionCount>0?blueColor:edgeColor);
            FillRect(new Rect(391,642,52,60),inkColor);
            Centre(390,641,54,19,KeyName(6)+" ×"+p.visionCount,12,blueColor);
            if(p.visionCount>0){
                GUI.DrawTexture(new Rect(398,660,38,38),itemIcons[p.visionItem]);
                if(!Modal&&p.alive&&p.visionItem==11&&e.type==EventType.MouseDown&&e.button==0&&vision.Contains(e.mousePosition)){
                    localInput.visionUseId++;e.Use();
                }
            }else Centre(389,660,56,36,"视野",12,mutedColor);
        }
        for(int i=0;i<p.capacity;i++){
            Rect r=new Rect(638-p.capacity*37+74*i,640,68,64);int item=p.bag[i];
            bool active=item!=0&&item!=3&&p.selectedItem==(item==4?3:item);
            FillRect(r,active||i==drag?blueColor:edgeColor);FillRect(new Rect(r.x+2,r.y+2,64,60),inkColor);
            Centre(r.x,641,68,20,KeyName(i),12,goldColor);
            if(item>0&&item<itemIcons.Length&&itemIcons[item]!=null)GUI.DrawTexture(new Rect(r.x+15,660,38,38),itemIcons[item]);
            else Centre(r.x,660,68,36,item==0?"—":Items[item],13,textColor);
            if(Modal||!p.alive||p.scoutEnd>run.ticks||run.ended||!r.Contains(e.mousePosition))continue;
            if(e.type==EventType.MouseDown&&e.button==0&&item!=0){drag=i;e.Use();}
            if(e.type==EventType.MouseUp&&drag>=0){
                if(drag==i)UseSlot(i);
                else{localInput.swapA=drag;localInput.swapB=i;localInput.swapId++;}
                drag=-1;e.Use();
            }
        }
        if(e.type==EventType.MouseUp)drag=-1;
        if(drag>=0)Centre(mouseLogical.x-65,mouseLogical.y-44,130,32,Items[p.bag[drag]],16,goldColor);
    }
    void DrawItemCrosshair(PvpPlayer me){
        int icon=me.selectedItem==3?4:me.selectedItem;if(icon<1||icon>=itemIcons.Length||itemIcons[icon]==null)return;
        const float size=44f;float cx=mouseLogical.x,cy=mouseLogical.y;
        GUI.color=Color.white;GUI.DrawTexture(new Rect(cx-size*.5f,cy-size*.5f,size,size),itemIcons[icon],ScaleMode.ScaleToFit,true);
        FillRect(new Rect(cx-3.5f,cy-3.5f,7f,7f),new Color(0,0,0,.55f));FillRect(new Rect(cx-1.5f,cy-1.5f,3f,3f),Color.white);
    }
    static string Clock(int ticks){int sec=FloorToInt(ticks/(float)PvpRun.Hz);return (sec/60).ToString("00")+":"+(sec%60).ToString("00");}

    void DrawStore(PvpPlayer p){
        Sheet("军需商店     /     "+(run.training?"无限金币":FloorToInt(p.money)+" 金币")+"     ·     "+p.carried+" / "+p.capacity);
        Centre(300,171,680,30,run.training?"训练中可随处购买和升级":!run.CanShop(p.id)?"请前往己方水晶或矿区":run.OwnedMine(p)<0?"当前可买道具，升级请前往己方矿区":"己方矿区 · 可升级",14,goldColor);
        for(int slot=0;slot<StoreOrder.Length;slot++){
            int i=StoreOrder[slot],price=run.ItemPrice(i);
            if(price==0)continue;
            int x=300+slot%3*228,y=204+slot/3*59;
            bool vision=i>=9&&i<=11;
            GUI.DrawTexture(new Rect(x,y,38,38),itemIcons[i]);
            GUI.enabled=run.CanBuy(p.id,i);
            string cost=p.Index(i)>=0?"   已有":run.training?"   免费":"   $"+price;
            if(Button(new Rect(x+43,y,174,36),Items[i]+cost))QueueItem(i);
            GUI.enabled=true;
            Centre(x,y+35,218,21,(vision?KeyName(6)+" · ":"")+Info[i],12,vision?blueColor:mutedColor);
        }
        if(run.LargeEconomy||run.training)
            Centre(310,433,660,16,"视野栏三选一，最多 2 件   /   "+(p.visionCount==0?"空":Items[p.visionItem]+" ×"+p.visionCount),12,blueColor);
        Centre(310,447,660,28,"永久升级   "+p.level+" / 14     ·     仅提升上限，不补充当前值",14,blueColor);
        for(int i=0;i<2;i++){
            GUI.enabled=run.CanBuy(p.id,20+i);
            int upgradeCost=PvpRun.UpgradePrice(p.level);
            if(Button(new Rect(362+289*i,484,267,47),i==0?"生命上限 +4     $"+upgradeCost:"耐力上限 +0.4     $"+upgradeCost,true))QueueItem(20+i);
            GUI.enabled=true;
        }
        if(Button(new Rect(527,549,226,39),"关闭商店   B"))storeOpen=false;
    }
    void DrawHelp(){
        Sheet("操作指南    /    "+ModeName);
        var p=run.players[localSlot];
        string[] rows={RoundToInt(run.WorldW)+" × "+RoundToInt(run.WorldH)+(run.smallMap?" 菱形小地图":run.playerCount==4?" 菱形中地图":" 菱形大地图")+"；上、下路各 3 座塔，推通任一路可打水晶。","上路开阔，下路掩体密集。左键按住小地图查看，拖动巡视，松开返回。","中央矿占领 "+(run.LargeEconomy?"15":"20")+" 秒，全队当前生命最高者获得榴弹，同血量随机。",""+(run.LargeEconomy?"普通矿 +1/秒，中央矿 +2/秒。":"普通矿 +3/秒，中央矿 +5/秒。")+""+KeyName(7)+" 切出榴弹，左键发射。发射或第三次掉落后中央矿重置。","WASD 移动，Shift 连续冲刺，每次消耗 2 耐力，每秒回 1。","左键开火，R 换弹。步枪开镜减速但可冲刺；狙击开镜禁冲刺，静定后零散布并短暂暴露。重生换枪 "+run.GunPrice+" 金币。","B 打开军需商店，在己方水晶或矿区购买，升级仅限己方矿区，价格按等级递增。","按格子键或点击使用，拖动换位。"+(run.LargeEconomy||run.training?"烟雾左键发射，"+KeyName(6)+" 放眼或扫描。" :"")+"Tab 计分板。","守卫射程 "+Fort.GuardRange+"，塔射程 "+Fort.TowerRange+"；同一路必须从外侧塔开始推。塔有预警锁定并自动攻击；进塔圈争取破甲。",KeyName(5)+"    "+Skills[p.characterId]+"    /    "+profiles[p.characterId].skill};
        for(int i=0;i<rows.Length;i++)Label(new Rect(320,171+i*35,640,38),rows[i],14,i==9?blueColor:textColor);
        if(Button(new Rect(535,546,210,42),"返回对局  [Esc]",true))helpOpen=false;
    }
    void DrawResult(){
        Sheet("对局结束");
        Centre(310,220,660,80,run.winner==MyTeam?"胜利":"失败",40,goldColor);
        Centre(310,330,660,38,(run.winner==0?"红方":"蓝方")+"水晶已摧毁    /    "+Clock(run.ticks),22,textColor);
        Centre(310,394,660,35,mode==LobbyMode.Host?"按 R 重新开局":"等待房主重新开局",16,mutedColor);
        if(Button(new Rect(534,485,212,53),"返回大厅"))LeaveArena();
    }
    void DrawPlayerTags(){
        for(int i=0;i<run.players.Length;i++){
            PvpPlayer p=run.players[i];if(!CanSee(p))continue;V s=p.pos-cam;if(s.x<0||s.x>1280||s.y<75||s.y>650)continue;
            string label=p.dummy?"假人   伤害 "+p.lastDamage.ToString("0.#"):p.playerName+(p.id==localSlot?" / 你":"");Label(new Rect(s.x-96,s.y-62,192,21),label,12,p.team==0?blueColor:redColor,true,TextAnchor.MiddleCenter);
        }
    }
    void DrawStartBanner(){
        GUI.color=new Color(.01f,.025f,.04f,.78f);GUI.DrawTexture(new Rect(0,0,1280,720),Texture2D.whiteTexture);GUI.color=Color.white;
        Label(new Rect(260,270,760,110),"开始游戏",58,goldColor,true,TextAnchor.MiddleCenter);
        Label(new Rect(360,380,560,40),ModeName,20,textColor,true,TextAnchor.MiddleCenter);
    }
}
