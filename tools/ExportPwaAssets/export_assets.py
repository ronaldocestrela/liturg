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


def save_png_under_budget(img: Image.Image, path: Path) -> None:
  # Paleta agressiva: ícone PWA precisa caber em ~50 KB, não fidelidade fotográfica.
    for colors in (256, 128, 64, 32, 16, 8):
        quantized = img.quantize(colors=colors, method=Image.Quantize.MEDIANCUT, dither=Image.Dither.NONE)
        quantized.save(path, "PNG", optimize=True, compress_level=9)
        if path.stat().st_size <= MAX_ICON_BYTES:
            return
    print(f"Aviso: {path} = {path.stat().st_size} bytes (meta {MAX_ICON_BYTES})")


def save_square_png(source: Image.Image, path: Path, size: int) -> None:
    sq = source.resize((size, size), Image.Resampling.LANCZOS)
    save_png_under_budget(sq, path)


def save_maskable_from_icon(icon: Image.Image, path: Path, size: int) -> None:
    inset = int(round(size * 0.12))
    art = size - inset * 2
    scaled = icon.resize((art, art), Image.Resampling.LANCZOS)
    canvas = Image.new("RGB", (size, size), (0x5A, 0x14, 0x22))
    canvas.paste(scaled, (inset, inset))
    # Fundo plano: paleta mínima costuma bastar.
    quantized = canvas.quantize(colors=16, method=Image.Quantize.MEDIANCUT, dither=Image.Dither.NONE)
    quantized.save(path, "PNG", optimize=True, compress_level=9)
    if path.stat().st_size > MAX_ICON_BYTES:
        print(f"Aviso: {path} = {path.stat().st_size} bytes (meta {MAX_ICON_BYTES})")


def export_icons(marca_dir: Path) -> None:
    logo_path = marca_dir / "logo.jpg"
    if not logo_path.is_file():
        logo_path = repo_root() / "first_version/app/src/main/res/drawable/ic_oremus_logo.jpg"
    logo = Image.open(logo_path).convert("RGB")
    path192 = marca_dir / "icon-192.png"
    save_square_png(logo, path192, 192)
    icon192 = Image.open(path192)
    upscaled = icon192.resize((512, 512), Image.Resampling.LANCZOS)
    save_png_under_budget(upscaled, marca_dir / "icon-512.png")
    save_maskable_from_icon(icon192.resize((512, 512), Image.Resampling.LANCZOS), marca_dir / "icon-maskable-512.png", 512)


def main() -> None:
    wwwroot = repo_root() / "src/Client/Liturg.UI.Razor/wwwroot"
    export_heroes(wwwroot / "herois")
    export_icons(wwwroot / "marca")
    print("Exportação concluída.")


if __name__ == "__main__":
    main()