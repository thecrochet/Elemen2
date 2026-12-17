setcps(128/60/4)
const flow = slider(1750, 300, 5600)

// 1. Base Pulse: Dirty syncopated Hotline acid bassline (8-bar)
$: note(`<
  [a1 ~ a1 a2 ~ a1 c2 a1] [a1 ~ g1 a1 ~ a2 g1 e1]
  [f1 ~ f1 f2 ~ f1 a1 f1] [g1 ~ g1 g2 ~ e1 g1 e1]
  [a1 ~ a1 a2 ~ a1 c2 a1] [c2 ~ c2 c3 ~ b1 a1 g1]
  [f1 ~ f1 f2 ~ e1 d1 c1] [e1 ~ e1 e2 g1 e1 a1 g1]
>`).s("sawtooth").lpf(flow).lpq(6.5).distort(0.62)
  .decay(0.14).sustain(0.22).gain(0.7).orbit(2)

// 2. Drive: Brick-wall 80s club kick + massive gated snare/clap (bar 8 fill)
$: s("<[bd*4] [bd*4] [bd*4] [bd*4] [bd*4] [bd*4] [bd*4] [bd bd bd*2 bd*2]>")
  .distort(0.25).gain(1.12).duck("2").duckdepth(0.82).duckattack(0.11)
$: s(`<
  [~ [sd,cp] ~ [sd,cp]] [~ [sd,cp] ~ [sd,cp]] [~ [sd,cp] ~ [sd,cp]] [~ [sd,cp] ~ [sd,cp]]
  [~ [sd,cp] ~ [sd,cp]] [~ [sd,cp] ~ [sd,cp]] [~ [sd,cp] ~ [sd,cp]] [~ [sd,cp] sd*2 [sd,cp]*2]
>`).distort(0.18).room(0.45).gain(0.84)

// 3. Gate / Checkpoint Layer: Obsessive Hydrogen-style earworm lead hook
$: note(`<
  [a4 ~ a4 c5 ~ e5 ~ d5] [c5 ~ a4 ~ g4 ~ e4 ~]
  [f4 ~ f4 a4 ~ c5 ~ a4] [g4 ~ b4 ~ e4 ~ g4 ~]
  [a4 ~ a4 c5 ~ e5 ~ g5] [e5 ~ c5 ~ b4 ~ a4 ~]
  [f4 ~ a4 c5 ~ a4 f4 ~] [e4 ~ g4 b4 ~ g4 e4 ~]
>`).s("supersaw").lpf(flow).lpq(5.5).distort(0.35)
  .decay(0.16).sustain(0.08).delay(0.35).delaytime(0.375).delayfeedback(0.42).room(0.42).gain(0.46).orbit(2)

// 4. Flow Overdrive: Relentless 16th club hats + sleazy open-hat hiss
$: s("[hh hh oh hh]*4").hpf(4400).distort(0.15).gain(0.28)
