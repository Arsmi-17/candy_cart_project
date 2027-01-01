"""Build the Pocket Console controller zip for the Arsmi Games store upload.

The published controller is one self-contained HTML file (GameHub POCKET-CONSOLE.md, "What ships"):
the CSS and JS are inlined into the entry page, the font goes in as a data URL, and every kart picture
goes into window.POCKET_ASSETS, which controller.js reads through asset(). The zip holds that page at
the manifest's entry path, next to pocket.controller.json.

This does what the platform's `pocket:check` packs, without its real-phone evidence gate: still run
`pocket:check` when the platform tools are available.

    python Tools/pocket/build_controller.py --project PocketConsole --out PocketConsole/controller.zip
"""
import argparse
import base64
import json
import re
import sys
import zipfile
from pathlib import Path

MAX_BYTES = 2 * 1024 * 1024  # the store's ceiling for one controller page
MIME = {".png": "image/png", ".jpg": "image/jpeg", ".webp": "image/webp", ".svg": "image/svg+xml",
        ".woff2": "font/woff2", ".woff": "font/woff", ".ttf": "font/ttf"}


def data_url(path: Path) -> str:
    mime = MIME.get(path.suffix.lower())
    if not mime:
        sys.exit(f"build_controller: no MIME type for {path}")
    return f"data:{mime};base64,{base64.b64encode(path.read_bytes()).decode('ascii')}"


def inline_css_urls(css: str, base: Path) -> str:
    def swap(m):
        ref = m.group(2)
        if ref.startswith("data:"):
            return m.group(0)
        if re.match(r"^[a-z]+:", ref, re.I) or ref.startswith("//"):
            sys.exit(f"build_controller: the CSS loads {ref} from the internet; bundle it instead")
        return f"url({data_url(base / ref)})"
    return re.sub(r"url\((['\"]?)([^'\")]+)\1\)", swap, css)


def build(project: Path) -> tuple[str, bytes, bytes]:
    manifest_bytes = (project / "pocket.controller.json").read_bytes()
    manifest = json.loads(manifest_bytes)
    entry = manifest.get("entry", "controller/index.html")
    page = project / entry
    base = page.parent
    html = page.read_text(encoding="utf-8")

    def inline_style(m):
        css = inline_css_urls((base / m.group(1)).read_text(encoding="utf-8"), base)
        return "<style>\n" + css + "\n</style>"
    html, n_css = re.subn(r'<link rel="stylesheet" href="([^"]+)">', inline_style, html)

    assets = {}
    img_dir = base / "img"
    if img_dir.is_dir():
        for f in sorted(img_dir.iterdir()):
            if f.suffix.lower() in MIME:
                assets["img/" + f.name] = data_url(f)

    def inline_script(m):
        js = (base / m.group(1)).read_text(encoding="utf-8")
        if re.search(r"</script", js, re.I):
            sys.exit(f"build_controller: {m.group(1)} contains '</script' and cannot be inlined")
        if re.search(r"^\s*(import|export)\s", js, re.M):
            sys.exit(f"build_controller: {m.group(1)} is a module (import/export); the store refuses it")
        table = "<script>window.POCKET_ASSETS=" + json.dumps(assets, separators=(",", ":")) + ";</script>\n"
        return table + "<script>\n" + js + "\n</script>"
    html, n_js = re.subn(r'<script src="([^"]+)"></script>', inline_script, html)
    if n_css == 0 or n_js == 0:
        sys.exit("build_controller: found no stylesheet link or script tag to inline")

    licence = base / "fonts" / "OFL.txt"
    if licence.is_file():
        note = licence.read_text(encoding="utf-8").replace("--", "- -")
        html = html.replace("</body>", "<!-- Lilita One font licence:\n" + note + "\n-->\n</body>", 1)

    # Nothing may load from outside the page.
    left = re.findall(r'(?:src|href)="(?!data:|#|\$\{)([^"]+)"', html) + re.findall(r"https?://fonts\.", html)
    if left:
        sys.exit(f"build_controller: the page still loads {sorted(set(left))}")

    # Every declared screen must appear in the page. Controls may be built from the state data
    # (buy_<kart id>), so a missing one is only a note; pocket:check proves each was pressed.
    missing = [s["id"] for s in manifest.get("screens", []) if f'"{s["id"]}"' not in html]
    if missing:
        sys.exit(f"build_controller: the page never mentions the screens {missing}")
    built = [c["id"] for c in manifest.get("controls", []) if c["id"] not in html]
    if built:
        print(f"note: controls not written literally (built from data?): {built}")

    print(f"inlined 1 stylesheet, 1 script, {len(assets)} pictures")
    return entry, html.encode("utf-8"), manifest_bytes


def main():
    ap = argparse.ArgumentParser(description=__doc__.splitlines()[0])
    ap.add_argument("--project", default="PocketConsole")
    ap.add_argument("--out", default="PocketConsole/controller.zip")
    ap.add_argument("--html", help="also write the single page here, to open in a browser")
    args = ap.parse_args()
    entry, page, manifest = build(Path(args.project))
    if len(page) > MAX_BYTES:
        sys.exit(f"build_controller: page is {len(page):,} bytes, over the 2 MB ceiling")
    out = Path(args.out)
    out.parent.mkdir(parents=True, exist_ok=True)
    with zipfile.ZipFile(out, "w", zipfile.ZIP_DEFLATED) as z:
        z.writestr("pocket.controller.json", manifest)
        z.writestr(entry, page)
    if args.html:
        Path(args.html).write_bytes(page)
    print(f"wrote {out} ({out.stat().st_size:,} bytes; page {len(page):,} bytes of 2 MB)")


if __name__ == "__main__":
    main()
