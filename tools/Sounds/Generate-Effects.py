# Makes Circuit's four effect sounds (button, keytap, accepted, denied) and their .sound files from plain maths, with
# no recordings or samples. Buildkit's own work (commit 1f41628). Run from the repository root:
#   python tools/Sounds/Generate-Effects.py
from math import sin,pi,tau,exp,log10,sqrt
import random,struct,wave,json,pathlib
out=pathlib.Path('circuit/Assets/circuit/sounds')
out.mkdir(exist_ok=True)
sr=44100
def fader(t,d,attack=.003,release=.025):
    if t<0 or t>=d: return 0.
    return sin(pi*.5*min(1.,t/attack,(d-t)/release))**2
def voice(t,f,d):
    a=fader(t,d,.004,.039)
    p=tau*f*t
    return a*exp(-4.5*t)*(sin(p)+.115*sin(2*p+.22)+.032*sin(3*p))
def click(t):
    rng=random.Random(152)
    n=round(t*sr)
    x=[]
    low=mid=0.
    for i in range(n):
        z=i/sr
        mid+=.42*(rng.uniform(-1,1)-mid)
        low+=.082*(mid-low)
        x.append(mid-low)
    return x
def clack(t,noise,s):
    if t<0: return 0
    p=tau*t*s
    return fader(t,.08,.00065,.022)*(exp(-t*76)*(sin(322*p)+.34*sin(594*p))+
        exp(-t*156)*(.67*sin(1391*p)+.34*sin(2152*p)+noise*1.6))
def write(name,d,fn,peak,volume):
    noise=click(d)
    data=[fn(i/sr,n) for i,n in enumerate(noise)]
    scale=peak/max(map(abs,data))
    pcm=[round(32767*v*scale) for v in data]
    assert pcm[0]==0 and pcm[-1]==0 and max(map(abs,pcm))<32767
    print(name,len(pcm),'peak',round(20*log10(peak),2),'dB RMS',round(10*log10(sum(v*v for v in pcm)/len(pcm)/32767**2),2))
    with wave.open(str(out/(name+'.wav')),'wb') as w:
        w.setparams((1,2,sr,0,'NONE','NONE'))
        w.writeframes(struct.pack('<%dh'%len(pcm),*pcm))
    cfg=dict(UI=name!='button',Volume=str(volume),Pitch='1',Sounds=['circuit/sounds/'+name+'.vsnd'],ReverbEnabled=False,Doppler=False,DistanceAttenuation=name=='button',Distance=320,MinDistance=64,__version=1)
    if name!='button': cfg['DefaultMixer']=dict(Name='ui',Id='662dc30e-b6a8-4c23-a2e0-56d53334c07c')
    (out/(name+'.sound')).write_text(json.dumps(cfg,indent=2)+'\n',encoding='utf8',newline='\n')
    return pcm
button=write('button',.106,lambda t,n:.63*clack(t,n,1.26)+clack(t-.014,n,.74),.78,.48)
tap=write('keytap',.083,lambda t,n:.51*clack(t,n,1.52)+.46*voice(t-.002,932,.061),.54,.32)
ok=write('accepted',.212,lambda t,n:voice(t,660,.109)+.87*voice(t-.081,880,.129),.44,.35)
no=write('denied',.208,lambda t,n:voice(t,370,.097)+voice(t-.093,277.18,.114),.52,.35)
