#!/usr/bin/env python3
"""Exporta heróis WebP/AVIF e ícones PNG para a Fase 1 do PWA."""

from __future__ import annotations

import sys
from pathlib import Path

try:
    from PIL import Image
except ImportError:
    print("Instale: pip install pillow pillow-avif-plugin", file=sys.stderr)
    raise

MAX_HERO_LONG = 800
MAX_HERO_BYTES = 100 * 1024
MAX_ICON_BYTES = 50 * 1024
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


def main() -> None:
    root = repo_root()
    wwwroot = root / "src/Client/Liturg.UI.Razor/wwwroot"
    export_heroes(wwwroot / "herois")
    export_icons(wwwroot / "marca")
    export_favicons(root / "src/Client/Liturg.Web/wwwroot")
    export_maui_icon(root / "src/Client/Liturg.Mobile/Resources/AppIcon/appicon.png")
    print("Exportação concluída.")


if __name__ == "__main__":
    main()