"""Tier 1-4 E2E check suites for BodyFPS."""

from __future__ import annotations

from ..models import CheckResult, ProbeContext
from .tier1_features import run_tier1
from .tier2_boundaries import run_tier2
from .tier3_combinations import run_tier3
from .tier4_scenarios import run_tier4


def run_tiers(ctx: ProbeContext, tier_filter: str = "all") -> list[CheckResult]:
    """Execute selected E2E tiers (1, 2, 3, 4, or all)."""
    results: list[CheckResult] = []
    if tier_filter in ("all", "1"):
        results.extend(run_tier1(ctx))
    if tier_filter in ("all", "2"):
        results.extend(run_tier2(ctx))
    if tier_filter in ("all", "3"):
        results.extend(run_tier3(ctx))
    if tier_filter in ("all", "4"):
        results.extend(run_tier4(ctx))
    return results
