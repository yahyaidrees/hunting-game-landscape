"""
The gun rack's icon: two rifles crossed, muzzles up, from one render of a rifle on a clear background, in the icons'
style (dark brown ink outline, warm colour). Seen small on a button, so the rifle is made a little stouter than it is.

Run:  python Tools/ImageGen/crossed_rifles_icon.py <render.png, muzzle left> <out.png>
Used for the farm's gun button (I_Guns.png), from the hunting rifle: the image generator will not draw guns.
"""
import sys
from PIL import Image, ImageEnhance, ImageFilter

INK = (58, 36, 24)          # the icons' outline brown
SIZE = 256                  # as the other icons
WORK, STOUT, TURN, OUTLINE = 1100, 1.7, 41, 17

src, out = sys.argv[1], sys.argv[2]
gun = Image.open(src).convert("RGBA")
gun = gun.crop(gun.getchannel("A").getbbox())
gun = gun.resize((WORK, round(gun.height * WORK / gun.width * STOUT)), Image.LANCZOS)
# painted rather than photographed: small marks smoothed away, brighter, and the wood as warm as the other icons' wood
flat = Image.new("RGB", gun.size, (70, 62, 54))   # (the clear part must not bleed into thin parts)
flat.paste(gun.convert("RGB"), mask=gun.getchannel("A"))
rgb = flat.filter(ImageFilter.MedianFilter(11)).filter(ImageFilter.GaussianBlur(1.5))
rgb = ImageEnhance.Contrast(ImageEnhance.Color(ImageEnhance.Brightness(rgb).enhance(1.55)).enhance(1.45)).enhance(1.08)
r, g, b = rgb.split()
rgb = Image.merge("RGB", (r.point(lambda v: min(255, int(v * 1.08))), g, b.point(lambda v: int(v * 0.84))))
rgb.putalpha(gun.getchannel("A"))


def turned(im, degrees):
    """The rifle turned on a square of its own, with the ink outline around it."""
    side = WORK + 200
    page = Image.new("RGBA", (side, side), (0, 0, 0, 0))
    page.paste(im, ((side - im.width) // 2, (side - im.height) // 2))
    page = page.rotate(degrees, Image.BICUBIC)
    shape = page.getchannel("A").point(lambda v: 255 if v > 96 else 0)
    ring = shape.filter(ImageFilter.MaxFilter(OUTLINE * 2 + 1)).filter(ImageFilter.GaussianBlur(2))
    ink = Image.new("RGBA", page.size, INK + (0,))
    ink.putalpha(ring)
    return Image.alpha_composite(ink, page)


# the one behind points up to the right, the one in front up to the left
picture = Image.alpha_composite(turned(rgb.transpose(Image.FLIP_LEFT_RIGHT), TURN), turned(rgb, -TURN))
picture = picture.crop(picture.getchannel("A").getbbox())
side = max(picture.size)
square = Image.new("RGBA", (side, side), (0, 0, 0, 0))
square.paste(picture, ((side - picture.width) // 2, (side - picture.height) // 2))
square.resize((SIZE, SIZE), Image.LANCZOS).save(out)
print("wrote", out, SIZE)
