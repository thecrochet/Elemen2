setcps(80/60/4)
const warmth = slider(520, 220, 1800)

// ============================================================
// LOBBY BASE (0 Quadrants Lit) — Always On (16-bar = 48s loop)
// ============================================================
$: note(`<
  [a2,e3,b3,c4] [a2,e3,b3,c4] [g2,e3,a3,b3] [g2,e3,a3,b3]
  [f2,c3,e3,a3] [f2,c3,e3,a3] [d2,a2,e3,f3] [d2,a2,e3,f3]
  [a2,e3,b3,c4] [a2,e3,b3,c4] [c3,g3,b3,e4] [c3,g3,b3,e4]
  [f2,c3,g3,a3] [f2,c3,g3,a3] [e2,b2,d3,g3] [e2,b2,d3,g3]
>`).s("supersaw").lpf(warmth).lpq(1.5)
  .attack(0.8).sustain(0.85).release(1.6).room(0.85).gain(0.26).orbit(2)

$: note("<a1 a1 g1 g1 f1 f1 d1 d1 a1 a1 c2 c2 f1 f1 e1 e1>")
  .s("sine").attack(0.4).release(1.0).gain(0.36).orbit(2)

// ============================================================
// 5 QUADRANT LAYERS — Delete "_" one by one + press Ctrl+Enter
// ============================================================

// + QUAD 1: FIRE (Red) — Warm muffled 8th-note analog clock pulse
_$: note(`<
  a1*8 a1*8 g1*8 g1*8 f1*8 f1*8 d1*8 d1*8
  a1*8 a1*8 c2*8 c2*8 f1*8 f1*8 e1*8 e1*8
>`).s("sawtooth").lpf(380).lpq(3)
  .decay(0.22).sustain(0.15).room(0.55).gain(0.28).orbit(2)

// + QUAD 2: EARTH (Green) — Slow cavernous heartbeat + distant rim
_$: s("bd ~ ~ ~ ~ ~ bd ~").lpf(220).gain(0.75)
  .duck("2").duckdepth(0.35).duckattack(0.22)
_$: s("~ ~ rim ~ ~ ~ ~ ~").lpf(1600).room(0.8).gain(0.22)

// + QUAD 3: AIR (White) — Phasing 5-bar pentatonic harp (drifts over 16 bars)
_$: note(`<
  [~ e5 ~ ~ c5 ~ ~ ~] [~ ~ g5 ~ ~ d5 ~ ~]
  [~ ~ ~ a4 ~ ~ e5 ~] [~ ~ ~ ~ ~ ~ ~ ~]
  [~ d5 ~ ~ c5 ~ a4 ~]
>`).s("triangle").lpf(1600).attack(0.02).decay(0.45).sustain(0).release(0.6)
  .delay(0.55).delaytime(0.375).delayfeedback(0.5).room(0.85).gain(0.28).orbit(2)

// + QUAD 4: WATER (Blue) — Phasing 7-bar stereo echoing droplets
_$: note(`<
  [~ ~ ~ b4 ~ ~ ~ ~] [~ ~ e5 ~ ~ ~ ~ ~]
  [~ ~ ~ ~ ~ g4 ~ ~] [~ ~ ~ ~ a4 ~ ~ ~]
  [~ ~ ~ ~ ~ ~ ~ ~] [~ ~ d5 ~ ~ ~ b4 ~]
  [~ ~ ~ ~ ~ ~ ~ ~]
>`).s("sine").attack(0.02).decay(0.35).sustain(0).release(0.8)
  .delay(0.7).delaytime(0.5).delayfeedback(0.6).room(0.92)
  .pan(sine.slow(6)).gain(0.24).orbit(2)

// + QUAD 5: CORE CEILING (Purple) — Restored CPU high harmonic shimmer
_$: note(`<
  [a4,e5] [a4,e5] [g4,d5] [g4,d5]
  [a4,c5] [a4,c5] [a4,f5] [a4,e5]
  [a4,e5] [b4,e5] [c5,g5] [b4,g5]
  [a4,e5] [g4,c5] [g4,b4] [e4,b4]
>`).s("triangle").lpf(sine.range(700, 2200).slow(16))
  .attack(1.0).sustain(0.8).release(1.8).room(0.9).gain(0.18).orbit(2)
