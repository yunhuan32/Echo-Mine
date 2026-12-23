"""Rebuild game effects and 48 kHz audition masters. Requires numpy, scipy and soundfile."""
from pathlib import Path
import numpy as np
import soundfile as sf
from scipy.signal import butter, sosfilt, fftconvolve, resample_poly

ROOT = Path(__file__).resolve().parents[1]
REF = ROOT / "SourceAssets" / "音效"
OUT = REF / "游戏音效"
GAME = ROOT / "Assets/Resources/PvpSfx"
SR = 48000
rng = np.random.default_rng(27831)
tau = 2 * np.pi


def clock(seconds):
    return np.arange(round(seconds*SR))/SR


def norm(x, peak=1):
    return x * (peak / max(1e-9, abs(x).max()))


def band(x, lo, hi):
    return sosfilt(butter(2, [lo, hi], fs=SR, btype="bandpass", output="sos"), x, axis=0)


def noise(t, lo, hi):
    x = band(rng.standard_normal(len(t)), lo, hi)
    return x / x.std()


def fade(x, length):
    n = round(length * SR)
    x[-n:].T[:] *= np.cos(np.linspace(0, np.pi/2, n))**2
    return x


def hit(t, delay, decay, attack=.00035):
    u = np.maximum(0, t-delay)
    return (1-np.exp(-u/attack)) * np.exp(-u/decay)


def shot():
    t = clock(.16)
    snap = noise(t, 1900, 11700)*hit(t, 0, .007, .00012)
    crack = noise(t, 470, 4600)*hit(t, .0005, .018)
    body = noise(t, 100, 550)*hit(t, .001, .027, .001)
    punch = np.sin(tau*(94*t + 1.72*(1-np.exp(-t/.007))))*hit(t, .0004, .026)
    # Two subdued, exceptionally short reflections and a dry mechanical return.
    x = .62*snap + .68*crack + .48*body + .96*punch
    x += .17*np.roll(x, 515) + .095*np.roll(x, 1090)
    x += .145*noise(t, 1650, 7300)*hit(t, .047, .006)
    x += .16*noise(t, 190, 2100)*hit(t, .012, .034)
    return fade(norm(band(np.tanh(1.36*x), 57, 14200), .80), .029)


def shotgun():
    t = clock(.34)
    low = noise(t,70,360)*hit(t,0,.043,.001)
    blast = noise(t,420,5100)*hit(t,0,.026,.00018)
    fizz = noise(t,2100,10000)*hit(t,.002,.019,.0004)
    body = np.sin(tau*(83*t+1.15*(1-np.exp(-t/.009))))*hit(t,.001,.061,.001)
    x = .82*blast+.48*low+.31*fizz+.92*body
    x += .23*np.roll(x,round(.009*SR))+.11*np.roll(x,round(.021*SR))
    x += .22*noise(t,900,4200)*hit(t,.072,.015,.002)
    return fade(norm(band(np.tanh(x*1.22),55,13200),.83),.047)


def sniper():
    t = clock(.46)
    crack = noise(t,1250,11800)*hit(t,0,.011,.00010)
    snap = noise(t,480,6300)*hit(t,.0003,.024,.0004)
    boom = noise(t,60,420)*hit(t,.001,.074,.0013)
    sub = np.sin(tau*(58*t+1.6*(1-np.exp(-t/.012))))*hit(t,.001,.082,.001)
    x=.88*crack+.73*snap+.38*boom+.83*sub
    x += .20*np.roll(x,round(.018*SR))+.115*np.roll(x,round(.037*SR))
    x += .19*noise(t,180,2200)*hit(t,.10,.052,.004)
    return fade(norm(band(np.tanh(x*1.1),48,14500),.79),.061)


def kill():
    # C-E-G, with a bright glass attack and a soft lower octave under the final note.
    t = clock(.77)
    dry = .10*noise(t, 680, 4900)*hit(t,0,.008)
    for f, start, decay, amp in [(523.25,0,.051,.83),(659.26,.055,.058,.79),
                                 (783.99,.110,.123,.84),(392,.11,.09,.28)]:
        u = np.maximum(t-start,0)
        dry += amp*hit(t,start,decay,.002)*(np.sin(tau*f*u)+.14*np.sin(tau*2*f*u)*np.exp(-u/.03))
    channels = []
    for offset in [0,.004]:
        u = clock(.49)
        ir = noise(u, 250, 4400)*hit(u,.018+offset,.075,.011)
        wet = fftconvolve(dry, ir)[:len(dry)]
        channels.append(dry + wet*.16*np.linalg.norm(dry)/np.linalg.norm(wet))
    return norm(fade(np.column_stack(channels),.09),.56)


def foot(i):
    # Soft heel compression, a wider forefoot impact and a short sole scuff.
    t = clock(.205)
    dt = (.039,.032,.043,.036)[i]
    bass = noise(t,68,188)*hit(t,.002,.032,.0045)
    heel = noise(t,180,580)*hit(t,.001,.018,.0018)
    toe = noise(t,105,460)*hit(t,dt,.027,.003)
    texture = noise(t,480,1980)*(.6*hit(t,.002,.021,.002)+hit(t,dt-.004,.025,.006))
    scuff = noise(t,1500,4500)*hit(t,dt+.009,.028,.011)
    x = .68*bass+.54*heel+(.38+i*.035)*toe+.22*texture+.072*scuff
    x = np.tanh(band(x,66,4900)*1.52)
    return fade(norm(x, (.65,.61,.63,.59)[i]),.039)


def throw():
    t = clock(.265)
    freq = 395+920*np.exp(-((t-.084)/.062)**2)-170*t
    phase = tau*np.cumsum(freq)/SR
    air = noise(t,30,165)*np.cos(phase)+noise(t,40,235)*np.sin(phase)
    shape = np.exp(-((t-.091)/np.where(t<.091,.039,.070))**2)
    x = (.48*air+.18*noise(t,900,4500)+.16*np.sin(phase))*shape
    return norm(fade(np.tanh(x)*np.minimum(1,t/.01),.035),.62)


def flash():
    t = clock(.96)
    burst = (.43*noise(t,350,6500)+.29*noise(t,140,440))*hit(t,0,.016)
    bell = sum(a*np.sin(tau*f*t)*hit(t,.004,d,.001)
               for f,a,d in [(1674,.50,.153),(1680,.12,.21),(2686,.23,.085),
                             (3950,.10,.046),(2135,.104,.25)])
    return norm(fade(np.tanh(burst+bell),.13),.63)


def blink():
    t = clock(.41)
    inward = np.exp(-((t-.066)/.031)**2)
    zip_up = np.sin(tau*(160*t+4900*t*t))*inward
    tail = np.maximum(0,t-.070)
    drop = np.sin(tau*(104*tail+7.5*(1-np.exp(-tail/.016))))
    x = .3*zip_up+.23*noise(t,250,3100)*inward+.68*drop*hit(t,.07,.051)
    x += .36*noise(t,1250,7500)*hit(t,.069,.015)
    x += sum(.17*np.sin(tau*f*tail)*hit(t,.079,.081,.007) for f in (880,1320))
    return norm(fade(x+.15*np.roll(x,1920),.06),.62)


def buy():
    t = clock(.30)
    x = .20*noise(t,1100,5700)*hit(t,0,.005)
    for start, f in [(0,987.77),(.064,1318.51)]:
        x += hit(t,start,.045,.001)*(.50*np.sin(tau*f*t)+.13*np.sin(tau*2.38*f*t))
    return norm(fade(x,.042),.47)


def reload_click(t, start, decay, lo, hi, tone, amp, attack=.001):
    """A compact mechanical action: filtered handling noise plus a tonal latch."""
    env=hit(t,start,decay,attack)
    u=np.maximum(t-start,0)
    return amp*(.64*noise(t,lo,hi)*env+.48*np.sin(tau*tone*u)*env)


def reload_rifle():
    # Magazine release, fresh magazine seating, then a short bolt slap.
    t=clock(1.0)
    x=reload_click(t,.035,.055,650,7800,1780,.30,.00035)
    x+=reload_click(t,.37,.105,220,4200,630,.47,.003)
    x+=reload_click(t,.72,.072,900,9500,2460,.39,.0003)
    x+=.08*noise(t,100,520)*hit(t,.37,.075,.004)
    return norm(fade(np.tanh(x*1.25),.11),.58)


def reload_shotgun():
    # Six individually audible shells, followed by the receiver locking shut.
    t=clock(2.2)
    x=.08*noise(t,95,380)*hit(t,.12,1.65,.02)
    for i in range(6):
        start=.12+i*.30
        strength=1.0 if i%2==0 else .84
        x+=reload_click(t,start,.105,420,6500,820+i*38,.30*strength,.0012)
        x+=reload_click(t,start+.075,.052,1100,10500,2180+i*25,.17*strength,.00025)
    x+=reload_click(t,1.965,.16,180,8200,1260,.48,.001)
    return norm(fade(np.tanh(x*1.3),.13),.59)


def reload_sniper():
    # Magazine latch and insertion, bolt pull, then a weighty chamber lock.
    t=clock(2.5)
    x=reload_click(t,.07,.07,600,8500,1940,.33,.0003)
    x+=reload_click(t,.56,.15,170,4700,460,.43,.003)
    x+=.15*noise(t,80,300)*hit(t,.56,.12,.006)
    x+=reload_click(t,1.30,.23,380,7300,940,.38,.002)
    x+=reload_click(t,2.04,.20,140,9200,1520,.53,.0005)
    x+=.18*np.sin(tau*92*t)*hit(t,2.04,.10,.003)
    return norm(fade(np.tanh(x*1.18),.16),.61)


def mine():
    # A short, bright capture-confirmation ping in C#–F#–C#, distinct from
    # the C–E–G kill chime and the longer reference music loop.
    t = clock(.76)
    dry = .16*noise(t, 150, 2200)*hit(t, 0, .025, .001)
    for f, start, decay, amp in [(554.37,0,.12,.74),(739.99,.14,.14,.68),(1108.73,.30,.24,.72)]:
        u=np.maximum(t-start,0)
        env=hit(t,start,decay,.0015)
        dry += amp*env*(np.sin(tau*f*u)+.18*np.sin(tau*2*f*u)*np.exp(-u/.035))
    dry += .18*np.sin(tau*138*t)*hit(t,.31,.19,.004)
    echo=np.zeros_like(dry);echo[round(.043*SR):]=dry[:-round(.043*SR)]*.12
    return norm(fade(np.tanh(dry+echo),.10),.56)


def write(name, title, x):
    sf.write(OUT / (title+".wav"), x, SR, "PCM_24")
    if name:
        sf.write(GAME / (name+".wav"), x, SR, "PCM_16")
    print(title, round(len(x)/SR,3), "s, peak dBFS", round(20*np.log10(abs(x).max()),1))


def main():
    OUT.mkdir(exist_ok=True)
    GAME.mkdir(parents=True,exist_ok=True)
    gun, cue, capture = shot(), kill(), mine()
    sg, sniper_clip = shotgun(), sniper()
    reloads=[reload_rifle(),reload_shotgun(),reload_sniper()]
    steps = [foot(i) for i in range(4)]
    write("Rifle", "射击_短促步枪", gun)
    write("Kill", "击杀_琉璃三音", cue)
    write("Shotgun", "喷子_近距重击", sg)
    write("Sniper", "狙击枪_远距破空", sniper_clip)
    write("Capture", "占领矿区_夺取提示", capture)
    for name,title,clip in zip(("ReloadRifle","ReloadShotgun","ReloadSniper"),
                               ("换弹_步枪","换弹_霰弹枪","换弹_狙击枪"),reloads):
        write(name,title,clip)
    for i, s in enumerate(steps):
        write("Foot"+str(i), "脚步_"+str(i+1), s)

    whoosh, ding, warp, coin = throw(), flash(), blink(), buy()
    write("Throw","投掷_咻",whoosh)
    write("Flash","闪光弹_叮",ding)
    write("Blink","闪现_折跃",warp)
    write("Buy","购买_双音",coin)
    preview = np.zeros((SR*10,2))
    def mix(at, x, gain):
        j = round(at*SR)
        preview[j:j+len(x)] += gain*(x[:,None] if x.ndim==1 else x)
    for i, at in enumerate([.1,.433,.766,1.1,1.433,1.767,1.90,2.233]):
        mix(at,steps[i%4],.46 if i in (5,6) else .34)
    mix(2.80,whoosh,.54)
    mix(3.62,ding,.54)
    mix(4.85,cue,.67)
    mix(5.88,warp,.63)
    mix(6.61,coin,.55)
    for i in range(3):
        mix(7.22+i*17/60,gun,.7)
    mix(8.19,capture,.62)
    write(None,"试听_奔跑投掷闪光击杀闪现购买射击占矿",preview)
    gun_preview=np.zeros((SR*3,2))
    for at,clip in [(0.3,sg),(1.42,sniper_clip),(2.02,sg)]:
        j=round(at*SR);gun_preview[j:j+len(clip)]+=.65*clip[:,None]
    write(None,"试听_喷子与狙击枪",gun_preview)
    reload_preview=np.zeros((SR*7,2))
    def mix_reload(at,clip,gain):
        j=round(at*SR);reload_preview[j:j+len(clip)]+=.60*clip[:,None]*gain
    mix_reload(.25,reloads[0],.9);mix_reload(1.55,reloads[1],.9);mix_reload(4.0,reloads[2],.9)
    write(None,"试听_步枪霰弹狙击换弹",reload_preview)


if __name__=="__main__":
    main()
