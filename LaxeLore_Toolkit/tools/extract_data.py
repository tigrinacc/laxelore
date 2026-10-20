#!/usr/bin/env python3
"""
extract_data — dumps the LaxeLore / PT2 game data tables to JSON.

  extract_data.py GAME_ROOT OUT_DIR

Formats (reverse-engineered):

  *.PDA / *.pda "table packs" (PristonParam, ClientRes, SkillEffect):
      u8 version (1) | u32 tableCount | tables...
      table: char name[256] | u32 ? (checksum/schema) | u8 0 | rows of fixed size
      Row size is NOT stored (the exe knows each schema); it is inferred here
      as the size where every row starts with an increasing u32 id.
      Strings inside rows are fixed-size CP949 (Korean) fields padded with
      0xCD (MSVC debug fill) — the original tool wrote uninitialised memory.

  StringRes.pda: u32 count | count x (u32 id, u32 len, char[len] CP949)
  StringRes.xml: Excel 2003 XML spreadsheet
  *.ISD: u32 count? then records (u32 id, u16 len, char[len]) — see read_isd
  map .MON / .PCC: see map2gltf.py

Known table decoders: USEREXPERIENCE (64-bit EXP!), MOBEXPERIENCE, MONSTER_S
(id + Korean name), ITEM_S / Skill_S / QUEST (id + strings). Everything else
is exported with raw row hex + every readable string, ready for further RE.
"""
import json
import os
import re
import struct
import sys
import xml.etree.ElementTree as ET

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)


def cp949(b):
    return b.split(b"\0")[0].replace(b"\xcd", b"").decode("cp949", "replace").strip()


# ----------------------------------------------------------------------------- PDA
def pda_tables(path):
    b = open(path, "rb").read()
    count = struct.unpack_from("<I", b, 1)[0]
    cands = []
    for m in re.finditer(rb"[A-Za-z][A-Za-z0-9_ ]{1,40}\x00", b):
        s = m.start()
        nm = m.group()[:-1]
        if s + 261 <= len(b) and b[s:s + 256][len(nm):].strip(b"\x00") == b"":
            cands.append((s, nm.decode()))
    tables = []
    for i, (s, nm) in enumerate(cands):
        e = cands[i + 1][0] if i + 1 < len(cands) else len(b)
        tables.append((nm, b[s + 256:e]))
    return count, tables


def guess_row_size(data):
    # Header u32 = (rowCount << 8) | columnCount — use it when it fits.
    rows = struct.unpack_from("<I", data)[0] >> 8
    if rows and len(data) > 5 and (len(data) - 5) % rows == 0:
        return 5, (len(data) - 5) // rows
    best = None
    for h in (5, 4):
        body = data[h:]
        for r in range(4, min(len(body), 8192) + 1):
            if len(body) % r:
                continue
            n = len(body) // r
            if n < 2:
                continue
            ids = [struct.unpack_from("<I", body, k * r)[0] for k in range(n)]
            inc = sum(1 for a, c in zip(ids, ids[1:]) if c > a) / (n - 1)
            key = (inc, n)
            if inc >= 0.99 and (best is None or key > best[0]):
                best = (key, h, r)
    if best:
        return best[1], best[2]
    return 5, None


STR_RE = re.compile(rb"(?:[\x20-\x7e]|[\xa1-\xfe][\xa1-\xfe]){2,}")


def row_strings(row):
    out = []
    for m in STR_RE.finditer(row):
        s = m.group().decode("cp949", "replace").strip()
        if len(s) >= 2 and not set(s) <= set("Í"):
            out.append({"offset": m.start(), "text": s})
    return out


def decode_known(name, row):
    if name == "USEREXPERIENCE" and len(row) >= 28:
        idx, level, _, tot_lo, tot_hi, nxt_lo, nxt_hi = struct.unpack_from("<7I", row)
        return {"level": level, "total_exp": tot_lo | (tot_hi << 32), "exp_to_next": nxt_lo | (nxt_hi << 32)}
    if name == "MOBEXPERIENCE" and len(row) >= 20:
        v = struct.unpack_from("<2I6H", row)
        return {"index": v[0], "level": v[1], "u16_fields": list(v[2:])}
    if name == "MONSTER_S" and len(row) >= 60:
        mid = struct.unpack_from("<I", row)[0]
        return {"monster_id": mid, "name_kr": cp949(row[14:35]),
                "u8_after_name": list(row[35:47]), "u16_stats?": list(struct.unpack_from("<6H", row, 50))}
    return None


def export_pda(path, out_dir):
    count, tables = pda_tables(path)
    base = os.path.splitext(os.path.basename(path))[0]
    summary = {"file": os.path.basename(path), "declared_tables": count, "found_tables": len(tables), "tables": {}}
    for name, data in tables:
        h, r = guess_row_size(data)
        rows = []
        if r:
            body = data[h:]
            for k in range(len(body) // r):
                row = body[k * r:(k + 1) * r]
                item = {"id": struct.unpack_from("<I", row)[0], "strings": row_strings(row), "hex": row.hex()}
                known = decode_known(name, row)
                if known:
                    item["decoded"] = known
                rows.append(item)
        summary["tables"][name] = {"bytes": len(data), "header_u32": struct.unpack_from("<I", data)[0],
                                   "row_size": r, "rows": len(rows)}
        json.dump({"table": name, "row_size": r, "header_bytes": h, "rows": rows},
                  open(os.path.join(out_dir, f"{base}__{name}.json"), "w"), ensure_ascii=False, indent=1)
    return summary


# ----------------------------------------------------------------------------- strings
def read_counted_strings(path):
    b = open(path, "rb").read()
    n = struct.unpack_from("<I", b, 0)[0]
    o, out = 4, {}
    for _ in range(n):
        if o + 8 > len(b):
            break
        sid, ln = struct.unpack_from("<II", b, o)
        o += 8
        out[sid] = b[o:o + ln].split(b"\0")[0].decode("cp949", "replace")
        o += ln
    return out


def read_isd(path):
    """StringRes_*.ISD: tries <u32 id><u16 len><bytes> records (len incl. NUL)."""
    b = open(path, "rb").read()
    for start in (0, 4):
        o, out, ok = start, {}, True
        while o + 6 <= len(b):
            sid, ln = struct.unpack_from("<IH", b, o)
            if ln == 0 or o + 6 + ln > len(b):
                ok = False
                break
            out[sid] = b[o + 6:o + 6 + ln].split(b"\0")[0].decode("cp949", "replace")
            o += 6 + ln
        if ok and len(out) > 10:
            return out
    return {}


def read_excel_xml(path):
    ns = {"ss": "urn:schemas-microsoft-com:office:spreadsheet"}
    root = ET.parse(path).getroot()
    sheets = {}
    for ws in root.findall("ss:Worksheet", ns):
        rows = []
        for row in ws.findall(".//ss:Row", ns):
            cells = []
            for c in row.findall("ss:Cell", ns):
                d = c.find("ss:Data", ns)
                cells.append(d.text if d is not None else None)
            rows.append(cells)
        sheets[ws.get("{urn:schemas-microsoft-com:office:spreadsheet}Name")] = rows
    return sheets


# ----------------------------------------------------------------------------- main
def main():
    root, out = sys.argv[1], sys.argv[2]
    res = os.path.join(root, "resource")
    os.makedirs(out, exist_ok=True)
    summary = {}
    sysd = os.path.join(res, "system")
    for f in sorted(os.listdir(sysd)):
        low = f.lower()
        p = os.path.join(sysd, f)
        try:
            if low in ("pristonparam_eng.pda", "pristonparam.pda", "clientres_eng.pda", "clientres.pda", "skilleffect.pda"):
                summary[f] = export_pda(p, out)
            elif low == "stringres.pda":
                d = read_counted_strings(p)
                json.dump(d, open(os.path.join(out, "StringRes_pda.json"), "w"), ensure_ascii=False, indent=1)
                summary[f] = {"strings": len(d)}
        except Exception as e:
            summary[f] = {"error": f"{type(e).__name__}: {e}"}
    ui = os.path.join(res, "UI")
    for f in sorted(os.listdir(ui)):
        p = os.path.join(ui, f)
        try:
            if f.lower().endswith(".isd"):
                d = read_isd(p)
                json.dump(d, open(os.path.join(out, f + ".json"), "w"), ensure_ascii=False, indent=1)
                summary[f] = {"strings": len(d)}
            elif f.lower() == "stringres.xml":
                d = read_excel_xml(p)
                json.dump(d, open(os.path.join(out, "StringRes_xml.json"), "w"), ensure_ascii=False, indent=1)
                summary[f] = {"sheets": {k: len(v) for k, v in d.items()}}
        except Exception as e:
            summary[f] = {"error": f"{type(e).__name__}: {e}"}
    # maps
    from map2gltf import read_mon, read_pcc, read_qmo
    mapd = os.path.join(res, "map")
    for m in sorted(os.listdir(mapd)):
        md = os.path.join(mapd, m)
        if not os.path.isdir(md):
            continue
        info = {}
        for f in os.listdir(md):
            p = os.path.join(md, f)
            low = f.lower()
            try:
                if low.endswith(".mon"):
                    info["monster_spawns"] = read_mon(p)
                elif low.endswith(".pcc"):
                    pc = read_pcc(p)
                    info["grid"] = {"map_id": pc["map_id"], "size_units": pc["size"], "cell_units": pc["cell"],
                                    "cells": pc["grid"], "walkable_cells": int((pc["walkable"] > 0).sum())}
                    info["npcs"] = pc["npcs"]
                elif low.endswith(".qmo"):
                    q = read_qmo(p)
                    info["object_count"] = len(q)
                    info["objects"] = [{"model": o["model"], "pos": [round(v, 2) for v in o["pos"]],
                                        "matrix": [round(v, 5) for v in o["matrix"].reshape(-1)]} for o in q]
            except Exception as e:
                info.setdefault("errors", []).append(f"{f}: {e}")
        json.dump(info, open(os.path.join(out, f"map_{m}.json"), "w"), ensure_ascii=False, indent=1)
        summary[f"map/{m}"] = {k: (len(v) if isinstance(v, list) else v) for k, v in info.items()}
    json.dump(summary, open(os.path.join(out, "_summary.json"), "w"), ensure_ascii=False, indent=1)
    print(json.dumps(summary, ensure_ascii=False, indent=1)[:4000])


if __name__ == "__main__":
    main()
