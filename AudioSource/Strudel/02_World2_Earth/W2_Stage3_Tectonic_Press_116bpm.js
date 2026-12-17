setcps(116/60/4)
const flow = slider(1450, 260, 4400)

// 1. Base Pulse: Heavy chugging piston bass (8-bar)
$: note(`<
  [d1 d1 ~ d2 d1 ~ f1 e1] [d1 d1 ~ d2 d1 ~ g1 f1]
  [bb1 bb1 ~ bb2 bb1 ~ a1 g1] [a1 a1 ~ a2 g1 ~ f1 e1]
  [d1 d1 ~ d2 d1 ~ f1 e1] [f1 f1 ~ f2 e1 ~ d1 c1]
  [g1 g1 ~ g2 f1 ~ e1 d1] [a1 ~ a1 a2 g1 f1 e1 c1]
>`).s("supersaw").lpf(flow).lpq(5).distort(0.58)
  .decay(0.18).sustain(0.3).gain(0.72).orbit(2)

// 2. Drive: Relentless piston stomps + crushed metallic snare
$: s("<[bd ~ bd bd ~ ~ bd ~] [bd ~ ~ bd bd ~ bd ~]>").distort(0.3).gain(1.15)
  .duck("2").duckdepth(0.82).duckattack(0.13)
$: s("~ [sd,cp,rim] ~ [sd,cp]").lpf(3200).distort(0.2).room(0.48).gain(0.88)

// 3. Gate / Checkpoint Layer: Menacing low-brass synth motif
$: note(`<
  [d3 ~ ~ f3 ~ e3 ~ ~] [d3 ~ ~ g3 ~ f3 ~ ~]
  [bb2 ~ ~ d3 ~ c3 ~ ~] [a2 ~ ~ ~ ~ ~ ~ ~]
  [d3 ~ ~ a3 ~ g3 ~ ~] [f3 ~ ~ e3 ~ d3 ~ ~]
  [g3 ~ ~ f3 ~ e3 ~ d3] [a3 ~ ~ g3 e3 ~ ~ ~]
>`).s("sawtooth").lpf(flow).lpq(5).distort(0.35)
  .decay(0.28).sustain(0.15).delay(0.3).delaytime(0.375).room(0.5).gain(0.44).orbit(2)

// 4. Flow Overdrive: Industrial ratchet hats + drive clicks
$: s("[hh hh rim hh]*4").hpf(3200).crush(5).gain(0.28)
