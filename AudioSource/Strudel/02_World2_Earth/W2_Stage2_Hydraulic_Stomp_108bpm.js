setcps(108/60/4)
const flow = slider(950, 180, 3200)

// 1. Base Pulse: Grinding heavy saw bass
$: note(`<
  [d1 ~ d1 d1 ~ d1 f1 e1] [d1 ~ d1 d1 ~ d1 g1 f1]
  [c1 ~ c1 c1 ~ c1 e1 d1] [a1 ~ a1 g1 ~ f1 e1 c1]
>`).s("sawtooth").lpf(flow).lpq(5).distort(0.45)
  .decay(0.22).sustain(0.35).gain(0.7).orbit(2)

// 2. Drive: Heavy stomp kick + slammed industrial snare/clap
$: s("bd ~ ~ bd bd ~ ~ ~").gain(1.15).distort(0.25)
  .duck("2").duckdepth(0.8).duckattack(0.16)
$: s("~ [sd,cp] ~ [sd,cp]").lpf(2800).room(0.55).gain(0.85)

// 3. Gate / Checkpoint Layer: Slammed brassy synth power stabs
$: note("<[d2,a2] [f2,c3] [c2,g2] [a2,e3]>").struct("x ~ ~ ~ ~ ~ x ~")
  .s("supersaw").lpf(flow).lpq(3).distort(0.3)
  .decay(0.4).sustain(0.1).room(0.5).gain(0.45).orbit(2)

// 4. Flow Overdrive: Gritty offbeat iron hats
$: s("[~ hh]*4").distort(0.22).gain(0.3)
