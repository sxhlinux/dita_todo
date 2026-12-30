"""Generate the TickTickLite application icon (Assets/app.ico + preview PNG)."""
from PIL import Image, ImageDraw
import os

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
ASSETS = os.path.join(ROOT, "Assets")
N = 1024

# Diagonal blue gradient on a rounded square
grad = Image.new("RGB", (N, N))
top = (99, 146, 255)     # #6392FF
bottom = (38, 92, 232)   # #265CE8
px = grad.load()
for y in range(N):
    for x in range(N):
        t = (x * 0.35 + y * 0.65) / (N * 1.0)
        px[x, y] = (
            int(top[0] + (bottom[0] - top[0]) * t),
            int(top[1] + (bottom[1] - top[1]) * t),
            int(top[2] + (bottom[2] - top[2]) * t),
        )
mask = Image.new("L", (N, N), 0)
ImageDraw.Draw(mask).rounded_rectangle((40, 40, N - 40, N - 40), radius=232, fill=255)
icon = Image.new("RGBA", (N, N), (0, 0, 0, 0))
icon.paste(grad, (0, 0), mask)

d = ImageDraw.Draw(icon)
# soft top-left highlight arc for depth
gloss = Image.new("RGBA", (N, N), (0, 0, 0, 0))
ImageDraw.Draw(gloss).rounded_rectangle((80, 80, N - 80, N - 80), radius=200, outline=(255, 255, 255, 46), width=14)
icon = Image.alpha_composite(icon, gloss)
d = ImageDraw.Draw(icon)

# white checkmark with rounded joints/caps
pts = [(290, 530), (450, 690), (740, 360)]
w = 116
d.line(pts, fill=(255, 255, 255, 255), width=w, joint="curve")
r = w // 2
for (x, y) in pts:
    d.ellipse((x - r, y - r, x + r, y + r), fill=(255, 255, 255, 255))

os.makedirs(ASSETS, exist_ok=True)
icon.resize((256, 256), Image.LANCZOS).save(os.path.join(ASSETS, "app-icon.png"))
icon.save(os.path.join(ASSETS, "app.ico"), format="ICO", sizes=[(256, 256), (128, 128), (64, 64), (48, 48), (32, 32), (24, 24), (16, 16)])
print("icon written:", os.path.join(ASSETS, "app.ico"))
