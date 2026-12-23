using System;
using UnityEngine;
using V=UnityEngine.Vector2;
using static UnityEngine.Mathf;

public static class PvpCharacterArt {
    public const int CharacterCount=9;
    public const int DefaultCharacter=8;
    public const float ThrowDuration=4f/9f;
    public static int ActionOf(PvpPlayer p){
        if(p.aimingGrenade||p.throwAnim>0)return 4;
        if(p.moving)return p.firing?2:1;
        return p.firing?3:0;
    }
    public static int ThrowFrame(PvpPlayer p){
        if(p.aimingGrenade)return 0;
        return Clamp(FloorToInt((ThrowDuration-p.throwAnim)*9),0,3);
    }
}

public partial class PvpGame {
    public const int CharacterCount=PvpCharacterArt.CharacterCount;
    public const int DefaultCharacter=PvpCharacterArt.DefaultCharacter;
    static readonly string[] CharacterKeys={"Claude","DeepSeek","GLM","GPT","Grok","Kimi","Qwen","Seedance","哈基米"};
    static readonly string[] CharacterNames={"Claude","DeepSeek","GLM","GPT","Grok","Kimi","千问","Seedance","哈基米"};
    static readonly string[] AnimationKeys={"idle","run","run_fire","stand_fire","throw"};
    static readonly int[] AnimationFps={4,10,10,12,9};
    readonly Texture2D[] radarFaces=new Texture2D[CharacterCount];
    readonly Texture2D[] characterCards=new Texture2D[CharacterCount];
    readonly Texture2D[] characterPortraits=new Texture2D[CharacterCount];
    readonly Texture2D[,] characterAnimation=new Texture2D[CharacterCount,AnimationKeys.Length];
    Texture2D mainMenuArtwork,roomArtwork;
    Material flashWhiteMaterial;

    void LoadCharacterArt(){
        flashWhiteMaterial=new Material(Resources.Load<Shader>("FlashWhite"));
        mainMenuArtwork=Resources.Load<Texture2D>("CharacterArt/MainMenu");
        roomArtwork=Resources.Load<Texture2D>("CharacterArt/Room");
        for(int i=0;i<CharacterCount;i++){
            string key=CharacterKeys[i];
            radarFaces[i]=Resources.Load<Texture2D>("CharacterArt/Radar/"+key);
            characterCards[i]=Resources.Load<Texture2D>("CharacterArt/Cards/"+key);
            characterPortraits[i]=Resources.Load<Texture2D>("CharacterArt/Portraits/"+key);
            for(int a=0;a<AnimationKeys.Length;a++){
                characterAnimation[i,a]=Resources.Load<Texture2D>("CharacterArt/Animations/"+key+"/"+AnimationKeys[a]);
                if(characterAnimation[i,a]!=null){characterAnimation[i,a].filterMode=FilterMode.Point;characterAnimation[i,a].wrapMode=TextureWrapMode.Clamp;}
            }
        }
    }
    void SetLocalCharacter(int id){
        localCharacterId=Clamp(id,0,CharacterCount-1);
        if(mode==LobbyMode.Host){
            characterIds[0]=localCharacterId;
        }else if(mode==LobbyMode.Client&&localSlot>=0&&run==null){
            Send(new PvpWirePacket{kind="character",slot=localSlot,characterId=localCharacterId,weaponId=localGun});
        }
    }
    void DrawLobby(){
        if(mode!=LobbyMode.None)DrawArtworkRoom();
        else if(profilesOpen)DrawProfiles();
        else DrawArtworkMainMenu();
    }
    void DrawArtworkMainMenu(){
        DrawArtworkBackdrop(mainMenuArtwork,new Color(.12f,.09f,.27f,.29f));
        GUI.DrawTexture(new Rect(18,12,272,85),arenaLogo);
        GUI.DrawTexture(new Rect(88,16,524,524),orbit);
        GUI.DrawTexture(new Rect(120,28,460,463),characterPortraits[localCharacterId],ScaleMode.ScaleToFit,true);
        FillRect(new Rect(125,497,220,43),new Color(.08f,.09f,.23f,.92f));
        FillRect(new Rect(125,497,5,43),blueColor);
        Label(new Rect(134,497,205,42),CharacterNames[localCharacterId],23,Color.white,true,TextAnchor.MiddleCenter);
        if(ArtButton(new Rect(349,490,218,55),"人物介绍",Plate.Profile)){
            GUI.FocusControl(null);profilesOpen=true;previewAction=0;
        }
        GUI.DrawTexture(new Rect(638,25,600,520),arenaPanel);
        Label(new Rect(728,65,400,46),"联机大厅",29,Color.white,true);
        Label(new Rect(864,74,320,34),"ECHO MINE",14,blueColor,true);
        Label(new Rect(728,129,150,43),"玩家昵称",16,textColor,true);
        playerName=ArenaField(new Rect(821,129,348,43),playerName,16);
        Label(new Rect(728,179,200,38),"创建房间",16,textColor,true);
        if(Button(new Rect(991,178,180,40),"单人训练",true))StartTraining();
        for(int i=0;i<4;i++){
            int n=i<2?i+1:i+2;
            if(Button(new Rect(723+(i%2)*228,225+(i/2)*50,219,45),n+" v "+n+(n==1?"   /   双路小图":n==2?"   /   双路中图":"   /   双路大图")))StartHost(n*2);
        }
        Label(new Rect(728,334,441,34),"房主地址   /   IPv4",16,textColor,true);
        hostAddress=ArenaField(new Rect(728,374,281,44),hostAddress,64);
        if(Button(new Rect(1019,370,154,52),"加入房间",true))JoinHost();
        Label(new Rect(728,437,441,58),String.IsNullOrEmpty(status)?"人数到齐后倒数 10 秒开局     ·     UDP 27831":status,14,
            String.IsNullOrEmpty(status)?mutedColor:goldColor);
        DrawRosterTray();
    }
    void DrawArtworkRoom(){
        DrawArtworkBackdrop(roomArtwork,new Color(.008f,.018f,.032f,.34f));
        FillRect(new Rect(176,24,928,672),new Color(.03f,.04f,.12f,.91f));
        FillRect(new Rect(176,24,928,3),blueColor);
        Label(new Rect(221,43,500,40),ModeName+"    /    "+playerCount+" 人已加入",24,textColor,true);
        Label(new Rect(635,40,418,44),countdownActive?"即将开始    "+CeilToInt(countdownRemaining)+" 秒":"人齐后倒数 10 秒",21,goldColor,true,TextAnchor.MiddleRight);
        Label(new Rect(221,86,820,25),mode==LobbyMode.Host?"房主地址   "+roomAddress+"     UDP  "+Port:status,15,blueColor,true);
        for(int i=0;i<matchSize;i++){
            int team=i/(matchSize/2),row=i%(matchSize/2);
            DrawLobbySlot(new Rect(218+team*431,120+row*51,411,46),i,team);
        }
        Label(new Rect(220,381,820,30),"01    选择角色     /    "+profiles[localCharacterId].skill,14,textColor,true);
        DrawCharacterPicker(new Rect(221,429,838,106),78);
        Label(new Rect(220,550,200,30),"02    选择主武器",15,goldColor,true);
        for(int i=0;i<3;i++)if(Button(new Rect(220+201*i,590,183,51),PvpRun.Weapons[i].name+"   /   "+PvpRun.Weapons[i].magazineSize+" 发",localGun==i)){
            localGun=i;weaponIds[0]=mode==LobbyMode.Host?i:weaponIds[0];SetLocalCharacter(localCharacterId);
        }
        if(Button(new Rect(885,590,173,51),"退出房间"))LeaveArena();
        Label(new Rect(221,650,823,26),"步枪 16 伤害，0.15秒/发    /    霰弹枪 8 弹丸，近距离 30 伤害    /    狙击枪 96 伤害，右键开镜无散布",13,mutedColor);
    }
    void DrawArtworkBackdrop(Texture2D texture,Color veil){
        if(texture!=null){GUI.color=Color.white;GUI.DrawTexture(new Rect(0,0,1280,720),texture,ScaleMode.ScaleAndCrop,true);}
        else{GUI.color=new Color(.025f,.04f,.055f);GUI.DrawTexture(new Rect(0,0,1280,720),Texture2D.whiteTexture);}
        GUI.color=veil;GUI.DrawTexture(new Rect(0,0,1280,720),Texture2D.whiteTexture);GUI.color=Color.white;
    }
    void DrawRosterTray(){
        GUI.DrawTexture(new Rect(0,540,1280,180),rosterTray);
        DrawCharacterPicker(new Rect(55,584,1170,126),94);
    }
    void DrawCharacterPicker(Rect bounds,float tileWidth){
        float gap=(bounds.width-CharacterCount*tileWidth)/(CharacterCount-1);
        for(int i=0;i<CharacterCount;i++){
            Rect hit=new Rect(bounds.x+i*(tileWidth+gap),bounds.y,tileWidth,tileWidth+24);
            bool selected=i==localCharacterId;
            Rect card=Raised(hit,true,out int state);
            if(selected)card.y-=4;
            Color accent=state!=0?Color.white:selected?blueColor:new Color(.44f,.47f,.66f);
            FillRect(new Rect(card.x-2,card.y+3,card.width+4,card.height+3),new Color(.04f,.04f,.14f,.75f));
            FillRect(new Rect(card.x-2,card.y-2,card.width+4,card.height+4),accent);
            FillRect(card,selected?blueColor:new Color(.105f,.115f,.24f));
            GUI.DrawTexture(new Rect(card.x+2,card.y+2,card.width-4,card.width-4),characterCards[i],ScaleMode.ScaleToFit,true);
            Label(new Rect(card.x,card.y+card.width,card.width,23),CharacterNames[i],tileWidth<80?11:13,selected?inkColor:textColor,true,TextAnchor.MiddleCenter);
            if(GUI.Button(hit,GUIContent.none,GUIStyle.none))SetLocalCharacter(i);
        }
    }
    void DrawLobbySlot(Rect rect,int slot,int team){
        bool present=slot<connected.Length&&connected[slot];
        Color teamColor=team==0?blueColor:redColor;
        FillRect(rect,new Color(.015f,.033f,.048f,.91f));
        FillRect(new Rect(rect.x,rect.y,4,rect.height),teamColor);
        int character=slot<characterIds.Length?Clamp(characterIds[slot],0,CharacterCount-1):DefaultCharacter;
        if(present&&characterCards[character]!=null)
            GUI.DrawTexture(new Rect(rect.x+8,rect.y+3,40,40),characterCards[character]);
        Label(new Rect(rect.x+54,rect.y,150,46),present?names[slot]+(slot==localSlot?" · 你":""):"等待玩家加入",13,present?teamColor:mutedColor,true);
        if(present)Label(new Rect(rect.x+211,rect.y,193,46),CharacterNames[character]+"  /  "+PvpRun.Weapons[weaponIds[slot]].name,14,textColor);
    }
    void DrawArenaCharacters(){
        if(Event.current.type!=EventType.Repaint)return;
        foreach(PvpPlayer p in run.players){
            if(p.alive&&p.scoutEnd>run.ticks&&(p.team==MyTeam||run.Visible(MyTeam,p.scoutPos))){
                V d=p.scoutPos-cam;
                int anim=p.scoutMoving?1:0;
                int k=FloorToInt(run.time*AnimationFps[anim])%4;
                bool facing=p.aim.x>=p.scoutPos.x;
                GUI.color=p.team==MyTeam?new Color(.55f,.92f,1,.87f):Color.white;
                GUI.DrawTextureWithTexCoords(new Rect(d.x-36,d.y-39,72,72),characterAnimation[8,anim],new Rect((k+(facing?1:0))*.25f,0,facing?-.25f:.25f,1));
                GUI.color=Color.white;
            }
            if(!CanSee(p))continue;
            V screen=p.pos-cam;
            if(screen.x< -40||screen.x>1320||screen.y< -40||screen.y>760)continue;
            int action=PvpCharacterArt.ActionOf(p);
            Texture2D strip=characterAnimation[Clamp(p.characterId,0,CharacterCount-1),action];
            if(strip==null)continue;
            int frame=action==4?PvpCharacterArt.ThrowFrame(p):FloorToInt(run.time*AnimationFps[action])%4;
            // The source faces left. Reverse just this frame, leaving camera and HUD transforms intact.
            bool right=p.aim.x>=p.pos.x;
            Rect uv=new Rect((frame+(right?1:0))*.25f,0,right?-.25f:.25f,1);
            // The gameplay origin is the centre of the hit circle, not the sprite's feet.
            Rect rect=new Rect(Round(screen.x)-36,Round(screen.y)-39,72,72);
            if(p.blind>0&&flashWhiteMaterial!=null){
                Graphics.DrawTexture(rect,strip,uv,0,0,0,0,Color.white,flashWhiteMaterial);
            }else{
                GUI.color=p.hitFlash>0?new Color(1,.68f,.68f):Color.white;
                GUI.DrawTextureWithTexCoords(rect,strip,uv,true);
                GUI.color=Color.white;
            }
        }
    }
}
