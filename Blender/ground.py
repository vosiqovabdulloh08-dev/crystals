"""Repeating paving and meadow textures (5 m squares). blender -b --factory-startup -P ground.py -- <output folder>"""
import sys
from pathlib import Path

import numpy as np
import bpy

OUT, N, METRES = Path(sys.argv[-1]), 2048, 5.0
rng = np.random.default_rng(4)
freq = np.hypot(np.fft.fftfreq(N)[:, None], np.fft.fftfreq(N)[None, :]) * N


def cloud(low, high, slope=1.2):
    """Noise without seams: random waves between two sizes, range about -1..1."""
    f = np.fft.fft2(rng.standard_normal((N, N)))
    keep = (freq >= low) & (freq <= high)
    n = np.fft.ifft2(f * keep / np.maximum(freq, 1) ** slope).real
    return n / (n.std() * 2.5)


def rgb(code):
    return np.array([int(code[i:i + 2], 16) for i in (1, 3, 5)], float)


def save(rgb255, name):
    a = np.ones((N, N, 4), np.float32)
    a[..., :3] = np.clip(rgb255, 0, 255)[::-1] / 255
    im = bpy.data.images.new(name, N, N)
    im.pixels.foreach_set(a.ravel())
    im.filepath_raw, im.file_format = str(OUT / name), "PNG"
    im.save()


def save_normal(height, name):
    px = METRES / N
    dx = (np.roll(height, -1, 1) - np.roll(height, 1, 1)) / (2 * px)
    dy = (np.roll(height, -1, 0) - np.roll(height, 1, 0)) / (2 * px)
    n = np.dstack([-dx, dy, np.ones_like(dx)])                 # green points up the picture, as Unity expects
    n /= np.linalg.norm(n, axis=2, keepdims=True)
    save((n * 0.5 + 0.5) * 255, name)


yy, xx = np.mgrid[0:N, 0:N] / N * 4                            # four rows of slabs, every second row shifted
warp = cloud(3, 14)
row = np.floor((yy + 0.02 * warp) % 4).astype(int) % 4
u = (xx + 0.5 * (row % 2) + 0.02 * cloud(3, 14)) % 4
v = (yy + 0.02 * warp) % 4
col = np.floor(u).astype(int) % 4
edge = np.minimum(np.minimum(u % 1, 1 - u % 1), np.minimum(v % 1, 1 - v % 1)) * METRES / 4      # metres to the gap
inside = np.clip((edge - 0.012) / 0.05, 0, 1)
inside = inside * inside * (3 - 2 * inside)
tone = rng.uniform(-1, 1, (4, 4))[row, col]
lean = rng.uniform(-1, 1, (2, 4, 4))[:, row, col]
grain, fine = cloud(6, 60), cloud(60, 500, 0.6)
height = 0.03 * inside + 0.004 * (lean[0] * (u % 1 - 0.5) + lean[1] * (v % 1 - 0.5)) + 0.004 * grain * inside + 0.0012 * fine
save_normal(height, "Paving_Normal.png")
c = rgb("#54659A") + (rgb("#6E7DB0") - rgb("#54659A")) * np.clip(0.5 + tone * 0.5 + grain * 0.22, 0, 1)[..., None]
c *= (1 + 0.07 * fine + 0.06 * grain)[..., None]
c += (rgb("#2E5A55") + 22 * fine[..., None] - c) * (1 - inside)[..., None]                      # moss in the gaps
moss = np.clip((cloud(2, 20) - 0.45) * 4, 0, 0.6) * np.clip(1.3 - edge * 4, 0, 1)
c += (rgb("#3F7A66") + 20 * fine[..., None] - c) * moss[..., None]
save(c, "Paving_Color.png")

patches, blades = cloud(2, 12), cloud(90, 700, 0.3)
c = rgb("#1F443F") + (rgb("#35695A") - rgb("#1F443F")) * np.clip(0.45 + 0.5 * patches + 0.35 * blades, 0, 1)[..., None]
save(c, "Meadow_Color.png")
save_normal(0.004 * blades + 0.02 * patches, "Meadow_Normal.png")
print("GROUND_OK")
