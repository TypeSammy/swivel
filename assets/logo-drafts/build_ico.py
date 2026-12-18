"""Pack the rendered PNGs into .ico files. Pure stdlib, no installs.
Frames under 256 px are stored as classic 32-bit BMP (works with every Windows icon loader,
including System.Drawing.Icon); the 256 px frame is stored as PNG, as Windows expects.
Run after render_final.sh:  python3 build_ico.py"""
import os
import struct
import zlib

HERE = os.path.dirname(os.path.abspath(__file__))
FINAL = os.path.join(HERE, "final")
ASSETS = os.path.dirname(HERE)


def read_png_rgba(path):
    data = open(path, "rb").read()
    assert data[:8] == b"\x89PNG\r\n\x1a\n", path
    pos, idat, w = 8, b"", None
    while pos < len(data):
        ln, typ = struct.unpack(">I4s", data[pos:pos + 8])
        body = data[pos + 8:pos + 8 + ln]
        if typ == b"IHDR":
            w, h, depth, ctype, _, _, interlace = struct.unpack(">IIBBBBB", body)
            assert depth == 8 and ctype in (2, 6) and interlace == 0, (path, depth, ctype, interlace)
        elif typ == b"IDAT":
            idat += body
        pos += 12 + ln
    bpp = 4 if ctype == 6 else 3
    raw, stride = zlib.decompress(idat), w * bpp
    rows, prev, i = [], bytearray(stride), 0
    for _ in range(h):
        f, line = raw[i], bytearray(raw[i + 1:i + 1 + stride]); i += 1 + stride
        for x in range(stride):
            a = line[x - bpp] if x >= bpp else 0
            b = prev[x]
            c = prev[x - bpp] if x >= bpp else 0
            if f == 1: line[x] = (line[x] + a) & 255
            elif f == 2: line[x] = (line[x] + b) & 255
            elif f == 3: line[x] = (line[x] + (a + b) // 2) & 255
            elif f == 4:
                p = a + b - c; pa, pb, pc = abs(p - a), abs(p - b), abs(p - c)
                line[x] = (line[x] + (a if pa <= pb and pa <= pc else b if pb <= pc else c)) & 255
        rows.append(bytes(line) if bpp == 4 else b"".join(bytes(line[j:j + 3]) + b"\xff" for j in range(0, stride, 3)))
        prev = line
    return w, h, rows


def bmp_frame(path):
    w, h, rows = read_png_rgba(path)
    px = b""
    for row in reversed(rows):  # bottom-up, BGRA
        px += b"".join(bytes((row[j + 2], row[j + 1], row[j], row[j + 3])) for j in range(0, len(row), 4))
    mask_stride = ((w + 31) // 32) * 4
    mask = b"\x00" * mask_stride * h  # alpha channel does the work; AND mask all zero
    header = struct.pack("<IiiHHIIiiII", 40, w, h * 2, 1, 32, 0, len(px) + len(mask), 0, 0, 0, 0)
    return w, header + px + mask


def build(out, pngs):
    frames = []
    for p in pngs:
        w = read_png_rgba(p)[0] if p.endswith("256.png") else None
        frames.append((256, open(p, "rb").read()) if w == 256 else bmp_frame(p))
    head = struct.pack("<HHH", 0, 1, len(frames))
    off, dirs, blobs = 6 + 16 * len(frames), b"", b""
    for w, blob in frames:
        dirs += struct.pack("<BBBBHHII", w % 256, w % 256, 0, 0, 1, 32, len(blob), off)
        off += len(blob); blobs += blob
    open(out, "wb").write(head + dirs + blobs)
    print(out, [w for w, _ in frames], os.path.getsize(out), "bytes")


if __name__ == "__main__":
    F = lambda n: os.path.join(FINAL, n)
    build(os.path.join(ASSETS, "swivel.ico"), [F(f"app-{s}.png") for s in (16, 20, 24, 32, 40, 48, 64, 128, 256)])
    build(os.path.join(ASSETS, "tray-dark.ico"), [F(f"tray-white-{s}.png") for s in (16, 20, 24, 32)])
    build(os.path.join(ASSETS, "tray-light.ico"), [F(f"tray-black-{s}.png") for s in (16, 20, 24, 32)])
