"""Deterministic 32x32 RGBA PNG generator for BodyFPS bottom-to-center & right-to-center crosshair."""

from __future__ import annotations

import struct
import zlib
from pathlib import Path

WIDTH: int = 32
HEIGHT: int = 32

FILL_RGBA: tuple[int, int, int, int] = (242, 245, 250, 235)
OUTLINE_RGBA: tuple[int, int, int, int] = (20, 20, 26, 175)
TRANSPARENT_RGBA: tuple[int, int, int, int] = (0, 0, 0, 0)


def _is_fill_pixel(x: int, y: int) -> bool:
    """Return True if (x, y) belongs to the right-to-center or bottom-to-center crosshair lines."""
    right_to_center = (15 <= x <= 29) and (15 <= y <= 16)
    bottom_to_center = (15 <= x <= 16) and (15 <= y <= 29)
    return right_to_center or bottom_to_center


def _is_outline_pixel(x: int, y: int) -> bool:
    """Return True if (x, y) is a non-fill pixel 8-connected to a fill pixel."""
    if _is_fill_pixel(x, y):
        return False
    for dy in (-1, 0, 1):
        for dx in (-1, 0, 1):
            if dx == 0 and dy == 0:
                continue
            nx, ny = x + dx, y + dy
            if 0 <= nx < WIDTH and 0 <= ny < HEIGHT and _is_fill_pixel(nx, ny):
                return True
    return False


def _png_chunk(chunk_type: bytes, data: bytes) -> bytes:
    """Encode a standard PNG chunk with big-endian length and CRC-32."""
    crc = zlib.crc32(chunk_type)
    crc = zlib.crc32(data, crc) & 0xFFFFFFFF
    return struct.pack(">I", len(data)) + chunk_type + data + struct.pack(">I", crc)


def build_crosshair_png_bytes() -> bytes:
    """Construct a lossless 32x32 8-bit RGBA PNG byte buffer."""
    raw_rows = bytearray()
    for y in range(HEIGHT):
        raw_rows.append(0)  # Filter type 0 (None)
        for x in range(WIDTH):
            if _is_fill_pixel(x, y):
                r, g, b, a = FILL_RGBA
            elif _is_outline_pixel(x, y):
                r, g, b, a = OUTLINE_RGBA
            else:
                r, g, b, a = TRANSPARENT_RGBA
            raw_rows.extend((r, g, b, a))

    signature = b"\x89PNG\r\n\x1a\n"
    ihdr_data = struct.pack(">IIBBBBB", WIDTH, HEIGHT, 8, 6, 0, 0, 0)
    idat_data = zlib.compress(bytes(raw_rows), level=9)
    return (
        signature
        + _png_chunk(b"IHDR", ihdr_data)
        + _png_chunk(b"IDAT", idat_data)
        + _png_chunk(b"IEND", b"")
    )


def main() -> None:
    """Generate Tier-1 master and Tier-2 runtime 32x32 IcnCrosshair.png files."""
    repo_root = Path(__file__).resolve().parents[2]
    tier1_path = repo_root / "res" / "ui" / "IcnCrosshair.png"
    tier2_path = repo_root / "src" / "Runtime" / "assets" / "ui" / "IcnCrosshair.png"

    png_bytes = build_crosshair_png_bytes()
    for target in (tier1_path, tier2_path):
        target.parent.mkdir(parents=True, exist_ok=True)
        target.write_bytes(png_bytes)
        print(f"Wrote {target.relative_to(repo_root)} ({len(png_bytes)} bytes)")


if __name__ == "__main__":
    main()
