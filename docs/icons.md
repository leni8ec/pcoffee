# Icon specification

Visual norms for the Windows tray icon. Interface ordering and dialog rules are in [style.md](style.md); rendering code and exact geometry/palette live in `src/Icons.cs` and its embedded resources.

## Common rules

- Dot count equals the number of active timers (0..3). Slot size and position never depend on how many timers are active.
- Slot order is `hold`, `sleep`, `awake`.
- Dots are always brighter than the base icon color.
- Icons are 32×32, anti-aliased, and crisp at tray size. Rendering must release temporary OS icon handles.

## Color theme

- Original design: a colored circular base that reflects active/inactive state, with a simple power glyph.
- Timer dots are placed on fixed positions around the base, one per slot, readable at a glance.

## Monochrome theme

- Derived from Lucide `coffee` under ISC (see `assets/LUCIDE-LICENSE.txt`): dark cup without steam when off, light cup with steam when on.
- Timer dots are drawn inside the cup body in a stable upward triangle: `hold` and `sleep` at the base, `awake` at the apex, centered between the cup walls and away from the handle.
- No halos; steam strokes stay untouched.

## Assets and licensing

The color icon and dot layout are original code under MIT (`LICENSE`). The mono cup derives from Lucide under ISC. Third-party comparison assets live only in gitignored `docs/research/internal/icons/`; `assets/preview.png` is the documentation banner only.
