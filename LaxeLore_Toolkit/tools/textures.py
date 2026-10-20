"""
Texture decoding for LaxeLore / Priston Tale 2.

PT2 stores most textures as tiny .nif files whose single block is
NiPixelData (DXT1 in practice), plus some loose .dds/.tga/.bmp files.
decode_pixel_data() turns mip level 0 of a NiPixelData into a PIL image.
"""
import io
import struct

from PIL import Image

# nif.xml PixelFormat
FMT_RGB, FMT_RGBA, FMT_PAL, FMT_PALA, FMT_DXT1, FMT_DXT3, FMT_DXT5 = 0, 1, 2, 3, 4, 5, 6
_FOURCC = {FMT_DXT1: b"DXT1", FMT_DXT3: b"DXT3", FMT_DXT5: b"DXT5"}
_BLOCK = {FMT_DXT1: 8, FMT_DXT3: 16, FMT_DXT5: 16}


def _dds_header(w, h, fourcc, linear_size):
    # Minimal DDS header (124 bytes + magic) so Pillow can decode BCn data.
    DDSD = 0x1 | 0x2 | 0x4 | 0x1000 | 0x80000
    pf = struct.pack("<II4sIIIII", 32, 0x4, fourcc, 0, 0, 0, 0, 0)
    hdr = struct.pack("<IIIIIII", 124, DDSD, h, w, linear_size, 0, 1) + b"\0" * 44 + pf
    hdr += struct.pack("<IIIII", 0x1000, 0, 0, 0, 0)
    return b"DDS " + hdr


def decode_pixel_data(px):
    """NiPixelData (PyFFI block) -> PIL.Image (RGBA), mip level 0."""
    fmt = int(px.pixel_format)
    m0 = px.mipmaps[0]
    w, h = int(m0.width), int(m0.height)
    raw = bytes(bytearray(px.pixel_data[0]))
    start = int(m0.offset)

    if fmt in _FOURCC:
        size = max(1, (w + 3) // 4) * max(1, (h + 3) // 4) * _BLOCK[fmt]
        dds = _dds_header(w, h, _FOURCC[fmt], size) + raw[start:start + size]
        return Image.open(io.BytesIO(dds)).convert("RGBA")
    if fmt == FMT_RGB:
        return Image.frombytes("RGB", (w, h), raw[start:start + w * h * 3]).convert("RGBA")
    if fmt == FMT_RGBA:
        return Image.frombytes("RGBA", (w, h), raw[start:start + w * h * 4])
    if fmt in (FMT_PAL, FMT_PALA):
        pal = px.palette
        colors = [(int(c.r), int(c.g), int(c.b), int(c.a)) for c in pal.palette]
        idx = raw[start:start + w * h]
        img = Image.new("RGBA", (w, h))
        img.putdata([colors[i] if i < len(colors) else (0, 0, 0, 255) for i in idx])
        return img
    raise ValueError(f"Unsupported NiPixelData format {fmt}")


def has_alpha(img):
    if img.mode != "RGBA":
        return False
    lo, hi = img.getchannel("A").getextrema()
    return lo < 250
