setcps(124/60/4)
const flow = slider(1700, 280, 5600)

// 1. Base Pulse: Roaring Testarossa distorted saw bass (8-bar)
$: note(`<
  [a1 a1 a2 a1 a1 a2 g1 a1] [a1 a1 a2 a1 g1 e1 g1 a1]
  [f1 f1 f2 f1 f1 f2 e1 f1] [g1 g1 g2 g1 e1 g1 a1 g1]
  [a1 a1 a2 a1 a1 a2 c2 b1] [c2 c2 c3 c2 b1 a1 g1 e1]
  [f1 f1 f2 f1 e1 f1 g1 f1] [e1 e1 e2 e1 g1 e1 a1 g1]
>`).s("supersaw").lpf(flow).lpq(5.5).distort(0.68)
  .decay(0.16).sustain(0.26).gain(0.72).orbit(2)

// 2. Drive: Heavy French-electro 4-on-floor kick + slammed 80s LinnDrum snare/clap
$: s("<[bd*4] [bd*4] [bd*4] [bd*4] [bd*4] [bd*4] [bd*4] [bd bd bd*2 bd*2]>")
  .distort(0.28).gain(1.14).duck("2").duckdepth(0.84).duckattack(0.12)
$: s(`<
  [~ [sd,cp] ~ [sd,cp]] [~ [sd,cp] ~ [sd,cp]] [~ [sd,cp] ~ [sd,cp]] [~ [sd,cp] ~ [sd,cp]]
  [~ [sd,cp] ~ [sd,cp]] [~ [sd,cp] ~ [sd,cp]] [~ [sd,cp] ~ [sd,cp]] [~ [sd,cp] sd*2 [sd,cp]*2]
>`).distort(0.2).room(0.5).gain(0.86)

// 3. Gate / Checkpoint Layer: Screaming OutRun synth-guitar solo hook
$: note(`<
  [a4 ~ c5 ~ e5 ~ ~ d5] [c5 ~ a4 ~ g4 ~ ~ ~]
  [f4 ~ a4 ~ c5 ~ ~ b4] [g4 ~ b4 ~ e4 ~ ~ ~]
  [a4 ~ c5 ~ e5 ~ g5 ~] [e5 ~ c5 ~ d5 ~ ~ ~]
  [f4 ~ a4 c5 ~ a4 g4 f4] [e4 ~ ~ g4 b4 ~ e5 ~]
>`).s("sawtooth").lpf(flow).lpq(6).distort(0.45)
  .attack(0.015).decay(0.28).sustain(0.18).release(0.35)
  .delay(0.38).delaytime(0.375).delayfeedback(0.42).room(0.48).gain(0.44).orbit(2)

// 4. Flow Overdrive: Sizzling 16th hi-hats + offbeat open-hat bite
$: s("[hh hh oh hh]*4").hpf(4400).distort(0.18).gain(0.26)
