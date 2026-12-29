"""Fit the shared point-lighting function. Only local Unity teacher samples are used."""
import os
os.environ["OPENBLAS_NUM_THREADS"] = "1"
os.environ["OMP_NUM_THREADS"] = "1"
from pathlib import Path
import csv
import numpy as np

ROOT = Path(__file__).resolve().parents[1]
DATA = ROOT / "Library" / "LightLab05"
MODEL = ROOT / "Assets" / "Editor" / "PointModel.bytes"
STEPS, BATCH = 32000, 768
random = np.random.default_rng(501)


def load():
    cases = list(csv.DictReader((DATA / "cases.csv").open()))
    assert len(cases) == 528 and len({tuple(row.values())[1:] for row in cases}) == len(cases)
    samples = np.memmap(DATA / "samples.bin", mode="r", dtype="<f4", shape=(len(cases),4096,33))
    sets = []
    for split in ("train", "validation"):
        points = samples[[i for i,row in enumerate(cases) if row["split"] == split]].reshape(-1,33)
        points = points[points[:,32] >= 0]
        assert np.isfinite(points).all()
        print(split, len(points), flush=True)
        sets.append(points)
    return sets


def run():
    train, val = load()
    mean = train[:,:32].mean(0,dtype=np.float64).astype("f")
    std = train[:,:32].std(0,dtype=np.float64).astype("f").clip(.03)
    x = np.ascontiguousarray((train[:,:32]-mean)/std)
    # Compress dynamic range. A shared MLP handles the three RGB channels.
    y = 30*np.sqrt(train[:,32:])-3
    valid_x = np.ascontiguousarray((val[:,:32]-mean)/std)
    valid_y = val[:,32:]
    dims = [32,64,64,64,1]
    params = []
    for m,n in zip(dims,dims[1:]):
        params.extend([random.normal(0, (1.6/m)**.5, (m,n)).astype("f"),np.zeros(n,"f")])
    m1, m2 = ([np.zeros_like(p) for p in params] for _ in range(2))
    grads = [np.zeros_like(p) for p in params]

    def forward(h):
        layers = []
        for i in range(0,6,2):
            z = h@params[i]+params[i+1]
            s = .5+.5*np.tanh(.5*z)
            layers.append((h,z,s))
            h = z*s
        layers.append((h,None,None))
        return h@params[6]+params[7],layers

    def validate():
        pred = np.vstack([forward(chunk)[0] for chunk in np.array_split(valid_x,16)])
        pred = (np.maximum(pred+3,0)/30)**2
        return float(np.sqrt(np.sum((pred-valid_y)**2)/np.sum(valid_y**2)))

    best = float("inf")
    report = ["step,validation_nrmse_pct"]
    for step in range(1,STEPS+1):
        idx = random.integers(len(x),size=BATCH)
        pred,layers = forward(x[idx])
        delta = (pred-y[idx]) / BATCH
        for layer in range(3,-1,-1):
            h,z,s = layers[layer]
            if layer != 3:
                delta *= s*(1+z*(1-s))   # SiLU derivative
            i = layer*2
            grads[i][:] = h.T@delta
            grads[i+1][:] = delta.sum(axis=0)
            if i:
                delta = delta@params[i].T
        lr = .00008+.0014*(.5+.5*np.cos(np.pi*step/STEPS))
        alpha = lr * (1-.999**step)**.5 / (1-.9**step)
        for p,g,a,b in zip(params,grads,m1,m2):
            a *= .9
            a += .1*g
            b *= .999
            b += .001*g*g
            p -= alpha*a/(np.sqrt(b)+1.e-8)
        if step==1 or step%2000==0:
            error = validate()
            print(f"step {step} validation NRMSE {100*error:.4f}%",flush=True)
            report.append(f"{step},{100*error:.5f}")
            if error < best:
                best, best_step = error, step
                # Fold input normalization into layer one. GPU rows hold weights
                # for one output neuron followed by its bias.
                weights = [params[0]/std[:,None],params[1]-(mean/std)@params[0],*params[2:]]
                packed = [np.column_stack((w.T,b)).ravel() for w,b in zip(weights[::2],weights[1::2])]
                checkpoint = np.concatenate(packed).astype("<f4")
    if not np.all(np.isfinite(checkpoint)):
        raise ValueError("Non-finite model")
    checkpoint.tofile(MODEL)
    (DATA/"training.csv").write_text("\n".join(report)+"\n")
    print("Selected", best_step, "parameters", len(checkpoint),flush=True)


if __name__ == "__main__":
    run()
