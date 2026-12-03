#!/usr/bin/env python3
"""Exporta fontes WOFF2 (subset latino) para a Fase 7 do PWA."""

from __future__ import annotations

import sys
import urllib.request
from pathlib import Path

USER_AGENT = (
    "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 "
    "(KHTML, like Gecko) Chrome/122.0.0.0 Safari/537.36"
)

# Subsets latin variáveis (400–700) — mesmas URLs usadas na medição do roteiro.
FONT_SOURCES = {
    "plus_jakarta_sans.woff2": (
        "https://fonts.gstatic.com/s/plusjakartasans/v12/"
        "LDIoaomQNQcsA88c7O9yZ4KMCoOg4Ko20yw.woff2"
    ),
    "cormorant_garamond.woff2": (
        "https://fonts.gstatic.com/s/cormorantgaramond/v21/"
        "co3bmX5slCNuHLi8bLeY9MK7whWMhyjYqXtK.woff2"
    ),
}

LEGACY_TTF_TOTAL = 106_116

TTF_NAMES = ("plus_jakarta_sans.ttf", "cormorant_garamond.ttf")

OFL_URL = (
    "https://raw.githubusercontent.com/google/fonts/main/ofl/"
    "plusjakartasans/OFL.txt"
)


def repo_root() -> Path:
    here = Path(__file__).resolve().parent
    for parent in [here, *here.parents]:
        if (parent / "Liturg.slnx").is_file():
            return parent
    raise RuntimeError("Liturg.slnx não encontrado")


def download(url: str, dest: Path) -> None:
    request = urllib.request.Request(url, headers={"User-Agent": USER_AGENT})
    with urllib.request.urlopen(request) as response:
        dest.write_bytes(response.read())


def export_fonts(fonts_dir: Path) -> None:
    fonts_dir.mkdir(parents=True, exist_ok=True)
    total = 0
    for filename, url in FONT_SOURCES.items():
        dest = fonts_dir / filename
        download(url, dest)
        size = dest.stat().st_size
        total += size
        print(f"Fonte {filename}: {size} bytes")

    if total >= LEGACY_TTF_TOTAL:
        raise RuntimeError(
            f"Soma WOFF2 {total} não ficou abaixo dos TTF legados ({LEGACY_TTF_TOTAL})"
        )
    print(f"Soma WOFF2: {total} (legado TTF: {LEGACY_TTF_TOTAL})")

    ofl_path = fonts_dir / "OFL.txt"
    try:
        download(OFL_URL, ofl_path)
    except Exception as exc:
        print(f"Aviso: não foi possível baixar OFL ({exc}); mantenha licença manualmente.", file=sys.stderr)

    for name in TTF_NAMES:
        ttf = fonts_dir / name
        if ttf.is_file():
            ttf.unlink()
            print(f"Removido {name}")


def main() -> None:
    fonts_dir = repo_root() / "src/Client/Liturg.UI.Razor/wwwroot/fonts"
    export_fonts(fonts_dir)
    print("Exportação de fontes concluída.")


if __name__ == "__main__":
    main()