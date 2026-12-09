import numpy as np, subprocess, os, sys
from scipy.io import wavfile
from scipy.signal import butter, sosfilt
SR=44100
SRC=sys.argv[1]; OUT=sys.argv[2]; os.makedirs(OUT, exist_ok=True)
rng=np.random.default_rng(3)

def load(name):
    raw=subprocess.run(['ffmpeg','-v','error','-i',os.path.join(SRC,name+'.ogg'),'-ac','1','-ar',str(SR),'-f','f32le','-'],capture_output=True,check=True).stdout
    x=np.frombuffer(raw,np.float32).astype(np.float64)
    # trim leading silence
    thr=np.max(np.abs(x))*0.02
    i=np.argmax(np.abs(x)>thr); x=x[max(0,i-int(SR*0.002)):]
    return x
def lp(x,f): return sosfilt(butter(2,f,'low',fs=SR,output='sos'),x)
def mix(*parts):
    n=max(len(p)+int(SR*o) for p,o,_ in parts); y=np.zeros(n)
    for p,o,g in parts:
        s=int(SR*o); y[s:s+len(p)]+=p*g
    return y
def save(name,x,peak=-1.0):
    # trim trailing silence, fade
    thr=np.max(np.abs(x))*0.003
    idx=np.where(np.abs(x)>thr)[0]; x=x[:idx[-1]+int(SR*0.02)] if len(idx) else x
    x=x/ (np.max(np.abs(x))+1e-9) * 10**(peak/20)
    f=min(len(x)//4,int(SR*0.03)); x[-f:]*=np.linspace(1,0,f)
    wavfile.write(os.path.join(OUT,name+'.wav'),SR,(x*32767).astype(np.int16)); print(name, f'{len(x)/SR:.2f}s')
def norm(x): return x/(np.max(np.abs(x))+1e-9)
def synth_low(i):
    d=0.5; t=np.arange(int(SR*d))/SR
    f=60+35*np.exp(-t/0.04)+i*5; ph=2*np.pi*np.cumsum(f)/SR
    return np.sin(ph)*np.exp(-t/0.14)

# Logs: heavy wood
for i in range(5): save(f'wood_log_hit_{i+1}', load(f'impactWood_heavy_00{i}'))
# Crates: light wood + two medium
for i in range(5): save(f'wood_knock_{i+1}', load(f'impactWood_light_00{i}'), -3)
for i in range(2): save(f'wood_knock_{i+6}', load(f'impactWood_medium_00{i}'), -3)
# Truck body: sheet-metal plates + heavy metal
for i in range(3): save(f'metal_hit_{i+1}', load(f'impactPlate_heavy_00{i}'))
for i in range(3): save(f'metal_hit_{i+4}', load(f'impactMetal_heavy_00{i}'))
# Landings: synthesized low end + soft heavy thud + light sheet-metal rattle
for i in range(4):
    soft=norm(load(f'impactSoft_heavy_00{i}')); plate=norm(load(f'impactPlate_medium_00{i}'))
    y=mix((synth_low(i),0,0.9),(soft,0,0.8),(lp(plate,4000),0.018,0.3))
    save(f'land_thump_{i+1}', np.tanh(y*1.4))
# Cargo lost: several wood hits staggered + thud
parts=[(norm(load('impactPlank_medium_000')),0,0.9),(norm(load('impactWood_heavy_003')),0.05,0.8),
       (norm(load('impactWood_medium_002')),0.12,0.7),(norm(load('impactPlank_medium_002')),0.2,0.6),
       (norm(load('impactWood_light_003')),0.28,0.5),(norm(load('impactSoft_heavy_004')),0.0,0.6)]
save('crate_smash', np.tanh(mix(*parts)*1.2))
