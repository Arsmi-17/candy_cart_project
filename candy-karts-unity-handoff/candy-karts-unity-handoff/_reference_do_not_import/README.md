# REFERENCE ONLY. DO NOT IMPORT INTO UNITY.

Everything in this folder is for reading and visual comparison.

- `playable/candy-karts.html`: working HTML game. Read the JavaScript for gameplay logic and numbers. Do not embed or ship it.
- `mockup/source/*.dc.html`: the HTML sources of each screen and kit board. Read them for exact sizes, colors and layout numbers. Their inline SVG is a drawing recipe to rebuild in Unity, not an asset to import.
- `mockup/screens/*.png`: rendered screenshots. Use only as a look target for side-by-side checks. The text in these renders uses a fallback font. The real font is Lilita One.

Naming: `Land*` = landscape (1280x720). Others are portrait (390x844). `Kit*` and `PowerUps` are component boards.

The authoritative requirements are in `../spec/`.
