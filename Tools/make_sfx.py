import numpy as np, os, sys
from scipy.io import wavfile
from scipy.signal import butter, sosfilt

SR = 44100
OUT = sys.argv[1]
os.makedirs(OUT, exist_ok=True)
rng = np.random.default_rng(7)

def t(d): return np.arange(int(SR*d))/SR
def lp(x, f, o=2): return sosfilt(butter(o, f, 'low', fs=SR, output='sos'), x)
def hp(x, f, o=2): return sosfilt(butter(o, f, 'high', fs=SR, output='sos'), x)
def bp(x, lo, hi, o=2): return sosfilt(butter(o, [lo, hi], 'band', fs=SR, output='sos'), x)
def noise(d): return rng.uniform(-1, 1, int(SR*d))
def env_exp(d, tau, attack=0.002):
    tt = t(d); e = np.exp(-tt/tau)
    a = int(SR*attack)
    if a > 0: e[:a] *= np.linspace(0, 1, a)
    return e
def norm(x, peak_db=-1.0):
    p = np.max(np.abs(x)) + 1e-9
    return x / p * (10**(peak_db/20))
def fade(x, fin=0.002, fout=0.02):
    x = x.copy(); a = int(SR*fin); b = int(SR*fout)
    if a: x[:a] *= np.linspace(0, 1, a)
    if b: x[-b:] *= np.linspace(1, 0, b)
    return x
def loopify(x, xf=0.25):
    n = int(SR*xf)
    body = x[:-n].copy(); tail = x[-n:]
    w = np.linspace(0, 1, n)
    body[:n] = body[:n]*w + tail*(1-w)   # tail fades into the start: seamless wrap
    return body
def save(name, x, peak=-1.0, do_fade=True):
    x = norm(x, peak)
    if do_fade: x = fade(x)
    wavfile.write(os.path.join(OUT, name + '.wav'), SR, (x*32767).astype(np.int16))
    print('wrote', name, f'{len(x)/SR:.2f}s')

# ---------- Engine loop: V8-ish rumble, firing pulses + harmonics ----------
def engine():
    d = 2.25; tt = t(d); f0 = 38.0
    x = np.zeros_like(tt)
    for k, a in [(1, 1.0), (2, 0.8), (3, 0.45), (4, 0.5), (6, 0.25), (8, 0.18), (12, 0.08)]:
        x += a*np.sin(2*np.pi*f0*k*tt + rng.uniform(0, 6.28))
    # firing pulses (4 per crank rev) shape the bark
    fire = (0.5 + 0.5*np.sin(2*np.pi*f0*2*tt))**6
    n = lp(noise(d), 900)*fire*1.4
    x = x*(0.65 + 0.35*fire) + n
    x *= 1 + 0.06*np.sin(2*np.pi*3*tt) + 0.04*np.sin(2*np.pi*7*tt)  # slight lope
    x = lp(x, 1800, 4)
    x = np.tanh(x*1.6)
    return loopify(x)
save('engine_loop', engine(), -3, do_fade=False)

# ---------- Tires on gravel/dirt loop ----------
def tires():
    d = 2.25
    rumble = lp(noise(d), 260, 4)*2.0
    crackle = np.zeros(int(SR*d))
    idx = rng.integers(0, len(crackle), 900)
    crackle[idx] = rng.uniform(-1, 1, len(idx))
    crackle = bp(crackle, 1200, 4500)*6
    hiss = bp(noise(d), 500, 2500)*0.25
    return loopify(rumble + crackle + hiss)
save('tires_loop', tires(), -4, do_fade=False)

# ---------- Wind loop ----------
def wind():
    d = 3.3; tt = t(d)
    x = bp(noise(d), 250, 1400, 2)
    mod = 0.65 + 0.35*np.sin(2*np.pi*0.6*tt + 1) * np.sin(2*np.pi*0.25*tt)
    x2 = bp(noise(d), 1500, 4000)*0.25
    return loopify(x*mod + x2*mod)
save('wind_loop', wind(), -4, do_fade=False)

# ---------- Landing thumps ----------
def thump(i):
    d = 0.7; tt = t(d)
    f = 70 + 40*np.exp(-tt/0.05) + i*6
    ph = 2*np.pi*np.cumsum(f)/SR
    body = np.sin(ph)*env_exp(d, 0.18)
    dirt = lp(noise(d), 500)*env_exp(d, 0.06)*0.8
    rattle = sum(np.sin(2*np.pi*fr*tt)*env_exp(d, 0.05)*0.12 for fr in rng.uniform(300, 1100, 4))
    springs = np.sin(2*np.pi*(180+20*i)*tt)*env_exp(d, 0.12)*0.12*np.sin(2*np.pi*9*tt)
    return np.tanh((body + dirt + rattle + springs)*1.5)
for i in range(3): save(f'land_thump_{i+1}', thump(i))

# ---------- Metal hits (truck body) ----------
def metal(i):
    d = 0.6; tt = t(d)
    base = [380, 520, 300][i]
    x = np.zeros_like(tt)
    for r, a, tau in [(1, 1, 0.18), (2.76, 0.6, 0.12), (5.4, 0.4, 0.07), (8.9, 0.25, 0.04)]:
        x += a*np.sin(2*np.pi*base*r*tt)*env_exp(d, tau)
    click = hp(noise(d), 2000)*env_exp(d, 0.008)*0.8
    thud = np.sin(2*np.pi*90*tt)*env_exp(d, 0.06)*0.8
    return x + click + thud
for i in range(3): save(f'metal_hit_{i+1}', metal(i))

# ---------- Light wood knocks (crates) ----------
def knock(i):
    d = 0.3; tt = t(d)
    base = [430, 520, 610, 380][i]
    x = np.zeros_like(tt)
    for r, a, tau in [(1, 1, 0.045), (2.3, 0.5, 0.03), (3.9, 0.3, 0.02)]:
        x += a*np.sin(2*np.pi*base*r*tt)*env_exp(d, tau)
    x += bp(noise(d), 900, 3500)*env_exp(d, 0.012)*0.9
    return x
for i in range(4): save(f'wood_knock_{i+1}', knock(i))

# ---------- Heavy log hits ----------
def log_hit(i):
    d = 0.8; tt = t(d)
    base = [140, 175, 120][i]
    x = np.zeros_like(tt)
    for r, a, tau in [(1, 1, 0.16), (1.9, 0.6, 0.11), (3.1, 0.4, 0.07), (4.7, 0.25, 0.05)]:
        x += a*np.sin(2*np.pi*base*r*tt + rng.uniform(0, 3))*env_exp(d, tau)
    x += bp(noise(d), 400, 2200)*env_exp(d, 0.025)*1.2
    x += lp(noise(d), 200)*env_exp(d, 0.08)*1.0
    return np.tanh(x*1.3)
for i in range(3): save(f'wood_log_hit_{i+1}', log_hit(i))

# ---------- Crate smash (cargo lost) ----------
def smash():
    d = 1.0; tt = t(d); x = np.zeros_like(tt)
    for k in range(7):
        off = int(SR*rng.uniform(0, 0.25))
        s = knock(k % 4)*rng.uniform(0.4, 1.0)
        x[off:off+len(s)] += s[:len(x)-off]
    x += lp(noise(d), 300)*env_exp(d, 0.12)*1.2
    x += bp(noise(d), 1500, 6000)*env_exp(d, 0.2)*0.3
    return np.tanh(x)
save('crate_smash', smash())

# ---------- UI chimes ----------
def bell(f, d, tau=0.5, amp=1.0):
    tt = t(d)
    return amp*sum(a*np.sin(2*np.pi*f*r*tt)*env_exp(d, tau*dk, 0.004)
                   for r, a, dk in [(1, 1, 1), (2, 0.35, 0.6), (3, 0.15, 0.4), (4.2, 0.08, 0.25)])
def seq(notes, gap, d=1.2, tau=0.45):
    total = gap*len(notes) + d; x = np.zeros(int(SR*total))
    for i, f in enumerate(notes):
        s = bell(f, d, tau); o = int(SR*gap*i); x[o:o+len(s)] += s
    return x
save('chime_checkpoint', seq([659.3, 987.8], 0.11), -4)
save('chime_clean', seq([523.3, 659.3, 784.0], 0.06, 0.8, 0.25), -6)
save('chime_flip', seq([784.0, 1046.5], 0.07, 0.7, 0.2), -6)
fin = seq([523.3, 659.3, 784.0, 1046.5], 0.12, 1.6, 0.6)
chord = sum(bell(f, 1.8, 0.7) for f in [523.3, 659.3, 784.0, 1046.5])
o = int(SR*0.5); y = np.zeros(max(len(fin), o+len(chord))); y[:len(fin)] += fin; y[o:o+len(chord)] += chord*0.6
save('finish_jingle', y, -3)
