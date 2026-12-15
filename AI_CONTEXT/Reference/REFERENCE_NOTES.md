# Reference notes (images in this folder)

## unity_splash.mp4 / unity_splash_frame.png (measured)
- Player Settings: Splash Style Light on Dark, Animation Static, Draw Mode All Sequential, Unity logo only.
- `unity_splash_frame.png` = the Game view only (16:9), cropped from the capture.
- Splash background: PURE BLACK (0, 0, 0). Logo colour: light grey about (203, 203, 203).
- Logo CUBE bounds, as a share of the game view (0,0 = top-left):
  x 0.4368 .. 0.5125, y 0.4258 .. 0.5769, center (0.4746, 0.5013).
  At 1920 x 1080: x 839 .. 984, y 460 .. 623 (145 x 163 px), center (911, 541).
- The splash fades the whole logo out at the end (about 4 s into the capture).

## title_card.jpg (EKA-87 title frame)
- Background: charcoal #181B1C, radial vignette #202425 centre -> #101314 edges, subtle concrete/noise (soft light ~18%), faint cyan spill behind the frame.
- Double frame: outer + inner rectangles, neon cyan #00E5FF 2 px with a hot white core (#E8FFFF) and glow; lines overshoot every corner by a little (drafting look).
- Blueprint crosshairs: centre vertical and horizontal axis lines extending past the frame, cyan ~22%, tiny glow dots where they cross the frame.
- Ruler ticks: top + bottom rails (~75% width, alternating minor/major ticks), left + right only in the middle third. Ticks are shapes, not a font.
- Corner index "87" top-left inside the frame: Montserrat SemiBold, ~15% of the title height, #E8FFFF, small cyan glow.
- Title "EKA-87": Cinzel SemiBold, all caps, tracking ~+35, white core, inner glow #7CF6FF, outer glow #00E5FF, plus a wider blurred cyan halo copy.
- Floor grid at the bottom inside the frame: cyan perspective grid (~11 vertical, ~7 horizontal lines), fades to dark at the back; soft cyan oval glow where the ball sits.
- Ball (appears only after PRESS START): dark teal core #062D35, bright cyan/white Fresnel rim, floor reflection.

## power_slate.webp (power slate, Base power = ARC // CAPTURED)
- Main title: Archivo Black, caps, off-white #FFF8D6 face, gold bevel (highlight #FFE97A, shadow #7A5B00), outer glow #FFE45E, blurred halo copy; tilted in 3D on a diagonal.
- Subtitle "ELECTRON CAPTURE COMPLETE": Rajdhani SemiBold, caps, tracking ~+200, between two thin rule lines.
- Stat line "CONDUCTIVITY 100%" (Rajdhani) over a thin glowing bar that fills.
- Four callouts with thin lines and dots: "ELECTRON // ORBITAL", "RING INTEGRITY // STABLE", "CORE CHARGE // NOMINAL", "FILAMENT // ACTIVE": Share Tech Mono, caps, tracking ~+80, small, gold at 80%.
- Corner codes: "SYS // PWR.01", "E-01 // CAPTURED" (Share Tech Mono, tiny).
- Around the ball: two crossed orbit ellipses with small electron spheres, lightning filaments, a glowing core ring, short radial dashes.
- Colour = the power's colour (Base = the electric gold of the Base Spark ball skin). The world behind stays as it is.

Fonts are in `Assets/ART/Fonts/`.
