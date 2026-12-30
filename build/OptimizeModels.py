"""Reproducible ONNX weight-storage optimizer for SingTune.
Requires only Python 3.10+ and NumPy (zero extra protobuf/onnx dependencies).

Usage:
    python build/OptimizeModels.py <upstream_models_dir> <output_models_dir>

Transformations (standard ONNX opsets, constant-folded on session init):
  - vocals.onnx: FP32 multidimensional weights >= 4 KB -> FP16 + Cast(to=FLOAT)
  - camp.onnx:   FP32 multidimensional weights >= 4 KB -> FP16 + Cast(to=FLOAT) (1D BN params stay FP32)
  - yamnet.onnx: FP32 multidimensional weights >= 4 KB -> FP16 + Cast(to=FLOAT)
  - duet.onnx:   Prune output mask heads >= 8,269 Hz (bands 52..61, keeping 0..51 / 384 bins -> [400, 1536])
                 + group-64 symmetric INT8 DequantizeLinear(axis=0, FP32 scale) -> Reshape
  - ec8.onnx, swift.onnx: copied verbatim
"""
import hashlib
import shutil
import sys
from pathlib import Path
import numpy as np


def _enc_varint(v: int) -> bytes:
    if v < 0:
        v &= (1 << 64) - 1
    out = bytearray()
    while True:
        b = v & 0x7F
        v >>= 7
        if v:
            out.append(b | 0x80)
        else:
            out.append(b)
            return bytes(out)


def _enc_bytes(fn: int, payload: bytes) -> bytes:
    return _enc_varint((fn << 3) | 2) + _enc_varint(len(payload)) + payload


def _enc_str(fn: int, s: str) -> bytes:
    return _enc_bytes(fn, s.encode("utf-8"))


def _enc_int(fn: int, v: int) -> bytes:
    return _enc_varint((fn << 3) | 0) + _enc_varint(v)


def _dec_varint(buf: bytes, pos: int):
    res = 0
    shift = 0
    while True:
        b = buf[pos]
        pos += 1
        res |= (b & 0x7F) << shift
        if not (b & 0x80):
            return res, pos
        shift += 7


def _iter_fields(buf: bytes, start: int, end: int):
    pos = start
    while pos < end:
        fstart = pos
        tag, pos = _dec_varint(buf, pos)
        fn, wt = tag >> 3, tag & 7
        if wt == 0:
            v, pos = _dec_varint(buf, pos)
            yield fn, wt, buf[fstart:pos], v
        elif wt == 1:
            v = buf[pos:pos + 8]
            pos += 8
            yield fn, wt, buf[fstart:pos], v
        elif wt == 2:
            ln, pos = _dec_varint(buf, pos)
            v = (pos, pos + ln)
            pos += ln
            yield fn, wt, buf[fstart:pos], v
        elif wt == 5:
            v = buf[pos:pos + 4]
            pos += 4
            yield fn, wt, buf[fstart:pos], v
        else:
            raise ValueError(f"Unsupported protobuf wire type {wt} at {fstart}")


def _make_tensor(name: str, arr: np.ndarray) -> bytes:
    dt_map = {
        np.dtype("float32"): 1,
        np.dtype("uint8"): 2,
        np.dtype("int8"): 3,
        np.dtype("int32"): 6,
        np.dtype("int64"): 7,
        np.dtype("float16"): 10,
    }
    parts = [_enc_int(1, int(d)) for d in arr.shape]
    parts.append(_enc_int(2, dt_map[arr.dtype]))
    parts.append(_enc_str(8, name))
    parts.append(_enc_bytes(9, np.ascontiguousarray(arr).tobytes()))
    return b"".join(parts)


def _make_attr_int(name: str, val: int) -> bytes:
    return _enc_str(1, name) + _enc_int(3, val) + _enc_int(20, 2)


def _make_node(op_type: str, inputs: list[str], outputs: list[str], name: str = "", attrs=()) -> bytes:
    parts = [_enc_str(1, x) for x in inputs] + [_enc_str(2, y) for y in outputs]
    if name:
        parts.append(_enc_str(3, name))
    parts.append(_enc_str(4, op_type))
    parts.extend(_enc_bytes(5, a) for a in attrs)
    return b"".join(parts)


def _parse_tensor(buf: bytes, start: int, end: int):
    dims = []
    dtype = 0
    name = ""
    raw_span = None
    float_spans = []
    for fn, wt, _, val in _iter_fields(buf, start, end):
        if fn == 1 and wt == 0:
            dims.append(val)
        elif fn == 1 and wt == 2:
            p = val[0]
            while p < val[1]:
                v, p = _dec_varint(buf, p)
                dims.append(v)
        elif fn == 2 and wt == 0:
            dtype = val
        elif fn == 8 and wt == 2:
            name = buf[val[0]:val[1]].decode("utf-8")
        elif fn == 9 and wt == 2:
            raw_span = val
        elif fn == 4 and wt == 2:
            float_spans.append(val)
        elif fn == 4 and wt == 5:
            float_spans.append((val, None))
    if raw_span is not None:
        raw = buf[raw_span[0]:raw_span[1]]
    elif float_spans:
        raw = b"".join(buf[s[0]:s[1]] if isinstance(s[0], int) else s[0] for s in float_spans)
    else:
        raw = b""
    return name, dtype, dims, raw


def _parse_node(buf: bytes, start: int, end: int):
    ins, outs, op, name = [], [], "", ""
    for fn, wt, _, val in _iter_fields(buf, start, end):
        if fn == 1 and wt == 2:
            ins.append(buf[val[0]:val[1]].decode("utf-8"))
        elif fn == 2 and wt == 2:
            outs.append(buf[val[0]:val[1]].decode("utf-8"))
        elif fn == 3 and wt == 2:
            name = buf[val[0]:val[1]].decode("utf-8")
        elif fn == 4 and wt == 2:
            op = buf[val[0]:val[1]].decode("utf-8")
    return op, name, ins, outs


def _transform_graph(model_bytes: bytes, edit_fn) -> bytes:
    out = bytearray()
    for fn, wt, raw_f, val in _iter_fields(model_bytes, 0, len(model_bytes)):
        if fn == 7 and wt == 2:
            out.extend(_enc_bytes(7, edit_fn(model_bytes[val[0]:val[1]])))
        else:
            out.extend(raw_f)
    return bytes(out)


def convert_fp16(src: Path, dst: Path, min_bytes: int = 4096, min_ndim: int = 2):
    raw = src.read_bytes()

    def edit(gbuf: bytes) -> bytes:
        casts, nodes, inits, other = [], [], [], []
        for fn, wt, raw_f, val in _iter_fields(gbuf, 0, len(gbuf)):
            if fn == 1 and wt == 2:
                nodes.append(raw_f)
            elif fn == 5 and wt == 2:
                name, dtype, dims, rbytes = _parse_tensor(gbuf, val[0], val[1])
                if dtype == 1 and len(rbytes) >= min_bytes and len(dims) >= min_ndim:
                    arr = np.frombuffer(rbytes, dtype=np.float32).reshape(dims)
                    hname = name + "_half"
                    inits.append(_enc_bytes(5, _make_tensor(hname, arr.astype(np.float16))))
                    casts.append(_enc_bytes(1, _make_node(
                        "Cast", [hname], [name], name=f"Cast_{hname}", attrs=[_make_attr_int("to", 1)]
                    )))
                else:
                    inits.append(raw_f)
            else:
                other.append(raw_f)
        return b"".join(casts + nodes + inits + other)

    dst.write_bytes(_transform_graph(raw, edit))


def _rewrite_output_dim1(vi_bytes: bytes, new_dim1: int) -> bytes:
    def edit_shape(sbuf: bytes) -> bytes:
        out = bytearray()
        idx = 0
        for fn, wt, raw_f, val in _iter_fields(sbuf, 0, len(sbuf)):
            if fn == 1 and wt == 2:
                out.extend(_enc_bytes(1, _enc_int(1, new_dim1)) if idx == 1 else raw_f)
                idx += 1
            else:
                out.extend(raw_f)
        return bytes(out)

    def edit_tt(tbuf: bytes) -> bytes:
        out = bytearray()
        for fn, wt, raw_f, val in _iter_fields(tbuf, 0, len(tbuf)):
            out.extend(_enc_bytes(2, edit_shape(tbuf[val[0]:val[1]])) if fn == 2 and wt == 2 else raw_f)
        return bytes(out)

    def edit_type(tbuf: bytes) -> bytes:
        out = bytearray()
        for fn, wt, raw_f, val in _iter_fields(tbuf, 0, len(tbuf)):
            out.extend(_enc_bytes(1, edit_tt(tbuf[val[0]:val[1]])) if fn == 1 and wt == 2 else raw_f)
        return bytes(out)

    out = bytearray()
    for fn, wt, raw_f, val in _iter_fields(vi_bytes, 0, len(vi_bytes)):
        out.extend(_enc_bytes(2, edit_type(vi_bytes[val[0]:val[1]])) if fn == 2 and wt == 2 else raw_f)
    return bytes(out)


def _trim_concat_inputs(node_bytes: bytes, keep_n: int) -> bytes:
    out = bytearray()
    idx = 0
    for fn, wt, raw_f, _ in _iter_fields(node_bytes, 0, len(node_bytes)):
        if fn == 1 and wt == 2:
            if idx < keep_n:
                out.extend(raw_f)
            idx += 1
        else:
            out.extend(raw_f)
    return bytes(out)


def optimize_duet(src: Path, dst: Path, keep_bands: int = 52, out_bins: int = 384, group: int = 64):
    raw = src.read_bytes()

    def edit(gbuf: bytes) -> bytes:
        nodes, inits, other = [], [], []
        for fn, wt, raw_f, val in _iter_fields(gbuf, 0, len(gbuf)):
            if fn == 1 and wt == 2:
                nb = gbuf[val[0]:val[1]]
                op, name, ins, outs = _parse_node(gbuf, val[0], val[1])
                if op == "Concat" and name in ("/male/Concat", "/female/Concat"):
                    nb = _trim_concat_inputs(nb, keep_bands)
                    ins = ins[:keep_bands]
                nodes.append((nb, op, name, ins, outs))
            elif fn == 5 and wt == 2:
                name, dtype, dims, rbytes = _parse_tensor(gbuf, val[0], val[1])
                inits.append((raw_f, name, dtype, dims, rbytes))
            elif fn == 12 and wt == 2:
                other.append(_enc_bytes(12, _rewrite_output_dim1(gbuf[val[0]:val[1]], out_bins * 4)))
            else:
                other.append(raw_f)

        prod = {o: i for i, (_, _, _, _, outs) in enumerate(nodes) for o in outs}
        needed_nodes, needed_tensors = set(), {"male", "female"}
        stack = ["male", "female"]
        while stack:
            t = stack.pop()
            if t in prod:
                ni = prod[t]
                if ni not in needed_nodes:
                    needed_nodes.add(ni)
                    for inp in nodes[ni][3]:
                        if inp:
                            needed_tensors.add(inp)
                            stack.append(inp)

        kept_nodes = [nodes[i] for i in range(len(nodes)) if i in needed_nodes]
        kept_inits = [x for x in inits if x[1] in needed_tensors]
        init_map = {x[1]: x for x in kept_inits}

        replace_cast = {}
        replaced_inits = set()
        for idx, (_, op, _, ins, outs) in enumerate(kept_nodes):
            if op == "Cast" and len(ins) == 1 and ins[0] in init_map:
                _, iname, dtype, dims, rbytes = init_map[ins[0]]
                if dtype == 10 and len(rbytes) >= 4096 and len(dims) >= 2 and int(np.prod(dims)) % group == 0:
                    replace_cast[idx] = (iname, outs[0], dims, rbytes)
                    replaced_inits.add(iname)

        out_nodes = []
        out_inits = [x[0] for x in kept_inits if x[1] not in replaced_inits]
        for idx, (nb, _, _, _, _) in enumerate(kept_nodes):
            if idx in replace_cast:
                _, out_name, dims, rbytes = replace_cast[idx]
                arr = np.frombuffer(rbytes, dtype=np.float16).astype(np.float32)
                g = arr.reshape(-1, group)
                mx = np.max(np.abs(g), axis=1)
                sc = np.where(mx > 1e-12, mx / 127.0, 1.0).astype(np.float32)
                q = np.clip(np.round(g / sc[:, None]), -127, 127).astype(np.int8)
                zp = np.zeros((g.shape[0],), dtype=np.int8)
                shp = np.array(dims, dtype=np.int64)
                qn, sn, zn, shn = f"{out_name}_q8", f"{out_name}_sc", f"{out_name}_zp", f"{out_name}_shp"
                dq = f"{out_name}_dq"
                out_inits.extend([
                    _enc_bytes(5, _make_tensor(qn, q)),
                    _enc_bytes(5, _make_tensor(sn, sc)),
                    _enc_bytes(5, _make_tensor(zn, zp)),
                    _enc_bytes(5, _make_tensor(shn, shp)),
                ])
                out_nodes.append(_enc_bytes(1, _make_node(
                    "DequantizeLinear", [qn, sn, zn], [dq], attrs=[_make_attr_int("axis", 0)]
                )))
                out_nodes.append(_enc_bytes(1, _make_node("Reshape", [dq, shn], [out_name])))
            else:
                out_nodes.append(_enc_bytes(1, nb))
        return b"".join(out_nodes + out_inits + other)

    dst.write_bytes(_transform_graph(raw, edit))


def main():
    if len(sys.argv) != 3:
        raise SystemExit("Usage: python build/OptimizeModels.py <upstream_models_dir> <output_models_dir>")
    src, dst = Path(sys.argv[1]), Path(sys.argv[2])
    dst.mkdir(parents=True, exist_ok=True)
    for name in ("vocals.onnx", "camp.onnx", "yamnet.onnx"):
        convert_fp16(src / name, dst / name)
    optimize_duet(src / "duet.onnx", dst / "duet.onnx")
    for name in ("ec8.onnx", "swift.onnx"):
        shutil.copy2(src / name, dst / name)
    for p in sorted(dst.glob("*.onnx")):
        h = hashlib.sha256(p.read_bytes()).hexdigest().upper()
        print(f"{p.name:12s} {p.stat().st_size:12,d}  {h}")


if __name__ == "__main__":
    main()
