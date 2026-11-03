"""PROJETO: emblema no peito da última armadura do Knight (Armadura Suprema / Pesada Suprema, peça 2045).

"Cruz do Juramento Celeste": cruz pattée de prata polida (braços que alargam nas pontas, pontas recortadas),
canal de esmalte azul com cravos de prata, auréola com raios entre os braços e um medalhão no cruzamento com uma
gema azul-gelo que brilha. Tudo com relevo (chanfro iluminado de cima, sombra projetada na armadura).

A frente do peito usa metade da textura e é espelhada no meio do corpo (u = 0 é o centro do peito), então o desenho
é feito inteiro em coordenadas do corpo (x para o lado, z para cima) e só a metade x >= 0 cai na textura.
O mapa x/z -> u/v de cada peça (homem 11212045, mulher 11222045) foi medido nos vértices (tests/UvProbe.gd).

Saída: LaxeLore/assets/parts/emblems/knight_cross_{peça}.png (cor final com alfa, 4x a textura) e _glow.png
(brilho). Aplicado pelo armor_class.gdshader (has_emblem) via class_colors.json "5" -> items -> emblem.
"""
import os
import numpy as np
from PIL import Image, ImageDraw, ImageFilter
from scipy import ndimage

ROOT = os.path.join(os.path.dirname(__file__), "..", "..", "LaxeLore")
OUT = os.path.join(ROOT, "assets", "parts", "emblems")
W, H = 2048, 1024          # 4x a textura 512x256
SS = 2                     # supersample das máscaras

# mapa do corpo para a textura: u = u0 + x*su ; v = v0 + (ztop - z)*sv ; centro da cruz (zc) e tamanho (k)
PARTS = {
    "11212045": dict(u0=0.004, su=0.0355, v0=0.097, ztop=38.1, sv=0.0679, zc=34.4, k=1.0),
    # mulher: o peito tem decote; a cruz vai na placa abaixo dele, que é outra parte da textura (v 0,80-0,96).
    # Medido com uma grade de UV na tela (1 unidade aqui = 20 px da imagem de teste, de frente)
    "11222045": dict(u0=0.0, su=0.019, v0=0.80, ztop=0.0, sv=0.026, zc=-2.75, k=0.98),
}


def to_px(m, x, z):
    u = m["u0"] + x * m["su"]
    v = m["v0"] + (m["ztop"] - z) * m["sv"]
    return u * W * SS, v * H * SS


def mask(m, polys=(), circles=(), w=W, h=H):
    im = Image.new("L", (w * SS, h * SS), 0)
    d = ImageDraw.Draw(im)
    for poly, val in polys:
        d.polygon([to_px(m, x, z) for x, z in poly], fill=val)
    for (x, z, rx, val) in circles:
        # círculo no corpo vira elipse na textura (escalas diferentes em u e v)
        cx, cy = to_px(m, x, z)
        ax = rx * m["su"] * W * SS
        ay = rx * m["sv"] * H * SS
        d.ellipse((cx - ax, cy - ay, cx + ax, cy + ay), fill=val)
    im = im.resize((w, h), Image.LANCZOS)
    return np.asarray(im, dtype=np.float32) / 255.0


SAMPLING = (1.0, 1.0)


def sdf(a):
    """Distância com sinal em unidades do corpo (negativa dentro) de uma máscara suave."""
    inside = a > 0.5
    return ndimage.distance_transform_edt(~inside, sampling=SAMPLING) - ndimage.distance_transform_edt(inside, sampling=SAMPLING)


def arm(cx, cz, ang, length, w0, w1, notch):
    """Braço da cruz pattée: estreito no centro (w0), largo na ponta (w1), ponta recortada em V (notch)."""
    pts = []
    n = 14
    for i in range(n + 1):
        t = i / n
        hw = w0 + (w1 - w0) * t ** 1.8
        pts.append((t * length, hw))
    tip = [(length - notch, 0.0)]
    outline = [(0, -w0)] + [(p[0], -p[1]) for p in pts] + [(length, w1)] + tip[::-1]
    outline = [(0, -w0)] + [(p[0], -p[1]) for p in pts] + tip + [(p[0], p[1]) for p in reversed(pts)] + [(0, w0)]
    ca, sa = np.cos(ang), np.sin(ang)
    return [(cx + a * ca - b * sa, cz + a * sa + b * ca) for a, b in outline]


def paint(code, m):
    k = m["k"]
    zc = m["zc"]
    # ----- formas (coordenadas do corpo)
    arms = [
        arm(0, zc, np.pi / 2, 2.7 * k, 0.34 * k, 1.0 * k, 0.42 * k),    # cima
        arm(0, zc, -np.pi / 2, 3.4 * k, 0.34 * k, 1.05 * k, 0.46 * k),  # baixo (mais longo)
        arm(0, zc, 0.0, 2.6 * k, 0.34 * k, 0.95 * k, 0.40 * k),         # lado
        arm(0, zc, np.pi, 2.6 * k, 0.34 * k, 0.95 * k, 0.40 * k),
    ]
    rays = []
    for a in (np.pi / 4, 3 * np.pi / 4, -np.pi / 4, -3 * np.pi / 4):
        ca, sa = np.cos(a), np.sin(a)
        r0, r1, hw = 0.9 * k, 2.55 * k, 0.2 * k
        px, pz = -sa, ca
        rays.append([(ca * r0 + px * hw, zc + sa * r0 + pz * hw), (ca * r1, zc + sa * r1), (ca * r0 - px * hw, zc + sa * r0 - pz * hw)])

    cross = mask(m, polys=[(p, 255) for p in arms])
    cross_in = mask(m, polys=[(p, 255) for p in arms])  # mesma; o canal sai do sdf
    ray = mask(m, polys=[(p, 255) for p in rays])
    ring_o = mask(m, circles=[(0, zc, 2.05 * k, 255)])
    ring_i = mask(m, circles=[(0, zc, 1.82 * k, 255)])
    ring = np.clip(ring_o - ring_i, 0, 1)
    medal = mask(m, circles=[(0, zc, 0.86 * k, 255)])
    medal_in = mask(m, circles=[(0, zc, 0.66 * k, 255)])
    gem = mask(m, circles=[(0, zc, 0.46 * k, 255)])

    global SAMPLING
    SAMPLING = (1.0 / (m["sv"] * H), 1.0 / (m["su"] * W))
    px_per_unit = m["sv"] * H     # pixels por unidade do corpo (vertical)
    d_cross = sdf(cross)   # em unidades do corpo
    d_ray = sdf(ray)
    yy, xx = np.mgrid[0:H, 0:W].astype(np.float32)

    def bevel_light(d, width):
        """Chanfro: luz vinda de cima (v menor). Usa o gradiente da distância como normal."""
        gy, gx = np.gradient(ndimage.gaussian_filter(d, 1.2))
        nrm = np.sqrt(gx * gx + gy * gy) + 1e-6
        # normal aponta para fora; luz de cima = gradiente apontando para -v
        lit = (-gy / nrm) * 0.8 + (gx / nrm) * 0.2
        band = np.clip(1 + d / width, 0, 1) * (d < 0)
        return lit * band

    rgb = np.zeros((H, W, 3), np.float32)
    alpha = np.zeros((H, W), np.float32)
    glow = np.zeros((H, W), np.float32)

    def over(col, a):
        nonlocal rgb, alpha
        a = np.clip(a, 0, 1)[..., None]
        rgb = rgb * (1 - a) + col * a
        alpha = alpha + (1 - alpha) * a[..., 0]

    # sombra projetada (desce e para fora, desfocada)
    shadow_src = np.clip(cross + ring + ray + medal, 0, 1)
    sh = ndimage.shift(shadow_src, (px_per_unit * 0.16, 0), order=1)
    sh = ndimage.gaussian_filter(sh, px_per_unit * 0.12)
    over(np.array([0.03, 0.05, 0.12]), sh * 0.6)

    # raios entre os braços: esmalte azul, quilha clara, borda de prata
    rl = bevel_light(d_ray, 0.12)
    ray_col = np.stack([0.10 + 0.0 * rl, 0.20 + 0.05 * rl, 0.48 + 0.1 * rl], -1)
    edge_r = np.clip(1 + d_ray / 0.07, 0, 1) * (d_ray < 0)
    ray_col = ray_col * (1 - edge_r[..., None]) + np.array([0.78, 0.82, 0.9]) * edge_r[..., None]
    over(ray_col, ray)

    # auréola: anel de prata com gravação (marcas a cada 15°)
    ang = np.arctan2(-(yy - to_px(m, 0, zc)[1] / SS) / (m["sv"] * H), (xx - to_px(m, 0, zc)[0] / SS) / (m["su"] * W))
    ticks = (np.abs(((ang / (np.pi / 12)) % 1.0) - 0.5) < 0.12).astype(np.float32)
    rd = np.sqrt(((xx - to_px(m, 0, zc)[0] / SS) / (m["su"] * W)) ** 2 + ((yy - to_px(m, 0, zc)[1] / SS) / (m["sv"] * H)) ** 2)
    ring_shade = 0.55 + 0.45 * np.cos((rd - 1.935 * k) / (0.115 * k) * np.pi / 2) ** 2
    ring_col = np.stack([0.72 * ring_shade, 0.76 * ring_shade, 0.84 * ring_shade], -1) * (1 - 0.45 * ticks[..., None])
    over(ring_col, ring)

    # cruz: prata polida com chanfro, filete gravado, canal de esmalte azul com cravos
    lit = bevel_light(d_cross, 0.2)
    base = 0.62 + 0.08 * np.sin(yy * 0.05)               # leve escovado
    silver = np.stack([base, base * 1.03, base * 1.1], -1)
    silver = silver + lit[..., None] * 0.35
    edge = np.clip(1 + d_cross / 0.05, 0, 1) * (d_cross < 0)
    silver = silver * (1 - 0.55 * edge[..., None])        # contorno escuro (recorte)
    engr = np.exp(-((d_cross + 0.2) / 0.03) ** 2)          # filete gravado
    silver = silver * (1 - 0.5 * engr[..., None]) + np.array([1.0, 1.0, 1.0]) * 0.12 * np.exp(-((d_cross + 0.235) / 0.025) ** 2)[..., None]
    chan = np.clip((-d_cross - 0.3) / 0.04, 0, 1)         # canal de esmalte
    enamel_l = 0.75 + 0.25 * np.clip((-d_cross - 0.3) / 0.25, 0, 1)
    enamel = np.stack([0.06 * enamel_l, 0.16 * enamel_l, 0.46 * enamel_l], -1)
    # brilho do esmalte (faixa clara no alto de cada braço)
    enamel = enamel + np.array([0.25, 0.45, 0.7]) * (np.clip(lit, 0, 1) * 0.0 + np.exp(-((-d_cross - 0.36) / 0.05) ** 2) * 0.25)[..., None]
    cross_col = silver * (1 - chan[..., None]) + enamel * chan[..., None]
    over(np.clip(cross_col, 0, 1), cross)
    glow += chan * cross * 0.12

    # cravos de prata ao longo do canal
    studs = []
    for a, L in ((np.pi / 2, 2.7), (-np.pi / 2, 3.4), (0.0, 2.6), (np.pi, 2.6)):
        for t in (0.42, 0.62, 0.8):
            r = t * L * k
            studs.append((np.cos(a) * r, zc + np.sin(a) * r, 0.09 * k, 255))
    st = mask(m, circles=studs)
    dst = sdf(st)
    stl = bevel_light(dst, 0.09)
    over(np.clip(np.stack([0.85 + 0.3 * stl, 0.88 + 0.3 * stl, 0.95 + 0.3 * stl], -1), 0, 1), st)

    # medalhão: aro de prata, fundo azul escuro, gema azul-gelo facetada
    dm = sdf(medal)
    ml = bevel_light(dm, 0.2)
    over(np.clip(np.stack([0.7 + 0.35 * ml, 0.74 + 0.35 * ml, 0.82 + 0.35 * ml], -1), 0, 1), medal)
    over(np.array([0.04, 0.07, 0.18]), medal_in)
    cxp, cyp = to_px(m, 0, zc)[0] / SS, to_px(m, 0, zc)[1] / SS
    gx = (xx - cxp) / (m["su"] * W) / (0.46 * k)
    gz = -(yy - cyp) / (m["sv"] * H) / (0.46 * k)
    gr = np.sqrt(gx * gx + gz * gz)
    facet = np.floor((np.arctan2(gz, gx) / (2 * np.pi) + 0.5) * 8) % 2
    gem_l = 0.55 + 0.35 * (1 - gr) + 0.12 * facet + 0.5 * np.exp(-(((gx + 0.3) ** 2 + (gz - 0.35) ** 2) / 0.04))
    gem_col = np.stack([0.35 * gem_l, 0.72 * gem_l, 1.0 * gem_l], -1)
    over(np.clip(gem_col, 0, 1), gem)
    glow += gem * (0.7 + 0.3 * (1 - gr))
    # halo do brilho em volta da gema
    glow += ndimage.gaussian_filter(gem, px_per_unit * 0.25) * 0.5 * (1 - gem)

    # só a metade da frente (x >= 0) existe na textura: limita a região do peito para não vazar em outras peças
    keep = np.zeros((H, W), np.float32)
    u_max = m["u0"] + 3.4 * m["su"]
    v_min = to_px(m, 0, zc + 3.0 * k)[1] / SS / H - 0.01
    v_max = to_px(m, 0, zc - 3.8 * k)[1] / SS / H + 0.01
    keep[int(v_min * H):int(v_max * H), 0:int(u_max * W)] = 1
    keep = ndimage.gaussian_filter(keep, 3)
    alpha *= keep
    glow = np.clip(glow * keep, 0, 1)

    os.makedirs(OUT, exist_ok=True)
    out = np.dstack([np.clip(rgb, 0, 1), alpha[..., None]])
    Image.fromarray((out * 255).astype(np.uint8), "RGBA").save(os.path.join(OUT, f"knight_cross_{code}.png"))
    Image.fromarray((glow * 255).astype(np.uint8), "L").save(os.path.join(OUT, f"knight_cross_{code}_glow.png"))
    print("ok", code)


if __name__ == "__main__":
    for code, m in PARTS.items():
        paint(code, m)
