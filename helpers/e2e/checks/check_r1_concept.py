"""Opaque-box R1 Concept Document & repository documentation checks."""

from __future__ import annotations

import re
from pathlib import Path
from typing import Any
from urllib.parse import unquote

from .. import config
from ..models import ProbeContext

_CLAUSE_SPLIT_RE = re.compile(
    r"[.;:\n()]|--|\u2014|,\s*(?=(?:add|use|enable|include|support|implement|create|but|however|yet|instead|except|plus|also)\b)"
)


def _negative_context_check(text_lower: str, forbidden_patterns: list[tuple[str, str]]) -> list[str]:
    """Detect affirmative proposals that contradict R1/R2/R3 constraints while allowing negative exclusions."""
    violations: list[str] = []
    negation_cues = (
        "no ",
        "not ",
        "zero ",
        "without ",
        "never ",
        "avoid",
        "forbid",
        "prohibit",
        "exclude",
        "absent",
        "free of ",
        "untextured",
        "featureless",
        "single ",
        "only one ",
    )
    for label, pattern in forbidden_patterns:
        for match in re.finditer(pattern, text_lower):
            clause_start = 0
            for sep_m in _CLAUSE_SPLIT_RE.finditer(text_lower[: match.start()]):
                clause_start = sep_m.end()
            clause_end_m = _CLAUSE_SPLIT_RE.search(text_lower[match.end() :])
            clause_end = match.end() + clause_end_m.start() if clause_end_m else len(text_lower)
            window = text_lower[clause_start:clause_end]
            if not any(cue in window for cue in negation_cues):
                violations.append(f"{label}: '...{window.strip()}...'")
    return violations


def inspect_concept_docs(ctx: ProbeContext) -> dict[str, Any]:
    """Inspect R1 concept document, feature spec, ADR-0001, and repository layout hygiene."""

    def _compute() -> dict[str, Any]:
        concept_path = ctx.resolve_concept_doc_path()
        concept_exists = concept_path is not None and concept_path.is_file()
        concept_bytes = concept_path.stat().st_size if concept_exists else 0
        concept_text = concept_path.read_text(encoding="utf-8", errors="replace") if concept_exists else ""
        concept_lower = concept_text.lower()

        headings = [
            ln.strip()
            for ln in concept_text.splitlines()
            if ln.strip().startswith("#")
        ]

        # Camera-to-body relationship checks
        has_camera_body = all(
            any(k in concept_lower for k in group)
            for group in [
                ("camera", "eye", "first-person", "first person"),
                ("body", "torso", "arms", "legs", "feet"),
                ("head", "shadowsonly", "shadow", "cull", "clip", "clipping"),
            ]
        )

        # Room, blocks, movement, mouse look, collision checks
        has_room_mechanics = all(
            any(k in concept_lower for k in group)
            for group in [
                ("untextured", "no texture", "zero texture"),
                ("room", "boundary", "wall"),
                ("block", "obstacle", "cube"),
                ("collision", "staticbody3d", "characterbody3d"),
                ("walk", "wasd", "movement", "game_move_"),
                ("mouse", "look", "yaw", "pitch"),
            ]
        )

        # Rigged female base mesh integration checks
        has_mesh_rig = all(
            any(k in concept_lower for k in group)
            for group in [
                ("female",),
                ("low-poly", "low poly"),
                ("blend", "blender"),
                ("glb", "gltf"),
                ("rig", "armature", "skeleton", "bone"),
                ("flat face", "featureless", "no eyes", "no facial"),
                ("img", "./img"),
            ]
        )

        # Feature spec & ADR-0001 alignment
        feature_specs = []
        if config.FEATURES_DIR.is_dir():
            feature_specs = [
                p
                for p in config.FEATURES_DIR.rglob("*.md")
                if p.name != "_Feature_Template.md"
            ]
        adr_exists = config.ADR_0001_PATH.is_file()
        adr_text = config.ADR_0001_PATH.read_text(encoding="utf-8", errors="replace").lower() if adr_exists else ""
        spec_text = "\n".join(p.read_text(encoding="utf-8", errors="replace").lower() for p in feature_specs)
        specs_align_godot_cs = (
            adr_exists
            and len(feature_specs) >= 1
            and ("godot" in adr_text and any(k in adr_text for k in ("c#", "dotnet", ".net 10", "net10")))
            and ("godot" in spec_text and any(k in spec_text for k in ("c#", "dotnet", "net10", ".net")))
        )

        # Negative scope contradiction check
        contradictions = _negative_context_check(
            concept_lower,
            [
                ("Proposes multi-level progression", r"\bmulti[- ]level\b|\blevel 2\b|\blevel progression\b|\bnext level\b"),
                ("Proposes image textures", r"\bdiffuse texture\b|\balbedo texture\b|\bnormal map\b|\buv texture\b"),
                ("Proposes detailed facial geometry", r"\bmodeled eyes\b|\beye sockets\b|\blips geometry\b"),
            ],
        )

        # Broken internal path references check across README.md and all non-template doc/**/*.md
        readme_path = config.REPO_ROOT / "README.md"
        readme_exists = readme_path.is_file()
        readme_raw = readme_path.read_text(encoding="utf-8", errors="replace") if readme_exists else ""
        readme_text = readme_raw.lower()

        doc_md_entries: list[tuple[Path, str, str]] = []
        if config.DOC_DIR.is_dir():
            for md_path in sorted(config.DOC_DIR.rglob("*.md")):
                if md_path.name.startswith("_"):
                    continue
                raw_text = md_path.read_text(encoding="utf-8", errors="replace")
                doc_md_entries.append(
                    (
                        md_path,
                        str(md_path.relative_to(config.REPO_ROOT)),
                        raw_text,
                    )
                )

        md_scan_files: list[tuple[Path, str, str]] = []
        if readme_exists:
            md_scan_files.append((readme_path, "README.md", readme_raw))
        md_scan_files.extend(doc_md_entries)

        unimplemented_spec_dirs = {
            (config.FEATURES_DIR / sub).resolve()
            for sub in ("FuturePotential", "ongoing", "review", "discarded")
        }
        broken_refs: list[str] = []
        for md_file, src_label, md_raw in md_scan_files:
            is_unimplemented_spec = any(
                spec_dir in md_file.resolve().parents for spec_dir in unimplemented_spec_dirs
            )
            # Check backtick repo-root paths on authoritative & implemented docs
            if not is_unimplemented_spec:
                for ref_match in re.finditer(r"`((?:doc|res|src|img|helpers)/[A-Za-z0-9_./\- ]+)`", md_raw):
                    rel_ref = ref_match.group(1).strip()
                    if rel_ref.endswith("/") or "*" in rel_ref:
                        continue
                    target = config.REPO_ROOT / rel_ref
                    if not target.exists():
                        broken_refs.append(f"{src_label}:{rel_ref}")

            # Check Markdown relative links [label](target)
            for link_match in re.finditer(r"\[[^\]]+\]\(([^)\n]+)\)", md_raw):
                raw_link = link_match.group(1).strip()
                if not raw_link or raw_link.startswith(("http://", "https://", "mailto:", "#")):
                    continue
                rel_part = unquote(raw_link.split("#", 1)[0].strip())
                if not rel_part or "*" in rel_part:
                    continue
                resolved = (md_file.parent / rel_part).resolve()
                if not resolved.exists():
                    broken_refs.append(f"{src_label}:{raw_link}")

        # Two-Tier layout & unsupported API check
        doc_md_texts: list[tuple[str, str]] = [
            (src_label, raw_text.lower())
            for _, src_label, raw_text in doc_md_entries
        ]

        unsupported_claims: list[str] = []
        scan_sources: list[tuple[str, str]] = [("README.md", readme_text)] + doc_md_texts
        banned_api_terms = (
            "blenderscript",
            "blenderscript_godot",
            "gdscript_roslyn",
            "script_source_generators_enabled",
            "@roslyn_generate",
            "system.text.json",
            "unityengine",
            "monobehaviour",
            "unity_physics2d",
        )
        non_adr_addon_patterns: list[tuple[str, str]] = [
            ("Proposes PhantomCamera", r"\bphantomcamera\b"),
            ("Proposes AutoBakeMap", r"\bautobakemap\b"),
            ("Proposes YATI", r"\byati\b"),
        ]
        for src_label, src_text in scan_sources:
            for bad_term in banned_api_terms:
                if bad_term in src_text:
                    unsupported_claims.append(f"{src_label}:{bad_term}")
            norm_label = src_label.replace("\\", "/")
            if not norm_label.startswith("doc/adr/"):
                for v in _negative_context_check(src_text, non_adr_addon_patterns):
                    unsupported_claims.append(f"{src_label}:{v}")
            elif "## decision outcome" in src_text:
                outcome_text = src_text.split("## decision outcome", 1)[1].split("### ", 1)[0]
                for v in _negative_context_check(outcome_text, non_adr_addon_patterns):
                    unsupported_claims.append(f"{src_label}:{v}")

        layout_violations: list[str] = []
        if config.SRC_DIR.is_dir():
            for p in config.SRC_DIR.rglob("*.blend"):
                if any(part in (".godot", "bin", "obj") for part in p.parts):
                    continue
                layout_violations.append(f"blend_in_src:{p.relative_to(config.REPO_ROOT)}")

        for ext in ("*.cs", "*.csproj", "*.sln"):
            for p in config.REPO_ROOT.rglob(ext):
                if any(part in (".git", ".agents", "bin", "obj", ".godot") for part in p.parts):
                    continue
                if config.SRC_DIR not in p.parents:
                    layout_violations.append(f"code_outside_src:{p.relative_to(config.REPO_ROOT)}")

        teamwork_in_repo = (config.REPO_ROOT / ".agents" / "teamwork").exists()

        return {
            "concept_exists": concept_exists,
            "concept_path": str(concept_path) if concept_path else str(config.CONCEPT_DOC_PATH),
            "concept_bytes": concept_bytes,
            "heading_count": len(headings),
            "has_camera_body": has_camera_body,
            "has_room_mechanics": has_room_mechanics,
            "has_mesh_rig": has_mesh_rig,
            "feature_spec_count": len(feature_specs),
            "feature_specs": [str(p) for p in feature_specs],
            "adr_exists": adr_exists,
            "adr_path": str(config.ADR_0001_PATH),
            "specs_align_godot_cs": specs_align_godot_cs,
            "contradictions": contradictions,
            "broken_refs": broken_refs,
            "readme_exists": readme_exists,
            "unsupported_claims": unsupported_claims,
            "layout_violations": layout_violations,
            "teamwork_in_repo": teamwork_in_repo,
        }

    return ctx.get_or_compute("r1_concept", _compute)
