"""Junta os quadros de screenshots/gifall em GIFs com rótulo. Uso: python3 mkgifs.py <dir quadros> <dir saída> <manifest...>"""
import os
import sys
from PIL import Image, ImageDraw, ImageFont

src, out = sys.argv[1], sys.argv[2]
os.makedirs(out, exist_ok=True)
FB = ImageFont.truetype('/usr/share/fonts/truetype/dejavu/DejaVuSans-Bold.ttf', 15)
FS = ImageFont.truetype('/usr/share/fonts/truetype/dejavu/DejaVuSans.ttf', 11)
W, H = 360, 203
only = os.environ.get('ONLY', '')
for man in sys.argv[3:]:
    for line in open(man, encoding='utf-8').read().split('\n'):
        if not line:
            continue
        name, title, sub = (line.split('|') + ['', ''])[:3]
        if only and not name.startswith(only):
            continue
        if name.startswith('rf_'):
            sub = 'efeito ' + sub
        frames = []
        i = 0
        while os.path.exists(f'{src}/{name}_{i:03d}.png'):
            im = Image.open(f'{src}/{name}_{i:03d}.png').convert('RGB')
            im = im.crop((170, 30, 490, 360)).resize((216, 223), Image.LANCZOS) if name.startswith('rf_') else im.resize((W, H), Image.LANCZOS)
            Wd = im.width
            d = ImageDraw.Draw(im, 'RGBA')
            d.rectangle([0, 0, Wd, 38 if sub else 24], fill=(0, 0, 0, 150))
            d.text((8, 3), title, font=FB, fill=(255, 220, 140))
            if sub:
                d.text((8, 22), sub, font=FS, fill=(220, 220, 220))
            frames.append(im)
            i += 2 if i < 0 else 1
        frames = frames[::2] if len(frames) > 24 else frames   # 12 fps → 6 fps no GIF longo
        pal = [f.quantize(colors=(64 if name.startswith("rf_") else 96), method=Image.Quantize.MEDIANCUT, dither=Image.Dither.NONE) for f in frames]
        if not pal:
            print('sem quadros', name)
            continue
        dur = 1000 // 12 * (2 if len(frames) <= 13 else 1)
        pal[0].save(f'{out}/{name}.gif', save_all=True, append_images=pal[1:], duration=167, loop=0, optimize=True)
        print(name, len(frames), os.path.getsize(f'{out}/{name}.gif') // 1024, 'KB')
