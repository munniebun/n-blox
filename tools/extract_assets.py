import html
import os
import re
import struct
import subprocess
import sys
import wave
import zlib

FIRST_DEPTH = 602

u16 = lambda b, o: struct.unpack_from("<H", b, o)[0]
s16 = lambda b, o: struct.unpack_from("<h", b, o)[0]
u32 = lambda b, o: struct.unpack_from("<I", b, o)[0]


class Bits:
    def __init__(self, b, o):
        self.b, self.p = b, o * 8

    def u(self, n):
        v = 0
        for _ in range(n):
            v = (v << 1) | ((self.b[self.p >> 3] >> (7 - (self.p & 7))) & 1)
            self.p += 1
        return v

    def s(self, n):
        v = self.u(n)
        return v - (1 << n) if n and v >> (n - 1) else v

    def end(self):
        return (self.p + 7) >> 3


def cstr(b, o):
    e = b.index(0, o)
    return b[o:e].decode("utf-8"), e + 1


def rect(b, o):
    r = Bits(b, o)
    n = r.u(5)
    return [r.s(n) for _ in range(4)], r.end()


def matrix(b, o):
    r = Bits(b, o)
    a = d = 1.0
    k0 = k1 = 0.0
    if r.u(1):
        n = r.u(5)
        a, d = r.s(n) / 65536, r.s(n) / 65536
    if r.u(1):
        n = r.u(5)
        k0, k1 = r.s(n) / 65536, r.s(n) / 65536
    n = r.u(5)
    return (a, k0, k1, d, r.s(n), r.s(n)), r.end()


def cxform(b, o):
    r = Bits(b, o)
    has_add, has_mul, n = r.u(1), r.u(1), r.u(4)
    mul = [r.s(n) for _ in range(4)] if has_mul else [256] * 4
    add = [r.s(n) for _ in range(4)] if has_add else [0] * 4
    return tuple(mul + add), r.end()


ID_M = (1.0, 0.0, 0.0, 1.0, 0, 0)
ID_C = (256,) * 4 + (0,) * 4


def fills(b, o, size=4):
    n = b[o]
    o += 1
    if n == 255:
        n = u16(b, o)
        o += 2
    out = []
    for _ in range(n):
        if b[o] == 0x10:
            (a, k0, _, _, tx, ty), o = matrix(b, o + 1)
            ends = [tx - 16384 * a, ty - 16384 * k0, tx + 16384 * a, ty + 16384 * k0]
            stops = [f"{b[q]}:{b[q + 1:q + 4].hex()}" for q in range(o + 1, o + 1 + b[o] * size, size)]
            out.append(",".join([num(v) for v in ends] + stops))
            o += 1 + b[o] * size
            continue
        if b[o] != 0:
            raise ValueError(f"unsupported fill type {b[o]:#x}")
        out.append(b[o + 1:o + 4].hex() if size == 4 or b[o + 4] else None)
        o += size
    return out, o


def lines(b, o, size=5):
    n = b[o]
    o += 1
    out = []
    for _ in range(n):
        out.append((u16(b, o), b[o + 2:o + 5].hex()))
        o += size
    return out, o


def chain(edges):
    pending = list(edges)
    runs = []
    while pending:
        run = [pending.pop(0)]
        while run[-1][2] != run[0][0]:
            for i, e in enumerate(pending):
                if e[0] == run[-1][2]:
                    run.append(pending.pop(i))
                    break
            else:
                break
        runs.append(run)
    return runs


def path(runs):
    out = []
    for run in runs:
        out.append(f"M{run[0][0][0]},{run[0][0][1]}")
        for _, c, e in run:
            out.append(f"L{e[0]},{e[1]}" if c is None else f"Q{c[0]},{c[1]},{e[0]},{e[1]}")
    return " ".join(out)


def shape_records(b, o, fs, ls, alpha=False):
    out = []
    r = Bits(b, o)
    nf, nl = r.u(4), r.u(4)
    x = y = f0 = f1 = ln = 0
    fe, le = {}, {}

    def flush():
        for k in sorted(fe):
            if fs and fs[k - 1] is None:
                continue
            out.append(("F", fs[k - 1] if fs else "-", path(chain(fe[k]))))
        for k in sorted(le):
            out.append(("L", ls[k - 1][0], ls[k - 1][1], path(chain(le[k]))))
        fe.clear()
        le.clear()

    def edge(a, c, e):
        if a == e and c is None:
            return
        if f1:
            fe.setdefault(f1, []).append((a, c, e))
        if f0:
            fe.setdefault(f0, []).append((e, c, a))
        if ln:
            le.setdefault(ln, []).append((a, c, e))

    while True:
        if r.u(1) == 0:
            fl = r.u(5)
            if fl == 0:
                break
            if fl & 1:
                n = r.u(5)
                x, y = r.s(n), r.s(n)
            if fl & 2:
                f0 = r.u(nf)
            if fl & 4:
                f1 = r.u(nf)
            if fl & 8:
                ln = r.u(nl)
            if fl & 16:
                flush()
                if alpha:
                    raise ValueError("style changes in alpha shapes are not used by this game")
                fs, q = fills(b, r.end())
                ls, q = lines(b, q)
                r = Bits(b, q)
                nf, nl = r.u(4), r.u(4)
            continue
        straight = r.u(1)
        n = r.u(4) + 2
        a = (x, y)
        if straight:
            if r.u(1):
                x += r.s(n)
                y += r.s(n)
            elif r.u(1):
                y += r.s(n)
            else:
                x += r.s(n)
            edge(a, None, (x, y))
        else:
            c = (x + r.s(n), y + r.s(n))
            x, y = c[0] + r.s(n), c[1] + r.s(n)
            edge(a, c, (x, y))
    flush()
    return out


def num(v):
    return f"{v:.5f}".rstrip("0").rstrip(".") if isinstance(v, float) else str(v)


def placement(depth, p):
    return " ".join(["P", str(depth), str(p["char"])] + [num(v) for v in p["m"]] + [str(v) for v in p["c"]] + [p["name"] or "-"])


def styled_lines(text, is_html, colour):
    if not is_html:
        return [[(s, colour)] for s in text.split("\r")]
    result = []
    for body in re.findall(r"<p[^>]*>(.*?)</p>", text, re.S):
        runs, stack = [], [colour]
        for tag, chars in re.findall(r"(<[^>]*>)|([^<]+)", body):
            if chars:
                runs.append((html.unescape(chars), stack[-1]))
            elif tag.startswith("<font"):
                m = re.search(r'color="#(\w{6})"', tag)
                stack.append(m.group(1) if m else stack[-1])
            elif tag == "</font>":
                stack.pop()
        result.append(runs)
    return result


def read_swf(name):
    raw = open(name, "rb").read()
    if raw[:3] not in (b"CWS", b"FWS"):
        raise SystemExit(f"{name} is not an SWF file")
    return zlib.decompress(raw[8:]) if raw[:3] == b"CWS" else raw[8:]


def tags(b, o):
    while o < len(b):
        h = u16(b, o)
        o += 2
        code, n = h >> 6, h & 63
        if n == 63:
            n = u32(b, o)
            o += 4
        yield code, b[o:o + n]
        o += n
        if code == 0:
            break


def write_sound(d, name):
    count, seek = u32(d, 3), s16(d, 7)
    rate = (5512, 11025, 22050, 44100)[d[2] >> 2 & 3]
    pcm = subprocess.run(
        ["ffmpeg", "-v", "error", "-f", "mp3", "-i", "-", "-ac", "1", "-ar", str(rate), "-f", "s16le", "-"],
        input=d[9:], stdout=subprocess.PIPE, check=True).stdout[2 * seek:2 * (seek + count)]
    with wave.open(name, "wb") as w:
        w.setnchannels(1)
        w.setsampwidth(2)
        w.setframerate(rate)
        w.writeframes(pcm)
    peak = max(abs(v[0]) for v in struct.iter_unpack("<h", pcm))
    print(f"{os.path.basename(name)}: {rate} Hz, {len(pcm) // 2}/{count} samples, peak {peak}")


def theme(swf, outdir):
    data = read_swf(swf)
    sounds = [d for code, d in tags(data, rect(data, 0)[1] + 4) if code == 14]
    if not sounds or any(d[2:] != sounds[0][2:] for d in sounds):
        raise ValueError("expected copies of a single recording")
    write_sound(sounds[0], os.path.join(outdir, "theme.wav"))


def main(swf, outdir):
    data = read_swf(swf)
    os.makedirs(outdir, exist_ok=True)
    out = []
    fonts = {}
    stage, o = rect(data, 0)
    out.append(f"STAGE {stage[1]} {stage[3]} {data[o + 1]}")

    def timeline(b, o, header):
        frames, cur = [], {}
        for code, d in tags(b, o):
            if code == 0:
                break
            if code == 1:
                frames.append(dict(cur))
            elif code == 26:
                f, depth, p = d[0], u16(d, 1), 3
                old = cur.get(depth) if f & 1 else None
                e = dict(old) if old else {"char": 0, "m": ID_M, "c": ID_C, "name": None}
                if f & 2:
                    e["char"] = u16(d, p)
                    p += 2
                if f & 4:
                    e["m"], p = matrix(d, p)
                if f & 8:
                    e["c"], p = cxform(d, p)
                if f & 16:
                    p += 2
                if f & 32:
                    e["name"], p = cstr(d, p)
                if header == "MAIN" and depth < FIRST_DEPTH:
                    continue
                if f & 0xC0:
                    raise ValueError("clip layers and clip actions are not used by this game")
                cur[depth] = e
            elif code == 28:
                cur.pop(u16(d, 0), None)
            else:
                define(code, d)
        out.append(f"{header} {len(frames)}")
        for fr in frames:
            out.append("FRAME")
            out.extend(placement(k, fr[k]) for k in sorted(fr))
        out.append("END")

    def define(code, d):
        if code in (2, 22, 32):
            alpha = code == 32
            box, p = rect(d, 2)
            fs, p = fills(d, p, 4 + alpha)
            ls, p = lines(d, p, 5 + alpha)
            out.append(f"SHAPE {u16(d, 0)} {' '.join(map(str, box))}")
            for rec in shape_records(d, p, fs, ls, alpha):
                out.append(" ".join(map(str, rec)))
            out.append("END")
        elif code == 39:
            timeline(d, 4, f"SPRITE {u16(d, 0)}")
        elif code == 9:
            out.append(f"BACKGROUND {d.hex()}")
        elif code == 48:
            fid, fl, p = u16(d, 0), d[2], 5 + d[4]
            n = u16(d, p)
            p += 2
            if n == 0:
                return
            w, rd = (4, u32) if fl & 8 else (2, u16)
            offs = [rd(d, p + w * i) for i in range(n + 1)]
            codes = p + offs[n]
            cw = 2 if fl & 4 else 1
            chars = [u16(d, codes + 2 * i) if cw == 2 else d[codes + i] for i in range(n)]
            q = codes + cw * n
            asc = desc = lead = 0
            adv = [0] * n
            if fl & 0x80:
                asc, desc, lead = u16(d, q), u16(d, q + 2), s16(d, q + 4)
                adv = [s16(d, q + 6 + 2 * i) for i in range(n)]
            fonts[fid] = asc, asc + desc + lead, {chr(c): (i, adv[i]) for i, c in enumerate(chars)}
            out.append(f"FONT {fid} {asc} {desc}")
            for i in range(n):
                recs = shape_records(d, p + offs[i], None, None)
                out.append(f"G {i} {chars[i]} {adv[i]} {' '.join(r[2] for r in recs)}".rstrip())
            out.append("END")
        elif code == 10:
            n = u16(d, 2) // 2
            out.append(f"FONT {u16(d, 0)} 0 0")
            for i in range(n):
                recs = shape_records(d, 2 + u16(d, 2 + 2 * i), None, None)
                out.append(f"G {i} 0 0 {' '.join(r[2] for r in recs)}".rstrip())
            out.append("END")
        elif code == 11:
            box, p = rect(d, 2)
            m, p = matrix(d, p)
            gb, ab = d[p], d[p + 1]
            p += 2
            out.append(f"TEXT {u16(d, 0)} {' '.join(num(v) for v in m)}")
            font, size, col, x, y = 0, 0, "000000", 0, 0
            while d[p]:
                fl = d[p]
                p += 1
                if fl & 0x80:
                    if fl & 8:
                        font = u16(d, p)
                        p += 2
                    if fl & 4:
                        col = d[p:p + 3].hex()
                        p += 3
                    if fl & 1:
                        x = s16(d, p)
                        p += 2
                    if fl & 2:
                        y = s16(d, p)
                        p += 2
                    if fl & 8:
                        size = u16(d, p)
                        p += 2
                    fl = d[p]
                    p += 1
                r = Bits(d, p)
                for _ in range(fl):
                    g, a = r.u(gb), r.s(ab)
                    out.append(f"C {font} {g} {size} {col} {x} {y}")
                    x += a
                p = r.end()
            out.append("END")
        elif code == 34:
            out.append(f"BUTTON {u16(d, 0)}")
            p = 5
            while d[p]:
                st, ch, dp = d[p], u16(d, p + 1), u16(d, p + 3)
                m, p = matrix(d, p + 5)
                c, p = cxform(d, p)
                out.append(f"S {st & 15} " + placement(dp, {"char": ch, "m": m, "c": c, "name": None})[2:])
            out.append("END")
        elif code == 37:
            box, p = rect(d, 2)
            f1, f2 = d[p], d[p + 1]
            p += 2
            font = size = mx = align = 0
            col = "000000"
            if f1 & 1:
                font, size = u16(d, p), u16(d, p + 2)
                p += 4
            if f1 & 4:
                col = d[p:p + 3].hex()
                p += 4
            if f1 & 2:
                mx = u16(d, p)
                p += 2
            if f2 & 32:
                align = d[p]
                p += 9
            var, p = cstr(d, p)
            if not var:
                asc, height, glyphs = fonts[font]
                out.append(f"TEXT {u16(d, 0)} 1 0 0 1 0 0")
                y = box[2] + 40 + asc * size / 1024
                for runs in styled_lines(cstr(d, p)[0], f2 & 2, col):
                    text = "".join(s for s, _ in runs).rstrip()
                    width = sum(glyphs[ch][1] for ch in text) * size / 1024
                    if width > box[1] - box[0] - 80 + 1 or align != 2 and not f2 & 2:
                        raise ValueError(f"cannot lay out {text!r}")
                    x = (box[0] + box[1] - width) / 2
                    for s, c in runs:
                        for ch in s:
                            g, a = glyphs[ch]
                            out.append(f"C {font} {g} {size} {c} {num(x)} {num(y)}")
                            x += a * size / 1024
                    y += height * size / 1024
                out.append("END")
                return
            out.append(f"EDIT {u16(d, 0)} {' '.join(map(str, box))} {font} {size} {col} {align} {mx} {var or '-'}")
        elif code == 14:
            write_sound(d, os.path.join(outdir, f"sound_{u16(d, 0)}.wav"))

    timeline(data, o + 4, "MAIN")
    with open(os.path.join(outdir, "scene.txt"), "w", encoding="ascii", newline="\n") as fh:
        fh.write("\n".join(out) + "\n")
    print(f"scene.txt: {len(out)} lines")


if __name__ == "__main__":
    main(sys.argv[1], sys.argv[2])
    if len(sys.argv) > 3:
        theme(sys.argv[3], sys.argv[2])
