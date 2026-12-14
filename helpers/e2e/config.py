"""Configuration constants, canonical paths, thresholds, and ./img/ SHA-256 baseline."""

from __future__ import annotations

from dataclasses import dataclass
from pathlib import Path


@dataclass(frozen=True)
class BaselineFile:
    """Expected immutable reference file entry inside ./img/."""

    rel_path: str
    size_bytes: int
    sha256: str


REPO_ROOT: Path = Path(__file__).resolve().parents[2]
HELPERS_E2E_DIR: Path = Path(__file__).resolve().parent

DOC_DIR: Path = REPO_ROOT / "doc"
CONCEPT_DOC_PATH: Path = DOC_DIR / "10 Concept.md"
FEATURES_DIR: Path = DOC_DIR / "features"
ADR_DIR: Path = DOC_DIR / "adr"
ADR_0001_PATH: Path = ADR_DIR / "ADR-0001-3d-showcase-viewport-and-camera.md"

IMG_DIR: Path = REPO_ROOT / "img"
RES_MODELS_DIR: Path = REPO_ROOT / "res" / "models"
DEFAULT_BLEND_PATH: Path = RES_MODELS_DIR / "FemaleBaseMesh.blend"
MALE_BLEND_PATH: Path = RES_MODELS_DIR / "MaleBaseMesh.blend"

SRC_DIR: Path = REPO_ROOT / "src"
FGVM_VERSION_PATH: Path = SRC_DIR / ".fgvm-version"
SLN_PATH: Path = SRC_DIR / "Runtime.sln"
RUNTIME_DIR: Path = SRC_DIR / "Runtime"
RUNTIME_CSPROJ_PATH: Path = RUNTIME_DIR / "Runtime.csproj"
PROJECT_GODOT_PATH: Path = RUNTIME_DIR / "project.godot"
RUNTIME_ASSETS_DIR: Path = RUNTIME_DIR / "assets"
GLB_PATH: Path = RUNTIME_ASSETS_DIR / "models" / "MdlFemaleBase.glb"
MALE_GLB_PATH: Path = RUNTIME_ASSETS_DIR / "models" / "MdlMaleBase.glb"
LEVELS_DIR: Path = RUNTIME_DIR / "Levels"
SHOWCASE_SCENE_PATH: Path = LEVELS_DIR / "Lvl01Showcase" / "Lvl01Showcase.tscn"
PLAYER_SCENE_PATH: Path = RUNTIME_DIR / "Entities" / "Player" / "EntPlayer.tscn"
RUNTIME_TESTS_DIR: Path = SRC_DIR / "Runtime.Tests"

DEFAULT_OUT_DIR: Path = REPO_ROOT / "bin" / "e2e_out"

BLENDER_EXE: Path = Path(r"C:\Program Files\Blender Foundation\Blender 5.3\blender.exe")
EXPECTED_GODOT_VERSION: str = "4.7.2-stable-mono"
EXPECTED_GODOT_SDK: str = "Godot.NET.Sdk/4.7.2"
EXPECTED_DOTNET_TFM: str = "net10.0"

BLENDER_INSPECT_SCRIPT: Path = HELPERS_E2E_DIR / "blender" / "blender_inspect.py"
BLENDER_DEFORM_SCRIPT: Path = HELPERS_E2E_DIR / "blender" / "blender_deformation_test.py"
BLENDER_RENDER_SCRIPT: Path = HELPERS_E2E_DIR / "blender" / "blender_render.py"
GODOT_PROBE_SCRIPT: Path = HELPERS_E2E_DIR / "godot" / "e2e_probe.gd"

TIMEOUT_TOOLCHAIN_SEC: int = 30
TIMEOUT_DOTNET_BUILD_SEC: int = 180
TIMEOUT_DOTNET_TEST_SEC: int = 120
TIMEOUT_BLENDER_SEC: int = 180
TIMEOUT_GODOT_IMPORT_SEC: int = 120
TIMEOUT_GODOT_PROBE_SEC: int = 120

GODOT_ERROR_MARKERS: tuple[str, ...] = (
    "ERROR:",
    "SCRIPT ERROR:",
    "Parse Error",
)

REQUIRED_INPUT_ACTIONS: tuple[str, ...] = (
    "game_move_forward",
    "game_move_back",
    "game_move_left",
    "game_move_right",
    "game_jump",
    "game_crouch",
    "game_sprint",
    "ui_pause_menu_toggle",
    "ui_showcase_help_toggle",
    "ui_showcase_telemetry_toggle",
    "ui_fullscreen_toggle",
)

REQUIRED_LOCOMOTION_CLIPS: tuple[str, ...] = (
    "Idle",
    "Walk",
    "Run",
    "CrouchIdle",
    "CrouchWalk",
    "Jump",
)

REQUIRED_DEFORM_BONES: tuple[str, ...] = (
    "Hips",
    "Spine",
    "Chest",
    "Neck",
    "Head",
    "Shoulder.L",
    "UpperArm.L",
    "LowerArm.L",
    "Hand.L",
    "Shoulder.R",
    "UpperArm.R",
    "LowerArm.R",
    "Hand.R",
    "UpperLeg.L",
    "LowerLeg.L",
    "Foot.L",
    "Toe.L",
    "UpperLeg.R",
    "LowerLeg.R",
    "Foot.R",
    "Toe.R",
)

BLENDER_RENDER_FILES: tuple[str, ...] = (
    "front.png",
    "back.png",
    "left.png",
    "right.png",
    "three_quarter.png",
    "face_closeup.png",
    "posed_deformation.png",
)

GODOT_RENDER_FILES: tuple[str, ...] = (
    "eye_level_straight.png",
    "look_down_body.png",
    "walking_look_down.png",
    "facing_block.png",
    "facing_wall.png",
    "crouch_look_down.png",
    "jump_look_down.png",
    "sprint_look_down_female.png",
    "sprint_look_down_male.png",
)

MIN_BLENDER_PNG_SIZE: int = 512
MIN_GODOT_PNG_WIDTH: int = 640
MIN_GODOT_PNG_HEIGHT: int = 360
MIN_PNG_STDDEV: float = 3.0

HEIGHT_MIN_M: float = 1.50
HEIGHT_MAX_M: float = 1.85
SOLE_Z_TOLERANCE_M: float = 0.02
TRIS_MIN: int = 500
TRIS_MAX: int = 15000
WEIGHT_NORM_TOLERANCE: float = 0.02
MAX_HEAD_VERT_RATIO: float = 0.35
MIN_MOVED_VERT_RATIO: float = 0.50
MIN_MAX_DISP_M: float = 0.05
MAX_EDGE_STRETCH_RATIO: float = 2.50
SYMMETRY_X_TOLERANCE_M: float = 0.10
PITCH_CLAMP_DEG: float = 85.0

TEXTURE_FILE_EXTENSIONS: tuple[str, ...] = (
    ".png",
    ".jpg",
    ".jpeg",
    ".webp",
    ".tga",
    ".bmp",
    ".dds",
    ".exr",
    ".hdr",
)

IMG_BASELINE_MANIFEST: tuple[BaselineFile, ...] = (
    BaselineFile(
        rel_path="Female Basemesh for sculpting - UPDATED.blend",
        size_bytes=736288,
        sha256="c1671f3c50ddeb182672344edf5b1c435983547599af08f7548ae10cefe30fea",
    ),
    BaselineFile(
        rel_path="Rigged Base Mesh/78150 - Rigged Base Mesh - License.html",
        size_bytes=5382,
        sha256="9a19af59908cb63f7400eab13de5b97a78b55851eeccb8067ab3812302cd6b87",
    ),
    BaselineFile(
        rel_path="Rigged Base Mesh/Lowpolymesh_Eliber.blend",
        size_bytes=949184,
        sha256="d035bcc2fc8fe0c77eb0f777fb4a04a820c764d02d235c09d279dd93ae9c358a",
    ),
    BaselineFile(
        rel_path="Rigged Base Mesh/preview_78150.jpg",
        size_bytes=3410,
        sha256="3a6919e1e016a52dc7bc6238ebf1ab3b2edf1718c701ed176718bed68274e12e",
    ),
    BaselineFile(
        rel_path="Side View.jpg",
        size_bytes=42741,
        sha256="6ad847c1fce5537843dadc4be566cf983cb5f3df7d3acda6a87eec54a4929bbf",
    ),
    BaselineFile(
        rel_path="human-female-low-poly-base-mesh-3d-model-342d8ebc42.webp",
        size_bytes=186820,
        sha256="da921ce9ff9b77edd9706b4f0b7f15dea8e9a0c991fe97378d55343d49941566",
    ),
    BaselineFile(
        rel_path="Hand Detail.jpg",
        size_bytes=35138,
        sha256="d2fcac812115ce1435b9a6a2259a0ec196f878865cf6f61e489c892ba75b5aa4",
    ),
    BaselineFile(
        rel_path="Back View.jpg",
        size_bytes=29974,
        sha256="b2467c7fcc71708c4d0da2176be595419680a1490597a8750e685540f6ea4707",
    ),
    BaselineFile(
        rel_path="Front View.jpg",
        size_bytes=62323,
        sha256="b3321099be99eda947855ff3a669b084df50725eb4deea91c548871e50c32606",
    ),
    BaselineFile(
        rel_path="Top View.jpg",
        size_bytes=15380,
        sha256="bb47234fed4ca50712abe4264a29fd740b19852b4cb2ecfe9ecdba0a9c0c2c63",
    ),
    BaselineFile(
        rel_path="thumbnail_9f17e752-6f21-4005-b9fe-e81c5738823f.png.512x512_q85_crop-,.jpg.webp",
        size_bytes=13346,
        sha256="936ae89a0c860bbcb856c247f702831fd613dc6dd63ff8fea41bfe44b8621d36",
    ),
)
