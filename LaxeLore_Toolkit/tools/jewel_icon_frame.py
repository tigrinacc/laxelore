"""PROJETO: ícones das joias dos chefes no estilo dos ícones originais (64x64): fundo preto com um leve brilho no
centro, moldura clara chanfrada de 2 px a 1 px da borda (mais clara em cima e à esquerda) e a joia por cima.

Os ícones com fundo transparente (arte do usuário recortada) ficam em art/boss_jewels/; a saída vai para
LaxeLore/assets/icons/.

    python3 tools/jewel_icon_frame.py art/boss_jewels ../LaxeLore/assets/icons
"""
import sys, os, math
from PIL import Image

def frame(src):
    W = 64
    bg = Image.new("RGBA", (W, W), (0, 0, 0, 255))
    px = bg.load()
    for y in range(W):
        for x in range(W):
            d = math.hypot(x - 31.5, y - 31.5) / 45.0
            v = int(max(0, 26 * (1 - d)))           # brilho fraco no centro
            px[x, y] = (v, v + 1, v, 255)
    # moldura: linhas 1 e 2 (a de dentro mais clara), clara em cima/esquerda, escura embaixo/direita
    for i, (hi, lo) in ((1, (150, 70)), (2, (225, 105))):
        for t in range(i, W - i):
            px[t, i] = (hi, hi + 1, hi, 255)
            px[i, t] = (hi, hi + 1, hi, 255)
            px[t, W - 1 - i] = (lo, lo + 1, lo, 255)
            px[W - 1 - i, t] = (lo, lo + 1, lo, 255)
    for i in (3,):
        for t in range(i, W - i):
            px[t, i] = px[i, t] = px[t, W - 1 - i] = px[W - 1 - i, t] = (0, 0, 0, 255)
    art = src.convert("RGBA")
    bbox = art.getchannel("A").getbbox()
    if bbox:
        art = art.crop(bbox)
    inner = W - 10                                  # 5 px de margem para a moldura
    k = min(inner / art.width, inner / art.height)
    art = art.resize((max(1, round(art.width * k)), max(1, round(art.height * k))), Image.LANCZOS)
    bg.alpha_composite(art, ((W - art.width) // 2, (W - art.height) // 2))
    return bg

if __name__ == "__main__":
    src_dir, out_dir = sys.argv[1], sys.argv[2]
    for f in sorted(os.listdir(src_dir)):
        if f.endswith(".png"):
            frame(Image.open(os.path.join(src_dir, f))).convert("RGB").save(os.path.join(out_dir, f))
            print(f)
