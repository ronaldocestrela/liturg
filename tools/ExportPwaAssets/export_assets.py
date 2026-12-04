#!/usr/bin/env python3
"""Exporta heróis WebP/AVIF e ícones PNG para a Fase 1 do PWA."""

from __future__ import annotations

import sys
from pathlib import Path

try:
    from PIL import Image, ImageDraw, ImageFont
except ImportError:
    print("Instale: pip install pillow pillow-avif-plugin", file=sys.stderr)
    raise

MAX_HERO_LONG = 800
MAX_HERO_BYTES = 100 * 1024
MAX_ICON_BYTES = 50 * 1024
MAX_OG_BYTES = 150 * 1024
OG_WIDTH = 1200
OG_HEIGHT = 630
HEROES = ("liturgia", "tercos", "oracoes")


def repo_root() -> Path:
    here = Path(__file__).resolve().parent
    for parent in [here, *here.parents]:
        if (parent / "Liturg.slnx").is_file():
            return parent
    raise RuntimeError("Liturg.slnx não encontrado")


def resize_long_edge(img: Image.Image, max_long: int) -> Image.Image:
    w, h = img.size
    long_edge = max(w, h)
    if long_edge <= max_long:
        return img
    scale = max_long / long_edge
    return img.resize((int(w * scale), int(h * scale)), Image.Resampling.LANCZOS)


def save_under_budget(save_fn, path: Path, max_bytes: int, qualities: range) -> None:
    for q in qualities:
        save_fn(path, q)
        if path.stat().st_size <= max_bytes:
            return
    print(f"Aviso: {path} = {path.stat().st_size} bytes (meta {max_bytes})")


_PROTO_HERO = {
    "liturgia": "img_liturgy_hero.jpg",
    "tercos": "img_rosary_hero.jpg",
    "oracoes": "img_prayers_hero.jpg",
}


def resolve_source_jpg(target_dir: Path, name: str) -> Path:
    local = target_dir / f"{name}.jpg"
    if local.is_file():
        return local
    fallback = repo_root() / "first_version/app/src/main/res/drawable"
    proto_name = _PROTO_HERO.get(name)
    if proto_name:
        proto = fallback / proto_name
        if proto.is_file():
            return proto
    raise FileNotFoundError(f"Fonte JPG ausente para {name} (esperado em {local} ou protótipo)")


def export_heroes(hero_dir: Path) -> None:
    for name in HEROES:
        src = resolve_source_jpg(hero_dir, name)
        img = Image.open(src).convert("RGB")
        img = resize_long_edge(img, MAX_HERO_LONG)

        webp_path = hero_dir / f"{name}.webp"
        save_under_budget(
            lambda p, q: img.save(p, "WEBP", quality=q, method=6),
            webp_path,
            MAX_HERO_BYTES,
            range(70, 35, -5),
        )

        avif_path = hero_dir / f"{name}.avif"
        save_under_budget(
            lambda p, q: img.save(p, "AVIF", quality=q),
            avif_path,
            MAX_HERO_BYTES,
            range(50, 20, -5),
        )

        print(f"Herói {name}: webp={webp_path.stat().st_size} avif={avif_path.stat().st_size}")


def logo_source_path() -> Path:
    branded = repo_root() / "tools/ExportPwaAssets/sources/logo.jpg"
    if branded.is_file():
        return branded
    legacy = repo_root() / "first_version/app/src/main/res/drawable/ic_oremus_logo.jpg"
    if legacy.is_file():
        return legacy
    raise FileNotFoundError(f"Fonte do logo ausente: {branded}")


def load_logo() -> Image.Image:
    return Image.open(logo_source_path()).convert("RGB")


def save_brand_png(source: Image.Image, path: Path, size: int) -> None:
    """PNG quadrado da marca. 192 cabe em RGB; 512 usa paleta para ficar sob 50 KB."""
    square = source.resize((size, size), Image.Resampling.LANCZOS)
    if size <= 192:
        square.save(path, "PNG", optimize=True, compress_level=9)
        if path.stat().st_size <= MAX_ICON_BYTES:
            return
    quantized = square.quantize(colors=128, method=Image.Quantize.MAXCOVERAGE, dither=Image.Dither.NONE)
    quantized.save(path, "PNG", optimize=True, compress_level=9)
    if path.stat().st_size > MAX_ICON_BYTES:
        print(f"Aviso: {path} = {path.stat().st_size} bytes (meta {MAX_ICON_BYTES})")


def export_icons(marca_dir: Path) -> None:
    # A arte já tem margem bordô dentro da zona segura de ícone circular.
    logo = load_logo()
    save_brand_png(logo, marca_dir / "icon-192.png", 192)
    save_brand_png(logo, marca_dir / "icon-512.png", 512)
    save_brand_png(logo, marca_dir / "icon-maskable-512.png", 512)
    for name in ("icon-192.png", "icon-512.png", "icon-maskable-512.png"):
        path = marca_dir / name
        print(f"Ícone {name}: {path.stat().st_size} bytes")


def export_favicons(web_wwwroot: Path) -> None:
    logo = load_logo()
    ico_path = web_wwwroot / "favicon.ico"
    logo.save(ico_path, format="ICO", sizes=[(16, 16), (32, 32), (48, 48)])
    png_path = web_wwwroot / "favicon-32.png"
    logo.resize((32, 32), Image.Resampling.LANCZOS).save(png_path, "PNG", optimize=True, compress_level=9)
    print(f"Favicon ico={ico_path.stat().st_size} png={png_path.stat().st_size}")


def export_maui_icon(icon_path: Path) -> None:
    logo = load_logo()
    icon_path.parent.mkdir(parents=True, exist_ok=True)
    logo.save(icon_path, "PNG", optimize=True, compress_level=9)
    if icon_path.stat().st_size > 400 * 1024:
        quantized = logo.quantize(colors=128, method=Image.Quantize.MAXCOVERAGE, dither=Image.Dither.NONE)
        quantized.save(icon_path, "PNG", optimize=True, compress_level=9)
    print(f"Ícone MAUI: {icon_path.stat().st_size} bytes")


def _load_font(size: int, serif: bool = False) -> ImageFont.FreeTypeFont | ImageFont.ImageFont:
    candidates = (
        [
            "/usr/share/fonts/truetype/dejavu/DejaVuSerif-Bold.ttf",
            "/usr/share/fonts/truetype/liberation/LiberationSerif-Bold.ttf",
        ]
        if serif
        else [
            "/usr/share/fonts/truetype/dejavu/DejaVuSans.ttf",
            "/usr/share/fonts/truetype/liberation/LiberationSans-Regular.ttf",
        ]
    )
    for path in candidates:
        if Path(path).is_file():
            return ImageFont.truetype(path, size)
    return ImageFont.load_default()


def export_og_cover(web_wwwroot: Path) -> None:
    """Gera a capa Open Graph 1200x630 em JPEG respeitando a identidade visual do LITURG."""
    bg = (90, 20, 34)       # #5A1422 bordô da marca
    ink = (244, 236, 224)   # #F4ECE0 texto claro
    muted = (235, 225, 210) # #EBE1D2 texto secundário
    gold = (225, 188, 107)  # #E1BC6B ouro-vela

    canvas = Image.new("RGB", (OG_WIDTH, OG_HEIGHT), bg)
    draw = ImageDraw.Draw(canvas)

    # Moldura sutil em ouro-vela
    draw.rounded_rectangle(
        [(36, 36), (OG_WIDTH - 36, OG_HEIGHT - 36)],
        radius=28,
        outline=gold,
        width=2,
    )

    # Logo centralizado com cantos arredondados
    logo_size = 196
    logo = load_logo().resize((logo_size, logo_size), Image.Resampling.LANCZOS)
    mask = Image.new("L", (logo_size, logo_size), 0)
    ImageDraw.Draw(mask).rounded_rectangle([(0, 0), (logo_size, logo_size)], radius=36, fill=255)
    canvas.paste(logo, ((OG_WIDTH - logo_size) // 2, 92), mask)

    # Título LITURG
    title_font = _load_font(68, serif=True)
    title = "LITURG"
    title_box = draw.textbbox((0, 0), title, font=title_font)
    title_w = title_box[2] - title_box[0]
    draw.text(((OG_WIDTH - title_w) // 2, 318), title, fill=ink, font=title_font)

    # Divisor sagrado em ouro
    div_y = 414
    draw.line([(420, div_y), (582, div_y)], fill=gold, width=2)
    draw.line([(618, div_y), (780, div_y)], fill=gold, width=2)
    draw.line([(600, div_y - 10), (600, div_y + 10)], fill=gold, width=2)
    draw.line([(592, div_y - 2), (608, div_y - 2)], fill=gold, width=2)

    # Subtítulo
    sub_font = _load_font(28, serif=False)
    subtitle = "Liturgia Diária  ·  Terços Guiados  ·  Orações Tradicionais"
    sub_box = draw.textbbox((0, 0), subtitle, font=sub_font)
    sub_w = sub_box[2] - sub_box[0]
    draw.text(((OG_WIDTH - sub_w) // 2, 448), subtitle, fill=muted, font=sub_font)

    # Rodapé discreto
    foot_font = _load_font(20, serif=False)
    footer = "Aplicativo católico  •  CNBB  •  Leitura online e offline"
    foot_box = draw.textbbox((0, 0), footer, font=foot_font)
    foot_w = foot_box[2] - foot_box[0]
    draw.text(((OG_WIDTH - foot_w) // 2, 514), footer, fill=gold, font=foot_font)

    og_path = web_wwwroot / "og-cover.jpg"
    save_under_budget(
        lambda p, q: canvas.save(p, "JPEG", quality=q, optimize=True, progressive=True),
        og_path,
        MAX_OG_BYTES,
        range(88, 55, -4),
    )
    print(f"Capa OG: {og_path.stat().st_size} bytes ({OG_WIDTH}x{OG_HEIGHT})")


def main() -> None:
    root = repo_root()
    wwwroot = root / "src/Client/Liturg.UI.Razor/wwwroot"
    export_heroes(wwwroot / "herois")
    export_icons(wwwroot / "marca")
    export_favicons(root / "src/Client/Liturg.Web/wwwroot")
    export_og_cover(root / "src/Client/Liturg.Web/wwwroot")
    export_maui_icon(root / "src/Client/Liturg.Mobile/Resources/AppIcon/appicon.png")
    print("Exportação concluída.")


if __name__ == "__main__":
    main()