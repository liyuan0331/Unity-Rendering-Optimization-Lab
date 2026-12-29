"""Fine-tune 05 into a region model (06), or adapt 06 to all surfaces (--walk)."""
import argparse
from train_points import DATA, ROOT, MODEL, np, csv

STEPS, BATCH = 36000, 896
OUT = ROOT / "Library" / "LightLab06"
TARGET = MODEL.with_name("RegionModel.bytes")
rng = np.random.default_rng(606)


def basis(anchor, receiver):
    # The GPU decoder evaluates the same 16 terms, without a per-pixel MLP.
    d = 3 * (receiver[:, :3] - anchor[:, :3])
    x, y, z = d.T
    edges = receiver[:, 12:16] - anchor[:, 12:16]
    contact = receiver[:, [19, 23]] - anchor[:, [19, 23]]
    return np.column_stack((np.ones_like(x), d, edges, contact, d*d, x*y, y*z, z*x))


def pair(data, receivers):
    # 05 stratifies a 64x64 image. 09 uses a 64x64 grid of surface samples.
    # Stay in the same scene, on the same visible face, including curved surfaces.
    t = data[receivers]
    center = receivers.copy()
    todo = np.arange(len(t))
    for _ in range(8):
        if not len(todo):
            break
        ids = receivers[todo]
        dx, dy = np.rint(rng.normal(0, 3.8, (2, len(ids)))).astype(np.int32)
        px, py = ids % 64 + dx, (ids // 64) % 64 + dy
        pos = (ids // 4096)*4096 + np.clip(py, 0, 63)*64 + np.clip(px, 0, 63)
        a, b = data[pos], t[todo]
        same = (a[:, 31] == b[:, 31]) & ((b[:, 31] == 1) | ((a[:, 3:6] * b[:, 3:6]).sum(1) > .999))
        ok = (a[:, 32] >= 0) & same & (pos != ids) & (((a[:, :3]-b[:, :3])**2).sum(1) < .36)
        center[todo[ok]] = pos[ok]
        todo = todo[~ok]
    q = data[center, :32]
    # The receiver label was traced in a random channel. Query the anchor in that channel.
    q[:, 10:12] = t[:, 10:12]
    return q, basis(q, t), t[:, 32:33]


def init(mean, std, walk=False):
    # Undo the normalization folded into layer one of the exported point model.
    flat = np.fromfile(TARGET if walk else MODEL, "<f4")
    params, offset = [], 0
    for m, n in [(32, 64), (64, 64), (64, 64), (64, 16 if walk else 1)]:
        end = offset+(m+1)*n
        rows = flat[offset:end].reshape(n, m+1)
        w, b = rows[:, :m].T.copy(), rows[:, m].copy()
        if not offset:
            b += mean@w
            w *= std[:, None]
        if n == 1:
            w = np.pad(w, ((0, 0), (0, 15)))
            b = np.pad(b, (0, 15))
        params.extend([w, b])
        offset = end
    assert offset == len(flat)
    return params


def run(walk=False):
    source = ROOT/"Library"/"LightLab09" if walk else DATA
    out = source if walk else OUT
    target = MODEL.with_name("WalkModel.bytes") if walk else TARGET
    out.mkdir(parents=True, exist_ok=True)
    with (source/"cases.csv").open() as stream:
        splits = [r["split"] for r in csv.DictReader(stream)]
    assert splits == ["train"]*512 + ["validation"]*16
    data = np.memmap(source/"samples.bin", mode="r", dtype="<f4", shape=(528*4096, 33))
    cut = 512*4096
    train = np.flatnonzero(data[:cut, 32] >= 0)
    val = np.flatnonzero(data[cut:, 32] >= 0) + cut
    vx, vb, vy = pair(data, val)
    stats = data[train, :32]
    mean = stats.mean(0, dtype=np.float64).astype("f")
    std = stats.std(0, dtype=np.float64).astype("f").clip(.03)
    del stats
    params = init(mean, std, walk)
    grad, first, second = ([np.zeros_like(p) for p in params] for _ in range(3))

    def forward(h):
        h = (h-mean)/std
        saved = []
        for i in (0, 2, 4):
            z = h@params[i] + params[i+1]
            s = .5 + .5*np.tanh(.5*z)
            saved.append((h, z, s))
            h = z*s
        saved.append((h, None, None))
        return h@params[6]+params[7], saved

    def validate():
        coef = np.vstack([forward(chunk)[0] for chunk in np.array_split(vx, 16)])
        q = (coef*vb).sum(1, keepdims=True)
        light = (np.maximum(q+3, 0)/30)**2
        return float(100*np.linalg.norm(light-vy)/np.linalg.norm(vy))

    report = ["step,validation_neighbor_nrmse_pct"]
    best = float("inf")
    for step in range(STEPS+1):
        if step % 2000 == 0:
            error = validate()
            report.append(f"{step},{error:.5f}")
            print(f"Step {step}, validation neighbor NRMSE {error:.4f}%", flush=True)
            if error < best:
                best = error
                weights = [params[0]/std[:, None], params[1]-(mean/std)@params[0], *params[2:]]
                checkpoint = np.concatenate([np.column_stack((w.T, b)).ravel()
                                             for w, b in zip(weights[::2], weights[1::2])]).astype("<f4")
        if step == STEPS:
            break
        x, phi, label = pair(data, rng.choice(train, BATCH))
        # Include the anchor itself in the loss so the constant term stays accurate.
        n = BATCH//6
        idx = rng.choice(train, n)
        x[:n], label[:n] = data[idx, :32], data[idx, 32:33]
        phi[:n, 1:] = 0
        coef, layers = forward(x)
        delta = phi * (((coef*phi).sum(1, keepdims=True) + 3 - 30*np.sqrt(label)) / BATCH)
        for i in (6, 4, 2, 0):
            h, z, s = layers[i//2]
            if i != 6:
                delta *= s*(1+z*(1-s))
            grad[i][:] = h.T@delta
            grad[i+1][:] = delta.sum(axis=0)
            if i:
                delta = delta@params[i].T
        lr = .000035 + .00072*(.5+.5*np.cos(np.pi*step/STEPS))
        alpha = lr * (1-.999**(step+1))**.5 / (1-.9**(step+1))
        for p, g, a, b in zip(params, grad, first, second):
            a *= .9
            a += .1*g
            b *= .999
            b += .001*g*g
            p -= alpha*a/(np.sqrt(b)+1.e-8)
    assert checkpoint.size == 11472 and np.isfinite(checkpoint).all()
    checkpoint.tofile(target)
    (out/"training.csv").write_text("\n".join(report)+"\n")
    print("Selected", best, "parameters", len(checkpoint), flush=True)


if __name__ == "__main__":
    parser = argparse.ArgumentParser()
    parser.add_argument("--walk", action="store_true", help="train the separate 09 walk model")
    run(parser.parse_args().walk)
