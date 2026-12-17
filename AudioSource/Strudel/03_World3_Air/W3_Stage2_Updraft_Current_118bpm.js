setcps(118/60/4)
const flow = slider(1800, 400, 6000)

// 1. Base Harp: Shimmering cascading arpeggio with stereo echo
$: note(`<
  [a3 c4 e4 g4 b4 g4 e4 c4]
  [f3 a3 c4 e4 g4 e4 c4 a3]
  [d3 f3 a3 c4 e4 c4 a3 f3]
  [e3 g3 b3 d4 g4 d4 b3 g3]
>`).s("triangle").lpf(flow).attack(0.01).decay(0.28).sustain(0).release(0.35)
  .delay(0.55).delaytime(0.375).delayfeedback(0.5).room(0.75).gain(0.58).orbit(2)

// 2. Warm Floor: Soft floating bass (no harsh grit)
$: note("<a1 f1 d1 e1>").s("triangle").lpf(420)
  .attack(0.15).release(0.6).gain(0.62).orbit(2)

// 3. Gate / Checkpoint Layer: Panning high harp sparkles
$: note(`<
  [~ e5 ~ b4 ~ g5 ~ e5]
  [~ c5 ~ g4 ~ e5 ~ c5]
  [~ a4 ~ e5 ~ c5 ~ a4]
  [~ b4 ~ g5 ~ d5 ~ b4]
>`).s("sine").decay(0.35).sustain(0).delay(0.6).delaytime(0.25)
  .room(0.8).pan(sine.slow(3)).gain(0.38).orbit(2)

// 4. Flow Overdrive: Soft muffled pulse + airy shimmer hats
$: s("bd ~ ~ ~ ~ ~ bd ~").lpf(320).gain(0.55)
$: s("hh*8").hpf(6500).room(0.6).gain(0.16)
