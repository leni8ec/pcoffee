# Icon specification

Visual norms for the Windows tray icon. Interface ordering, CLI and dialog rules are in [style.md](style.md); rendering code is `src/Icons.cs`.

## Common rules

- Dot count equals the number of active timers (0..3). Slot size and position **never** depend on how many timers are active.
- Slot order: `hold`, `sleep`, `awake`.
- Dots are always brighter than the base icon color.
- All icons are 32×32 with anti-aliasing, converted to `Icon` via `Bitmap.GetHicon()`.

## Color theme (`color`)

- Base circle: slate grey `#6E7682` when off, muted coffee brown `#A97145` when on.
- White power ring glyph (broken arc + vertical bar).
- Dots: 7×7 circles computed on one orbit of radius **R = 12.75** around center `(16, 16)` at fixed angles:
  - `hold`: -40°
  - `sleep`: -75°
  - `awake`: -5°
- Dot color: `#A97145` on the grey base, `#FFC966` on the brown base. Grey dots on the brown icon were rejected.

## Monochrome theme (`mono`)

- Exact Lucide `coffee` geometry (ISC, `assets/LUCIDE-LICENSE.txt`), rendered to `src/Icons/cup.png` (steam paths removed) and `src/Icons/cup.steam.png` (all four paths), 64×64 downsampled to 32×32 in code.
- Off: black cup without steam (`#0F0F0F`). On: white cup with three steam strokes (`#F5F5F5`).
- Cup inner walls (measured from the 64×64 Lucide render, scaled to 32×32): left wall `x = 2.5..5.0`, right wall `x = 21.0..24.0`, so the interior between the walls is `[5.0, 21.0]` with center **x = 13.0**.
- Solid white timer dots (`#F5F5F5`) are drawn **inside the cup body** in an upward triangle, symmetric about `x = 13.0` (4×4 rects at 32×32, rendered at 64×64 and downsampled):
  - `hold`: `Rectangle(7, 19, 4, 4)` (center `9, 21`)
  - `sleep`: `Rectangle(15, 19, 4, 4)` (center `17, 21`)
  - `awake`: `Rectangle(11, 14, 4, 4)` (center `13, 16`, upper apex)
- Base midpoint `(9 + 17) / 2 = 13` and apex `x = 13` match the cup interior center, so the triangle sits centered between the walls, not shifted toward the handle.
- No halos; steam strokes above the cup stay untouched.

## Assets and licensing

The color icon and dot geometry are original code under MIT (`LICENSE`). The mono cup derives from Lucide under ISC (`assets/LUCIDE-LICENSE.txt`). Third-party icon assets are never embedded in the shipped executable; comparison sheets live in `research/internal/icons/` (gitignored), and `assets/preview.png` is the documentation banner only.
