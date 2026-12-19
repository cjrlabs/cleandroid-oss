# CleanDroid brand

**Mark:** "Clean Cut", an app tile whose corner is cut off with one straight cut and set apart: CleanDroid removes
exactly what doesn't belong, nothing else. One colour, rounded geometry, no tile behind it. Wordmark: "CleanDroid" in
Inter Display SemiBold, converted to outlines (OFL-1.1 allows this).

![Mark and lockup](lockup-horizontal.svg)

## Files

| File | Use |
|---|---|
| `mark.svg`, `mark-dark.svg` | Symbol in the accent colour, 32 px and up (light / dark backgrounds) |
| `mark-small.svg` | Small-size cut for 16–32 px (bigger corner piece, wider gap). The app's sidebar uses it (`LogoMark` in `Tokens.axaml`) |
| `mark-black.svg`, `mark-white.svg`, `mark-small-black.svg` | One colour (print, engraving, reversed) |
| `lockup-horizontal.svg`, `-dark.svg` | Symbol + wordmark on light / dark backgrounds |
| `lockup-horizontal-black.svg`, `-white.svg` | One colour, plain / reversed |
| `lockup-stacked.svg`, `-black.svg` | Square-ish spaces (social, splash) |
| `app.ico` | Windows icon: 16/20/24 from the small cut, 32/40/48/64/128/256 from the mark. Copied to `src/CleanDroid.App/Assets/app.ico` (exe, window, installer) |
| `web/` | Favicon (`favicon.ico`, `favicon.svg`), PNG icons, `apple-touch-icon.png`, `site.webmanifest`, `head-snippet.html` for the download page |
| `build_kit.py` | Rebuilds the SVG masters (needs `fonttools` and the Inter 4.1 release zip) |

## Colours

| Name | HEX | RGB | Use |
|---|---|---|---|
| Accent | `#3435FF` | 52 53 255 | Mark on light backgrounds, app accent (light theme) |
| Accent light | `#7F80FF` | 127 128 255 | Mark on dark backgrounds, app accent (dark theme) |
| Ink | `#17171A` | 23 23 26 | Wordmark on light backgrounds |
| Paper | `#F2F2F5` | 242 242 245 | Wordmark on dark backgrounds |

The same values live in `src/CleanDroid.App/Styles/Tokens.axaml` (`AccentBrush`, `AccentForegroundBrush`,
`TextPrimaryBrush`); the sidebar draws the mark in `AccentForegroundBrush`, so it follows the theme.

## Rules

- **Clear space:** at least the width of the gap's piece edge (≈ 1/8 of the mark height) on every side.
- **Minimum size:** mark 16 px (use `mark-small.svg` up to 32 px); horizontal lockup 120 px wide.
- **Backgrounds:** accent on white or light grey; accent light or white on dark. On photos only in white with enough
  contrast.
- **Don't:** stretch or rotate, close the gap, move the corner piece elsewhere, recolour outside the palette, add
  shadows, outlines or gradients, set the wordmark in another font, or combine the mark with the Android robot or
  other Google marks.

The CleanDroid name and logo identify the official app by CJR Labs. The GPL covers the code; if you publish a modified
build, please give it its own name and icon.

## Rebuilding

```
pip install fonttools
python branding/build_kit.py branding <path-to>/Inter-4.1.zip
```

The gap is real empty space (two separate shapes): whatever is behind the mark shows through.
