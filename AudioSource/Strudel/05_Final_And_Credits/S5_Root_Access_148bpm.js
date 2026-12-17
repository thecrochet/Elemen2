setcps(148/60/4)
const flow = slider(2300, 380, 6800)

// 1. Base Pulse: 148 BPM Relentless Speedrun Supersaw Bass (8-bar)
$: note(`<
  [a1 a2]*8 [g1 g2]*8 [f1 f2]*8 [e1 e2 g1 e2]*4
  [a1 a2]*8 [c2 c3]*8 [d2 d3]*8 [e1 e2 f1 f2 g1 g2 b1 e2]*2
>`).s("supersaw").lpf(flow).lpq(5.5).distort(0.62).decay(0.1).sustain(0.22).gain(0.68).orbit(2)

// 2. Drive: Relentless 148 BPM kick + slammed snare fills
$: s("<[bd*4] [bd*4] [bd*4] [bd*4] [bd*4] [bd*4] [bd*4] [bd bd bd*2 bd*4]>").distort(0.28).gain(1.12).duck("2").duckdepth(0.84).duckattack(0.09)
$: s("<[~ [sd,cp] ~ [sd,cp]] [~ [sd,cp] ~ [sd,cp]] [~ [sd,cp] ~ [sd,cp]] [~ [sd,cp] ~ [sd,cp]] [~ [sd,cp] ~ [sd,cp]] [~ [sd,cp] ~ [sd,cp]] [~ [sd,cp] ~ [sd,cp]] [~ [sd,cp] sd*2 [sd,cp]*2]>").distort(0.18).room(0.35).gain(0.84)

// 3. Gate / Checkpoint Layer: Blazing Neon Trance Lead
$: note(`<
  [a4 c5 e5 a5 e5 c5 a4 e4] [g4 b4 d5 g5 d5 b4 g4 d4]
  [f4 a4 c5 f5 c5 a4 f4 c4] [e4 g4 b4 e5 g5 e5 b4 g4]
  [a4 e5 c5 a5 e5 c5 a4 e4] [c5 g5 e5 c6 g5 e5 c5 g4]
  [d5 a5 f5 d6 a5 f5 d5 a4] [e5 ~ g5 ~ b5 ~ e6 ~]
>`).s("supersaw").lpf(flow).lpq(5).distort(0.25).decay(0.15).sustain(0.12).delay(0.35).delaytime(0.25).room(0.55).gain(0.4).orbit(2)

// 4. Flow Overdrive: Sizzling 16th hats + offbeat open hats
$: s("[hh hh oh hh]*4").hpf(5000).gain(0.26)
