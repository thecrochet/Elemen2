setcps(132/60/4)
const flow = slider(1850, 320, 5400)

// 1. Base Pulse: Galloping 16th-note distorted bass (8-bar arc)
$: note(`<
  [a1 a1 a1 a2]*4 [g1 g1 g1 g2]*4
  [f1 f1 f1 f2]*4 [e1 e1 e1 e2]*4
  [a1 a1 a1 a2]*4 [c2 c2 c2 c3]*4
  [d2 d2 d2 d3]*4 [e1 e1 e1 e2 e1 e1 e2 g1 e1 e1 e1 e2 g1 e2 f1 e2]
>`).s("supersaw").lpf(flow).lpq(5).distort(0.58)
  .decay(0.11).sustain(0.22).gain(0.68).orbit(2)

// 2. Drive: Hard four-on-the-floor + slammed snare/clap
$: s("bd*4").distort(0.22).gain(1.08).duck("2").duckdepth(0.8).duckattack(0.11)
$: s("~ [sd,cp] ~ [sd,cp]").distort(0.15).room(0.38).gain(0.82)

// 3. Gate / Checkpoint Layer: Cutting darksynth lead melody
$: note(`<
  [a4 ~ e4 a4 ~ g4 ~ e4] [g4 ~ d4 g4 ~ f4 ~ d4]
  [f4 ~ c4 f4 ~ e4 ~ c4] [e4 ~ b3 e4 ~ g4 ~ b4]
  [a4 ~ e4 a4 ~ c5 ~ a4] [c5 ~ g4 c5 ~ b4 ~ g4]
  [d5 ~ a4 d5 ~ c5 ~ a4] [b4 ~ ~ g4 e4 ~ ~ ~]
>`).s("sawtooth").lpf(flow).lpq(6).distort(0.28)
  .decay(0.16).sustain(0.1).delay(0.35).delaytime(0.375).gain(0.42).orbit(2)

// 4. Flow Overdrive: Slicing 16th hats
$: s("hh*16").hpf(5000).gain(0.25)
