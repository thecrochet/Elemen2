setcps(122/60/4)
const flow = slider(1350, 260, 4200)

// 1. Base Pulse: Syncopated French-electro bass riff
$: note(`<
  [a1 ~ a1 a2 ~ a1 g1 a1] [~ a1 c2 ~ a1 ~ g1 ~]
  [f1 ~ f1 f2 ~ f1 e1 f1] [~ f1 g1 ~ e1 ~ g1 ~]
>`).s("sawtooth").lpf(flow).lpq(6).distort(0.42)
  .decay(0.18).sustain(0.25).gain(0.68).orbit(2)

// 2. Drive: Punchy club kick + crisp snare/clap
$: s("bd*4").gain(1.0).duck("2").duckdepth(0.75).duckattack(0.12)
$: s("~ [sd,cp] ~ [sd,cp]").room(0.4).gain(0.75)

// 3. Gate / Checkpoint Layer: Choppy synth-brass power stabs
$: note(`<
  [[a3,c4,e4] ~ ~ [a3,c4,e4] ~ ~ [g3,b3,d4] ~]
  [~ ~ [a3,c4,e4] ~ ~ [g3,b3,d4] ~ ~]
  [[f3,a3,c4] ~ ~ [f3,a3,c4] ~ ~ [e3,g3,b3] ~]
  [~ ~ [e3,g3,b3] ~ [g3,b3,d4] ~ ~ ~]
>`).s("supersaw").lpf(flow).lpq(3).distort(0.25)
  .decay(0.22).sustain(0.05).delay(0.35).delaytime(0.375).room(0.45).gain(0.42).orbit(2)

// 4. Flow Overdrive: Swinging electro hi-hats
$: s("[hh hh oh hh]*4").hpf(4200).decay(0.08).gain(0.26)
