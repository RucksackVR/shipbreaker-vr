# Draws the HUD's pictogram of the magnetic boots: python draw-boots.py <out folder> [<screenshot> <x> <y> <size>].
# Two white pictures the HUD tints: boots.png (the boot, seen from the side, on its sole plate) and boots_field.png
# (short wavy lines under the sole, at right angles to it: the magnets' pull, shown while the boots are on). Both fill
# the same square, so they lie over each other as they are. Pillow only. With a screenshot, a preview of both states
# is pasted into it at that place.
import sys, math
from PIL import Image, ImageDraw
out = sys.argv[1]
N = 1024
W = (255, 255, 255, 255)
CLEAR = (0, 0, 0, 0)

def bezier(p0, p1, p2, p3, steps=40):
    pts = []
    for i in range(steps + 1):
        t = i / steps; u = 1 - t
        pts.append((u*u*u*p0[0] + 3*u*u*t*p1[0] + 3*u*t*t*p2[0] + t*t*t*p3[0],
                    u*u*u*p0[1] + 3*u*u*t*p1[1] + 3*u*t*t*p2[1] + t*t*t*p3[1]))
    return pts

def save(img, name):
    img.resize((256, 256), Image.LANCZOS).save(f"{out}/{name}.png")

# the boot: toe to the right, a shaft with a cuff, the upper, and under a gap the sole plate
img = Image.new("RGBA", (N, N), CLEAR); d = ImageDraw.Draw(img)
upper = [(300, 40), (590, 40)]
upper += bezier((590, 40), (590, 250), (585, 360), (640, 420))       # the shaft's front down to the instep
upper += bezier((640, 420), (760, 470), (930, 480), (930, 640))      # instep and toe cap
upper += [(930, 660), (250, 660)]
upper += bezier((250, 660), (240, 520), (300, 420), (300, 300))      # the heel up the shaft's back
d.polygon(upper, fill=W)
# the cuff's seam and the ankle's joint, cut out
d.line([(280, 150), (610, 150)], fill=CLEAR, width=26)
d.line([(262, 470), (700, 470)], fill=CLEAR, width=26)
# the sole plate, a little longer than the upper
d.rounded_rectangle([215, 690, 965, 770], radius=26, fill=W)
save(img, "boots")

# the field: short wavy lines under the sole, at right angles to it
img = Image.new("RGBA", (N, N), CLEAR); d = ImageDraw.Draw(img)
top, bottom, amp, width = 815, 985, 24, 36
for x in (300, 493, 687, 880):
    pts = []
    for i in range(61):
        t = i / 60
        pts.append((x + amp * math.sin(t * 2 * math.pi * 1.5), top + t * (bottom - top)))
    d.line(pts, fill=W, width=width, joint="curve")
    for p in (pts[0], pts[-1]):
        d.ellipse([p[0]-width/2, p[1]-width/2, p[0]+width/2, p[1]+width/2], fill=W)
save(img, "boots_field")

# preview: off (grey, the boot alone) and on (the grapple's light blue, with the field)
OFF = (150, 155, 160, 150)
ON = (89, 204, 255, 235)
def tinted(name, color):
    src = Image.open(f"{out}/{name}.png")
    solid = Image.new("RGBA", src.size, color[:3] + (0,))
    solid.putalpha(src.getchannel("A").point(lambda a: a * color[3] // 255))
    return solid
def state(on):
    icon = tinted("boots", ON if on else OFF)
    if on: icon.alpha_composite(tinted("boots_field", ON))
    return icon
prev = Image.new("RGBA", (256*2 + 60, 296), (14, 20, 28, 255))
prev.alpha_composite(state(False), (20, 20))
prev.alpha_composite(state(True), (296, 20))
prev.save(f"{out}/boots_preview.png")
if len(sys.argv) > 5:
    shot = Image.open(sys.argv[2]).convert("RGBA")
    x, y, size = int(sys.argv[3]), int(sys.argv[4]), int(sys.argv[5])
    for k, on in enumerate((False, True)):
        s = shot.copy()
        s.alpha_composite(state(on).resize((size, size), Image.LANCZOS), (x, y))
        box = (x - 330, y - 110, x + 150, y + 130)
        s.crop(box).resize(((box[2]-box[0])*3, (box[3]-box[1])*3), Image.LANCZOS).save(f"{out}/boots_hud_{'on' if on else 'off'}.png")
print("ok")
