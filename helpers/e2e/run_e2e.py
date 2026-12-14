"""Single-command E2E runner for the BodyFPS 4-tier verification suite.

Usage:
    python helpers/e2e/run_e2e.py [--out-dir <dir>] [--tier all|1|2|3|4] [--dry-run] [--skip-renders] [--verbose]
"""

from __future__ import annotations

import argparse
import sys
from pathlib import Path

_REPO_ROOT = Path(__file__).resolve().parents[2]
if str(_REPO_ROOT) not in sys.path:
    sys.path.insert(0, str(_REPO_ROOT))

from helpers.e2e import config  # noqa: E402
from helpers.e2e.checks.check_toolchain import run_toolchain_checks  # noqa: E402
from helpers.e2e.models import E2EReport, ProbeContext  # noqa: E402
from helpers.e2e.tiers import run_tiers  # noqa: E402


def _parse_args(argv: list[str] | None = None) -> argparse.Namespace:
    parser = argparse.ArgumentParser(
        description="Run the opaque-box BodyFPS 4-tier E2E verification suite."
    )
    parser.add_argument(
        "--out-dir",
        type=Path,
        default=config.DEFAULT_OUT_DIR,
        help=f"Output directory for reports, telemetry, and renders (default: {config.DEFAULT_OUT_DIR}).",
    )
    parser.add_argument(
        "--tier",
        choices=("all", "1", "2", "3", "4"),
        default="all",
        help="Tier(s) to execute (default: all).",
    )
    parser.add_argument(
        "--mode",
        choices=("full", "dry-run"),
        default=None,
        help="Execution mode ('full' or 'dry-run'; overrides default when provided).",
    )
    parser.add_argument(
        "--dry-run",
        action="store_true",
        help="Verify toolchain, harness compilation, ./img/ baseline, and test registry without failing on unbuilt M1-M3 artifacts.",
    )
    parser.add_argument(
        "--skip-renders",
        action="store_true",
        help="Skip Blender 7-angle renders and run Godot probe in --headless mode (no PNG captures).",
    )
    parser.add_argument(
        "--public-ci",
        action="store_true",
        help="Validate against the sanitized public GitHub tree (Eliber ./img/ subset and optional fgvm/Blender).",
    )
    parser.add_argument(
        "--verbose",
        action="store_true",
        help="Print detailed diagnostics for every check.",
    )
    return parser.parse_args(argv)


def main(argv: list[str] | None = None) -> int:
    args = _parse_args(argv)
    out_dir: Path = args.out_dir.resolve()
    out_dir.mkdir(parents=True, exist_ok=True)

    dry_run = bool(args.dry_run) or (args.mode == "dry-run")
    ctx = ProbeContext(
        out_dir=out_dir,
        dry_run=dry_run,
        skip_renders=bool(args.skip_renders),
        verbose=bool(args.verbose),
        public_ci=bool(args.public_ci),
    )

    toolchain_results = run_toolchain_checks(ctx)
    tier_results = run_tiers(ctx, tier_filter=args.tier)

    blender_pngs = [
        str(ctx.blender_render_dir / fn)
        for fn in config.BLENDER_RENDER_FILES
        if (ctx.blender_render_dir / fn).is_file()
    ]
    godot_pngs = [
        str(ctx.godot_render_dir / fn)
        for fn in config.GODOT_RENDER_FILES
        if (ctx.godot_render_dir / fn).is_file()
    ]
    artifacts: dict[str, list[str]] = {}
    if blender_pngs:
        artifacts["blender_renders"] = blender_pngs
    if godot_pngs:
        artifacts["godot_renders"] = godot_pngs

    report = E2EReport(
        timestamp_utc=ctx.timestamp_utc,
        mode="dry-run" if ctx.dry_run else "full",
        tier_filter=args.tier,
        out_dir=str(out_dir),
        checks=tier_results,
        toolchain_checks=toolchain_results,
        artifacts=artifacts,
    )

    json_path = out_dir / "e2e_report.json"
    md_path = out_dir / "e2e_report.md"
    report.write_json(json_path)
    report.write_markdown(md_path)

    print(f"=== BodyFPS E2E Verification ({report.mode}, tier={args.tier}) ===")
    for tc in toolchain_results:
        if args.verbose or tc.status != "PASS":
            print(f"[{tc.status}] {tc.id}: {tc.description} -> {tc.details}")
        else:
            print(f"[{tc.status}] {tc.id}: {tc.description}")

    for chk in tier_results:
        if args.verbose or chk.status != "PASS":
            print(f"[{chk.status}] {chk.id} ({chk.feature}): {chk.description} -> {chk.details}")
        else:
            print(f"[{chk.status}] {chk.id} ({chk.feature}): {chk.description}")

    summary = report.counts()
    rc = report.exit_code()
    print(
        f"Summary: total={summary['total']} pass={summary['pass']} fail={summary['fail']} "
        f"skip_pre_artifact={summary['skip_pre_artifact']} toolchain_fail={summary['toolchain_fail']} "
        f"exit_code={rc}"
    )
    print(f"Reports: {json_path} | {md_path}")
    return rc


if __name__ == "__main__":
    sys.exit(main())
