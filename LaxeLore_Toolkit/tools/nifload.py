"""Load any LaxeLore/PT2 .nif or .kf with PyFFI (handles the custom 90.0.0.4 version)."""
import io, os, sys
# PyFFI (patched copy shipped in ../vendor, or PYFFI_PATH)
_HERE = os.path.dirname(os.path.abspath(__file__))
for _p in (os.environ.get("PYFFI_PATH"), os.path.join(_HERE, "..", "vendor"), os.path.join(_HERE, "vendor")):
    if _p and os.path.isdir(os.path.join(_p, "pyffi")) and _p not in sys.path:
        sys.path.insert(0, _p)
        break
import warnings; warnings.filterwarnings("ignore")
from pyffi.formats.nif import NifFormat  # noqa: E402

TRIGLOW_VERSION = b"\x04\x00\x00\x5a"   # 90.0.0.4 — PT2's custom tag for 20.0.0.4 layout
STD_VERSION     = b"\x04\x00\x00\x14"   # 20.0.0.4


def load_nif(path):
    b = bytearray(open(path, "rb").read())
    nl = b.find(b"\n")
    custom = b[nl + 1:nl + 5] == TRIGLOW_VERSION
    if custom:
        b[nl - 8:nl] = b"20.0.0.4"
        b[nl + 1:nl + 5] = STD_VERSION
    data = NifFormat.Data()
    data.read(io.BytesIO(bytes(b)))
    data.triglow_custom = custom
    return data
