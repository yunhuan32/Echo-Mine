using System;
using System.Collections.Generic;
using UnityEngine;
using static UnityEngine.Mathf;

[Serializable]
public sealed class ArenaProfile {
    public string key,title,story,weapon,skill;
}
[Serializable]
public sealed class ArenaProfiles {
    public ArenaProfile[] characters;
}

public partial class PvpGame {
    enum Plate { Primary, Secondary, Duel, Squad, Profile }
    readonly Texture2D[,] buttons=new Texture2D[5,3];
    Texture2D arenaLogo,arenaPanel,orbit,rosterTray,album;
    GUIStyle arenaInput;
    readonly Dictionary<Rect,float> hover=new Dictionary<Rect,float>();
    readonly ArenaProfile[] profiles=new ArenaProfile[CharacterCount];
    bool profilesOpen;
    int previewAction;
    static readonly string[] ActionLabels={"待机","奔跑","跑动开火","站立开火","投掷"};
    static Texture2D Art(string key)=>Resources.Load<Texture2D>("ArenaUI/"+key);

    void LoadArenaUI(){
        string[] states={"","Hot","Down"};
        foreach(Plate plate in Enum.GetValues(typeof(Plate)))
            for(int i=0;i<3;i++)buttons[(int)plate,i]=Art(plate+states[i]);
        arenaLogo=Art("Logo");arenaPanel=Art("Panel");orbit=Art("Orbit");
        rosterTray=Art("Tray");album=Art("Album");
        var data=JsonUtility.FromJson<ArenaProfiles>(Resources.Load<TextAsset>("CharacterProfiles").text);
        for(int i=0;i<CharacterCount;i++){
            profiles[i]=Array.Find(data.characters,p=>p.key==CharacterKeys[i])
                ?? new ArenaProfile{title=CharacterNames[i],story="",weapon=""};
        }
    }

    void UpdateProfiles(){
        if(!profilesOpen||mode!=LobbyMode.None)return;
        if(Down(KeyCode.Escape)){profilesOpen=false;return;}
        if(Down(KeyCode.LeftArrow))SetLocalCharacter((localCharacterId+CharacterCount-1)%CharacterCount);
        if(Down(KeyCode.RightArrow))SetLocalCharacter((localCharacterId+1)%CharacterCount);
    }

    string ArenaField(Rect r,string value,int limit){
        if(arenaInput==null){
            arenaInput=new GUIStyle(GUI.skin.textField){font=font,fontSize=18,alignment=TextAnchor.MiddleLeft,
                padding=new RectOffset(13,13,0,0)};
            foreach(var style in new[]{arenaInput.normal,arenaInput.hover,arenaInput.active,arenaInput.focused}){
                style.background=null;style.textColor=Color.white;
            }
        }
        FillRect(r,new Color(.055f,.074f,.16f,.9f));
        FillRect(new Rect(r.x,r.yMax-2,r.width,2),r.Contains(Event.current.mousePosition)?blueColor:new Color(.52f,.55f,.81f));
        return GUI.TextField(r,value,limit,arenaInput);
    }

    // Hit bounds stay fixed while the art eases out, so the edge never flickers.
    Rect Raised(Rect r,bool card,out int state){
        bool hot=GUI.enabled&&r.Contains(Event.current.mousePosition);
        state=hot?(Input.GetMouseButton(0)?2:1):0;
        hover.TryGetValue(r,out float amount);
        if(Event.current.type==EventType.Repaint){
            amount=MoveTowards(amount,hot?1f:0f,Time.unscaledDeltaTime*10);
            hover[r]=amount;
        }
        float lift=state==2?-.18f:SmoothStep(0,1,amount);
        float grow=lift*(card?4f:Min(6f,r.width*.032f));
        float dy=card?grow:grow*.55f;
        return new Rect(r.x-grow,r.y-dy-lift*(card?9f:4f),r.width+grow*2,r.height+dy*2);
    }
    bool Button(Rect r,string text,bool primary=false)=>ArtButton(r,text,primary?Plate.Primary:Plate.Secondary);
    bool ArtButton(Rect hit,string text,Plate plate){
        Rect face=Raised(hit,false,out int state);
        Color saved=GUI.color;
        if(!GUI.enabled)GUI.color=new Color(.68f,.7f,.8f,.72f);
        GUI.DrawTexture(face,buttons[(int)plate,state]);
        if(plate==Plate.Primary||plate==Plate.Secondary){
            Color tint=plate==Plate.Secondary&&state!=1?Color.white:new Color(.075f,.09f,.21f);
            int size=hit.height>=48?18:hit.height>=39?16:14;
            if(text.Length>=10&&hit.width<190)size=14;
            Label(face,text,size,tint,true,TextAnchor.MiddleCenter);
        }
        GUI.color=saved;
        return GUI.Button(hit,GUIContent.none,GUIStyle.none);
    }

    void DrawProfiles(){
        int id=localCharacterId;
        var p=profiles[id];
        GUI.DrawTexture(new Rect(0,0,1280,720),album);
        GUI.DrawTexture(new Rect(683,23,574,522),arenaPanel);
        if(Button(new Rect(35,24,164,47),"返回  [Esc]"))profilesOpen=false;
        Color indigo=new Color(.16f,.14f,.37f);
        Label(new Rect(221,24,188,47),"人物介绍",26,indigo,true);
        Label(new Rect(339,27,320,45),"←  选角  →",15,indigo,true);
        var matrix=GUI.matrix;
        GUIUtility.RotateAroundPivot(-5,new Vector2(248,310));
        FillRect(new Rect(56,115,388,409),new Color(.28f,.2f,.52f,.30f));
        FillRect(new Rect(51,107,388,409),Color.white);
        GUI.DrawTexture(new Rect(59,115,372,372),characterCards[id],ScaleMode.ScaleToFit);
        Label(new Rect(67,487,354,28),"ECHO  MINE      /      COLLECTION     "+(id+1).ToString("00"),13,indigo,true);
        GUI.matrix=matrix;
        GUI.DrawTexture(new Rect(303,39,450,482),orbit);
        GUI.DrawTexture(new Rect(341,36,384,513),characterPortraits[id],ScaleMode.ScaleToFit);

        Label(new Rect(765,65,413,25),"NO. "+(id+1).ToString("00")+"    /    "+p.title,16,blueColor,true);
        Label(new Rect(763,92,417,59),CharacterNames[id],39,Color.white,true);
        Label(new Rect(766,154,415,29),"卡面武器     "+p.weapon,16,goldColor,true);
        Label(new Rect(766,195,415,92),p.story,17,textColor,false,TextAnchor.UpperLeft);
        FillRect(new Rect(766,288,410,1),new Color(.6f,.62f,.92f,.48f));
        Label(new Rect(766,299,410,30),"角色技能",17,blueColor,true);
        Label(new Rect(766,331,412,57),String.IsNullOrWhiteSpace(p.skill)?"暂未开放":p.skill,16,textColor,false,TextAnchor.UpperLeft);
        Texture2D strip=characterAnimation[id,previewAction];
        int frame=FloorToInt(Time.unscaledTime*AnimationFps[previewAction])%4;
        GUI.DrawTextureWithTexCoords(new Rect(762,381,124,124),strip,new Rect(frame*.25f,0,.25f,1));
        Label(new Rect(898,393,286,36),"动作预览    /    "+ActionLabels[previewAction],16,textColor,true);
        if(Button(new Rect(897,441,193,43),"切换动作",true))previewAction=(previewAction+1)%ActionLabels.Length;
        DrawRosterTray();
    }
}
