using UnityEngine;
using V=UnityEngine.Vector2;
using static UnityEngine.Mathf;

public partial class PvpGame {
    const int Rink=0x101c25, FloorA=0x172630, FloorB=0x1a2b35, Dark=0x071018, White=0xf2fbff, Cyan=0x52e6ff, Orange=0xff835f, Green=0x68f0c1, Violet=0xc591ff, Flame=0xff633c;
    static Color32 Dye(int rgb,int alpha=255)=>new Color32((byte)(rgb>>16),(byte)(rgb>>8),(byte)rgb,(byte)alpha);
    static V Dir(float a)=>new V(Cos(a),Sin(a));
    static void Vertex(V p)=>GL.Vertex3(p.x,p.y,0);
    static void Triangle(V a,V b,V c){Vertex(a);Vertex(b);Vertex(c);}
    static void Quad(V a,V b,V c,V d){Triangle(a,b,c);Triangle(a,c,d);}
    static void Box(float x,float y,float w,float h,int color,int alpha=255){GL.Color(Dye(color,alpha));Quad(new V(x,y),new V(x+w,y),new V(x+w,y+h),new V(x,y+h));}
    static void Line(V a,V b,float width,int color,int alpha=255){V d=V.Perpendicular(b-a).normalized*width*.5f;GL.Color(Dye(color,alpha));Quad(a-d,a+d,b+d,b-d);}
    static void Disc(V p,float radius,int color,int n=24,float start=0,int alpha=255){GL.Color(Dye(color,alpha));V a=p+Dir(start)*radius;for(int i=1;i<=n;i++){V b=p+Dir(start+i*PI*2/n)*radius;Triangle(p,a,b);a=b;}}
    static void Ring(V p,float radius,float width,int color,int n=40,float start=0,int alpha=255,float percent=1){GL.Color(Dye(color,alpha));V a=Dir(start);for(int i=1;i<=n;i++){V b=Dir(start+i*PI*2*percent/n);Quad(p+a*radius,p+a*(radius-width),p+b*(radius-width),p+b*radius);a=b;}}
    static void Glow(V p,float radius,int color){for(int i=1;i<=4;i++)Disc(p,i*radius*.25f,color,22,0,11);}
    void RenderWorld(){
        GL.PushMatrix();GL.LoadPixelMatrix(-inset.x/Scale,1280+inset.x/Scale,720+inset.y/Scale,-inset.y/Scale);ink.SetPass(0);GL.Begin(GL.TRIANGLES);
        DrawFloor();
        DrawCrystalsAndMines();DrawFlames();DrawBulletsAndGrenades();DrawEffects();DrawFog();DrawArrows();DrawEnemyTowerRanges();
        DrawPlayers();DrawHitDirection();DrawAimPreview();DrawLowHealthAndDamage();DrawRadar();
        GL.End();GL.PopMatrix();
    }
    void DrawFloor(){
        Box(0,0,1280,720,Dark);
        int firstX=Max(0,FloorToInt(cam.x/96)),firstY=Max(0,FloorToInt(cam.y/96));
        for(int x=firstX;x<Min(CeilToInt(run.WorldW/96f),firstX+16);x++)for(int y=firstY;y<Min(CeilToInt(run.WorldH/96f),firstY+9);y++){
            float sx=x*96-cam.x,sy=y*96-cam.y;Box(sx,sy,95,95,Rink);Box(sx+1,sy+1,93,93,((x*7+y*13)%3)==0?FloorB:FloorA,255);
            Box(sx+7,sy+7,4,4,0x344c58);Box(sx+84,sy+7,4,4,0x344c58);
            if((x*11+y*19)%9==0){Line(new V(sx+20,sy+65),new V(sx+68,sy+42),2,0x38505b,100);}
        }
        for(int lane=0;lane<PvpRun.Lanes;lane++)for(int i=0;i<8;i++){
            V a=run.LanePoint(lane,i)-cam,b=run.LanePoint(lane,i+1)-cam;
            Line(a,b,240,0x324658,170);Disc(b,120,0x324658,30,0,120);
            V side=V.Perpendicular((b-a).normalized)*111;
            Line(a+side,b+side,3,0x7396a8,130);Line(a-side,b-side,3,0x7396a8,130);
            for(int j=0;j<8;j++){
                V mid=V.Lerp(a,b,(j+.5f)/8);
                Line(mid,mid+(b-a).normalized*22,3,0x99cce0,90);
            }
        }
        foreach(var route in run.routes){
            int color=route.team<0?Green:TeamTint(route.team);
            V start=route.start-cam,end=route.end-cam,axis=(end-start).normalized;
            Line(start,end,route.radius*2,color,25);
            for(float i=65;i<(end-start).magnitude;i+=165){
                V pt=start+axis*i,side=V.Perpendicular(axis)*13;
                if(pt.x<-50||pt.x>1330||pt.y<-50||pt.y>770)continue;
                Line(pt+side,pt+axis*15,4,color,145);Line(pt-side,pt+axis*15,4,color,145);
                if(route.team<0){Line(pt+side,pt-axis*15,4,color,145);Line(pt-side,pt-axis*15,4,color,145);}
            }
        }
        foreach(var pad in run.launchers){
            V pt=pad.start-cam,axis=(pad.end-pad.start).normalized,side=V.Perpendicular(axis)*19;
            Disc(pt,pad.radius,Dark,8);Ring(pt,pad.radius,4,Orange,8);
            for(int i=-1;i<=1;i++){
                V tip=pt+axis*(i*14+6);
                Line(tip-side-axis*13,tip,5,Orange);Line(tip+side-axis*13,tip,5,Orange);
            }
        }
        for(int i=0;i<4;i++){
            V a=Corner(i)-cam,b=Corner(i+1)-cam;
            V outDir=V.Perpendicular(a-b).normalized*run.WorldW*.625f;
            GL.Color(Dye(Dark));Quad(a,b,b+outDir,a+outDir);
            Line(a,b,6,0x628395);
        }
        foreach(Rect g in run.mapGrass){float x=g.x-cam.x,y=g.y-cam.y;if(x>1280||x+g.width<0||y>720||y+g.height<0)continue;Box(x,y,g.width,g.height,0x234b3d,150);for(float k=8;k<g.width;k+=18)Line(new V(x+k,y+8),new V(x+k-5,y+g.height-7),2,0x79bb68,120);}
        foreach(Rect b in run.mapWalls){float x=b.x-cam.x,y=b.y-cam.y;if(x>1280||x+b.width<0||y>720||y+b.height<0)continue;Box(x+6,y+8,b.width,b.height,0x000000,105);Box(x,y,b.width,b.height,0x09131b);Box(x+3,y+3,b.width-6,b.height-12,0x354957);Box(x+8,y+10,b.width-16,b.height-36,0x21313c);Box(x+7,y+5,b.width-14,4,0x637986);for(float k=15;k<b.width-13;k+=19)Line(new V(x+k,y+b.height-10),new V(x+k+8,y+b.height-20),4,0x78a2b0,115);}
    }
    V Corner(int i)=>new V(run.WorldW*.5f,run.WorldH*.5f)+new V(run.WorldW*.5f,run.WorldH*.5f)*Dir(PI*.5f*i);
    static int TeamTint(int t)=>t==0?Cyan:t==1?Orange:0xffcd68;
    void DrawCrystalsAndMines(){
        foreach(var m in run.mines){
            V p=m.pos-cam;if(p.x<-170||p.x>1450||p.y<-170||p.y>890)continue;
            int c=TeamTint(m.ownerTeam);
            Disc(p,m.radius,c,48,0,29);Ring(p,m.radius,3,c,48,0,170);
            if(m.capture>0&&run.Visible(MyTeam,m.pos))Ring(p,m.radius-9,6,TeamTint(m.capturingTeam),60,-PI/2,255,m.capture);
            Ring(p,40,3,c,6,Time.time*.18f);Disc(p,17,c,4);Disc(p,8,White,4);
        }
        foreach(var f in run.forts){
            V p=f.pos-cam;float pad=f.range+8;if(p.x< -pad||p.x>1280+pad||p.y< -pad||p.y>720+pad)continue;
            int c=TeamTint(f.team);
            if(!f.alive){if(f.kind==0)Ring(p,34,5,0x465761,8);continue;}
            bool seen=f.team==MyTeam||run.Visible(MyTeam,f.pos);
            if(f.kind==2&&!seen)continue;
            if(f.kind==1){
                Glow(p,120,c);Ring(p,205,2,c,64,0,120);Ring(p,89,4,c,8,PI/8,170);
                if(!run.Exposed(f.team))Ring(p,65,3,White,6,Time.time*.23f,165);
                Disc(p,48,Dark,6);Disc(p,42,c,4);Disc(p,28,0x19303a,4);Disc(p,13,White,4);
            }else{
                float r=f.kind==0?35:23;
                if(seen&&(f.kind==2||f.team==MyTeam))Ring(p,f.range,2,c,144,0,98);
                Disc(p,r+8,Dark,8,PI/8);Ring(p,r+6,4,c,8,PI/8);
                Disc(p,r,c,8,PI/8);
                Ring(p,r*.72f,4,Dark,6,Time.time*.3f);
                Disc(p,9,White,4);
                if(run.ticks-f.lastShot<9&&seen)Line(p,f.beam-cam,4,c,200);
                if(f.kind==0&&f.lockId>=0){
                    var target=run.players[f.lockId];
                    V endpoint=f.lockScout?target.scoutPos:target.pos;
                    if(target.team==MyTeam||(!f.lockScout&&CanSee(target))||(f.lockScout&&run.Visible(MyTeam,endpoint))){
                        Line(p,endpoint-cam,2,0xff6758,190);
                        Ring(endpoint-cam,46,3,0xff6758,36,-PI/2,220,Clamp01((run.ticks-f.lockStart)/(float)PvpRun.LockTicks));
                    }
                }
                if(f.kind==0&&seen){
                    Ring(p,51,4,Dark,48);
                    Ring(p,51,4,f.pressureTicks>=72?Orange:White,48,-PI/2,240,(f.pressureTicks/72f)*(1-f.unpressuredTicks/180f));
                }
            }
            if(seen){
                Box(p.x-43,p.y-58,86,9,Dark);Box(p.x-41,p.y-56,82*f.hp/f.maxHp,5,c);
            }
        }
    }
    void DrawArrows(){
        foreach(var arrow in run.arrows){
            if(arrow.team!=MyTeam && !run.Visible(MyTeam,arrow.pos))continue;
            V head=arrow.pos-cam, back=head-arrow.dir*18;
            V wing=V.Perpendicular(arrow.dir)*9;
            int tint=arrow.team==MyTeam ? Violet : Orange;
            Ring(head,PvpRun.ArrowRadius,2,tint,40,0,85);
            Line(head-arrow.dir*108,back,7,tint,135);
            Line(head-arrow.dir*72,back,2,White);
            GL.Color(Dye(tint));
            Triangle(head,back+wing,back-wing);
            Line(head,back+wing,2,White);
            Line(head,back-wing,2,White);
        }
    }

    void DrawEffects(){
        foreach(var w in run.wards)if(run.WardSeen(MyTeam,w)){
            V a=w.pos-cam;int color=w.team==MyTeam?Green:Orange;
            Disc(a,17,Dark,6);Ring(a,17,3,color,6);Disc(a,7,w.kind==10?Violet:color,10);
            Box(a.x-18,a.y-25,36,4,Dark);Box(a.x-18,a.y-25,36*w.hp/(w.kind==10?120:150),4,color);
        }
        foreach(var item in run.pickups)if(run.Visible(MyTeam,item.pos)){
            V a=item.pos-cam;
            Ring(a,23+2*Sin(Time.time*5),3,Orange,24);Disc(a,16,Dark,10);
            Box(a.x-6,a.y-7,12,17,Orange);Disc(a+new V(0,-7),6,White,8);
        }
        foreach(var p in run.players)if(p.scoutEnd>run.ticks&&(p.team==MyTeam||run.Visible(MyTeam,p.scoutPos)))
            Ring(p.scoutPos-cam,28,2,TeamTint(p.team),28,Time.time,210);

        foreach(var e in run.effects){
            if(e.hp<=0)continue;
            if(e.kind==5){
                V smoke=e.pos-cam;
                Disc(smoke,PvpRun.SmokeRadius,0x889cb0,48,0,216);
                for(int i=0;i<10;i++)Disc(smoke+Dir(i*.628f+Time.time*.24f)*92,64,0xb1bdc9,20,0,135);
                Ring(smoke,PvpRun.SmokeRadius,3,White,48,0,120);
                continue;
            }
            if(e.team!=MyTeam&&!run.Visible(MyTeam,e.pos))continue;
            V a=e.pos-cam;
            if(e.kind==1){
                Disc(a,180,Green,44,0,24);Ring(a,180,3,Green,48,0,160);
                Box(a.x-4,a.y-18,8,36,Green);Box(a.x-18,a.y-4,36,8,Green);
            }else if(e.kind==2){
                V t=V.Perpendicular(e.dir)*(e.size.x*.5f),edge=e.dir*10;
                int tint=TeamTint(e.team);
                Line(a-t,a+t,24,tint,64);
                Line(a-t+edge,a+t+edge,3,tint);Line(a-t-edge,a+t-edge,3,tint);
                Line(a-t-edge,a-t+edge,4,tint);Line(a+t-edge,a+t+edge,4,tint);
                Line(a-t,a-t+2*t*Clamp01(e.hp/200),4,White);
            }else if(e.kind==6){
                float t=(e.until-run.ticks)/15f;
                Disc(a,PvpRun.BlastRadius,Orange,36,0,(int)(150*t));
                Ring(a,PvpRun.BlastRadius*(1-.6f*t),6,White,36,0,(int)(255*t));
            }
        }
    }
    // Blend only the cosmetic fog. All entity visibility still uses exact LOS.
    // Sample in world space so panning the camera cannot move the sampling grid.
    const int FogStep=20, FogCols=1280/FogStep+6, FogRows=720/FogStep+6;
    readonly byte[] fogMask=new byte[FogCols*FogRows];
    readonly byte[] fogHorizontal=new byte[FogCols*FogRows];
    readonly byte[] fogOpacity=new byte[FogCols*FogRows];
    static int FogKernel(byte[] src,int i,int stride){
        return src[i-2*stride]+4*src[i-stride]+6*src[i]+4*src[i+stride]+src[i+2*stride];
    }
    void SampleFog(V origin){
        int team=MyTeam;
        for(int y=0;y<FogRows;y++){
            for(int x=0;x<FogCols;x++){
                V sample=origin+new V(x*FogStep,y*FogStep);
                fogMask[y*FogCols+x]=run.Visible(team,sample)?(byte)0:(byte)1;
            }
            for(int x=2;x<FogCols-2;x++){
                int i=y*FogCols+x;
                fogHorizontal[i]=(byte)FogKernel(fogMask,i,1);
            }
        }
        for(int y=2;y<FogRows-2;y++)for(int x=2;x<FogCols-2;x++){
            int i=y*FogCols+x;
            fogOpacity[i]=(byte)((156*FogKernel(fogHorizontal,i,FogCols)+128)/256);
        }
    }
    static void FogVertex(float x,float y,byte alpha){
        GL.Color(Dye(0x030818,alpha));GL.Vertex3(x,y,0);
    }
    void DrawFog(){
        V origin=new V((Floor(cam.x/FogStep)-2)*FogStep,(Floor(cam.y/FogStep)-2)*FogStep);
        SampleFog(origin);
        V offset=origin-cam;
        for(int y=2;y<FogRows-3;y++){
            float top=offset.y+y*FogStep,bottom=top+FogStep;
            for(int x=2;x<FogCols-3;x++){
                int i=y*FogCols+x;
                byte a=fogOpacity[i],b=fogOpacity[i+1],c=fogOpacity[i+1+FogCols],d=fogOpacity[i+FogCols];
                if((a|b|c|d)==0)continue;
                float left=offset.x+x*FogStep,right=left+FogStep;
                if(a==156&&b==156&&c==156&&d==156){
                    while(x+1<FogCols-3&&fogOpacity[i+2]==156&&fogOpacity[i+2+FogCols]==156){x++;i++;right+=FogStep;}
                    Box(left,top,right-left,FogStep,0x030818,156);continue;
                }
                FogVertex(left,top,a);FogVertex(right,top,b);FogVertex(right,bottom,c);
                FogVertex(left,top,a);FogVertex(right,bottom,c);FogVertex(left,bottom,d);
            }
        }
    }
    // Tower locations are public. Draw the boundary over fog, never the target or beam.
    void DrawEnemyTowerRanges(){
        foreach(var p in run.players)if(p.launchEnd>run.ticks){
            V pt=p.launchTarget-cam;
            Ring(pt,58,3,Orange);Ring(pt,22+(p.launchEnd-run.ticks),3,White);
        }
        foreach(var tower in run.forts){
            if(tower.kind!=0||!tower.alive||tower.team==MyTeam)continue;
            V center=tower.pos-cam;float r=tower.range;
            if(center.x< -r||center.x>1280+r||center.y< -r||center.y>720+r)continue;
            Ring(center,r,8,0xff4558,192,0,38);
            const int dashes=96;
            for(int j=0;j<dashes;j++){
                V a=center+Dir(2*PI*j/dashes)*(r-1.5f);
                V b=center+Dir(2*PI*(j+.66f)/dashes)*(r-1.5f);
                Line(a,b,5,Dark,145);Line(a,b,3,0xff5663,235);
            }
        }
    }
    static readonly Rect MiniPanel=new Rect(1024,547,250,163);
    static readonly V MiniOrigin=new V(1034,556);
    float MiniScale=>230f/run.WorldW;
    V Mini(V p)=>MiniOrigin+p*MiniScale;
    void DrawRadar(){
        Box(MiniPanel.x,MiniPanel.y,MiniPanel.width,MiniPanel.height,0x08131f,250);
        Box(MiniPanel.x,MiniPanel.y,MiniPanel.width,2,mapInspect?Cyan:0x63788e);
        GL.Color(Dye(0x213447));Quad(Mini(Corner(0)),Mini(Corner(1)),Mini(Corner(2)),Mini(Corner(3)));
        for(int i=0;i<4;i++)Line(Mini(Corner(i)),Mini(Corner(i+1)),1,0x7992a6);
        for(int lane=0;lane<PvpRun.Lanes;lane++)for(int i=0;i<8;i++)
            Line(Mini(run.LanePoint(lane,i)),Mini(run.LanePoint(lane,i+1)),6,0x557085);
        foreach(var route in run.routes)Line(Mini(route.start),Mini(route.end),2,route.team<0?Green:TeamTint(route.team),120);
        foreach(var pad in run.launchers)Disc(Mini(pad.start),3,Orange,4);
        foreach(var g in run.mapGrass){V a=Mini(g.position);Box(a.x,a.y,g.width*MiniScale,g.height*MiniScale,0x27553f,175);}
        foreach(var w in run.mapWalls){V a=Mini(w.position);Box(a.x,a.y,w.width*MiniScale,w.height*MiniScale,Dark);}
        foreach(var f in run.forts)if(f.alive&&f.team==MyTeam&&f.kind!=1)Disc(Mini(f.pos),f.sight*MiniScale,Cyan,20,0,24);
        foreach(var p in run.players)if(p.team==MyTeam&&p.alive)Disc(Mini(p.pos),PvpRun.Sight(p)*MiniScale,White,20,0,36);
        foreach(var m in run.mines)Disc(Mini(m.pos),m.big?5:3.5f,TeamTint(m.ownerTeam),4);
        if(run.CenterLocked)Ring(Mini(run.CenterMine.pos),8,1.5f,White,12);
        foreach(var arrow in run.arrows)if(arrow.team==MyTeam){
            V head=Mini(arrow.pos);
            Line(head-arrow.dir*10,head,2,Violet);
            Disc(head,2.5f,White,8);
        }
        foreach(var drop in run.pickups)if(run.Visible(MyTeam,drop.pos))
            Ring(Mini(drop.pos),6,2,Orange,4);
        foreach(var w in run.wards)if(run.WardSeen(MyTeam,w)){
            V pos=Mini(w.pos);Disc(pos,4,w.team==MyTeam?Green:Violet,6);if(w.kind==10)Ring(pos,7,1,White,10);
        }
        foreach(var f in run.forts){
            V pos=Mini(f.pos);
            if(f.kind==0&&!f.alive&&!run.Visible(MyTeam,f.pos)){Disc(pos,4,0x566575,6);continue;}
            if(!f.alive)continue;
            if(f.kind==2){if(f.team==MyTeam||run.Visible(MyTeam,f.pos))Ring(pos,4.8f,1.25f,TeamTint(f.team),8);}
            else Disc(pos,f.kind==1?7:4,TeamTint(f.team),f.kind==1?4:6);
        }
        foreach(var p in run.players){
            if(p.scoutEnd>run.ticks&&(p.team==MyTeam||run.Visible(MyTeam,p.scoutPos)))
                Ring(Mini(p.scoutPos),5,2,TeamTint(p.team),12);
        }
        var alert=run.AlertTower();
        if(alert!=null)Ring(Mini(alert.pos),9,2,Orange,16,Time.time*4,220);
        V tl=Mini(cam-shakeOffset),br=Mini(cam-shakeOffset+new V(1280,720));
        int border=mapInspect?Cyan:White,opacity=mapInspect?255:160;
        float stroke=mapInspect?1.6f:1f;
        Box(tl.x,tl.y,br.x-tl.x,stroke,border,opacity);Box(tl.x,br.y-stroke,br.x-tl.x,stroke,border,opacity);
        Box(tl.x,tl.y,stroke,br.y-tl.y,border,opacity);Box(br.x-stroke,tl.y,stroke,br.y-tl.y,border,opacity);
        DrawRadarPins();
    }
    // Reuse storage every frame. Only visible players participate in placement:
    // a hidden enemy must not move a nearby icon or produce a tooltip.
    const float PinRadius=11;
    readonly V[] pinCenters=new V[PvpRun.MaxPlayers];
    readonly int[] pinSlots=new int[PvpRun.MaxPlayers];
    int pinCount;
    static readonly V[] pinOffsets=BuildPinOffsets();
    static V[] BuildPinOffsets(){
        var choices=new System.Collections.Generic.List<V>{V.zero};
        for(int ring=1;ring<=4;ring++){
            int count=6*ring;
            for(int i=0;i<count;i++)choices.Add(Dir(i*2*PI/count-PI/2)*(ring*23));
        }
        return choices.ToArray();
    }
    void LayoutRadarPins(){
        pinCount=0;
        for(int n=0;n<run.players.Length;n++){
            // Anchor yourself first; other portraits fan out around their true locations.
            int slot=(localSlot+n)%run.players.Length;
            var p=run.players[slot];
            if(!run.RadarVisible(MyTeam,p)||p.dummy)continue;
            V origin=Mini(p.pos);
            foreach(var offset in pinOffsets){
                V at=origin+offset;
                if(at.x<MiniPanel.xMin+PinRadius||at.x>MiniPanel.xMax-PinRadius||
                   at.y<MiniPanel.yMin+PinRadius||at.y>MiniPanel.yMax-PinRadius)continue;
                int k=0;
                while(k<pinCount&&(at-pinCenters[k]).sqrMagnitude>=4*PinRadius*PinRadius)k++;
                if(k!=pinCount)continue;
                pinCenters[pinCount]=at;pinSlots[pinCount++]=slot;break;
            }
        }
    }
    void DrawRadarPins(){
        LayoutRadarPins();
        foreach(var p in run.players)if(p.dummy&&run.RadarVisible(MyTeam,p))
            Disc(Mini(p.pos),4,TeamTint(p.team),8);
        for(int i=0;i<pinCount;i++){
            var p=run.players[pinSlots[i]];
            V at=pinCenters[i],origin=Mini(p.pos);
            if((at-origin).sqrMagnitude<1)continue;
            Line(origin,at,3,Dark,220);Line(origin,at,1.5f,TeamTint(p.team));
            Disc(origin,2.5f,TeamTint(p.team),10);
        }
        for(int i=0;i<pinCount;i++){
            var p=run.players[pinSlots[i]];
            V at=pinCenters[i];
            int rim=p.id==localSlot?White:run.Marked(MyTeam,p)?Violet:Dark;
            Disc(at,PinRadius,rim);Disc(at,9.6f,TeamTint(p.team));Disc(at,8,Dark);
        }
    }
    int RadarPinAt(V pointer){
        for(int i=0;i<pinCount;i++)if((pointer-pinCenters[i]).sqrMagnitude<=PinRadius*PinRadius)
            return pinSlots[i];
        return -1;
    }
    void DrawRadarFaces(){
        if(Event.current.type!=EventType.Repaint)return;
        for(int i=0;i<pinCount;i++){
            var p=run.players[pinSlots[i]];
            V at=pinCenters[i];
            var face=radarFaces[p.characterId];
            if(face)GUI.DrawTexture(new Rect(at.x-8,at.y-8,16,16),face);
        }
        if(Modal||run.ended||!MiniPanel.Contains(mouseLogical))return;
        int slot=RadarPinAt(mouseLogical);
        if(slot<0)return;
        var hovered=run.players[slot];
        string name=CharacterNames[hovered.characterId]+"  /  "+hovered.playerName;
        var tip=new Rect(MiniPanel.x,MiniPanel.y-38,MiniPanel.width,34);
        FillRect(tip,inkColor);
        GUI.DrawTexture(new Rect(tip.x+5,tip.y+3,28,28),radarFaces[hovered.characterId]);
        Label(new Rect(tip.x+38,tip.y,tip.width-40,tip.height),name,14,
            hovered.team==0?blueColor:redColor,true);
    }
    void DrawFlames(){
        foreach(PvpFlame f in run.flames){if(f.team!=MyTeam&&!run.Visible(MyTeam,f.pos))continue;V p=f.pos-cam;float flicker=.78f+.22f*Sin(Time.time*13+p.x*.07f);Disc(p,30*flicker,Flame,18,Time.time*2,75);Disc(p,20*flicker,0xffa347,14,0,145);Disc(p,9,0xffdb79,10,0,190);Ring(p,34,2,Flame,24,Time.time,135);}
    }
    void DrawBulletsAndGrenades(){
        foreach(PvpBullet b in run.bullets){if(b.team!=MyTeam&&!run.Visible(MyTeam,b.pos))continue;V p=b.pos-cam;int color=b.team==PvpRun.Blue?Cyan:Orange;Glow(p,12,color);Line(p-b.vel*.018f,p,4,color,155);Disc(p,4,White,8);}
        foreach(PvpGrenade g in run.grenades){if(g.team!=MyTeam&&!run.Visible(MyTeam,g.pos))continue;float t=Clamp01(1-g.ttl/g.total),height=Sin(t*PI)*88;V ground=g.pos-cam,ball=ground-new V(0,height);int c=g.kind==1?Violet:g.kind==3?Green:g.kind==5?White:g.kind==4?Orange:Flame;Disc(ground+new V(3,7),10,0x000000,16,0,90);Glow(ball,19,c);Disc(ball,9,c,12);Disc(ball-new V(2,3),3,White,7);}
    }
    void DrawPlayers(){
        foreach(PvpPlayer p in run.players){
            V s=p.pos-cam;
            bool glint=run.Glint(run.players[localSlot],p);
            bool visible=CanSee(p);
            if(!visible&&!glint)continue;
            if(s.x<0||s.x>1280||s.y<54||s.y>720){
                if(p.team!=MyTeam&&!mapInspect){
                    V dir=(s-new V(640,360)).normalized;
                    V point=new V(640,360)+dir*Min(600/Max(.01f,Abs(dir.x)),236/Max(.01f,Abs(dir.y)));
                    V wing=V.Perpendicular(dir)*6;
                    GL.Color(Dye(glint?White:Orange,215));Triangle(point+dir*10,point+wing-dir*6,point-wing-dir*6);
                }
                continue;
            }
            if(glint){
                V shine=s+(p.aim-p.pos).normalized*41;
                Glow(shine,16,White);Line(shine-V.right*8,shine+V.right*8,2,White,175);Line(shine-V.up*5,shine+V.up*5,2,White,175);
            }
            if(!visible)continue;
            int c=p.team==PvpRun.Blue?Cyan:Orange;V d=(p.aim-p.pos).normalized;if(d.sqrMagnitude<.01f)d=p.team==PvpRun.Blue?V.right:V.left;
            if(p.dashLeft>0&&p.dashDir.sqrMagnitude>.01f){V back=-p.dashDir.normalized;Line(s+back*14,s+back*50,9,c,55);Line(s+back*18,s+back*36,4,c,120);}
            if(p.invulnerable>0)Ring(s,31,3,0xffd453,24,Time.time*2,190);
            if(p.team==MyTeam&&run.Jammed(p))Ring(s,32,3,0x9bcfff,32,-PI/2,215,(p.screenEnd-run.ticks)/(6f*PvpRun.Hz));
            if(p.shieldTime>0)Ring(s,35,4,White,6,PI/6,245);
            if(p.id==localSlot){
                c=Cyan;Ring(s,30,3,Cyan,32,0,200);
                int count=FloorToInt(p.staminaMax/2);
                for(int i=0;i<count;i++){
                    V gem=s+new V((i-(count-1)*.5f)*13,51);
                    Disc(gem,6,Dark,4);Disc(gem,4,p.dashFailUntil>run.ticks?Flame:p.stamina>=2*(i+1)?Cyan:0x4e6371,4);
                }
            }
            if(p.burnTime>0)Ring(s,37,3,Flame,24,Time.time*3,220);
            if(p.disarmShow>0){float k=Clamp01(p.disarmShow/PvpRun.DisarmFlashSeconds);Ring(s,PvpRun.DisarmRadius,4,White,120,0,(int)(80+150*k));Ring(s,PvpRun.DisarmRadius,8,White,120,0,(int)(8+24*k));}
            else if(p.id==localSlot&&p.disarmItems>0)Ring(s,PvpRun.DisarmRadius,2,White,96,0,105);
            Disc(s+new V(0,17),16,0x000000,20,0,95);
            Glow(s,42,c);
            Ring(s,27,2,c,28,Time.time*.5f,140);
            // Preserve the full aim direction even though the artwork only faces left/right.
            V side=V.Perpendicular(d);
            GL.Color(Dye(c,225));Triangle(s+d*40,s+d*32+side*5,s+d*32-side*5);
            Box(s.x-22,s.y+38,44,5,Dark);Box(s.x-21,s.y+39,42*Clamp01(p.hp/p.maxHp),3,p.hp<=30?Flame:c);
        }
    }
    void DrawAimPreview(){
        if(localSlot<0||localSlot>=run.players.Length||Modal||mapInspect)return;
        PvpPlayer p=run.players[localSlot];
        if(p.selectedItem==12||p.selectedItem==13){
            bool shell=p.selectedItem==12;
            V origin=p.pos-cam,point=origin+V.ClampMagnitude(mouseLogical-origin,shell?PvpRun.GrenadeRange:560);
            Line(origin,point,2,White,135);
            Ring(point,shell?PvpRun.BlastRadius:PvpRun.SmokeRadius,2,shell?Orange:White,40,0,195);
            return;
        }
        if(!Input.GetMouseButton(0)||(p.selectedItem!=1&&p.selectedItem!=2))return;
        V delta=(mouseLogical+cam)-p.pos;if(delta.magnitude>560)delta=delta.normalized*560;V target=p.pos+delta;int color=p.selectedItem==1?Violet:Flame;V prior=p.pos-cam;
        for(int i=1;i<=16;i++){float t=i/16f;V world=V.Lerp(p.pos,target,t);world.y-=Sin(t*PI)*88;V now=world-cam;Line(prior,now,2,color,180);if(i%2==0)Disc(now,3,color,8);prior=now;}
        Ring(target-cam,14,2,color,24,0,220);LabelTrajectory(target-cam,p.selectedItem==1?"闪光弹":"火焰弹",color);
    }
    void DrawHitDirection(){
        if(localSlot<0||localSlot>=run.players.Length)return;PvpPlayer me=run.players[localSlot];if(!me.alive||me.hitDirTime<=0)return;
        V s=me.pos-cam;V d=me.hitFrom.sqrMagnitude>.0001f?me.hitFrom.normalized:V.up;float k=Clamp01(me.hitDirTime/PvpRun.HitDirectionSeconds);k=k*k*(3-2*k);
        float ang=Atan2(d.y,d.x),span=1.15f;int alpha=(int)(240*k);
        Ring(s,51,11,Flame,20,ang-span*.5f,(int)(70*k),span/(PI*2));
        Ring(s,51,4,0xff4550,20,ang-span*.5f,alpha,span/(PI*2));
        V perp=V.Perpendicular(d);Triangle(s+d*76,s+d*58+perp*11,s+d*58-perp*11);
        Ring(s,40,2,0xff4550,28,0,(int)(90*k));
    }
    void LabelTrajectory(V p,string label,int color){/* UI labels are rendered by the HUD layer. */}
    void DrawLowHealthAndDamage(){
        if(localSlot<0||localSlot>=run.players.Length)return;PvpPlayer me=run.players[localSlot];
        if(me.hitFlash>0)Box(0,0,1280,720,0xff3140,(int)(me.hitFlash*PvpRun.HitFlashAlphaPerSecond));
        if(!Modal&&!mapInspect&&me.selectedItem==0){Ring(mouseLogical,11,1.5f,White,24,0,220);Disc(mouseLogical,2,Cyan,8);for(int i=0;i<4;i++){V d=Dir(i*PI/2);Line(mouseLogical+d*8,mouseLogical+d*15,2,White);}}
    }
}
