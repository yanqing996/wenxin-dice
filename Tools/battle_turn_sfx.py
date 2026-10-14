"""Original procedural prototype battle SFX, no external recordings."""
from pathlib import Path
import math, random, struct, wave

dest=Path('Assets/Resources/Audio/BattleTurn');dest.mkdir(parents=True,exist_ok=True)
rate=44100
def save(name, seconds, sample):
    rng=random.Random(817)
    values=[sample(i/rate,rng) for i in range(int(rate*seconds))]
    peak=max(abs(x) for x in values) or 1
    data=b''.join(struct.pack('<h',int(max(-1,min(1,x/peak*.65))*32767)) for x in values)
    with wave.open(str(dest/(name+'.wav')),'wb') as w:
        w.setparams((1,2,rate,0,'NONE','not compressed'));w.writeframes(data)

save('swing',.32,lambda t,r: r.uniform(-1,1)*math.sin(math.pi*min(1,t/.32))**2*(.5+.5*math.sin(2*math.pi*(1600*t-1700*t*t))))
save('impact',.27,lambda t,r: (r.uniform(-1,1)*.75+math.sin(2*math.pi*(160*t-100*t*t))*.5)*math.exp(-t*24)*min(1,t*1200))
save('clash',.55,lambda t,r: (sum(math.sin(2*math.pi*f*t)*math.exp(-t*(9+i*3)) for i,f in enumerate((920,1433,2281,3407)))*.22+r.uniform(-1,1)*math.exp(-t*90)*.35)*min(1,t*1600))
def voice(t,r,beast=False):
    f=105 if beast else 160
    phase=2*math.pi*(f*t-65*t*t)
    voiced=sum(math.sin(n*phase)*(math.exp(-((n*f-650)/220)**2)+.4*math.exp(-((n*f-1200)/300)**2))/n for n in range(1,24))
    env=math.sin(math.pi*min(1,t/.40))**.7
    return (voiced+r.uniform(-1,1)*(.11 if beast else .035))*env*math.exp(-t*2)
save('hurt_human',.40,voice)
save('hurt_beast',.40,lambda t,r:voice(t,r,True))
save('hurt_metal',.43,lambda t,r:(math.sin(2*math.pi*240*t)*.6+math.sin(2*math.pi*523*t)*.4+r.uniform(-1,1)*.3)*math.exp(-t*15)*min(1,t*800))
print('Created 6 original battle SFX WAV files')
