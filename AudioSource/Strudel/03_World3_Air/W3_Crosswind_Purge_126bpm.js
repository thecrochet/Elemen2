setcps(126/60/4)
const flow = slider(2300, 420, 7200)

// 1. Waving Harp Current (Light, undulating 16th-note airwaves across 16 bars)
$: note(`<
  [b3 d4 f#4 a4 d5 a4 f#4 d4] [a3 d4 f#4 a4 c#5 a4 f#4 d4] [g3 b3 d4 f#4 a4 f#4 d4 b3] [f#3 a3 c#4 e4 a4 e4 c#4 a3]
  [b3 d4 f#4 a4 b4 a4 f#4 d4]*2 [a3 c#4 e4 a4 c#5 a4 e4 c#4]*2 [g3 b3 d4 g4 b4 g4 d4 b3]*2 [f#3 a3 c#4 f#4 a4 f#4 c#4 a3]*2
  [d4 f#4 a4 c#5 e5 c#5 a4 f#4]*2 [a3 c#4 e4 g4 b4 g4 e4 c#4]*2 [g3 b3 d4 f#4 a4 f#4 d4 b3]*2 [e3 g3 b3 d4 f#4 d4 b3 g3]*2
  [g3 b3 d4 f#4 a4 b4 a4 f#4]*2 [a3 c#4 e4 g4 b4 c#5 b4 g4]*2 [b3 d4 f#4 a4 d5 e5 d5 a4]*2 [f#3 a3 c#4 e4 a4 c#5 e5 a5]*2
>`).s("triangle").lpf(flow).lpq(2.2).attack(0.008).decay(0.24).sustain(0).release(0.3)
  .delay(0.55).delaytime(0.375).delayfeedback(0.48).room(0.82).pan(sine.slow(3)).gain(0.52).orbit(2)

// 2. Driving Gale Bass (Light & buoyant early -> Strong pushing tailwind Bars 5-16)
$: note(`<
  [b1] [a1] [g1] [f#1]
  [b1*8] [a1*8] [g1*8] [f#1*8]
  [d1*8] [a1*8] [g1*8] [e1*8]
  [g1 g2]*8 [a1 a2]*8 [b1 b2]*8 [f#1 f#2 a1 f#2]*4
>`).s("sawtooth").lpf(sine.range(380, 1450).slow(8)).lpq(2.5)
  .decay(0.2).sustain(0.3).room(0.45).gain(0.54).orbit(2)

// 3. Drive: Clean Air-Pulse Kick + Crisp Dust-Sweeping Rim/Clap
$: s(`<
  [~] [~] [bd ~ ~ ~ ~ ~ bd ~] [bd ~ bd ~ bd ~ bd ~]
  [bd*4] [bd*4] [bd*4] [bd*4]
  [bd*4] [bd*4] [bd*4] [bd*4]
  [bd*4] [bd*4] [bd*4] [bd bd bd*2 bd*2]
>`).lpf(460).gain(0.92).duck("2").duckdepth(0.65).duckattack(0.12)

$: s(`<
  [~] [~] [~ ~ rim ~] [~ rim ~ [rim,cp]]
  [~ [rim,cp] ~ [rim,cp]] [~ [rim,cp] ~ [rim,cp]] [~ [rim,cp] ~ [rim,cp]] [~ [rim,cp] rim*2 [rim,cp]*2]
  [~ [sd,cp] ~ [sd,cp]] [~ [sd,cp] ~ [sd,cp]] [~ [sd,cp] ~ [sd,cp]] [~ [sd,cp] ~ [sd,cp]]
  [~ [sd,cp] ~ [sd,cp]] [~ [sd,cp] ~ [sd,cp]] [~ [sd,cp] ~ [sd,cp]] [~ [sd,cp] sd*2 [sd,cp]*2]
>`).hpf(750).room(0.72).gain(0.58)

// 4. Sweeping Crosswind Gusts (Panning band-pass shimmer clearing dust L <-> R)
$: s("hh*16").bpf(sine.range(1600, 7600).slow(2.5)).lpq(3.5)
  .pan(sine.slow(2)).room(0.68).gain(0.24)

// 5. Soaring Sky-Current Lead Melody (Luminous & uplifting)
$: note(`<
  [~] [~] [~] [~ ~ f#5 e5]
  [d5 ~ ~ a4 ~ b4 ~ d5] [c#5 ~ ~ a4 ~ e4 ~ ~] [b4 ~ d5 g5 ~ f#5 ~ d5] [c#5 ~ ~ ~ ~ ~ ~ ~]
  [f#5 ~ ~ e5 ~ d5 ~ a4] [e5 ~ ~ c#5 ~ a4 ~ ~] [d5 ~ ~ b4 ~ g4 ~ d5] [b4 ~ ~ ~ a4 ~ ~ ~]
  [d5 ~ f#5 b5 ~ a5 ~ f#5] [e5 ~ a5 c#6 ~ b5 ~ a5] [f#5 ~ ~ d5 ~ b4 ~ d5] [e5 ~ ~ ~ ~ ~ ~ ~]
>`).s("sine").attack(0.03).decay(0.45).sustain(0.35).release(0.7)
  .delay(0.58).delaytime(0.375).room(0.88).pan(sine.slow(5)).gain(0.38).orbit(2)
