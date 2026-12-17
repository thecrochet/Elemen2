setcps(126/60/4)
const flow = slider(1550, 260, 5600)

// 1. Base Pulse: Classic Homework pumping French-house bassline (8-bar)
$: note(`<
  [a1 ~ a1 a2 ~ a1 g1 a1] [a1 ~ g1 e1 ~ g1 a1 ~]
  [f1 ~ f1 f2 ~ f1 e1 f1] [g1 ~ g1 g2 ~ e1 g1 ~]
  [a1 ~ a1 a2 ~ a1 c2 a1] [g1 ~ g1 g2 ~ e1 d1 c1]
  [f1 ~ f1 f2 ~ e1 d1 c1] [e1 ~ e1 g1 ~ a1 g1 e1]
>`).s("sawtooth").lpf(flow).lpq(7.5).distort(0.58)
  .decay(0.16).sustain(0.24).gain(0.7).orbit(2)

// 2. Drive: Slammed TR-909 French-house 4-on-floor kick (heavy sidechain pump) + crisp clap/snare
$: s("<[bd*4] [bd*4] [bd*4] [bd*4] [bd*4] [bd*4] [bd*4] [bd bd bd*2 bd*2]>")
  .distort(0.24).gain(1.14).duck("2").duckdepth(0.86).duckattack(0.13)
$: s("~ [sd,cp] ~ [sd,cp]").room(0.42).gain(0.82)

// 3. Gate / Checkpoint Layer: 'Da Funk' / 'Robot Rock' squelching acid riff
$: note(`<
  [a3 ~ c4 a3 ~ e4 ~ d4] [c4 ~ a3 ~ g3 ~ e3 ~]
  [f3 ~ a3 f3 ~ c4 ~ b3] [g3 ~ b3 g3 ~ d4 ~ ~]
  [a3 ~ c4 e4 ~ g4 ~ e4] [d4 ~ c4 a3 ~ g3 ~ ~]
  [f3 ~ a3 c4 ~ a3 g3 f3] [e3 ~ g3 b3 ~ e4 d4 c4]
>`).s("sawtooth").lpf(flow).lpq(9.0).distort(0.5)
  .decay(0.15).sustain(0.12).delay(0.32).delaytime(0.375).room(0.38).gain(0.44).orbit(2)

// 4. Flow Overdrive: Classic French-house offbeat open-hat pump + crisp 16ths
$: s("[hh hh oh hh]*4").hpf(4200).gain(0.28)
