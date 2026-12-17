setcps(128/60/4)
const flow = slider(2400, 450, 6800)

// 1. Base Harp: Fast 16th-note soaring wind arpeggio (8-bar)
$: note(`<
  [a3 c4 e4 g4 b4 c5 b4 g4]*2 [f3 a3 c4 e4 g4 a4 g4 e4]*2
  [c4 e4 g4 b4 d5 e5 d5 b4]*2 [g3 b3 d4 f4 a4 b4 a4 f4]*2
  [a3 c4 e4 g4 b4 c5 b4 g4]*2 [d3 f3 a3 c4 e4 f4 e4 c4]*2
  [f3 a3 c4 e4 g4 a4 g4 e4]*2 [e3 g3 b3 d4 g4 b4 g4 d4]*2
>`).s("triangle").lpf(flow).attack(0.008).decay(0.2).sustain(0).release(0.25)
  .delay(0.5).delaytime(0.375).delayfeedback(0.45).room(0.75).gain(0.52).orbit(2)

// 2. Sleek Floating Bass: Clean 8th-note pulse (no mud)
$: note("<a1*8 f1*8 c2*8 g1*8 a1*8 d1*8 f1*8 e1*8>")
  .s("sawtooth").lpf(680).lpq(2).decay(0.2).sustain(0.25).gain(0.56).orbit(2)

// 3. Drive: Clean uplifting kick + crisp rim/clap
$: s("bd*4").lpf(420).gain(0.88).duck("2").duckdepth(0.65).duckattack(0.12)
$: s("~ [rim,cp] ~ [rim,cp]").hpf(1200).room(0.68).gain(0.48)

// 4. Gate / Checkpoint Layer: Soaring skyline flute/lead
$: note(`<
  [e5 ~ ~ g5 ~ e5 ~ b4] [c5 ~ ~ e5 ~ c5 ~ ~]
  [g5 ~ ~ e5 ~ d5 ~ b4] [d5 ~ ~ ~ ~ ~ ~ ~]
  [e5 ~ ~ a5 ~ g5 ~ e5] [f5 ~ ~ e5 ~ d5 ~ c5]
  [c5 ~ d5 e5 ~ g5 ~ a5] [b5 ~ ~ ~ ~ ~ ~ ~]
>`).s("sine").attack(0.04).decay(0.45).sustain(0.35).release(0.6)
  .delay(0.55).delaytime(0.375).room(0.85).pan(sine.slow(5)).gain(0.36).orbit(2)

// 5. Flow Overdrive: Sparkling wind-rush 16th hats
$: s("hh*16").hpf(7000).room(0.55).gain(0.18)
