import sys, json, urllib.request, os
import numpy as np, cv2
op = urllib.request.build_opener(); op.addheaders=[('User-Agent','Mozilla/5.0')]; urllib.request.install_opener(op)
idx, aid, res = int(sys.argv[1]), sys.argv[2], sys.argv[3]
f = json.load(urllib.request.urlopen(f"https://api.polyhaven.com/files/{aid}"))
u = f['hdri'][res]['hdr']['url']; p = f"/tmp/ph/{aid}_{res}.hdr"; os.makedirs('/tmp/ph', exist_ok=True)
if not os.path.exists(p): urllib.request.urlretrieve(u, p)
h = cv2.imread(p, cv2.IMREAD_ANYCOLOR | cv2.IMREAD_ANYDEPTH)[:, :, ::-1].astype(np.float32)
lum = h @ np.array([0.2126, 0.7152, 0.0722], np.float32)
top = lum[: lum.shape[0] // 2]
k = 0.30 / max(np.percentile(top, 60), 1e-4)
if idx == 8: k *= 0.12
if idx == 7 or idx == 9 or idx == 11: k *= 0.7
x = h * k
ldr = x / (1 + x) * 1.25
ldr = np.clip(ldr, 0, 1) ** (1 / 2.2)
out = cv2.resize((ldr[:, :, ::-1] * 255).astype(np.uint8), (2048, 1024), interpolation=cv2.INTER_AREA)
cv2.imwrite(f"Assets/Resources/Sky/sky{idx}.jpg", out, [cv2.IMWRITE_JPEG_QUALITY, 86])
print(idx, aid, os.path.getsize(f"Assets/Resources/Sky/sky{idx}.jpg"))
