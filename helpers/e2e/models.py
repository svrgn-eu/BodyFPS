"""Core data models, pure-Python PNG decoder/analyzer, report writers, and ProbeContext."""

from __future__ import annotations

import json
import math
import struct
import zlib
from dataclasses import asdict, dataclass, field
from datetime import datetime, timezone
from pathlib import Path
from typing import Any

from . import config


@dataclass
class CheckResult:
    """Result record for a single E2E check across Tiers 1-4."""

    id: str
    tier: int
    feature: str
    description: str
    status: str  # "PASS", "FAIL", or "SKIP_PRE_ARTIFACT"
    details: str
    artifacts: list[str] = field(default_factory=list)
    duration_sec: float = 0.0


@dataclass
class E2EReport:
    """Aggregated E2E verification run report."""

    timestamp_utc: str
    mode: str
    tier_filter: str
    out_dir: str
    checks: list[CheckResult]
    toolchain_checks: list[CheckResult] = field(default_factory=list)
    artifacts: dict[str, list[str]] = field(default_factory=dict)

    def counts(self) -> dict[str, int]:
        """Return pass/fail/skip counts for tier checks."""
        total = len(self.checks)
        passed = sum(1 for c in self.checks if c.status == "PASS")
        failed = sum(1 for c in self.checks if c.status == "FAIL")
        skipped = sum(1 for c in self.checks if c.status == "SKIP_PRE_ARTIFACT")
        toolchain_failed = sum(1 for c in self.toolchain_checks if c.status == "FAIL")
        return {
            "total": total,
            "pass": passed,
            "fail": failed,
            "skip_pre_artifact": skipped,
            "toolchain_total": len(self.toolchain_checks),
            "toolchain_fail": toolchain_failed,
        }

    def exit_code(self) -> int:
        """Compute deterministic process exit code."""
        c = self.counts()
        if c["toolchain_fail"] > 0 or c["fail"] > 0:
            return 1
        if self.mode == "full" and (c["skip_pre_artifact"] > 0 or c["pass"] != c["total"]):
            return 1
        return 0

    def to_dict(self) -> dict[str, Any]:
        """Convert report to JSON-serializable dictionary."""
        return {
            "timestamp_utc": self.timestamp_utc,
            "mode": self.mode,
            "tier_filter": self.tier_filter,
            "out_dir": self.out_dir,
            "summary": self.counts(),
            "exit_code": self.exit_code(),
            "toolchain_checks": [asdict(c) for c in self.toolchain_checks],
            "checks": [asdict(c) for c in self.checks],
            "artifacts": self.artifacts,
        }

    def write_json(self, path: Path) -> None:
        """Write machine-readable JSON report."""
        path.parent.mkdir(parents=True, exist_ok=True)
        path.write_text(json.dumps(self.to_dict(), indent=2), encoding="utf-8")

    def write_markdown(self, path: Path) -> None:
        """Write human-readable Markdown summary report."""
        path.parent.mkdir(parents=True, exist_ok=True)
        c = self.counts()
        lines: list[str] = [
            "# BodyFPS E2E Verification Report",
            "",
            f"- **Timestamp (UTC)**: `{self.timestamp_utc}`",
            f"- **Mode**: `{self.mode}`",
            f"- **Tier Filter**: `{self.tier_filter}`",
            f"- **Output Directory**: `{self.out_dir}`",
            f"- **Exit Code**: `{self.exit_code()}`",
            f"- **Summary**: `{c['pass']}/{c['total']} PASS`, `{c['fail']} FAIL`, `{c['skip_pre_artifact']} SKIP_PRE_ARTIFACT`",
            "",
            "## Toolchain & Harness Checks",
            "",
            "| ID | Status | Details |",
            "|---|---|---|",
        ]
        for tc in self.toolchain_checks:
            safe_details = tc.details.replace("\n", " ").replace("|", "\\|")
            lines.append(f"| `{tc.id}` | **{tc.status}** | {safe_details} |")

        lines.extend(
            [
                "",
                "## E2E Suite Checks",
                "",
                "| ID | Tier | Feature | Status | Details |",
                "|---|---:|---|---|---|",
            ]
        )
        for chk in self.checks:
            safe_details = chk.details.replace("\n", " ").replace("|", "\\|")
            lines.append(
                f"| `{chk.id}` | {chk.tier} | {chk.feature} | **{chk.status}** | {safe_details} |"
            )

        if self.artifacts:
            lines.extend(["", "## Generated Artifacts", ""])
            for group, items in self.artifacts.items():
                lines.append(f"### {group}")
                for item in items:
                    lines.append(f"- `{item}`")
                lines.append("")

        path.write_text("\n".join(lines) + "\n", encoding="utf-8")


@dataclass
class PngMetrics:
    """Decoded PNG header and pixel luminance statistics."""

    valid: bool
    width: int = 0
    height: int = 0
    bit_depth: int = 0
    color_type: int = 0
    mean_luma: float = 0.0
    stddev_luma: float = 0.0
    luma_samples: list[float] = field(default_factory=list)
    error: str = ""


def _paeth_predictor(a: int, b: int, c: int) -> int:
    p = a + b - c
    pa = abs(p - a)
    pb = abs(p - b)
    pc = abs(p - c)
    if pa <= pb and pa <= pc:
        return a
    if pb <= pc:
        return b
    return c


def inspect_png(path: Path) -> PngMetrics:
    """Validate PNG signature, decode 8-bit RGB/RGBA/Grayscale pixels, and compute luma stats."""
    if not path.is_file():
        return PngMetrics(valid=False, error=f"Missing file: {path}")

    raw = path.read_bytes()
    if len(raw) < 33 or raw[:8] != b"\x89PNG\r\n\x1a\n":
        return PngMetrics(valid=False, error=f"Invalid PNG header: {path}")

    pos = 8
    width = 0
    height = 0
    bit_depth = 0
    color_type = 0
    interlace = 0
    idat_chunks: list[bytes] = []
    saw_ihdr = False
    saw_iend = False

    while pos + 8 <= len(raw):
        chunk_len = struct.unpack(">I", raw[pos : pos + 4])[0]
        chunk_type = raw[pos + 4 : pos + 8]
        data_start = pos + 8
        data_end = data_start + chunk_len
        if data_end + 4 > len(raw):
            return PngMetrics(valid=False, error=f"Truncated PNG chunk in {path}")
        chunk_data = raw[data_start:data_end]
        if chunk_type == b"IHDR":
            if chunk_len != 13:
                return PngMetrics(valid=False, error="Invalid IHDR length")
            width, height, bit_depth, color_type, _, _, interlace = struct.unpack(
                ">IIBBBBB", chunk_data
            )
            saw_ihdr = True
        elif chunk_type == b"IDAT":
            idat_chunks.append(chunk_data)
        elif chunk_type == b"IEND":
            saw_iend = True
            break
        pos = data_end + 4

    if not saw_ihdr or not saw_iend or width <= 0 or height <= 0:
        return PngMetrics(valid=False, error=f"Missing IHDR/IEND or zero dims in {path}")

    channels_map = {0: 1, 2: 3, 4: 2, 6: 4}
    if bit_depth != 8 or color_type not in channels_map or interlace != 0:
        return PngMetrics(
            valid=False,
            width=width,
            height=height,
            bit_depth=bit_depth,
            color_type=color_type,
            error=(
                f"Unsupported PNG format (bit_depth={bit_depth}, "
                f"color_type={color_type}, interlace={interlace}); expected 8-bit non-interlaced"
            ),
        )

    try:
        decompressed = zlib.decompress(b"".join(idat_chunks))
    except zlib.error as exc:
        return PngMetrics(valid=False, error=f"Corrupt PNG IDAT zlib stream: {exc}")

    bpp = channels_map[color_type]
    stride = width * bpp
    expected_len = height * (1 + stride)
    if len(decompressed) < expected_len:
        return PngMetrics(valid=False, error="Insufficient decompressed PNG pixel bytes")

    prev_row = bytearray(stride)
    luma_samples: list[float] = []
    sample_step_y = max(1, height // 64)
    sample_step_x = max(1, width // 64)

    offset = 0
    for y in range(height):
        filter_type = decompressed[offset]
        offset += 1
        scanline = bytearray(decompressed[offset : offset + stride])
        offset += stride

        if filter_type == 1:  # Sub
            for i in range(bpp, stride):
                scanline[i] = (scanline[i] + scanline[i - bpp]) & 0xFF
        elif filter_type == 2:  # Up
            for i in range(stride):
                scanline[i] = (scanline[i] + prev_row[i]) & 0xFF
        elif filter_type == 3:  # Average
            for i in range(stride):
                left = scanline[i - bpp] if i >= bpp else 0
                up = prev_row[i]
                scanline[i] = (scanline[i] + ((left + up) >> 1)) & 0xFF
        elif filter_type == 4:  # Paeth
            for i in range(stride):
                left = scanline[i - bpp] if i >= bpp else 0
                up = prev_row[i]
                up_left = prev_row[i - bpp] if i >= bpp else 0
                scanline[i] = (scanline[i] + _paeth_predictor(left, up, up_left)) & 0xFF

        if y % sample_step_y == 0:
            for x in range(0, width, sample_step_x):
                px = x * bpp
                if bpp >= 3:
                    luma = 0.2126 * scanline[px] + 0.7152 * scanline[px + 1] + 0.0722 * scanline[px + 2]
                else:
                    luma = float(scanline[px])
                luma_samples.append(luma)

        prev_row = scanline

    if not luma_samples:
        return PngMetrics(valid=False, error="No sampled pixels decoded")

    mean_luma = sum(luma_samples) / len(luma_samples)
    variance = sum((v - mean_luma) ** 2 for v in luma_samples) / len(luma_samples)
    return PngMetrics(
        valid=True,
        width=width,
        height=height,
        bit_depth=bit_depth,
        color_type=color_type,
        mean_luma=mean_luma,
        stddev_luma=math.sqrt(variance),
        luma_samples=luma_samples,
    )


def compute_png_rms_diff(metrics_a: PngMetrics, metrics_b: PngMetrics, lower_half_only: bool = False) -> float | None:
    """Compute RMS luma difference between two equally-sampled PNGs."""
    if not (metrics_a.valid and metrics_b.valid):
        return None
    if len(metrics_a.luma_samples) != len(metrics_b.luma_samples) or not metrics_a.luma_samples:
        return None
    start = len(metrics_a.luma_samples) // 2 if lower_half_only else 0
    a_slice = metrics_a.luma_samples[start:]
    b_slice = metrics_b.luma_samples[start:]
    if not a_slice:
        return None
    mse = sum((x - y) ** 2 for x, y in zip(a_slice, b_slice)) / len(a_slice)
    return math.sqrt(mse)


class ProbeContext:
    """Per-run cache for expensive Blender, dotnet, and Godot probes."""

    def __init__(
        self,
        out_dir: Path,
        dry_run: bool = False,
        skip_renders: bool = False,
        verbose: bool = False,
        public_ci: bool = False,
    ) -> None:
        self.out_dir = out_dir
        self.dry_run = dry_run
        self.skip_renders = skip_renders
        self.verbose = verbose
        self.public_ci = public_ci
        self.timestamp_utc = datetime.now(timezone.utc).strftime("%Y-%m-%dT%H:%M:%SZ")
        self._cache: dict[str, Any] = {}

    @property
    def blender_render_dir(self) -> Path:
        return self.out_dir / "renders" / "blender"

    @property
    def godot_render_dir(self) -> Path:
        return self.out_dir / "renders" / "godot"

    @property
    def telemetry_dir(self) -> Path:
        return self.out_dir / "telemetry"

    def resolve_blend_path(self) -> Path | None:
        """Locate the master .blend file outside ./img/."""
        if config.DEFAULT_BLEND_PATH.is_file():
            return config.DEFAULT_BLEND_PATH
        if config.RES_MODELS_DIR.is_dir():
            candidates = sorted(config.RES_MODELS_DIR.glob("*.blend"))
            if candidates:
                return candidates[0]
        return None

    def resolve_concept_doc_path(self) -> Path | None:
        """Locate the R1 concept document under doc/."""
        if config.CONCEPT_DOC_PATH.is_file():
            return config.CONCEPT_DOC_PATH
        if config.DOC_DIR.is_dir():
            for candidate in sorted(config.DOC_DIR.glob("*Concept*.md")):
                return candidate
        return None

    def get_or_compute(self, key: str, fn: Any) -> Any:
        """Evaluate fn() once per key and return cached result."""
        if key not in self._cache:
            self._cache[key] = fn()
        return self._cache[key]
