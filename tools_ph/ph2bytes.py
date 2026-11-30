#!/usr/bin/env python3
"""Poly Haven (CC0) glTF -> decimated Unity Resources model (model.bytes + mats.txt + tex*.jpg).
usage: ph2bytes.py asset_id target_tris tex_px out_dir_root [scale_to_height]"""
import sys, os, json, struct, urllib.request, io
opener = urllib.request.build_opener(); opener.addheaders = [('User-Agent', 'Mozilla/5.0 (game asset tool)')]; urllib.request.install_opener(opener)
import numpy as np, trimesh, fast_simplification
from PIL import Image

aid, target, texpx, outroot = sys.argv[1], int(sys.argv[2]), int(sys.argv[3]), sys.argv[4]
work = f"/tmp/ph/{aid}"; os.makedirs(work, exist_ok=True)
files = json.load(urllib.request.urlopen(f"https://api.polyhaven.com/files/{aid}"))
g = files["gltf"]["1k"]["gltf"]
def dl(url, path):
    os.makedirs(os.path.dirname(path), exist_ok=True)
    if not os.path.exists(path):
        urllib.request.urlretrieve(url, path)
dl(g["url"], f"{work}/{aid}.gltf")
for rel, v in g["include"].items():
    if "_nor_" in rel or "_arm_" in rel or "_rough" in rel: continue   # albedo only (flat-lit shader)
    dl(v["url"], f"{work}/{rel}")
# the gltf references all files; make dummies for skipped ones so trimesh loads
gj = json.load(open(f"{work}/{aid}.gltf"))
for im in gj.get("images", []):
    p = f"{work}/{im['uri']}"
    if not os.path.exists(p): Image.new("RGB", (4, 4), (128, 128, 255)).save(p)
for rel, v in g["include"].items():
    if rel.endswith(".bin"): dl(v["url"], f"{work}/{rel}")
scene = trimesh.load(f"{work}/{aid}.gltf", force="scene")
geoms = list(scene.dump())  # applies node transforms
tot_faces = sum(len(m.faces) for m in geoms)
outdir = f"{outroot}/{aid}"; os.makedirs(outdir, exist_ok=True)
# group by material (by texture image identity)
groups = {}
for m in geoms:
    mat = m.visual.material
    key = hash(getattr(mat, "baseColorTexture").tobytes()) if getattr(mat, "baseColorTexture", None) is not None else ("col", tuple(np.array(getattr(mat, "baseColorFactor", [200,200,200,255])).tolist()))
    groups.setdefault(key, []).append(m)
meshes = []; mats = []
allb = np.concatenate([m.vertices for m in geoms]); lo, hi = allb.min(0), allb.max(0)
for gi, (key, ms) in enumerate(groups.items()):
    mat = ms[0].visual.material
    tex = getattr(mat, "baseColorTexture", None)
    V = np.concatenate([m.vertices for m in ms]); 
    off = np.cumsum([0] + [len(m.vertices) for m in ms[:-1]])
    F = np.concatenate([m.faces + o for m, o in zip(ms, off)])
    UV = np.concatenate([m.visual.uv if getattr(m.visual, "uv", None) is not None else np.zeros((len(m.vertices), 2)) for m in ms])
    tgt = max(60, int(target * len(F) / tot_faces))
    if len(F) > tgt:
        v2, f2 = fast_simplification.simplify(V.astype(np.float32), F.astype(np.int32), target_count=tgt, agg=5)
        # re-project UVs from the original mesh
        orig = trimesh.Trimesh(V, F, process=False)
        cp, dist, tri = trimesh.proximity.closest_point(orig, v2)
        bary = trimesh.triangles.points_to_barycentric(orig.triangles[tri], cp)
        uv2 = (UV[F[tri]] * bary[:, :, None]).sum(1)
        V, F, UV = v2, f2, uv2
    # to Unity: mirror x, flip winding, flip v
    V = V * np.array([-1, 1, 1]); F = F[:, ::-1]
    UV = np.stack([UV[:, 0], 1 - UV[:, 1]], 1)
    # normals
    tm = trimesh.Trimesh(V, F, process=False); N = tm.vertex_normals
    meshes.append((f"{aid}_{gi}", gi, V, N, UV, F))
    if tex is not None:
        im = tex.convert("RGB"); im.thumbnail((texpx, texpx)); im.save(f"{outdir}/tex{gi}.jpg", quality=82)
        mats.append({"col": [1, 1, 1, 1], "tex": f"tex{gi}", "alpha": "OPAQUE"})
    else:
        c = np.array(getattr(mat, "baseColorFactor", [200, 200, 200, 255]), float) / 255
        mats.append({"col": [float(c[0]), float(c[1]), float(c[2]), 1.0], "tex": "", "alpha": "OPAQUE"})
with open(f"{outdir}/model.bytes", "wb") as f:
    f.write(struct.pack("<i", len(meshes)))
    for name, mi, V, N, UV, F in meshes:
        nb = name.encode()
        f.write(struct.pack("<ii", len(nb), mi)); f.write(nb)
        f.write(struct.pack("<ii", len(V), F.size))
        f.write(V.astype("<f4").tobytes()); f.write(N.astype("<f4").tobytes()); f.write(UV.astype("<f4").tobytes())
        f.write(F.astype("<u4").tobytes())
json.dump({"m": mats}, open(f"{outdir}/mats.txt", "w"))
ext = (hi - lo)
print(aid, "faces", tot_faces, "->", sum(len(m[5]) for m in meshes), "extent(m)", ext.round(2).tolist(), "bytes", os.path.getsize(f"{outdir}/model.bytes"), "tex", [os.path.getsize(f"{outdir}/tex{i}.jpg") for i in range(len(mats)) if mats[i]['tex']])
