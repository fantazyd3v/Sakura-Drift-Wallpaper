"""Rebuild the colored glyph table and app icon from the supplied sakura image."""

from pathlib import Path
import random
import struct

from PIL import Image, ImageDraw, ImageFilter


root = Path(__file__).resolve().parent.parent
width, height = 736, 414
glyphs = ".:+*o0#%@,;'\"-_/|=~^!ilrtfjcvxyzsuknLTFJ2741aebdghpqwOCDUXYVNZ35RPSABEGHKMQW869&$"
tones = (
    ".,;'\"-_",
    ":/|=~^!ilrtfj",
    "+*cvxyzsuknLTFJ2741",
    "oaebdghpqwOCDUXYVNZ35",
    "0RPSABEGHKMQW869",
    "#%@&$",
)
letter_tones = tuple("".join(mark for mark in tone if mark.isalpha()) for tone in tones)
other_tones = tuple("".join(mark for mark in tone if not mark.isalpha()) for tone in tones)
with Image.open(root / "artwork/reference.png") as source:
    # The attachment has a horizontal smear above the branch. Cut it before sampling.
    artwork = source.convert("RGB").crop((0, 11, source.width, source.height))
    artwork = artwork.resize((width, height), Image.Resampling.LANCZOS)

step = 3
sampled = artwork.reduce(step).filter(ImageFilter.UnsharpMask(radius=.75, percent=32, threshold=5))
rng = random.Random(42)
points = bytearray()
for row in range(sampled.height):
    for col in range(sampled.width):
        red, green, blue = sampled.getpixel((col, row))
        luminance = .24 * red + .63 * green + .13 * blue
        if red < 18 or luminance < 10 or red < blue + 1:
            continue
        tone = min(len(tones) - 1, int(len(tones) * (luminance / 255) ** .74))
        letters = letter_tones[tone]
        palette = letters if letters and rng.random() < .14 else other_tones[tone]
        glyph = glyphs.index(rng.choice(palette))
        lift = 1.17 + .28 * (1 - luminance / 255)
        colors = [min(255, round(channel * lift)) for channel in (red, green, blue)]
        x = min(width - 1, col * step + step // 2)
        y = min(height - 1, row * step + step // 2)
        points.extend(struct.pack("<HHBBBB", x, y, *colors, glyph))

(root / "assets/branch.bin").write_bytes(struct.pack("<III", width, height, len(points) // 8) + points)

icon = Image.new("RGBA", (256, 256))
for angle in range(0, 360, 72):
    layer = Image.new("RGBA", icon.size)
    draw = ImageDraw.Draw(layer)
    draw.ellipse((94, 25, 162, 139), fill=(242, 170, 195, 255))
    draw.ellipse((107, 39, 149, 127), fill=(253, 201, 215, 255))
    icon.alpha_composite(layer.rotate(angle, Image.Resampling.BICUBIC))
ImageDraw.Draw(icon).ellipse((109, 109, 147, 147), fill=(148, 69, 99, 255))
icon.save(root / "assets/app.ico", sizes=[(16, 16), (32, 32), (48, 48), (256, 256)])
print(f"{len(points) // 8} colored branch glyphs")
