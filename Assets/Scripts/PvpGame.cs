using System;
using System.Net;
using System.Net.Sockets;
using System.Linq;
using UnityEngine;
using V=UnityEngine.Vector2;
using static UnityEngine.Mathf;

[RequireComponent(typeof(Camera))]
public partial class PvpGame : MonoBehaviour {
    const int Port=27831, Slots=PvpRun.MaxPlayers;
    public const int RenderFps=144;
    public const float NetworkRate=30f;
    const float NetworkInterval=1f/NetworkRate;
    enum LobbyMode {None,Host,Client}
    LobbyMode mode;
    PvpRun run;
    PvpNet net;
    PvpInput localInput=new PvpInput();
    PvpInput[] remoteInput=new PvpInput[Slots];
    bool[] connected=new bool[Slots];
    string[] names=new string[Slots];
    int[] characterIds=new int[Slots],weaponIds=new int[Slots];
    int localGun,round;
    int localCharacterId=PvpCharacterArt.DefaultCharacter;
    IPEndPoint[] endpoints=new IPEndPoint[Slots];
    float[] lastSeen=new float[Slots];
    int[,] consumed=new int[Slots,11];
    int localSlot;
    int matchSize=4;
    int playerCount=>connected.Count(x=>x);
    int requiredPlayers=>matchSize;
    string playerName="玩家";
    string hostAddress="",roomAddress="";
    string status="";
    bool storeOpen,helpOpen,mapInspect;
    V inspectedCamera,inspectPress;
    bool inspectingPin;
    float accumulator,networkSendTimer,roomTimer,joinTimer,serverTimer,connectTimer,shakeTimer,shakePower,shakeDuration,startBanner,countdownRemaining=10,lastLocalHp=-1f,lastLocalShots=-1f;
    float clientSnapAge,clientSnapGap=1f/NetworkRate,clientLastState;
    int clientSnapshotTicks=-1;
    V[] clientPrevPos=new V[Slots],clientCurrPos=new V[Slots],clientPrevAim=new V[Slots],clientCurrAim=new V[Slots];
    bool[] clientPrevAlive=new bool[Slots],clientCurrAlive=new bool[Slots];
    bool countdownActive;
    V cam,shakeOffset,mouseLogical;
    bool priorMouse;
    Material ink;
    Font font;
    Texture2D[] itemIcons=new Texture2D[15];
    V inset=>new V((Screen.width-1280*Scale)*.5f,(Screen.height-720*Scale)*.5f);
    float Scale=>Min(Screen.width/1280f,Screen.height/720f);
    bool inMatch=>run!=null;
    bool localAlive=>inMatch&&localSlot>=0&&localSlot<run.players.Length&&run.players[localSlot].alive;

    void Awake(){
        Application.targetFrameRate=RenderFps;QualitySettings.vSyncCount=0;Cursor.visible=true;
        if(PlayerPrefs.GetInt("SiegeFullscreen",0)==1)Screen.SetResolution(Screen.currentResolution.width,Screen.currentResolution.height,FullScreenMode.FullScreenWindow);
        Camera camera=GetComponent<Camera>();camera.clearFlags=CameraClearFlags.SolidColor;camera.backgroundColor=new Color(.025f,.04f,.055f);camera.cullingMask=0;camera.orthographic=true;
        ink=new Material(Resources.Load<Shader>("MineInk"));font=Font.CreateDynamicFontFromOSFont(new[]{"Microsoft YaHei UI","Microsoft YaHei","SimHei","Arial"},18);
        darkFlash=PlayerPrefs.GetInt("DarkFlash",0)!=0;
        string[] iconNames={"","flash","fire","shield","blink","disarm","milk","","guard","stealthward","controlward","scanner","grenade","smoke","medkit"};
        for(int i=1;i<iconNames.Length;i++)if(i!=7)itemIcons[i]=Resources.Load<Texture2D>("ItemIcons/"+iconNames[i]);
        LoadCharacterArt();
        LoadArenaUI();
        LoadSounds();LoadBindings();
        for(int i=0;i<Slots;i++)remoteInput[i]=new PvpInput();
    }
    void OnDestroy(){net?.Dispose();if(ink)Destroy(ink);if(font)Destroy(font);if(flashWhiteMaterial)Destroy(flashWhiteMaterial);Cursor.visible=true;}
    void OnApplicationFocus(bool focused){if(!focused&&inMatch){storeOpen=false;mapInspect=false;suppressMouse=true;Cursor.visible=true;}}
    bool Down(KeyCode key)=>Input.GetKeyDown(key);
    bool Key(KeyCode key)=>Input.GetKey(key);

    void Update(){
        if(Down(KeyCode.F11))ToggleFullscreen();
        Cursor.visible=true;
        if(mode!=LobbyMode.None)PollNetwork();
        if(run!=null&&run.ended&&mode==LobbyMode.Host&&Down(KeyCode.R)){run=null;round++;ResetControls();countdownActive=false;countdownRemaining=10;status="新一局即将开始。";}
        if(run==null){UpdateProfiles();return;}
        if(mode==LobbyMode.Client)AdvanceClientVisuals(Time.unscaledDeltaTime);
        if(startBanner>0){
            startBanner=Max(0,startBanner-Time.unscaledDeltaTime);
            if(mode==LobbyMode.Host){networkSendTimer+=Time.unscaledDeltaTime;if(networkSendTimer>=NetworkInterval){networkSendTimer=Max(0f,networkSendTimer-NetworkInterval);BroadcastState();}}
            UpdateCamera();return;
        }
        HandleMenus();
        UpdateCameraAndInput();
        if(mode==LobbyMode.Host){
            accumulator+=Min(Time.unscaledDeltaTime,.15f);
            while(accumulator>=PvpRun.Step&&!run.ended){PvpInput[] controls=new PvpInput[Slots];for(int i=0;i<Slots;i++)controls[i]=ControlForTick(i);run.Tick(controls);soundEvents.Read(run,localSlot);accumulator-=PvpRun.Step;}
            if(run.ended)accumulator=0;
            networkSendTimer+=Time.unscaledDeltaTime;
            if(networkSendTimer>=NetworkInterval){networkSendTimer=Max(0f,networkSendTimer-NetworkInterval);BroadcastState();}
        }else if(mode==LobbyMode.Client&&localSlot>=0){
            networkSendTimer+=Time.unscaledDeltaTime;
            if(networkSendTimer>=NetworkInterval){networkSendTimer=Max(0f,networkSendTimer-NetworkInterval);SendInput();}
        }
        ApplyLocalHitFeedback();
        if(shakeTimer>0){shakeTimer=Max(0,shakeTimer-Time.unscaledDeltaTime);float a=shakePower*(shakeTimer/Max(.01f,shakeDuration));shakeOffset=UnityEngine.Random.insideUnitCircle*a;}else shakeOffset=V.zero;
        UpdateCamera();
    }
    void ToggleFullscreen(){
        bool full=Screen.fullScreen;
        if(full)Screen.SetResolution(1280,720,FullScreenMode.Windowed);
        else Screen.SetResolution(Screen.currentResolution.width,Screen.currentResolution.height,FullScreenMode.FullScreenWindow);
        PlayerPrefs.SetInt("SiegeFullscreen",full?0:1);PlayerPrefs.Save();
    }
    V LogicalMouse(){return (new V(Input.mousePosition.x,Screen.height-Input.mousePosition.y)-inset)/Max(.01f,Scale);}
    V MapTarget(V pointer){
        V world=(pointer-MiniOrigin)/MiniScale;
        if(run.Inside(world))return world;
        // Project the empty corners of the panel onto the nearest diamond edge.
        V side=Corner(world.x<run.WorldW*.5f?2:0);
        V edge=Corner(world.y<run.WorldH*.5f?3:1)-side;
        return side+edge*Clamp01(V.Dot(world-side,edge)/edge.sqrMagnitude);
    }
    bool UpdatePointer(V pointer,bool mouse,bool right){
        mouseLogical=pointer;
        var me=run.players[localSlot];
        bool pressed=mouse&&!priorMouse,released=!mouse&&priorMouse;
        bool overMap=MiniPanel.Contains(pointer);
        // Capture only a press that began on the map. Do not hand it to the weapon
        // on drag-out, menu interruption, or button release.
        if(!mouse||Modal||run.ended)mapInspect=false;
        else if(pressed)mapInspect=overMap&&drag<0;
        if(mapInspect&&overMap){
            // Pressing a displaced portrait inspects the real location, not the display offset.
            // Don't follow the player after this sample: a target may leave sight.
            if(pressed){
                int slot=RadarPinAt(pointer);
                inspectingPin=slot>=0&&slot<run.players.Length&&run.RadarVisible(MyTeam,run.players[slot])&&me.blind<=0;
                inspectPress=pointer;
                if(inspectingPin)inspectedCamera=run.Camera(run.players[slot].pos);
            }
            if((pointer-inspectPress).sqrMagnitude>4)inspectingPin=false;
            if(!inspectingPin)inspectedCamera=run.Camera(MapTarget(pointer));
        }

        bool focus=!Modal&&!mapInspect&&me.alive&&!run.ended;
        localInput.scope=right&&(me.weaponId==0||me.weaponId==2)&&me.scoutEnd<=run.ticks&&
            (focus||(mapInspect&&me.alive&&localInput.scope));
        UpdateCamera();
        if(!mapInspect)localInput.aim=pointer+cam-shakeOffset;
        if(pressed)suppressMouse=OverHud(pointer);
        if(!focus)suppressMouse=true;
        localInput.fireHeld=mouse&&!suppressMouse;
        if(pressed&&!suppressMouse)localInput.mousePressId++;
        if(released&&!suppressMouse)localInput.mouseReleaseId++;
        priorMouse=mouse;
        return focus;
    }
    void UpdateCameraAndInput(){
        if(localSlot<0||localSlot>=run.players.Length)return;
        var me=run.players[localSlot];
        bool focus=UpdatePointer(LogicalMouse(),Input.GetMouseButton(0),Input.GetMouseButton(1));
        bool canMove=focus||(mapInspect&&me.alive&&!Modal&&!run.ended);
        localInput.move=canMove?new V((Key(KeyCode.D)?1:0)-(Key(KeyCode.A)?1:0),(Key(KeyCode.S)?1:0)-(Key(KeyCode.W)?1:0)):V.zero;
        localInput.dash=canMove&&(Key(KeyCode.LeftShift)||Key(KeyCode.RightShift));
        if(focus){
            for(int i=0;i<me.capacity;i++)if(Down(bindings[i]))UseSlot(i);
            if(Down(bindings[6]))localInput.visionUseId++;
            if(Down(bindings[7]) && me.hasCentralGrenade)UseSlot(PvpRun.GrenadeSlot-1);
            if(Down(bindings[5])&&(run.noCooldown||me.readyAt<=run.ticks)){
                if(me.characterId==7)targetOpen=true;
                else if(me.characterId!=2)QueueSkill(-1);
            }
            if(Down(KeyCode.R))localInput.reloadId++;
            if(run.training&&Down(KeyCode.G))run.PlaceDummy(localInput.aim);
        }else if(me.aimingGrenade){localInput.selectedItem=0;localInput.selectId++;}
    }
    PvpInput ControlForTick(int id){
        PvpInput s=id==0?localInput:remoteInput[id];
        if(id>0&&!connected[id])s=new PvpInput();
        PvpInput c=s.Copy();c.mousePressed=NewEvent(id,0,s.mousePressId);c.mouseReleased=NewEvent(id,1,s.mouseReleaseId);c.useShield=NewEvent(id,2,s.shieldId);c.useDisarm=NewEvent(id,3,s.disarmId);c.selectChanged=NewEvent(id,4,s.selectId);c.buyItem=NewEvent(id,5,s.buyItemId)?s.buyItem:0;c.reload=NewEvent(id,6,s.reloadId);
        c.useSlot=NewEvent(id,7,s.useId)?s.useSlot:0;
        c.swap=NewEvent(id,8,s.swapId);c.cast=NewEvent(id,9,s.skillId);c.useVision=NewEvent(id,10,s.visionUseId);return c;
    }
    bool NewEvent(int id,int action,int value){if(value<=consumed[id,action])return false;consumed[id,action]=value;return true;}
    void QueueItem(int item){localInput.buyItem=item;localInput.buyItemId++;}
    void UpdateCamera(){
        if(run==null||localSlot<0||localSlot>=run.players.Length)return;
        if(mapInspect){cam=inspectedCamera+shakeOffset;return;}
        V ahead=localInput.scope?V.ClampMagnitude(mouseLogical-new V(640,360),370):V.zero;
        var player=run.players[localSlot];
        cam=run.Camera(player.scoutEnd>run.ticks?player.scoutPos:player.pos+ahead)+shakeOffset;
    }

    void StartHost(int size){
        try{ResetControls();round=0;matchSize=PvpRun.Size(size);net=new PvpNet();net.StartHost(Port);mode=LobbyMode.Host;roomAddress=LocalIPv4();localSlot=0;connected=new bool[Slots];connected[0]=true;names=new string[Slots];names[0]=SafeName(playerName,"房主");weaponIds=new int[Slots];weaponIds[0]=localGun;characterIds=new int[Slots];characterIds[0]=localCharacterId;countdownActive=false;countdownRemaining=10;status="房间已创建。把显示的IPv4地址发给队友；人齐后自动倒数10秒。";roomTimer=0;}
        catch(Exception e){net?.Dispose();net=null;mode=LobbyMode.None;status="创建失败："+e.Message;}
    }
    void JoinHost(){
        try{ResetControls();round=0;net=new PvpNet();net.StartClient(hostAddress.Trim(),Port);mode=LobbyMode.Client;connected=new bool[Slots];countdownActive=false;localSlot=-1;joinTimer=0;serverTimer=0;connectTimer=0;status="正在联系房主…";}
        catch(Exception e){net?.Dispose();net=null;mode=LobbyMode.None;status="连接失败："+e.Message;}
    }
    static string SafeName(string value,string fallback){if(String.IsNullOrWhiteSpace(value))return fallback;string s=value.Trim();return s.Length>12?s.Substring(0,12):s;}
    void PollNetwork(){
        if(net==null)return;
        while(net.TryReceive(out PvpNet.Datagram d)){
            PvpWirePacket p;try{p=JsonUtility.FromJson<PvpWirePacket>(d.json);}catch{continue;}if(p==null)continue;
            if(mode==LobbyMode.Host)HandleHostPacket(p,d.endpoint);else HandleClientPacket(p);
        }
        if(mode==LobbyMode.Host){
            for(int i=1;i<matchSize;i++)if(connected[i]&&Time.realtimeSinceStartup-lastSeen[i]>7){run?.Disconnect(i);connected[i]=false;names[i]="空位";endpoints[i]=null;remoteInput[i]=new PvpInput();}
            if(run==null){
                if(playerCount>=requiredPlayers){if(!countdownActive){countdownActive=true;countdownRemaining=10;}countdownRemaining-=Time.unscaledDeltaTime;if(countdownRemaining<=0){countdownRemaining=0;StartMatch();}}
                else{countdownActive=false;countdownRemaining=10;}
            }
            roomTimer+=Time.unscaledDeltaTime;if(run==null&&roomTimer>.3f){roomTimer=0;BroadcastRoom();}
        }else if(mode==LobbyMode.Client){
            if(localSlot<0){connectTimer+=Time.unscaledDeltaTime;joinTimer+=Time.unscaledDeltaTime;if(joinTimer>.45f){joinTimer=0;Send(new PvpWirePacket{kind="join",playerName=SafeName(playerName,"玩家"),characterId=localCharacterId,weaponId=localGun});}if(connectTimer>10)status="尚未收到房主回应；请检查IP、端口或防火墙。";}
            else{serverTimer+=Time.unscaledDeltaTime;if(serverTimer>1){serverTimer=0;Send(new PvpWirePacket{kind="ping",slot=localSlot,characterId=localCharacterId,weaponId=localGun});}}
        }
    }
    void HandleHostPacket(PvpWirePacket p,IPEndPoint endpoint){
        string key=endpoint.ToString();int slot=Array.FindIndex(endpoints,e=>e!=null&&e.Equals(endpoint));
        if(p.kind=="join"){
            if(slot<0){if(run!=null){net.SendHost(JsonUtility.ToJson(new PvpWirePacket{kind="reject",note="比赛已经开始，无法加入。"}),endpoint);return;}if(playerCount>=matchSize){net.SendHost(JsonUtility.ToJson(new PvpWirePacket{kind="reject",note="房间已满。"}),endpoint);return;}slot=Array.FindIndex(connected,1,matchSize-1,x=>!x);if(slot<0){net.SendHost(JsonUtility.ToJson(new PvpWirePacket{kind="reject",note="房间已满。"}),endpoint);return;}endpoints[slot]=endpoint;connected[slot]=true;names[slot]=SafeName(p.playerName,"玩家"+(slot+1));characterIds[slot]=Clamp(p.characterId,0,PvpCharacterArt.CharacterCount-1);remoteInput[slot]=new PvpInput();}
            if(run==null&&slot>=1&&p.characterId>=0)characterIds[slot]=Clamp(p.characterId,0,PvpCharacterArt.CharacterCount-1);
            if(run==null){weaponIds[slot]=Clamp(p.weaponId,0,2);characterIds[slot]=Clamp(p.characterId,0,CharacterCount-1);}
            lastSeen[slot]=Time.realtimeSinceStartup;net.SendHost(JsonUtility.ToJson(new PvpWirePacket{kind="welcome",slot=slot,playerCount=playerCount,matchSize=matchSize,countdown=countdownActive?countdownRemaining:-1,names=names,connected=connected,characterIds=(int[])characterIds.Clone(),weaponIds=(int[])weaponIds.Clone(),round=round}),endpoint);if(run==null)BroadcastRoom();return;
        }
        if(slot<1)return;lastSeen[slot]=Time.realtimeSinceStartup;
        if(p.kind=="character"||p.kind=="ping"){
            if(run==null&&(characterIds[slot]!=p.characterId||weaponIds[slot]!=p.weaponId)){
                weaponIds[slot]=Clamp(p.weaponId,0,2);
                characterIds[slot]=Clamp(p.characterId,0,CharacterCount-1);
                BroadcastRoom();
            }
            return;
        }
        if(p.kind=="input"&&p.round==round&&run!=null&&p.input!=null)remoteInput[slot]=p.input;
    }
    void HandleClientPacket(PvpWirePacket p){
        if(p.round<round)return;
        if(p.round>round){round=p.round;run=null;ResetControls();}
        if(p.kind=="room"&&run!=null)return;
        if(p.weaponIds!=null&&p.weaponIds.Length==Slots)weaponIds=p.weaponIds;
        if(p.kind=="reject"){status=p.note;return;}
        if(p.kind=="welcome"){localSlot=p.slot;matchSize=PvpRun.Size(p.matchSize);if(p.names!=null)names=p.names;if(p.connected!=null)connected=p.connected;if(p.characterIds!=null)characterIds=p.characterIds;countdownActive=p.countdown>=0;countdownRemaining=Max(0,p.countdown);status="已连接房间，等待玩家加入。";serverTimer=0;connectTimer=0;return;}
        if(p.kind=="room"){matchSize=PvpRun.Size(p.matchSize);if(p.names!=null)names=p.names;if(p.connected!=null)connected=p.connected;if(p.characterIds!=null){characterIds=p.characterIds;}countdownActive=p.countdown>=0;countdownRemaining=Max(0,p.countdown);status="房间人数："+p.playerCount+" / "+matchSize;if(!p.started){run=null;startBanner=0;storeOpen=false;helpOpen=false;}return;}
        if(p.kind=="state"&&p.snapshot!=null&&localSlot>=0){
            if(run==null){run=new PvpRun(PvpRun.Size(p.matchSize),p.names??names,p.characterIds??characterIds,null,PvpRun.Size(p.matchSize)==2);lastLocalHp=100f;lastLocalShots=-1f;clientLastState=0f;clientSnapGap=1f/NetworkRate;clientSnapAge=0f;clientSnapshotTicks=-1;for(int i=0;i<Slots;i++){clientPrevAlive[i]=false;clientCurrAlive[i]=false;clientPrevPos[i]=clientCurrPos[i]=V.zero;}}
            if(p.snapshot.ticks<clientSnapshotTicks)return;
            AcceptClientSnapshot(p.snapshot);
            if(p.names!=null)names=p.names;startBanner=p.countdown;status="比赛进行中";
        }
    }
    void Send(PvpWirePacket p){if(net!=null)net.SendServer(JsonUtility.ToJson(p));}
    PvpWirePacket RoomPacket(string kind)=>new PvpWirePacket{kind=kind,playerCount=playerCount,matchSize=matchSize,countdown=kind=="state"?startBanner:countdownActive?countdownRemaining:-1,started=run!=null,names=(string[])names.Clone(),connected=(bool[])connected.Clone(),characterIds=(int[])characterIds.Clone(),weaponIds=(int[])weaponIds.Clone(),round=round};
    void BroadcastRoom(){string json=JsonUtility.ToJson(RoomPacket("room"));for(int i=1;i<matchSize;i++)if(connected[i]&&endpoints[i]!=null)net.SendHost(json,endpoints[i]);}
    void BroadcastState(){if(net==null||mode!=LobbyMode.Host)return;PvpWirePacket packet=RoomPacket("state");packet.snapshot=run.Snapshot();byte[] json=PvpNet.Pack(JsonUtility.ToJson(packet));for(int i=1;i<matchSize;i++)if(connected[i]&&endpoints[i]!=null)net.SendHost(json,endpoints[i]);}
    void SendInput(){if(net!=null&&localSlot>=0)Send(new PvpWirePacket{kind="input",round=round,slot=localSlot,input=localInput.Copy()});}
    void StartMatch(){if(mode!=LobbyMode.Host||playerCount!=matchSize)return;string[] roster=new string[Slots];Array.Copy(names,roster,Slots);ResetControls();run=new PvpRun(matchSize,roster,characterIds,weaponIds,matchSize==2);localSlot=0;soundEvents.Read(run,localSlot);storeOpen=false;helpOpen=false;accumulator=0;startBanner=2;lastLocalHp=100f;lastLocalShots=-1f;Array.Clear(consumed,0,consumed.Length);status="比赛开始";BroadcastState();}
    static float HitShakePower(float damage)=>damage<10f?4f:damage<25f?7f:10f;
    static float HitShakeDuration(float damage)=>damage<10f?.18f:damage<25f?.24f:.32f;
    void StartShake(float power,float duration){
        if(power<=0f||duration<=0f)return;
        float current=shakeTimer>0f?shakePower*(shakeTimer/Max(.01f,shakeDuration)):0f;
        if(power<current)return;
        shakePower=power;shakeDuration=duration;shakeTimer=duration;
    }
    void StartHitShake(float damage){if(damage>.01f)StartShake(HitShakePower(damage),HitShakeDuration(damage));}
    void StartFireShake(int weaponId){
        PvpWeaponDef w=PvpRun.Weapons[weaponId>=0&&weaponId<PvpRun.Weapons.Length?weaponId:0];
        StartShake(w.fireShakePower,w.fireShakeDuration);
    }
    void ApplyLocalHitFeedback(){
        if(run==null||localSlot<0||localSlot>=run.players.Length){lastLocalHp=-1f;lastLocalShots=-1f;return;}
        PvpPlayer me=run.players[localSlot];float hp=me.hp;
        if(lastLocalHp<0f){lastLocalHp=hp;lastLocalShots=me.shots;return;}
        if(hp<lastLocalHp)StartHitShake(lastLocalHp-hp);
        if(lastLocalShots>=0&&me.shots>lastLocalShots)StartFireShake(me.lastGun);
        lastLocalHp=hp;lastLocalShots=me.shots;
    }
    void AcceptClientSnapshot(PvpSnapshot s){
        float now=Time.unscaledTime;
        bool newSimulationTick=s.ticks!=clientSnapshotTicks;
        if(newSimulationTick){
            if(clientLastState>0f)clientSnapGap=Lerp(clientSnapGap,Clamp(now-clientLastState,1f/120f,.12f),.25f);
            for(int i=0;i<Slots;i++){clientPrevPos[i]=clientCurrPos[i];clientPrevAim[i]=clientCurrAim[i];clientPrevAlive[i]=clientCurrAlive[i];}
        }
        run.Apply(s);
        soundEvents?.Read(run,localSlot);
        if(newSimulationTick){
            for(int i=0;i<run.players.Length&&i<Slots;i++){PvpPlayer p=run.players[i];clientCurrPos[i]=p.pos;clientCurrAim[i]=p.aim;clientCurrAlive[i]=p.alive;}
            clientSnapAge=0f;clientLastState=now;clientSnapshotTicks=s.ticks;
        }
    }
    // Client-side render smoothing: predictions are derived from two host snapshots, never simulated/hit-tested locally.
    void AdvanceClientVisuals(float dt){
        if(run==null||mode!=LobbyMode.Client)return;
        clientSnapAge+=dt;float t=Clamp01(clientSnapAge/Max(.001f,clientSnapGap));
        for(int i=0;i<run.players.Length&&i<Slots;i++){
            PvpPlayer p=run.players[i];
            bool glide=p.alive&&clientCurrAlive[i]&&clientPrevAlive[i]&&(clientCurrPos[i]-clientPrevPos[i]).sqrMagnitude<=120f*120f;
            if(glide){p.pos=clientCurrPos[i]+(clientCurrPos[i]-clientPrevPos[i])*t;p.aim=clientCurrAim[i]+(clientCurrAim[i]-clientPrevAim[i])*t;}
            else{p.pos=clientCurrPos[i];if(p.alive)p.aim=clientCurrAim[i];}
        }
        foreach(PvpBullet b in run.bullets)b.pos+=b.vel*dt;
        foreach(var arrow in run.arrows)arrow.pos+=arrow.dir*(PvpRun.ArrowSpeed*dt);
        foreach(PvpGrenade g in run.grenades){if(g.ttl<=0)continue;g.ttl-=dt;g.pos=V.Lerp(g.from,g.to,Clamp01(1f-g.ttl/Max(.01f,g.total)));}
    }
    string LocalIPv4(){try{return Dns.GetHostEntry(Dns.GetHostName()).AddressList.FirstOrDefault(a=>a.AddressFamily==AddressFamily.InterNetwork&&!a.ToString().StartsWith("169.254."))?.ToString()??"127.0.0.1";}catch{return "127.0.0.1";}}
    void OnPostRender(){if(run!=null&&ink)RenderWorld();}
}
