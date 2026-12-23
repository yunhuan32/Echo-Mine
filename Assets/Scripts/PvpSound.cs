using System;
using UnityEngine;
using static UnityEngine.Mathf;

// Read the authoritative state before client-side visual extrapolation. No sound packets required.
public sealed class PvpSoundEvents {
    public enum Cue { Rifle, Reload, CancelReload, Foot, Kill, Capture, Throw, Flash, Blink, Buy }
    public const float Stride=72.5f;
    public const float FootstepMaxDistance=780f;
    public static float FootstepAttenuation(float distance)=>1-SmoothStep(0,1,Clamp01(distance/FootstepMaxDistance));
    public static float FootstepCutoff(float distance)=>Lerp(19000,2200,SmoothStep(0,1,Clamp01(distance/FootstepMaxDistance)));
    struct LastPlayer {
        public Vector2 pos;
        public bool alive,walking;
        public int shots,kills,blinks,throwsMade,bursts,purchases,foot,nextStepTick,magazine,weaponId;
        public float distance,fireCd,reloadLeft;
    }
    readonly LastPlayer[] last=new LastPlayer[PvpRun.MaxPlayers];
    readonly int[] owners=new int[32];
    readonly Action<Cue,int,int> play;
    PvpRun current;
    int lastTick;

    public PvpSoundEvents(Action<Cue,int,int> play){this.play=play;}

    public void Read(PvpRun game,int localSlot){
        bool first=game!=current;
        if(!first&&game.ticks<=lastTick)return;
        current=game;
        int elapsed=game.ticks-lastTick;
        lastTick=game.ticks;
        for(int i=0;i<game.players.Length;i++){
            PvpPlayer p=game.players[i];
            ref LastPlayer prev=ref last[i];
            if(first)prev=new LastPlayer{foot=i%4};
            else{
                // Holding fire can refill and fire on the very same tick.
                if(p.shots>prev.shots)play(Cue.Rifle,i,p.lastGun);
                bool reloadInterrupted=prev.reloadLeft>0&&(!p.alive||p.weaponId!=prev.weaponId||p.reloadLeft<=0&&p.magazine==prev.magazine);
                if(reloadInterrupted)play(Cue.CancelReload,i,prev.weaponId);
                if(p.alive&&prev.reloadLeft<=0&&p.reloadLeft>0)play(Cue.Reload,i,p.weaponId);
                if(i==localSlot&&p.kills>prev.kills)play(Cue.Kill,i,0);
                if(p.throwsMade>prev.throwsMade)play(Cue.Throw,i,0);
                if(p.flashBursts>prev.bursts)play(Cue.Flash,i,0);
                if(p.blinksMade>prev.blinks)play(Cue.Blink,i,0);
                if(i==localSlot&&p.purchases>prev.purchases)play(Cue.Buy,i,0);
                float delta=(p.pos-prev.pos).magnitude;
                // Blinks, respawns and blocked movement do not count as steps.
                bool moving=prev.alive&&p.alive&&p.moving&&delta>.01f&&p.blinksMade==prev.blinks
                    &&delta<=PvpRun.DashSpeed*PvpRun.Step*elapsed+.1f;
                if(moving){
                    prev.distance=prev.walking?prev.distance+delta:0;
                    if((!prev.walking||prev.distance>=Stride)&&game.ticks>=prev.nextStepTick){
                        play(Cue.Foot,i,prev.foot);
                        prev.foot=(prev.foot+1)%4;
                        prev.distance%=Stride;
                        prev.nextStepTick=game.ticks+8;
                    }
                }else prev.distance=0;
                prev.walking=moving;
            }
            prev.fireCd=p.fireCd;prev.pos=p.pos;prev.alive=p.alive;prev.shots=p.shots;prev.blinks=p.blinksMade;prev.kills=p.kills;
            prev.magazine=p.magazine;prev.weaponId=p.weaponId;prev.reloadLeft=p.reloadLeft;
            prev.throwsMade=p.throwsMade;prev.bursts=p.flashBursts;prev.purchases=p.purchases;
        }
        for(int i=0;i<game.mines.Length;i++){
            int owner=game.mines[i].ownerTeam;
            if(!first&&owner!=owners[i]&&owner==game.players[localSlot].team)play(Cue.Capture,localSlot,0);
            owners[i]=owner;
        }
    }
}

public partial class PvpGame {
    PvpSoundEvents soundEvents;
    readonly AudioSource[] playerSound=new AudioSource[Slots];
    readonly AudioSource[] detonationSound=new AudioSource[Slots];
    readonly AudioSource[] reloadPlayerSound=new AudioSource[Slots];
    readonly AudioSource[] footSound=new AudioSource[Slots];
    readonly AudioLowPassFilter[] distanceFilters=new AudioLowPassFilter[Slots];
    AudioSource notifications;
    AudioClip throwSound,flashSound,blinkSound,buySound,reloadRifleSound,reloadShotgunSound,reloadSniperSound;
    AudioClip rifleSound,shotgunSound,sniperSound,killSound,captureSound;
    readonly AudioClip[] steps=new AudioClip[4];

    AudioSource NewSoundSource(GameObject owner=null){
        var src=(owner??gameObject).AddComponent<AudioSource>();
        src.playOnAwake=false;
        src.spatialBlend=0;
        return src;
    }

    void LoadSounds(){
        if(!GetComponent<AudioListener>())gameObject.AddComponent<AudioListener>();
        notifications=NewSoundSource();
        for(int i=0;i<Slots;i++){
            playerSound[i]=NewSoundSource();
            // Unity filters affect the whole GameObject. Keep footsteps off the listener and weapon buses.
            var footBus=new GameObject("Footsteps "+i);
            footBus.transform.SetParent(transform,false);
            footSound[i]=NewSoundSource(footBus);
            distanceFilters[i]=footBus.AddComponent<AudioLowPassFilter>();
            distanceFilters[i].lowpassResonanceQ=1f;
            detonationSound[i]=NewSoundSource();
            reloadPlayerSound[i]=NewSoundSource();
        }
        throwSound=Resources.Load<AudioClip>("PvpSfx/Throw");
        flashSound=Resources.Load<AudioClip>("PvpSfx/Flash");
        blinkSound=Resources.Load<AudioClip>("PvpSfx/Blink");
        buySound=Resources.Load<AudioClip>("PvpSfx/Buy");
        reloadRifleSound=Resources.Load<AudioClip>("PvpSfx/ReloadRifle");
        reloadShotgunSound=Resources.Load<AudioClip>("PvpSfx/ReloadShotgun");
        reloadSniperSound=Resources.Load<AudioClip>("PvpSfx/ReloadSniper");
        rifleSound=Resources.Load<AudioClip>("PvpSfx/Rifle");
        shotgunSound=Resources.Load<AudioClip>("PvpSfx/Shotgun");
        sniperSound=Resources.Load<AudioClip>("PvpSfx/Sniper");
        killSound=Resources.Load<AudioClip>("PvpSfx/Kill");
        captureSound=Resources.Load<AudioClip>("PvpSfx/Capture");
        for(int i=0;i<steps.Length;i++)steps[i]=Resources.Load<AudioClip>("PvpSfx/Foot"+i);
        soundEvents=new PvpSoundEvents(PlayCue);
    }

    void PlayFootstep(int slot,int variation){
        if(run==null||slot<0||slot>=run.players.Length||!steps[variation])return;
        var player=run.players[slot];
        Vector2 delta=player.pos-run.players[localSlot].pos;
        float distance=delta.magnitude;
        if(distance>=PvpSoundEvents.FootstepMaxDistance)return;
        float gain=player.dashLeft>0?.46f:.34f;
        bool remote=slot!=localSlot;
        distanceFilters[slot].enabled=remote;
        if(remote){
            gain*=.84f*PvpSoundEvents.FootstepAttenuation(distance);
            distanceFilters[slot].cutoffFrequency=PvpSoundEvents.FootstepCutoff(distance);
        }
        footSound[slot].panStereo=Clamp(delta.x/440f,-.85f,.85f);
        footSound[slot].PlayOneShot(steps[variation],gain);
    }

    void PlayCue(PvpSoundEvents.Cue cue,int slot,int variation){
        if(cue==PvpSoundEvents.Cue.CancelReload){
            if(slot>=0&&slot<reloadPlayerSound.Length)reloadPlayerSound[slot].Stop();
            return;
        }
        if(cue==PvpSoundEvents.Cue.Reload){
            if(slot<0||slot>=reloadPlayerSound.Length)return;
            AudioClip reloadClip=variation==1?reloadShotgunSound:variation==2?reloadSniperSound:reloadRifleSound;
            if(!reloadClip||run==null||slot>=run.players.Length)return;
            Vector2 reloadDelta=run.players[slot].pos-run.players[localSlot].pos;
            float reloadDistance=reloadDelta.magnitude,reloadRadius=780;
            if(reloadDistance>=reloadRadius)return;
            float reloadGain=slot==localSlot ? .68f : .48f*(1-SmoothStep(0,1,reloadDistance/reloadRadius));
            AudioSource reloadSource=reloadPlayerSound[slot];reloadSource.Stop();reloadSource.panStereo=Clamp(reloadDelta.x/440f,-.85f,.85f);reloadSource.PlayOneShot(reloadClip,reloadGain);
            return;
        }
        if(cue==PvpSoundEvents.Cue.Kill){
            if(killSound)notifications.PlayOneShot(killSound,.67f);
            return;
        }
        if(cue==PvpSoundEvents.Cue.Capture){
            if(captureSound)notifications.PlayOneShot(captureSound,.62f);
            return;
        }
        AudioClip clip;
        float gain,radius;
        switch(cue){
            case PvpSoundEvents.Cue.Buy:
                if(buySound)notifications.PlayOneShot(buySound,.55f);
                return;
            case PvpSoundEvents.Cue.Throw:clip=throwSound;gain=.54f;radius=620;break;
            case PvpSoundEvents.Cue.Flash:clip=flashSound;gain=.54f;radius=910;break;
            case PvpSoundEvents.Cue.Blink:clip=blinkSound;gain=.63f;radius=680;break;
            case PvpSoundEvents.Cue.Rifle:clip=variation==1?shotgunSound:variation==2?sniperSound:rifleSound;gain=variation==2?.90f:variation==1?.82f:.70f;radius=1050;break;
            case PvpSoundEvents.Cue.Foot:
                PlayFootstep(slot,variation);return;
            default:return;
        }
        if(!clip)return;
        bool burst=cue==PvpSoundEvents.Cue.Flash;
        PvpPlayer p=run.players[slot];
        Vector2 delta=(burst?p.flashOrigin:p.pos)-run.players[localSlot].pos;
        float distance=delta.magnitude;
        if(distance>=radius)return;
        if(burst)gain*=1f-SmoothStep(0,1,distance/radius);
        else if(slot!=localSlot)gain*=.74f*(1-SmoothStep(0,1,distance/radius));
        AudioSource src=burst?detonationSound[slot]:playerSound[slot];
        src.panStereo=Clamp(delta.x/440f,-.85f,.85f);
        src.PlayOneShot(clip,gain);
    }
}
