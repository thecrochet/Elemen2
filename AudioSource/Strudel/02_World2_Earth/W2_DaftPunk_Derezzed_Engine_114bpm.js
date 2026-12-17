setcps(114/60/4)
const flow = slider(1450, 240, 4800)

// 1. Base Pulse: Heavy robotic 'Human After All' chugging sub-saw (8-bar)
$: note(`<
  [d1 ~ d1 d2 ~ d1 f1 e1] [d1 ~ d1 d2 ~ c1 a0 c1]
  [f1 ~ f1 f2 ~ f1 g1 f1] [e1 ~ e1 e2 ~ d1 c1 a0]
  [d1 ~ d1 d2 ~ d1 g1 f1] [bb0 ~ bb0 bb1 ~ c1 d1 c1]
  [g0 ~ g0 g1 ~ a0 bb0 g0] [a0 ~ a0 a1 c1 d1 e1 g1]
>`).s("supersaw").lpf(flow).lpq(5).distort(0.68)
  .decay(0.18).sustain(0.32).gain(0.74).orbit(2)

// 2. Drive: Massive Tron arena stomp kick + slammed robotic clap/snare
$: s("<[bd*4] [bd*4] [bd ~ ~ bd bd ~ bd ~] [bd*4] [bd*4] [bd*4] [bd ~ ~ bd bd ~ bd ~] [bd bd bd*2 bd*4]>")
  .distort(0.3).gain(1.16).duck("2").duckdepth(0.84).duckattack(0.13)
$: s("~ [sd,cp] ~ [sd,cp]").lpf(3400).distort(0.22).room(0.5).gain(0.88)

// 3. Derezzed Signature Arp: Relentless jagged 16th-note Tron-grid lead
$: note(`<
  [d4 f4 a4 d5 f4 a4 d5 a4]*2 [d4 f4 a4 c5 f4 a4 c5 a4]*2
  [f4 a4 c5 f5 a4 c5 f5 c5]*2 [e4 g4 c5 e5 g4 b4 d5 b4]*2
  [d4 f4 a4 d5 f4 g4 a4 d5]*2 [bb3 d4 f4 bb4 d4 f4 a4 f4]*2
  [g3 bb3 d4 g4 bb3 d4 f4 d4]*2 [a3 c#4 e4 a4 c#4 e4 g4 e4]*2
>`).s("sawtooth").lpf(flow).lpq(6.5).distort(0.45).crush(7)
  .decay(0.11).sustain(0.05).delay(0.28).delaytime(0.25).gain(0.42).orbit(2)

// 4. Gate / Checkpoint Layer: Dark Tron Legacy orchestral-synth brass swells
$: note("<[d2,a2,f3] [d2,a2,e3] [f2,c3,a3] [e2,b2,g3] [d2,a2,f3] [bb1,f2,d3] [g1,d2,bb2] [a1,e2,c#3]>")
  .s("supersaw").lpf(flow).lpq(2).attack(0.4).sustain(0.85).release(1.0).room(0.75).gain(0.34).orbit(2)

// 5. Flow Overdrive: Gritty robotic 16th hi-hats
$: s("hh*16").hpf(4000).crush(6).gain(0.24)
