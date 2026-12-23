using System;
using UnityEngine;
using V=UnityEngine.Vector2;
using static UnityEngine.Mathf;

public partial class PvpGame {
    readonly KeyCode[] bindings={KeyCode.Alpha1,KeyCode.Alpha2,KeyCode.Alpha3,KeyCode.Alpha4,KeyCode.Alpha5,KeyCode.T,KeyCode.V,KeyCode.Q};
    bool menuOpen,settingsOpen,targetOpen,trainingOpen,suppressMouse;
    int editing=-1,drag=-1;
    string keyNote="";
    string ModeName=>run!=null&&run.training?"单人训练":(matchSize/2)+"v"+(matchSize/2)+(matchSize==2?"   双路小图":matchSize==4?"   双路中图":"   双路大图");
    int MyTeam=>run.players[localSlot].team;
    bool CanSee(PvpPlayer p)=>run.PlayerVisible(MyTeam,p);
    bool Modal=>menuOpen||settingsOpen||storeOpen||helpOpen||targetOpen||trainingOpen;
    string KeyName(int i)=>bindings[i].ToString().Replace("Alpha","");
    void LoadBindings(){
        for(int i=0;i<bindings.Length;i++)bindings[i]=(KeyCode)PlayerPrefs.GetInt("SiegeKey"+i,(int)bindings[i]);
    }
    void CloseMenus(){
        menuOpen=settingsOpen=storeOpen=helpOpen=targetOpen=trainingOpen=false;
        drag=editing=-1;keyNote="";
    }
    void ResetControls(){
        CloseMenus();localInput=new PvpInput();priorMouse=false;pinCount=0;inspectingPin=mapInspect=false;shakeTimer=accumulator=startBanner=0;
        lastLocalShots=-1;lastLocalHp=-1;shakeOffset=V.zero;
        Array.Clear(consumed,0,consumed.Length);
        for(int i=0;i<Slots;i++)remoteInput[i]=new PvpInput();
    }
    void LeaveArena(){
        net?.Dispose();net=null;mode=LobbyMode.None;run=null;localSlot=round=0;countdownActive=false;
        Array.Clear(endpoints,0,Slots);Array.Clear(connected,0,Slots);
        status="已返回大厅";ResetControls();
    }
    void StartTraining(){
        ResetControls();localSlot=0;mode=LobbyMode.Host;
        run=new PvpRun(1,new[]{SafeName(playerName,"玩家")},new[]{localCharacterId},new[]{localGun});
        soundEvents.Read(run,0);UpdateCamera();
    }
    void HandleMenus(){
        if(!localAlive){storeOpen=targetOpen=trainingOpen=false;drag=-1;}
        if(Down(KeyCode.Escape)){
            if(editing>=0)editing=-1;
            else if(settingsOpen){settingsOpen=false;menuOpen=true;}
            else if(Modal)CloseMenus();else menuOpen=true;
            return;
        }
        if(menuOpen||settingsOpen||run.ended)return;
        if(Down(KeyCode.B)&&localAlive&&run.players[localSlot].scoutEnd<=run.ticks){bool open=!storeOpen;CloseMenus();storeOpen=open;}
        if(run.training&&Down(KeyCode.F1)){bool open=!trainingOpen;CloseMenus();trainingOpen=open;}
    }
    void UseSlot(int i){localInput.useSlot=i+1;localInput.useId++;}
    void QueueSkill(int target){localInput.target=target;localInput.skillId++;targetOpen=false;}
    bool OverHud(V m)=>drag>=0||new Rect(389,635,451,85).Contains(m)||GrenadePanel.Contains(m)||new Rect(1020,554,260,166).Contains(m)||new Rect(1090,55,190,55).Contains(m);
    void Centre(float x,float y,float w,float h,string text,int size,Color c){
        Label(new Rect(x,y,w,h),text,size,c,true,TextAnchor.MiddleCenter);
    }
    void Sheet(string title){
        FillRect(new Rect(0,0,1280,720),new Color(0,.01f,.06f,.64f));
        FillRect(new Rect(280,108,720,504),inkColor);FillRect(new Rect(280,108,720,3),blueColor);
        Label(new Rect(320,129,620,42),title,25,Color.white,true);
    }
    void DrawMenu(){
        Sheet("对局菜单    /    "+ModeName);
        if(Button(new Rect(495,217,290,56),"继续游戏",true))CloseMenus();
        if(Button(new Rect(495,294,290,56),"设置")){menuOpen=false;settingsOpen=true;}
        if(Button(new Rect(495,371,290,56),"操作指南")){menuOpen=false;helpOpen=true;}
        if(Button(new Rect(495,448,290,56),"退出对局"))LeaveArena();
        if(Button(new Rect(495,520,290,52),"退出游戏")){
            Application.Quit();
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying=false;
#endif
        }
    }
    bool darkFlash;
    void DrawSettings(){
        Sheet("设置   /   自定义快捷键");
        var e=Event.current;
        if(editing>=0&&e.type==EventType.KeyDown&&e.keyCode!=KeyCode.None&&e.keyCode!=KeyCode.Escape){
            var k=e.keyCode;
            if(Array.IndexOf(new[]{KeyCode.W,KeyCode.A,KeyCode.S,KeyCode.D,KeyCode.LeftShift,KeyCode.RightShift,KeyCode.B,KeyCode.Tab,KeyCode.R,KeyCode.G,KeyCode.F1,KeyCode.Space,KeyCode.F11},k)>=0)
                keyNote="这个键已用于基础操作，请换一个。";
            else{
                int old=Array.IndexOf(bindings,k);
                if(old>=0)bindings[old]=bindings[editing];
                bindings[editing]=k;
                for(int i=0;i<bindings.Length;i++)PlayerPrefs.SetInt("SiegeKey"+i,(int)bindings[i]);
                PlayerPrefs.Save();editing=-1;keyNote="快捷键已保存";
            }
            e.Use();
        }
        for(int i=0;i<bindings.Length;i++){
            int x=320+i%2*340,y=188+i/2*68;
            Label(new Rect(x,y,125,51),i==7?"中央榴弹":i==6?"视野栏":i==5?"角色技能":"道具栏 "+(i+1),17,textColor,true);
            if(Button(new Rect(x+132,y,147,51),editing==i?"按下新键":KeyName(i),editing==i))editing=i;
        }
        Centre(300,466,680,30,keyNote==""?"重复键位将交换位置。Esc 取消录入。":keyNote,15,goldColor);
        if(Button(new Rect(320,513,180,49),Screen.fullScreen?"切换窗口":"进入全屏"))ToggleFullscreen();
        if(Button(new Rect(776,513,184,49),darkFlash?"闪光遮罩 · 暗灰":"闪光遮罩 · 白色")){
            darkFlash=!darkFlash;PlayerPrefs.SetInt("DarkFlash",darkFlash?1:0);PlayerPrefs.Save();
        }
        if(Button(new Rect(520,513,240,49),"返回",true)){CloseMenus();menuOpen=true;}
    }
    void DrawTargets(){
        Sheet("Seedance   /   选择标记目标");
        int i=0;
        foreach(var p in run.players)if(p.team!=MyTeam){
            if(Button(new Rect(365,192+67*i++,550,56),p.playerName+"   /   "+CharacterNames[p.characterId]+"     ·     标记 6 秒"))QueueSkill(p.id);
        }
        if(Button(new Rect(540,535,200,42),"取消"))targetOpen=false;
    }
    void DrawTraining(PvpPlayer p){
        Sheet("单人训练    /    无限金币");
        for(int i=0;i<CharacterCount;i++)if(Button(new Rect(321+i%3*216,189+i/3*52,199,44),CharacterNames[i],p.characterId==i)){
            p.characterId=i;p.readyAt=p.scoutEnd=p.screenEnd=p.scanEnd=p.woundEnd=0;
            if(i!=2)p.bag[4]=0;
        }
        Centre(315,348,650,45,profiles[p.characterId].skill,14,textColor);
        for(int i=0;i<3;i++)if(Button(new Rect(321+i*216,405,199,45),PvpRun.Weapons[i].name,p.weaponId==i))run.Equip(p,i);
        if(Button(new Rect(320,475,255,48),"技能无冷却   "+(run.noCooldown?"开":"关"),run.noCooldown)){
            run.noCooldown=!run.noCooldown;p.readyAt=0;
        }
        if(Button(new Rect(595,475,156,48),"移除假人"))run.players[1].hp=0;
        if(Button(new Rect(770,475,190,48),"继续训练",true))CloseMenus();
        Centre(320,540,640,45,"G 在鼠标位置放置假人   /   B 随处购买与升级   /   F1 训练菜单",14,goldColor);
    }
}
