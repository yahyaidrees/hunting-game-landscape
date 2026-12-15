"""
Turns a 3D render on a clear background into a UI picture in the icons' style (the generated icons have a thick
dark brown ink outline and warm, bright colour): cropped to the object, lifted and warmed a little, outlined, and
scaled to the width asked for.

Run:  python Tools/ImageGen/finish_render_icon.py <render.png> <out.png> [width]
Used for the bolt-action rifle (I_Rifle.png): the image generator will not draw guns, so the picture is the model.
"""
import sys
from PIL import Image, ImageChops, ImageEnhance, ImageFilter

INK = (58, 36, 24)          # the icons' outline brown
OUTLINE = 10                # outline width, in pixels at the render's size

src, out = sys.argv[1], sys.argv[2]
width = int(sys.argv[3]) if len(sys.argv) > 3 else 640

im = Image.open(src).convert("RGBA")
im = im.crop(im.getchannel("A").getbbox())
pad = OUTLINE * 2
canvas = Image.new("RGBA", (im.width + pad * 2, im.height + pad * 2), (0, 0, 0, 0))
canvas.paste(im, (pad, pad))

rgb = canvas.convert("RGB")
rgb = ImageEnhance.Brightness(rgb).enhance(1.45)
rgb = ImageEnhance.Contrast(rgb).enhance(1.08)
r, g, b = rgb.split()
rgb = Image.merge("RGB", (r.point(lambda v: min(255, int(v * 1.06))), g, b.point(lambda v: int(v * 0.92))))   # a touch warmer

alpha = canvas.getchannel("A").point(lambda v: 255 if v > 96 else 0)
ring = alpha.filter(ImageFilter.MaxFilter(OUTLINE * 2 + 1)).filter(ImageFilter.GaussianBlur(1.2))
result = Image.new("RGBA", canvas.size, INK + (0,))
result.putalpha(ring)
body = rgb.copy(); body.putalpha(canvas.getchannel("A"))
result = Image.alpha_composite(result, body)

h = round(result.height * width / result.width)
result.resize((width, h), Image.LANCZOS).save(out)
print("wrote", out, width, "x", h)
