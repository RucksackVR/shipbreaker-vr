# Draws the HUD's pictogram of the helmet lamp: python draw-lamp.py <out folder> [<screenshot> <x> <y> <size>].
# Two white pictures the HUD tints: lamp.png (a hand lamp seen from the side, its head to the left) and lamp_beam.png
# (a cone of light going out to the left and fading, shown while the lamp is on). Both fill the same square, so they
# lie over each other as they are. Our own drawing. Pillow only. With a screenshot, a preview of both states is pasted
# into it at that place.
import sys
from PIL import Image, ImageDraw
out = sys.argv[1]
N = 1024
W = (255, 255, 255, 255)
CLEAR = (0, 0, 0, 0)
MID = 512

def save(img, name):
    img.resize((256, 256), Image.LANCZOS).save(f"{out}/{name}.png")

# the lamp: a barrel to the right, a head flaring out to the left with a rim, a switch on top
img = Image.new("RGBA", (N, N), CLEAR); d = ImageDraw.Draw(img)
d.rounded_rectangle([540, MID - 88, 1006, MID + 88], radius=36, fill=W)                        # barrel
d.polygon([(585, MID - 88), (440, MID - 205), (440, MID + 205), (585, MID + 88)], fill=W)     # head
d.rounded_rectangle([362, MID - 218, 452, MID + 218], radius=22, fill=W)                       # rim
d.rounded_rectangle([690, MID - 122, 800, MID - 80], radius=14, fill=W)                        # switch
d.line([(598, MID - 100), (598, MID + 100)], fill=CLEAR, width=18)                             # the head's seam
d.line([(930, MID - 100), (930, MID + 100)], fill=CLEAR, width=18)                             # the cap's seam
save(img, "lamp")

# the beam: a cone widening to the left, fading out
img = Image.new("RGBA", (N, N), CLEAR); px = img.load()
x0, x1, h0, h1 = 336, 12, 195, 480
for x in range(x1, x0 + 1):
    t = (x0 - x) / (x0 - x1)                 # 0 at the lamp, 1 at the far end
    half = h0 + (h1 - h0) * t
    a = int(255 * (1 - t) ** 1.3 * 0.95)
    for y in range(int(MID - half), int(MID + half) + 1):
        if 0 <= y < N:
            edge = min(1.0, (half - abs(y - MID)) / 14.0)
            px[x, y] = (255, 255, 255, int(a * max(edge, 0)))
save(img, "lamp_beam")

# preview: off (grey, the lamp alone) and on (the HUD's yellow, with the beam)
OFF = (158, 163, 171, 128)
ON = (255, 195, 0, 235)
def tinted(name, color):
    src = Image.open(f"{out}/{name}.png")
    solid = Image.new("RGBA", src.size, color[:3] + (0,))
    solid.putalpha(src.getchannel("A").point(lambda a: a * color[3] // 255))
    return solid
def state(on):
    icon = tinted("lamp", ON if on else OFF)
    if on: icon.alpha_composite(tinted("lamp_beam", ON))
    return icon
prev = Image.new("RGBA", (256*2 + 60, 296), (14, 20, 28, 255))
prev.alpha_composite(state(False), (20, 20))
prev.alpha_composite(state(True), (296, 20))
prev.save(f"{out}/lamp_preview.png")
if len(sys.argv) > 5:
    shot = Image.open(sys.argv[2]).convert("RGBA")
    x, y, size = int(sys.argv[3]), int(sys.argv[4]), int(sys.argv[5])
    for k, on in enumerate((False, True)):
        s = shot.copy()
        s.alpha_composite(state(on).resize((size, size), Image.LANCZOS), (x, y))
        box = (x - 60, y - 110, x + 420, y + 130)
        s.crop(box).resize(((box[2]-box[0])*3, (box[3]-box[1])*3), Image.LANCZOS).save(f"{out}/lamp_hud_{'on' if on else 'off'}.png")
print("ok")
