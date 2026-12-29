"""Light Lab 11. Fit direct-light transmission from the measured top view."""
import os
os.environ['OPENBLAS_NUM_THREADS'] = '1'
os.environ['OMP_NUM_THREADS'] = '1'
from pathlib import Path
import numpy as np

ROOT = Path(__file__).resolve().parents[1]
OUT = ROOT / 'Results/11'
rng = np.random.default_rng(1101)


def pack(par, mean, scale):
    first = par[0]/scale[:,None]
    arrays = [first, par[1]-mean@first, *par[2:]]
    return np.concatenate([a for w,b in zip(arrays[::2],arrays[1::2])
                           for a in (w.T.ravel(),np.pad(b,(0,(-len(b))%4)))]).astype('<f4')


def train():
    data = np.fromfile(ROOT/'Library/LightLab11/train.bin', '<f4').reshape(18,8,2,4096,19)
    assert np.isfinite(data).all()

    def pairs(g):
        rows = g.transpose(0,1,3,2,4).reshape(-1,2,19)
        return rows[rows[:,:,16].min(axis=1)>.0001].reshape(-1,19)
    a,b = pairs(data[:16]),pairs(data[16:])
    print('Train and held-out lit samples',len(a),len(b),flush=True)
    mean = a[:,:16].mean(0,dtype=np.float64).astype('f')
    scale = a[:,:16].std(0,dtype=np.float64).astype('f').clip(.025)
    x,vx = [(g[:,:16]-mean)/scale for g in (a,b)]
    y = (a[:,17:18]/a[:,16:17]).clip(0,1)
    weights = (a[:,16:17]/.025).clip(.16,3)
    dims = [16,16,12,1]
    par = []
    for m,n in zip(dims,dims[1:]):
        par += [rng.normal(0,(1.6/m)**.5,(m,n)).astype('f'),np.zeros(n,'f')]
    grad,mom,rms = ([np.zeros_like(p) for p in par] for _ in range(3))

    def predict(h):
        layers = [h]
        for j in (0,2):
            h = np.maximum(0,h@par[j]+par[j+1])
            layers.append(h)
        return h@par[4]+par[5],layers

    def error(v):
        return 100*np.linalg.norm(v.clip(0,1)*b[:,16]-b[:,17])/np.linalg.norm(b[:,17])

    raw = error(b[:,0])
    rows = ['step,validation_direct_nrmse_pct,raw_nrmse_pct']
    batch,steps,best = 768,20000,float('inf')
    for t in range(1,steps+1):
        ids = (2*rng.integers(len(x)//2,size=(batch//2,1))+[0,1]).ravel()
        out,layers = predict(x[ids])
        # Penalize changes in error between paired light poses. No runtime history.
        residual = out-y[ids]
        pair = residual.reshape(-1,2)
        diff = (pair[:,1]-pair[:,0])*4
        pair[:,1] += diff
        pair[:,0] -= diff
        delta = residual*weights[ids]/batch
        for j in (4,2,0):
            grad[j][:] = layers[j//2].T@delta
            grad[j+1][:] = delta.sum(axis=0)
            if j:
                delta = (delta@par[j].T)*(layers[j//2]>0)
        rate = .003*(.06+.94*(1-t/steps))*(1-.999**t)**.5/(1-.9**t)
        for p,g,m,s in zip(par,grad,mom,rms):
            m *= .9
            m += .1*g
            s *= .999
            s += .001*g*g
            p -= rate*m/(np.sqrt(s)+1e-8)
        if t%500==0:
            err = error(predict(vx)[0].ravel())
            rows.append(f'{t},{err:.6f},{raw:.6f}')
            if t%2000==0:
                print(rows[-1],flush=True)
            if err<best:
                best = err
                checkpoint = pack(par,mean,scale)
    assert checkpoint.size==492 and np.isfinite(checkpoint).all() and best<raw
    print('Held-out direct NRMSE: raw',raw,'MLP',best)
    checkpoint.tofile(ROOT/'Assets/Editor/CityModel.bytes')
    OUT.mkdir(parents=True,exist_ok=True)
    (OUT/'training.csv').write_text('\n'.join(rows)+'\n')


if __name__ == '__main__':
    train()
