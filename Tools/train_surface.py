"""Light Lab 08. Learn continuous, cosine-weighted soft shadow transmission."""
import csv
from train_points import ROOT, np

DATA = ROOT / 'Library/LightLab08'
MODEL = ROOT / 'Assets/Editor/SurfaceModel.bytes'
STEPS, BATCH = 36000, 1024
rng = np.random.default_rng(808)


def pack(params, mean, std):
    # Input normalization is absorbed by the first affine layer. Each output
    # row is contiguous. Each set of biases is aligned to a float4.
    arrays = [params[0]/std[:, None], params[1]-(mean/std)@params[0], *params[2:]]
    return np.concatenate([a for w, b in zip(arrays[::2], arrays[1::2])
                           for a in (w.T.ravel(), np.pad(b, (0, (-len(b)) % 4)))]).astype('<f4')


def train():
    with (ROOT/'Results/05/cases.csv').open() as stream:
        assert [row['split'] for row in csv.DictReader(stream)] == ['train']*512 + ['validation']*16
    data = np.memmap(DATA/'direct.bin', dtype='<f4', mode='r', shape=(528, 4096, 26))
    a, b = [v[v[:, :, 24] > 0] for v in (data[:512], data[512:])]
    print('Training and validation samples', len(a), len(b), flush=True)
    mean = a[:, :24].mean(0, dtype=np.float64).astype('f')
    std = a[:, :24].std(0, dtype=np.float64).astype('f').clip(.05)
    x = (a[:, :24]-mean)/std
    vx = (b[:, :24]-mean)/std
    # The open-light estimate is approximate, particularly near grazing angles.
    # Limit its learned correction and avoid giving dark receivers excess weight.
    y = 2*np.sqrt(np.clip(a[:, 25:26]/a[:, 24:25], 0, 1.05))-1
    importance = np.sqrt(np.clip(a[:, 24:25]/.03, .04, 2))
    penumbra = np.flatnonzero((y[:, 0] > -.98) & (y[:, 0] < .98))
    dims = [24, 24, 24, 16, 1]
    params = []
    for m, n in zip(dims, dims[1:]):
        params.extend([rng.normal(0, (1.7/m)**.5, (m,n)).astype('f'), np.zeros(n,'f')])
    grad, first, second = ([np.zeros_like(p) for p in params] for _ in range(3))

    def forward(h):
        layers = []
        for i in (0, 2, 4):
            z = h@params[i] + params[i+1]
            s = .5+.5*np.tanh(.5*z)
            layers.append((h,z,s))
            h = z*s
        layers.append((h,None,None))
        return h@params[6]+params[7], layers

    best = float('inf')
    rows = ['step,validation_direct_nrmse_pct']
    for step in range(1, STEPS+1):
        ids = rng.integers(len(x), size=BATCH)
        ids[:BATCH//3] = rng.choice(penumbra, BATCH//3)
        p, layers = forward(x[ids])
        delta = (p-y[ids])*importance[ids]/BATCH
        for i in (6,4,2,0):
            h, z, s = layers[i//2]
            if i != 6:
                delta *= s*(1+z*(1-s))
            grad[i][:] = h.T@delta
            grad[i+1][:] = delta.sum(axis=0)
            if i:
                delta = delta@params[i].T
        lr = .000055+.00175*(.5+.5*np.cos(np.pi*step/STEPS))
        alpha = lr*(1-.999**step)**.5/(1-.9**step)
        for p,g,m,v in zip(params,grad,first,second):
            m *= .9
            m += .1*g
            v *= .999
            v += .001*g*g
            p -= alpha*m/(np.sqrt(v)+1.e-8)
        if step == 1 or step % 2000 == 0:
            amp = np.maximum(0,(forward(vx)[0][:, 0]+1)*.5)
            pred = b[:, 24]*np.minimum(amp**2, 1.05)
            err = float(100*np.linalg.norm(pred-b[:, 25])/np.linalg.norm(b[:, 25]))
            print(step, 'validation direct NRMSE', round(err, 4), flush=True)
            rows.append(f'{step},{err:.6f}')
            if err < best:
                best = err
                checkpoint = pack(params, mean, std)
    assert len(checkpoint) == 1620 and np.isfinite(checkpoint).all()
    checkpoint.tofile(MODEL)
    (DATA/'training.csv').write_text('\n'.join(rows)+'\n')


if __name__ == '__main__':
    train()
