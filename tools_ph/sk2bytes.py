#!/usr/bin/env python3
"""Poly Haven (CC0) glTF -> decimated Unity Resources model (model.bytes + mats.txt + tex*.jpg).
usage: ph2bytes.py asset_id target_tris tex_px out_dir_root [scale_to_height]"""
import sys, os, json, struct, urllib.request, io
opener = urllib.request.build_opener(); opener.addheaders = [('User-Agent', 'Mozilla/5.0 (game asset tool)')]; urllib.request.install_opener(opener)
import numpy as np, trimesh, fast_simplification
from PIL import Image

import cv2
def bleed(im):
    a = np.array(im); rgb = a[:, :, :3].copy(); al = a[:, :, 3]
    known = (al > 100).astype(np.uint8)
    k = np.ones((3, 3), np.uint8)
    for _ in range(48):
        if known.all(): break
        grown = cv2.dilate(rgb * known[:, :, None], k)
        cnt = cv2.dilate(known, k)
        # average colour of known neighbours
        sm = cv2.boxFilter((rgb * known[:, :, None]).astype(np.float32), -1, (3, 3), normalize=False)
        n = cv2.boxFilter(known.astype(np.float32), -1, (3, 3), normalize=False)
        new = (cnt > 0) & (known == 0)
        rgb[new] = (sm[new] / np.maximum(n[new], 1)[:, None]).astype(np.uint8)
        known = np.where(new, 1, known).astype(np.uint8)
    a[:, :, :3] = rgb
    return Image.fromarray(a, "RGBA")
aid, target, texpx, outroot = sys.argv[1], int(sys.argv[2]), int(sys.argv[3]), sys.argv[4]
name = sys.argv[5] if len(sys.argv) > 5 else aid
tok = open('/home/sandbox/.vault/sketchfab-api-token-8b1d5d/password').read().strip()
import zipfile, urllib.request as ur
work = f"/tmp/sk/{aid}"; os.makedirs(work, exist_ok=True)
if not os.path.exists(work + "/done"):
    req = ur.Request(f"https://api.sketchfab.com/v3/models/{aid}/download", headers={"Authorization": "Token " + tok})
    info = json.load(ur.urlopen(req)); url = info["gltf"]["url"]
    zp = work + "/m.zip"; ur.urlretrieve(url, zp); zipfile.ZipFile(zp).extractall(work); open(work + "/done", "w").write("1")
import glob
gl = glob.glob(work + "/**/scene.gl*", recursive=True)[0]
scene = trimesh.load(gl, force="scene")
geoms = list(scene.dump())  # applies node transforms
tot_faces = sum(len(m.faces) for m in geoms)
outdir = f"{outroot}/{name}"; os.makedirs(outdir, exist_ok=True)
# group by material (by texture image identity)
groups = {}
for m in geoms:
    mat = m.visual.material
    key = hash(getattr(mat, "baseColorTexture").tobytes()) if getattr(mat, "baseColorTexture", None) is not None else ("col", tuple(np.array(getattr(mat, "baseColorFactor", None) if getattr(mat, "baseColorFactor", None) is not None else [200,200,200,255]).tolist()))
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
    meshes.append((f"{name}_{gi}", gi, V, N, UV, F))
    if tex is not None:
        am = str(getattr(mat, "alphaMode", "OPAQUE"))
        rgba = tex.convert("RGBA"); a_ = np.array(rgba)[:, :, 3]
        if am == "MASK" or (a_ < 250).mean() > 0.02:
            rgba.thumbnail((texpx, texpx)); rgba = bleed(rgba); rgba.save(f"{outdir}/tex{gi}.png"); mats.append({"col": [1, 1, 1, 1], "tex": f"tex{gi}", "alpha": "MASK"})
        else:
            im = tex.convert("RGB"); im.thumbnail((texpx, texpx)); im.save(f"{outdir}/tex{gi}.jpg", quality=82)
            mats.append({"col": [1, 1, 1, 1], "tex": f"tex{gi}", "alpha": "OPAQUE"})
    else:
        c = np.array(getattr(mat, "baseColorFactor", None) if getattr(mat, "baseColorFactor", None) is not None else [200, 200, 200, 255], float) / 255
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
print(aid, "faces", tot_faces, "->", sum(len(m[5]) for m in meshes), "extent(m)", ext.round(2).tolist(), "bytes", os.path.getsize(f"{outdir}/model.bytes"), "mats", mats)
